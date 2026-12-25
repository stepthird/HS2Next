// The vertex port's arithmetic. It writes bind-space positions (each render vertex's world position
// inverted by its blended skin matrix, so skinning carries a drape between solves) and normals and tangents turned by the
// particle's rotation (the shortest arc from its area-weighted normal in the reference shape to the one now); the
// runtime puts them into the renderer's own mesh copy. The bone port is ChainInstance's (the runtime), in the parent's
// local space.
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>What the vertex port reads (per render vertex unless named per particle or per bone).</summary>
    public struct ClothVertexInput
    {
        public NativeArray<int> RenderToParticle;
        public NativeArray<int4> BoneIndex;
        public NativeArray<float4> BoneWeight;
        /// <summary>Per bone: bones[k].localToWorldMatrix x bindposes[k] now.</summary>
        public NativeArray<float4x4> SkinMatrices;
        /// <summary>Per particle: world positions now.</summary>
        public NativeArray<float3> X;
        /// <summary>Per particle: the area-weighted normal of the reference shape and of the positions now (world).</summary>
        public NativeArray<float3> RefNormal, NowNormal;
        /// <summary>The base data: the source mesh's bind positions, normals and tangents (or a drape's).</summary>
        public NativeArray<float3> SourcePosition, BaseNormal;
        public NativeArray<float4> BaseTangent;
    }

    /// <summary>What the vertex port writes (per render vertex).</summary>
    public struct ClothVertexOutput
    {
        public NativeArray<float3> Position, Normal;
        public NativeArray<float4> Tangent;
        /// <summary>1 where the blended skin matrix is singular (|det| under 1e-12): the source position was kept.</summary>
        public NativeArray<byte> Singular;
    }

    public static class ClothPorts
    {
        /// <summary>Area-weighted particle normals (triangles in index order; zero for a particle in no triangle).</summary>
        public static void AreaNormals(NativeArray<float3> x, NativeArray<int3> tris, NativeArray<float3> normals)
        {
            for (int i = 0; i < normals.Length; i++) normals[i] = float3.zero;
            for (int t = 0; t < tris.Length; t++)
            {
                int3 f = tris[t];
                float3 n = math.cross(x[f.y] - x[f.x], x[f.z] - x[f.x]);
                normals[f.x] += n; normals[f.y] += n; normals[f.z] += n;
            }
            for (int i = 0; i < normals.Length; i++)
            {
                float l = math.length(normals[i]);
                normals[i] = l > 1e-30f ? normals[i] / l : float3.zero;
            }
        }

        /// <summary>The particle normals of positions <paramref name="x"/> (a Burst job).</summary>
        public static void ParticleNormals(NativeArray<float3> x, NativeArray<int3> tris, NativeArray<float3> normals)
        {
            new NormalsJob { X = x, Tris = tris, N = normals }.Run();
        }

        /// <summary>Fills the vertex port's output; returns the number of render vertices on a singular matrix.</summary>
        public static int WriteVertices(in ClothVertexInput i, in ClothVertexOutput o)
        {
            new VertexJob
            {
                RenderToParticle = i.RenderToParticle, BoneIndex = i.BoneIndex, BoneWeight = i.BoneWeight, SkinMatrices = i.SkinMatrices, X = i.X,
                RefNormal = i.RefNormal, NowNormal = i.NowNormal, SourcePosition = i.SourcePosition, BaseNormal = i.BaseNormal, BaseTangent = i.BaseTangent,
                Position = o.Position, Normal = o.Normal, Tangent = o.Tangent, Singular = o.Singular,
            }.Schedule(i.RenderToParticle.Length, 128).Complete();
            int s = 0;
            for (int k = 0; k < o.Singular.Length; k++) s += o.Singular[k];
            return s;
        }

        /// <summary>Bounds of world positions in another space (for a renderer's local bounds in its root bone's space).</summary>
        public static void Bounds(NativeArray<float3> x, float4x4 worldToSpace, out float3 min, out float3 max)
        {
            var r = new NativeArray<float3>(2, Allocator.TempJob);
            new BoundsJob { X = x, M = worldToSpace, R = r }.Run();
            min = r[0]; max = r[1];
            r.Dispose();
        }

        /// <summary>The rotation of one render vertex's normal and tangent (shared by the job and the tests).</summary>
        public static void Turn(float4x4 m, float3 nRef, float3 nNow, float3 n, float4 t, out float3 nOut, out float4 tOut, out bool turned)
        {
            float3 c = math.cross(nRef, nNow);
            turned = !(math.all(c == 0f) && math.dot(nRef, nNow) > 0f) && math.lengthsq(nRef) > 0f && math.lengthsq(nNow) > 0f;
            if (!turned) { nOut = n; tOut = t; return; }
            quaternion r = ClothMath.FromTo(nRef, nNow);
            double3x3 a = new double3x3(new float3x3(m));
            double3x3 inv = math.inverse(a);
            double3 nw = math.mul(a, (double3)n);
            double3 tw = math.mul(a, (double3)t.xyz);
            float3 nr = math.rotate(r, (float3)nw), tr = math.rotate(r, (float3)tw);
            double3 nb = math.mul(inv, (double3)nr), tb = math.mul(inv, (double3)tr);
            double ln = math.length(nb), lt = math.length(tb);
            nOut = ln > 0 ? (float3)(nb / ln) : n;
            tOut = new float4(lt > 0 ? (float3)(tb / lt) : t.xyz, t.w);
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct NormalsJob : IJob
        {
            [ReadOnly] public NativeArray<float3> X;
            [ReadOnly] public NativeArray<int3> Tris;
            public NativeArray<float3> N;
            public void Execute() => AreaNormals(X, Tris, N);
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct VertexJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<int> RenderToParticle;
            [ReadOnly] public NativeArray<int4> BoneIndex;
            [ReadOnly] public NativeArray<float4> BoneWeight;
            [ReadOnly] public NativeArray<float4x4> SkinMatrices;
            [ReadOnly] public NativeArray<float3> X, RefNormal, NowNormal, SourcePosition, BaseNormal;
            [ReadOnly] public NativeArray<float4> BaseTangent;
            public NativeArray<float3> Position, Normal;
            public NativeArray<float4> Tangent;
            public NativeArray<byte> Singular;

            public void Execute(int v)
            {
                int k = RenderToParticle[v];
                float4x4 m = ClothGraph.Blend(SkinMatrices, BoneIndex[v], BoneWeight[v]);
                double3x3 a = new double3x3(new float3x3(m));
                double det = math.determinant(a);
                if (!(math.abs(det) >= 1e-12))
                {
                    Position[v] = SourcePosition[v];
                    Normal[v] = BaseNormal[v];
                    Tangent[v] = BaseTangent[v];
                    Singular[v] = 1;
                    return;
                }
                Singular[v] = 0;
                double3x3 inv = math.inverse(a);
                double3 x = (double3)X[k] - (double3)m.c3.xyz;
                Position[v] = (float3)math.mul(inv, x);
                Turn(m, RefNormal[k], NowNormal[k], BaseNormal[v], BaseTangent[v], out float3 n, out float4 t, out _);
                Normal[v] = n;
                Tangent[v] = t;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct BoundsJob : IJob
        {
            [ReadOnly] public NativeArray<float3> X;
            public float4x4 M;
            public NativeArray<float3> R;
            public void Execute()
            {
                float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue);
                for (int i = 0; i < X.Length; i++) { float3 p = math.transform(M, X[i]); lo = math.min(lo, p); hi = math.max(hi, p); }
                R[0] = lo; R[1] = hi;
            }
        }
    }
}
