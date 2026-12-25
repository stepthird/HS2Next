// The particle graph of one garment renderer (or one part's chains): weld, seam weld, triangles (degenerate and inner
// faces dropped), edges with stretch, interior edges with dihedral bending, islands with their attach constraints, stray
// particles, the one-ring for self-collision, colour batches per constraint kind, and the rest values of the reference
// shape. Built by one Burst job; the order everywhere is by particle index, then constraint index.
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>The arrays of one garment renderer's mesh, as the renderer has them (no Unity object crosses into the kernel).</summary>
    public struct ClothMeshData
    {
        /// <summary>Render vertex positions in the mesh's (bind) space.</summary>
        public NativeArray<float3> Vertices;
        /// <summary>The triangles of every submesh in submesh order, as index triples.</summary>
        public NativeArray<int> Indices;
        /// <summary>Per render vertex, four bone indices (a weight of 0 or an index below 0 is unused).</summary>
        public NativeArray<int4> BoneIndex;
        public NativeArray<float4> BoneWeight;
        /// <summary>Per bone, bones[k].localToWorldMatrix x bindposes[k] (zero for a missing bone).</summary>
        public NativeArray<float4x4> SkinMatrices;
        /// <summary>
        /// (7.3, optional; not created: the weld by position) Per render vertex its particle: dense ids numbered by the lowest render vertex (the first vertex of
        /// id k comes before the first vertex of id k + 1), as the build numbers its particles. When created the build takes it instead of the exact weld and the
        /// seam weld: a torn garment's split vertex lies on its parent but is a particle of its own (the lead's ruling 04:51).
        /// </summary>
        public NativeArray<int> Weld;
        /// <summary>
        /// (7.3, optional; not created: the islands attached by proximity) The island attachments as particle pairs, the first of a pair the attached particle.
        /// When created the build takes these (pairs naming a particle out of range, a stray particle or the same particle twice are skipped and counted) instead
        /// of attaching every island but the largest to its nearest particle of another island: a torn garment keeps its untorn graph's own and a piece a tear
        /// made gets none.
        /// </summary>
        public NativeArray<int2> AttachPairs;
    }

    /// <summary>Constraint indices ordered by colour batch (no two constraints of a batch share a particle), and each
    /// batch's start (Count + 1 entries).</summary>
    public struct ClothBatches : IDisposable
    {
        public NativeArray<int> Order;
        public NativeArray<int> Start;
        public int Count => Start.IsCreated ? Start.Length - 1 : 0;

        public void Dispose()
        {
            if (Order.IsCreated) Order.Dispose();
            if (Start.IsCreated) Start.Dispose();
        }
    }

    public sealed class ClothGraph : IDisposable
    {
        public int RenderVertexCount { get; private set; }
        public int ParticleCount { get; private set; }
        /// <summary>A graph of chains (built by <see cref="BuildChain"/>): no triangles, distances between second neighbours.</summary>
        public bool IsChain { get; private set; }

        // per render vertex
        public NativeArray<int> RenderToParticle;
        // per particle
        /// <summary>The particle's bind vertex: the lowest render vertex welded into it.</summary>
        public NativeArray<int> ParticleVertex;
        /// <summary>The bind vertex's position (mesh space).</summary>
        public NativeArray<float3> BindPosition;
        public NativeArray<int4> BoneIndex;
        public NativeArray<float4> BoneWeight;
        /// <summary>Island id over kept triangles (-1: a stray particle).</summary>
        public NativeArray<int> Island;
        /// <summary><see cref="ClothFlags.Stray"/> and <see cref="ClothFlags.IslandAttached"/> as built.</summary>
        public NativeArray<byte> BuildFlags;
        /// <summary>The reference shape (world) the rest values come from.</summary>
        public NativeArray<float3> Reference;
        /// <summary>Each particle's area-weighted normal in the reference shape (world; zero for a particle in no triangle).</summary>
        public NativeArray<float3> RefNormal;
        /// <summary>For a chain: the parent particle (-1 for a root).</summary>
        public NativeArray<int> Parent;

        public NativeArray<int3> Triangles;
        public NativeArray<int2> Edges;
        public NativeArray<float> EdgeRest;
        /// <summary>Interior edges (i, j) with the opposite particles of their two triangles (k, l).</summary>
        public NativeArray<int4> Bends;
        public NativeArray<float> BendRest;
        public NativeArray<int2> Attach;
        public NativeArray<float> AttachRest;
        /// <summary>Chains: distance constraints between second neighbours.</summary>
        public NativeArray<int2> Distance2;
        public NativeArray<float> Distance2Rest;
        /// <summary>The one-ring (neighbours by edge) of each particle, ascending: Ring[RingStart[i] .. RingStart[i + 1]).</summary>
        public NativeArray<int> RingStart, Ring;
        /// <summary>The rest-proximity exclusion: the triangles never in a self contact with particle i (closer than the
        /// exclusion distance in the reference shape at the build), ascending: Excl[ExclStart[i] .. ExclStart[i + 1]).</summary>
        public NativeArray<int> ExclStart, Excl;
        public float SelfExcludeDistance { get; private set; }

        public ClothBatches EdgeBatches, BendBatches, AttachBatches, Distance2Batches;

        /// <summary>The mean rest edge length (units).</summary>
        public float MeanEdge { get; private set; }
        /// <summary>The value of <see cref="ClothTear.MinRestOf"/> for the current edge rests (NaN until computed; reset by <see cref="SetReference"/>).</summary>
        internal float MinTearRestCache = float.NaN;

        // counts of the build
        public int ExactWeldParticles { get; private set; }
        public int SeamMerged { get; private set; }
        public int DroppedDegenerate { get; private set; }
        public int DroppedInner { get; private set; }
        public int StrayCount { get; private set; }
        public int IslandCount { get; private set; }
        public int LargestIsland { get; private set; }
        /// <summary>(7.3) Pairs of <see cref="ClothMeshData.AttachPairs"/> the build skipped (out of range, a stray particle, a particle with itself).</summary>
        public int AttachSkipped { get; private set; }
        public int InteriorEdges => Bends.IsCreated ? Bends.Length : 0;
        public double BuildMs { get; private set; }

        ClothGraph() { }

        // ------------------------------------------------------------ build from a mesh

        /// <summary>
        /// Builds the graph of a garment renderer from its mesh arrays and skin matrices (the reference shape is the mesh as
        /// skinned with them). The caller keeps ownership of <paramref name="mesh"/>.
        /// </summary>
        public static ClothGraph Build(in ClothMeshData mesh, ClothBuildOptions options)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int v = mesh.Vertices.Length;
            var g = new ClothGraph { RenderVertexCount = v };
            var counts = new NativeArray<int>(8, Allocator.TempJob);
            var r2p = new NativeArray<int>(v, Allocator.Persistent);
            var pv = new NativeList<int>(v, Allocator.TempJob);
            var bind = new NativeList<float3>(v, Allocator.TempJob);
            var reference = new NativeList<float3>(v, Allocator.TempJob);
            var pbone = new NativeList<int4>(v, Allocator.TempJob);
            var pweight = new NativeList<float4>(v, Allocator.TempJob);
            var tris = new NativeList<int3>(mesh.Indices.Length / 3, Allocator.TempJob);
            var edges = new NativeList<int2>(mesh.Indices.Length, Allocator.TempJob);
            var bends = new NativeList<int4>(mesh.Indices.Length, Allocator.TempJob);
            var attach = new NativeList<int2>(64, Allocator.TempJob);
            var island = new NativeList<int>(v, Allocator.TempJob);
            var flags = new NativeList<byte>(v, Allocator.TempJob);
            var ringStart = new NativeList<int>(v + 1, Allocator.TempJob);
            var ring = new NativeList<int>(mesh.Indices.Length * 2, Allocator.TempJob);
            // (7.3) the caller's weld and attachments when given (checked here); empty arrays stand for absent ones (the job's containers must exist)
            bool useWeld = mesh.Weld.IsCreated, useAttach = mesh.AttachPairs.IsCreated;
            var weldIn = useWeld ? mesh.Weld : new NativeArray<int>(0, Allocator.TempJob);
            var attachIn = useAttach ? mesh.AttachPairs : new NativeArray<int2>(0, Allocator.TempJob);
            try
            {
                if (useWeld) CheckWeld(mesh.Weld, v);
                new BuildJob
                {
                    Vertices = mesh.Vertices, Indices = mesh.Indices, BoneIndexIn = mesh.BoneIndex, BoneWeightIn = mesh.BoneWeight, Skin = mesh.SkinMatrices,
                    SeamWeld = options.SeamWeld, InnerFaces = options.InnerFaces, IslandAttach = options.IslandAttach,
                    SeamWeldDistance = options.SeamWeldDistance, IslandAttachRange = options.IslandAttachRange,
                    UseWeld = useWeld, WeldIn = weldIn, UseAttach = useAttach, AttachIn = attachIn,
                    RenderToParticle = r2p, ParticleVertex = pv, Bind = bind, Reference = reference, PBone = pbone, PWeight = pweight,
                    Tris = tris, Edges = edges, Bends = bends, Attach = attach, Island = island, Flags = flags, RingStart = ringStart, Ring = ring,
                    Counts = counts,
                }.Run();
                g.RenderToParticle = r2p;
                g.ParticleCount = pv.Length;
                g.ParticleVertex = pv.ToArray(Allocator.Persistent);
                g.BindPosition = bind.ToArray(Allocator.Persistent);
                g.Reference = reference.ToArray(Allocator.Persistent);
                g.BoneIndex = pbone.ToArray(Allocator.Persistent);
                g.BoneWeight = pweight.ToArray(Allocator.Persistent);
                g.Triangles = tris.ToArray(Allocator.Persistent);
                g.Edges = edges.ToArray(Allocator.Persistent);
                g.Bends = bends.ToArray(Allocator.Persistent);
                g.Attach = attach.ToArray(Allocator.Persistent);
                g.Island = island.ToArray(Allocator.Persistent);
                g.BuildFlags = flags.ToArray(Allocator.Persistent);
                g.RingStart = ringStart.ToArray(Allocator.Persistent);
                g.Ring = ring.ToArray(Allocator.Persistent);
                g.Distance2 = new NativeArray<int2>(0, Allocator.Persistent);
                g.Parent = new NativeArray<int>(0, Allocator.Persistent);
                g.ExactWeldParticles = counts[0];
                g.SeamMerged = counts[1];
                g.DroppedDegenerate = counts[2];
                g.DroppedInner = counts[3];
                g.StrayCount = counts[4];
                g.IslandCount = counts[5];
                g.LargestIsland = counts[6];
                g.AttachSkipped = counts[7];
            }
            catch
            {
                // a failed build returns no graph: free the persistent arrays (r2p until the graph holds it)
                if (!g.RenderToParticle.IsCreated && r2p.IsCreated) r2p.Dispose();
                g.Dispose();
                throw;
            }
            finally
            {
                if (!useWeld) weldIn.Dispose();
                if (!useAttach) attachIn.Dispose();
                counts.Dispose(); pv.Dispose(); bind.Dispose(); reference.Dispose(); pbone.Dispose(); pweight.Dispose(); tris.Dispose();
                edges.Dispose(); bends.Dispose(); attach.Dispose(); island.Dispose(); flags.Dispose(); ringStart.Dispose(); ring.Dispose();
            }
            try
            {
                g.AllocRest();
                g.EdgeBatches = Colour(g.Edges, g.ParticleCount);
                g.BendBatches = Colour(g.Bends, g.ParticleCount);
                g.AttachBatches = Colour(g.Attach, g.ParticleCount);
                g.Distance2Batches = Colour(g.Distance2, g.ParticleCount);
                g.SetReference(g.Reference);
                g.BuildSelfExclusion(options.SelfExcludeDistance);
            }
            catch { g.Dispose(); throw; }
            g.BuildMs = sw.Elapsed.TotalMilliseconds;
            return g;
        }

        // ------------------------------------------------------------ build from chains

        /// <summary>
        /// Builds the graph of chains: a particle per chain transform (parents before children, <paramref name="parent"/>
        /// -1 for a root), stretch between neighbours and a distance between every second particle; the reference shape is
        /// <paramref name="positions"/> (world).
        /// </summary>
        public static ClothGraph BuildChain(NativeArray<int> parent, NativeArray<float3> positions)
        {
            int n = parent.Length;
            var g = new ClothGraph { IsChain = true, RenderVertexCount = n, ParticleCount = n };
            var edges = new NativeList<int2>(n, Allocator.Temp);
            var d2 = new NativeList<int2>(n, Allocator.Temp);
            for (int i = 0; i < n; i++)
            {
                int p = parent[i];
                if (p < 0 || p >= i) continue;
                edges.Add(new int2(p, i));
                int gp = parent[p];
                if (gp >= 0 && gp < p) d2.Add(new int2(gp, i));
            }
            g.RenderToParticle = new NativeArray<int>(n, Allocator.Persistent);
            g.ParticleVertex = new NativeArray<int>(n, Allocator.Persistent);
            for (int i = 0; i < n; i++) { g.RenderToParticle[i] = i; g.ParticleVertex[i] = i; }
            g.BindPosition = new NativeArray<float3>(positions, Allocator.Persistent);
            g.Reference = new NativeArray<float3>(positions, Allocator.Persistent);
            g.BoneIndex = new NativeArray<int4>(n, Allocator.Persistent);
            g.BoneWeight = new NativeArray<float4>(n, Allocator.Persistent);
            g.Island = new NativeArray<int>(n, Allocator.Persistent);
            g.BuildFlags = new NativeArray<byte>(n, Allocator.Persistent);
            g.Parent = new NativeArray<int>(parent, Allocator.Persistent);
            g.Triangles = new NativeArray<int3>(0, Allocator.Persistent);
            g.Edges = edges.ToArray(Allocator.Persistent);
            g.Bends = new NativeArray<int4>(0, Allocator.Persistent);
            g.Attach = new NativeArray<int2>(0, Allocator.Persistent);
            g.Distance2 = d2.ToArray(Allocator.Persistent);
            edges.Dispose(); d2.Dispose();
            // one-ring from the edges
            var deg = new int[n + 1];
            foreach (var e in g.Edges) { deg[e.x]++; deg[e.y]++; }
            g.RingStart = new NativeArray<int>(n + 1, Allocator.Persistent);
            for (int i = 0; i < n; i++) g.RingStart[i + 1] = g.RingStart[i] + deg[i];
            g.Ring = new NativeArray<int>(g.RingStart[n], Allocator.Persistent);
            var fill = new int[n];
            foreach (var e in g.Edges) { g.Ring[g.RingStart[e.x] + fill[e.x]++] = e.y; g.Ring[g.RingStart[e.y] + fill[e.y]++] = e.x; }
            for (int i = 0; i < n; i++) g.Ring.GetSubArray(g.RingStart[i], g.RingStart[i + 1] - g.RingStart[i]).Sort();
            g.IslandCount = 1;
            g.LargestIsland = 0;
            g.AllocRest();
            g.EdgeBatches = Colour(g.Edges, n);
            g.BendBatches = Colour(g.Bends, n);
            g.AttachBatches = Colour(g.Attach, n);
            g.Distance2Batches = Colour(g.Distance2, n);
            g.SetReference(g.Reference);
            g.BuildSelfExclusion(0f);
            return g;
        }

        /// <summary>
        /// The rest-proximity exclusion from the reference shape as it is now: every (particle, triangle) pair, the triangle not
        /// holding the particle, whose distance is under <paramref name="distance"/> (one Burst job, particles in index order,
        /// triangles ascending). The graph build calls it once; call it again when the thickness changes.
        /// </summary>
        public void BuildSelfExclusion(float distance)
        {
            if (ExclStart.IsCreated) ExclStart.Dispose();
            if (Excl.IsCreated) Excl.Dispose();
            SelfExcludeDistance = distance;
            var start = new NativeList<int>(ParticleCount + 1, Allocator.TempJob);
            var excl = new NativeList<int>(64, Allocator.TempJob);
            try
            {
                new ExclusionJob { X = Reference, Tris = Triangles, Distance = distance, Cell = math.max(2f * MeanEdge, distance), Start = start, Excl = excl }.Run();
                ExclStart = start.ToArray(Allocator.Persistent);
                Excl = excl.ToArray(Allocator.Persistent);
            }
            finally { start.Dispose(); excl.Dispose(); }
        }

        /// <summary>Pairs excluded by the rest-proximity exclusion.</summary>
        public int ExcludedPairs => Excl.IsCreated ? Excl.Length : 0;

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ExclusionJob : IJob
        {
            [ReadOnly] public NativeArray<float3> X;
            [ReadOnly] public NativeArray<int3> Tris;
            public float Distance, Cell;
            public NativeList<int> Start, Excl;

            public void Execute()
            {
                int n = X.Length;
                Start.Add(0);
                if (Distance <= 0f || Tris.Length == 0 || !(Cell > 0f))
                {
                    for (int i = 0; i < n; i++) Start.Add(0);
                    return;
                }
                var hs = new UnsafeList<int>(64, Allocator.Temp);
                var he = new UnsafeList<int>(64, Allocator.Temp);
                var hc = new UnsafeList<int3>(64, Allocator.Temp);
                ClothCollision.BuildTriangleHash(X, Tris, Cell, Distance, ref hs, ref he, ref hc, out int mask);
                float d2 = Distance * Distance;
                for (int q = 0; q < n; q++)
                {
                    float3 x = X[q];
                    int3 c = (int3)math.floor(x / Cell);
                    int bk = ClothCollision.Bucket(c, mask);
                    for (int k = hs[bk]; k < hs[bk + 1]; k++)
                    {
                        if (math.any(hc[k] != c)) continue;
                        int t = he[k];
                        int3 f = Tris[t];
                        if (f.x == q || f.y == q || f.z == q) continue;
                        float3 p = ClothMath.ClosestOnTriangle(x, X[f.x], X[f.y], X[f.z], out _);
                        if (math.distancesq(p, x) < d2) Excl.Add(t);
                    }
                    Start.Add(Excl.Length);
                }
                hs.Dispose(); he.Dispose(); hc.Dispose();
            }
        }

        void AllocRest()
        {
            EdgeRest = new NativeArray<float>(Edges.Length, Allocator.Persistent);
            BendRest = new NativeArray<float>(Bends.Length, Allocator.Persistent);
            AttachRest = new NativeArray<float>(Attach.Length, Allocator.Persistent);
            Distance2Rest = new NativeArray<float>(Distance2.Length, Allocator.Persistent);
            RefNormal = new NativeArray<float3>(ParticleCount, Allocator.Persistent);
        }

        /// <summary>
        /// Takes a reference shape (world positions per particle; the garment as skinned, or the drape re-skinned) and
        /// computes the rest lengths, rest angles, attach rests, the reference normals and the mean edge from it.
        /// </summary>
        public void SetReference(NativeArray<float3> world)
        {
            if (world.Length != ParticleCount) throw new ArgumentException("reference: " + world.Length + " positions for " + ParticleCount + " particles");
            if (world != Reference) NativeArray<float3>.Copy(world, Reference);
            MinTearRestCache = float.NaN;
            var mean = new NativeArray<double>(1, Allocator.TempJob);
            try
            {
                new RestJob
                {
                    X = Reference, Edges = Edges, Bends = Bends, Attach = Attach, Distance2 = Distance2, Triangles = Triangles,
                    EdgeRest = EdgeRest, BendRest = BendRest, AttachRest = AttachRest, Distance2Rest = Distance2Rest, RefNormal = RefNormal, Mean = mean,
                }.Run();
                MeanEdge = (float)mean[0];
            }
            finally { mean.Dispose(); }
        }

        public void Dispose()
        {
            void D<T>(ref NativeArray<T> a) where T : struct { if (a.IsCreated) a.Dispose(); a = default; }
            D(ref RenderToParticle); D(ref ParticleVertex); D(ref BindPosition); D(ref BoneIndex); D(ref BoneWeight); D(ref Island); D(ref BuildFlags);
            D(ref Reference); D(ref RefNormal); D(ref Parent); D(ref Triangles); D(ref Edges); D(ref EdgeRest); D(ref Bends); D(ref BendRest);
            D(ref Attach); D(ref AttachRest); D(ref Distance2); D(ref Distance2Rest); D(ref RingStart); D(ref Ring); D(ref ExclStart); D(ref Excl);
            EdgeBatches.Dispose(); BendBatches.Dispose(); AttachBatches.Dispose(); Distance2Batches.Dispose();
            EdgeBatches = BendBatches = AttachBatches = Distance2Batches = default;
        }

        /// <summary>Native bytes the graph holds.</summary>
        public long Bytes
        {
            get
            {
                long b = 0;
                void A<T>(NativeArray<T> a, int size) where T : struct { if (a.IsCreated) b += (long)a.Length * size; }
                A(RenderToParticle, 4); A(ParticleVertex, 4); A(BindPosition, 12); A(BoneIndex, 16); A(BoneWeight, 16); A(Island, 4); A(BuildFlags, 1);
                A(Reference, 12); A(RefNormal, 12); A(Parent, 4); A(Triangles, 12); A(Edges, 8); A(EdgeRest, 4); A(Bends, 16); A(BendRest, 4);
                A(Attach, 8); A(AttachRest, 4); A(Distance2, 8); A(Distance2Rest, 4); A(RingStart, 4); A(Ring, 4); A(ExclStart, 4); A(Excl, 4);
                foreach (var bt in new[] { EdgeBatches, BendBatches, AttachBatches, Distance2Batches }) { A(bt.Order, 4); A(bt.Start, 4); }
                return b;
            }
        }

        // ------------------------------------------------------------ colouring

        /// <summary>Greedy colouring in constraint-index order (each constraint takes the lowest colour none of its particles has).</summary>
        public static ClothBatches Colour(NativeArray<int2> c, int particles)
        {
            var b = new ClothBatches();
            var order = new NativeArray<int>(c.Length, Allocator.Persistent);
            var start = new NativeList<int>(16, Allocator.TempJob);
            try
            {
                new ColourJob2 { C = c, Particles = particles, Order = order, Start = start }.Run();
                b.Order = order;
                b.Start = start.ToArray(Allocator.Persistent);
            }
            finally { start.Dispose(); }
            return b;
        }

        public static ClothBatches Colour(NativeArray<int4> c, int particles)
        {
            var b = new ClothBatches();
            var order = new NativeArray<int>(c.Length, Allocator.Persistent);
            var start = new NativeList<int>(16, Allocator.TempJob);
            try
            {
                new ColourJob4 { C = c, Particles = particles, Order = order, Start = start }.Run();
                b.Order = order;
                b.Start = start.ToArray(Allocator.Persistent);
            }
            finally { start.Dispose(); }
            return b;
        }

        /// <summary>The colouring of constraints given by their particles (up to four; -1 = none), shared by both forms.</summary>
        internal static void ColourCore(NativeArray<int4> parts, int particles, NativeArray<int> order, NativeList<int> start)
        {
            int m = parts.Length;
            int words = 1;
            var masks = new NativeList<ulong>(math.max(1, particles), Allocator.Temp);
            masks.Resize(math.max(1, particles), NativeArrayOptions.ClearMemory);
            var colour = new NativeArray<int>(m, Allocator.Temp);
            int colours = 0;
            for (int c = 0; c < m; c++)
            {
                int4 p = parts[c];
                int k = -1;
                for (int w = 0; w < words && k < 0; w++)
                {
                    ulong used = 0;
                    for (int t = 0; t < 4; t++) { int q = p[t]; if (q >= 0) used |= masks[q * words + w]; }
                    if (used != ulong.MaxValue) k = w * 64 + math.tzcnt(~used);
                }
                if (k < 0)
                {
                    // grow every particle's mask by one word
                    int nw = words + 1;
                    var grown = new NativeList<ulong>(particles * nw, Allocator.Temp);
                    grown.Resize(math.max(1, particles) * nw, NativeArrayOptions.ClearMemory);
                    for (int q = 0; q < particles; q++) for (int w = 0; w < words; w++) grown[q * nw + w] = masks[q * words + w];
                    masks.Dispose();
                    masks = grown;
                    k = words * 64;
                    words = nw;
                }
                for (int t = 0; t < 4; t++) { int q = p[t]; if (q >= 0) masks[q * words + (k >> 6)] |= 1UL << (k & 63); }
                colour[c] = k;
                if (k + 1 > colours) colours = k + 1;
            }
            var count = new NativeArray<int>(colours + 1, Allocator.Temp);
            for (int c = 0; c < m; c++) count[colour[c] + 1]++;
            start.Clear();
            start.Add(0);
            for (int k = 0; k < colours; k++) { count[k + 1] += count[k]; start.Add(count[k + 1]); }
            var fill = new NativeArray<int>(colours, Allocator.Temp);
            for (int c = 0; c < m; c++) { int k = colour[c]; order[count[k] + fill[k]] = c; fill[k]++; }
            masks.Dispose(); colour.Dispose(); count.Dispose(); fill.Dispose();
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ColourJob2 : IJob
        {
            [ReadOnly] public NativeArray<int2> C;
            public int Particles;
            public NativeArray<int> Order;
            public NativeList<int> Start;
            public void Execute()
            {
                var p = new NativeArray<int4>(C.Length, Allocator.Temp);
                for (int i = 0; i < C.Length; i++) p[i] = new int4(C[i].x, C[i].y, -1, -1);
                ColourCore(p, Particles, Order, Start);
                p.Dispose();
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ColourJob4 : IJob
        {
            [ReadOnly] public NativeArray<int4> C;
            public int Particles;
            public NativeArray<int> Order;
            public NativeList<int> Start;
            public void Execute() => ColourCore(C, Particles, Order, Start);
        }

        // ------------------------------------------------------------ the build job

        struct HalfEdge : IComparable<HalfEdge>
        {
            public int I, J, T, Opp;
            public int CompareTo(HalfEdge o) => I != o.I ? I.CompareTo(o.I) : J != o.J ? J.CompareTo(o.J) : T.CompareTo(o.T);
        }

        struct PairKey : IComparable<PairKey>
        {
            public int A, B;
            public int CompareTo(PairKey o) => A != o.A ? A.CompareTo(o.A) : B.CompareTo(o.B);
        }

        internal static float4x4 Blend(NativeArray<float4x4> skin, int4 bi, float4 w)
        {
            float4x4 m = float4x4.zero;
            for (int k = 0; k < 4; k++)
            {
                float wk = w[k];
                int b = bi[k];
                if (wk > 0f && b >= 0 && b < skin.Length) m += wk * skin[b];
            }
            return m;
        }

        /// <summary>A position skinned by a blended matrix (the form every kernel job uses, so the same input gives the same bits).</summary>
        internal static float3 Skin(NativeArray<float4x4> skin, int4 bi, float4 w, float3 p) => math.transform(Blend(skin, bi, w), p);

        /// <summary>(7.3) A caller's weld: one id per render vertex, dense and numbered by the lowest render vertex; else an ArgumentException.</summary>
        static void CheckWeld(NativeArray<int> weld, int vertices)
        {
            if (weld.Length != vertices) throw new ArgumentException("weld: " + weld.Length + " particle ids for " + vertices + " render vertices");
            int next = 0;
            for (int i = 0; i < weld.Length; i++)
            {
                int id = weld[i];
                if (id < 0 || id > next)
                    throw new ArgumentException("weld: render vertex " + i + " names particle " + id + "; the ids are numbered by the lowest render vertex (the next new one is " + next + ")");
                if (id == next) next++;
            }
        }

        static int Find(NativeArray<int> parent, int i)
        {
            while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; }
            return i;
        }

        static void Union(NativeArray<int> parent, int a, int b)
        {
            int ra = Find(parent, a), rb = Find(parent, b);
            if (ra == rb) return;
            if (ra < rb) parent[rb] = ra; else parent[ra] = rb;
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct BuildJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Vertices;
            [ReadOnly] public NativeArray<int> Indices;
            [ReadOnly] public NativeArray<int4> BoneIndexIn;
            [ReadOnly] public NativeArray<float4> BoneWeightIn;
            [ReadOnly] public NativeArray<float4x4> Skin;
            public bool SeamWeld, InnerFaces, IslandAttach;
            public float SeamWeldDistance, IslandAttachRange;
            // (7.3) the caller's weld and island attachments (empty when not used)
            public bool UseWeld, UseAttach;
            [ReadOnly] public NativeArray<int> WeldIn;
            [ReadOnly] public NativeArray<int2> AttachIn;
            public NativeArray<int> RenderToParticle;
            public NativeList<int> ParticleVertex;
            public NativeList<float3> Bind, Reference;
            public NativeList<int4> PBone;
            public NativeList<float4> PWeight;
            public NativeList<int3> Tris;
            public NativeList<int2> Edges;
            public NativeList<int4> Bends;
            public NativeList<int2> Attach;
            public NativeList<int> Island;
            public NativeList<byte> Flags;
            public NativeList<int> RingStart, Ring;
            public NativeArray<int> Counts;

            public void Execute()
            {
                int nv = Vertices.Length;
                // 1. exact weld (equal positions; -0 counts as 0)
                var map = new NativeParallelHashMap<int3, int>(math.max(1, nv), Allocator.Temp);
                var first = new NativeList<int>(nv, Allocator.Temp);
                var r2p0 = new NativeArray<int>(nv, Allocator.Temp);
                for (int v = 0; v < nv && !UseWeld; v++)
                {
                    float3 p = Vertices[v];
                    p = math.select(p, float3.zero, p == 0f);
                    int3 key = math.asint(p);
                    if (!map.TryGetValue(key, out int id)) { id = first.Length; map.Add(key, id); first.Add(v); }
                    r2p0[v] = id;
                }
                // (7.3) the caller's weld instead: render vertex v is particle WeldIn[v] (ids numbered by the lowest render vertex, checked by Build)
                for (int v = 0; v < nv && UseWeld; v++)
                {
                    int id = WeldIn[v];
                    if (id == first.Length) first.Add(v);
                    r2p0[v] = id;
                }
                int n0 = first.Length;
                Counts[0] = n0;
                // 2. seam weld: particles within the distance merged (connected sets keep their lowest index)
                var parent = new NativeArray<int>(math.max(1, n0), Allocator.Temp);
                for (int i = 0; i < n0; i++) parent[i] = i;
                if (SeamWeld && !UseWeld && n0 > 1 && SeamWeldDistance > 0f)
                {
                    float inv = 1f / SeamWeldDistance, d2 = SeamWeldDistance * SeamWeldDistance;
                    var cells = new NativeParallelMultiHashMap<int3, int>(n0, Allocator.Temp);
                    for (int i = 0; i < n0; i++)
                    {
                        float3 p = Vertices[first[i]];
                        int3 c = (int3)math.floor(p * inv);
                        for (int dz = -1; dz <= 1; dz++)
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                {
                                    if (!cells.TryGetFirstValue(c + new int3(dx, dy, dz), out int j, out var it)) continue;
                                    do { if (math.distancesq(p, Vertices[first[j]]) <= d2) Union(parent, i, j); }
                                    while (cells.TryGetNextValue(out j, ref it));
                                }
                        cells.Add(c, i);
                    }
                    cells.Dispose();
                }
                var newIndex = new NativeArray<int>(math.max(1, n0), Allocator.Temp);
                int n = 0;
                for (int i = 0; i < n0; i++)
                {
                    int r = Find(parent, i);
                    if (r == i) { newIndex[i] = n++; ParticleVertex.Add(first[i]); }
                }
                for (int i = 0; i < n0; i++) newIndex[i] = newIndex[Find(parent, i)];
                Counts[1] = n0 - n;
                for (int v = 0; v < nv; v++) RenderToParticle[v] = newIndex[r2p0[v]];
                // 3. particle data and the reference shape (skinned with the given matrices)
                for (int i = 0; i < n; i++)
                {
                    int v = ParticleVertex[i];
                    float3 b = Vertices[v];
                    Bind.Add(b);
                    PBone.Add(BoneIndexIn[v]);
                    PWeight.Add(BoneWeightIn[v]);
                    Reference.Add(ClothGraph.Skin(Skin, BoneIndexIn[v], BoneWeightIn[v], b));
                    Flags.Add(0);
                    Island.Add(-1);
                }
                // 4. triangles: degenerate ones and repeats (either winding) dropped
                int nt = Indices.Length / 3;
                var seen = new NativeParallelHashSet<int3>(math.max(1, nt), Allocator.Temp);
                int degenerate = 0, inner = 0;
                for (int t = 0; t < nt; t++)
                {
                    int a = RenderToParticle[Indices[3 * t]], b = RenderToParticle[Indices[3 * t + 1]], c = RenderToParticle[Indices[3 * t + 2]];
                    if (a == b || b == c || a == c) { degenerate++; continue; }
                    float area = 0.5f * math.length(math.cross(Bind[b] - Bind[a], Bind[c] - Bind[a]));
                    if (!(area >= 1e-12f)) { degenerate++; continue; }
                    if (InnerFaces)
                    {
                        int lo = math.min(a, math.min(b, c)), hi = math.max(a, math.max(b, c)), mid = a + b + c - lo - hi;
                        if (!seen.Add(new int3(lo, mid, hi))) { inner++; continue; }
                    }
                    Tris.Add(new int3(a, b, c));
                }
                Counts[2] = degenerate;
                Counts[3] = inner;
                // 5. edges (sorted by particle pair) and interior edges with their two opposite particles
                int kt = Tris.Length;
                var he = new NativeArray<HalfEdge>(kt * 3, Allocator.Temp);
                for (int t = 0; t < kt; t++)
                {
                    int3 f = Tris[t];
                    he[3 * t] = new HalfEdge { I = math.min(f.x, f.y), J = math.max(f.x, f.y), T = t, Opp = f.z };
                    he[3 * t + 1] = new HalfEdge { I = math.min(f.y, f.z), J = math.max(f.y, f.z), T = t, Opp = f.x };
                    he[3 * t + 2] = new HalfEdge { I = math.min(f.z, f.x), J = math.max(f.z, f.x), T = t, Opp = f.y };
                }
                he.Sort();
                for (int s = 0; s < he.Length;)
                {
                    int e = s;
                    while (e < he.Length && he[e].I == he[s].I && he[e].J == he[s].J) e++;
                    Edges.Add(new int2(he[s].I, he[s].J));
                    if (e - s == 2) Bends.Add(new int4(he[s].I, he[s].J, he[s].Opp, he[s + 1].Opp));
                    s = e;
                }
                he.Dispose();
                // 6. stray particles (in no kept triangle)
                var inTri = new NativeArray<byte>(math.max(1, n), Allocator.Temp);
                for (int t = 0; t < kt; t++) { int3 f = Tris[t]; inTri[f.x] = 1; inTri[f.y] = 1; inTri[f.z] = 1; }
                int stray = 0;
                for (int i = 0; i < n; i++) if (inTri[i] == 0) { Flags[i] = ClothFlags.Stray; stray++; }
                Counts[4] = stray;
                // 7. one-ring
                var deg = new NativeArray<int>(n + 1, Allocator.Temp);
                for (int e = 0; e < Edges.Length; e++) { deg[Edges[e].x]++; deg[Edges[e].y]++; }
                RingStart.Add(0);
                for (int i = 0; i < n; i++) RingStart.Add(RingStart[i] + deg[i]);
                Ring.Resize(RingStart[n], NativeArrayOptions.ClearMemory);
                var fill = new NativeArray<int>(math.max(1, n), Allocator.Temp);
                for (int e = 0; e < Edges.Length; e++)
                {
                    int2 ed = Edges[e];
                    Ring[RingStart[ed.x] + fill[ed.x]++] = ed.y;
                    Ring[RingStart[ed.y] + fill[ed.y]++] = ed.x;
                }
                for (int i = 0; i < n; i++)
                {
                    int s0 = RingStart[i], s1 = RingStart[i + 1];
                    for (int a = s0 + 1; a < s1; a++)
                    {
                        int key = Ring[a], b = a - 1;
                        while (b >= s0 && Ring[b] > key) { Ring[b + 1] = Ring[b]; b--; }
                        Ring[b + 1] = key;
                    }
                }
                deg.Dispose(); fill.Dispose();
                // 8. islands over kept triangles; every island but the largest attached to its nearest particle of another island
                for (int i = 0; i < n; i++) parent[i] = i;
                for (int t = 0; t < kt; t++) { int3 f = Tris[t]; Union(parent, f.x, f.y); Union(parent, f.y, f.z); }
                var rootId = new NativeArray<int>(math.max(1, n), Allocator.Temp);
                for (int i = 0; i < n; i++) rootId[i] = -1;
                var size = new NativeList<int>(16, Allocator.Temp);
                for (int i = 0; i < n; i++)
                {
                    if (inTri[i] == 0) continue;
                    int r = Find(parent, i);
                    if (rootId[r] < 0) { rootId[r] = size.Length; size.Add(0); }
                    Island[i] = rootId[r];
                    size[rootId[r]] = size[rootId[r]] + 1;
                }
                int islands = size.Length, largest = 0;
                for (int k = 1; k < islands; k++) if (size[k] > size[largest]) largest = k;
                Counts[5] = islands;
                Counts[6] = islands > 0 ? largest : -1;
                if (UseAttach)
                {
                    // (7.3) the caller's island attachments: sorted and deduplicated as the proximity's are; the first particle of a pair flagged attached
                    var given = new NativeList<PairKey>(math.max(1, AttachIn.Length), Allocator.Temp);
                    int skipped = 0;
                    for (int k = 0; k < AttachIn.Length; k++)
                    {
                        int2 q = AttachIn[k];
                        if (q.x < 0 || q.y < 0 || q.x >= n || q.y >= n || q.x == q.y || Island[q.x] < 0 || Island[q.y] < 0) { skipped++; continue; }
                        given.Add(new PairKey { A = math.min(q.x, q.y), B = math.max(q.x, q.y) });
                        Flags[q.x] = (byte)(Flags[q.x] | ClothFlags.IslandAttached);
                    }
                    var ga = given.AsArray();
                    ga.Sort();
                    for (int k = 0; k < ga.Length; k++)
                        if (k == 0 || ga[k].A != ga[k - 1].A || ga[k].B != ga[k - 1].B) Attach.Add(new int2(ga[k].A, ga[k].B));
                    given.Dispose();
                    Counts[7] = skipped;
                }
                else if (IslandAttach && islands > 1 && IslandAttachRange > 0f)
                {
                    float inv = 1f / IslandAttachRange, r2 = IslandAttachRange * IslandAttachRange;
                    var cells = new NativeParallelMultiHashMap<int3, int>(n, Allocator.Temp);
                    for (int i = 0; i < n; i++) if (Island[i] >= 0) cells.Add((int3)math.floor(Reference[i] * inv), i);
                    var pairs = new NativeList<PairKey>(64, Allocator.Temp);
                    for (int i = 0; i < n; i++)
                    {
                        int isl = Island[i];
                        if (isl < 0 || isl == largest) continue;
                        float3 p = Reference[i];
                        int3 c = (int3)math.floor(p * inv);
                        int best = -1; float bd = float.MaxValue;
                        for (int dz = -1; dz <= 1; dz++)
                            for (int dy = -1; dy <= 1; dy++)
                                for (int dx = -1; dx <= 1; dx++)
                                {
                                    if (!cells.TryGetFirstValue(c + new int3(dx, dy, dz), out int j, out var it)) continue;
                                    do
                                    {
                                        if (Island[j] == isl) continue;
                                        float d = math.distancesq(p, Reference[j]);
                                        if (d <= r2 && (d < bd || (d == bd && j < best))) { bd = d; best = j; }
                                    }
                                    while (cells.TryGetNextValue(out j, ref it));
                                }
                        if (best >= 0)
                        {
                            pairs.Add(new PairKey { A = math.min(i, best), B = math.max(i, best) });
                            Flags[i] = (byte)(Flags[i] | ClothFlags.IslandAttached);
                        }
                    }
                    var pa = pairs.AsArray();
                    pa.Sort();
                    for (int k = 0; k < pa.Length; k++)
                        if (k == 0 || pa[k].A != pa[k - 1].A || pa[k].B != pa[k - 1].B) Attach.Add(new int2(pa[k].A, pa[k].B));
                    pairs.Dispose();
                    cells.Dispose();
                }
                map.Dispose(); first.Dispose(); r2p0.Dispose(); parent.Dispose(); newIndex.Dispose(); seen.Dispose(); inTri.Dispose(); rootId.Dispose(); size.Dispose();
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct RestJob : IJob
        {
            [ReadOnly] public NativeArray<float3> X;
            [ReadOnly] public NativeArray<int2> Edges, Attach, Distance2;
            [ReadOnly] public NativeArray<int4> Bends;
            [ReadOnly] public NativeArray<int3> Triangles;
            public NativeArray<float> EdgeRest, BendRest, AttachRest, Distance2Rest;
            public NativeArray<float3> RefNormal;
            public NativeArray<double> Mean;

            public void Execute()
            {
                double sum = 0;
                for (int e = 0; e < Edges.Length; e++) { float l = math.distance(X[Edges[e].x], X[Edges[e].y]); EdgeRest[e] = l; sum += l; }
                Mean[0] = Edges.Length > 0 ? sum / Edges.Length : 0.0;
                for (int b = 0; b < Bends.Length; b++)
                {
                    int4 q = Bends[b];
                    BendRest[b] = ClothMath.DihedralAngle(X[q.x], X[q.y], X[q.z], X[q.w], out float a) ? a : math.PI;
                }
                for (int k = 0; k < Attach.Length; k++) AttachRest[k] = math.distance(X[Attach[k].x], X[Attach[k].y]);
                for (int k = 0; k < Distance2.Length; k++) Distance2Rest[k] = math.distance(X[Distance2[k].x], X[Distance2[k].y]);
                ClothPorts.AreaNormals(X, Triangles, RefNormal);
            }
        }
    }
}
