// Inner flaps: the triangles of a garment that hang inside it, facing the body. A triangle's direction is the sum of its
// three render vertices' normals skinned with the pose's matrices (its face normal when the sum vanishes); it is a candidate
// when that direction points into the body (its dot with the body field's gradient at the centroid is negative; a centroid
// off the field's band is none). Candidates with an open edge (an edge of one triangle) or a fold edge (another triangle on
// the edge whose direction has a dot of at most -0.5 with its own) are seeds; every candidate connected to a seed through
// shared edges of candidates is a flap. A connected group of at most 64 kept triangles beside the flaps goes with them (the
// residue). When more than 75 % of the triangles would go, nothing goes. Adjacency is by particles (the graph's weld), so a
// split of render vertices at a UV seam is no open edge; degenerate triangles and triangles repeating another's particles
// (7.1's inner faces) are never removed and never neighbours. One Burst job.
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>What the flap classifier found.</summary>
    public struct ClothFlapsResult
    {
        /// <summary>The mesh's triangles (every submesh, in submesh order).</summary>
        public int Triangles;
        /// <summary>Degenerate or repeating triangles (never removed).</summary>
        public int Excluded;
        /// <summary>Triangles facing the body.</summary>
        public int Candidates;
        /// <summary>Candidates with an open or a fold edge.</summary>
        public int Seeds;
        /// <summary>Candidates connected to a seed.</summary>
        public int Flaps;
        /// <summary>Kept triangles in groups of at most 64 beside the flaps.</summary>
        public int Residue;
        /// <summary>Triangles marked removed (flaps + residue; 0 when too many).</summary>
        public int Removed;
        /// <summary>More than the allowed share would go: nothing is removed.</summary>
        public bool TooMany;
        /// <summary>(flaps + residue) / triangles.</summary>
        public float Share;
        public double Ms;
    }

    public static class ClothFlaps
    {
        /// <summary>Two triangles on an edge whose directions have a dot of at most this make a fold edge.</summary>
        public const float FoldDot = -0.5f;
        /// <summary>A kept group of at most this many triangles beside the flaps goes with them.</summary>
        public const int ResidueMax = 64;
        /// <summary>More than this share of the triangles: nothing is removed.</summary>
        public const float MaxShare = 0.75f;
        /// <summary>A direction sum shorter than this takes the face normal.</summary>
        public const float MinNormalSum = 1e-6f;

        /// <summary>
        /// Classifies the triangles of a garment's mesh. <paramref name="indices"/>: the mesh's triangles over every submesh in
        /// submesh order (render vertex triples); <paramref name="positions"/>: per particle of <paramref name="graph"/>, world
        /// (the garment as it stands, e.g. its drape skinned now); <paramref name="normals"/>, <paramref name="boneIndex"/>,
        /// <paramref name="boneWeight"/>: per render vertex, bind space; <paramref name="skinMatrices"/>: per bone, the pose's
        /// <c>localToWorldMatrix × bindpose</c>; <paramref name="bodyField"/>: the posed body's field (world).
        /// <paramref name="removed"/> (one byte per triangle) gets 1 for every triangle to remove (all 0 when too many).
        /// </summary>
        public static ClothFlapsResult Classify(ClothGraph graph, NativeArray<int> indices, NativeArray<float3> positions, NativeArray<float3> normals,
                                                NativeArray<int4> boneIndex, NativeArray<float4> boneWeight, NativeArray<float4x4> skinMatrices,
                                                in ClothFieldDesc bodyField, NativeArray<byte> removed)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int nt = indices.Length / 3;
            if (removed.Length != nt) throw new ArgumentException("flaps: " + removed.Length + " bytes for " + nt + " triangles");
            if (positions.Length != graph.ParticleCount) throw new ArgumentException("flaps: " + positions.Length + " positions for " + graph.ParticleCount + " particles");
            bool hasNormals = normals.IsCreated && normals.Length == graph.RenderVertexCount;
            var noNormals = hasNormals ? default : new NativeArray<float3>(0, Allocator.TempJob);
            var counts = new NativeArray<int>(8, Allocator.TempJob);
            try
            {
                new FlapsJob
                {
                    Indices = indices, RenderToParticle = graph.RenderToParticle, Positions = positions,
                    Normals = hasNormals ? normals : noNormals, HasNormals = hasNormals, BoneIndex = boneIndex, BoneWeight = boneWeight, Skin = skinMatrices,
                    Field = bodyField, Removed = removed, Counts = counts,
                }.Run();
                var r = new ClothFlapsResult
                {
                    Triangles = nt, Excluded = counts[0], Candidates = counts[1], Seeds = counts[2], Flaps = counts[3], Residue = counts[4],
                    Removed = counts[5], TooMany = counts[6] != 0,
                };
                r.Share = nt > 0 ? (float)((double)(r.Flaps + r.Residue) / nt) : 0f;
                r.Ms = sw.Elapsed.TotalMilliseconds;
                return r;
            }
            finally { counts.Dispose(); if (noNormals.IsCreated) noNormals.Dispose(); }
        }

        struct HalfEdge : IComparable<HalfEdge>
        {
            public int I, J, T;
            public int CompareTo(HalfEdge o) => I != o.I ? I.CompareTo(o.I) : J != o.J ? J.CompareTo(o.J) : T.CompareTo(o.T);
        }

        struct TriKey : IComparable<TriKey>
        {
            public int3 K;
            public int T;
            public int CompareTo(TriKey o) => K.x != o.K.x ? K.x.CompareTo(o.K.x) : K.y != o.K.y ? K.y.CompareTo(o.K.y) : K.z != o.K.z ? K.z.CompareTo(o.K.z) : T.CompareTo(o.T);
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct FlapsJob : IJob
        {
            [ReadOnly] public NativeArray<int> Indices, RenderToParticle;
            [ReadOnly] public NativeArray<float3> Positions, Normals;
            public bool HasNormals;
            [ReadOnly] public NativeArray<int4> BoneIndex;
            [ReadOnly] public NativeArray<float4> BoneWeight;
            [ReadOnly] public NativeArray<float4x4> Skin;
            public ClothFieldDesc Field;
            public NativeArray<byte> Removed;
            public NativeArray<int> Counts;

            float3 VertexNormal(int v)
            {
                if (!HasNormals) return float3.zero;
                float4x4 m = ClothGraph.Blend(Skin, BoneIndex[v], BoneWeight[v]);
                float3 n = math.rotate(m, Normals[v]);
                float l = math.length(n);
                return l > 1e-12f ? n / l : float3.zero;
            }

            public void Execute()
            {
                int nt = Indices.Length / 3;
                var tp = new NativeArray<int3>(math.max(1, nt), Allocator.Temp);
                // 0 eligible, 1 degenerate or repeating (never removed, never a neighbour)
                var excluded = new NativeArray<byte>(math.max(1, nt), Allocator.Temp);
                var dir = new NativeArray<float3>(math.max(1, nt), Allocator.Temp);
                // 0 kept, 1 candidate, 2 seed, 3 flap, 4 residue
                var state = new NativeArray<byte>(math.max(1, nt), Allocator.Temp);
                int nExcluded = 0;
                // particles of each triangle; degenerate ones out
                var keys = new NativeList<TriKey>(nt, Allocator.Temp);
                for (int t = 0; t < nt; t++)
                {
                    int a = RenderToParticle[Indices[3 * t]], b = RenderToParticle[Indices[3 * t + 1]], c = RenderToParticle[Indices[3 * t + 2]];
                    tp[t] = new int3(a, b, c);
                    if (a == b || b == c || a == c) { excluded[t] = 1; continue; }
                    int lo = math.min(a, math.min(b, c)), hi = math.max(a, math.max(b, c)), mid = a + b + c - lo - hi;
                    keys.Add(new TriKey { K = new int3(lo, mid, hi), T = t });
                }
                // triangles repeating another's particles: every copy out
                var ka = keys.AsArray();
                ka.Sort();
                for (int s = 0; s < ka.Length;)
                {
                    int e = s + 1;
                    while (e < ka.Length && ka[e].K.Equals(ka[s].K)) e++;
                    if (e - s > 1) for (int k = s; k < e; k++) excluded[ka[k].T] = 1;
                    s = e;
                }
                for (int t = 0; t < nt; t++) if (excluded[t] != 0) nExcluded++;
                // directions and candidates
                int nCand = 0;
                for (int t = 0; t < nt; t++)
                {
                    if (excluded[t] != 0) continue;
                    int3 f = tp[t];
                    float3 sum = VertexNormal(Indices[3 * t]) + VertexNormal(Indices[3 * t + 1]) + VertexNormal(Indices[3 * t + 2]);
                    float sl = math.length(sum);
                    float3 d;
                    if (sl >= MinNormalSum) d = sum / sl;
                    else
                    {
                        float3 fn = math.cross(Positions[f.y] - Positions[f.x], Positions[f.z] - Positions[f.x]);
                        float fl = math.length(fn);
                        d = fl > 1e-20f ? fn / fl : float3.zero;
                    }
                    dir[t] = d;
                    float3 centroid = (Positions[f.x] + Positions[f.y] + Positions[f.z]) / 3f;
                    if (!ClothMath.SampleWorld(Field, centroid, out _, out float3 g)) continue;
                    if (math.lengthsq(g) < 1e-24f) continue;
                    if (math.dot(d, g) < 0f) { state[t] = 1; nCand++; }
                }
                // edges by particle pairs
                var he = new NativeList<HalfEdge>(nt * 3, Allocator.Temp);
                for (int t = 0; t < nt; t++)
                {
                    if (excluded[t] != 0) continue;
                    int3 f = tp[t];
                    he.Add(new HalfEdge { I = math.min(f.x, f.y), J = math.max(f.x, f.y), T = t });
                    he.Add(new HalfEdge { I = math.min(f.y, f.z), J = math.max(f.y, f.z), T = t });
                    he.Add(new HalfEdge { I = math.min(f.z, f.x), J = math.max(f.z, f.x), T = t });
                }
                var ha = he.AsArray();
                ha.Sort();
                int nh = ha.Length;
                // each half-edge's group [GroupStart, GroupEnd) and each triangle's three half-edges
                var gStart = new NativeArray<int>(math.max(1, nh), Allocator.Temp);
                var gEnd = new NativeArray<int>(math.max(1, nh), Allocator.Temp);
                var triHe = new NativeArray<int>(math.max(1, nt * 3), Allocator.Temp);
                var triHeCount = new NativeArray<byte>(math.max(1, nt), Allocator.Temp);
                for (int s = 0; s < nh;)
                {
                    int e = s + 1;
                    while (e < nh && ha[e].I == ha[s].I && ha[e].J == ha[s].J) e++;
                    for (int k = s; k < e; k++) { gStart[k] = s; gEnd[k] = e; }
                    s = e;
                }
                for (int k = 0; k < nh; k++) { int t = ha[k].T; triHe[3 * t + triHeCount[t]] = k; triHeCount[t] = (byte)(triHeCount[t] + 1); }
                // seeds: candidates with an open edge or a fold edge
                int nSeed = 0;
                var queue = new NativeList<int>(64, Allocator.Temp);
                for (int t = 0; t < nt; t++)
                {
                    if (state[t] != 1) continue;
                    bool seed = false;
                    for (int k = 0; k < 3 && !seed; k++)
                    {
                        int h = triHe[3 * t + k];
                        int s = gStart[h], e = gEnd[h];
                        if (e - s == 1) { seed = true; break; }
                        for (int q = s; q < e; q++)
                        {
                            int o = ha[q].T;
                            if (o != t && math.dot(dir[t], dir[o]) <= FoldDot) { seed = true; break; }
                        }
                    }
                    if (seed) { state[t] = 2; nSeed++; queue.Add(t); }
                }
                // flaps: candidates connected to a seed through shared edges of candidates
                for (int qi = 0; qi < queue.Length; qi++)
                {
                    int t = queue[qi];
                    for (int k = 0; k < 3; k++)
                    {
                        int h = triHe[3 * t + k];
                        for (int q = gStart[h]; q < gEnd[h]; q++)
                        {
                            int o = ha[q].T;
                            if (state[o] == 1) { state[o] = 2; queue.Add(o); }
                        }
                    }
                }
                int nFlap = 0;
                for (int t = 0; t < nt; t++) if (state[t] == 2) { state[t] = 3; nFlap++; }
                // residue: groups of kept triangles (connected through kept triangles) of at most 64 that touch a flap
                int nResidue = 0;
                var comp = new NativeArray<int>(math.max(1, nt), Allocator.Temp);
                for (int t = 0; t < nt; t++) comp[t] = -1;
                var members = new NativeList<int>(64, Allocator.Temp);
                for (int t0 = 0; t0 < nt; t0++)
                {
                    if (excluded[t0] != 0 || state[t0] >= 3 || comp[t0] >= 0) continue;
                    members.Clear();
                    members.Add(t0);
                    comp[t0] = t0;
                    bool touches = false;
                    for (int mi = 0; mi < members.Length; mi++)
                    {
                        int t = members[mi];
                        for (int k = 0; k < 3; k++)
                        {
                            int h = triHe[3 * t + k];
                            for (int q = gStart[h]; q < gEnd[h]; q++)
                            {
                                int o = ha[q].T;
                                if (o == t) continue;
                                if (state[o] == 3) { touches = true; continue; }
                                if (comp[o] < 0) { comp[o] = t0; members.Add(o); }
                            }
                        }
                    }
                    if (touches && members.Length <= ResidueMax)
                        for (int mi = 0; mi < members.Length; mi++) { state[members[mi]] = 4; nResidue++; }
                }
                int nRemoved = nFlap + nResidue;
                bool tooMany = nt > 0 && (double)nRemoved / nt > MaxShare;
                for (int t = 0; t < nt; t++) Removed[t] = (byte)(!tooMany && state[t] >= 3 ? 1 : 0);
                Counts[0] = nExcluded; Counts[1] = nCand; Counts[2] = nSeed; Counts[3] = nFlap; Counts[4] = nResidue;
                Counts[5] = tooMany ? 0 : nRemoved; Counts[6] = tooMany ? 1 : 0;
                tp.Dispose(); excluded.Dispose(); dir.Dispose(); state.Dispose(); keys.Dispose(); he.Dispose(); gStart.Dispose(); gEnd.Dispose();
                triHe.Dispose(); triHeCount.Dispose(); queue.Dispose(); comp.Dispose(); members.Dispose();
            }
        }
    }
}
