// TearLookTest (Phase 7.3a, R3): the running stretch tear (DrapeSession.ArmRuns / StretchTear with K's ClothTearTips), headless, both
// variants (UndressTest's harness, parts LookH_E):
//   QE3   (report, to the lead, who rules `tearRuns`' default and the tips' factor) S0-3's tearable drags of 1 and 3 units on BR-Chan's top and bottom and
//         HERO107's top with `tearRuns` off, on at ClothPart.TearTipFactor 1.0 and on at 0.6: splits, the longest connected tear path in edges and units, the
//         pieces, whether the grabbed patch separated, and the steps in which more edges were over the limit than the 8 taken (the key had a choice) - against
//         OT14's 9 splits / 8 edges (1 unit) and 50 / 40 (3 units) on her top
//   QR3   a drag with `tearRuns` set on three times from one state (budgets 8 ms, 2 ms, unlimited): one drape SHA (7.3's OR1 form)
//   QI6   (runtime) `tearRuns` off: OR1's tearable drag gives OR1's drape SHA (7.3's to the bit); on: printed
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;

public static partial class UndressTest
{
    /// <summary>OR1's drape of the tearable drag of BR-Chan's top (7.3, K's identity record of 2026-11-12 15:37): plain, panel.</summary>
    const string DmOr1Drag = "res/b51f387b2234c3ebdb8d6caf1cbc78b1eb0a1284352130b72111e9cdf95cb8ad.bin", DmOr1DragPanel = "res/24e5e6060ce81458c0ee82dd4ee9b33adc7691d35c1a2bdef0f9610adf708690.bin";

    /// <summary>One drag of QE3: a session run to its end with the step probe counting the steps that reported and those with more than 8 over the limit.</summary>
    static (DrapeRun run, int steps, int over, int choice, int maxOver) DmDrag(Host h, string k, ClothGarmentKey key, bool top, float dist, out int centre)
    {
        int steps = 0, over = 0, choice = 0, maxOver = 0;
        ClothPart.SessionStepProbe = (node, i, step) =>
        {
            if (node != k) return;
            steps++;
            int o = i.Sim.State.TearOver;
            if (o > 0) over++;
            if (o > ClothTear.MaxPerStep) choice++;
            maxOver = Math.Max(maxOver, o);
        };
        try
        {
            var run = TearRun(h, k, key, S03Drag(h, k, key, top, dist, out centre), StudioOps.Labels.ClothDrag);
            return (run, steps, over, choice, maxOver);
        }
        finally { ClothPart.SessionStepProbe = null; }
    }

    static void LookH_E1_Running()
    {
        Group("QE3", "(report, to the lead) tearable drags of 1 and 3 units with tearRuns off, on at the tips' factor 1.0 and on at 0.6: splits, the longest tear path, pieces, the grabbed patch, the steps with a choice", () =>
        {
            float factor0 = ClothPart.TearTipFactor;
            try
            {
                foreach (var (name, hero, top, part, renderer) in new[]
                {
                    ("BR-Chan's top", false, true, "clothes:top", TopRenderer), ("BR-Chan's bottom", false, false, "clothes:bottom", BottomRenderer),
                    ("HERO107's top", true, true, "clothes:top", HeroTopRenderer),
                })
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, k, key) = TearTarget(hero, part, renderer, panel);
                    try
                    {
                        if (Inst(h, k, key) == null) { Check($"QE3{vt} {name}: the garment (present)", false, "no instance"); continue; }
                        TearValues(h, k, key, new { tearable = true });
                        foreach (float dist in new[] { 1f, 3f })
                            foreach (var (mode, runs, factor) in new[] { ("off", false, 1f), ("on, factor 1.0", true, 1f), ("on, factor 0.6", true, 0.6f) })
                            {
                                TearValues(h, k, key, new { tearable = true, tearRuns = runs });
                                ClothPart.TearTipFactor = factor;
                                int e0 = Entries(h);
                                var (run, steps, over, choice, maxOver) = DmDrag(h, k, key, top, dist, out int centre);
                                var s = run.Session;
                                var path = TearPath(h, k, key);
                                var inst = Inst(h, k, key);
                                bool grabbedPiece = inst.PieceSets.Any(set => set.Contains(centre));
                                var ops = DmOps(h, k, key);
                                string flags = string.Join(",", ops.Select(o => o.Flags));
                                Measure($"QE3{vt} {name} pulled {F(dist, 0)} unit(s), tearRuns {mode}: splits {s?.Splits}, skipped {s?.Skipped}, added {s?.Added}; the longest tear path {path.edges} edges, {F(path.units, 3)} units ({path.sets} paths); " +
                                        $"pieces {inst.PieceSets.Count} ({string.Join(", ", inst.PieceSets.Select(p => p.Length))} particles); the grabbed patch (particle {centre}) separated: {grabbedPiece}; steps {steps}, over the limit in {over}, " +
                                        $"with a choice (more than 8 over) in {choice}, the most over in a step {maxOver}; operations {ops.Count} flags [{flags}]; run {run.ErrorCode ?? "ok"}" +
                                        (name == "BR-Chan's top" ? $" (OT14: {(dist < 2f ? "9 splits, 8 edges" : "50 splits, 40 edges")})" : ""));
                                Check($"QE3{vt} {name} {F(dist, 0)} {mode}: the run ended (report only)", run.Done && run.ErrorCode == null, run.ErrorCode ?? "");
                                if (Entries(h) > e0) DmUndo(h);
                            }
                    }
                    finally { h.Dispose(); }
                }
            }
            finally { ClothPart.TearTipFactor = factor0; }
        });

        Group("QR3", "a drag with tearRuns on three times from one state (budgets 8 ms, 2 ms, unlimited): one drape SHA", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                int frameMs = ClothPart.ToolFrameMs;
                try
                {
                    if (Inst(h, k, key) == null) continue;
                    TearValues(h, k, key, new { tearable = true, tearRuns = true });   // the value set on explicitly (its default is off: the lead's ruling after QE3)
                    string d0 = DrapeName(h, k, key);
                    var drapes = new List<string>();
                    var errs = new List<string>();
                    foreach (int ms in new[] { 8, 2, 0 })
                    {
                        ClothPart.ToolFrameMs = ms;
                        int e0 = Entries(h);
                        var run = TearRun(h, k, key, S03Drag(h, k, key, true, 1f, out _), StudioOps.Labels.ClothDrag);
                        errs.Add(run.ErrorCode ?? "ok");
                        var ops = DmOps(h, k, key);
                        drapes.Add(DrapeName(h, k, key) + "/" + ops.Count + "/" + string.Join(",", ops.Select(o => o.Flags)));
                        if (Entries(h) > e0) DmUndo(h);
                    }
                    Info($"QR3{vt}: {string.Join(", ", errs)}; drapes/ops/flags {string.Join(" ", drapes)} (before {d0})");
                    Check($"QR3{vt}: a tearRuns drag three times from one state: one drape SHA with its tear log, the running flag on its operation (present: it tore)",
                          errs.All(e => e == "ok") && drapes.Distinct().Count() == 1 && !drapes[0].StartsWith(d0 + "/", StringComparison.Ordinal) && drapes[0].EndsWith("/1/4", StringComparison.Ordinal),
                          $"{drapes.Distinct().Count()} distinct, {drapes[0]}");
                }
                finally { ClothPart.ToolFrameMs = frameMs; h.Dispose(); }
            }
        });

        Group("QI6", "(runtime) tearRuns off: OR1's tearable drag of her top gives OR1's drape SHA (7.3's to the bit); on: printed", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, k, key) == null) continue;
                    TearValues(h, k, key, new { tearable = true, tearRuns = false });
                    int e0 = Entries(h);
                    var run = TearRun(h, k, key, S03Drag(h, k, key, true, 1f, out _), StudioOps.Labels.ClothDrag);
                    string off = DrapeName(h, k, key);
                    var opsOff = DmOps(h, k, key);
                    if (Entries(h) > e0) DmUndo(h);
                    TearValues(h, k, key, new { tearable = true, tearRuns = true });
                    e0 = Entries(h);
                    var run2 = TearRun(h, k, key, S03Drag(h, k, key, true, 1f, out _), StudioOps.Labels.ClothDrag);
                    string on = DrapeName(h, k, key);
                    var opsOn = DmOps(h, k, key);
                    string want = panel ? DmOr1DragPanel : DmOr1Drag;
                    Measure($"QI6{vt}: tearRuns off {off} ({opsOff.Count} operations, flags {string.Join(",", opsOff.Select(o => o.Flags))}); on {on} ({opsOn.Count} operations, flags {string.Join(",", opsOn.Select(o => o.Flags))}, {run2.Session?.Splits} splits); OR1 {want}");
                    Check($"QI6{vt}: tearRuns off gives OR1's drape (7.3's to the bit; present: it tore)", run.ErrorCode == null && off == want && opsOff.Count == 1 && opsOff[0].Flags == 0, $"{off} vs OR1 {want}");
                }
                finally { h.Dispose(); }
            }
        });
    }
}
