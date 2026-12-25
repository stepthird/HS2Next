// UndressTest: the history walk of spec 14.1 and the stage-4 checks left by stages 1-3 (Phase 7.3, R4), each in both variants (the lead's 05:47) unless a fixture.
//   OU1  every operation of 14.1 through StudioOps on BR-Chan's bottom (a slide, a «Tear» stroke, a cut line, a hole, «Mend the last tear», «Mend all
//        tears», a follow, a grab move, a release, «Tears when pulled», a take-off, «Put back on») and a tearable drag of her top that tore: one entry each
//        with its label; undo gives the block and the instance before (drape, copy vertices, tear operations, grabs, the slot's state), redo the ones after
//   OB4  cloth.takeoff with item false: no bake asked, the slot off, one entry «Take off»
//   OC1  a one-piece top (the first of the catalogue's first 200 top rows with Coordinate 1 that has a readable renderer) taken off takes its bottom off
//        (HS2's coupling); NOT READ (a WARN) when none
//   OC2  (R's part, headless) «Put back on» after a take-off: the state on, one entry «Clothes», the garment drawn as before the take-off bit for bit (the
//        item is a graphics row's: none headless)
//   OC4  after her top's take-off the body's _alpha_a / _alpha_b equal those of the top's state off without cloth
//   OD9  BR-Chan's boots: two counted islands (the quarter rule, printed), their leg_L / leg_R openings each on its own counted island, no main opening
//   OM8  (fixture, no character) a sheet dropped 2.5 units onto a plane ends by the take-off's mean-height rule (mean height moved < 0.001 over 30 steps,
//        damping 8, ClothTakeOffRun's constants restated here) within 300 steps (present: the drop >= 2)
//   OT12 torn (a hole) + re-painted weights: each added vertex's weights are its parents' merged by t and renormalised to four (<= 1e-6; a split vertex's
//        are its parent's bit for bit); saved and loaded: the weights, the copy and the drape bit for bit (present: added > 0)
//   OW5H, OW6H, OW8H, OW9H  the numbers OW5, OW6, OW8, OW9 need, headless (printed; T judges them in the player)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public static partial class UndressTest
{
    // ------------------------------------------------------------ OU1

    /// <summary>A snapshot for OU1: the garment (LifeOf) and the slot's clothes state.</summary>
    static string WalkSnap(Host h, string k, ClothGarmentKey key, int kind)
    {
        var s = LifeOf(h, k, key);
        return $"drape {s.Drape} | vertices {s.Vertices} | ops {s.Ops} | block grabs {s.Rows} | state {ClothesStates(h, k)[kind]}";
    }

    /// <summary>One operation of 14.1: its entry (one, labelled), undo to the snapshot before, redo to the one after. The op returns null or its failure.</summary>
    static void WalkOne(Host h, string k, ClothGarmentKey key, int kind, string what, string label, Func<string> op, string vt, Func<string> present = null)
    {
        h.Rt.ApplyNow();
        h.Frames(2);
        string before = WalkSnap(h, k, key, kind);
        int e0 = Entries(h);
        string err = op();
        h.Rt.ApplyNow();
        h.Frames(2);
        string after = WalkSnap(h, k, key, kind);
        var labels = h.Session.Commands.UndoList.Take(Math.Max(0, Entries(h) - e0)).Select(x => x.Label).ToList();
        string pres = present?.Invoke();
        var u = h.Session.Commands.Undo();
        h.Rt.ApplyNow();
        h.Frames(3);
        string undone = WalkSnap(h, k, key, kind);
        var r = h.Session.Commands.Redo();
        h.Rt.ApplyNow();
        h.Frames(3);
        string redone = WalkSnap(h, k, key, kind);
        Info($"OU1{vt} {what}: {err ?? "ok"}; entries [{string.Join(", ", labels)}]; before {before}; after {after}; undo {u.Code ?? "ok"}: {undone}; redo {r.Code ?? "ok"}: {redone}{(pres != null ? "; " + pres : "")}");
        Check($"OU1{vt} {what}: one entry «{label}»; undo gives the block and the instance before, redo the ones after (drape, copy vertices, tear operations, grabs, state)",
              err == null && labels.Count == 1 && labels[0] == label && u.Ok && r.Ok && undone == before && redone == after,
              $"{err}; entries [{string.Join(", ", labels)}]; undo {(undone == before ? "=" : "differs: " + undone)}; redo {(redone == after ? "=" : "differs: " + redone)}");
    }

    static string RunErr(Host h, OpResult r, string what)
    {
        if (!r.Ok) return what + " refused: " + r.Code + " " + r.Message;
        if (r.Value is DrapeRun) { var run = Wait(h, r, what); return run.ErrorCode == null ? null : what + ": " + run.ErrorCode + " " + run.Error; }
        if (r.Value is TakeOffRun t) { h.Until(() => t.Done, 180); h.Rt.ApplyNow(); h.Frames(2); return t.ErrorCode == null ? null : what + ": " + t.ErrorCode + " " + t.Error; }
        return null;
    }

    /// <summary>A line of <paramref name="count"/> points across the kept garment's front at height <paramref name="dy"/> from its centroid (OT6's way).</summary>
    static List<Vector3> FrontLine(Host h, string k, ClothGarmentKey key, float dy, float half, int count, out int front)
    {
        var x = Here(h, k, key);
        var (fwd, right) = Axes(h, k);
        var kc = KeptParticles(h, k, key);
        var cen = Vector3.zero;
        int n = 0;
        for (int i = 0; i < x.Length; i++) if (kc[i]) { cen += x[i]; n++; }
        cen /= Math.Max(1, n);
        front = 0;
        float best = float.NegativeInfinity;
        for (int i = 0; i < x.Length; i++) { if (!kc[i] || Math.Abs(x[i].y - (cen.y + dy)) > 0.3f) continue; float f = Vector3.Dot(x[i], fwd); if (f > best) { best = f; front = i; } }
        return SurfaceLine(x, kc, x[front] - right * half, x[front] + right * half, count);
    }

    static void Headless_I_Walk()
    {
        Group("OU1", "every operation of 14.1 makes one entry with its label; undo and redo restore the block and the instance (drape, copy vertices, tear operations, grabs, state)", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) { Check("OU1" + vt + ": the bottom as cloth", false, "none"); continue; }
                    const string part = "clothes:bottom";
                    string rn = key.Renderer;
                    var user = ExecuteOptions.From(CommandSource.User);
                    var main = h.Part.Openings(br, key)?.FirstOrDefault(o => o.Main);
                    WalkOne(h, br, key, 1, "a slide by 0.5", StudioOps.Labels.ClothSlide,
                            () => RunErr(h, h.Ops.UndressSlide(br, part, rn, main?.Index.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "0", 0.5f, null, o: user), "slide"), vt);
                    var stroke = FrontLine(h, br, key, 0.25f, 0.5f, 8, out _);
                    WalkOne(h, br, key, 1, "a «Tear» stroke across her bottom's front", StudioOps.Labels.ClothTear, () => RunErr(h, h.Ops.UndressTear(br, part, rn, stroke, null, user), "tear"), vt);
                    var line = FrontLine(h, br, key, -0.25f, 0.5f, 8, out _);
                    WalkOne(h, br, key, 1, "a cut line lower on her bottom's front", StudioOps.Labels.ClothCut, () => RunErr(h, h.Ops.UndressCut(br, part, rn, "line", line, o: user), "cut"), vt);
                    var x = Here(h, br, key);
                    var (fwd, _) = Axes(h, br);
                    var kc = KeptParticles(h, br, key);
                    int bk = 0;
                    float bb = float.PositiveInfinity;
                    for (int i = 0; i < x.Length; i++) { if (!kc[i]) continue; float f = Vector3.Dot(x[i], fwd); if (f < bb) { bb = f; bk = i; } }
                    WalkOne(h, br, key, 1, "a hole on her bottom's back", StudioOps.Labels.ClothHole, () => RunErr(h, h.Ops.UndressCut(br, part, rn, "hole", at: x[bk], radius: 0.2f, o: user), "hole"), vt);
                    WalkOne(h, br, key, 1, "«Mend the last tear»", StudioOps.Labels.ClothMend, () => RunErr(h, h.Ops.UndressUntear(br, part, rn, true, user), "mend last"), vt);
                    WalkOne(h, br, key, 1, "«Mend all tears»", StudioOps.Labels.ClothMend, () => RunErr(h, h.Ops.UndressUntear(br, part, rn, false, user), "mend all"), vt);
                    // a grab to an item at her side (no entry), then the follow, the grab move and the release
                    x = Here(h, br, key);
                    var inst = Inst(h, br, key);
                    int p = FrontParticle(inst, x);
                    string item = Key(h.Ok(new { cmd = "item.add", no = 399, undo = false }, "item.add"));
                    h.Ok(new { cmd = "obj.transform", key = item, pos = Arr(x[p]), undo = false }, "the item at her front");
                    h.Frames(3);
                    string gid = GrabOf(h.Ok(new { cmd = "cloth.grab", key = br, part, renderer = rn, at = Arr(x[p]), to = new { key = item, offset = new[] { 0f, 0f, 0f } }, undo = false }, "cloth.grab"));
                    For(h, 0.5);
                    WalkOne(h, br, key, 1, "cloth.follow after the item moved 0.25 (60 steps)", StudioOps.Labels.ClothFollow, () =>
                    {
                        h.Session.Set(item, "transform.pos", UnityObjects.V(x[p] + new Vector3(0f, 0f, 0.25f)), ExecuteOptions.NotRecorded);
                        return RunErr(h, h.Ops.UndressFollow(br, 60, user), "follow");
                    }, vt);
                    WalkOne(h, br, key, 1, "cloth.grab.move to a point (60 steps)", StudioOps.Labels.ClothGrab,
                            () => RunErr(h, h.Ops.UndressGrabMove(br, part, rn, gid, ClothPoint.World(new Vec3(x[p].x + 0.2f, x[p].y, x[p].z + 0.3f)), 60, user), "grab move"), vt);
                    WalkOne(h, br, key, 1, "«Release» of the grab", StudioOps.Labels.ClothRelease, () => RunErr(h, h.Ops.UndressGrabRelease(br, part, rn, gid, user), "release"), vt);
                    var co = ExecuteOptions.From(CommandSource.User);
                    co.Label = StudioOps.Labels.Cloth;
                    WalkOne(h, br, key, 1, "«Tears when pulled» on", StudioOps.Labels.Cloth, () =>
                    {
                        var s = h.Ops.ClothSet(br, part, rn, new JObject { [ClothValues.Tearable] = true }, StudioOps.ClothScopePart, co);
                        return s.Ok ? null : "cloth.set " + s.Code + " " + s.Message;
                    }, vt);
                    WalkOne(h, br, key, 1, "cloth.takeoff without the item", StudioOps.Labels.ClothTakeOff,
                            () => RunErr(h, h.Ops.UndressTakeOff(br, part, null, false, null, -1, false, null, user), "take-off"), vt);
                    WalkOne(h, br, key, 1, "«Put back on»", StudioOps.Labels.Clothes, () => { var s = h.Ops.UndressPutBackOn(br, part, user); return s.Ok ? null : "put back on " + s.Code + " " + s.Message; }, vt);
                }
                finally { h.Dispose(); }
                // a tearable drag of her top that tore: «Drag» with the tear log in its drape
                var (h2, br2, key2) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h2, br2, key2) == null) { Check("OU1" + vt + ": the top as cloth", false, "none"); continue; }
                    TearValues(h2, br2, key2, new { tearable = true });
                    WalkOne(h2, br2, key2, 0, "a tearable 1-unit drag of her top (S0-3's) that tore", StudioOps.Labels.ClothDrag, () =>
                    {
                        var run = TearRun(h2, br2, key2, S03Drag(h2, br2, key2, true, 1f, out _), StudioOps.Labels.ClothDrag);
                        return run.ErrorCode == null ? null : "drag " + run.ErrorCode + " " + run.Error;
                    }, vt, () => "tear operations " + (Inst(h2, br2, key2)?.TearOperations ?? -1));
                }
                finally { h2.Dispose(); }
            }
        });

        // ------------------------------------------------------------ OB4, OC2
        Group("OB4", "cloth.takeoff with item false: no bake asked, the slot off, one entry «Take off»", () =>
        {
            foreach (bool panel in Variants)
            {
                var (h, br, keys) = BrChanWith(panel, "clothes:bottom", BottomRenderer);
                try
                {
                    if (keys == null) continue;
                    int e0 = Entries(h);
                    var res = h.Ops.UndressTakeOff(br, "clothes:bottom", null, false, null, -1, false, null, ExecuteOptions.From(CommandSource.User));
                    string err = RunErr(h, res, "take-off");
                    var run = res.Value as TakeOffRun;
                    var made = run?.Result?.StageD?.Value as TakeOffMade;
                    var labels = h.Session.Commands.UndoList.Take(Math.Max(0, Entries(h) - e0)).Select(x => x.Label).ToList();
                    int state = ClothesStates(h, br)[1];
                    Info($"OB4{Vt(panel)}: {err ?? "ok"}; steps {run?.Result?.SlideSteps} / {run?.Result?.LiftSteps} / {run?.Result?.FallSteps}; item {made?.Item ?? "null"}, unavailable \"{made?.Unavailable}\", name {made?.Name ?? "null"}; state {state}; entries [{string.Join(", ", labels)}]");
                    Check($"OB4{Vt(panel)}: the take-off ended; no item and no bake asked (no unavailable text); the slot off; one entry «Take off»",
                          err == null && made != null && made.Item == null && made.Unavailable == null && made.Name == null && state == 2 && labels.Count == 1 && labels[0] == StudioOps.Labels.ClothTakeOff,
                          $"{err}; item {made?.Item}, unavailable \"{made?.Unavailable}\", state {state}, entries [{string.Join(", ", labels)}]");
                }
                finally { h.Dispose(); }
            }
        });

        Group("OC2", "(R's part, headless) «Put back on» after a take-off: the state on, one entry «Clothes», the garment as before the take-off bit for bit", () =>
        {
            foreach (bool panel in Variants)
            {
                var (h, br, keys) = BrChanWith(panel, "clothes:bottom", BottomRenderer);
                try
                {
                    if (keys == null) continue;
                    var key = keys[0];
                    var s0 = LifeOf(h, br, key);
                    string err = RunErr(h, h.Ops.UndressTakeOff(br, "clothes:bottom", null, false, null, -1, false, null, ExecuteOptions.From(CommandSource.User)), "take-off");
                    var off = LifeOf(h, br, key);
                    int sOff = ClothesStates(h, br)[1];
                    int e0 = Entries(h);
                    var pb = h.Ops.UndressPutBackOn(br, "clothes:bottom", ExecuteOptions.From(CommandSource.User));
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    var on = LifeOf(h, br, key);
                    int sOn = ClothesStates(h, br)[1];
                    var labels = h.Session.Commands.UndoList.Take(Math.Max(0, Entries(h) - e0)).Select(x => x.Label).ToList();
                    Info($"OC2{Vt(panel)}: take-off {err ?? "ok"} (state {sOff}, {off}); «Put back on» {(pb.Ok ? "ok" : pb.Code + " " + pb.Message)}: state {sOn}, entries [{string.Join(", ", labels)}], {on}; before {s0}; the item: none headless (a graphics row's)");
                    Check($"OC2{Vt(panel)}: present: the take-off set the slot off and the garment slept", err == null && sOff == 2 && off.Sleeping, $"state {sOff}, sleeping {off.Sleeping}");
                    Check($"OC2{Vt(panel)}: «Put back on»: the state on, one entry «Clothes», the garment drawn as before the take-off (drape, copy bit for bit)",
                          pb.Ok && sOn == 0 && labels.Count == 1 && labels[0] == StudioOps.Labels.Clothes && on.Exists && !on.Sleeping && on.Drape == s0.Drape && on.Mesh == s0.Mesh && on.Vertices == s0.Vertices,
                          $"state {sOn}, entries [{string.Join(", ", labels)}], {on} vs {s0}");
                }
                finally { h.Dispose(); }
            }
        });

        // ------------------------------------------------------------ OC1
        Group("OC1", "a one-piece top (Coordinate 1, the catalogue's first 200 top rows) taken off takes its bottom off (HS2's coupling); NOT READ when none", () =>
        {
            foreach (bool panel in Variants)
            {
                var h = NewHost();
                try
                {
                    string br = BrChan(h, physics: false);
                    Idle(h, br);
                    var list = h.Call(new { cmd = "chara.edit.list", key = br, path = "coord.clothes.top.item", limit = 200, columns = new[] { "Coordinate" } });
                    var rows = (list["rows"] as JArray) ?? (list["result"]?["rows"] as JArray) ?? new JArray();
                    var one = rows.Where(r => ((string)(r["values"]?["Coordinate"] ?? r["Coordinate"])) == "1").Select(r => (string)r["ref"]).Where(r => r != null).ToList();
                    Info($"OC1{Vt(panel)}: top rows read {rows.Count}, one-piece (Coordinate 1) {one.Count}: {string.Join(", ", one.Take(8))}");
                    ClothGarmentKey? key = null;
                    string chosen = null;
                    foreach (var rf in one.Take(6))
                    {
                        var op = h.Ops.ChangeItem(new[] { br }, "appearance.coord.clothes.top.item", rf, ExecuteOptions.NotRecorded);
                        h.Rt.ApplyNow();
                        h.Frames(3);
                        var w = op?.Ok == true ? Worn(h, br, "clothes:top") : null;
                        if (w == null || !w.Readable) { Info($"  {rf}: {(op?.Ok == true ? "no readable renderer" : op?.Code + " " + op?.Message)}"); continue; }
                        chosen = rf;
                        key = panel ? PanelCloth(h, br, "clothes:top", w.Renderer) : Use(h, br, "clothes:top", ClothPartEntry.ModeStill, w.Renderer);
                        break;
                    }
                    if (chosen == null) { Warn($"OC1{Vt(panel)} NOT READ: no one-piece top with a readable renderer among the first 200 rows ({one.Count} with Coordinate 1)"); continue; }
                    if (key == null || (!panel && BakeField(h, br) == null)) { Check($"OC1{Vt(panel)}: the one-piece top {chosen} as cloth", false, "none"); continue; }
                    var cl = h.Ok(new { cmd = "chara.edit.clothes", key = br, kind = "bottom" }, "chara.edit.clothes");
                    int[] s0 = ClothesStates(h, br);
                    string err = RunErr(h, h.Ops.UndressTakeOff(br, "clothes:top", null, false, null, -1, false, null, ExecuteOptions.From(CommandSource.User)), "take-off");
                    int[] s1 = ClothesStates(h, br);
                    Info($"OC1{Vt(panel)}: {chosen} ({key.Value.Renderer}); flags {Short((cl["flags"] ?? cl["result"]?["flags"])?.ToString(Newtonsoft.Json.Formatting.None))}; take-off {err ?? "ok"}; states {string.Join(" ", s0)} -> {string.Join(" ", s1)}");
                    Info($"OC1{Vt(panel)}: a one-piece top found and worn as cloth ({chosen})");
                    Check($"OC1{Vt(panel)}: the take-off set the top off and, by HS2's coupling, its bottom off", err == null && s1[0] == 2 && s1[1] == 2, $"states {string.Join(" ", s0)} -> {string.Join(" ", s1)}");
                }
                finally { h.Dispose(); }
            }
        });

        // ------------------------------------------------------------ OC4
        Group("OC4", "after her top's take-off the body's _alpha_a / _alpha_b equal those of the top's state off without cloth", () =>
        {
            foreach (bool panel in Variants)
            {
                (float? a, float? b) Masks(Host hh, string k)
                {
                    var r = hh.Ok(new { cmd = "chara.edit.clothes", key = k }, "chara.edit.clothes");
                    var body = (r["masks"] ?? r["result"]?["masks"])?["body"];
                    return (body?.Value<float?>("_alpha_a"), body?.Value<float?>("_alpha_b"));
                }
                (float? a, float? b) took = (null, null), plain = (null, null), worn = (null, null);
                string err = "no scene";
                var (h, br, keys) = BrChanWith(panel, "clothes:top", TopRenderer);
                try
                {
                    if (keys == null) continue;
                    worn = Masks(h, br);
                    err = RunErr(h, h.Ops.UndressTakeOff(br, "clothes:top", null, false, null, -1, false, null, ExecuteOptions.From(CommandSource.User)), "take-off");
                    took = Masks(h, br);
                }
                finally { h.Dispose(); }
                var h2 = NewHost();
                try
                {
                    string br2 = BrChan(h2, physics: false);
                    Idle(h2, br2);
                    if (panel) { h2.Ok(new { cmd = "obj.transform", key = br2, pos = new[] { 0f, 10f, 0f } }, "her root at (0, 10, 0)"); h2.Rt.ApplyNow(); h2.Frames(3); }
                    h2.Ok(new { cmd = "chara.clothes", key = br2, states = new Dictionary<string, int> { ["top"] = 2 } }, "top off");
                    h2.Rt.ApplyNow();
                    h2.Frames(2);
                    plain = Masks(h2, br2);
                }
                finally { h2.Dispose(); }
                string S((float? a, float? b) m) => $"({(m.a.HasValue ? G(m.a.Value) : "null")}, {(m.b.HasValue ? G(m.b.Value) : "null")})";
                Info($"OC4{Vt(panel)}: body _alpha_a / _alpha_b worn {S(worn)}; after the take-off {S(took)} ({err ?? "ok"}); the top's state off without cloth {S(plain)}");
                Check($"OC4{Vt(panel)}: after the take-off the body's _alpha_a / _alpha_b equal the state-off values (present: both read)",
                      err == null && took.a.HasValue && took.b.HasValue && plain.a.HasValue && plain.b.HasValue && took.a == plain.a && took.b == plain.b, $"{S(took)} vs {S(plain)}");
            }
        });

        // ------------------------------------------------------------ OD9
        Group("OD9", "BR-Chan's boots: two counted islands (the quarter rule), leg_L and leg_R each on its own counted island, no main opening", () =>
        {
            foreach (bool panel in Variants)
            {
                var h = NewHost();
                try
                {
                    string br = BrChan(h, physics: false);
                    Idle(h, br);
                    var k = panel ? PanelCloth(h, br, "clothes:shoes", "cf_shoes_himoboots") : Use(h, br, "clothes:shoes", ClothPartEntry.ModeStill, "cf_shoes_himoboots");
                    if (k == null || (!panel && BakeField(h, br) == null)) continue;
                    var g = Inst(h, br, k.Value).Sim.Graph;
                    var loops = ClothOpenings.Loops(g);
                    var counted = Enumerable.Range(0, loops.IslandSize.Length).Where(i => ClothOpenings.Counted(loops, i)).ToList();
                    var rows = h.Part.Openings(br, k.Value) ?? new List<ClothOpeningRow>();
                    var legs = rows.Where(o => o.Name == ClothOpeningNames.LegL || o.Name == ClothOpeningNames.LegR).ToList();
                    Info($"OD9{Vt(panel)}: islands {loops.IslandSize.Length} (largest {loops.LargestIslandSize}; sizes {string.Join(" ", loops.IslandSize.Select((n, i) => i + ":" + n))}); counted [{string.Join(", ", counted.Select(i => i + " (" + loops.IslandSize[i] + ")"))}]; openings {string.Join(", ", rows.Select(o => o.Name + "#" + o.Loop + " island " + o.Island + (o.Main ? "*" : "")))}");
                    // the lead's 10:53 (3): in the panel variant the count of counted islands is printed, not judged (the flaps removed shrink the shells)
                    Check($"OD9{Vt(panel)}: {(panel ? "" : "two counted islands, ")}leg_L and leg_R each on its own counted island, no main (present: islands printed, {counted.Count} counted)",
                          (panel || counted.Count == 2) && legs.Count == 2 && legs.Select(o => o.Name).Distinct().Count() == 2 && legs.Select(o => o.Island).Distinct().Count() == 2 && legs.All(o => counted.Contains(o.Island)) && !rows.Any(o => o.Main),
                          $"counted {counted.Count}, legs {string.Join(", ", legs.Select(o => o.Name + "@" + o.Island))}, main {rows.Any(o => o.Main)}");
                }
                finally { h.Dispose(); }
            }
        });

        // ------------------------------------------------------------ OM8
        Group("OM8", "(fixture) a sheet dropped onto a plane ends by the mean-height rule within 300 steps (present: the drop >= 2)", () =>
        {
            // ClothTakeOffRun's fall (internal to the runtime): damping 8, the rule "mean height moved < 0.001 over 30 steps", cap 300
            const float damping = 8f, still = 0.001f;
            const int window = 30, cap = 300;
            int nx = 21;
            float d = 0.1f, y0 = 2.5f;
            var v = new float3[nx * nx];
            var idx = new List<int>();
            for (int kz = 0; kz < nx; kz++) for (int i = 0; i < nx; i++) v[kz * nx + i] = new float3(i * d - 1f, y0, kz * d - 1f);
            for (int kz = 0; kz + 1 < nx; kz++)
                for (int i = 0; i + 1 < nx; i++)
                {
                    int a = kz * nx + i, b = a + 1, c = a + nx, e = c + 1;
                    idx.AddRange(new[] { a, c, b, b, c, e });
                }
            var mesh = new ClothMeshData
            {
                Vertices = new NativeArray<float3>(v, Allocator.Persistent),
                Indices = new NativeArray<int>(idx.ToArray(), Allocator.Persistent),
                BoneIndex = new NativeArray<int4>(v.Length, Allocator.Persistent),
                BoneWeight = new NativeArray<float4>(Enumerable.Repeat(new float4(1f, 0f, 0f, 0f), v.Length).ToArray(), Allocator.Persistent),
                SkinMatrices = new NativeArray<float4x4>(new[] { float4x4.identity }, Allocator.Persistent),
            };
            try
            {
                using (var sim = new ClothSim(ClothGraph.Build(mesh, ClothBuildOptions.Defaults)))
                using (var col = new ClothCollision())
                {
                    sim.State.SetMaxDistance(100f);
                    col.SetFloorPlane(0f);
                    var prm = ClothParams.Defaults;
                    prm.Damping = damping;
                    prm.RelativeContact = false;
                    prm.TearLimit = 0f;
                    float Mean() { double s = 0; for (int i = 0; i < sim.State.Count; i++) s += sim.State.X[i].y; return (float)(s / sim.State.Count); }
                    var meanY = new List<float> { Mean() };
                    int steps = 0;
                    bool ruled = false;
                    while (steps < cap)
                    {
                        sim.Step(col, prm, ClothLayout.Single, 1);
                        steps++;
                        meanY.Add(Mean());
                        if (meanY.Count > window && Math.Abs(meanY[meanY.Count - 1] - meanY[meanY.Count - 1 - window]) < still) { ruled = true; break; }
                    }
                    float lo = float.PositiveInfinity;
                    for (int i = 0; i < sim.State.Count; i++) lo = Math.Min(lo, sim.State.X[i].y);
                    float drop = meanY[0] - meanY[meanY.Count - 1];
                    Info($"OM8: {sim.State.Count} particles from mean height {F(meanY[0], 4)}: {steps} steps, ended by the rule {ruled}, mean height {F(meanY[meanY.Count - 1], 4)}, lowest {F(lo, 4)} (the plane at 0, thickness {G(prm.Thickness)})");
                    Check("OM8: the fall ends by the mean-height rule within 300 steps, resting on the plane (lowest within 0.03) (present: the drop >= 2)",
                          ruled && steps <= cap && drop >= 2f && Math.Abs(lo) <= 0.03f, $"steps {steps}, ruled {ruled}, drop {F(drop, 3)}, lowest {F(lo, 4)}");
                }
            }
            finally
            {
                mesh.Vertices.Dispose(); mesh.Indices.Dispose(); mesh.BoneIndex.Dispose(); mesh.BoneWeight.Dispose(); mesh.SkinMatrices.Dispose();
            }
        });

        // ------------------------------------------------------------ OT12
        Group("OT12", "torn + re-painted weights: each added vertex's weights are its parents' merged and renormalised to four (<= 1e-6); saved and loaded bit for bit", () =>
        {
            foreach (bool panel in Variants)
            {
                string vt = Vt(panel);
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) continue;
                    var x = Here(h, br, key);
                    var (fwd, _) = Axes(h, br);
                    var kc = KeptParticles(h, br, key);
                    int c = 0;
                    float best = float.NegativeInfinity;
                    for (int i = 0; i < x.Length; i++) { if (!kc[i]) continue; float f = Vector3.Dot(x[i], fwd); if (f > best) { best = f; c = i; } }
                    var hole = TearRun(h, br, key, new DrapeBegin { Mode = DrapeModes.Hole, At = x[c], Points = new List<Vector3> { x[c] }, Radius = 0.2f, Seed = 11 }, StudioOps.Labels.ClothHole);
                    var wr = h.Ops.DrapeWeights(br, "clothes:bottom", key.Renderer, null, ExecuteOptions.From(CommandSource.User));
                    h.Until(() => h.Part.Busy(br) == ClothBusy.None, 60);
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    var inst = Inst(h, br, key);
                    int n = inst.SourceVertexCount, m = inst.Torn?.VertexCount ?? 0;
                    var bi = inst.BoneIndex;
                    var bw = inst.BoneWeight;
                    int edge = 0, split = 0, bad = 0, ties = 0;
                    double worst = 0;
                    string firstBad = null;
                    var mb = new List<int>();
                    var mw = new List<double>();
                    for (int vtx = n; vtx < m && vtx < bw.Length; vtx++)
                    {
                        var pv = inst.Torn.ParentsOf(vtx);
                        if (pv.IsSplit)
                        {
                            split++;
                            bool same = bi[vtx].Equals(bi[pv.A]) && math.all(math.asuint(bw[vtx]) == math.asuint(bw[pv.A]));
                            if (!same) { bad++; firstBad ??= $"split {vtx} of {pv.A}"; }
                            continue;
                        }
                        edge++;
                        mb.Clear();
                        mw.Clear();
                        for (int e = 0; e < 2; e++)
                        {
                            int par = e == 0 ? pv.A : pv.B;
                            double s = e == 0 ? 1.0 - pv.T : pv.T;
                            for (int q = 0; q < 4; q++)
                            {
                                float w = bw[par][q];
                                if (!(w > 0f) || !(w * s > 0)) continue;
                                int bone = bi[par][q];
                                int j = mb.IndexOf(bone);
                                if (j >= 0) mw[j] += w * s; else { mb.Add(bone); mw.Add(w * s); }
                            }
                        }
                        var order = Enumerable.Range(0, mb.Count).OrderByDescending(j => mw[j]).ThenBy(j => mb[j]).ToList();
                        if (order.Count > 4 && mw[order[3]] == mw[order[4]]) ties++;
                        var top = order.Take(4).ToList();
                        double sum = top.Sum(j => mw[j]);
                        for (int q = 0; q < 4; q++)
                        {
                            int eb = q < top.Count ? mb[top[q]] : 0;
                            double ew = q < top.Count && sum > 0 ? mw[top[q]] / sum : 0;
                            double dw = Math.Abs(bw[vtx][q] - ew);
                            worst = Math.Max(worst, dw);
                            if (bi[vtx][q] != eb && ew > 0 || dw > 1e-6) { bad++; firstBad ??= $"edge {vtx} ({pv.A}, {pv.B}, t {G(pv.T)}) slot {q}: {bi[vtx][q]} {G(bw[vtx][q])} vs {eb} {G(ew)}"; break; }
                        }
                    }
                    Info($"OT12{vt}: hole {hole.ErrorCode ?? "ok"} added {hole.Session?.Added}; re-paint {(wr.Ok ? "ok" : wr.Code + " " + wr.Message)}, weights acting {inst.WeightsActing}; n {n}, m {m}: edge vertices {edge}, splits {split}, wrong {bad} ({firstBad ?? "-"}), the largest weight difference {G(worst)}, ties at the fourth {ties}");
                    Check($"OT12{vt}: each added vertex's weights are its parents' merged by t and renormalised to four (<= 1e-6), a split's its parent's bit for bit (present: added {m - n} > 0, weights acting)",
                          hole.ErrorCode == null && wr.Ok && inst.WeightsActing && m > n && bad == 0, $"wrong {bad}: {firstBad}");
                    // saved and loaded: the weights, the copy and the drape bit for bit
                    ulong W(ClothInstance i) { ulong hs = 1469598103934665603UL; for (int q = 0; q < i.BoneWeight.Length; q++) unchecked { var a = math.asuint(i.BoneWeight[q]); var b = i.BoneIndex[q]; foreach (uint u in new[] { a.x, a.y, a.z, a.w, (uint)b.x, (uint)b.y, (uint)b.z, (uint)b.w }) { hs ^= u; hs *= 1099511628211UL; } } return hs; }
                    ulong w0 = W(inst), copy0 = MeshHash(inst.Copy);
                    string d0 = DrapeName(h, br, key);
                    string path = (string)h.Ok(new { cmd = "scene.save", name = "undress_ot12", overwrite = true, thumb = "placeholder", clock = "2026-11-11T00:00:00Z" }, "save")["path"];
                    h.Ok(new { cmd = "scene.load", path }, "scene.load");
                    h.Ok(new { cmd = "chara.motion", key = br, physics = false, look = false }, "physics and look off after the load");
                    h.Until(() => Inst(h, br, key)?.Sim != null && h.Part.Busy(br) == ClothBusy.None, 30);
                    h.Rt.ApplyNow();
                    h.Frames(3);
                    var inst2 = Inst(h, br, key);
                    ulong w1 = inst2 != null ? W(inst2) : 0, copy1 = inst2?.Copy ? MeshHash(inst2.Copy) : 0;
                    Info($"OT12{vt}: loaded: weights {w1:x16} vs {w0:x16}, copy {copy1:x16} vs {copy0:x16}, drape {DrapeName(h, br, key)} vs {d0}, weights acting {inst2?.WeightsActing}");
                    Check($"OT12{vt}: saved and loaded: the weights, the copy and the drape bit for bit", inst2 != null && inst2.WeightsActing && w1 == w0 && copy1 == copy0 && DrapeName(h, br, key) == d0,
                          $"weights {(w1 == w0)}, copy {(copy1 == copy0)}, drape {(DrapeName(h, br, key) == d0)}");
                }
                finally { h.Dispose(); }
            }
        });

        // ------------------------------------------------------------ the OW numbers, headless (printed; T judges them in the player)
        Group("OW5H", "OW5's numbers headless: the frame in which a hole on her top lands (the instance's rebuild in it) and the longest frame of the session (printed)", () =>
        {
            foreach (bool panel in Variants)
            {
                var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) continue;
                    var x = Here(h, br, key);
                    int c = FrontParticle(Inst(h, br, key), x);
                    var o = ExecuteOptions.From(CommandSource.User);
                    o.Label = StudioOps.Labels.ClothHole;
                    var run = h.Part.BeginSession(br, key, new DrapeBegin { Mode = DrapeModes.Hole, At = x[c], Points = new List<Vector3> { x[c] }, Radius = 0.2f, Seed = 11 }, o);
                    double longest = 0, landed = -1;
                    int frames = 0;
                    var sw = Stopwatch.StartNew();
                    while (!run.Done && sw.Elapsed.TotalSeconds < 60)
                    {
                        int ops = Inst(h, br, key)?.TearOperations ?? 0;
                        var f = Stopwatch.StartNew();
                        h.App.Frame(Dt);
                        double ms = f.Elapsed.TotalMilliseconds;
                        frames++;
                        longest = Math.Max(longest, ms);
                        if (landed < 0 && (Inst(h, br, key)?.TearOperations ?? 0) > ops) landed = ms;
                        System.Threading.Thread.Sleep(1);
                    }
                    var t0 = Stopwatch.StartNew();
                    h.Rt.ApplyNow();
                    double apply = t0.Elapsed.TotalMilliseconds;
                    var inst = Inst(h, br, key);
                    Measure($"OW5H{Vt(panel)}: a hole of radius 0.2 on BR-Chan's top: {frames} frames, the frame it landed in {F(landed, 2)} ms, the longest {F(longest, 2)} ms, the apply after {F(apply, 2)} ms; added {inst?.AddedVertices}, removed {run.Session?.Removed} (headless Editor; {Load()})");
                    Check($"OW5H{Vt(panel)}: reported (present: the hole landed: one operation)", run.ErrorCode == null && inst?.TearOperations == 1, $"{run.ErrorCode} {run.Error}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("OW6H", "OW6's numbers headless: the fall stage of her top's take-off: steps and seconds (printed)", () =>
        {
            foreach (bool panel in Variants)
            {
                var (h, br, keys) = BrChanWith(panel, "clothes:top", TopRenderer);
                try
                {
                    if (keys == null) continue;
                    var run = h.Part.TakeOff(br, new TakeOffBegin { Part = "clothes:top", StageD = f => OpResult.Success() });
                    var sw = Stopwatch.StartNew();
                    double fallFrom = -1, fallTo = -1;
                    h.Until(() =>
                    {
                        string st = h.Part.SessionOf(br)?.Stage;
                        if (fallFrom < 0 && st == "fall") fallFrom = sw.Elapsed.TotalSeconds;
                        if (fallFrom >= 0 && fallTo < 0 && st != "fall") fallTo = sw.Elapsed.TotalSeconds;
                        return run.Done;
                    }, 180);
                    if (fallTo < 0) fallTo = sw.Elapsed.TotalSeconds;
                    var res = run.Result;
                    Measure($"OW6H{Vt(panel)}: BR-Chan's top's take-off: the fall {res.FallSteps} steps in {F(fallTo - fallFrom, 3)} s (stage A {res.SlideSteps}, B {res.LiftSteps}; the whole {F(sw.Elapsed.TotalSeconds, 2)} s; headless Editor; {Load()})");
                    Check($"OW6H{Vt(panel)}: reported (present: the fall ran)", run.ErrorCode == null && res.FallSteps > 0 && fallFrom >= 0, $"{run.ErrorCode} {run.Error}, fall {res.FallSteps}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("OW8H", "OW8's numbers headless: a cut of about 100 splits saved and loaded: the replay and the instance's build (printed)", () =>
        {
            foreach (bool panel in Variants)
            {
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) continue;
                    var line = FrontLine(h, br, key, 0f, 0.6f, 10, out _);
                    var run = TearRun(h, br, key, new DrapeBegin { Mode = DrapeModes.Cut, Points = line }, StudioOps.Labels.ClothCut);
                    var inst = Inst(h, br, key);
                    var d = DrapeOf(h, br, key);
                    double replay = double.PositiveInfinity;
                    string code = null;
                    for (int rep = 0; rep < 3; rep++)
                    {
                        var sw = Stopwatch.StartNew();
                        var t = ClothTearLog.ReplayOf(d, inst.SourceArrays, out code, out _);
                        replay = Math.Min(replay, sw.Elapsed.TotalMilliseconds);
                        if (t == null) break;
                    }
                    string path = (string)h.Ok(new { cmd = "scene.save", name = "undress_ow8", overwrite = true, thumb = "placeholder", clock = "2026-11-11T00:00:00Z" }, "save")["path"];
                    var load = Stopwatch.StartNew();
                    h.Ok(new { cmd = "scene.load", path }, "scene.load");
                    double loadMs = load.Elapsed.TotalMilliseconds;
                    var build = Stopwatch.StartNew();
                    int frames = h.Until(() => Inst(h, br, key)?.Sim != null, 30);
                    double buildMs = build.Elapsed.TotalMilliseconds;
                    var inst2 = Inst(h, br, key);
                    Measure($"OW8H{Vt(panel)}: a cut line of {run.Session?.Splits} splits ({inst?.AddedVertices} added vertices): the replay {F(replay, 2)} ms (the least of 3; {code ?? "ok"}); scene.load {F(loadMs, 1)} ms, then the instance built after {frames} frames, {F(buildMs, 1)} ms; torn after the load {inst2?.IsTorn} (headless Editor; {Load()})");
                    Check($"OW8H{Vt(panel)}: reported (present: splits > 0, torn after the load)", run.ErrorCode == null && (run.Session?.Splits ?? 0) > 0 && inst2?.IsTorn == true, $"{run.ErrorCode} {run.Error}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("OW9H", "OW9's numbers headless: a torn instance's native bytes against the untorn, the added vertices' arrays, the log's bytes (printed)", () =>
        {
            foreach (bool panel in Variants)
            {
                var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                try
                {
                    if (Inst(h, br, key) == null) continue;
                    long b0 = Inst(h, br, key).Bytes;
                    var line = FrontLine(h, br, key, 0f, 0.6f, 10, out _);
                    var run = TearRun(h, br, key, new DrapeBegin { Mode = DrapeModes.Cut, Points = line }, StudioOps.Labels.ClothCut);
                    var inst = Inst(h, br, key);
                    long b1 = inst.Bytes;
                    var d = DrapeOf(h, br, key);
                    int full = d != null ? ClothBlobs.WriteDrape(d).Length : 0;
                    var plainD = d?.Clone();
                    if (plainD != null) { plainD.Tear = null; plainD.TearOffsets = null; }
                    int without = plainD != null ? ClothBlobs.WriteDrape(plainD).Length : 0;
                    int ops = d?.Tear?.Operations.Count ?? 0;
                    Measure($"OW9H{Vt(panel)}: native bytes untorn {b0}, torn {b1} ({F(b1 / Math.Max(1.0, b0), 3)} x; added vertices {inst.AddedVertices}); the log (sections 5 and 6) {full - without} bytes for {ops} operation(s) of {run.Session?.Splits} splits");
                    Check($"OW9H{Vt(panel)}: reported (present: a torn blob)", run.ErrorCode == null && d?.Tear != null && full > without, $"{run.ErrorCode} {run.Error}");
                }
                finally { h.Dispose(); }
            }
        });
    }
}
