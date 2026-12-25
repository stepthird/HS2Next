// Whether the kernel's jobs run as Burst code: a probe job with the kernel's compile attribute writes 0 when its Burst
// form ran and 1 when its managed form ran (a method the Burst compiler drops sets the flag).
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace HS2Next.ClothKernel
{
    public static class ClothBurst
    {
        /// <summary>True when the kernel's probe job ran as Burst code (and so do the kernel's jobs).</summary>
        public static bool Enabled => ProbeManaged() == 0;

        /// <summary>The probe job's managed flag: 0 = Burst code ran, 1 = managed code ran.</summary>
        public static int ProbeManaged()
        {
            var flag = new NativeArray<int>(1, Allocator.TempJob);
            try { new ProbeJob { Flag = flag }.Run(); return flag[0]; }
            finally { flag.Dispose(); }
        }

        /// <summary>The same probe without the compile attribute (always managed: the control reads 1).</summary>
        public static int ProbeManagedControl()
        {
            var flag = new NativeArray<int>(1, Allocator.TempJob);
            try { new ManagedProbeJob { Flag = flag }.Run(); return flag[0]; }
            finally { flag.Dispose(); }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ProbeJob : IJob
        {
            public NativeArray<int> Flag;
            public void Execute()
            {
                Flag[0] = 0;
                MarkManaged(ref Flag);
            }
        }

        struct ManagedProbeJob : IJob
        {
            public NativeArray<int> Flag;
            public void Execute()
            {
                Flag[0] = 0;
                MarkManaged(ref Flag);
            }
        }

        [BurstDiscard]
        static void MarkManaged(ref NativeArray<int> flag) => flag[0] = 1;
    }
}
