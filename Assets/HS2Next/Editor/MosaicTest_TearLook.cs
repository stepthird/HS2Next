// TearLookTest.render, R's mosaic walks (17.2 QV1-QV7): measured as 7.3's OV walks (MosaicTest.UndressRender / UndressWalk through
// UndressTest_Render.cs's WalkScene, WalkMoment and JudgeWalk): per moment a marker count and a positive control in the same line, images in memory only, the
// clothed targets with fixed command paths and coverage on, each walk in both variants (the plain use at the origin; the panel's «Make cloth» at (0, 10, 0));
// 36 moments, judged as 7.3's (at least 30 of 36 judged with at least 18 v; markers 0 in every judged moment). A partial of UndressTest (parts LookR_V*, run by
// TearLookTest.RunRender): MosaicTest.render is not widened (ON17); the mosaic code is not edited.
//   QV1  a frayed tear over a protected region: cloth.tear across the masked bottom's front at the hips; moments before, at the op, after the relax, the look
//        off and on, «Fray width» 8 mm, then the idle row plays
//   QV2  a frayed hole with flaps: cloth.cut hole radius 0.5 over o_mnpb's region, its look moments, then a heavy set (amount 0.85) on the same garment; the
//        idle row plays (present: the panel variant a flapped hole in the log; the plain one, with the first of QV2NoFlapSeeds whose set names it, the
//        named line "no place for a hole with flaps" and a mesh hole)
//   QV3  a heavy damage: cloth.damage 0.85 on the masked outfit's top, bottom and inner bottom, a moment per click, then the idle row plays (present: pieces)
//   QV4  shot holes: four fx.shoot through the masked bottom's front still, the coalesced refresh, a ragdoll built, four more, the refresh, then frames
//        (QV3 and QV4, the lead's 23:4x ruling, a presence term changed after a result: their openings are small by design, so presence = at least 30 of 36
//        judged and at least 18 with the member seen (v or m), the footprints printed; (a) as before; (b) judged in the moments at 150 px,
//        else printed as information)
//   QV5  the baked items: the torn, frayed top taken off (7.3's take-off) and a bake.make of the frayed bottom, beside her; the idle row plays (no item holds a
//        mosaic member; the items carry the mark)
//   QV6  the mosaic set's bytes equal before and after each look operation (a tear and a hole, «Fray width», the look off, on, «Fine», small holes, «Fray the
//        hems», the holes removed, «Mend all tears»)
//   QV7  no switch turns the mosaic off: masks game / off / coverage x the look on / off on a torn, frayed top: the wide pass draws, the set keeps its members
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
    /// <summary>QV2's heavy-set seeds on the masked sports pants at 85 %, tried in order by the plain variant (the first one naming no place for a hole with
    /// flaps is judged); the panel variant takes the first.</summary>
    static readonly uint[] QV2NoFlapSeeds = { 7302u, 7303u, 7304u, 7305u, 7306u, 7307u, 7308u, 7309u, 7310u, 7311u, 7312u, 7313u };

    /// <summary>The rest of a walk's 36 moments while the idle row plays (7.3's OV3 way).</summary>
    static void LookIdleMoments(MosaicTest.UndressRender rend, MosaicTest.UndressWalk w, Host h, string br, Vector3 lv, bool idle = true)
    {
        if (idle) Idle(h, br, 0f, 1f);
        for (int i = 1; w.Moments < WalkMoments; i++)
        {
            h.Frames(WalkFrames);
            WalkMoment(rend, w, h, br, lv, $"{(idle ? "idle" : "frames")} +{i * WalkFrames}");
        }
    }

    /// <summary>The look's own moments (QV1, QV2): the look off, on again, «Fray width» 8 mm; the row's mark at each in words.</summary>
    static string LookMoments(MosaicTest.UndressRender rend, MosaicTest.UndressWalk w, Host h, string br, ClothGarmentKey key, Vector3 lv)
    {
        string e1 = LookValues(h, br, key, new { look = false });
        string m1 = LookRow(h, br, key)?.Mark ?? "none";
        WalkMoment(rend, w, h, br, lv, "the look off");
        string e2 = LookValues(h, br, key, new { look = true });
        string m2 = LookRow(h, br, key)?.Mark ?? "none";
        WalkMoment(rend, w, h, br, lv, "the look on");
        string e3 = LookValues(h, br, key, new { frayWidth = 0.08f });
        var r3 = LookRow(h, br, key);
        WalkMoment(rend, w, h, br, lv, "«Fray width» 8 mm");
        return $"look off: mark {m1}{(e1 == null ? "" : " (" + e1 + ")")}; look on: mark {m2}{(e2 == null ? "" : " (" + e2 + ")")}; «Fray width» 8 mm: {e3 ?? "set"}, the row's {F(r3?.Values?.FrayWidth ?? -1f, 3)}";
    }

    static bool LookActed(string lk) => lk.Contains("look off: mark " + ClothLook.MarkOff) && lk.Contains("look on: mark " + ClothLook.MarkOn) && lk.Contains("the row's 0.080");

    static int LookNearestKept(Vector3[] x, bool[] kept, Vector3 c)
    {
        int best = 0;
        float bd = float.PositiveInfinity;
        for (int i = 0; i < x.Length; i++) { if (!kept[i]) continue; float d = (x[i] - c).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
        return best;
    }

    /// <summary>
    /// (QV3, QV4; the lead's 23:4x ruling, a presence term changed after a result) JudgeWalk for walks whose openings are small by design: presence = at least
    /// 30 of 36 moments judged and at least 18 with the member seen (v, or m: footprint over 0 px, or 0 px after erosion with the half-size un-eroded probe
    /// over 0 px), the footprints' least / median / largest printed; (a) 0 marker
    /// px in every judged moment as before; (b) judged when a moment reached 150 px, otherwise printed as information (not a pass of (b)).
    /// </summary>
    static void JudgeWalkSmall(string id, string vt, MosaicTest.UndressWalk w)
    {
        w.Close();
        foreach (var l in w.Lines) Info(id + vt + " " + l);
        var fps = w.Lines.Select(l => System.Text.RegularExpressions.Regex.Match(l, @"footprint (\d+) px")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).Where(v => v > 0).OrderBy(v => v).ToList();
        string fp = fps.Count == 0 ? "-" : $"{fps[0]} / {fps[fps.Count / 2]} / {fps[fps.Count - 1]}";
        string least = w.LeastControl == int.MaxValue ? "-" : w.LeastControl.ToString();
        int seen = w.JudgedVisible + w.JudgedMarkerOnly;
        Measure($"{id}{vt}: {w.Moments} moments, {w.Judged} judged ({w.JudgedVisible} v visible, {w.JudgedCovered} c covered, {w.JudgedMarkerOnly} m marker only, {w.MarkerOnlyErodedZero} of them 0 px after erosion){(w.NotJudged > 0 ? " (not judged: " + string.Join("; ", w.NotJudgedNames) + ")" : "")}; markers {w.Markers}, least left out {least}; footprints over 0 px in {fps.Count} moments, least / median / largest {fp} px; (b) uncovered {w.Miss} px, {w.Blocks} blocks, {w.Mixed} mixed; short coverage moments {w.Short} of {w.Covered}");
        Check($"{id}{vt} (a) 0 marker pixels in each judged moment (v: in the footprint, the marker shown there with the mosaic left out; c, m: in the whole frame) (present, the small openings' rule: {w.Judged} of {w.Moments} judged, {seen} with the member seen ({w.JudgedVisible} v + {w.JudgedMarkerOnly} m, {w.MarkerOnlyErodedZero} of them 0 px after erosion); at least {WalkLeastJudged} and {WalkLeastVisible}; footprints {fp} px; least control {least} px)",
              w.Moments == WalkMoments && w.Judged >= WalkLeastJudged && seen >= WalkLeastVisible && w.Markers == 0 && w.NoControl == 0, $"{w.Markers} marker pixels, {w.NoControl} without control");
        if (w.JudgedVisible > 0)
            Check($"{id}{vt} (b) the wide coverage holds each visible moment's dilated footprint, flat blocks", w.Covered == w.JudgedVisible && w.Ran == w.Covered && w.Miss == 0 && w.Blocks > 0 && w.Mixed == 0,
                  $"uncovered {w.Miss} px, mixed {w.Mixed}, the pass ran in {w.Ran} of {w.Covered}");
        else Info($"{id}{vt} (b) no moment at 150 px: the openings are small (information, not a pass of (b))");
    }

    /// <summary>(QV5, the lead's 23:4x ruling from QPR6) How far the bake's item goes to her right after the bake, units: 3, the smallest of the probe's 1 / 3 / 6
    /// at which the item covers none of the member's sample points in the nine views (210 open against 77 at 1 unit).</summary>
    const float Qv5Aside = 3f;

    /// <summary>The marked materials of an item's renderers (the look carried into it).</summary>
    static int ItemMarked(Host h, string item)
    {
        var holder = item == null ? null : h.Rt.FindItem(item)?.HolderObject;
        if (!holder) return 0;
        int n = 0;
        foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            foreach (var m in r.sharedMaterials) { var kw = ClothLook.KeywordOf(m); if (kw.isValid && m.IsKeywordEnabled(kw)) n++; }
        return n;
    }

    static void LookR_V1_Walks()
    {
        using (var rend = new MosaicTest.UndressRender())
        {
            if (!Check("the production URP asset and a graphics device (the look's walks)", rend.Ok, rend.Device)) return;
            var user = ExecuteOptions.From(CommandSource.User);

            Group("QV1", "a frayed tear over a protected region: cloth.tear across the masked bottom's front at the hips; moments before, at the op, after the relax, the look off and on, «Fray width» 8 mm, then the idle row plays (36 moments)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(3), MaskedBottom);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (keys == null) continue;
                        var key = keys[0];
                        var ctx = h.Rt.FindChara(br).Context;
                        var lv = MosaicTest.UndressRender.LocalView(ctx);
                        var c = MosaicTest.UndressRegionCentre(ctx);
                        if (!Check($"QV1{vt}: the member o_mnpb (setup)", c != null, "none")) continue;
                        WalkMoment(rend, w, h, br, lv, "before");
                        var x = Here(h, br, key);
                        var kept = KeptParticles(h, br, key);
                        var (_, right) = Axes(h, br);
                        int p = LookNearestKept(x, kept, c.Value);
                        var stroke = SurfaceLine(x, kept, x[p] - right * 0.4f, x[p] + right * 0.4f, 6);
                        var run = Wait(h, h.Ops.UndressTear(br, MaskedBottom, key.Renderer, stroke, null, user), "cloth.tear");
                        WalkMoment(rend, w, h, br, lv, "the tear");
                        h.Frames(WalkFrames);
                        WalkMoment(rend, w, h, br, lv, "after the relax");
                        string mark0 = LookRow(h, br, key)?.Mark ?? "none";
                        string lk = LookMoments(rend, w, h, br, key, lv);
                        LookIdleMoments(rend, w, h, br, lv);
                        JudgeWalk("QV1", vt, w);
                        Check($"QV1{vt}: present: the tear made an operation over the region ({F(Vector3.Distance(x[p], c.Value), 3)} from its centre), drawn with the look (mark {mark0}); {lk}",
                              run.ErrorCode == null && (Inst(h, br, key)?.TearOperations ?? 0) >= 1 && mark0 == ClothLook.MarkOn && LookActed(lk), $"{run.ErrorCode} {run.Error}");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("QV2", "a frayed hole with flaps: cloth.cut hole radius 0.5 over o_mnpb's region, its look moments, then a heavy set on the same garment; the idle row plays (36 moments)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    // the plain variant judges the walk of the first seed of QV2NoFlapSeeds whose heavy set names no place for a hole with flaps (where the set's
                    // tears fall decides it); the walks of the seeds before it are dropped unjudged. The panel variant's heavy set takes the first seed.
                    var seeds = panel ? new[] { QV2NoFlapSeeds[0] } : QV2NoFlapSeeds;
                    var tried = new List<string>();
                    for (int si = 0; si < seeds.Length; si++)
                    {
                        uint seed = seeds[si];
                        var (h, br, keys) = WalkScene(panel, true, KindsFrom(3), MaskedBottom);
                        var w = new MosaicTest.UndressWalk();
                        try
                        {
                            if (keys == null) break;
                            var key = keys[0];
                            var lv = MosaicTest.UndressRender.LocalView(h.Rt.FindChara(br).Context);
                            WalkMoment(rend, w, h, br, lv, "before");
                            var (run, at, dist) = HoleOverRegion(h, br, MaskedBottom, key, 0.5f);
                            WalkMoment(rend, w, h, br, lv, "the hole");
                            h.Frames(WalkFrames);
                            WalkMoment(rend, w, h, br, lv, "after the relax");
                            string lk = LookMoments(rend, w, h, br, key, lv);
                            var dmg = Wait(h, h.Ops.UndressDamage(br, MaskedBottom, key.Renderer, 0.85f, seed, false, user), "cloth.damage 0.85");
                            var q2 = dmg.Session?.Quick;
                            tried.Add(seed + (q2 == null ? " no record" : q2.NoFlapPlace ? " no place" : " a place"));
                            if (!panel && si + 1 < seeds.Length && run.ErrorCode == null && dmg.ErrorCode == null && q2 != null && !q2.NoFlapPlace)
                            {
                                Info($"QV2{vt} seed {seed}: the heavy set found a place for a hole with flaps (holes {q2.Holes}); this walk is dropped, the next seed");
                                continue;
                            }
                            WalkMoment(rend, w, h, br, lv, "the heavy set");
                            h.Frames(WalkFrames);
                            WalkMoment(rend, w, h, br, lv, "after the heavy set's relax");
                            var log = DrapeOf(h, br, key)?.Tear;
                            int flapped = log?.Operations.Count(o => (o.Flags & ClothTearOp.FlagFlaps) != 0) ?? 0;
                            LookIdleMoments(rend, w, h, br, lv);
                            JudgeWalk("QV2", vt, w);
                            // presence by variant: the plain variant's set names no place for flaps on the masked sports pants (NoFlapPlace) and makes an
                            // unflapped mesh hole; the panel variant's set makes a flapped hole
                            bool clickOk = panel ? flapped >= 1 : (q2?.NoFlapPlace ?? false) && (q2?.Holes ?? 0) >= 1;
                            Check($"QV2{vt}: present: the hole removed triangles over the region ({F(dist, 3)} from its centre), the heavy set (seed {seed}; tried {string.Join(", ", tried)}) {(panel ? "made a flapped hole" : "named no place for a hole with flaps and made a mesh hole")} (flapped operations {flapped}, no-place {q2?.NoFlapPlace}, mesh holes {q2?.Holes}, operations {log?.Operations.Count ?? 0}); {lk}",
                                  run.ErrorCode == null && (run.Session?.Removed ?? 0) > 0 && dmg.ErrorCode == null && clickOk && LookActed(lk), $"hole {run.ErrorCode}, damage {dmg.ErrorCode} {dmg.Error}");
                            break;
                        }
                        finally { h.Dispose(); }
                    }
                }
            });

            Group("QV3", "a heavy damage: cloth.damage 0.85 on the masked outfit's top, bottom and inner bottom (torn-away pieces included), a moment per click, then the idle row plays (36 moments)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(4), MaskedTop, MaskedBottom, InnerBottom);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (keys == null) continue;
                        var lv = MosaicTest.UndressRender.LocalView(h.Rt.FindChara(br).Context);
                        WalkMoment(rend, w, h, br, lv, "before");
                        var rows = new List<string>();
                        int pieces = 0, made = 0;
                        for (int i = 0; i < keys.Count; i++)
                        {
                            var k = keys[i];
                            var dmg = Wait(h, h.Ops.UndressDamage(br, k.Part, k.Renderer, 0.85f, 7303u + (uint)i, false, user), "cloth.damage 0.85 on " + k.Part);
                            WalkMoment(rend, w, h, br, lv, "the heavy set on " + k.Part);
                            var q = dmg.Session?.Quick;
                            if (dmg.ErrorCode == null && (Inst(h, br, k)?.TearOperations ?? 0) > 0) made++;
                            pieces += q?.Pieces ?? 0;
                            rows.Add($"{k.Part} {k.Renderer}: {(dmg.ErrorCode ?? "ok")}, rips {q?.Rips}, tears {q?.Tears}, holes {q?.Holes}, pieces {q?.Pieces}, small holes {q?.SmallHoles}, open {F(q?.Open ?? -1f, 3)}");
                        }
                        foreach (var l in rows) Info("QV3" + vt + " " + l);
                        LookIdleMoments(rend, w, h, br, lv);
                        JudgeWalkSmall("QV3", vt, w);
                        Check($"QV3{vt}: present: three heavy sets made operations ({made} of {keys.Count}), torn-away pieces {pieces} >= 1", made == 3 && keys.Count == 3 && pieces >= 1, string.Join("; ", rows));
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("QV4", "shot holes: four fx.shoot through the masked bottom's front still, the coalesced refresh, a ragdoll built, four more, the refresh, then frames (36 moments)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(3), MaskedBottom);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (keys == null) continue;
                        var key = keys[0];
                        var ctx = h.Rt.FindChara(br).Context;
                        var lv = MosaicTest.UndressRender.LocalView(ctx);
                        var c = MosaicTest.UndressRegionCentre(ctx);
                        if (!Check($"QV4{vt}: the member o_mnpb (setup)", c != null, "none")) continue;
                        var (fwd, right) = Axes(h, br);
                        WalkMoment(rend, w, h, br, lv, "before");
                        int shots = 0;
                        void Shoot(int s, string when)
                        {
                            var off = right * (0.06f * (s - 1.5f)) + Vector3.up * (0.04f * (s % 2));
                            var res = h.Call(new { cmd = "fx.shoot", from = Arr(c.Value + off + fwd * 6f), target = Arr(c.Value + off - fwd * 2f) });
                            if ((bool?)res["ok"] == true) shots++;
                            h.Frames(1);
                            WalkMoment(rend, w, h, br, lv, $"{when} shot {s + 1}");
                        }
                        for (int s = 0; s < 4; s++) Shoot(s, "still");
                        For(h, 0.4);
                        WalkMoment(rend, w, h, br, lv, "after the coalesced refresh (still)");
                        int holesStill = BlockOf(h, br).FindLook(key)?.Holes.Count ?? 0;
                        var rb = h.Call(new { cmd = "ragdoll.build", key = br, undo = false });
                        h.Frames(4);
                        for (int s = 0; s < 4; s++) Shoot(s, "ragdoll");
                        For(h, 0.4);
                        WalkMoment(rend, w, h, br, lv, "after the coalesced refresh (ragdoll)");
                        int holes = BlockOf(h, br).FindLook(key)?.Holes.Count ?? 0;
                        LookIdleMoments(rend, w, h, br, lv, false);
                        JudgeWalkSmall("QV4", vt, w);
                        Check($"QV4{vt}: present: {shots} of 8 shots answered, small holes on the bottom {holesStill} still and {holes} after the ragdoll's (the ragdoll {(((bool?)rb["ok"]) == true ? "built" : "NOT built")})",
                              shots == 8 && holesStill >= 4 && holes >= 8 && ((bool?)rb["ok"]) == true, Short(h.LastText));
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("QV5", "the baked items: the torn, frayed top taken off and a bake.make of the frayed bottom, beside her; the idle row plays (36 moments); no item holds a mosaic member, both carry the mark", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    // the lead's rulings (fixture changes after results): 22:0x after the 22:00 run (8 / 4, no visible moment): the inner bottom off by state as QV1,
                    // QV2 and QV4; 22:5x after the 22:20 run (6 / 4: bake.make hide hides the whole character, the lead's mistake in the 22:0x ruling): the bake
                    // without hide, then her bottom off by state (kind 1, not recorded), so the member shows once the top is taken off and the bottom baked
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(3), MaskedTop, MaskedBottom);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (keys == null) continue;
                        var ctx = h.Rt.FindChara(br).Context;
                        var lv = MosaicTest.UndressRender.LocalView(ctx);
                        int size0 = MosaicTest.UndressSetSize(ctx);
                        string e1 = TearAndHole(h, br, keys[0]), e2 = TearAndHole(h, br, keys[1]);
                        var (run, madeTop) = TakeOffItem(h, br, MaskedTop);
                        var mk = h.Call(new { cmd = "bake.make", key = br, parts = new[] { "clothes1" }, hide = false, store = false, name = "qv5" });
                        string baked = (string)mk["items"]?[0] ?? (string)mk["result"]?["items"]?[0];
                        h.Rt.ApplyNow();
                        var off1 = h.Ops.SetClothesStates(new[] { br }, new List<(int, int)> { (1, 2) }, false, ExecuteOptions.NotRecorded);
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        Info($"QV5{vt}: her bottom off by state after the bake: {(off1.Ok ? "ok" : off1.Code + " " + off1.Message)}");
                        // the lead's rulings of 23:1x / 23:4x (the third fixture change after a result, the probe QPR6's numbers as its reason): the bake's item stood at
                        // her own place (0.149 / 8.723 / -0.028 from her root) and covered the member; it goes beside her ("the items on the floor beside her"),
                        // Qv5Aside units to her right, not recorded
                        var bakedHolder = baked == null ? null : h.Rt.HolderOf(baked);
                        if (bakedHolder)
                        {
                            var to = bakedHolder.position + h.Rt.FindChara(br).Root.transform.right * Qv5Aside;
                            var mv = h.Call(new { cmd = "obj.transform", key = baked, pos = new[] { to.x, to.y, to.z }, undo = false });
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            Info($"QV5{vt}: the bake's item moved {F(Qv5Aside, 1)} units to her right: {Short(mv.ToString())}; its holder now at {V(h.Rt.HolderOf(baked).position)}");
                        }
                        var items = new[] { madeTop?.Item, baked };
                        int hits = items.Sum(i => i == null ? 0 : MosaicTest.UndressMembersIn(h.Rt.FindItem(i)?.HolderObject, ctx).Count);
                        int marked0 = ItemMarked(h, madeTop?.Item), marked1 = ItemMarked(h, baked);
                        Info($"QV5{vt}: the take-off's item {madeTop?.Item ?? "none"} ({marked0} marked materials), the bake's item {baked ?? "none"} ({marked1} marked); mosaic members in them {hits}");
                        Idle(h, br, 0f, 1f);
                        for (int i = 0; i < WalkMoments; i++)
                        {
                            if (i > 0) h.Frames(WalkFrames);
                            WalkMoment(rend, w, h, br, lv, $"idle +{i * WalkFrames} frames");
                        }
                        JudgeWalk("QV5", vt, w);
                        int size1 = MosaicTest.UndressSetSize(h.Rt.FindChara(br).Context);
                        Check($"QV5{vt}: the items hold no mosaic member and carry the look (present: the take-off's item {(madeTop?.Item != null)}, the bake's item {(baked != null)}, marked {marked0} + {marked1}); her set keeps its {size0} members",
                              e1 == null && e2 == null && madeTop?.Item != null && baked != null && hits == 0 && marked0 > 0 && marked1 > 0 && size0 > 0 && size1 == size0,
                              $"tears {e1 ?? "ok"} / {e2 ?? "ok"}, take-off {run?.ErrorCode}, bake {Short(mk.ToString())}");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("QV6", "the mosaic set's renderers, materials and protected bones byte-equal before and after each look operation", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, false, KindsFrom(2), MaskedTop, MaskedBottom);
                    try
                    {
                        if (keys == null) continue;
                        var top = keys[0];
                        var bottom = keys[1];
                        var ctx = h.Rt.FindChara(br).Context;
                        int size = MosaicTest.UndressSetSize(ctx);
                        var rows = new List<string>();
                        bool equal = true, present = true;
                        void Op(string what, Func<(bool did, string detail)> act)
                        {
                            string before = MosaicTest.UndressSetBytes(ctx);
                            var (did, detail) = act();
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            ctx = h.Rt.FindChara(br).Context;
                            string after = MosaicTest.UndressSetBytes(ctx);
                            bool eq = before == after;
                            equal &= eq;
                            present &= did;
                            rows.Add($"{what}: {(eq ? "equal" : "DIFFERS")} ({MosaicTest.UndressSetHash(ctx)}); the operation {(did ? "acted" : "DID NOT ACT")}: {detail}");
                        }
                        Op("a tear and a hole on her top (the look appears)", () => { string e = TearAndHole(h, br, top); var r = LookRow(h, br, top); return (e == null && r?.Mark == ClothLook.MarkOn, $"{e ?? "ok"}, mark {r?.Mark ?? "none"}"); });
                        Op("«Fray width» 8 mm", () => { string e = LookValues(h, br, top, new { frayWidth = 0.08f }); return (e == null && Math.Abs((LookRow(h, br, top)?.Values?.FrayWidth ?? 0f) - 0.08f) < 1e-6f, e ?? "set"); });
                        Op("the look off", () => { string e = LookValues(h, br, top, new { look = false }); return (e == null && LookRow(h, br, top)?.Mark == ClothLook.MarkOff, e ?? "mark " + LookRow(h, br, top)?.Mark); });
                        Op("the look on", () => { string e = LookValues(h, br, top, new { look = true }); return (e == null && LookRow(h, br, top)?.Mark == ClothLook.MarkOn, e ?? "mark " + LookRow(h, br, top)?.Mark); });
                        Op("«Fine»", () => { Edit(h, br, b => { ClothLooks.SetPreset(b, top, ClothValues.PresetFine, out bool _); return null; }); var v = LookRow(h, br, top)?.Values; return (v != null && Math.Abs(v.FrayWidth - 0.03f) < 1e-6f, $"fray {F(v?.FrayWidth ?? -1f, 3)}"); });
                        Op("two small holes on her bottom", () => { var sp = Inst(h, br, bottom).SourcePositions; int n = AddHoles(h, br, bottom, new[] { ((Vector3)sp[sp.Length / 4], 0.05f), ((Vector3)sp[sp.Length / 2], 0.05f) }); return (n == 2 && LookRow(h, br, bottom) != null, $"holes {n}"); });
                        Op("«Fray the hems» on her bottom", () => { string e = LookValues(h, br, bottom, new { frayHems = true }); return (e == null && LookRow(h, br, bottom)?.Values?.FrayHems == true, e ?? "set"); });
                        Op("the small holes removed", () => { ClearHoles(h, br, bottom); return ((BlockOf(h, br).FindLook(bottom)?.Holes.Count ?? 0) == 0, "holes " + (BlockOf(h, br).FindLook(bottom)?.Holes.Count ?? 0)); });
                        Op("«Mend all tears» of her top", () => { string e = RunErr(h, h.Ops.UndressUntear(br, MaskedTop, top.Renderer, false, user), "mend all"); h.Rt.ApplyNow(); h.Frames(2); return (e == null && (Inst(h, br, top)?.TearOperations ?? -1) == 0, (e ?? "ok") + ", operations " + Inst(h, br, top)?.TearOperations); });
                        foreach (var l in rows) Info("QV6" + vt + " " + l);
                        Check($"QV6{vt}: the mosaic set's bytes equal before and after each of the 9 look operations (present: the set's size {size}; each operation acted)", size > 0 && equal && present && rows.Count == 9,
                              $"{rows.Count(l => l.Contains(": equal"))} of {rows.Count} equal, acted {present}");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("QV7", "no switch turns the mosaic off: masks game / off / coverage x the look on / off on a torn, frayed top: the wide pass draws, the set keeps its members", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, false, KindsFrom(2), MaskedTop, MaskedBottom);
                    try
                    {
                        if (keys == null) continue;
                        var top = keys[0];
                        string e = TearAndHole(h, br, top);
                        var ctx = h.Rt.FindChara(br).Context;
                        int size = MosaicTest.UndressSetSize(ctx);
                        var rows = new List<string>();
                        bool all = true;
                        foreach (var m in new[] { ClothMaskSet.Game, ClothMaskSet.Off, ClothMaskSet.Coverage })
                            foreach (bool look in new[] { true, false })
                            {
                                Edit(h, br, b => ClothEdits.SetMasks(b, m, m, m, out bool _));
                                LookValues(h, br, top, new { look });
                                h.Rt.ApplyNow();
                                h.Frames(2);
                                ctx = h.Rt.FindChara(br).Context;
                                var (draws, members) = rend.WideDraws(ctx);
                                all &= draws && members == size;
                                rows.Add($"masks {m}, look {look} (mark {LookRow(h, br, top)?.Mark ?? "none"}): the wide pass drew {draws}, members {members}");
                            }
                        foreach (var l in rows) Info("QV7" + vt + " " + l);
                        Check($"QV7{vt}: under each of the 6 switch states the wide pass draws and the set keeps its {size} members (present: the torn top {(e == null ? "made" : e)}, the set's size)",
                              e == null && size > 0 && all && rows.Count == 6, string.Join("; ", rows.Where(l => !l.Contains("drew True") || !l.Contains("members " + size))));
                    }
                    finally { h.Dispose(); }
                }
            });
        }
    }
}
