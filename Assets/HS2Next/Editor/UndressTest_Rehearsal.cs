// UndressTest: OD10, the rehearsal (spec 17.2's OD10 line; report-only: every step prints its number, and a step that does nothing is a FAIL that stops at the
// lead). The trial outfit of 17.6 worn by BR-Chan (WARN "development input absent" for a missing mod), physics and look off, still at Idle_00; the skirt and
// the top made cloth by the fixture's use at the origin, and as the panel does («Make cloth», her root at (0, 10, 0)). Steps: cloth.parts of every part
// (renderers by name); cloth.openings of the skirt and the top (names, counts, every loop of the top's renderers); ten «Off 5 cm» of the skirt's waist (the
// panel's action); cloth.takeoff of the top and of the skirt (each undone after its numbers); a tearable 1-unit drag of the top; cloth.tear across the skirt;
// cloth.cut line across the top and a hole on its back; a grab of the top (the tool's path) to her right hand; a pose change (Chair_A) and the follow.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>(OD10 step 5) One tearable pull of S0-3's form by <paramref name="dist"/> units, its entry undone: the largest stretch ratio reached over the pull
    /// (OT2R's: an edge's length over the larger of its rest and half the median rest) and the splits.</summary>
    static (float dist, float ratio, int splits, string err) TearPull(Host h, string br, ClothGarmentKey key, float dist)
    {
        float worst = 0f;
        ClothPart.SessionStepProbe = (node, i, step) =>
        {
            if (node != br || !i.Key.Equals(key)) return;
            var g = i.Sim.Graph;
            var st = i.Sim.State;
            bool target = st.EdgeTarget.IsCreated && st.EdgeTarget.Length == g.Edges.Length;
            float floor = HS2Next.ClothKernel.ClothTear.MinRestOf(g);
            for (int e = 0; e < g.Edges.Length; e++)
            {
                float rest = target ? st.EdgeTarget[e] : g.EdgeRest[e];
                if (!(rest > 0f)) continue;
                rest = Math.Max(rest, floor);
                var ed = g.Edges[e];
                float r = Unity.Mathematics.math.distance(st.X[ed.x], st.X[ed.y]) / rest;
                if (r > worst) worst = r;
            }
        };
        DrapeRun run;
        int e0 = Entries(h);
        try { run = TearRun(h, br, key, S03Drag(h, br, key, true, dist, out _), StudioOps.Labels.ClothDrag); }
        finally { ClothPart.SessionStepProbe = null; }
        int splits = run.Session?.Splits ?? 0;
        if (Entries(h) > e0) { h.Session.Commands.Undo(); h.Rt.ApplyNow(); h.Frames(2); }
        return (dist, worst, splits, run.ErrorCode);
    }

    static void Headless_K_Rehearsal()
    {
        Group("OD10", "the rehearsal (report-only; a step that does nothing stops at the lead): the trial outfit of 17.6 on BR-Chan, every step of OD10 with its number", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var table = new List<string>();
                void Step(string id, string what, bool did, string number)
                {
                    table.Add($"| {id} | {what} | {number} |");
                    Check($"OD10{vt} {id}: {what}: did something (report-only)", did, number);
                }
                var h = NewHost();
                try
                {
                    string br = BrChan(h, physics: false);
                    Idle(h, br);
                    int put = 0;
                    foreach (var (path, guid, no, what) in TrialOutfit)
                    {
                        string r = TrialRef(h, br, path, guid, no);
                        if (r == null) { Warn($"development input absent: {what} ({guid}#{no}) is not in the catalogue; it is not worn"); continue; }
                        var op = h.Ops.ChangeItem(new[] { br }, "appearance." + path, r, ExecuteOptions.NotRecorded);
                        if (op != null && !op.Ok) { Warn($"{what}: {path} {r}: {op.Code} {op.Message}"); continue; }
                        put++;
                    }
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    // 1: cloth.parts
                    var pr = h.Ok(new { cmd = "cloth.parts", key = br }, "cloth.parts");
                    var rows = (pr["parts"] as JArray) ?? (pr["result"]?["parts"] as JArray) ?? new JArray();
                    var named = rows.Where(x => x["renderer"] != null && x["renderer"].Type != JTokenType.Null).Select(x => (string)x["part"] + " " + (string)x["renderer"]).ToList();
                    Info($"OD10{vt} cloth.parts: {string.Join("; ", rows.Select(x => $"{x["part"]} | {x["renderer"] ?? "(chains)"} | {x["ref"]} | vertices {x["vertices"]} | readable {x["readable"]}"))}");
                    Step("1", "cloth.parts of every part (renderers by name)", rows.Count > 0 && named.Count > 0, $"{put} of {TrialOutfit.Length} items worn; {rows.Count} rows, {named.Count} renderers named");
                    // the skirt and the top as cloth
                    var skirtW = Worn(h, br, "clothes:bottom");
                    var topParts = h.Part.Worn(br)?.FirstOrDefault(p => ClothPartKeys.Same(p.Part, "clothes:top"))?.Renderers.Where(w => w.Readable).ToList() ?? new List<ClothWornRenderer>();
                    if (!Check($"OD10{vt}: the skirt and the top are worn and readable (setup)", skirtW != null && skirtW.Readable && topParts.Count > 0, $"skirt {skirtW?.Renderer}, top {string.Join(", ", topParts.Select(w => w.Renderer))}")) continue;
                    var skirt = panel ? PanelCloth(h, br, "clothes:bottom", skirtW.Renderer) : Use(h, br, "clothes:bottom", ClothPartEntry.ModeStill, skirtW.Renderer);
                    var tops = new List<ClothGarmentKey>();
                    foreach (var w in topParts)
                    {
                        var k = panel ? PanelCloth(h, br, "clothes:top", w.Renderer, false) : Use(h, br, "clothes:top", ClothPartEntry.ModeStill, w.Renderer);
                        if (k != null) tops.Add(k.Value);
                    }
                    if (skirt == null || tops.Count == 0 || (!panel && BakeField(h, br) == null)) { Check($"OD10{vt}: the skirt and the top as cloth (setup)", false, $"skirt {skirt != null}, tops {tops.Count}"); continue; }
                    // the top's active renderer (the opened-front one is drawn in the half state only: hidden now)
                    var top = tops.OrderByDescending(k => { var ik = Inst(h, br, k); return ik?.Smr != null && ik.Smr.gameObject.activeInHierarchy ? 1 : 0; })
                                  .ThenByDescending(k => Inst(h, br, k)?.Sim?.Graph.ParticleCount ?? 0).First();
                    Info($"OD10{vt}: the top's renderer for steps 5-9: {top.Renderer}");
                    // 2: cloth.openings of the skirt and the top
                    var lines = new List<string>();
                    int openings = 0;
                    foreach (var k in new[] { skirt.Value }.Concat(tops))
                    {
                        var all = h.Part.Openings(br, k, all: true) ?? new List<ClothOpeningRow>();
                        var op = all.Where(x => x.Opening).ToList();
                        openings += op.Count;
                        lines.Add($"{k.Part} {k.Renderer}: loops {all.Count}, openings [{string.Join(", ", op.Select(x => x.Name + (x.Kind == ClothOpeningKinds.Band ? $"[band {x.Particles.Length}, sectors {x.Sectors}]" : $"#{x.Loop} {x.Edges} edges") + (x.Main ? "*" : "")))}]");
                        foreach (var b in op.Where(x => x.Kind == ClothOpeningKinds.Band && x.Sectors < 12)) Warn($"OD10{vt}: {k.Renderer}'s band covers {b.Sectors} of 16 sectors (fewer than 12 stops at the lead)");
                    }
                    foreach (var l in lines) Info($"OD10{vt} cloth.openings {l}");
                    Step("2", "cloth.openings of the skirt and the top", openings > 0, string.Join("; ", lines));
                    // 3: ten «Off 5 cm» of the skirt's waist (the panel's action)
                    var waist = h.Part.Openings(br, skirt.Value)?.FirstOrDefault(o => o.Main);
                    float moved = 0f;
                    int ok = 0, e0 = Entries(h);
                    string err3 = null;
                    for (int i = 0; i < 10 && waist != null; i++)
                    {
                        var o3 = ExecuteOptions.From(CommandSource.User);
                        o3.Label = StudioOps.Labels.ClothSlide;
                        var res = h.Ops.UndressSlide(br, "clothes:bottom", skirt.Value.Renderer, waist.Index.ToString(System.Globalization.CultureInfo.InvariantCulture), 0.5f, null, action: true, o: o3);
                        var run = Wait(h, res, "Off 5 cm");
                        if (run.ErrorCode != null) { err3 = run.ErrorCode + " " + run.Error; break; }
                        moved += run.Session?.Moved ?? 0f;
                        ok++;
                    }
                    var waistNow = h.Part.Openings(br, skirt.Value)?.FirstOrDefault(o => o.Main);
                    Step("3", "ten «Off 5 cm» of the skirt's waist", ok == 10 && moved > 1f, $"{ok} presses ({err3 ?? "ok"}), moved {F(moved, 3)} in all, entries +{Entries(h) - e0}; the band's remaining arclength {F(waist?.Remaining ?? float.NaN, 3)} -> {F(waistNow?.Remaining ?? float.NaN, 3)}");
                    // 4: cloth.takeoff of the top and of the skirt (each undone after)
                    foreach (var (part, what, kind) in new[] { ("clothes:top", "the top", 0), ("clothes:bottom", "the skirt", 1) })
                    {
                        var res = h.Ops.UndressTakeOff(br, part, null, true, null, -1, false, null, ExecuteOptions.From(CommandSource.User));
                        string err = RunErr(h, res, "take-off");
                        var t = (res.Value as TakeOffRun)?.Result;
                        var made = t?.StageD?.Value as TakeOffMade;
                        int state = ClothesStates(h, br)[kind];
                        Step("4", "cloth.takeoff of " + what, err == null && state == 2 && t != null && t.SlideSteps + t.LiftSteps + t.FallSteps > 0,
                             $"{err ?? "ok"}: steps {t?.SlideSteps} / {t?.LiftSteps} / {t?.FallSteps}, stuck {t?.Stuck} {t?.StuckAt}, forced {t?.Forced} [{string.Join("; ", t?.OpeningsForced ?? new List<string>())}], renderers [{string.Join(", ", t?.Renderers ?? new List<string>())}], left out [{string.Join(", ", t?.LeftOut ?? new List<string>())}], crossed [{string.Join(", ", t?.Crossed ?? new List<string>())}]; item {made?.Item ?? "null"} ({made?.Unavailable}); state {state}");
                        if (err == null) { h.Session.Commands.Undo(); h.Rt.ApplyNow(); h.Frames(3); }
                    }
                    // 5 (the lead's 12:0x): S0-3's tearable pulls of 0.5, 1.0, 1.5 and 2.0 units from one start state (each undone): the largest stretch ratio of
                    // each (OT2R's) and its splits; the gentle 0.5 must not tear; the first pull that tears is the number the owner's checklist and OP13 say
                    TearValues(h, br, top, new { tearable = true });
                    var pulls = new List<(float dist, float ratio, int splits, string err)>();
                    foreach (float dist in new[] { 0.5f, 1.0f, 1.5f, 2.0f }) pulls.Add(TearPull(h, br, top, dist));
                    var tore = pulls.Where(pp => pp.dist >= 1f && pp.splits > 0).ToList();
                    string firstAt = tore.Count > 0 ? $"tears first at {F(tore[0].dist, 1)} units, ratio {F(tore[0].ratio, 3)}" : "no pull up to 2.0 units tears";
                    Step("5", "tearable pulls of the top (S0-3's) of 0.5, 1.0, 1.5 and 2.0 units at the default limit", pulls.All(pp => pp.err == null) && pulls[0].splits == 0 && tore.Count > 0,
                         $"{firstAt}; " + string.Join("; ", pulls.Select(pp => $"{F(pp.dist, 1)}: ratio {F(pp.ratio, 3)}, splits {pp.splits}{(pp.err != null ? " " + pp.err : "")}")) + $" (limit {F(Inst(h, br, top)?.Values.TearLimit ?? float.NaN, 2)})");
                    // 6: cloth.tear across the skirt
                    var stroke = FrontLine(h, br, skirt.Value, 0f, 0.5f, 8, out _);
                    var tr = Wait(h, h.Ops.UndressTear(br, "clothes:bottom", skirt.Value.Renderer, stroke, null, ExecuteOptions.From(CommandSource.User)), "cloth.tear");
                    Step("6", "cloth.tear across the skirt", tr.ErrorCode == null && (tr.Session?.Added ?? 0) > 0,
                         $"{tr.ErrorCode ?? "ok"}: the stroke {F(PolyLength(stroke), 3)} units, splits {tr.Session?.Splits}, clipped {tr.Session?.Clipped}, added {tr.Session?.Added}, pieces {tr.Session?.Pieces}");
                    // 7: cloth.cut line across the top and a hole on its back
                    var line = FrontLine(h, br, top, 0f, 0.5f, 8, out _);
                    var cut = Wait(h, h.Ops.UndressCut(br, "clothes:top", top.Renderer, "line", line, o: ExecuteOptions.From(CommandSource.User)), "cloth.cut line");
                    Step("7", "cloth.cut line across the top", cut.ErrorCode == null && (cut.Session?.Clipped ?? 0) > 0,
                         $"{cut.ErrorCode ?? "ok"}: the line {F(PolyLength(line), 3)} units, clipped {cut.Session?.Clipped}, added {cut.Session?.Added}, pieces {cut.Session?.Pieces}");
                    var xt = Here(h, br, top);
                    var (fwd, _) = Axes(h, br);
                    var kt = KeptParticles(h, br, top);
                    int bk = 0;
                    float bb = float.PositiveInfinity;
                    for (int i = 0; i < xt.Length; i++) { if (!kt[i]) continue; float f = Vector3.Dot(xt[i], fwd); if (f < bb) { bb = f; bk = i; } }
                    var hole = Wait(h, h.Ops.UndressCut(br, "clothes:top", top.Renderer, "hole", at: xt[bk], radius: 0.2f, o: ExecuteOptions.From(CommandSource.User)), "cloth.cut hole");
                    Step("7", "cloth.cut hole on the top's back", hole.ErrorCode == null && (hole.Session?.Removed ?? 0) > 0,
                         $"{hole.ErrorCode ?? "ok"}: removed {hole.Session?.Removed}, added {hole.Session?.Added}; tear operations on the top {Inst(h, br, top)?.TearOperations}");
                    // 8: a grab of the top to her right hand (the tool's path)
                    var tg = ToolGrabToHand(h, br, top);
                    var grow = h.Part.Grabs(br)?.LastOrDefault();
                    Step("8", "a grab of the top to her right hand", tg.Run?.ErrorCode == null && tg.Run?.Session?.Committed == true && grow != null,
                         $"{tg.PressError ?? tg.Run?.ErrorCode ?? "ok"}: the grabbed particle {tg.Particle} started {F(tg.Start, 3)} from the hand's skin; target {grow?.Target?.Kind} {grow?.Target?.Bone}; reach {(grow?.Reach.HasValue == true ? F(grow.Reach.Value, 4) : "null")}");
                    // 9: a pose change and the follow
                    var hand0 = BonePos(h, br, ClothPart.HandR);
                    int f0 = Entries(h);
                    h.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 1, no = 11, time = 0f, speed = 0f }, "Chair_A");
                    double t0 = Clock();
                    h.Until(() => Entries(h) > f0 && TopLabel(h) == FollowLabel && h.Part.Busy(br) == ClothBusy.None, 15);
                    double secs = Clock() - t0;
                    var g9 = grow != null ? GrabRow(h, br, grow.Grab) : null;
                    Step("9", "a pose change (Chair_A) and the follow", TopLabel(h) == FollowLabel && g9?.Reach != null,
                         $"the hand moved {F(Vector3.Distance(hand0, BonePos(h, br, ClothPart.HandR)), 3)}; «Grab follows» after {F(secs, 2)} s (headless); reach {(g9?.Reach.HasValue == true ? F(g9.Reach.Value, 4) : "null")}");
                }
                finally
                {
                    h.Dispose();
                    Info($"OD10{vt} table:");
                    Info("| step | what | number |");
                    foreach (var l in table) Info(l);
                }
            }
        });
    }
}
