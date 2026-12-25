// The allocation meter of the test plugins (CC0-1.0), compiled into each probe that links it (Tests/RagdollProbe, Tests/ClothProbe,
// Tests/ChainProbe: <Compile Include="..\ProbeKit\ProbeAllocMeter.cs" />), so two probes in one process share no assembly.
// The player's Mono reads 0 from GC.GetAllocatedBytesForCurrentThread, and its heap moves by blocks and by every thread
//, so a window is counted the way Assets/HS2Next/Editor/AllocMeter.cs counts it in the Editor: the profiler's
// recorder of the "GC.Alloc" marker, filtered to the calling thread, gives the number of managed allocations made between enabling
// and disabling it. The tested window runs three times and the smallest count stands (a lazy first use shows once, an allocation per
// step in every window); a control window of the same number of 16-byte arrays tells whether the meter sees anything at all. A player
// whose recorder is not valid (expected: a release player) gives a reading that is not live, and a reading that is not live never
// passes. Gen-0 collections over the window are reported beside the count.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Profiling;
using Debug = UnityEngine.Debug;

namespace Stp3.Test.ProbeKit
{
    internal static class ProbeAllocMeter
    {
        internal readonly struct Reading
        {
            public readonly int Steps, Collections;
            public readonly long Allocations, ControlAllocations;
            public readonly long[] Windows;
            public readonly bool RecorderValid;

            public Reading(int steps, int collections, long allocations, long controlAllocations, long[] windows, bool recorderValid)
            {
                Steps = steps; Collections = collections; Allocations = allocations; ControlAllocations = controlAllocations; Windows = windows; RecorderValid = recorderValid;
            }

            /// <summary>The meter counted the control's allocations (one per step), so a clean window means something.</summary>
            public bool Live => RecorderValid && ControlAllocations >= Steps;

            /// <summary>No managed allocation on the calling thread in the best window, read by a live meter.</summary>
            public bool Clean => Live && Allocations == 0;

            public double PerStep => Steps > 0 ? (double)Allocations / Steps : 0.0;

            public string Detail => $"{Allocations} allocations over {Steps} steps (windows {string.Join("/", Windows ?? new long[0])}), gen-0 collections {Collections}; " +
                                    $"control: {ControlAllocations} allocations for {Steps} x byte[16]; recorder {(RecorderValid ? "valid" : "NOT valid")}";

            public Dictionary<string, object> Row() => new Dictionary<string, object>
            {
                ["steps"] = Steps, ["allocations"] = Allocations, ["windows"] = Windows, ["collections"] = Collections, ["control"] = ControlAllocations,
                ["recorderValid"] = RecorderValid, ["live"] = Live, ["clean"] = Clean, ["perStep"] = Math.Round(PerStep, 4),
            };
        }

        static byte[] sink;
        static readonly Action<int> Control = i => sink = new byte[16];
        static readonly Action<int> Nothing = i => { };

        /// <summary>Runs <paramref name="step"/> <paramref name="steps"/> times in each of three windows and keeps the smallest
        /// allocation count and the smallest collection count, then measures the control window. The delegate must be created
        /// before the call, so that its own allocation stays outside the windows.</summary>
        internal static Reading Measure(int steps, Action<int> step)
        {
            long allocations = long.MaxValue;
            int collections = int.MaxValue;
            var windows = new long[3];
            bool valid = true;
            for (int w = 0; w < 3; w++)
            {
                var (a, g, v) = Window(steps, step);
                windows[w] = a;
                valid &= v;
                allocations = Math.Min(allocations, a);
                collections = Math.Min(collections, g);
            }
            var (control, _, cv) = Window(steps, Control);
            GC.KeepAlive(sink);
            sink = null;
            return new Reading(steps, collections, allocations, control, windows, valid && cv);
        }

        /// <summary>One window: the "GC.Alloc" samples of this thread between enabling and disabling the recorder.</summary>
        internal static (long allocations, int collections, bool valid) Window(int n, Action<int> step)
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
            return (recorder.isValid ? recorder.sampleBlockCount : 0, GC.CollectionCount(0) - g0, recorder.isValid);
        }

        /// <summary>The meter's self-test on made-up work: nothing (0 a step), one 16-byte array a step (the control) and two
        /// 256-byte arrays a step must read 0, n and 2n. True when all three read as made.</summary>
        internal static (bool ok, string text, Dictionary<string, object> row) SelfTest(int steps)
        {
            byte[] keep = null;
            Action<int> two = i => { keep = new byte[256]; keep = new byte[256]; };
            var none = Measure(steps, Nothing);
            var pairs = Measure(steps, two);
            GC.KeepAlive(keep);
            bool ok = none.Live && none.Allocations == 0 && pairs.Live && pairs.Allocations == 2L * steps;
            string text = $"self-test over {steps} steps: nothing reads {none.Allocations}, byte[16] (control) {none.ControlAllocations}, 2 x byte[256] {pairs.Allocations} (made: 0, {steps}, {2L * steps}); " +
                          $"recorder {(none.RecorderValid ? "valid" : "NOT valid")}";
            return (ok, text, new Dictionary<string, object> { ["ok"] = ok, ["nothing"] = none.Row(), ["two256"] = pairs.Row(), ["text"] = text });
        }

        /// <summary>What this player's meters can see (Phase 7.4a M1 step 1): the build kind, the recorder, the self-test, and two
        /// meters a release player might still offer (the profiler counter of the frame's GC allocation, and Mono's total allocated
        /// bytes if the runtime has it), each against a known allocation and the same time doing nothing.</summary>
        internal static Dictionary<string, object> Survey(int steps)
        {
            var r = new Dictionary<string, object>
            {
                ["debugBuild"] = Debug.isDebugBuild, ["profilerSupported"] = Profiler.supported, ["profilerEnabled"] = Profiler.enabled,
                ["unity"] = Application.unityVersion, ["recorderValid"] = Recorder.Get("GC.Alloc").isValid,
            };
            var (ok, text, row) = SelfTest(steps);
            r["selfTest"] = row;
            // per-thread bytes (known to read 0 in this Mono)
            long t0 = GC.GetAllocatedBytesForCurrentThread();
            byte[] keep = null;
            for (int i = 0; i < steps; i++) keep = new byte[256];
            r["threadBytesFor256"] = GC.GetAllocatedBytesForCurrentThread() - t0;
            // Mono's total allocated bytes (all threads), when the runtime has the method
            var total = typeof(GC).GetMethod("GetTotalAllocatedBytes", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(bool) }, null);
            r["totalAllocatedMethod"] = total != null;
            if (total != null)
            {
                long Read() => (long)total.Invoke(null, new object[] { false });
                try
                {
                    var sw = Stopwatch.StartNew();
                    long a = Read();
                    for (int i = 0; i < steps; i++) keep = new byte[256];
                    long b = Read();
                    double ms = sw.Elapsed.TotalMilliseconds;
                    sw.Restart();
                    long c = Read();
                    while (sw.Elapsed.TotalMilliseconds < ms) { }
                    long d = Read();
                    r["totalAllocatedFor256"] = b - a;
                    r["totalAllocatedNothing"] = d - c;
                    r["totalAllocatedMs"] = Math.Round(ms, 3);
                }
                catch (Exception e) { r["totalAllocatedError"] = e.GetType().Name + ": " + (e.InnerException?.Message ?? e.Message); }
            }
            GC.KeepAlive(keep);
            // the profiler's memory counters (their values come at the end of a frame; here only whether they exist and the last frame's value)
            foreach (var name in new[] { "GC Allocated In Frame", "GC Allocation In Frame Count", "GC Used Memory" })
            {
                try
                {
                    using (var pr = ProfilerRecorder.StartNew(ProfilerCategory.Memory, name))
                        r["counter " + name] = pr.Valid ? (object)pr.LastValue : "not valid";
                }
                catch (Exception e) { r["counter " + name] = "error " + e.GetType().Name; }
            }
            r["selfTestOk"] = ok;
            r["selfTestText"] = text;
            return r;
        }

        // ------------------------------------------------------------ real frames

        static ProfilerRecorder frames;
        static int framesStart, controlPerFrame;
        static byte[] frameSink;

        static void OnFrame()
        {
            for (int i = 0; i < controlPerFrame; i++) frameSink = new byte[16];
        }

        /// <summary>Starts counting the "GC.Alloc" samples of the main thread per real frame (a profiler recorder of the marker,
        /// summed per frame, the last <paramref name="capacity"/> frames kept). <paramref name="control"/> &gt; 0 adds that many
        /// 16-byte arrays to every frame (before rendering) as the control of the frame meter. Call on the main thread.</summary>
        internal static Dictionary<string, object> FramesStart(int capacity, int control)
        {
            FramesStop();
            controlPerFrame = Math.Max(0, control);
            if (controlPerFrame > 0) Application.onBeforeRender += OnFrame;
            frames = new ProfilerRecorder("GC.Alloc", Math.Max(1, capacity),
                ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.CollectOnlyOnCurrentThread | ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
            frames.Start();
            framesStart = Time.frameCount;
            return new Dictionary<string, object> { ["valid"] = frames.Valid, ["frame"] = framesStart, ["control"] = controlPerFrame, ["debugBuild"] = Debug.isDebugBuild };
        }

        /// <summary>The per-frame counts since <see cref="FramesStart"/> (oldest first; the first and the last frame hold the bridge's
        /// own command handling and are left out of the median, the least and the most), and stops.</summary>
        internal static Dictionary<string, object> FramesRead()
        {
            var r = new Dictionary<string, object> { ["valid"] = frames.Valid, ["fromFrame"] = framesStart, ["toFrame"] = Time.frameCount, ["control"] = controlPerFrame };
            var counts = new List<long>();
            if (frames.Valid)
                for (int i = 0; i < frames.Count; i++) counts.Add(frames.GetSample(i).Count);
            FramesStop();
            var inner = counts.Count > 2 ? counts.Skip(1).Take(counts.Count - 2).OrderBy(x => x).ToList() : new List<long>();
            r["frames"] = counts.Count;
            r["counts"] = counts;
            r["median"] = inner.Count > 0 ? inner[inner.Count / 2] : -1;
            r["least"] = inner.Count > 0 ? inner[0] : -1;
            r["most"] = inner.Count > 0 ? inner[inner.Count - 1] : -1;
            r["zeroFrames"] = inner.Count(x => x == 0);
            return r;
        }

        static void FramesStop()
        {
            if (controlPerFrame > 0) Application.onBeforeRender -= OnFrame;
            controlPerFrame = 0;
            GC.KeepAlive(frameSink);
            frameSink = null;
            if (frames.Valid) frames.Dispose();
            frames = default;
        }

        /// <summary>The frame meter's commands for a probe: {op: "start", capacity, control} or {op: "read"}.</summary>
        internal static Dictionary<string, object> Frames(string op, int capacity, int control) =>
            op == "start" ? FramesStart(capacity, control) : op == "read" ? FramesRead() : throw new ArgumentException("op is start or read");
    }
}
