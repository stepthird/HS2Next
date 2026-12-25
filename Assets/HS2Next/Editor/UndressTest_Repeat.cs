// UndressTest: repeatability of the non-grab operations (spec 11; OR1G / OR4G hold the grab parts), in both variants (the lead's 05:47).
//   OR1  cloth.slide, cloth.tear (a stroke), cloth.cut (a line) on BR-Chan's bottom and a tearable drag of her top (S0-3's 1 unit), each five times from one
//        state through StudioOps (budgets 8 ms three times, 2 ms, unlimited): one drape SHA (the blob, its tear log in it) each (present: it differs from before)
//   OR3  cloth.takeoff of her bottom twice from one state (stage D changes nothing): stages A-C give the same final positions (present: they moved >= 2)
//   OR4  a Timeline of fixed-step cloth commands (a slide by 0.5, a «Tear» stroke, a cut line, a hole) played twice from a load: the same drape (the lead's
//        09:51 form: after each load physics and look off, nothing busy, the field ready, she does not play; the whole duration; present: the drape differs
//        from the loaded one)
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class UndressTest
{
    static object Pts(IEnumerable<Vector3> pts) => pts.Select(p => new[] { p.x, p.y, p.z }).ToArray();

    /// <summary>One operation five times from one state (budgets 8, 8, 8, 2, unlimited), each undone when it made an entry: the drapes and the errors.</summary>
    static (List<string> drapes, List<string> errs) Repeat5(Host h, string k, ClothGarmentKey key, Func<string> op)
    {
        int frameMs = ClothPart.ToolFrameMs;
        var drapes = new List<string>();
        var errs = new List<string>();
        try
        {
            foreach (int ms in new[] { 8, 8, 8, 2, 0 })
            {
                ClothPart.ToolFrameMs = ms;
                int e0 = Entries(h);
                errs.Add(op() ?? "ok");
                h.Rt.ApplyNow();
                h.Frames(2);
                drapes.Add(DrapeName(h, k, key) + "/" + (Inst(h, k, key)?.TearOperations ?? -1));
                if (Entries(h) > e0) h.Session.Commands.Undo();
                h.Rt.ApplyNow();
                h.Frames(2);
            }
        }
        finally { ClothPart.ToolFrameMs = frameMs; }
        return (drapes, errs);
    }

    static void Headless_J_Repeat()
    {
        Group("OR1", "cloth.slide, cloth.tear, cloth.cut and a tearable drag five times from one state (budgets 8 ms three times, 2 ms, unlimited): one drape SHA each", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) continue;
                    const string part = "clothes:bottom";
                    var user = ExecuteOptions.From(CommandSource.User);
                    var main = h.Part.Openings(br, key)?.FirstOrDefault(o => o.Main);
                    string d0 = DrapeName(h, br, key) + "/" + Inst(h, br, key).TearOperations;
                    var stroke = FrontLine(h, br, key, 0.25f, 0.5f, 8, out _);
                    var line = FrontLine(h, br, key, -0.25f, 0.5f, 8, out _);
                    var ops = new List<(string what, Func<string> op)>
                    {
                        ("cloth.slide by 0.5", () => RunErr(h, h.Ops.UndressSlide(br, part, key.Renderer, main?.Index.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0", 0.5f, null, o: user), "slide")),
                        ("cloth.tear (a stroke)", () => RunErr(h, h.Ops.UndressTear(br, part, key.Renderer, stroke, null, user), "tear")),
                        ("cloth.cut (a line)", () => RunErr(h, h.Ops.UndressCut(br, part, key.Renderer, "line", line, o: user), "cut")),
                    };
                    foreach (var (what, op) in ops)
                    {
                        var (drapes, errs) = Repeat5(h, br, key, op);
                        Info($"OR1{vt} {what}: {string.Join(", ", errs)}; drapes/ops {string.Join(" ", drapes)} (before {d0})");
                        Check($"OR1{vt}: {what} five times from one state (budgets 8, 8, 8, 2, unlimited): one drape SHA (present: it differs from before)",
                              errs.All(e => e == "ok") && drapes.Distinct().Count() == 1 && drapes[0] != d0, $"{drapes.Distinct().Count()} distinct, before {(drapes[0] != d0 ? "differs" : "same")}");
                    }
                }
                finally { h.Dispose(); }
                var (h2, br2, key2) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h2, br2, key2) == null) continue;
                    TearValues(h2, br2, key2, new { tearable = true, tearRuns = false });   // 7.3a: the identity line keeps 7.3's key (the lead's ruling of 2026-11-12)
                    string d0 = DrapeName(h2, br2, key2) + "/" + Inst(h2, br2, key2).TearOperations;
                    var (drapes, errs) = Repeat5(h2, br2, key2, () =>
                    {
                        var run = TearRun(h2, br2, key2, S03Drag(h2, br2, key2, true, 1f, out _), StudioOps.Labels.ClothDrag);
                        return run.ErrorCode == null ? null : run.ErrorCode + " " + run.Error;
                    });
                    Info($"OR1{vt} a tearable drag of her top (1 unit): {string.Join(", ", errs)}; drapes/ops {string.Join(" ", drapes)} (before {d0})");
                    Check($"OR1{vt}: a tearable drag five times from one state (budgets 8, 8, 8, 2, unlimited): one drape SHA with its tear log (present: it tore and differs from before)",
                          errs.All(e => e == "ok") && drapes.Distinct().Count() == 1 && drapes[0] != d0 && !drapes[0].EndsWith("/0"), $"{drapes.Distinct().Count()} distinct, {drapes[0]}");
                }
                finally { h2.Dispose(); }
            }
        });

        Group("OR3", "cloth.takeoff of her bottom twice from one state: stages A-C give the same final positions (present: they moved >= 2)", () =>
        {
            foreach (bool panel in Variants)
            {
                var (h, br, keys) = BrChanWith(panel, "clothes:bottom", BottomRenderer);
                try
                {
                    if (keys == null) continue;
                    var x0 = Here(h, br, keys[0]);
                    var shas = new List<ulong>();
                    var info = new List<string>();
                    float moved = 0f;
                    for (int pass = 0; pass < 2; pass++)
                    {
                        ulong sha = 0;
                        var run = h.Part.TakeOff(br, new TakeOffBegin
                        {
                            Part = "clothes:bottom",
                            StageD = f =>
                            {
                                var x = Inst(h, br, keys[0]).Sim.State.X;
                                var a = new Vector3[x.Length];
                                for (int i = 0; i < a.Length; i++) a[i] = x[i];
                                sha = Bits(a);
                                if (pass == 0) for (int i = 0; i < a.Length && i < x0.Length; i++) moved = Math.Max(moved, Vector3.Distance(a[i], x0[i]));
                                return OpResult.Success();
                            },
                        });
                        h.Until(() => run.Done, 180);
                        h.Rt.ApplyNow();
                        h.Frames(3);
                        shas.Add(sha);
                        info.Add($"{run.ErrorCode ?? "ok"} steps {run.Result.SlideSteps} / {run.Result.LiftSteps} / {run.Result.FallSteps} positions {sha:x16}");
                    }
                    Info($"OR3{Vt(panel)}: {string.Join("; ", info)}; the largest move from where worn {F(moved, 3)}; state {ClothesStates(h, br)[1]}");
                    Check($"OR3{Vt(panel)}: two take-offs from one state give the same final positions (present: moved {F(moved, 3)} >= 2)", shas[0] != 0 && shas[0] == shas[1] && moved >= 2f, string.Join(" / ", info));
                }
                finally { h.Dispose(); }
            }
        });

        Group("OR4", "a Timeline of fixed-step cloth commands (a slide by 0.5, a stroke, a cut line, a hole) played twice from a load: the same drape", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) continue;
                    var stroke = FrontLine(h, br, key, 0.25f, 0.5f, 8, out _);
                    var line = FrontLine(h, br, key, -0.25f, 0.5f, 8, out _);
                    var x = Here(h, br, key);
                    var (fwd, _) = Axes(h, br);
                    var kc = KeptParticles(h, br, key);
                    int bk = 0;
                    float bb = float.PositiveInfinity;
                    for (int i = 0; i < x.Length; i++) { if (!kc[i]) continue; float f = Vector3.Dot(x[i], fwd); if (f < bb) { bb = f; bk = i; } }
                    const string part = "clothes:bottom";
                    h.Ok(new
                    {
                        cmd = "timeline.build", duration = 6, tracks = new object[0], play = false,
                        events = new object[]
                        {
                            new { t = 0.1, @do = (object)new { cmd = "cloth.slide", key = br, part, by = 0.5 } },
                            new { t = 1.5, @do = (object)new { cmd = "cloth.tear", key = br, part, points = Pts(stroke) } },
                            new { t = 3.0, @do = (object)new { cmd = "cloth.cut", key = br, part, kind = "line", points = Pts(line) } },
                            new { t = 4.5, @do = (object)new { cmd = "cloth.cut", key = br, part, kind = "hole", at = Arr(x[bk]), radius = 0.2 } },
                        },
                    }, "timeline.build");
                    string path = (string)h.Ok(new { cmd = "scene.save", name = "or4_" + (panel ? "panel" : "plain"), overwrite = true, thumb = "placeholder", clock = "2026-11-11T00:00:00Z" }, "scene.save")["path"];
                    var drapes = new List<string>();
                    var loaded = new List<string>();
                    for (int k = 0; k < 2; k++)
                    {
                        h.Ok(new { cmd = "scene.load", path }, "scene.load");
                        h.Frames(5);
                        h.Until(() => h.Part.Instance(br, key) != null && h.Part.Busy(br) == ClothBusy.None, 30);
                        h.Ok(new { cmd = "chara.motion", key = br, physics = false, look = false }, "physics and look off after the load");
                        h.Frames(3);
                        BakeField(h, br);
                        h.Until(() => h.Part.Busy(br) == ClothBusy.None && h.Part.DrapeField(br, true).State == "ready" && !h.Part.Plays(br), 15);
                        loaded.Add(DrapeName(h, br, key));
                        var pb = h.Rt.GetPart<TimelinePlayback>();
                        h.Ok(new { cmd = "timeline.play" }, "timeline.play");
                        int frames = 0;
                        while ((pb.Player.Time < 5.95 || h.Part.Busy(br) != ClothBusy.None) && frames < 9000) { h.App.Frame(Dt); frames++; System.Threading.Thread.Sleep(1); }
                        h.Ok(new { cmd = "timeline.stop" }, "timeline.stop");
                        h.Until(() => h.Part.Busy(br) == ClothBusy.None, 30);
                        h.Rt.ApplyNow();
                        pb.CollectReplies();
                        int ops = Inst(h, br, key)?.TearOperations ?? -1;
                        drapes.Add(DrapeName(h, br, key) + "/" + ops + (pb.EventErrors > 0 ? " (errors " + pb.EventErrors + ": " + pb.LastEventError?.Message + ")" : ""));
                        Info($"OR4{vt} pass {k}: {frames} frames played, events fired {pb.EventsFired}, drape/ops {drapes.Last()}");
                    }
                    Info($"OR4{vt}: drapes {string.Join(" / ", drapes)}; loaded {string.Join(" / ", loaded)}");
                    Check($"OR4{vt}: played twice from a load, the same drape with three tear operations (present: it differs from the loaded drape)",
                          drapes[0] == drapes[1] && drapes[0].EndsWith("/3") && drapes[0].Split('/')[0] != loaded[0] && loaded[0] == loaded[1],
                          $"{string.Join(" / ", drapes)}; loaded {string.Join(" / ", loaded)}");
                }
                finally { h.Dispose(); }
            }
        });
    }
}
