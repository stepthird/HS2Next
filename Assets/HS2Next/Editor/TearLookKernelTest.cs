// TearLookKernelTest (Phase 7.3a): the kernel's running stretch tear (8.3; assembly HS2Next.Cloth) by
// numbers, headless. TearLookKernelTest.Run: edit mode, no graphics device needed; report Spike/out/tearlook/tearlook_kernel_report.txt
// (-report <file>; -only QE3k+QR3k runs those groups). Synthetic fixtures only; nothing is drawn or viewed.
//   QE3k  the report orders by the tip key: a sheet pulled past the limit, tips marked on edges outside 7.3's first eight; the order is
//         (key, ratio, index) through a direct call and through ClothSolver.Step; with TearRuns off, or on without a tip, it is 7.3's
//         to the bit; ClothTearTips' contract (mark, grow, clear, apply, and a freed array refused in the Editor).
//   QI6k  TearRuns off (and on with no tip): a pull's digest of every step's report and split choices equals 7.3's OR5 sheet digest,
//         recorded by UndressKernelTest on the clean tree before the 7.3a kernel change.
//   QR3k  six runs of a pull (three in one process; worker counts 0, 1, the default and both layouts): one digest. On OR5's pull with the
//         chosen split vertices becoming tips after each step, as the session flags its splits; and (the lead's rulings 2026-11-12 15:5x and
//         16:0x, after the first two runs' controls failed: without a split the taken edges stay the most stretched and keep their own ends
//         as tips) on the same pull at limit 1.5 with a fixed pattern of flags seeded once away from the stretch peak, whose digest differs
//         from the same pull without the key.
//   QE3f, QI6f, QR3f  ClothParams.TearTipFactor (the lead's ruling 15:5x): at the default limit 3 an edge at a tip whose stretch lies
//         between 0.6 x the limit and the limit is reported with the factor 0.6 and the same stretch elsewhere is not; at 1 (and at 0 or
//         NaN, read as 1) the three identity lines recorded before the factor; the running pull with the factor 0.6 repeats.
// The header prints BurstCompiler.IsEnabled and the kernel's probe job's managed flag (0 = Burst code ran).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HS2Next.ClothKernel;
using HS2Next.Content;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class TearLookKernelTest
{
    /// <summary>7.3's OR5 pulled-sheet digest (default workers, one job; 256 candidates, 256 splits, 0 skipped), printed by UndressKernelTest
    /// on the clean tree 2f73fa55 before the 7.3a kernel change (run_tests -Only UndressKernelTest, 2026-11-12 15:36, 43 PASS / 0 FAIL); the
    /// report prints the digest's first 16 hex digits.</summary>
    const string Or5SheetDigest = "679dfe305b377ae4";
    /// <summary>QE3k's step report with the key (the tips of QE3k's fixture; over 160, 5 taken at a tip), printed by this row's first run
    /// (2026-11-12 15:44, the kernel set without ClothParams.TearTipFactor): QI6f's identity line for the factor 1.</summary>
    const string Qe3kStepReport = "8d2fda37aee1f7f9";
    /// <summary>QR3k's running pull on OR5's sheet at limit 3 (keyed 248 of 256), printed by the same first run: QI6f's third line.</summary>
    const string Or5RunningDigest = "679dfe305b377ae4";

    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "tearlook");
    static string Report => Arg("-report") ?? Path.Combine(OutDir, "tearlook_kernel_report.txt");

    static StringBuilder rep;
    static int passes, fails;
    static string current = "";
    static readonly Dictionary<string, (int pass, int fail)> perGroup = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
    static readonly List<string> measurements = new List<string>();
    static TestOnly only;

    static string Arg(string name)
    {
        var a = TestArgs.Get();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    static void Info(string s) => rep.AppendLine("   " + s);
    static void Measure(string s) { measurements.Add(s); Info(s); }

    static bool Check(string name, bool ok, string detail = "")
    {
        rep.AppendLine($"{(ok ? "PASS" : "FAIL")}  [{current}] {name}{(string.IsNullOrEmpty(detail) ? "" : "  " + detail)}");
        if (ok) passes++; else fails++;
        perGroup.TryGetValue(current, out var v);
        perGroup[current] = ok ? (v.pass + 1, v.fail) : (v.pass, v.fail + 1);
        return ok;
    }

    static bool Want(string id) => only == null || only.Contains(id);

    /// <summary>Runs one group (skipped unless -only names it); an exception is a FAIL of the group.</summary>
    static void Group(string id, string title, Action a)
    {
        if (!Want(id)) return;
        current = id;
        rep.AppendLine();
        rep.AppendLine($"== {id} {title}");
        var sw = Stopwatch.StartNew();
        try { a(); }
        catch (Exception e) { Check("exception", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        Info($"({sw.Elapsed.TotalSeconds:F1} s)");
    }

    static string G(double v) => v.ToString("G6", System.Globalization.CultureInfo.InvariantCulture);

    public static void Run()
    {
        rep = new StringBuilder(); passes = fails = 0; perGroup.Clear(); measurements.Clear();
        var o = Arg("-only");
        only = TestOnly.Of(o == null ? null : o.Split(',', '+').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
        Directory.CreateDirectory(OutDir);
        var sw = Stopwatch.StartNew();
        int workers = JobsUtility.JobWorkerCount;
        try
        {
            rep.AppendLine($"TearLookKernelTest (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}, cpu {SystemInfo.processorType}, {SystemInfo.processorCount} threads, job workers {workers})");
            rep.AppendLine($"   BurstCompiler.IsEnabled {BurstCompiler.IsEnabled}; kernel probe job managed flag {ClothBurst.ProbeManaged()} (0 = Burst code); control job without the attribute {ClothBurst.ProbeManagedControl()} (1 = managed); container checks {ContainerChecks}");
            current = "burst";
            Check("the kernel's jobs run as Burst code (probe flag 0, control 1)", BurstCompiler.IsEnabled && ClothBurst.ProbeManaged() == 0 && ClothBurst.ProbeManagedControl() == 1);
            KeyGroup();
            TipLimitGroup();
            IdentityGroup();
            FactorIdentityGroup();
            RepeatGroup();
            FactorRepeatGroup();
        }
        catch (Exception e) { current = "run"; Check("run (exception)", false, e.ToString()); }
        finally { JobsUtility.JobWorkerCount = workers; }
        if (only?.Unknown.Count > 0) { current = "-only"; Check(TestOnly.CheckName, false, only.UnknownText); }
        var sum = new StringBuilder();
        sum.AppendLine($"SUMMARY: {passes} PASS, {fails} FAIL ({sw.Elapsed.TotalSeconds:F0} s)");
        foreach (var kv in perGroup.OrderBy(k => k.Key, StringComparer.Ordinal)) sum.AppendLine($"  {kv.Key}: {kv.Value.pass} pass, {kv.Value.fail} fail");
        if (measurements.Count > 0) { sum.AppendLine("measurements:"); foreach (var m in measurements) sum.AppendLine("  " + m); }
        sum.AppendLine("TearLookKernelTest.Run (headless)");
        rep.Insert(0, sum.ToString());
        File.WriteAllText(Report, rep.ToString(), new UTF8Encoding(false));
        Debug.Log($"TEARLOOK KERNEL TEST DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

#if ENABLE_UNITY_COLLECTIONS_CHECKS
    const bool ContainerChecks = true;
#else
    const bool ContainerChecks = false;
#endif

    // ------------------------------------------------------------ QE3k: the key orders the report

    static void KeyGroup()
    {
        Group("QE3k", "the report orders by the tip key (TearRuns): tip edges first, then the ratio, then the index; off: 7.3's order", () =>
        {
            // OM11's fixture (Om11Pulled), made twice (the second sim takes the step without the key, from the same start)
            using (var col = new ClothCollision())
            using (var sim = Om11Pulled(col))
            using (var twin = Om11Pulled(col))
            using (var tips = new ClothTearTips(sim.Graph.ParticleCount))
            using (var all = new NativeList<ClothTearCandidate>(64, Allocator.TempJob))
            using (var top8 = new NativeList<ClothTearCandidate>(8, Allocator.TempJob))
            {
                var s = sim.State;
                var g = sim.Graph;
                var prm = DragParams();
                prm.TearLimit = 1.5f;

                // 7.3's order (the values' defaults: TearRuns off)
                int over73 = ClothTear.Overstretched(g, s, prm, all, 100000);
                var l73 = List(all);
                var top73 = l73.Take(ClothTear.MaxPerStep).ToList();
                // tips: two particles of candidates from rank 10 of 7.3's order on, neither an end of 7.3's first eight
                var marked = SeedTwo(l73, tips);
                Info($"sheet: {g.ParticleCount} particles, {g.Edges.Length} edges; over 1.5: {over73}; tips marked {string.Join(", ", marked)} (count {tips.Count})");
                var key = l73.Select(x => (x.Edge, k: tips.IsTip(x.A) || tips.IsTip(x.B) ? 1f : 0f)).ToDictionary(x => x.Edge, x => x.k);
                var want = l73.OrderByDescending(x => key[x.Edge]).ThenByDescending(x => x.Ratio).ThenBy(x => x.Edge).ToList();
                int keyed = key.Values.Count(k => k == 1f);

                var on = tips.Apply(prm, true);
                int overOn = ClothTear.Overstretched(g, s, on, all, 100000);
                var lOn = List(all);
                bool keysOk = lOn.All(x => x.Preference == key[x.Edge] && x.Preference == ClothTear.Preference(x.A, x.B, tips.Flags));
                bool orderOk = lOn.Select(x => x.Edge).SequenceEqual(want.Select(x => x.Edge)) && lOn.Select(x => x.Ratio).SequenceEqual(want.Select(x => x.Ratio));
                ClothTear.Overstretched(g, s, on, top8);
                var t8 = List(top8);
                int tipIn73 = top73.Count(x => key[x.Edge] == 1f), tipInOn = t8.Count(x => x.Preference == 1f);
                Check("with TearRuns every candidate's key is 1 at a tip, else 0 (Preference(a, b, tips))", keysOk && keyed >= 2,
                      $"candidates {lOn.Count} (over {overOn}), keyed {keyed}");
                Check("the order is key descending, then ratio descending, then edge index (present: candidates > 8)", orderOk && overOn == over73 && lOn.Count == l73.Count && l73.Count > ClothTear.MaxPerStep,
                      "first " + string.Join(", ", lOn.Take(6).Select(x => $"e{x.Edge} k{G(x.Preference)} {G(x.Ratio)}")) + $"; 7.3's first {string.Join(", ", l73.Take(3).Select(x => $"e{x.Edge} {G(x.Ratio)}"))}");
                Check("the 8 taken are the first 8 of that order; the tip edges came in from outside 7.3's first eight", t8.Select(x => x.Edge).SequenceEqual(want.Take(8).Select(x => x.Edge)) && tipInOn > tipIn73 && tipInOn >= 1,
                      $"tip edges taken: with the key {tipInOn}, in 7.3's first eight {tipIn73}; taken {string.Join(", ", t8.Select(x => "e" + x.Edge))}");

                // off: 7.3's report to the bit whatever the flags hold; on without a tip: the same
                var offTips = prm; offTips.TearRuns = false; offTips.TearTips = tips.Flags;
                ClothTear.Overstretched(g, s, offTips, all, 100000);
                bool offSame = Same(List(all), l73) && List(all).All(x => x.Preference == 0f);
                var onDefault = prm; onDefault.TearRuns = true;   // TearTips not created
                ClothTear.Overstretched(g, s, onDefault, all, 100000);
                bool onDefaultSame = Same(List(all), l73);
                tips.Clear();
                ClothTear.Overstretched(g, s, tips.Apply(prm, true), all, 100000);
                bool onClearSame = Same(List(all), l73);
                var shortTips = new NativeArray<byte>(0, Allocator.TempJob);
                bool onShortSame;
                try
                {
                    var onShort = prm; onShort.TearRuns = true; onShort.TearTips = shortTips;
                    ClothTear.Overstretched(g, s, onShort, all, 100000);
                    onShortSame = Same(List(all), l73);
                }
                finally { shortTips.Dispose(); }
                Check("TearRuns off with tips set, on with the flags not created, on with every flag clear, on with an array shorter than the particles: 7.3's report (edges, ratio bits, key 0)",
                      offSame && onDefaultSame && onClearSame && onShortSame && l73.All(x => x.Preference == 0f),
                      $"off with tips {offSame}, on with none created {onDefaultSame}, on all clear {onClearSame}, on with 0 bytes {onShortSame}");

                // through ClothSolver.Step: the step's report with the key equals a direct call on its end positions; the report writes no particle
                foreach (int p in marked) tips.Mark(p);
                on = tips.Apply(prm, true);
                string shaPre = Sha(s.X), shaTwinPre = Sha(twin.State.X), repStep, repDirect;
                int stepKeyed = 0, overStep;
                twin.Step(col, prm);
                string shaOff = Sha(twin.State.X);
                var st = sim.Step(col, on);
                string shaOn = Sha(s.X);
                overStep = st.Overstretched;
                var dg = new Digest();
                for (int k = 0; k < s.TearReport.Length; k++) { dg.Add(s.TearReport[k].Edge); dg.Add(s.TearReport[k].Ratio); dg.Add(s.TearReport[k].Preference); if (s.TearReport[k].Preference == 1f) stepKeyed++; }
                repStep = dg.Hex;
                int o2 = ClothTear.Overstretched(g, s, on, top8);
                var d2 = new Digest();
                for (int k = 0; k < top8.Length; k++) { d2.Add(top8[k].Edge); d2.Add(top8[k].Ratio); d2.Add(top8[k].Preference); }
                repDirect = d2.Hex + "/" + o2;
                Info($"the second step from {shaPre.Substring(0, 16)} (the twin from {shaTwinPre.Substring(0, 16)}): with the key {shaOn.Substring(0, 16)}, without {shaOff.Substring(0, 16)}");
                Check("through ClothSolver.Step the report takes the key (present: a taken candidate at a tip) and equals a direct call on the step's end positions",
                      stepKeyed >= 1 && repDirect == repStep + "/" + overStep && overStep > ClothTear.MaxPerStep,
                      $"over {overStep}, taken at a tip {stepKeyed}, report {repStep.Substring(0, 16)} = direct {repDirect.Substring(0, 16)} ({repDirect.Split('/')[1]})");
                Check("the report writes no particle: the step's positions with the key equal the twin's step without it (from the same start)", shaPre == shaTwinPre && shaOff == shaOn && shaOn != shaPre,
                      $"{shaOff.Substring(0, 16)} vs {shaOn.Substring(0, 16)} (start {shaPre.Substring(0, 16)} = {shaTwinPre.Substring(0, 16)})");
            }

            // ClothTearTips: mark, grow, keep, clear, apply; a freed array kept in values is refused in the Editor
            using (var t = new ClothTearTips(10))
            {
                bool m1 = t.Mark(3), m2 = t.Mark(3), m3 = t.Mark(12);
                bool grown = t.Particles == 13 && t.IsTip(3) && t.IsTip(12) && !t.IsTip(4) && !t.IsTip(13) && !t.IsTip(-1) && t.Count == 2;
                t.Resize(20);
                bool keep = t.Particles == 20 && t.IsTip(3) && t.IsTip(12) && t.Count == 2;
                t.Resize(5);
                bool shrink = t.Particles == 5 && t.IsTip(3) && t.Count == 1;
                var p = t.Apply(ClothParams.Defaults, true);
                bool applyOn = p.TearRuns && p.TearTips.IsCreated && p.TearTips.Length == 5 && ClothTear.IsTip(p.TearTips, 3);
                var q = t.Apply(p, false);
                bool applyOff = !q.TearRuns && !q.TearTips.IsCreated && !ClothParams.Defaults.TearRuns && !ClothParams.Defaults.TearTips.IsCreated;
                t.Clear();
                bool cleared = t.Count == 0 && t.Particles == 5 && !ClothTear.IsTip(default, 0);
                Check("ClothTearTips: Mark grows the flags, Resize keeps the first ones, Clear empties them, Apply sets TearRuns and the flags (and takes them off); the defaults are off",
                      m1 && !m2 && m3 && grown && keep && shrink && applyOn && applyOff && cleared,
                      $"mark {m1}/{!m2}/{m3}, grown {grown}, keep {keep}, shrink {shrink}, apply on {applyOn}, off {applyOff}, cleared {cleared}");
                // a freed array: values applied before a Resize hold the freed flags
                var sh = Sheet(4, 4, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
                using (var gg = BuildGraph(sh.v, sh.idx))
                using (var into = new NativeList<ClothTearCandidate>(8, Allocator.TempJob))
                {
                    var rest = new NativeArray<float>(gg.EdgeRest, Allocator.TempJob);
                    try
                    {
                        t.Resize(gg.ParticleCount);
                        t.Mark(0);
                        var stale = t.Apply(ClothParams.Defaults, true);
                        t.Resize(gg.ParticleCount + 1);
                        string refused = null;
                        try { ClothTear.Overstretched(gg.Reference, gg.Edges, rest, 1f, into, 8, 0f, stale.TearRuns, stale.TearTips); }
                        catch (Exception e) { refused = e.GetType().Name; }
                        var fresh = t.Apply(ClothParams.Defaults, true);
                        string freshErr = null;
                        try { ClothTear.Overstretched(gg.Reference, gg.Edges, rest, 1f, into, 8, 0f, fresh.TearRuns, fresh.TearTips); }
                        catch (Exception e) { freshErr = e.GetType().Name; }
                        if (ContainerChecks)
                            Check("values holding a freed flags array are refused in the Editor (the contract: apply again after Resize); applied again, the report runs",
                                  refused != null && freshErr == null, $"stale: {refused ?? "not refused"}; applied again: {freshErr ?? "ran"}");
                        else Info($"container checks are off in this build: the stale array is not checked (stale {refused ?? "ran"}, fresh {freshErr ?? "ran"})");
                    }
                    finally { rest.Dispose(); }
                }
            }

            // the key's cost: the report on a 101 x 101 sheet at a limit every edge passes, without and with 2,000 tips
            var huge = Sheet(101, 101, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            using (var gh = BuildGraph(huge.v, huge.idx))
            using (var into = new NativeList<ClothTearCandidate>(8, Allocator.TempJob))
            using (var th = new ClothTearTips(gh.ParticleCount))
            {
                var rest = new NativeArray<float>(gh.EdgeRest.Length, Allocator.TempJob);
                try
                {
                    for (int e = 0; e < rest.Length; e++) rest[e] = gh.EdgeRest[e] * 0.5f;   // every edge at ratio 2
                    for (int i = 0; i < gh.ParticleCount; i += 5) th.Mark(i);
                    double off = 0, onMs = 0;
                    for (int round = 0; round < 2; round++)
                    {
                        var t0 = Stopwatch.StartNew();
                        for (int k = 0; k < 20; k++) ClothTear.Overstretched(gh.Reference, gh.Edges, rest, 1.5f, into, 8, 0f, false, default);
                        off = t0.Elapsed.TotalMilliseconds / 20;
                        t0.Restart();
                        for (int k = 0; k < 20; k++) ClothTear.Overstretched(gh.Reference, gh.Edges, rest, 1.5f, into, 8, 0f, true, th.Flags);
                        onMs = t0.Elapsed.TotalMilliseconds / 20;
                    }
                    Measure($"the report on a 101 x 101 sheet ({gh.Edges.Length} edges, every edge over the limit): without the key {off:F3} ms, with the key and {th.Count} tips {onMs:F3} ms (Editor, Burst)");
                }
                finally { rest.Dispose(); }
            }
        });
    }

    /// <summary>OM11's fixture: a sheet of 21 x 11 at spacing 0.1, pinned along x = 0, the particle nearest (2, 0, 0.5) grabbed (radius 0.3,
    /// compliance 1e-9) and moved (2, 0.5, 0.3) in one step of the drag's edit solve (no report).</summary>
    static ClothSim Om11Pulled(ClothCollision cc)
    {
        var big = Sheet(21, 11, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
        var sm = SimOf(big.v, big.idx, 0.5f);
        var ss = sm.State;
        for (int i = 0; i < ss.Count; i++) if (ss.X[i].x < 0.05f) ss.SetMaxDistance(i, 0f);
        using (var start = new NativeArray<float3>(ss.X, Allocator.TempJob)) ClothEditSolve.StartRests(sm.Graph, ss, start, 0f, ClothEditSolve.DefaultShrinkMoved);
        int ci = Nearest(ss.X, new float3(2f, 0f, 0.5f));
        sm.Grabs.Add(1, ss, ci, 0.3f, 1e-9f);
        sm.Grabs.MoveTo(1, ss.X[ci] + new float3(2f, 0.5f, 0.3f));
        sm.Step(cc, DragParams());
        return sm;
    }

    /// <summary>QE3k's tips: one particle each of the first two candidates from rank 10 of the order <paramref name="l"/> on, neither an end of
    /// its first eight (and not the same particle twice).</summary>
    static List<int> SeedTwo(List<ClothTearCandidate> l, ClothTearTips tips)
    {
        var topEnds = new HashSet<int>(l.Take(ClothTear.MaxPerStep).SelectMany(x => new[] { x.A, x.B }));
        var marked = new List<int>();
        foreach (var cd in l.Skip(ClothTear.MaxPerStep + 2))
        {
            if (marked.Count == 2) break;
            int p = !topEnds.Contains(cd.A) ? cd.A : !topEnds.Contains(cd.B) ? cd.B : -1;
            if (p >= 0 && !marked.Contains(p) && tips.Mark(p)) marked.Add(p);
        }
        return marked;
    }

    /// <summary>QE3k's step with the key (OM11's fixture, limit 1.5, SeedTwo's tips, TearRuns on) with <paramref name="factor"/> as
    /// <see cref="ClothParams.TearTipFactor"/>: the digest of the step's report (edge, ratio, key of each taken candidate), the edges over, the taken
    /// at a tip.</summary>
    static (string hex, int over, int keyed) Qe3kStep(float factor)
    {
        using (var col = new ClothCollision())
        using (var sim = Om11Pulled(col))
        using (var tips = new ClothTearTips(sim.Graph.ParticleCount))
        using (var all = new NativeList<ClothTearCandidate>(64, Allocator.TempJob))
        {
            var prm = DragParams();
            prm.TearLimit = 1.5f;
            ClothTear.Overstretched(sim.Graph, sim.State, prm, all, 100000);
            SeedTwo(List(all), tips);
            var on = tips.Apply(prm, true);
            on.TearTipFactor = factor;
            var st = sim.Step(col, on);
            var s = sim.State;
            var dg = new Digest();
            int keyed = 0;
            for (int k = 0; k < s.TearReport.Length; k++) { dg.Add(s.TearReport[k].Edge); dg.Add(s.TearReport[k].Ratio); dg.Add(s.TearReport[k].Preference); if (s.TearReport[k].Preference == 1f) keyed++; }
            return (dg.Hex, st.Overstretched, keyed);
        }
    }

    // ------------------------------------------------------------ QE3f: a tip's own limit (ClothParams.TearTipFactor)

    static void TipLimitGroup()
    {
        Group("QE3f", "a tip's own limit at the default limit 3 on OR5's sheet: with TearTipFactor 0.6 an edge at a tip stretched between 0.6 x 3 and 3 is reported, the same stretch elsewhere is not", () =>
        {
            var sh = Sheet(31, 31, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            using (var sim = SimOf(sh.v, sh.idx, 0.5f))
            using (var tips = new ClothTearTips(sim.Graph.ParticleCount))
            using (var into = new NativeList<ClothTearCandidate>(8, Allocator.TempJob))
            {
                var g = sim.Graph;
                var s = sim.State;
                var x = g.Reference;
                // two edges along x of the same length bits: (1.0, 1.0)-(1.1, 1.0) and (1.0, 2.0)-(1.1, 2.0) (the same x coordinates in both rows)
                int EdgeOf(int a, int b) { int lo = math.min(a, b), hi = math.max(a, b); for (int e = 0; e < g.Edges.Length; e++) if (g.Edges[e].x == lo && g.Edges[e].y == hi) return e; return -1; }
                int a1 = Nearest(x, new float3(1f, 0f, 1f)), b1 = Nearest(x, new float3(1.1f, 0f, 1f));
                int a2 = Nearest(x, new float3(1f, 0f, 2f)), b2 = Nearest(x, new float3(1.1f, 0f, 2f));
                int eTip = EdgeOf(a1, b1), eNon = EdgeOf(a2, b2);
                float lenTip = math.distance(x[a1], x[b1]), lenNon = math.distance(x[a2], x[b2]);
                const float stretch = 2.4f;   // between 0.6 x 3 = 1.8 and 3
                var rest = new NativeArray<float>(g.EdgeRest, Allocator.TempJob);
                try
                {
                    rest[eTip] = lenTip / stretch; rest[eNon] = lenNon / stretch;
                    tips.Mark(a1);
                    float ratioTip = lenTip / rest[eTip];
                    Info($"OR5's sheet {g.ParticleCount} particles; tip edge e{eTip} ({a1}, {b1}) and edge e{eNon} ({a2}, {b2}): lengths {G(lenTip)} / {G(lenNon)} (bits equal {BitConverter.SingleToInt32Bits(lenTip) == BitConverter.SingleToInt32Bits(lenNon)}), rests {G(rest[eTip])} / {G(rest[eNon])}, stretch {G(ratioTip)}; tip particle {a1}");
                    int over06 = ClothTear.Overstretched(x, g.Edges, rest, 3f, into, 8, 0f, true, tips.Flags, 0.6f);
                    var l06 = List(into);
                    int over10 = ClothTear.Overstretched(x, g.Edges, rest, 3f, into, 8, 0f, true, tips.Flags, 1f);
                    int overOff = ClothTear.Overstretched(x, g.Edges, rest, 3f, into, 8, 0f, false, tips.Flags, 0.6f);
                    int overNoArray = ClothTear.Overstretched(x, g.Edges, rest, 3f, into, 8, 0f, true, default, 0.6f);
                    int overBelow = ClothTear.Overstretched(x, g.Edges, rest, 3f, into, 8, 0f, true, tips.Flags, 0.85f);   // 2.55 > 2.4: not yet
                    Check("with the factor 0.6 the tip edge at stretch 2.4 is reported (key 1, its ratio) and the edge at the same stretch without a tip is not (present: its stretch lies in (1.8, 3))",
                          over06 == 1 && l06.Count == 1 && l06[0].Edge == eTip && l06[0].Preference == 1f && ratioTip > 1.8f && ratioTip < 3f && eTip >= 0 && eNon >= 0 && eTip != eNon
                          && BitConverter.SingleToInt32Bits(lenTip) == BitConverter.SingleToInt32Bits(lenNon),
                          $"over {over06}: {string.Join(", ", l06.Select(c => $"e{c.Edge} key {G(c.Preference)} ratio {G(c.Ratio)}"))}");
                    Check("not reported with the factor 1, with TearRuns off, without the flags array, or with the factor 0.85 (2.55 > 2.4)", over10 == 0 && overOff == 0 && overNoArray == 0 && overBelow == 0,
                          $"factor 1: {over10}; off: {overOff}; no array: {overNoArray}; 0.85: {overBelow}");
                    // through the values (the path ClothSolver.Step takes: Report(g, s, prm) on the edit targets, each rest floored at half the median rest)
                    s.EnsureEdit(g);
                    s.EdgeTarget[eTip] = rest[eTip]; s.EdgeTarget[eNon] = rest[eNon];
                    var prm = tips.Apply(DragParams(), true);
                    prm.TearLimit = ClothTear.DefaultLimit;
                    prm.TearTipFactor = 0.6f;
                    int overPrm = ClothTear.Report(g, s, prm);
                    var lp = List(s.TearReport);
                    prm.TearTipFactor = 1f;
                    int overPrm1 = ClothTear.Report(g, s, prm);
                    Check("through the values (ClothTear.Report, what ClothSolver.Step calls): the tip edge is reported with TearTipFactor 0.6 and nothing with 1 (the floor 0.05 makes its stretch 2)",
                          overPrm == 1 && lp.Count == 1 && lp[0].Edge == eTip && lp[0].Preference == 1f && overPrm1 == 0,
                          $"0.6: over {overPrm} ({string.Join(", ", lp.Select(c => $"e{c.Edge} ratio {G(c.Ratio)}"))}); 1: over {overPrm1}; floor {G(ClothTear.MinRestOf(g))}");
                }
                finally { rest.Dispose(); }
            }
        });
    }

    // ------------------------------------------------------------ QI6f: the factor 1 changes nothing

    static void FactorIdentityGroup()
    {
        Group("QI6f", "TearTipFactor 1 (and 0 or NaN, read as 1): the three identity lines recorded before the factor", () =>
        {
            var sh = Sheet(31, 31, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            var off = SheetPull(sh, PullMode.Off, ClothLayout.Single, JobsUtility.JobWorkerCount, ClothTear.DefaultLimit, false, 1f);
            Check("TearRuns off, factor 1: OR5's pulled sheet gives 7.3's digest", off.Hex.StartsWith(Or5SheetDigest, StringComparison.Ordinal) && off.Cand >= 1,
                  $"{off.Hex.Substring(0, 16)} (recorded {Or5SheetDigest}); {off.Cand} candidates");
            var q1 = Qe3kStep(1f);
            var q0 = Qe3kStep(0f);
            var qn = Qe3kStep(float.NaN);
            Check("TearRuns on with tips, factor 1: QE3k's step report is the one recorded before the factor (present: taken at a tip >= 1); factor 0 and NaN read as 1",
                  q1.hex.StartsWith(Qe3kStepReport, StringComparison.Ordinal) && q1.keyed >= 1 && q0.hex == q1.hex && qn.hex == q1.hex,
                  $"{q1.hex.Substring(0, 16)} (recorded {Qe3kStepReport}; over {q1.over}, taken at a tip {q1.keyed}); 0: {q0.hex.Substring(0, 16)}; NaN: {qn.hex.Substring(0, 16)}");
            var run = SheetPull(sh, PullMode.Running, ClothLayout.Single, JobsUtility.JobWorkerCount, ClothTear.DefaultLimit, false, 1f);
            Check("the running pull on OR5's sheet at limit 3, factor 1: the digest recorded before the factor (present: keyed >= 1)", run.Hex.StartsWith(Or5RunningDigest, StringComparison.Ordinal) && run.Keyed >= 1,
                  $"{run.Hex.Substring(0, 16)} (recorded {Or5RunningDigest}); keyed {run.Keyed} of {run.Cand}");
        });
    }

    // ------------------------------------------------------------ QI6k: off is 7.3's to the bit

    static void IdentityGroup()
    {
        Group("QI6k", "TearRuns off, and on with no tip: a pull's every report and split choice give 7.3's OR5 digest (recorded before the 7.3a kernel change)", () =>
        {
            var sh = Sheet(31, 31, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            var runs = new List<PullResult>();
            foreach (var mode in new[] { PullMode.Off, PullMode.OnNoTip, PullMode.OnNotCreated, PullMode.OffMarking })
                runs.Add(SheetPull(sh, mode, ClothLayout.Single, JobsUtility.JobWorkerCount));
            foreach (var r in runs) Info($"{r.Label}: {r.Hex.Substring(0, 16)} ({r.Cand} candidates, {r.Split} splits, {r.Skipped} skipped, keyed {r.Keyed}, tips {r.Tips})");
            Check("TearRuns off: the pulled sheet's digest is 7.3's OR5 digest (present: candidates >= 1)", runs[0].Hex.StartsWith(Or5SheetDigest, StringComparison.Ordinal) && runs[0].Cand >= 1,
                  $"{runs[0].Hex.Substring(0, 16)} (recorded {Or5SheetDigest}); {runs[0].Cand} candidates, {runs[0].Split} splits, {runs[0].Skipped} skipped");
            Check("the same digest with TearRuns on and every flag clear, on with the flags not created, and off with the chosen vertices flagged (no candidate keyed)",
                  runs.All(r => r.Hex == runs[0].Hex) && runs.All(r => r.Keyed == 0) && runs[3].Tips > 0,
                  string.Join("; ", runs.Skip(1).Select(r => $"{r.Label} {r.Hex.Substring(0, 16)}")) + $"; flagged in the last {runs[3].Tips}");
        });
    }

    // ------------------------------------------------------------ QR3k: the running pull repeats

    static void RepeatGroup()
    {
        Group("QR3k", "a running pull (the chosen split vertices become tips) three times from one state and for any worker count and layout: one digest", () =>
        {
            var sh = Sheet(31, 31, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            var runs = SixRuns(sh, ClothTear.DefaultLimit, false, 1f);
            foreach (var (label, r) in runs) Info($"OR5's pull: {label}: {r.Hex.Substring(0, 16)} ({r.Cand} candidates, {r.Split} splits, {r.Skipped} skipped, keyed {r.Keyed}, tips {r.Tips}, max over a step {r.MaxOver}, the grabbed particle {r.End})");
            Check("OR5's pull: one digest for three runs in one process, 0 / 1 / default workers and both layouts (present: candidates taken at a tip >= 1)",
                  runs.Select(x => x.r.Hex).Distinct().Count() == 1 && runs[0].r.Keyed >= 1 && runs[0].r.Cand >= 1,
                  string.Join("; ", runs.Select(x => $"{x.label}: {x.r.Hex.Substring(0, 16)}")) + $"; keyed {runs[0].r.Keyed} of {runs[0].r.Cand}");
            // (the lead's rulings 15:5x and 16:0x, after this row's first two runs: on OR5's pull the tips were the most-stretched edges' own ends,
            // also with seeded tips while the chosen vertices were flagged, so the key could not change what was taken) the same pull at limit 1.5
            // with a fixed pattern of flags seeded once away from the stretch peak; the chosen vertices are not flagged
            var seeded = SixRuns(sh, 1.5f, true, 1f, PullMode.Seeded);
            var off = SheetPull(sh, PullMode.Off, ClothLayout.Single, JobsUtility.JobWorkerCount, 1.5f, true, 1f);
            var s0 = seeded[0].r;
            foreach (var (label, r) in seeded) Info($"seeded pull at 1.5: {label}: {r.Hex.Substring(0, 16)} ({r.Cand} candidates, {r.Split} splits, keyed {r.Keyed}, seeded {r.Seeded} at step {r.SeedStep}, tips {r.Tips}, max over a step {r.MaxOver})");
            Info($"seeded pull at 1.5 without the key: {off.Hex.Substring(0, 16)} ({off.Cand} candidates, max over a step {off.MaxOver})");
            bool one = seeded.Select(x => x.r.Hex).Distinct().Count() == 1;
            Check("the pull at limit 1.5 with a fixed pattern of flags seeded once away from the stretch peak (standing for a tear begun away from the peak: the kernel test has no session that splits; the chosen vertices are not flagged): one digest for the six runs (present: keyed >= 1, seeded >= 1)",
                  one && s0.Keyed >= 1 && s0.Seeded >= 1 && s0.MaxOver > ClothTear.MaxPerStep,
                  string.Join("; ", seeded.Select(x => $"{x.label}: {x.r.Hex.Substring(0, 16)}")) + $"; keyed {s0.Keyed} of {s0.Cand}, seeded {s0.Seeded} at step {s0.SeedStep}, max over a step {s0.MaxOver}");
            bool differs = Check("the key changed what that pull took: its digest differs from the same pull without the key (the fixed flags stand for a tear begun away from the stretch peak)",
                                 s0.Hex != off.Hex && s0.Keyed >= 1, $"{s0.Hex.Substring(0, 16)} vs {off.Hex.Substring(0, 16)}; keyed {s0.Keyed}");
            if (!differs)
            {
                Info("per step, with the key:");
                foreach (var l in s0.Steps) Info("  " + l);
                Info("per step, without the key:");
                foreach (var l in off.Steps) Info("  " + l);
            }
        });
    }

    /// <summary>The running pull (the chosen split vertices become tips) three times in one process with the default workers and one job, then
    /// with batches for the default, 0 and 1 workers.</summary>
    static List<(string label, PullResult r)> SixRuns((List<float3> v, List<int> idx) sh, float limit, bool seed, float tipFactor, PullMode mode = PullMode.Running)
    {
        int workers = JobsUtility.JobWorkerCount;
        var runs = new List<(string label, PullResult r)>();
        try
        {
            for (int k = 0; k < 3; k++) runs.Add(($"default workers, one job, run {k + 1}", SheetPull(sh, mode, ClothLayout.Single, workers, limit, seed, tipFactor)));
            runs.Add(("default workers, batches", SheetPull(sh, mode, ClothLayout.Batches, workers, limit, seed, tipFactor)));
            runs.Add(("0 workers, batches", SheetPull(sh, mode, ClothLayout.Batches, 0, limit, seed, tipFactor)));
            runs.Add(("1 worker, batches", SheetPull(sh, mode, ClothLayout.Batches, 1, limit, seed, tipFactor)));
        }
        finally { JobsUtility.JobWorkerCount = workers; }
        return runs;
    }

    // ------------------------------------------------------------ QR3f: the running pull with a tip's own limit repeats

    static void FactorRepeatGroup()
    {
        Group("QR3f", "the running pull on OR5's sheet at the default limit 3 with TearTipFactor 0.6: one digest for six runs", () =>
        {
            var sh = Sheet(31, 31, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            var runs = SixRuns(sh, ClothTear.DefaultLimit, false, 0.6f);
            var r0 = runs[0].r;
            var at1 = SheetPull(sh, PullMode.Running, ClothLayout.Single, JobsUtility.JobWorkerCount, ClothTear.DefaultLimit, false, 1f);
            foreach (var (label, r) in runs) Info($"{label}: {r.Hex.Substring(0, 16)} ({r.Cand} candidates, {r.Split} splits, keyed {r.Keyed}, over only by the factor {r.ByFactor} (summed over the steps), taken at or below the limit {r.BelowLimit}, tips {r.Tips}, max over a step {r.MaxOver})");
            Info($"the same pull with the factor 1: {at1.Hex.Substring(0, 16)} (taken at or below the limit {at1.BelowLimit}, max over a step {at1.MaxOver})");
            Check("one digest for three runs in one process, 0 / 1 / default workers and both layouts (present: edges over only by the tips' own limit >= 1)",
                  runs.Select(x => x.r.Hex).Distinct().Count() == 1 && r0.ByFactor >= 1 && r0.Keyed >= 1,
                  string.Join("; ", runs.Select(x => $"{x.label}: {x.r.Hex.Substring(0, 16)}")) + $"; over only by the factor {r0.ByFactor}, taken at or below the limit {r0.BelowLimit} of {r0.Cand} (factor 1: {at1.BelowLimit}); differs from the factor 1 {r0.Hex != at1.Hex}");
        });
    }

    // ------------------------------------------------------------ the pull (7.3's OR5 form, UndressKernelTest.Pull)

    enum PullMode { Off, OnNoTip, OnNotCreated, OffMarking, Running, Seeded }

    sealed class PullResult
    {
        public string Label, Hex;
        public int Cand, Split, Skipped, Keyed, Tips;
        /// <summary>The most edges over the limit at one step; the taken candidates whose ratio is not above the limit (over only by a tip's factor).</summary>
        public int MaxOver, BelowLimit;
        /// <summary>Summed over the steps: the edges over only by a tip's own limit (over with the factor minus over at the factor 1).</summary>
        public int ByFactor;
        /// <summary>The step whose report seeded the tips (-1: none) and the tips it seeded.</summary>
        public int SeedStep = -1, Seeded;
        public string End;
        /// <summary>Per step: over, then each taken candidate (edge, ratio, key, which ends are tips).</summary>
        public readonly List<string> Steps = new List<string>();
    }

    /// <summary>
    /// 7.3's OR5 pull of a sheet (UndressKernelTest.Pull with its sheet fixture, digest for digest): the sheet pinned along x = 0, the particle
    /// nearest (3, 0, 3) grabbed (radius 0.4, compliance 1e-8) and moved by (1, 0.5, 1) x 0.6 at each of 8 points, 4 steps each, in the edit
    /// solve of a drag at the default limit. Every step's report (over, then each taken candidate's edge and ratio bits) and the split choice of
    /// each taken candidate (vertex, other, fan, positive, the positive triangles) go into one digest; nothing is split. The modes set the running
    /// tear: off; on with every flag clear; on with the flags not created; off while the chosen vertices are flagged; running (on, and after each
    /// step the chosen vertices are flagged, as the session flags its splits); seeded (on with the seeded flags only, a fixed pattern). <paramref name="limit"/> replaces the default limit (QR3k's seeded
    /// pull: 1.5); <paramref name="seed"/> seeds tips once, after the first step whose report has more than 8 over: one end, not an end of the
    /// 8 taken, of every candidate ranked 9th or lower in that step's full list (a tear begun away from the stretch peak: the kernel test has no
    /// session that splits); <paramref name="tipFactor"/> is <see cref="ClothParams.TearTipFactor"/>.
    /// </summary>
    static PullResult SheetPull((List<float3> v, List<int> idx) sh, PullMode mode, ClothLayout layout, int workers, float limit = ClothTear.DefaultLimit, bool seed = false, float tipFactor = 1f)
    {
        int saved = JobsUtility.JobWorkerCount;
        JobsUtility.JobWorkerCount = workers;
        try
        {
            using (var sim = SimOf(sh.v, sh.idx, 0.5f))
            using (var c = new ClothCollision())
            using (var tips = new ClothTearTips(sim.Graph.ParticleCount))
            {
                var s = sim.State;
                int centre = Nearest(s.X, new float3(3f, 0f, 3f));
                float3 perPoint = new float3(1f, 0.5f, 1f) * 0.6f;
                for (int i = 0; i < s.Count; i++) if (s.X[i].x < 0.05f) s.SetMaxDistance(i, 0f);
                var p = DragParams();
                p.TearLimit = limit;
                p.TearTipFactor = tipFactor;
                using (var start = new NativeArray<float3>(s.X, Allocator.TempJob)) ClothEditSolve.StartRests(sim.Graph, s, start, 0f, ClothEditSolve.DefaultShrinkMoved);
                var fans = ClothFans.Of(sim.Graph.Triangles, sim.Graph.ParticleCount);
                float3 at = s.X[centre];
                sim.Grabs.Add(1, s, centre, 0.4f, 1e-8f);
                var dg = new Digest();
                var pos = new List<int>();
                var r = new PullResult { Label = mode.ToString() };
                var full = new NativeList<ClothTearCandidate>(64, Allocator.TempJob);
                try
                {
                    int stepNo = 0;
                    for (int k = 1; k <= 8; k++)
                    {
                        sim.Grabs.MoveTo(1, at + perPoint * k);
                        for (int j = 0; j < 4; j++, stepNo++)
                        {
                            ClothParams step = p;
                            switch (mode)
                            {
                                case PullMode.OnNoTip: step = tips.Apply(p, true); break;
                                case PullMode.OnNotCreated: step.TearRuns = true; break;
                                case PullMode.OffMarking: step = tips.Apply(p, false); step.TearTips = tips.Flags; break;
                                case PullMode.Running: step = tips.Apply(p, true); break;
                                case PullMode.Seeded: step = tips.Apply(p, true); break;   // the seeded flags only: the chosen vertices are not flagged
                            }
                            var st = sim.Step(c, step, layout);
                            dg.Add(st.Overstretched);
                            r.MaxOver = math.max(r.MaxOver, st.Overstretched);
                            if (step.TearRuns && tipFactor != 1f)
                            {
                                // the edges over only by a tip's own limit: the same report at the factor 1 counts the rest (no candidate kept)
                                var p1 = step; p1.TearTipFactor = 1f;
                                r.ByFactor += st.Overstretched - ClothTear.Overstretched(sim.Graph, s, p1, full, 0);
                            }
                            var line = new StringBuilder($"step {stepNo}: over {st.Overstretched}; taken");
                            var taken = new List<ClothTearCandidate>();
                            for (int q = 0; q < s.TearReport.Length; q++)
                            {
                                var cd = s.TearReport[q];
                                taken.Add(cd);
                                r.Cand++;
                                if (cd.Preference != 0f) r.Keyed++;
                                if (!(cd.Ratio > limit)) r.BelowLimit++;
                                line.Append($" e{cd.Edge} {G(cd.Ratio)} k{G(cd.Preference)} tips {(tips.IsTip(cd.A) ? "A" : "-")}{(tips.IsTip(cd.B) ? "B" : "-")};");
                                dg.Add(cd.Edge); dg.Add(cd.Ratio);
                                var ch = ClothTear.Choose(sim.Graph, s, fans, cd, pos);
                                if (ch.Skipped) r.Skipped++; else r.Split++;
                                dg.Add(ch.Vertex); dg.Add(ch.Other); dg.Add(ch.Fan); dg.Add(ch.Positive);
                                foreach (int t in pos) dg.Add(t);
                                if ((mode == PullMode.Running || mode == PullMode.OffMarking) && !ch.Skipped) tips.Mark(ch.Vertex);
                            }
                            // the seed (once): after the first step with more than 8 over, one end (not an end of the 8 taken) of every candidate ranked 9th or lower
                            if (seed && r.SeedStep < 0 && st.Overstretched > ClothTear.MaxPerStep)
                            {
                                ClothTear.Overstretched(sim.Graph, s, step, full, 100000);
                                var takenEnds = new HashSet<int>(taken.SelectMany(x => new[] { x.A, x.B }));
                                for (int q = ClothTear.MaxPerStep; q < full.Length; q++)
                                {
                                    var cd = full[q];
                                    int e = !takenEnds.Contains(cd.A) ? cd.A : !takenEnds.Contains(cd.B) ? cd.B : -1;
                                    if (e >= 0 && tips.Mark(e)) r.Seeded++;
                                }
                                r.SeedStep = stepNo;
                                line.Append($" seeded {r.Seeded} tips from ranks 9-{full.Length}");
                            }
                            r.Steps.Add(line.ToString());
                        }
                    }
                }
                finally { full.Dispose(); }
                dg.Add(s.X[centre]);
                r.Hex = dg.Hex;
                r.Tips = tips.Count;
                r.End = $"({G(s.X[centre].x)}, {G(s.X[centre].y)}, {G(s.X[centre].z)})";
                return r;
            }
        }
        finally { JobsUtility.JobWorkerCount = saved; }
    }

    // ------------------------------------------------------------ helpers (UndressKernelTest's, so the pull's digest is OR5's)

    static List<ClothTearCandidate> List(NativeList<ClothTearCandidate> l) => Enumerable.Range(0, l.Length).Select(k => l[k]).ToList();

    /// <summary>The same candidates in the same order: edges, particles, ratio and key bits.</summary>
    static bool Same(List<ClothTearCandidate> a, List<ClothTearCandidate> b) =>
        a.Count == b.Count && a.Zip(b, (x, y) => x.Edge == y.Edge && x.A == y.A && x.B == y.B && BitConverter.SingleToInt32Bits(x.Ratio) == BitConverter.SingleToInt32Bits(y.Ratio)
                                                && BitConverter.SingleToInt32Bits(x.Preference) == BitConverter.SingleToInt32Bits(y.Preference)).All(z => z);

    static string Sha(NativeArray<float3> a)
    {
        var bytes = new byte[a.Length * 12];
        for (int i = 0; i < a.Length; i++)
        {
            Buffer.BlockCopy(BitConverter.GetBytes(a[i].x), 0, bytes, i * 12, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(a[i].y), 0, bytes, i * 12 + 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(a[i].z), 0, bytes, i * 12 + 8, 4);
        }
        return ShaOf(bytes);
    }

    static string ShaOf(byte[] bytes)
    {
        using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    /// <summary>A running digest of integers and floats (bits), for sequences of reports and split choices.</summary>
    sealed class Digest
    {
        readonly MemoryStream ms = new MemoryStream();
        public void Add(int v) { var b = BitConverter.GetBytes(v); ms.Write(b, 0, 4); }
        public void Add(float v) { var b = BitConverter.GetBytes(v); ms.Write(b, 0, 4); }
        public void Add(float3 v) { Add(v.x); Add(v.y); Add(v.z); }
        public string Hex => ShaOf(ms.ToArray());
    }

    /// <summary>A mesh's arrays for the kernel with one identity bone (positions are world positions).</summary>
    sealed class Synth : IDisposable
    {
        public ClothMeshData Mesh;
        public void Dispose()
        {
            if (Mesh.Vertices.IsCreated) Mesh.Vertices.Dispose();
            if (Mesh.Indices.IsCreated) Mesh.Indices.Dispose();
            if (Mesh.BoneIndex.IsCreated) Mesh.BoneIndex.Dispose();
            if (Mesh.BoneWeight.IsCreated) Mesh.BoneWeight.Dispose();
            if (Mesh.SkinMatrices.IsCreated) Mesh.SkinMatrices.Dispose();
        }
    }

    static Synth MakeSynth(IList<float3> v, IList<int> idx)
    {
        var s = new Synth();
        s.Mesh.Vertices = new NativeArray<float3>(v.ToArray(), Allocator.Persistent);
        s.Mesh.Indices = new NativeArray<int>(idx.ToArray(), Allocator.Persistent);
        s.Mesh.BoneIndex = new NativeArray<int4>(v.Count, Allocator.Persistent);
        var w = new float4[v.Count];
        for (int i = 0; i < w.Length; i++) w[i] = new float4(1f, 0f, 0f, 0f);
        s.Mesh.BoneWeight = new NativeArray<float4>(w, Allocator.Persistent);
        s.Mesh.SkinMatrices = new NativeArray<float4x4>(new[] { float4x4.identity }, Allocator.Persistent);
        return s;
    }

    static ClothGraph BuildGraph(IList<float3> v, IList<int> idx)
    {
        using (var s = MakeSynth(v, idx)) return ClothGraph.Build(s.Mesh, ClothBuildOptions.Defaults);
    }

    /// <summary>A sim of a synthetic mesh: every particle free with max distance <paramref name="maxDistance"/>, anchors at the rest.</summary>
    static ClothSim SimOf(IList<float3> v, IList<int> idx, float maxDistance)
    {
        var sim = new ClothSim(BuildGraph(v, idx));
        sim.State.SetMaxDistance(maxDistance);
        var s = sim.State;
        NativeArray<float3>.Copy(s.X, s.Anchor);
        NativeArray<float3>.Copy(s.X, s.AnchorOut);
        for (int i = 0; i < s.Count; i++) { s.P[i] = s.X[i]; s.X0[i] = s.X[i]; s.V[i] = float3.zero; }
        return sim;
    }

    /// <summary>A grid sheet of nx x nz vertices, spacing d, in the plane through origin spanned by axes u and w (UndressKernelTest.Sheet).</summary>
    static (List<float3> v, List<int> idx) Sheet(int nx, int nz, float d, float3 origin, float3 u, float3 w)
    {
        var v = new List<float3>();
        var idx = new List<int>();
        for (int k = 0; k < nz; k++)
            for (int i = 0; i < nx; i++) v.Add(origin + u * (i * d) + w * (k * d));
        for (int k = 0; k + 1 < nz; k++)
            for (int i = 0; i + 1 < nx; i++)
            {
                int a = k * nx + i, b = a + 1, c = a + nx, e = c + 1;
                if (((i + k) & 1) == 0) { idx.AddRange(new[] { a, c, b, b, c, e }); }
                else { idx.AddRange(new[] { a, c, e, a, e, b }); }
            }
        return (v, idx);
    }

    static int Nearest(NativeArray<float3> x, float3 p)
    {
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < x.Length; i++) { float d = math.distancesq(x[i], p); if (d < bd) { bd = d; best = i; } }
        return best;
    }

    /// <summary>The edit solve of a drag (Rule P2b) from the defaults: gravity 0, quasi-static, max distance lifted, friction 0.</summary>
    static ClothParams DragParams()
    {
        var p = ClothEditSolve.Params(ClothParams.Defaults, ClothEditSolve.DefaultCompression, true);
        p.QuasiStatic = true;
        p.OverrideFriction = true;
        p.OverrideStaticFriction = 0f;
        p.OverrideKineticFriction = 0f;
        return p;
    }
}
