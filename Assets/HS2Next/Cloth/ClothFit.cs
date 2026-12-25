// The kernel side of the shapes fitted to the body: a capsule's radius is the median distance of the given body points
// (those whose largest weight is on a bone of the part, picked by the runtime) to the capsule's axis segment.
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    public static class ClothFit
    {
        /// <summary>The median distance of <paramref name="points"/> (world) to the segment a b; 0 for no point.</summary>
        public static float MedianRadius(NativeArray<float3> points, float3 a, float3 b)
        {
            var r = new NativeArray<float>(1, Allocator.TempJob);
            try { new MedianJob { P = points, A = a, B = b, R = r }.Run(); return r[0]; }
            finally { r.Dispose(); }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct MedianJob : IJob
        {
            [ReadOnly] public NativeArray<float3> P;
            public float3 A, B;
            public NativeArray<float> R;
            public void Execute()
            {
                int n = P.Length;
                if (n == 0) { R[0] = 0f; return; }
                var d = new NativeArray<float>(n, Allocator.Temp);
                float3 ab = B - A;
                float l2 = math.lengthsq(ab);
                for (int i = 0; i < n; i++)
                {
                    float t = l2 > 0f ? math.saturate(math.dot(P[i] - A, ab) / l2) : 0f;
                    d[i] = math.distance(P[i], A + ab * t);
                }
                d.Sort();
                R[0] = (n & 1) == 1 ? d[n / 2] : 0.5f * (d[n / 2 - 1] + d[n / 2]);
                d.Dispose();
            }
        }
    }
}
