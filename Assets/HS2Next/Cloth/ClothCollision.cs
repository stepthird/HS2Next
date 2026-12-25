// What a solve collides with: fields (the posed body's, an item's mesh field), shapes (fitted capsules and spheres, PhysX
// parts, boxes, plugin colliders, other characters), the floor's height patch and the surface of the lower layers. The
// runtime fills it; the solver only reads it.
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    public sealed class ClothCollision : IDisposable
    {
        public NativeList<ClothFieldDesc> Fields;
        public NativeList<ClothShape> Shapes;
        public ClothFloorDesc Floor;
        public NativeList<float> FloorHeights;
        /// <summary>The lower layers' surface: positions, triangles, each triangle's outward normal (away from the wearer's own body).</summary>
        public NativeList<float3> LayerPositions;
        public NativeList<int3> LayerTriangles;
        public NativeList<float3> LayerOutward;
        /// <summary>The layer surface's spatial hash, held for the jobs: [0] bucket starts (mask + 2 entries), [1] entries;
        /// the entries' cells; <see cref="LayerInfo"/> [0] cell size, [1] the bucket mask.</summary>
        public NativeArray<UnsafeList<int>> LayerHash;
        public NativeArray<UnsafeList<int3>> LayerHashCell;
        public NativeArray<float> LayerInfo;

        public ClothCollision()
        {
            Fields = new NativeList<ClothFieldDesc>(2, Allocator.Persistent);
            Shapes = new NativeList<ClothShape>(32, Allocator.Persistent);
            FloorHeights = new NativeList<float>(1, Allocator.Persistent);
            LayerPositions = new NativeList<float3>(16, Allocator.Persistent);
            LayerTriangles = new NativeList<int3>(16, Allocator.Persistent);
            LayerOutward = new NativeList<float3>(16, Allocator.Persistent);
            LayerHash = new NativeArray<UnsafeList<int>>(2, Allocator.Persistent);
            var st = new UnsafeList<int>(2, Allocator.Persistent);
            st.Resize(2, NativeArrayOptions.ClearMemory);
            LayerHash[0] = st;
            LayerHash[1] = new UnsafeList<int>(2, Allocator.Persistent);
            LayerHashCell = new NativeArray<UnsafeList<int3>>(1, Allocator.Persistent);
            LayerHashCell[0] = new UnsafeList<int3>(2, Allocator.Persistent);
            LayerInfo = new NativeArray<float>(2, Allocator.Persistent);
            LayerInfo[0] = 1f;
        }

        /// <summary>Adds a field placed in the world by <paramref name="fieldToWorld"/> (identity for a body field), standing
        /// still unless <paramref name="prevFieldToWorld"/> differs. <paramref name="body"/>: the character's own posed body
        /// (the relative contact applies); false for another field (an item's mesh field).</summary>
        public void AddField(BodyField f, float4x4 fieldToWorld, float4x4? prevFieldToWorld = null, bool body = true)
        {
            var d = f.Desc(fieldToWorld, prevFieldToWorld ?? fieldToWorld);
            d.Body = body ? 1 : 0;
            Fields.Add(d);
        }

        public void AddShape(ClothShape s) => Shapes.Add(s);

        /// <summary>A height grid: node (i, k) at (origin.x + i cell, origin.y + k cell), heights x fastest.</summary>
        public void SetFloor(float2 origin, float cell, int2 dims, float[] heights)
        {
            Floor = new ClothFloorDesc { On = true, Origin = origin, Cell = cell, Dims = dims };
            FloorHeights.Clear();
            foreach (var h in heights) FloorHeights.Add(h);
        }

        /// <summary>A flat floor at height <paramref name="y"/> everywhere.</summary>
        public void SetFloorPlane(float y) => SetFloor(new float2(-1e6f, -1e6f), 2e6f, new int2(1, 1), new[] { y });

        public void ClearFloor() { Floor = default; FloorHeights.Clear(); }

        /// <summary>
        /// The surface of the lower layers as it stands now: each lower instance's positions and triangles concatenated; each
        /// triangle's outward normal turned away from the wearer's body by its body field (fields with Body set) or, where
        /// none reaches, the nearest of its own body shapes (the first <paramref name="bodyShapes"/> shapes); other fields and
        /// shapes are not consulted, and with neither the triangle keeps its winding. Then the spatial hash of the triangles
        /// (cells of twice their mean edge, at least the gap plus the depth).
        /// </summary>
        public void SetLayers(ClothGraph[] graphs, ClothState[] states, float gap, float depth, int bodyShapes)
        {
            LayerPositions.Clear(); LayerTriangles.Clear(); LayerOutward.Clear();
            for (int k = 0; k < graphs.Length; k++)
            {
                int off = LayerPositions.Length;
                LayerPositions.AddRange(states[k].X);
                foreach (var t in graphs[k].Triangles) LayerTriangles.Add(t + off);
            }
            LayerOutward.Resize(LayerTriangles.Length, NativeArrayOptions.ClearMemory);
            new LayerJob
            {
                Positions = LayerPositions.AsArray(), Triangles = LayerTriangles.AsArray(), Outward = LayerOutward.AsArray(),
                Fields = Fields.AsArray(), Shapes = Shapes.AsArray(), BodyShapes = math.clamp(bodyShapes, 0, Shapes.Length),
                Reach = gap + depth,
                Hash = LayerHash, HashCell = LayerHashCell, Info = LayerInfo,
            }.Run();
        }

        public void ClearLayers()
        {
            LayerPositions.Clear(); LayerTriangles.Clear(); LayerOutward.Clear();
            var st = LayerHash[0]; st.Resize(2, NativeArrayOptions.ClearMemory); st[0] = 0; st[1] = 0; LayerHash[0] = st;
            var en = LayerHash[1]; en.Clear(); LayerHash[1] = en;
            var ce = LayerHashCell[0]; ce.Clear(); LayerHashCell[0] = ce;
            LayerInfo[0] = 1f; LayerInfo[1] = 0f;
        }

        /// <summary>Takes the shapes off, keeping fields, floor and layers.</summary>
        public void ClearShapes() => Shapes.Clear();

        public void ClearFields() => Fields.Clear();

        public void Dispose()
        {
            Fields.Dispose(); Shapes.Dispose(); FloorHeights.Dispose();
            LayerPositions.Dispose(); LayerTriangles.Dispose(); LayerOutward.Dispose();
            for (int k = 0; k < LayerHash.Length; k++) LayerHash[k].Dispose();
            LayerHash.Dispose();
            LayerHashCell[0].Dispose(); LayerHashCell.Dispose();
            LayerInfo.Dispose();
        }

        /// <summary>The hash bucket of a cell (shared by the self-collision and the layer hashes).</summary>
        internal static int Bucket(int3 c, int mask) => (int)(math.hash(c) & (uint)mask);

        /// <summary>
        /// Fills a cell hash of triangles (each in every cell its box, grown by <paramref name="grow"/>, touches; at most 32 cells
        /// per axis): Start has mask + 2 entries, the entries of bucket b are Entry[Start[b] .. Start[b + 1]) in triangle
        /// order. The same code builds the self-collision hash each substep and the layer hash.
        /// </summary>
        internal static void BuildTriangleHash(NativeArray<float3> x, NativeArray<int3> tris, float cell, float grow,
                                               ref UnsafeList<int> start, ref UnsafeList<int> entry, ref UnsafeList<int3> entryCell, out int mask)
        {
            int nt = tris.Length;
            int size = 64;
            while (size < nt * 2 && size < (1 << 22)) size <<= 1;
            mask = size - 1;
            start.Resize(size + 1, NativeArrayOptions.ClearMemory);
            for (int i = 0; i <= size; i++) start[i] = 0;
            float inv = 1f / cell;
            int total = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                if (pass == 1)
                {
                    // prefix sums: start[b] = first entry of bucket b; start[size] = total
                    int run = 0;
                    for (int b = 0; b < size; b++) { int c = start[b]; start[b] = run; run += c; }
                    start[size] = run;
                    total = run;
                    entry.Resize(math.max(1, total), NativeArrayOptions.UninitializedMemory);
                    entryCell.Resize(math.max(1, total), NativeArrayOptions.UninitializedMemory);
                }
                var fill = pass == 1 ? new NativeArray<int>(size, Allocator.Temp) : default;
                for (int t = 0; t < nt; t++)
                {
                    int3 f = tris[t];
                    float3 a = x[f.x], b = x[f.y], c = x[f.z];
                    float3 lo = math.min(a, math.min(b, c)) - grow, hi = math.max(a, math.max(b, c)) + grow;
                    int3 c0 = (int3)math.floor(lo * inv), c1 = (int3)math.floor(hi * inv);
                    c1 = math.min(c1, c0 + 31);
                    for (int cz = c0.z; cz <= c1.z; cz++)
                        for (int cy = c0.y; cy <= c1.y; cy++)
                            for (int cx = c0.x; cx <= c1.x; cx++)
                            {
                                int3 cc = new int3(cx, cy, cz);
                                int bk = Bucket(cc, mask);
                                if (pass == 0) start[bk] = start[bk] + 1;
                                else
                                {
                                    int at = start[bk] + fill[bk];
                                    fill[bk] = fill[bk] + 1;
                                    entry[at] = t;
                                    entryCell[at] = cc;
                                }
                            }
                }
                if (pass == 1) fill.Dispose();
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct LayerJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<int3> Triangles;
            public NativeArray<float3> Outward;
            [ReadOnly] public NativeArray<ClothFieldDesc> Fields;
            [ReadOnly] public NativeArray<ClothShape> Shapes;
            /// <summary>The number of leading entries of Shapes that are the wearer's own body.</summary>
            public int BodyShapes;
            public float Reach;
            public NativeArray<UnsafeList<int>> Hash;
            public NativeArray<UnsafeList<int3>> HashCell;
            public NativeArray<float> Info;

            public void Execute()
            {
                double sum = 0; int ne = 0;
                for (int t = 0; t < Triangles.Length; t++)
                {
                    int3 f = Triangles[t];
                    float3 a = Positions[f.x], b = Positions[f.y], c = Positions[f.z];
                    sum += math.distance(a, b) + math.distance(b, c) + math.distance(c, a); ne += 3;
                    float3 n = math.cross(b - a, c - a);
                    float l = math.length(n);
                    n = l > 1e-20f ? n / l : new float3(0f, 1f, 0f);
                    float3 centre = (a + b + c) / 3f;
                    float3 hint = float3.zero;
                    bool have = false;
                    for (int k = 0; k < Fields.Length && !have; k++)
                    {
                        if (Fields[k].Body == 0) continue;
                        if (ClothMath.SampleWorld(Fields[k], centre, out _, out float3 g) && math.lengthsq(g) > 1e-20f) { hint = g; have = true; }
                    }
                    if (!have && BodyShapes > 0)
                    {
                        float best = float.MaxValue;
                        for (int k = 0; k < BodyShapes; k++)
                        {
                            float d = ClothMath.ShapeDistance(Shapes[k], centre, out float3 sn);
                            if (d < best) { best = d; hint = sn; have = true; }
                        }
                    }
                    if (have && math.dot(n, hint) < 0f) n = -n;
                    Outward[t] = n;
                }
                float cell = ne > 0 ? (float)(2.0 * sum / ne) : 1f;
                cell = math.max(cell, Reach);
                if (!(cell > 0f)) cell = 1f;
                Info[0] = cell;
                var start = Hash[0]; var entry = Hash[1]; var entryCell = HashCell[0];
                BuildTriangleHash(Positions, Triangles, cell, Reach, ref start, ref entry, ref entryCell, out int mask);
                Hash[0] = start; Hash[1] = entry; HashCell[0] = entryCell;
                Info[1] = mask;
            }
        }
    }
}
