// UndressTest.render, group MV (the 73f section: the wide mosaic follows what is visible; the owner's decision
// of 2026-11-11, the lead's rulings D1-D4): BR-Chan (physics and look off, the idle row, accessories inactive), every clothes kind off but
// the garments named, seven views each (MosaicTest.VisJudge; images in memory, numbers only). Method (a) is not changed: markers 0 in
// every view of every fixture. Method (b) by the judge's own count of seeds (MosaicTest_Seeds.cs):
//   MV0 nothing worn: the Present of every "0" below (each view has member pixels and seeded blocks)
//   MV1 the base game's inner bottom #2 (opaque all over) worn: (a) 0 member px and (b) 0 coverage in every view
//   MV2 inner bottom #1 worn (its dither shows a few dots of the area): (b) 0 coverage in every view, the dots covered by (a) (markers 0)
//   MV3 inner bottom #1 in its half state: markers 0, the seeded pixels' dilation covered (uncovered 0), seeds in a view
//   MV4 pantyhose #1 (blended, about 0.8 opaque, at least MosaicLayerPass.Theta): (b) 0 coverage in every view, markers 0
//   MV5 pantyhose #16 (blended, about 0.3 opaque): markers 0, uncovered 0, seeds in a view
//   MV6 inner bottom #1 with pantyhose #1: (b) 0 coverage in every view, markers 0
//   MV7 inner bottom #2 (opaque all over) made cloth and slid toward the knees in 12 stages (the lead's ruling of 23:05): at every stage
//       markers 0 and uncovered 0; the area shows (the control) and a block seeds by the last stage; present: the control at the last
//       stage at least half of MV0's; MV7r the same walk on #1, report only (its dots show from stage 0)
//   MV8 a hole cut over the area (cloth.cut hole of radius 0.5 at the member's centre) in inner bottom #1 made cloth: markers 0, uncovered 0
//   MV10 the blended-layer cache follows the outfit in one scene (on, state off, on, item changed): the seeds follow at once; the pass
//       gathers the character's layer candidates again after each item change and at most once per step (not every frame)
//   MV9 skin poking through: gesolaw#79 (an installed inner bottom whose surface lies up to 3.6 mm under the skin) worn: markers 0, uncovered 0
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Chara;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.Save;
using UnityEngine;

public static partial class UndressTest
{
    const string MvInnerOpaque = "illusion.hs2#2", MvInner = "illusion.hs2#1", MvPanstHidden = "illusion.hs2#1", MvPanstSheer = "illusion.hs2#16", MvPoke = "gesolaw#79";

    static string MvPath(int kind) => $"appearance.coord.clothes.{HS2Next.Chara.Edit.UnitMap.ClothesKinds[kind]}.item";

    /// <summary>BR-Chan wearing only the given (kind, item, state); accessories inactive. Null when an item cannot be worn.</summary>
    static (Host h, string br) MvScene(params (int kind, string item, int state)[] wear)
    {
        var h = NewHost();
        string br = BrChan(h, physics: false);
        Idle(h, br);
        foreach (var (kind, item, _) in wear)
        {
            var op = h.Ops.ChangeItem(new[] { br }, MvPath(kind), item, ExecuteOptions.NotRecorded);
            if (op != null && !op.Ok) { Info($"MV the item {item} on {HS2Next.Chara.Edit.UnitMap.ClothesKinds[kind]}: {op.Code} {op.Message}"); h.Dispose(); return (null, null); }
        }
        h.Rt.ApplyNow();
        h.Frames(2);
        var states = new List<(int, int)>();
        for (int k = 0; k < 8; k++) { var w = wear.FirstOrDefault(x => x.kind == k); states.Add((k, wear.Any(x => x.kind == k) ? w.state : 2)); }
        var st = h.Ops.SetClothesStates(new[] { br }, states, false, ExecuteOptions.NotRecorded);
        if (!st.Ok) { Info("MV the states: " + st.Code + " " + st.Message); h.Dispose(); return (null, null); }
        h.Rt.ApplyNow();
        h.Frames(2);
        HideAccessories(h, br);
        return (h, br);
    }

    static string MvLines(string id, List<MosaicTest.VisView> vs)
    {
        foreach (var v in vs) Info($"{id} {v}");
        return $"member px {vs.Sum(v => v.Member)}, markers {vs.Sum(v => v.Markers)}, left out {vs.Sum(v => v.Control)}, coverage {vs.Sum(v => v.Cover)} px, seeds {vs.Sum(v => v.Seeds)} of {vs.Sum(v => v.Blocks)} blocks, uncovered {vs.Sum(v => v.Miss)} px, views with (b) {vs.Count(v => v.Ran)} of {vs.Count}";
    }

    static void Render_X_MosaicVisible()
    {
        if (only != null && !only.Any(x => x.StartsWith("MV", StringComparison.Ordinal))) return;
        using (var j = new MosaicTest.VisJudge())
        {
            if (!Check("MV the production URP asset and a graphics device", j.Ok, j.Device)) return;
            List<MosaicTest.VisView> none = null;
            List<MosaicTest.VisView> Run(params (int kind, string item, int state)[] wear)
            {
                var (h, br) = MvScene(wear);
                if (h == null) return null;
                try { return j.Measure(h.Rt.FindChara(br).Context); }
                finally { h.Dispose(); }
            }
            bool PresentOk(out string why)
            {
                why = none == null ? "no MV0 measurement" : string.Join("; ", none.Select(v => $"{v.Name} {v.Member} px / {v.Seeds} seeds"));
                return none != null && none.All(v => v.Member > 0 && v.Seeds > 0);
            }

            Group("MV0", "nothing worn: the Present of the zero checks (every view has member pixels and seeded blocks; markers 0)", () =>
            {
                none = Run();
                if (!Check("MV0 the scene", none != null)) return;
                string sum = MvLines("MV0", none);
                Check("MV0 nothing worn: every view has member pixels and seeded blocks, markers 0, uncovered 0", PresentOk(out _) && none.All(v => v.Markers == 0 && v.Miss == 0), sum);
            });

            Group("MV1", "inner bottom #2 (opaque all over) worn: (a) 0 and (b) 0 in every view", () =>
            {
                var r = Run((3, MvInnerOpaque, 0));
                if (!Check("MV1 the scene", r != null)) return;
                string sum = MvLines("MV1", r);
                bool present = PresentOk(out string why);
                Check("MV1 inner bottom #2 worn: 0 member px and 0 coverage in every view, markers 0 (present: the same views with nothing worn: " + why + ")",
                    present && r.All(v => v.Member == 0 && v.Cover == 0 && v.Markers == 0), sum);
            });

            Group("MV2", "inner bottom #1 worn: (b) 0 in every view; its dots covered by (a)", () =>
            {
                var r = Run((3, MvInner, 0));
                if (!Check("MV2 the scene", r != null)) return;
                string sum = MvLines("MV2", r);
                bool present = PresentOk(out string why);
                Check("MV2 inner bottom #1 worn: 0 coverage in every view, markers 0 (present: " + why + ")", present && r.All(v => v.Cover == 0 && v.Markers == 0), sum);
                Info($"MV2 the dots (a) covers: {r.Sum(v => v.Member)} member px in {r.Count(v => v.Member > 0)} views");
            });

            Group("MV3", "inner bottom #1 in its half state: covered", () =>
            {
                var r = Run((3, MvInner, 1));
                if (!Check("MV3 the scene", r != null)) return;
                string sum = MvLines("MV3", r);
                Check("MV3 the half state: markers 0, uncovered 0 in every view; present: the area shows without the mosaic and seeds in a view",
                    r.All(v => v.Markers == 0 && v.Miss == 0) && r.Any(v => v.Control > 0) && r.Any(v => v.Seeds > 0), sum);
            });

            Group("MV4", "pantyhose #1 (opacity about 0.8 >= theta): (b) 0 in every view", () =>
            {
                var r = Run((5, MvPanstHidden, 0));
                if (!Check("MV4 the scene", r != null)) return;
                string sum = MvLines("MV4", r);
                bool present = PresentOk(out string why);
                Check("MV4 pantyhose #1: 0 coverage in every view, markers 0, member px under the layer (present: " + why + ")",
                    present && r.All(v => v.Cover == 0 && v.Markers == 0) && r.Sum(v => v.Hidden) > 0, sum);
            });

            Group("MV5", "pantyhose #16 (opacity about 0.3): covered", () =>
            {
                var r = Run((5, MvPanstSheer, 0));
                if (!Check("MV5 the scene", r != null)) return;
                string sum = MvLines("MV5", r);
                Check("MV5 pantyhose #16: markers 0, uncovered 0 in every view; present: seeds in a view",
                    r.All(v => v.Markers == 0 && v.Miss == 0) && r.Any(v => v.Seeds > 0), sum);
            });

            Group("MV6", "inner bottom #1 with pantyhose #1: (b) 0 in every view", () =>
            {
                var r = Run((3, MvInner, 0), (5, MvPanstHidden, 0));
                if (!Check("MV6 the scene", r != null)) return;
                string sum = MvLines("MV6", r);
                bool present = PresentOk(out string why);
                Check("MV6 inner bottom #1 + pantyhose #1: 0 coverage in every view, markers 0 (present: " + why + ")", present && r.All(v => v.Cover == 0 && v.Markers == 0), sum);
            });

            // MV7's term was re-set after its first result (2026-11-11 23:02, the lead's ruling of 23:05): on #1 the dots of its dither show
            // from stage 0, so "the first stage where the area shows" was stage 1 and its few pixels rightly seeded nothing. Now on the
            // all-opaque #2, every stage judged; #1 keeps a report-only walk without a bar.
            List<MosaicTest.VisView> MvSlide(string id, string item, bool judge)
            {
                var (h, br) = MvScene((3, item, 0));
                if (!Check($"{id} the scene ({item})", h != null)) return null;
                try
                {
                    var k = MvCloth(h, br);
                    if (k == null) return null;
                    var key = k.Value;
                    var r = h.Rt.FindChara(br);
                    var row = h.Part.Openings(br, key)?.FirstOrDefault(o => o.Main);
                    if (!Check($"{id} the inner bottom's main band", row != null)) return null;
                    var kl = AdvancedPoseResolver.Resolve(r, "cf_J_LegLow01_L");
                    var kr = AdvancedPoseResolver.Resolve(r, "cf_J_LegLow01_R");
                    float uk = row.ProjectOnPath((kl.position + kr.position) * 0.5f), total = uk - row.PathAt;
                    int refused = 0, firstShow = -1, firstSeed = -1, badStages = 0;
                    List<MosaicTest.VisView> last = null;
                    for (int s = 0; s <= 12; s++)
                    {
                        if (s > 0)
                        {
                            var run = Wait(h, h.Ops.UndressSlide(br, InnerBottom, key.Renderer, null, total / 12f, null, o: ExecuteOptions.From(CommandSource.User)), "cloth.slide");
                            if (run.ErrorCode != null) refused++;
                            h.Rt.ApplyNow();
                            HideAccessories(h, br);
                        }
                        var vs = j.Measure(r.Context);
                        string sum = MvLines($"{id} stage {s}", vs);
                        Info($"{id} stage {s}: {sum}");
                        if (firstShow < 0 && vs.Any(v => v.Control > 0)) firstShow = s;
                        if (firstSeed < 0 && vs.Any(v => v.Seeds > 0)) firstSeed = s;
                        if (!vs.All(v => v.Markers == 0 && v.Miss == 0)) badStages++;
                        last = vs;
                    }
                    int lastControl = last?.Sum(v => v.Control) ?? 0, noneControl = none?.Sum(v => v.Control) ?? 0;
                    string what = $"asked {F(total, 3)} toward the knees in 12 stages, refused {refused}; the control first shows the area at stage {firstShow}, a block first seeds at stage {firstSeed}; " +
                                  $"stages with a marker or an uncovered px {badStages} of 13; the control at stage 12 {lastControl} marker px (MV0 {noneControl})";
                    if (judge)
                        Check($"{id} {item} made cloth and slid: at every stage markers 0 and uncovered 0; the area shows and a block seeds by the last stage; present: the control at the last stage >= half of MV0's",
                            refused == 0 && badStages == 0 && firstShow >= 0 && firstSeed >= 0 && noneControl > 0 && lastControl * 2 >= noneControl, what);
                    else Info($"{id} (report only, no bar) {item}: {what}");
                    return last;
                }
                finally { h.Dispose(); }
            }

            Group("MV7", "inner bottom #2 (opaque all over) made cloth and slid toward the knees in 12 stages: every stage judged; #1 the same, report only", () =>
            {
                MvSlide("MV7", MvInnerOpaque, true);
                MvSlide("MV7r", MvInner, false);
            });

            Group("MV8", "a hole cut over the area in inner bottom #1 made cloth: covered", () =>
            {
                var (h, br) = MvScene((3, MvInner, 0));
                if (!Check("MV8 the scene", h != null)) return;
                try
                {
                    var k = MvCloth(h, br);
                    if (k == null) return;
                    var (run, at, dist) = HoleOverRegion(h, br, InnerBottom, k.Value, 0.5f);
                    h.Rt.ApplyNow();
                    HideAccessories(h, br);
                    var r = j.Measure(h.Rt.FindChara(br).Context);
                    string sum = MvLines("MV8", r);
                    Check($"MV8 the hole over the area: markers 0, uncovered 0 in every view; present: the hole removed triangles ({run.Session?.Removed}), the area shows without the mosaic, seeds in a view",
                        run.ErrorCode == null && (run.Session?.Removed ?? 0) > 0 && r.All(v => v.Markers == 0 && v.Miss == 0) && r.Any(v => v.Control > 0) && r.Any(v => v.Seeds > 0), sum);
                }
                finally { h.Dispose(); }
            });

            Group("MV10", "the blended-layer cache follows the outfit in one scene: nothing worn, pantyhose #1 on, its state off, on again, the item changed to #16", () =>
            {
                var (h, br) = MvScene();
                if (!Check("MV10 the scene", h != null)) return;
                try
                {
                    var gathered = new List<(string what, int builds, int frames)>();
                    List<MosaicTest.VisView> Step(string what, Action change)
                    {
                        int b0 = HS2Next.MosaicWideFeature.LayerCacheBuilds, e0 = HS2Next.MosaicWideFeature.EnqueuedCount;
                        change?.Invoke();
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        HideAccessories(h, br);
                        var vs = j.Measure(h.Rt.FindChara(br).Context);
                        int builds = HS2Next.MosaicWideFeature.LayerCacheBuilds - b0, frames = HS2Next.MosaicWideFeature.EnqueuedCount - e0;
                        gathered.Add((what, builds, frames));
                        Info($"MV10 {what}: {MvLines("MV10 " + what, vs)}; the layer candidates gathered {builds} times in {frames} frames with the wide pass");
                        return vs;
                    }
                    void Wear(string item) => h.Ops.ChangeItem(new[] { br }, MvPath(5), item, ExecuteOptions.NotRecorded);
                    void State(int st) => h.Ops.SetClothesStates(new[] { br }, new List<(int, int)> { (5, st) }, false, ExecuteOptions.NotRecorded);
                    var s1 = Step("1 nothing worn", null);
                    var s2 = Step("2 pantyhose #1 on", () => { Wear(MvPanstHidden); State(0); });
                    var s3 = Step("3 its state off", () => State(2));
                    var s4 = Step("4 on again", () => State(0));
                    var s5 = Step("5 the item changed to #16", () => Wear(MvPanstSheer));
                    bool Seeded(List<MosaicTest.VisView> v) => v.Any(x => x.Seeds > 0) && v.All(x => x.Miss == 0 && x.Markers == 0);
                    bool Hidden(List<MosaicTest.VisView> v) => v.All(x => x.Cover == 0 && x.Markers == 0) && v.Sum(x => x.Hidden) > 0;
                    Check("MV10 the seeds follow the outfit with the cache in place: 1 seeded, 2 hidden (0 coverage), 3 seeded again (state off), 4 hidden, 5 seeded (#16); markers 0, uncovered 0 throughout",
                        Seeded(s1) && Hidden(s2) && Seeded(s3) && Hidden(s4) && Seeded(s5),
                        $"coverage {s1.Sum(v => v.Cover)} / {s2.Sum(v => v.Cover)} / {s3.Sum(v => v.Cover)} / {s4.Sum(v => v.Cover)} / {s5.Sum(v => v.Cover)} px, seeds {s1.Sum(v => v.Seeds)} / {s2.Sum(v => v.Seeds)} / {s3.Sum(v => v.Seeds)} / {s4.Sum(v => v.Seeds)} / {s5.Sum(v => v.Seeds)}, under layers {s2.Sum(v => v.Hidden)} / {s4.Sum(v => v.Hidden)}");
                    // the cache itself (MosaicWideFeature.LayerCacheBuilds): gathered again after each item change (steps 2 and 5), at most once
                    // in a step's frames with the wide pass (a step renders at least its seven views with the pass)
                    Check("MV10 the layer candidates are gathered again after each item change (steps 2 and 5) and at most once per step, not every frame (each step >= 7 frames with the wide pass)",
                        gathered.Count == 5 && gathered[1].builds >= 1 && gathered[4].builds >= 1 && gathered.All(x => x.builds <= 1 && x.frames >= 7),
                        string.Join("; ", gathered.Select(x => $"{x.what}: {x.builds} in {x.frames} frames")));
                }
                finally { h.Dispose(); }
            });

            Group("MV9", "skin poking through an inner bottom (gesolaw#79): covered", () =>
            {
                var r = Run((3, MvPoke, 0));
                if (r == null) { Warn($"MV9 the inner bottom {MvPoke} is not installed: not run"); return; }
                string sum = MvLines("MV9", r);
                Check("MV9 skin poking through: markers 0, uncovered 0 in every view; present: the area shows without the mosaic",
                    r.All(v => v.Markers == 0 && v.Miss == 0) && r.Any(v => v.Control > 0), sum);
            });
        }
    }

    /// <summary>The inner bottom made cloth as the walks make it (still, the field, the masks at coverage); its key or null.</summary>
    static ClothGarmentKey? MvCloth(Host h, string br)
    {
        var worn = Worn(h, br, InnerBottom);
        if (!Check("MV a worn readable renderer on the inner bottom (setup)", worn != null, "none")) return null;
        var k = Use(h, br, InnerBottom, ClothPartEntry.ModeStill, worn.Renderer);
        if (k == null) return null;
        if (BakeField(h, br) == null) return null;
        Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool _));
        h.Rt.ApplyNow();
        h.Frames(2);
        HideAccessories(h, br);
        return k;
    }
}
