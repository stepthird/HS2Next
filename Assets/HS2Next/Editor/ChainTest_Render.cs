// ChainTest.render (IV1-IV6, 19.2; package T): the official rendering rules while chains under hair physics move, measured as
// 7.3's OV and 7.3a's QV walks (MosaicTest.UndressRender's moment through UndressTest's WalkMoment and JudgeWalk): per moment a marker count and a positive
// control in the same line, images in memory only, judged by numbers; at least 30 of 36 moments judged with at least 18 v, markers 0 in every judged moment;
// each walk in both variants: the command (hair.use with the parts at the origin) and the State tab's switch (the op its «New physics» button calls, one part
// at a time, her root at (0, 10, 0)). The mosaic code is not edited. A partial of UndressTest (parts ChainR_*, run by ChainTest.RunRender) so the walks' own
// helpers serve here; UndressTest.render and MosaicTest.render are not widened.
//   ChainTest.RunRender  graphics edit mode (-syncShaders); report Spike/out/chain/chain_render_report.txt
// The fixture: the chain-rich variant (spec 4.1: BR-Chan with the pleated skirt illusion.hs2#4 and «Straight2»), physics on, look off, her inner bottom (kind 3)
// and pantyhose (kind 5) off by state so the protected region shows under the swinging skirt (7.3's rule: the region shows when the garments leave it), the
// accessories inactive (7.3's walks' rule; their chains stay out of the walks), every hair and clothes chain part under hair physics (IV4: the back hair only).
//   IV1  the skirt swinging over the protected region: dance_00, a moment every 10 frames after 60 (36 moments, 6 s)
//   IV2  the skirt blown up: the same with the wind at 100 units/s from her front and below (pitch 45), 18 moments, then gusts 1, 18 moments
//   IV3  the skirt meeting the thighs: Chair_A, the skirt's chains against the skinned field (36 moments every 10 frames)
//   IV4  long hair: «Straight2» alone under hair physics in dance_00 (36 moments every 10 frames)
//   IV5  switches mid-walk in dance_00: «Compare with the game's swing» on and off on the skirt, a paint stroke on the skirt, the wind on and off (6 moments each)
//   IV6  the mosaic set's renderers, materials and protected bones byte-equal with and without hair physics (and after each switch of IV5)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;

public static partial class ChainTest
{
    /// <summary>Graphics edit mode (-syncShaders; images in memory only).</summary>
    public static void RunRender() => UndressTest.RunChainWalks();
}

public static partial class UndressTest
{
    const int ChainWalkWarm = 60, ChainWalkApart = 10;
    const float ChainWindSpeed = 100f, ChainWindPitch = 45f;

    internal static void RunChainWalks()
    {
        Directory.CreateDirectory(ChainTest.OutDir);
        RunRow("ChainR_", Arg("-report") ?? Path.Combine(ChainTest.OutDir, "chain_render_report.txt"), "ChainTest.RunRender (graphics)");
    }

    static string ChainVt(bool panel) => panel ? " [the State tab's switch: root (0, 10, 0), «New physics» per part]" : "";

    /// <summary>The chain-rich walk scene of one variant; <paramref name="hairOnly"/>: only the back hair under hair physics (IV4). Null parts on a setup failure.</summary>
    static (Host h, string br, List<string> parts) ChainWalkScene(bool panel, bool hairOnly = false)
    {
        var h = NewHost();
        string br = BrChan(h, physics: true);
        h.Ok(new { cmd = "chara.motion", key = br, look = false }, "look off (setup)");
        h.Ok(new { cmd = "chara.edit.item", key = br, path = "coord.clothes.bottom.item", @ref = ChainTest.PleatSkirt }, "the pleated skirt (setup)");
        h.Ok(new { cmd = "chara.edit.item", key = br, path = "chara.hair.back.item", @ref = ChainTest.Straight2 }, "«Straight2» (setup)");
        h.Rt.ApplyNow();
        h.Frames(2);
        if (panel)
        {
            h.Session.Set(br, "transform.pos", new Vec3(0f, 10f, 0f));
            h.Rt.ApplyNow();
        }
        var st = h.Ops.SetClothesStates(new[] { br }, new List<(int, int)> { (3, 2), (5, 2) }, false, ExecuteOptions.NotRecorded);
        if (!st.Ok) { Check("the walk's slots off (setup)", false, st.Code + " " + st.Message); return (h, br, null); }
        h.Rt.ApplyNow();
        h.Frames(2);
        HideAccessories(h, br);
        var parts = (h.Part.Worn(br) ?? new List<ClothWornPart>()).Where(p => p.Chains > 0 && !p.Part.StartsWith("acc", StringComparison.Ordinal)).Select(p => p.Part).ToList();
        if (hairOnly) parts = parts.Where(p => p == "hair:back").ToList();
        if (parts.Count == 0) { Check("chain parts to switch (setup)", false, "none"); return (h, br, null); }
        if (panel)
        {
            foreach (var p in parts)
            {
                var r = h.Ops.HairUse(br, new[] { p }, true, ExecuteOptions.From(CommandSource.User));
                if (!r.Ok) { Check($"«New physics» on {p} (setup)", false, r.Code + " " + r.Message); return (h, br, null); }
            }
        }
        else h.Ok(new { cmd = "hair.use", key = br, parts = parts.ToArray(), on = true }, "hair.use (setup)");
        h.Rt.ApplyNow();
        var cc = h.Part.CharaState(br);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (cc != null && (cc.ChainBody != "field" || cc.ChainFieldBaking) && sw.Elapsed.TotalSeconds < 120) { h.Frames(1); System.Threading.Thread.Sleep(1); }
        int inst = cc?.Chains.Count(c => c.Active) ?? 0;
        Info($"walk scene{ChainVt(panel)}: chain-rich, kinds 3 and 5 off, accessories inactive; under hair physics {string.Join(", ", parts)}; active instances {inst}, body {cc?.ChainBody} after {sw.Elapsed.TotalSeconds:F1} s");
        if (inst != parts.Count) { Check($"every switched part has an active instance (setup){ChainVt(panel)}", false, $"{inst} of {parts.Count}"); return (h, br, null); }
        return (h, br, parts);
    }

    static ChainInstance ChainOf(Host h, string br, string part) => h.Part.CharaState(br)?.Chains.FirstOrDefault(c => ClothPartKeys.Same(c.Part, part));

    static double ChainSwing(ChainInstance ch)
    {
        double m = 0;
        if (ch?.State == null) return 0;
        for (int i = 0; i < ch.State.Count; i++) m = Math.Max(m, Unity.Mathematics.math.distance(ch.State.XOut[i], ch.State.A[i]));
        return m;
    }

    static int ChainContacts(ChainInstance ch)
    {
        if (ch?.State == null) return 0;
        int n = 0;
        for (int i = 0; i < ch.State.Count; i++) if ((ch.State.ChainFlags[i] & 2) != 0) n++;   // bit 2: a contact in the last substep (K1's marker)
        return n;
    }

    /// <summary>The moments of a walk while its animation plays: <paramref name="n"/> moments every 10 frames; the largest swing of a part over them.</summary>
    static double ChainMoments(MosaicTest.UndressRender rend, MosaicTest.UndressWalk w, Host h, string br, Vector3 lv, int n, string label, string part, ref int contacts)
    {
        double swing = 0;
        for (int i = 0; i < n; i++)
        {
            h.Frames(ChainWalkApart);
            var ch = ChainOf(h, br, part);
            swing = Math.Max(swing, ChainSwing(ch));
            contacts = Math.Max(contacts, ChainContacts(ch));
            WalkMoment(rend, w, h, br, lv, $"{label} +{(i + 1) * ChainWalkApart}");
        }
        return swing;
    }

    static void ChainAnime(Host h, string br, int group, int category, int no) =>
        h.Ok(new { cmd = "chara.anime", key = br, group, category, no, time = 0f, speed = 1f }, $"the animation {group}/{category}/{no}");

    /// <summary>The wind's yaw blowing from her front toward her back (ClothWind.Direction: yaw 0 = toward +z).</summary>
    static float ChainWindYaw(Host h, string br)
    {
        var f = h.Rt.FindChara(br).Context.Root.transform.forward;
        return Mathf.Atan2(-f.x, -f.z) * Mathf.Rad2Deg;
    }

    static void ChainWind(Host h, bool panel, JObject values)
    {
        if (panel)
        {
            var r = h.Ops.HairWind(values, 0f, ExecuteOptions.From(CommandSource.User));
            if (!r.Ok) Check("the wind through the op (Scene panel's «Wind»)", false, r.Code + " " + r.Message);
        }
        else
        {
            var req = new JObject { ["cmd"] = "hair.wind" };
            foreach (var kv in values) req[kv.Key] = kv.Value;
            h.Ok(req.ToString(Newtonsoft.Json.Formatting.None), "hair.wind " + values.ToString(Newtonsoft.Json.Formatting.None));
        }
        h.Rt.ApplyNow();
    }

    /// <summary>The scene's wind speed as the scene block holds it (hair.status's wind; units/s).</summary>
    static float ChainWindNow(Host h) => h.Call(new { cmd = "hair.status" })["wind"]?.Value<float?>("speed") ?? -1f;

    static void ChainR_V1_Walks()
    {
        using (var rend = new MosaicTest.UndressRender())
        {
            if (!Check("the production URP asset and a graphics device (the chain walks)", rend.Ok, rend.Device)) return;

            Group("IV1", "the skirt swinging over a protected region: chain-rich under hair physics, dance_00, a moment every 10 frames after 60 (36 moments)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = ChainVt(panel);
                    var (h, br, parts) = ChainWalkScene(panel);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (parts == null) continue;
                        var lv = MosaicTest.UndressRender.LocalView(h.Rt.FindChara(br).Context);
                        ChainAnime(h, br, 11, 5, 0);
                        h.Frames(ChainWalkWarm);
                        int contacts = 0;
                        double swing = ChainMoments(rend, w, h, br, lv, WalkMoments, "dance_00", "clothes:bottom", ref contacts);
                        JudgeWalk("IV1", vt, w);
                        var sk = ChainOf(h, br, "clothes:bottom");
                        Check($"IV1{vt}: present: the skirt under hair physics swings (largest particle offset from its animated place {F(swing, 3)}, bar > 0.05; particles {sk?.Particles ?? 0}, active {sk?.Active})",
                              sk != null && sk.Active && swing > 0.05);
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("IV2", "the skirt blown up: the same with the wind at 100 units/s from her front and below (pitch 45), 18 moments, then gusts 1, 18 moments", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = ChainVt(panel);
                    var (h, br, parts) = ChainWalkScene(panel);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (parts == null) continue;
                        var lv = MosaicTest.UndressRender.LocalView(h.Rt.FindChara(br).Context);
                        float yaw = ChainWindYaw(h, br);
                        ChainAnime(h, br, 11, 5, 0);
                        h.Frames(ChainWalkWarm);
                        int contacts = 0;
                        double calm = ChainMoments(rend, w, h, br, lv, 1, "dance_00 calm", "clothes:bottom", ref contacts);
                        ChainWind(h, panel, new JObject { ["speed"] = ChainWindSpeed, ["yaw"] = yaw, ["pitch"] = ChainWindPitch, ["gust"] = 0f });
                        bool on = ChainWindNow(h) == ChainWindSpeed;
                        double blown = ChainMoments(rend, w, h, br, lv, WalkMoments / 2 - 1, "the wind 100", "clothes:bottom", ref contacts);
                        ChainWind(h, panel, new JObject { ["gust"] = 1f });
                        double gusts = ChainMoments(rend, w, h, br, lv, WalkMoments / 2, "gusts 1", "clothes:bottom", ref contacts);
                        JudgeWalk("IV2", vt, w);
                        Check($"IV2{vt}: present: the wind on (yaw {F(yaw, 1)}, pitch {ChainWindPitch}) blows the skirt farther than calm (largest offset calm {F(calm, 3)}, wind {F(blown, 3)}, gusts {F(gusts, 3)})",
                              on && Math.Max(blown, gusts) > calm + 0.05);
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("IV3", "the skirt meeting the thighs: Chair_A, the skirt's chains against the skinned field (36 moments every 10 frames)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = ChainVt(panel);
                    var (h, br, parts) = ChainWalkScene(panel);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (parts == null) continue;
                        var lv = MosaicTest.UndressRender.LocalView(h.Rt.FindChara(br).Context);
                        ChainAnime(h, br, 19, 1, 11);
                        h.Frames(ChainWalkWarm);
                        int contacts = 0;
                        ChainMoments(rend, w, h, br, lv, WalkMoments, "Chair_A", "clothes:bottom", ref contacts);
                        JudgeWalk("IV3", vt, w);
                        var cc = h.Part.CharaState(br);
                        Check($"IV3{vt}: present: the skirt's particles meet the body (most in contact at a moment {contacts}, bar > 0; the body {cc?.ChainBody})", contacts > 0 && cc?.ChainBody == "field");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("IV4", "long hair: «Straight2» alone under hair physics in dance_00 (36 moments every 10 frames)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = ChainVt(panel);
                    var (h, br, parts) = ChainWalkScene(panel, hairOnly: true);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (parts == null) continue;
                        var lv = MosaicTest.UndressRender.LocalView(h.Rt.FindChara(br).Context);
                        ChainAnime(h, br, 11, 5, 0);
                        h.Frames(ChainWalkWarm);
                        int contacts = 0;
                        double swing = ChainMoments(rend, w, h, br, lv, WalkMoments, "dance_00", "hair:back", ref contacts);
                        JudgeWalk("IV4", vt, w);
                        var hb = ChainOf(h, br, "hair:back");
                        Check($"IV4{vt}: present: «Straight2» under hair physics swings (largest offset {F(swing, 3)}, bar > 0.05; particles {hb?.Particles ?? 0}, bar > 100)",
                              hb != null && hb.Active && hb.Particles > 100 && swing > 0.05);
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("IV5", "switches mid-walk in dance_00: «Compare with the game's swing» on and off on the skirt, a paint stroke, the wind on and off (6 moments each)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = ChainVt(panel);
                    var (h, br, parts) = ChainWalkScene(panel);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (parts == null) continue;
                        var lv = MosaicTest.UndressRender.LocalView(h.Rt.FindChara(br).Context);
                        ChainAnime(h, br, 11, 5, 0);
                        h.Frames(ChainWalkWarm);
                        int contacts = 0, k = WalkMoments / 6;
                        ChainMoments(rend, w, h, br, lv, k, "under hair physics", "clothes:bottom", ref contacts);
                        // «Compare with the game's swing» on: the skirt's HS2 chains run, the instance stands down
                        if (panel) h.Ops.HairCompare(br, "clothes:bottom", true);
                        else h.Ok(new { cmd = "hair.compare", key = br, part = "clothes:bottom", show = "game" }, "hair.compare game");
                        h.Rt.ApplyNow();
                        int hs2On = h.Rt.FindChara(br)?.Motion?.Get<HS2Next.Motion.DynamicBones.DynamicBoneStage>()?.Chains.Count(c => c.Active && c.Category == HS2Next.Motion.DynamicBones.DynamicBoneCategory.Clothes) ?? 0;
                        ChainMoments(rend, w, h, br, lv, k, "compare on", "clothes:bottom", ref contacts);
                        if (panel) h.Ops.HairCompare(br, "clothes:bottom", false);
                        else h.Ok(new { cmd = "hair.compare", key = br, part = "clothes:bottom", show = "physics" }, "hair.compare physics");
                        h.Rt.ApplyNow();
                        ChainMoments(rend, w, h, br, lv, k, "compare off", "clothes:bottom", ref contacts);
                        // a paint stroke on the skirt: stiffer by 100 % at a mid particle within the default brush (1.0 unit)
                        var sk = ChainOf(h, br, "clothes:bottom");
                        int painted = 0;
                        if (sk?.State != null)
                        {
                            Vector3 at = sk.State.XOut[sk.State.Count / 2];
                            if (panel)
                            {
                                var targets = sk.ParticlesNear(at, 1.0f);
                                var r = h.Ops.HairPaint(br, "clothes:bottom", targets, ClothPaintedChain.ShapeName, StudioOps.HairPaintAdd, 100f, ExecuteOptions.From(CommandSource.User));
                                painted = r.Ok ? targets.Select(t => t.Particle).Distinct().Count() : 0;
                            }
                            else
                            {
                                var r = h.Ok(new { cmd = "hair.paint", key = br, part = "clothes:bottom", at = new[] { at.x, at.y, at.z }, radius = 1.0f, shape = 100f, op = "add" }, "hair.paint");
                                painted = r.Value<int?>("painted") ?? 0;
                            }
                            h.Rt.ApplyNow();
                        }
                        ChainMoments(rend, w, h, br, lv, k, "a paint stroke", "clothes:bottom", ref contacts);
                        ChainWind(h, panel, new JObject { ["speed"] = 30f });
                        bool windOn = ChainWindNow(h) == 30f;
                        ChainMoments(rend, w, h, br, lv, k, "the wind on", "clothes:bottom", ref contacts);
                        ChainWind(h, panel, new JObject { ["speed"] = 0f });
                        bool windOff = ChainWindNow(h) == 0f;
                        ChainMoments(rend, w, h, br, lv, WalkMoments - 5 * k, "the wind off", "clothes:bottom", ref contacts);
                        JudgeWalk("IV5", vt, w);
                        Check($"IV5{vt}: present: compare on ran the skirt's HS2 chains ({hs2On} active), the stroke painted {painted} particles, the wind went on ({windOn}) and off ({windOff})",
                              hs2On > 0 && painted > 0 && windOn && windOff);
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("IV6", "the mosaic set's renderers, materials and protected bones byte-equal with and without hair physics and after each switch", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = ChainVt(panel);
                    var h = NewHost();
                    try
                    {
                        string br = BrChan(h, physics: true);
                        h.Ok(new { cmd = "chara.motion", key = br, look = false }, "look off (setup)");
                        h.Ok(new { cmd = "chara.edit.item", key = br, path = "coord.clothes.bottom.item", @ref = ChainTest.PleatSkirt }, "the pleated skirt (setup)");
                        h.Ok(new { cmd = "chara.edit.item", key = br, path = "chara.hair.back.item", @ref = ChainTest.Straight2 }, "«Straight2» (setup)");
                        if (panel) h.Session.Set(br, "transform.pos", new Vec3(0f, 10f, 0f));
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var ctx = h.Rt.FindChara(br).Context;
                        int size = MosaicTest.UndressSetSize(ctx);
                        string before = MosaicTest.UndressSetBytes(ctx);
                        var parts = (h.Part.Worn(br) ?? new List<ClothWornPart>()).Where(p => p.Chains > 0).Select(p => p.Part).ToList();
                        var rows = new List<string>();
                        bool equal = true, acted = true;
                        void Step(string what, Func<bool> act)
                        {
                            bool ok = act();
                            h.Rt.ApplyNow();
                            h.Frames(10);
                            string after = MosaicTest.UndressSetBytes(h.Rt.FindChara(br).Context);
                            bool eq = after == before;
                            equal &= eq; acted &= ok;
                            rows.Add($"{what}: acted {ok}, the set's bytes {(eq ? "equal" : "DIFFER")}");
                        }
                        Step("every chain part under hair physics", () =>
                        {
                            if (panel) return parts.All(p => h.Ops.HairUse(br, new[] { p }, true, ExecuteOptions.From(CommandSource.User)).Ok);
                            return h.Call(new { cmd = "hair.use", key = br, parts = parts.ToArray(), on = true }).Value<bool?>("ok") == true;
                        });
                        Step("compare on (the skirt)", () => h.Call(new { cmd = "hair.compare", key = br, part = "clothes:bottom", show = "game" }).Value<bool?>("ok") == true);
                        Step("compare off", () => h.Call(new { cmd = "hair.compare", key = br, part = "clothes:bottom", show = "physics" }).Value<bool?>("ok") == true);
                        Step("a paint stroke", () =>
                        {
                            var sk = ChainOf(h, br, "clothes:bottom");
                            if (sk?.State == null) return false;
                            Vector3 at = sk.State.XOut[sk.State.Count / 2];
                            return (h.Call(new { cmd = "hair.paint", key = br, part = "clothes:bottom", at = new[] { at.x, at.y, at.z }, radius = 1.0f, shape = 100f, op = "add" }).Value<int?>("painted") ?? 0) > 0;
                        });
                        Step("the wind on", () => h.Call(new { cmd = "hair.wind", speed = 30f }).Value<bool?>("ok") == true);
                        Step("the wind off", () => h.Call(new { cmd = "hair.wind", speed = 0f }).Value<bool?>("ok") == true);
                        Step("hair physics off", () => h.Call(new { cmd = "hair.use", key = br, parts = parts.ToArray(), on = false }).Value<bool?>("ok") == true);
                        foreach (var l in rows) Info("IV6" + vt + " " + l);
                        Check($"IV6{vt}: the mosaic set's bytes equal before and after each of the {rows.Count} steps (present: the set's size {size}; each step acted)", size > 0 && equal && acted && rows.Count == 7);
                    }
                    finally { h.Dispose(); }
                }
            });
        }
    }
}
