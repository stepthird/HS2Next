// (7.4) A skinned field: one renderer's signed distance field baked once in its mesh space (the
// 7.1 baker with keepWeights: blend shapes at their weights, no skin matrices), each band node keeping the skin weights of its
// nearest surface point; a query maps a world point back into mesh space with the inverse of the blended skin matrix
// M(W) = sum_j w_j B_j (B_j = bone_j.localToWorld x bindpose_j, set once a frame) of the weights W of the node the point's
// previous mesh-space position fell in, and once more when the node of the new position holds other weights (at most two
// inverses; a point with no node yet starts from the weights of the nearest skinned sample vertex: up to 16 a bone, each placed by
// its own bone's matrix). The grid is block-sparse (8^3 blocks, a block beyond the band one value). The distance is the mesh-space
// distance over |M^-T g| (g the unit mesh-space gradient: the first-order world distance along the world normal M^-T g), the
// outward direction M^-T g normalised. A deformed distance field in the sense of Fisher and Lin (2001), carried by the skin.
using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>A band node's skin weights: four bone indices and their weights as 16-bit fractions summing to 65535 (largest first,
    /// ties to the lower bone). Equal weights are equal bytes.</summary>
    public struct SkinnedNodeWeights : IEquatable<SkinnedNodeWeights>
    {
        public ushort B0, B1, B2, B3, W0, W1, W2, W3;

        public int4 Bones => new int4(B0, B1, B2, B3);
        public float4 Weights => new float4(W0, W1, W2, W3) * (1f / 65535f);
        public bool IsZero => W0 == 0 && W1 == 0 && W2 == 0 && W3 == 0;

        /// <summary>All of the weight on one bone.</summary>
        public static SkinnedNodeWeights One(int bone) => new SkinnedNodeWeights { B0 = (ushort)math.clamp(bone, 0, 65535), W0 = 65535 };

        public bool Equals(SkinnedNodeWeights o) =>
            B0 == o.B0 && B1 == o.B1 && B2 == o.B2 && B3 == o.B3 && W0 == o.W0 && W1 == o.W1 && W2 == o.W2 && W3 == o.W3;

        public override bool Equals(object obj) => obj is SkinnedNodeWeights o && Equals(o);
        public override int GetHashCode() => (int)math.hash(new uint4((uint)B0 | ((uint)B1 << 16), (uint)B2 | ((uint)B3 << 16), (uint)W0 | ((uint)W1 << 16), (uint)W2 | ((uint)W3 << 16)));

        static void Add(ref FixedList64Bytes<int> bones, ref FixedList64Bytes<float> mass, int b, float w)
        {
            if (!(w > 0f) || b < 0) return;
            for (int k = 0; k < bones.Length; k++) if (bones[k] == b) { mass[k] = mass[k] + w; return; }
            bones.Add(b); mass.Add(w);
        }

        /// <summary>Three vertices' weights blended by barycentric coordinates: equal bones summed, the 4 largest kept (ties to the lower
        /// bone), renormalised, then stored as fractions of 65535 (each but the first floored, the first takes the rest).</summary>
        public static SkinnedNodeWeights Blend(int4 b0, float4 w0, float s0, int4 b1, float4 w1, float s1, int4 b2, float4 w2, float s2)
        {
            var bones = new FixedList64Bytes<int>();
            var mass = new FixedList64Bytes<float>();
            for (int k = 0; k < 4; k++) Add(ref bones, ref mass, b0[k], w0[k] * s0);
            for (int k = 0; k < 4; k++) Add(ref bones, ref mass, b1[k], w1[k] * s1);
            for (int k = 0; k < 4; k++) Add(ref bones, ref mass, b2[k], w2[k] * s2);
            // the 4 largest, largest first, ties to the lower bone (selection: at most 12 entries)
            var tb = new int4(-1); var tw = float4.zero;
            for (int r = 0; r < 4; r++)
            {
                int best = -1;
                for (int k = 0; k < bones.Length; k++)
                {
                    if (mass[k] < 0f) continue;
                    if (best < 0 || mass[k] > mass[best] || (mass[k] == mass[best] && bones[k] < bones[best])) best = k;
                }
                if (best < 0) break;
                tb[r] = bones[best]; tw[r] = mass[best];
                mass[best] = -1f;
            }
            float sum = tw.x + tw.y + tw.z + tw.w;
            if (!(sum > 0f)) return default;
            var o = new SkinnedNodeWeights();
            int q1 = tb.y >= 0 ? (int)math.floor(tw.y / sum * 65535f) : 0;
            int q2 = tb.z >= 0 ? (int)math.floor(tw.z / sum * 65535f) : 0;
            int q3 = tb.w >= 0 ? (int)math.floor(tw.w / sum * 65535f) : 0;
            int q0 = 65535 - q1 - q2 - q3;
            o.B0 = (ushort)math.clamp(tb.x, 0, 65535); o.W0 = (ushort)q0;
            if (tb.y >= 0) { o.B1 = (ushort)math.clamp(tb.y, 0, 65535); o.W1 = (ushort)q1; }
            if (tb.z >= 0) { o.B2 = (ushort)math.clamp(tb.z, 0, 65535); o.W2 = (ushort)q2; }
            if (tb.w >= 0) { o.B3 = (ushort)math.clamp(tb.w, 0, 65535); o.W3 = (ushort)q3; }
            return o;
        }
    }

    /// <summary>A block-sparse distance grid: blocks of 8^3 nodes, per block the index of its 512 values (x fastest) or -1 (+band) / -2 (-band).</summary>
    public struct SparseGridDesc
    {
        public float3 Origin;
        public int3 Dims;
        public float Voxel, Band;
        public int3 BlockDims;
        public UnsafeList<int> BlockIndex;
        public UnsafeList<float> BlockValues;
    }

    /// <summary>A skinned field as the solver reads it (no native container inside, so a list of them can go into a job).</summary>
    public struct SkinnedFieldDesc
    {
        /// <summary>The mesh-space grid (block-sparse).</summary>
        public SparseGridDesc Grid;
        public UnsafeList<int> WeightBase;
        public UnsafeList<ulong> WeightMask;
        public UnsafeList<SkinnedNodeWeights> NodeWeights;
        public UnsafeList<float4> BoneCentroids;
        /// <summary>Per bone up to 16 sample vertices (mesh space), their weights and the count per bone.</summary>
        public UnsafeList<float3> BoneSamples;
        public UnsafeList<SkinnedNodeWeights> BoneSampleWeights;
        public UnsafeList<int> BoneSampleCount;
        /// <summary>The skin matrices B_j of this frame and of the frame before (mesh to world).</summary>
        public UnsafeList<float4x4> Skin, SkinPrev;
        /// <summary>The world box holding every point the field can answer for this frame: the mesh-space grid's box moved by each bone with
        /// vertices (a blended skin of those bones maps the grid into its hull); a query outside it finds nothing and keeps its node.</summary>
        public float3 WorldMin, WorldMax;
    }

    /// <summary>One renderer's skinned field: the mesh-space field with weights and the frame's skin matrices.</summary>
    public sealed class SkinnedField : IDisposable
    {
        public BodyField Field { get; private set; }
        UnsafeList<float4x4> skin, skinPrev;
        bool haveSkin;

        SkinnedField(BodyField f)
        {
            Field = f;
            skin = new UnsafeList<float4x4>(math.max(1, f.BoneCentroids.Length), Allocator.Persistent);
            skinPrev = new UnsafeList<float4x4>(math.max(1, f.BoneCentroids.Length), Allocator.Persistent);
        }

        /// <summary>Starts a bake of one renderer (its vertices, triangles, bone indices and weights per vertex, blend-shape deltas and
        /// weights; its skin matrices are not used): the welds and the hierarchy now, the distances, signs and weights as jobs.</summary>
        public static SkinnedFieldBake Schedule(BodyFieldPart part, float voxel = 0.05f, float band = 0.3f, float margin = 0.3f) =>
            new SkinnedFieldBake(BodyField.Schedule(new[] { part }, voxel, band, margin, false, int.MaxValue, keepWeights: true));

        /// <summary>A bake completed at once (<see cref="Schedule"/> then Complete).</summary>
        public static SkinnedField Bake(BodyFieldPart part, float voxel = 0.05f, float band = 0.3f, float margin = 0.3f) => Schedule(part, voxel, band, margin).Complete();

        internal static SkinnedField Wrap(BodyField f) => new SkinnedField(f);

        /// <summary>The bones whose centroid the field knows (the highest weighted bone index + 1).</summary>
        public int Bones => Field.BoneCentroids.Length;
        /// <summary>The skin matrices set so far (0 before the first <see cref="SetSkin"/>).</summary>
        public int SkinCount => haveSkin ? skin.Length : 0;

        /// <summary>The frame's skin matrices B_j = bone_j.localToWorld x bindpose_j (mesh to world; a missing bone may be zero, a query
        /// whose blend is singular finds nothing). The matrices set before become the previous frame's (for the friction of a moving
        /// body); the first call (or <paramref name="jump"/>) sets both.</summary>
        public void SetSkin(NativeArray<float4x4> matrices, bool jump = false)
        {
            if (!haveSkin || jump || skin.Length != matrices.Length)
            {
                skinPrev.Resize(matrices.Length, NativeArrayOptions.UninitializedMemory);
                for (int i = 0; i < matrices.Length; i++) skinPrev[i] = matrices[i];
            }
            else
            {
                for (int i = 0; i < skin.Length; i++) skinPrev[i] = skin[i];
            }
            skin.Resize(matrices.Length, NativeArrayOptions.UninitializedMemory);
            for (int i = 0; i < matrices.Length; i++) skin[i] = matrices[i];
            haveSkin = true;
            // the world box: the grid's corners under every bone that has vertices
            var g = Field.SparseDesc;
            float3 g0 = g.Origin, g1 = g.Origin + (float3)(g.Dims - 1) * g.Voxel;
            worldMin = new float3(float.MaxValue); worldMax = new float3(float.MinValue);
            var cen = Field.BoneCentroids;
            int nb = math.min(cen.Length, matrices.Length);
            for (int j = 0; j < nb; j++)
            {
                if (!(cen[j].w > 0f)) continue;
                float4x4 m = matrices[j];
                for (int c = 0; c < 8; c++)
                {
                    float3 q = math.transform(m, new float3((c & 1) != 0 ? g1.x : g0.x, (c & 2) != 0 ? g1.y : g0.y, (c & 4) != 0 ? g1.z : g0.z));
                    worldMin = math.min(worldMin, q); worldMax = math.max(worldMax, q);
                }
            }
            if (worldMin.x > worldMax.x) { worldMin = new float3(float.MinValue); worldMax = new float3(float.MaxValue); }
        }

        float3 worldMin = new float3(float.MinValue), worldMax = new float3(float.MaxValue);

        // K13 R1b: SetSkin as a job (the copies and the world box in Burst, chained after the matrices' gather)
        NativeArray<float3> boxOut;

        /// <summary>K13 R1b: <see cref="SetSkin"/>'s work as a Burst job after <paramref name="dependsOn"/> (the matrices' gather); complete the
        /// handle, then <see cref="FinishSetSkin"/>. The lists are sized here, on the main thread.</summary>
        public JobHandle ScheduleSetSkin(NativeArray<float4x4> matrices, bool jump, JobHandle dependsOn)
        {
            bool fresh = !haveSkin || jump || skin.Length != matrices.Length;
            if (fresh) skinPrev.Resize(matrices.Length, NativeArrayOptions.UninitializedMemory);
            skin.Resize(matrices.Length, NativeArrayOptions.UninitializedMemory);
            if (!boxOut.IsCreated) boxOut = new NativeArray<float3>(2, Allocator.Persistent);
            var g = Field.SparseDesc;
            return new SetSkinJob
            {
                M = matrices, Skin = skin, SkinPrev = skinPrev, Fresh = fresh, Cen = Field.BoneCentroids,
                G0 = g.Origin, G1 = g.Origin + (float3)(g.Dims - 1) * g.Voxel, Box = boxOut,
            }.Schedule(dependsOn);
        }

        /// <summary>K13 R1b: after <see cref="ScheduleSetSkin"/>'s handle completed: the world box read back.</summary>
        public void FinishSetSkin()
        {
            haveSkin = true;
            worldMin = boxOut[0]; worldMax = boxOut[1];
            if (worldMin.x > worldMax.x) { worldMin = new float3(float.MinValue); worldMax = new float3(float.MaxValue); }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SetSkinJob : IJob
        {
            [ReadOnly] public NativeArray<float4x4> M;
            public UnsafeList<float4x4> Skin, SkinPrev;
            public bool Fresh;
            [ReadOnly] public UnsafeList<float4> Cen;
            public float3 G0, G1;
            public NativeArray<float3> Box;

            public void Execute()
            {
                if (Fresh) for (int i = 0; i < M.Length; i++) SkinPrev[i] = M[i];
                else for (int i = 0; i < Skin.Length; i++) SkinPrev[i] = Skin[i];
                for (int i = 0; i < M.Length; i++) Skin[i] = M[i];
                float3 wmin = new float3(float.MaxValue), wmax = new float3(float.MinValue);
                int nb = math.min(Cen.Length, M.Length);
                for (int j = 0; j < nb; j++)
                {
                    if (!(Cen[j].w > 0f)) continue;
                    float4x4 m = M[j];
                    for (int c = 0; c < 8; c++)
                    {
                        float3 q = math.transform(m, new float3((c & 1) != 0 ? G1.x : G0.x, (c & 2) != 0 ? G1.y : G0.y, (c & 4) != 0 ? G1.z : G0.z));
                        wmin = math.min(wmin, q); wmax = math.max(wmax, q);
                    }
                }
                Box[0] = wmin; Box[1] = wmax;
            }
        }

        /// <summary>The solver's view (valid until the next <see cref="SetSkin"/> that changes the bone count, or the field's disposal).</summary>
        public SkinnedFieldDesc Desc => new SkinnedFieldDesc
        {
            Grid = Field.SparseDesc,
            WeightBase = Field.WeightBase, WeightMask = Field.WeightMask, NodeWeights = Field.NodeWeights, BoneCentroids = Field.BoneCentroids,
            BoneSamples = Field.BoneSamples, BoneSampleWeights = Field.BoneSampleWeights, BoneSampleCount = Field.BoneSampleCount,
            Skin = skin, SkinPrev = skinPrev, WorldMin = worldMin, WorldMax = worldMax,
        };

        /// <summary>Bytes held: the sparse grid, the weights and their lookup, the bones' centroids and samples, the skin matrices.</summary>
        public long Bytes => (Field?.SparseBytes ?? 0) + (Field?.Bytes ?? 0) + (Field?.WeightBytes ?? 0) + (long)(skin.Length + skinPrev.Length) * 64;

        /// <summary>The mesh-space field at a mesh-space point (main thread; false off the grid).</summary>
        public bool Sample(float3 m, out float d, out float3 grad) => SkinnedQuery.SampleSparse(Field.SparseDesc, m, out d, out grad);

        /// <summary>
        /// Queries world points (a Burst job, completed before it returns): per point its distance (world units, negative inside), the outward
        /// unit direction, the mesh-space point and the node it fell in (<paramref name="nodes"/> in and out: the node of the point's previous
        /// query or -1; the next query starts from it). ok = 0 where nothing was found (off the grid, beyond the band, singular).
        /// </summary>
        public void Query(NativeArray<float3> points, NativeArray<int> nodes, NativeArray<float> d, NativeArray<float3> normal, NativeArray<float3> mesh, NativeArray<byte> ok, bool oneThread = false)
        {
            var j = new QueryJob { F = Desc, X = points, Node = nodes, D = d, N = normal, M = mesh, Ok = ok };
            if (oneThread) new QuerySerialJob { Q = j }.Run();
            else j.Schedule(points.Length, 64).Complete();
        }

        public void Dispose()
        {
            if (boxOut.IsCreated) boxOut.Dispose();
            Field?.Dispose();
            Field = null;
            if (skin.IsCreated) skin.Dispose();
            if (skinPrev.IsCreated) skinPrev.Dispose();
            skin = default; skinPrev = default;
        }

        /// <summary>The queries on one thread in index order (the per-query time, IT7).</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct QuerySerialJob : IJob
        {
            public QueryJob Q;
            public void Execute() { for (int i = 0; i < Q.X.Length; i++) Q.Execute(i); }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct QueryJob : IJobParallelFor
        {
            public SkinnedFieldDesc F;
            [ReadOnly] public NativeArray<float3> X;
            public NativeArray<int> Node;
            public NativeArray<float> D;
            public NativeArray<float3> N, M;
            public NativeArray<byte> Ok;

            public void Execute(int i)
            {
                int node = Node[i];
                bool ok = SkinnedQuery.Query(F, X[i], ref node, out float d, out float3 n, out float3 m, out _);
                Node[i] = node; D[i] = d; N[i] = n; M[i] = m; Ok[i] = (byte)(ok ? 1 : 0);
            }
        }
    }

    /// <summary>A skinned field's bake in progress (the field's jobs); <see cref="Complete"/> waits and hands the field over.</summary>
    public sealed class SkinnedFieldBake
    {
        readonly BodyFieldBake bake;
        SkinnedField done;
        internal SkinnedFieldBake(BodyFieldBake b) { bake = b; }
        public bool IsCompleted => done != null || bake.IsCompleted;
        public float Progress => done != null ? 1f : bake.Progress;

        public SkinnedField Complete()
        {
            if (done != null) return done;
            done = SkinnedField.Wrap(bake.Complete());
            return done;
        }
    }

    /// <summary>A query's memory of its last blended inverse (the same weights in the same frame give the same matrix: the cache changes
    /// no bit, it only skips the blend and the inverse).</summary>
    public struct SkinnedQueryCache
    {
        public SkinnedNodeWeights W;
        public float4x4 Inv;
        /// <summary>The frame the inverse belongs to (-1: none).</summary>
        public int Stamp;
        public static SkinnedQueryCache None => new SkinnedQueryCache { Stamp = -1 };
    }

    /// <summary>The skinned field's query (Burst; also called from the chain solve and the garment surface).</summary>
    public static class SkinnedQuery
    {
        /// <summary>The node a mesh-space point falls in (the nearest grid node), or -1 off the grid.</summary>
        public static int NearestNode(in SkinnedFieldDesc f, float3 m)
        {
            float3 g = (m - f.Grid.Origin) / f.Grid.Voxel;
            int3 i = (int3)math.floor(g + 0.5f);
            if (math.any(i < 0) || math.any(i >= f.Grid.Dims)) return -1;
            return i.x + i.y * f.Grid.Dims.x + i.z * f.Grid.Dims.x * f.Grid.Dims.y;
        }

        /// <summary>The value of node (i, j, k) of a sparse grid.</summary>
        public static float Node(in SparseGridDesc g, int i, int j, int k)
        {
            int b = (i >> 3) + (j >> 3) * g.BlockDims.x + (k >> 3) * g.BlockDims.x * g.BlockDims.y;
            int at = g.BlockIndex[b];
            if (at == -1) return g.Band;
            if (at == -2) return -g.Band;
            return g.BlockValues[at * 512 + (i & 7) + ((j & 7) << 3) + ((k & 7) << 6)];
        }

        /// <summary>The trilinear distance and its analytic gradient at a point of the sparse grid's space (the same arithmetic as
        /// <see cref="ClothMath.SampleLocal"/>); false off the grid.</summary>
        public static bool SampleSparse(in SparseGridDesc f, float3 p, out float d, out float3 grad)
        {
            d = 0f; grad = float3.zero;
            float3 g = (p - f.Origin) / f.Voxel;
            int3 i0 = (int3)math.floor(g);
            if (math.any(i0 < 0) || math.any(i0 >= f.Dims - 1)) return false;
            float3 t = g - i0;
            int x = i0.x, y = i0.y, z = i0.z;
            float c000 = Node(f, x, y, z), c100 = Node(f, x + 1, y, z), c010 = Node(f, x, y + 1, z), c110 = Node(f, x + 1, y + 1, z);
            float c001 = Node(f, x, y, z + 1), c101 = Node(f, x + 1, y, z + 1), c011 = Node(f, x, y + 1, z + 1), c111 = Node(f, x + 1, y + 1, z + 1);
            float ux = 1f - t.x, uy = 1f - t.y, uz = 1f - t.z;
            float c00 = c000 * ux + c100 * t.x, c10 = c010 * ux + c110 * t.x, c01 = c001 * ux + c101 * t.x, c11 = c011 * ux + c111 * t.x;
            float c0 = c00 * uy + c10 * t.y, c1 = c01 * uy + c11 * t.y;
            d = c0 * uz + c1 * t.z;
            float gx = (uy * uz * (c100 - c000) + t.y * uz * (c110 - c010) + uy * t.z * (c101 - c001) + t.y * t.z * (c111 - c011));
            float gy = (ux * uz * (c010 - c000) + t.x * uz * (c110 - c100) + ux * t.z * (c011 - c001) + t.x * t.z * (c111 - c101));
            float gz = (ux * uy * (c001 - c000) + t.x * uy * (c101 - c100) + ux * t.y * (c011 - c010) + t.x * t.y * (c111 - c110));
            grad = new float3(gx, gy, gz) / f.Voxel;
            return true;
        }

        /// <summary>The weights of the sample vertex nearest to a world point (each sample placed by its own bone's skin matrix; ties to the
        /// lower bone and sample); false when the field has no sample.</summary>
        public static bool NearestSample(in SkinnedFieldDesc f, float3 x, out SkinnedNodeWeights w)
        {
            w = default;
            float bd = float.MaxValue;
            int best = -1;
            int nb = math.min(f.BoneSampleCount.Length, f.Skin.Length);
            for (int j = 0; j < nb; j++)
            {
                int n = f.BoneSampleCount[j];
                if (n == 0) continue;
                float4x4 m = f.Skin[j];
                for (int s = 0; s < n; s++)
                {
                    int at = j * BodyField.SamplesPerBone + s;
                    float d = math.distancesq(math.transform(m, f.BoneSamples[at]), x);
                    if (d < bd) { bd = d; best = at; }
                }
            }
            if (best < 0) return false;
            w = f.BoneSampleWeights[best];
            return !w.IsZero;
        }

        /// <summary>The weights of a band node; false for a node without weights.</summary>
        public static bool Weights(in SkinnedFieldDesc f, int node, out SkinnedNodeWeights w)
        {
            w = default;
            if (node < 0) return false;
            int word = node >> 6;
            if (word >= f.WeightMask.Length) return false;
            ulong mask = f.WeightMask[word];
            int bit = node & 63;
            if ((mask & (1UL << bit)) == 0) return false;
            int slot = f.WeightBase[word] + math.countbits(mask & ((1UL << bit) - 1UL));
            w = f.NodeWeights[slot];
            return !w.IsZero;
        }

        /// <summary>The blended skin matrix of weights <paramref name="w"/> over <paramref name="skin"/>.</summary>
        public static float4x4 Blend(in UnsafeList<float4x4> skin, in SkinnedNodeWeights w)
        {
            float4 wt = w.Weights;
            int4 b = w.Bones;
            float4x4 m = float4x4.zero;
            for (int k = 0; k < 4; k++)
            {
                if (!(wt[k] > 0f) || b[k] >= skin.Length) continue;
                m += skin[b[k]] * wt[k];
            }
            return m;
        }

        /// <summary>The inverse of an affine matrix (its last row taken as 0 0 0 1); false when its 3 x 3 part is singular.</summary>
        public static bool InverseAffine(in float4x4 m, out float4x4 inv)
        {
            var a = new float3x3(m.c0.xyz, m.c1.xyz, m.c2.xyz);
            float det = math.determinant(a);
            inv = float4x4.identity;
            if (!(math.abs(det) > 1e-12f) || !math.isfinite(det)) return false;
            float3x3 ai = math.inverse(a);
            float3 t = -math.mul(ai, m.c3.xyz);
            inv = new float4x4(new float4(ai.c0, 0f), new float4(ai.c1, 0f), new float4(ai.c2, 0f), new float4(t, 1f));
            return true;
        }

        /// <summary>The bone whose skinned centroid is nearest to a world point (bones with weight only; ties to the lower bone), -1
        /// when none.</summary>
        public static int NearestBone(in SkinnedFieldDesc f, float3 x)
        {
            int best = -1;
            float bd = float.MaxValue;
            int n = math.min(f.BoneCentroids.Length, f.Skin.Length);
            for (int j = 0; j < n; j++)
            {
                float4 c = f.BoneCentroids[j];
                if (!(c.w > 0f)) continue;
                float d = math.distancesq(math.transform(f.Skin[j], c.xyz), x);
                if (d < bd) { bd = d; best = j; }
            }
            return best;
        }

        /// <summary>
        /// The query: x's mesh-space point m under the weights of <paramref name="node"/> (the point's previous node; -1: those of
        /// the nearest bone), once more when m's node holds other weights; then the mesh-space field at m. <paramref name="node"/> becomes
        /// the node m fell in when it has weights (else it is kept). Returns false when nothing is found (no bone, a singular blend, m off
        /// the grid or beyond the band); then d is the band. <paramref name="w"/> are the weights the final m was taken with.
        /// </summary>
        public static bool Query(in SkinnedFieldDesc f, float3 x, ref int node, out float d, out float3 n, out float3 m, out SkinnedNodeWeights w)
        {
            var cache = SkinnedQueryCache.None;
            return Query(f, x, ref node, ref cache, -1, out d, out n, out m, out w);
        }

        static bool Inverse(in SkinnedFieldDesc f, in SkinnedNodeWeights w, ref SkinnedQueryCache cache, int stamp, out float4x4 inv)
        {
            if (stamp >= 0 && cache.Stamp == stamp && cache.W.Equals(w)) { inv = cache.Inv; return true; }
            if (!InverseAffine(Blend(f.Skin, w), out inv)) return false;
            if (stamp >= 0) { cache.W = w; cache.Inv = inv; cache.Stamp = stamp; }
            return true;
        }

        /// <summary><see cref="Query(in SkinnedFieldDesc, float3, ref int, out float, out float3, out float3, out SkinnedNodeWeights)"/> with the
        /// caller's cache of its last blended inverse, valid within one frame's skin (<paramref name="stamp"/>: the frame; below 0: no cache).
        /// The same bits as without the cache.</summary>
        public static bool Query(in SkinnedFieldDesc f, float3 x, ref int node, ref SkinnedQueryCache cache, int stamp, out float d, out float3 n, out float3 m, out SkinnedNodeWeights w) =>
            Query(f, x, ref node, ref cache, stamp, out d, out n, out m, out w, out _);

        /// <summary>K9 V4: the query started from the nearest bone's weights (no node; one refinement by m's node as usual).</summary>
        public static bool QueryFromBone(in SkinnedFieldDesc f, float3 x, out float d, out float3 n, out float3 m, out SkinnedNodeWeights w, out bool deepInside)
        {
            d = f.Grid.Band; n = float3.zero; m = float3.zero; w = default; deepInside = false;
            int b = NearestBone(f, x);
            if (b < 0) return false;
            int node = NodeOfBoneStart;
            var cache = SkinnedQueryCache.None;
            return QueryWith(f, x, SkinnedNodeWeights.One(b), ref node, ref cache, -1, out d, out n, out m, out w, out deepInside);
        }

        const int NodeOfBoneStart = -1;

        /// <summary>As the query above; <paramref name="deepInside"/>: nothing found because m lies at or beyond the band on the inside (K9).</summary>
        public static bool Query(in SkinnedFieldDesc f, float3 x, ref int node, ref SkinnedQueryCache cache, int stamp, out float d, out float3 n, out float3 m, out SkinnedNodeWeights w, out bool deepInside)
        {
            deepInside = false;
            d = f.Grid.Band; n = float3.zero; m = float3.zero; w = default;
            if (f.Skin.Length == 0) return false;
            bool have = Weights(f, node, out var w0);
            if (!have && !NearestSample(f, x, out w0))
            {
                int b = NearestBone(f, x);
                if (b < 0) return false;
                w0 = SkinnedNodeWeights.One(b);
            }
            return QueryWith(f, x, w0, ref node, ref cache, stamp, out d, out n, out m, out w, out deepInside);
        }

        static bool QueryWith(in SkinnedFieldDesc f, float3 x, SkinnedNodeWeights w0, ref int node, ref SkinnedQueryCache cache, int stamp, out float d, out float3 n, out float3 m, out SkinnedNodeWeights w, out bool deepInside)
        {
            deepInside = false;
            d = f.Grid.Band; n = float3.zero; m = float3.zero; w = default;
            if (f.Skin.Length == 0) return false;
            if (!Inverse(f, w0, ref cache, stamp, out float4x4 inv)) return false;
            m = math.transform(inv, x);
            int n1 = NearestNode(f, m);
            if (Weights(f, n1, out var w1))
            {
                if (!w1.Equals(w0))
                {
                    if (!Inverse(f, w1, ref cache, stamp, out inv)) return false;
                    m = math.transform(inv, x);
                    w0 = w1;
                    int n2 = NearestNode(f, m);
                    node = Weights(f, n2, out _) ? n2 : n1;
                }
                else node = n1;
            }
            w = w0;
            if (!SampleSparse(f.Grid, m, out float dm, out float3 g)) return false;
            if (dm <= -f.Grid.Band) { deepInside = true; return false; }
            if (dm >= f.Grid.Band) return false;
            float gl = math.length(g);
            if (!(gl > 1e-12f)) return false;
            float3 gh = g / gl;
            float3 nw = math.mul(math.transpose(new float3x3(inv.c0.xyz, inv.c1.xyz, inv.c2.xyz)), gh);
            float l = math.length(nw);
            if (!(l > 1e-12f)) return false;
            d = dm / l;
            n = nw / l;
            return true;
        }

        /// <summary>How far the body's material point at mesh-space m moved since the previous frame's skin (world), under weights w.</summary>
        public static float3 Motion(in SkinnedFieldDesc f, float3 x, float3 m, in SkinnedNodeWeights w)
        {
            if (f.SkinPrev.Length != f.Skin.Length) return float3.zero;
            float4x4 prev = Blend(f.SkinPrev, w);
            if (prev.Equals(Blend(f.Skin, w))) return float3.zero;   // unmoved bones: exactly 0 (no round-trip residue)
            return x - math.transform(prev, m);
        }
    }
}
