// AllocMeter: the allocation meter behind the "allocates nothing" checks of the motion tests. In this Mono
// GC.GetAllocatedBytesForCurrentThread reads 0 and the used heap moves by the heap's
// blocks, not by object, so a window is measured with the profiler's recorder of the "GC.Alloc" marker, filtered to
// the calling thread: the number of managed allocations made between enabling and disabling it. The tested window
// runs three times and the smallest count stands (a lazy first-use allocation shows once, an allocation per step in
// every window); a control window of known small allocations tells whether the meter sees anything at all.
// GC.CollectionCount(0) over the window is reported beside it.
using System;
using UnityEngine.Profiling;

internal static class AllocMeter
{
    internal readonly struct Reading
    {
        public readonly int Steps, Collections;
        public readonly long Allocations, ControlAllocations;

        public Reading(int steps, int collections, long allocations, long controlAllocations)
        {
            Steps = steps; Collections = collections; Allocations = allocations; ControlAllocations = controlAllocations;
        }

        /// <summary>The meter counted the control's allocations (one per step), so a clean window means something.</summary>
        public bool Live => ControlAllocations >= Steps;

        /// <summary>No managed allocation on the calling thread in the best window.</summary>
        public bool Clean => Allocations == 0;

        public string Detail => $"{Allocations} allocations, gen-0 collections {Collections} over {Steps} steps (control: {ControlAllocations} allocations for {Steps} x byte[16])";
    }

    static byte[] sink;
    static readonly Action<int> Control = i => sink = new byte[16];

    /// <summary>Runs <paramref name="step"/> <paramref name="steps"/> times in each of three windows and keeps the
    /// smallest allocation count and the smallest collection count, then measures the control window. The delegate must
    /// be created before the call, so that its own allocation stays outside the windows.</summary>
    internal static Reading Measure(int steps, Action<int> step)
    {
        long allocations = long.MaxValue;
        int collections = int.MaxValue;
        for (int w = 0; w < 3; w++)
        {
            var (a, g) = Window(steps, step);
            allocations = Math.Min(allocations, a);
            collections = Math.Min(collections, g);
        }
        var (control, _) = Window(steps, Control);
        GC.KeepAlive(sink);
        sink = null;
        return new Reading(steps, collections, allocations, control);
    }

    static (long allocations, int collections) Window(int n, Action<int> step)
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        var recorder = Recorder.Get("GC.Alloc");
        // a recorder starts enabled: switching it off first drops what it counted before the window
        recorder.enabled = false;
        recorder.FilterToCurrentThread();
        int g0 = GC.CollectionCount(0);
        recorder.enabled = true;
        try
        {
            for (int i = 0; i < n; i++) step(i);
        }
        finally
        {
            recorder.enabled = false;
            recorder.CollectFromAllThreads();
        }
        return (recorder.isValid ? recorder.sampleBlockCount : 0, GC.CollectionCount(0) - g0);
    }
}
