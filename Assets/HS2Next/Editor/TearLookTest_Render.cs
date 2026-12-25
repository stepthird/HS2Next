// TearLookTest.render, R's parts (graphics edit mode, the production URP asset, -syncShaders, 15.4, 17.2): images in memory only,
// judged by numbers; nothing is written as an image. Every group runs in both variants (the plain use at the origin; the panel's «Make cloth» at (0, 10, 0)).
//   (the cut set of a view: covered with the mark off and not with it on, each against a reference of the same state with the renderer hidden)
//   QB1  a bake of a frayed garment (a «Tear» stroke, a hole, two small holes on BR-Chan's top): the item's mesh carries channel 6 equal to the copy's; the
//        bake's renderer record holds the look (the 12 values and the holes), its materials neither the keyword nor a look property (QL9's bake part); the
//        item's materials carry the mark and the values; the item's drawn cut set equals the garment's at the bake pose (present: cut px > 0); after a save
//        and a load the item draws the look again
//        (the lead's final form after the probes QPR4 / QPR5 and the 23:37 run, changes of method after results: with the threads' share at 0 on both
//        draws, by ApplyRecord, at most 2 px differ and each lies within 1 px of the garment's cut boundary, at 5, 2.5 and 1.25 units on her top and at 2.5
//        units BY DEPTH on BR-Chan's bottom (a closed garment: drawn alone, its own back panel keeps a colour cut covered); with the threads on the differing
//        px are printed (named finding QN16); the bone weights' control is a print of the probe file (QPR7))
//   QB1H the threads-0 bar tried on a case not read before it counts: HERO107's top, plain, 2.5 units, by depth (the lead's 00:2x ruling after the colour
//        read 0 / 0 cut px there, a method changed after a result: read as the bottom's line is, whose garment drawn alone keeps a colour cut covered by
//        its own back panel, QPR4)
//   QL7L QL7's fixture listed first (report only): per candidate garment 7.1's inner faces, 7.2's flap classifier, blend shapes, the doubled copy, and the faces
//        seen from in front of and behind its front point
//   QL7  a double-sided torn copy shows the look from behind: the inside view (from within the hidden body) cuts within 5 % of the outside view's count, by depth
//        (the lead's 19:3x ruling, a change of method after the 19:29 result: cut = the nearest garment surface farther by more than 0.02 with the mark on, or
//        gone), after a control of the faces each camera sees with the mark off (the CPU's nearest triangle against the GPU's depth); the garment is a
//        single-layer one with «Double-sided» on, chosen from QL7L (the lead's 21:00 ruling after the 20:57 result: BR-Chan's top is a two-layer shell)
//   QN14 report only: what a hole shows on BR-Chan's top (a two-layer shell): of the hole's px (the garment's own depth moved back by more than 0.02 or gone),
//        the share showing skin, the garment's own inner layer, or something else (by renderer); a mesh hole, a small hole, a «Tear» stroke; plain and panel
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.Universal.Internal;
using Object = UnityEngine.Object;

public static partial class UndressTest
{
    /// <summary>The production URP asset for the look's renders (as DrapeTest's scope).</summary>
    sealed class LookPipeline : IDisposable
    {
        readonly RenderPipelineAsset d, q;
        readonly bool async;
        public readonly bool Ok;
        public LookPipeline()
        {
            d = GraphicsSettings.defaultRenderPipeline; q = QualitySettings.renderPipeline; async = ShaderUtil.allowAsyncCompilation;
            var prod = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HS2Next.App.AppPipeline.EditorAssetPath);
            Ok = prod && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (!Ok) return;
            ShaderUtil.allowAsyncCompilation = false;
            GraphicsSettings.defaultRenderPipeline = prod; QualitySettings.renderPipeline = prod;
        }
        public void Dispose() { GraphicsSettings.defaultRenderPipeline = d; QualitySettings.renderPipeline = q; ShaderUtil.allowAsyncCompilation = async; }
    }

    /// <summary>One render of a camera in memory (1280 x 720, no anti-aliasing) through the capture service.</summary>
    static Color32[] LookShot(Host h, Camera cam)
    {
        var turned = new List<SkinnedMeshRenderer>();
        foreach (var s in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (s && !s.forceMatrixRecalculationPerRender) { s.forceMatrixRecalculationPerRender = true; turned.Add(s); }
        HS2Next.Screenshots.CaptureResult res;
        try
        {
            res = HS2Next.Screenshots.CaptureService.RenderSync(h.Rt, cam, new HS2Next.Screenshots.CaptureRequest
            {
                Width = 1280, Height = 720, Aa = HS2Next.Screenshots.CaptureService.None, MaxPixels = HS2Next.Screenshots.CaptureLimits.HardMaxPixels,
            });
        }
        finally { foreach (var s in turned) if (s) s.forceMatrixRecalculationPerRender = false; }
        var t = new Texture2D(2, 2);
        try { t.LoadImage(res.Png); return t.GetPixels32(); }
        finally { Object.DestroyImmediate(t); }
    }

    static Camera LookCam(Host h, Vector3 from, Vector3 at, float fov = 30f)
    {
        var cam = h.Rt.GetPart<SceneViewCamera>()?.Camera;
        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
        cam.fieldOfView = fov;
        return cam;
    }

    /// <summary>The pixels that differ between two shots (any channel by more than <paramref name="level"/>).</summary>
    static bool[] DiffMask(Color32[] a, Color32[] b, int level = 2)
    {
        var m = new bool[a.Length];
        for (int i = 0; i < a.Length; i++) m[i] = Math.Max(Math.Abs(a[i].r - b[i].r), Math.Max(Math.Abs(a[i].g - b[i].g), Math.Abs(a[i].b - b[i].b))) > level;
        return m;
    }

    /// <summary>The mark on (or off) on every material of a renderer that declares it, without the look's bookkeeping (a test's switch; restored by the caller).</summary>
    static int SwitchMark(Renderer r, bool on)
    {
        int n = 0;
        foreach (var m in r.sharedMaterials)
        {
            var kw = ClothLook.KeywordOf(m);
            if (!kw.isValid) continue;
            m.SetKeyword(kw, on);
            n++;
        }
        return n;
    }

    static void LookR_A1_Bake()
    {
        using (var pl = new LookPipeline())
        {
            if (!Check("the production URP asset and a graphics device", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
            Group("QB1", "a bake of a frayed garment: channel 6, the look record, the item's mark and its cut set; after a save and a load the item draws the look again", () =>
            {
                if (!MarkDeclared) { Check("QB1: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                var qb1Owned = new List<Object>();
                Info("QB1: the lead's final form (23:1x after QPR5, 23:4x after the 23:37 run; changes of method after results): with the threads' share at 0 (raggedness, the band and the holes on) at most 2 px differ, each within 1 px of the garment's cut boundary, " +
                     "at 5, 2.5 and 1.25 units (her top) and at 2.5 units by depth (her bottom, a closed garment); the threads on are printed (QN16); the bone weights' control is QPR7's print");
                try
                {
                    foreach (bool panel in Variants)
                    {
                        string vt = Vt(panel);
                        var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                        try
                        {
                            if (Inst(h, br, key) == null) { Check("QB1" + vt + ": the top as cloth", false, "none"); continue; }
                            string err = TearAndHole(h, br, key, out Vector3 holeAt);
                            var inst = Inst(h, br, key);
                            string rn = inst.Smr.name;
                            var sp = inst.SourcePositions;
                            AddHoles(h, br, key, new[] { ((Vector3)sp[sp.Length / 3], 0.05f), ((Vector3)sp[2 * sp.Length / 3], 0.05f) });
                            h.Frames(2);
                            inst = Inst(h, br, key);
                            var row = LookRow(h, br, key);
                            if (!Check($"QB1{vt}: the frayed top (present: operations {inst.TearOperations}, holes {row?.Holes.Count ?? 0}, mark {row?.Mark ?? "-"})",
                                       err == null && row != null && row.Mark == ClothLook.MarkOn && row.Holes.Count == 2, err)) continue;
                            var copyUv = Channel6(inst.Copy);
                            var values = row.Values.Uniforms(row.Holes.Count);
                            var mk = h.Ok(new { cmd = "bake.make", key = br, parts = new[] { "clothes0" }, hide = false, store = false, name = "qb1" }, "bake.make of her top");
                            string item = (string)mk["items"]?[0];
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            var it = item == null ? null : h.Rt.FindItem(item);
                            var proto = it == null ? null : BakeCache.PrototypeOf(it);
                            if (!Check($"QB1{vt}: an item and its prototype", proto != null, Short(h.LastText))) continue;
                            var b = proto.Bake;
                            int ri = b.Renderers.FindIndex(q => q.Node >= 0 && q.Node < b.Nodes.Count && b.Nodes[q.Node].Name == inst.Smr.name && q.Mesh >= 0);
                            var rd = ri >= 0 ? b.Renderers[ri] : null;
                            bool recOk = rd?.Look != null && rd.Look.Values.Length == 12 && Enumerable.Range(0, 12).All(i => BitConverter.SingleToInt32Bits(rd.Look.Values[i]) == BitConverter.SingleToInt32Bits(values[i])) &&
                                         rd.Look.Holes.Count == row.Holes.Count && Enumerable.Range(0, row.Holes.Count).All(i => rd.Look.Holes[i] == new Vector4(row.Holes[i].At.X, row.Holes[i].At.Y, row.Holes[i].At.Z, row.Holes[i].R));
                            var matData = rd == null ? new List<BakeData.MatData>() : rd.Materials.Where(i => i >= 0 && i < b.Materials.Count).Select(i => b.Materials[i]).ToList();
                            int leaked = matData.Sum(md => md.Props.Count(p => ClothLook.IsLookProperty(p.Name)));
                            int keyworded = matData.Count(md => md.Keywords.Any(ClothLook.IsLookKeyword));
                            Check($"QB1{vt}: the bake's renderer record holds the look (12 values and {row.Holes.Count} holes, bit for bit); its materials hold no look property (QL9; G's marker: the keyword stays in shaderKeywords, {keyworded} of {matData.Count} material(s) list it)",
                                  recOk && leaked == 0 && matData.Count > 0, $"record {(rd?.Look == null ? "absent" : "values " + string.Join(", ", rd.Look.Values.Select(v => G(v))) + ", holes " + rd.Look.Holes.Count)}; leaked names {leaked}");
                            // the item's renderer: channel 6 and the mark
                            var itemRenderer = it.Instance ? it.Instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == inst.Smr.name) : null;
                            var itemUv = itemRenderer ? Channel6(itemRenderer.sharedMesh) : null;
                            bool uvOk = itemUv != null && copyUv != null && itemUv.Length == copyUv.Length && Enumerable.Range(0, copyUv.Length).All(i => BitConverter.SingleToInt32Bits(itemUv[i]) == BitConverter.SingleToInt32Bits(copyUv[i]));
                            int marked = itemRenderer ? itemRenderer.sharedMaterials.Count(m => { var kw = ClothLook.KeywordOf(m); return kw.isValid && m.IsKeywordEnabled(kw) && m.GetVector(ClothLook.PropertyPrefix + "Fray") == new Vector4(values[0], values[1], values[2], values[3]); }) : 0;
                            Check($"QB1{vt}: the item's mesh carries channel 6 equal to the copy's ({copyUv?.Length / 4 ?? 0} vertices) and its materials the mark with the values (present: {marked} marked)",
                                  uvOk && marked > 0, $"channel 6 {(itemUv == null ? "absent" : uvOk ? "equal" : "differs")}, marked {marked}");
                            // the cut sets: the garment alone, then the item's renderer alone, from one camera in front of the hole's point looking at it (the lead's final
                            // form after QPR5: with the threads' share at 0 the sets are equal; the threads on are printed, QN16; the bone weights' control at 1.25 units)
                            var (fwd, _) = Axes(h, br);
                            var all = h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).Concat(it.Instance.GetComponentsInChildren<Renderer>(true)).ToList();
                            Info($"QB1{vt}: the views look at the hole's point {V(holeAt)} from the front");
                            if (ClothLook.RecordOf(inst.Smr, out float[] rv, out List<Vector4> rh))
                            {
                                Qb1Views(h, vt, "her top", inst.Smr, itemRenderer, rv, rh, all, holeAt, fwd, new[] { 5f, 2.5f, 1.25f }, false, qb1Owned);
                            }
                            else Check($"QB1{vt}: the garment's look record for the views (setup)", false, "none");
                            // a save and a load: the item from the stored main draws the look again
                            string path = (string)h.Ok(new { cmd = "scene.save", name = "qb1_" + (panel ? "panel" : "plain"), overwrite = true, thumb = "placeholder", clock = "2026-11-12T00:00:00Z" }, "scene.save")["path"];
                            h.Ok(new { cmd = "scene.load", path }, "scene.load");
                            h.Frames(3);
                            h.Rt.ApplyNow();
                            var it2 = h.Rt.FindItem(item);
                            var r2 = it2?.Instance ? it2.Instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == rn) : null;
                            int marked2 = r2 ? r2.sharedMaterials.Count(m => { var kw = ClothLook.KeywordOf(m); return kw.isValid && m.IsKeywordEnabled(kw); }) : 0;
                            var p2 = it2 == null ? null : BakeCache.PrototypeOf(it2);
                            int ri2 = p2 == null ? -1 : p2.Bake.Renderers.FindIndex(q => q.Node >= 0 && q.Node < p2.Bake.Nodes.Count && p2.Bake.Nodes[q.Node].Name == rn && q.Mesh >= 0);
                            Check($"QB1{vt}: after a save and a load the item's record and mark are back (present: the item {(it2 != null ? "loaded" : "missing")})",
                                  it2 != null && marked2 > 0 && ri2 >= 0 && p2.Bake.Renderers[ri2].Look != null, $"marked {marked2}, record {(ri2 >= 0 && p2.Bake.Renderers[ri2].Look != null)}");
                        }
                        finally { h.Dispose(); }
                    }
                    // the second garment (the lead's 21:09 ruling): BR-Chan's bottom with a mesh hole r 0.2 at its front and two small holes, bake.make of clothes1, 2.5 units
                    foreach (bool panel in Variants)
                    {
                        string vt = Vt(panel);
                        var (h, br, key) = TearTarget(false, "clothes:bottom", BottomRenderer, panel);
                        try
                        {
                            if (Inst(h, br, key) == null) { Check("QB1" + vt + ": her bottom as cloth", false, "none"); continue; }
                            FrontLine(h, br, key, -0.2f, 0.3f, 3, out int front);
                            var holeAt = Here(h, br, key)[front];
                            var hole = Wait(h, h.Ops.UndressCut(br, "clothes:bottom", key.Renderer, "hole", at: holeAt, radius: 0.2f, o: ExecuteOptions.From(CommandSource.User)), "cloth.cut hole");
                            var inst = Inst(h, br, key);
                            var sp = inst.SourcePositions;
                            AddHoles(h, br, key, new[] { ((Vector3)sp[sp.Length / 3], 0.05f), ((Vector3)sp[2 * sp.Length / 3], 0.05f) });
                            h.Frames(2);
                            inst = Inst(h, br, key);
                            var row = LookRow(h, br, key);
                            if (!Check($"QB1{vt}: her bottom with a hole (present: operations {inst.TearOperations}, holes {row?.Holes.Count ?? 0}, mark {row?.Mark ?? "-"})",
                                       hole.ErrorCode == null && inst.TearOperations == 1 && row != null && row.Mark == ClothLook.MarkOn && row.Holes.Count == 2, hole.ErrorCode + " " + hole.Error)) continue;
                            var copyUv = Channel6(inst.Copy);
                            var values = row.Values.Uniforms(row.Holes.Count);
                            var mk = h.Ok(new { cmd = "bake.make", key = br, parts = new[] { "clothes1" }, hide = false, store = false, name = "qb1b" }, "bake.make of her bottom");
                            string item = (string)mk["items"]?[0];
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            var it = item == null ? null : h.Rt.FindItem(item);
                            var proto = it == null ? null : BakeCache.PrototypeOf(it);
                            if (!Check($"QB1{vt}: her bottom's item and its prototype", proto != null, Short(h.LastText))) continue;
                            var b = proto.Bake;
                            int ri = b.Renderers.FindIndex(q => q.Node >= 0 && q.Node < b.Nodes.Count && b.Nodes[q.Node].Name == inst.Smr.name && q.Mesh >= 0);
                            var rd = ri >= 0 ? b.Renderers[ri] : null;
                            bool recOk = rd?.Look != null && rd.Look.Values.Length == 12 && Enumerable.Range(0, 12).All(i => BitConverter.SingleToInt32Bits(rd.Look.Values[i]) == BitConverter.SingleToInt32Bits(values[i])) &&
                                         rd.Look.Holes.Count == row.Holes.Count;
                            var itemRenderer = it.Instance ? it.Instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == inst.Smr.name) : null;
                            var itemUv = itemRenderer ? Channel6(itemRenderer.sharedMesh) : null;
                            bool uvOk = itemUv != null && copyUv != null && itemUv.Length == copyUv.Length && Enumerable.Range(0, copyUv.Length).All(i => BitConverter.SingleToInt32Bits(itemUv[i]) == BitConverter.SingleToInt32Bits(copyUv[i]));
                            int marked = itemRenderer ? itemRenderer.sharedMaterials.Count(m => { var kw = ClothLook.KeywordOf(m); return kw.isValid && m.IsKeywordEnabled(kw); }) : 0;
                            Check($"QB1{vt}: her bottom's item carries the record ({(rd?.Look == null ? "absent" : rd.Look.Holes.Count + " holes")}), channel 6 equal to the copy's ({copyUv?.Length / 4 ?? 0} vertices) and the mark (present: {marked} marked)",
                                  recOk && uvOk && marked > 0, $"record {recOk}, channel 6 {(itemUv == null ? "absent" : uvOk ? "equal" : "differs")}, marked {marked}");
                            var (fwd, _) = Axes(h, br);
                            var all = h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).Concat(it.Instance.GetComponentsInChildren<Renderer>(true)).ToList();
                            Info($"QB1{vt}: her bottom's view looks at the hole's point {V(holeAt)} from the front (by depth: the garment's own back panel keeps a colour cut covered, QPR4)");
                            if (ClothLook.RecordOf(inst.Smr, out float[] rv, out List<Vector4> rh))
                                Qb1Views(h, vt, "her bottom", inst.Smr, itemRenderer, rv, rh, all, holeAt, fwd, new[] { 2.5f }, true, qb1Owned);
                            else Check($"QB1{vt}: her bottom's look record for the view (setup)", false, "none");
                        }
                        finally { h.Dispose(); }
                    }
                }
                finally { foreach (var o in qb1Owned) if (o) Object.DestroyImmediate(o); }
            });

            Group("QB1H", "QB1's threads-0 bar tried on a case not read before it counts (the lead's 23:4x ruling): HERO107's top, plain, the same operations (a «Tear» stroke, a hole r 0.2, two small holes) and view rule, at 2.5 units, by depth (the lead's 00:2x ruling)", () =>
            {
                if (!MarkDeclared) { Check("QB1H: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                var owned = new List<Object>();
                var (h, br, key) = TearTarget(true, "clothes:top", HeroTopRenderer, false);
                try
                {
                    if (Inst(h, br, key) == null) { Check("QB1H: HERO107's top as cloth", false, "none"); return; }
                    string err = TearAndHole(h, br, key, out Vector3 holeAt);
                    var inst = Inst(h, br, key);
                    var sp = inst.SourcePositions;
                    AddHoles(h, br, key, new[] { ((Vector3)sp[sp.Length / 3], 0.05f), ((Vector3)sp[2 * sp.Length / 3], 0.05f) });
                    h.Frames(2);
                    inst = Inst(h, br, key);
                    var row = LookRow(h, br, key);
                    if (!Check($"QB1H: HERO107's frayed top (present: operations {inst.TearOperations}, holes {row?.Holes.Count ?? 0}, mark {row?.Mark ?? "-"})",
                               err == null && row != null && row.Mark == ClothLook.MarkOn && row.Holes.Count == 2, err)) return;
                    var mk = h.Ok(new { cmd = "bake.make", key = br, parts = new[] { "clothes0" }, hide = false, store = false, name = "qb1h" }, "bake.make of his top");
                    string item = (string)mk["items"]?[0];
                    h.Rt.ApplyNow();
                    h.Frames(2);
                    var it = item == null ? null : h.Rt.FindItem(item);
                    var itemRenderer = it?.Instance ? it.Instance.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.name == inst.Smr.name) : null;
                    if (!Check("QB1H: an item with the top's renderer", itemRenderer != null, Short(h.LastText))) return;
                    var (fwd, _) = Axes(h, br);
                    var all = h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).Concat(it.Instance.GetComponentsInChildren<Renderer>(true)).ToList();
                    Info($"QB1H: the view looks at the hole's point {V(holeAt)} from the front (by depth, the lead's 00:2x ruling after the colour read 0 / 0 cut px here; the bottom's reason, QPR4: a closed garment drawn alone keeps a colour cut covered by its own back panel)");
                    if (ClothLook.RecordOf(inst.Smr, out float[] rv, out List<Vector4> rh)) Qb1Views(h, "", "HERO107's top", inst.Smr, itemRenderer, rv, rh, all, holeAt, fwd, new[] { 2.5f }, true, owned);
                    else Check("QB1H: the garment's look record for the view (setup)", false, "none");
                }
                finally
                {
                    h.Dispose();
                    foreach (var o in owned) if (o) Object.DestroyImmediate(o);
                }
            });

            Group("QL7L", "QL7's fixture listed first (the lead's 21:00 ruling; report only): per candidate garment its shell layers by the numbers 7.1 and 7.2 compute (7.1's inner faces, 7.2's flap classifier, blend shapes), the doubled copy, and the faces a camera 0.8 units in front of and behind its front point sees (nothing torn)", () =>
            {
                foreach (bool panel in Variants)
                    for (int gi = 0; gi < Ql7Garments.Length; gi++)
                    {
                        var g = Ql7Garments[gi];
                        string vt = Vt(panel);
                        var (h, k, key) = DmTarget(g.hero, g.trial, g.part, g.renderer, panel);
                        try
                        {
                            var inst = key.Renderer == null ? null : Inst(h, k, key);
                            if (!Check($"QL7L{vt} [{gi}] {g.name}: an instance (present)", inst != null, "none")) continue;
                            Info($"QL7L{vt} [{gi}] {g.name} ({key.Renderer}): {Ql7Listing(h, k, key)}");
                        }
                        finally { h?.Dispose(); }
                    }
            });

            Group("QL7", "a double-sided torn copy shows the look from behind: the inside view's cut count within 5 % of the outside view's (present: cut px > 0)", () =>
            {
                if (!MarkDeclared) { Check("QL7: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                // the lead's 21:00 ruling (a change of fixture after the 20:57 result): a single-layer garment with «Double-sided» on, chosen from QL7L's listing
                // (-ql7garment <index>; the default is the choice sent to the lead before the run)
                int gi = int.TryParse(Arg("-ql7garment"), out int ga) && ga >= 0 && ga < Ql7Garments.Length ? ga : Ql7Default;
                var g = Ql7Garments[gi];
                Info($"QL7: the fixture [{gi}] {g.name} ({g.part} {g.renderer ?? "(the part's)"})");
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, key) = DmTarget(g.hero, g.trial, g.part, g.renderer, panel);
                    try
                    {
                        if (key.Renderer == null || Inst(h, br, key) == null) { Check("QL7" + vt + ": " + g.name + " as cloth", false, "none"); continue; }
                        FrontLine(h, br, key, -0.2f, 0.3f, 3, out int front);
                        var x = Here(h, br, key);
                        var at = x[front];
                        var hole = Wait(h, h.Ops.UndressCut(br, key.Part, key.Renderer, "hole", at: at, radius: 0.2f, o: ExecuteOptions.From(CommandSource.User)), "cloth.cut hole");
                        TearValues(h, br, key, new { doubleSided = true });
                        h.Frames(2);
                        var inst = Inst(h, br, key);
                        var row = LookRow(h, br, key);
                        if (!Check($"QL7{vt}: a double-sided torn {g.name} with the look (present: doubled {inst?.Doubled}, mark {row?.Mark ?? "-"})", hole.ErrorCode == null && inst != null && inst.Doubled && row?.Mark == ClothLook.MarkOn, hole.ErrorCode)) continue;
                        var (fwd, _) = Axes(h, br);
                        var all = h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).ToList();
                        // the same distance on both sides of the hole's centre, looking at it: outside (in front) and inside (behind the panel, in the hidden body).
                        // The lead's 19:3x ruling (a change of method after the 19:29 result): a view through a garment is cut by DEPTH - a pixel is cut when, with
                        // the mark on, the garment's nearest surface lies farther than with it off by more than 0.02 units, or the garment no longer covers it; the
                        // control first shows which faces the camera sees with the mark off (the CPU's nearest triangle on a 4-px grid, the GPU's depth against it).
                        // the lead's 22:3x restatement (a method changed after the 22:20 result: two perspective views stand at different distances from the panel):
                        // two ORTHOGRAPHIC views on one axis, the surface normal through the front point, the same size, one outside looking in, one inside looking
                        // out; each judged by depth as before; the inside's mask mirrored in x against the outside's; two unmarked draws give 0 cut px from both sides (repeatability)
                        const float d = 0.8f, half = 0.35f;
                        var kept = KeptParticles(h, br, key);
                        var nrm = FrontNormal(inst, front, fwd);
                        DepthCut vOut, vIn, cOut, cIn;
                        using (var rig = new LookDepthRig())
                        {
                            rig.Cam.orthographic = true;
                            rig.Cam.orthographicSize = half;
                            vOut = DepthCutAt(rig, inst, kept, all, at + nrm * d, at);
                            vIn = DepthCutAt(rig, inst, kept, all, at - nrm * d, at);
                            cOut = DepthCutAt(rig, inst, kept, all, at + nrm * d, at, true);
                            cIn = DepthCutAt(rig, inst, kept, all, at - nrm * d, at, true);
                        }
                        Info($"QL7{vt}: orthographic views (half height {F(half, 2)}, {F(d, 2)} units on the normal {V(nrm)} through {V(at)}); the faces seen with the mark off: outside {vOut.Faces}; inside {vIn.Faces}");
                        Check($"QL7{vt}: control: the outside camera sees the garment's outer face and the inside camera its inner face (each at least half of its covered grid px; the GPU's depth on the CPU's nearest face within 0.01 on at least 80 % of them; present: inner-face px {vIn.Faces.Inner} > 0)",
                              vOut.Faces.OuterShare >= 0.5 && vIn.Faces.InnerShare >= 0.5 && vOut.Faces.AgreeShare >= 0.8 && vIn.Faces.AgreeShare >= 0.8 && vIn.Faces.Inner > 0,
                              $"outside {vOut.Faces}; inside {vIn.Faces}");
                        Info($"QL7{vt}: by depth: outside {vOut}; inside {vIn}; two unmarked draws: outside {cOut}; inside {cIn}");
                        int nOut = vOut.Cut, nIn = vIn.Cut;
                        Check($"QL7{vt}: by depth, the inside view's cut count is within 5 % of the outside view's (present: outside {nOut} > 0)", vOut.Recorded && vIn.Recorded && nOut > 0 && Math.Abs(nIn - nOut) <= nOut / 20, $"outside {vOut}; inside {vIn}");
                        var mir = new bool[vIn.Mask.Length];
                        for (int y = 0; y < LookH; y++) for (int xx = 0; xx < LookW; xx++) mir[y * LookW + xx] = vIn.Mask[y * LookW + (LookW - 1 - xx)];
                        var loc = LocateDiff(vOut.Mask, mir, LookW, LookH);
                        int beyond = loc.Diff - loc.Near;
                        Info($"QL7{vt}: the inside's cut mask mirrored in x against the outside's: {loc}");
                        Check($"QL7{vt}: the two sides cut the same place: the mirrored masks differ on {beyond} px beyond 1 px of the outside cut's boundary (at most 5 % of {nOut} = {nOut / 20}) (present: outside {nOut} > 0)",
                              nOut > 0 && loc.Diff >= 0 && beyond <= nOut / 20, $"{loc}");
                        Check($"QL7{vt}: negative control (repeatability): two unmarked draws give 0 cut px from both sides (outside {cOut.Cut}, inside {cIn.Cut})", cOut.Recorded && cIn.Recorded && cOut.Cut == 0 && cIn.Cut == 0, $"outside {cOut}; inside {cIn}");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("QN14", "report only (the lead's 21:00 request): what a hole shows on a two-layer shell garment (BR-Chan's top): of the hole's px, the share showing skin, the garment's own inner layer, or something else; a mesh hole r 0.2, a small hole r 0.1, a «Tear» stroke across the front; plain and panel; numbers only", () =>
            {
                if (!MarkDeclared) { Check("QN14: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                var table = new List<string>();
                foreach (bool panel in Variants)
                    foreach (string kind in new[] { "a mesh hole r 0.2", "a small hole r 0.1", "a «Tear» stroke" })
                    {
                        string vt = Vt(panel);
                        var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                        try
                        {
                            var inst = Inst(h, br, key);
                            if (inst == null) { Check($"QN14{vt} {kind}: the top as cloth", false, "none"); continue; }
                            FrontLine(h, br, key, -0.2f, 0.3f, 3, out int front);
                            var x = Here(h, br, key);
                            var at = x[front];
                            var (fwd, right) = Axes(h, br);
                            HideAccessories(h, br);
                            var user = ExecuteOptions.From(CommandSource.User);
                            var row = Qn14Measure(h, br, key, at, fwd, () =>
                            {
                                if (kind.StartsWith("a mesh hole", StringComparison.Ordinal))
                                {
                                    var run = Wait(h, h.Ops.UndressCut(br, key.Part, key.Renderer, "hole", at: at, radius: 0.2f, o: user), "cloth.cut hole");
                                    return run.ErrorCode == null ? null : run.ErrorCode + " " + run.Error;
                                }
                                if (kind.StartsWith("a small hole", StringComparison.Ordinal))
                                {
                                    var r = h.Ops.UndressHoles(br, key.Part, key.Renderer, new[] { new UndressHoleAdd { At = at, Radius = 0.1f } }, null, false, user);
                                    return r.Ok ? null : r.Code + " " + r.Message;
                                }
                                var kept = KeptParticles(h, br, key);
                                var stroke = SurfaceLine(x, kept, at - right * 0.3f, at + right * 0.3f, 6);
                                return RunErr(h, h.Ops.UndressTear(br, key.Part, key.Renderer, stroke, null, user), "tear");
                            });
                            string text = $"QN14{(panel ? " [panel]" : " [plain]")} {kind}: {row}";
                            table.Add(text);
                            Info(text);
                            Check($"QN14{vt} {kind}: the operation made its hole (present: hole px {row.Hole} > 0)", row.Error == null && row.Hole > 0, row.Error ?? "no hole px");
                        }
                        finally { h.Dispose(); }
                    }
                Info("QN14 table (report only): " + string.Join(" || ", table));
            });
        }
    }

    // ------------------------------------------------------------ QB1 (the lead's 21:09 form), QL7's candidates, QN14

    /// <summary>(QB1) The look's uniforms on a renderer's marked materials from a record, the threads' share replaced when given (the bake's own path, ApplyRecord).</summary>
    static void Qb1Uniforms(Renderer r, float[] values, List<Vector4> holes, float? threads, List<Object> owned)
    {
        var v = (float[])values.Clone();
        if (threads.HasValue) v[2] = threads.Value;
        ClothLook.ApplyRecord(r.sharedMaterials, v, holes, owned);
    }

    /// <summary>(QB1's bottom, the lead's ruling after QPR4) A view's cut set by depth of a renderer drawn alone: covered with the mark off, and with it on lost
    /// or moved back by more than 0.02 (DepthCutAt's rule without the face control, so an item's renderer reads the same way).</summary>
    static bool[] DepthCutMask(LookDepthRig rig, Renderer r, IEnumerable<Renderer> hide, Vector3 from, Vector3 at, out int cut)
    {
        var off = hide.Where(x => x && x != r && !x.forceRenderingOff).ToList();
        foreach (var x in off) x.forceRenderingOff = true;
        bool rOff = r.forceRenderingOff;
        try
        {
            rig.Aim(from, at);
            r.forceRenderingOff = true;
            var refRaw = rig.Render(out _);
            r.forceRenderingOff = false;
            SwitchMark(r, false);
            var rawOff = rig.Render(out _);
            SwitchMark(r, true);
            var rawOn = rig.Render(out _);
            var m = new bool[rawOff.Length];
            cut = 0;
            for (int i = 0; i < rawOff.Length; i++)
            {
                bool cOff = rawOff[i] != refRaw[i], cOn = rawOn[i] != refRaw[i];
                if (cOff && (!cOn || rig.Eye(rawOn[i]) - rig.Eye(rawOff[i]) > 0.02f)) { m[i] = true; cut++; }
            }
            return m;
        }
        finally
        {
            SwitchMark(r, true);
            r.forceRenderingOff = rOff;
            foreach (var x in off) if (x) x.forceRenderingOff = false;
        }
    }

    /// <summary>(QB1) The garment's and the item's cut sets from one camera, by colour (CutSetAt) or by depth, and where they differ.</summary>
    static (int g, int i, DiffLocation loc) Qb1Pair(Host h, LookDepthRig rig, Renderer garment, Renderer item, List<Renderer> all, Vector3 from, Vector3 at, bool depth)
    {
        if (depth)
        {
            var a = DepthCutMask(rig, garment, all, from, at, out int ga);
            var b = DepthCutMask(rig, item, all, from, at, out int ib);
            return (ga, ib, LocateDiff(a, b, LookW, LookH));
        }
        var s1 = CutSetAt(h, garment, all, from, at);
        var s2 = CutSetAt(h, item, all, from, at);
        return (s1.Cut, s2.Cut, LocateDiff(s1.Mask, s2.Mask, LookW, LookH));
    }

    /// <summary>
    /// QB1's views of one garment (the lead's final form after QPR5): with the threads' share at 0 on both (ApplyRecord) the item's cut set equals the garment's,
    /// 0 px, at each distance (present: cut px &gt; 0 on both); then the record as it is (the threads on): the differing px and their share printed (QN16, no bar).
    /// </summary>
    static void Qb1Views(Host h, string vt, string what, Renderer garment, Renderer item, float[] values, List<Vector4> holes, List<Renderer> all, Vector3 at, Vector3 fwd, float[] dists, bool depth, List<Object> owned)
    {
        using (var rig = depth ? new LookDepthRig() : null)
        {
            string how = depth ? " by depth" : "";
            Qb1Uniforms(garment, values, holes, 0f, owned);
            Qb1Uniforms(item, values, holes, 0f, owned);
            foreach (float d in dists)
            {
                var (g, i, loc) = Qb1Pair(h, rig, garment, item, all, at + fwd * d, at, depth);
                Check($"QB1{vt}: {what} at {F(d, 2)} units{how}, the threads' share at 0: at most 2 px differ, each within 1 px of the garment's cut boundary ({loc.Diff} differ, {loc.Near} within 1 px) (present: cut px {g} / {i} > 0)",
                      g > 0 && i > 0 && loc.Diff >= 0 && loc.Diff <= 2 && loc.Near == loc.Diff, loc.ToString());
            }
            Qb1Uniforms(garment, values, holes, null, owned);
            Qb1Uniforms(item, values, holes, null, owned);
            foreach (float d in dists)
            {
                var (g, i, loc) = Qb1Pair(h, rig, garment, item, all, at + fwd * d, at, depth);
                Info($"QB1{vt}: {what} at {F(d, 2)} units{how}, the threads on (QN16, printed, no bar): {loc.Diff} px differ, {F(100.0 * loc.Diff / Math.Max(1, g), 2)} % of the garment's cut set ({g} / {i} px); {loc}");
            }
        }
    }

    /// <summary>QL7's candidate garments (the lead's 21:00 ruling: a single-layer garment with «Double-sided» on, listed first by QL7L).</summary>
    static readonly (string name, bool hero, bool trial, string part, string renderer)[] Ql7Garments =
    {
        ("BR-Chan's top", false, false, "clothes:top", TopRenderer),
        ("BR-Chan's lower top", false, false, "clothes:top", "o_top_h2main_2_b_a"),
        ("BR-Chan's bottom", false, false, "clothes:bottom", BottomRenderer),
        ("HERO107's top", true, false, "clothes:top", HeroTopRenderer),
        ("HERO107's bottom", true, false, "clothes:bottom", "o_bot_01_cm"),
        ("the trial jacket", false, true, "clothes:top", null),
        ("the trial skirt", false, true, "clothes:bottom", null),
    };

    /// <summary>(QL7) The garment's surface normal at a particle: its front render vertices' baked normals in world, averaged, turned to <paramref name="fwd"/>'s side.</summary>
    static Vector3 FrontNormal(ClothInstance inst, int particle, Vector3 fwd)
    {
        var m = new Mesh();
        try
        {
            inst.Smr.BakeMesh(m, true);
            var nr = m.normals;
            var rp = inst.Sim.Graph.RenderToParticle;
            var rot = inst.Smr.transform.rotation;
            var s = Vector3.zero;
            for (int v = 0; v < rp.Length && v < nr.Length; v++) if (rp[v] == particle) s += rot * nr[v];
            if (s.sqrMagnitude < 1e-12f) return fwd;
            s.Normalize();
            return Vector3.Dot(s, fwd) < 0f ? -s : s;
        }
        finally { Object.DestroyImmediate(m); }
    }

    /// <summary>QL7's fixture when -ql7garment is not given: the choice sent to the lead after QL7L's listing (an index of <see cref="Ql7Garments"/>).</summary>
    const int Ql7Default = 4;

    /// <summary>QL7L's numbers of one garment: triangles, 7.1's inner faces (repeated triangles), islands, blend shapes, the removed triangles now, 7.2's flap
    /// classifier (report only, not applied), the doubled copy (the value set), and the faces seen from 0.8 units in front of and behind its front point.</summary>
    static string Ql7Listing(Host h, string k, ClothGarmentKey key)
    {
        var inst = Inst(h, k, key);
        var g = inst.Sim.Graph;
        int tris = inst.SourceIndices.Length / 3;
        int removedNow = inst.Removed?.Count(r => r) ?? 0;
        int blend = inst.Source ? inst.Source.blendShapeCount : -1;
        var fr = h.Part.Flaps(k, key);
        h.Until(() => fr.Done, 60);
        var fl = fr.Flaps;
        string flaps = fr.ErrorCode != null ? fr.ErrorCode + " " + fr.Error
            : $"{fl?.RemovedCount ?? -1} of {fl?.Triangles ?? -1} triangles classified as inner flaps (share {F(fl?.Share ?? -1f, 3)}{(fl?.TooMany == true ? ", too many: none would go" : "")})";
        int v0 = inst.Copy ? inst.Copy.vertexCount : -1;
        TearValues(h, k, key, new { doubleSided = true });
        h.Frames(2);
        inst = Inst(h, k, key);
        int v1 = inst?.Copy ? inst.Copy.vertexCount : -1;
        string faces = "-";
        if (inst != null)
        {
            FrontLine(h, k, key, -0.2f, 0.3f, 3, out int front);
            var x = Here(h, k, key);
            var at = x[front];
            var (fwd, _) = Axes(h, k);
            var kept = KeptParticles(h, k, key);
            using (var rig = new LookDepthRig())
            {
                rig.Aim(at + fwd * 0.8f, at);
                var fo = NearestFaces(rig.Cam, inst, kept, 4, null);
                rig.Aim(at - fwd * 0.8f, at);
                var fi = NearestFaces(rig.Cam, inst, kept, 4, null);
                faces = $"from 0.8 units in front of its front point {V(at)}: {fo}; from 0.8 units behind it: {fi} (inner-face share inside {F(fi.InnerShare, 3)})";
            }
        }
        return $"source triangles {tris}, 7.1's inner faces (repeated triangles) {g.DroppedInner}, islands {g.IslandCount}, particles {g.ParticleCount}, blend shapes {blend}; removed now {removedNow}; " +
               $"7.2's flap classifier: {flaps}; «Double-sided»: doubled {inst?.Doubled}, copy vertices {v0} -> {v1}; {faces}";
    }

    /// <summary>QN14's numbers of one case.</summary>
    sealed class Qn14Row
    {
        public string Error;
        public int Hole, Skin, Inner, InnerNear, InnerFar, Other, Nothing;
        public readonly Dictionary<string, int> ByRenderer = new Dictionary<string, int>(StringComparer.Ordinal);
        public int MinX = int.MaxValue, MinY = int.MaxValue, MaxX = -1, MaxY = -1;
        static string P(int n, int of) => of > 0 ? F(100.0 * n / of, 1) + " %" : "-";
        public override string ToString()
        {
            if (Error != null) return "the operation failed: " + Error;
            var top = ByRenderer.OrderByDescending(kv => kv.Value).Take(3).Select(kv => $"{kv.Key} {kv.Value}");
            return $"hole px {Hole}{(MaxX >= 0 ? $" (box x {MinX}-{MaxX}, y {MinY}-{MaxY})" : "")}: skin {Skin} ({P(Skin, Hole)}), the garment's own inner layer {Inner} ({P(Inner, Hole)}; within 0.15 behind its outer face {InnerNear}, " +
                   $"its far side {InnerFar}), other {Other} ({P(Other, Hole)}: nothing {Nothing}{(ByRenderer.Count > 0 ? ", by renderer: " + string.Join(", ", top) : "")})";
        }
    }

    /// <summary>
    /// QN14 (the lead's 21:09 approval): a camera 2.5 units in front of <paramref name="at"/>; the garment alone by depth before and after <paramref name="op"/>; hole px =
    /// px where the garment's own depth moved back by more than 0.02 or vanished; each hole px classified by the whole character's depth after the op: equal to the
    /// garment's own depth (its inner layer, or its far side when more than 0.15 behind its outer face before), equal to the body's (skin; the mosaic is drawn
    /// over the body, so it counts as skin), otherwise other (another renderer of the character by name, or nothing). Numbers only.
    /// </summary>
    static Qn14Row Qn14Measure(Host h, string br, ClothGarmentKey key, Vector3 at, Vector3 fwd, Func<string> op)
    {
        var row = new Qn14Row();
        var root = h.Rt.FindChara(br).Root;
        List<Renderer> Shown() => root.GetComponentsInChildren<Renderer>(false).Where(r => r && r.enabled && !r.forceRenderingOff).ToList();
        var garment = Inst(h, br, key).Smr;
        using (var rig = new LookDepthRig())
        {
            rig.Aim(at + fwd * 2.5f, at);
            var shownA = Shown();
            var bg = DepthWith(rig, shownA, null, true);
            var gA = DepthWith(rig, shownA, garment, false);
            row.Error = op();
            if (row.Error != null) return row;
            h.Rt.ApplyNow();
            h.Until(() => !(h.Part.LookNow(br)?.RevealPending ?? false), 5);
            h.Rt.ApplyNow();
            h.Frames(3);
            HideAccessories(h, br);
            garment = Inst(h, br, key)?.Smr ?? garment;
            var shown = Shown();
            var body = shown.FirstOrDefault(r => r.name == "o_body_cf");
            var gB = DepthWith(rig, shown, garment, false);
            var all = DepthWith(rig, shown, null, false);
            var bd = body ? DepthWith(rig, shown, body, false) : null;
            var others = new List<int>();
            for (int i = 0; i < bg.Length; i++)
            {
                bool covA = gA[i] != bg[i], covB = gB[i] != bg[i];
                if (!covA) continue;
                float eA = rig.Eye(gA[i]);
                if (covB && rig.Eye(gB[i]) - eA <= 0.02f) continue;
                row.Hole++;
                int x = i % LookW, y = i / LookW;
                row.MinX = Math.Min(row.MinX, x); row.MaxX = Math.Max(row.MaxX, x); row.MinY = Math.Min(row.MinY, y); row.MaxY = Math.Max(row.MaxY, y);
                if (all[i] == bg[i]) { row.Other++; row.Nothing++; continue; }
                float e = rig.Eye(all[i]);
                if (covB && Math.Abs(rig.Eye(gB[i]) - e) <= 0.002f) { row.Inner++; if (e - eA <= 0.15f) row.InnerNear++; else row.InnerFar++; continue; }
                if (bd != null && bd[i] != bg[i] && Math.Abs(rig.Eye(bd[i]) - e) <= 0.002f) { row.Skin++; continue; }
                row.Other++;
                others.Add(i);
            }
            // "other" by renderer: each other shown renderer alone, the first whose depth equals the whole character's at the px
            if (others.Count > 0)
            {
                var left = new HashSet<int>(others);
                foreach (var r in shown)
                {
                    if (left.Count == 0) break;
                    if (r == garment || r == body) continue;
                    var d = DepthWith(rig, shown, r, false);
                    int n = 0;
                    foreach (int i in left.ToList())
                        if (d[i] != bg[i] && Math.Abs(rig.Eye(d[i]) - rig.Eye(all[i])) <= 0.002f) { n++; left.Remove(i); }
                    if (n > 0) row.ByRenderer[r.name] = n;
                }
                if (left.Count > 0) row.ByRenderer["(not matched)"] = left.Count;
            }
        }
        return row;
    }

    /// <summary>The raw depth with only <paramref name="only"/> of <paramref name="shown"/> drawn (null: all of them; <paramref name="none"/>: none of them).</summary>
    static float[] DepthWith(LookDepthRig rig, List<Renderer> shown, Renderer only, bool none)
    {
        var off = shown.Where(r => r && !r.forceRenderingOff && (none || (only != null && r != only))).ToList();
        foreach (var r in off) r.forceRenderingOff = true;
        try { return rig.Render(out _); }
        finally { foreach (var r in off) if (r) r.forceRenderingOff = false; }
    }

    /// <summary>A view's cut set: the pixels the renderer covers with its mark off and not with it on; the two covers printed with it.</summary>
    sealed class CutView
    {
        public bool[] Mask;
        public int CoverOff, CoverOn, Cut;
        public override string ToString() => $"cover off {CoverOff} px, cover on {CoverOn} px, cut {Cut} px";
    }

    /// <summary>
    /// The cut set of a renderer drawn alone (every other renderer of <paramref name="hide"/> off) from a camera at <paramref name="from"/> looking at
    /// <paramref name="at"/>: per state of the mark (off, then on) a shot with the renderer and its reference with the renderer hidden, a pixel covered when it
    /// differs from that state's reference; cut = covered with the mark off and not with it on (the lead's 18:5x method: the reference per state).
    /// </summary>
    static CutView CutSetAt(Host h, Renderer r, IEnumerable<Renderer> hide, Vector3 from, Vector3 at)
    {
        var off = hide.Where(x => x && x != r && !x.forceRenderingOff).ToList();
        foreach (var x in off) x.forceRenderingOff = true;
        bool rOff = r.forceRenderingOff;
        try
        {
            var cam = LookCam(h, from, at, 30f);
            SwitchMark(r, false);
            r.forceRenderingOff = false;
            var plain = LookShot(h, cam);
            r.forceRenderingOff = true;
            var refOff = LookShot(h, cam);
            SwitchMark(r, true);
            r.forceRenderingOff = false;
            var marked = LookShot(h, cam);
            r.forceRenderingOff = true;
            var refOn = LookShot(h, cam);
            var coverOff = DiffMask(plain, refOff);
            var coverOn = DiffMask(marked, refOn);
            var v = new CutView { Mask = new bool[coverOff.Length] };
            for (int i = 0; i < coverOff.Length; i++)
            {
                if (coverOff[i]) v.CoverOff++;
                if (coverOn[i]) v.CoverOn++;
                if (coverOff[i] && !coverOn[i]) { v.Mask[i] = true; v.Cut++; }
            }
            return v;
        }
        finally
        {
            SwitchMark(r, true);
            r.forceRenderingOff = rOff;
            foreach (var x in off) if (x) x.forceRenderingOff = false;
        }
    }

    /// <summary>The size of the views in memory (LookShot's and the depth rig's).</summary>
    const int LookW = 1280, LookH = 720;

    /// <summary>(QB1, the lead's 19:3x reading) Where the pixels that differ between two cut sets lie against the first set's boundary.</summary>
    sealed class DiffLocation
    {
        public int Diff, Near, InFirst, InSecond, Boundary;
        /// <summary>The farther ones by their distance (8-neighbour steps) from the boundary band: 1, 2-4, 5-9, 10-31, more.</summary>
        public readonly int[] Far = new int[5];
        public int MinX = int.MaxValue, MinY = int.MaxValue, MaxX = -1, MaxY = -1;
        public override string ToString() =>
            $"{Diff} px differ ({InFirst} cut only on the garment, {InSecond} only on the item); {Near} lie within 1 px of the boundary of the garment's cut set (its band holds {Boundary} px); " +
            $"farther from the band: {Far[0]} at 1 px, {Far[1]} at 2-4, {Far[2]} at 5-9, {Far[3]} at 10-31, {Far[4]} beyond" + (MaxX >= 0 ? $" (their box x {MinX}-{MaxX}, y {MinY}-{MaxY} of {LookW} x {LookH})" : "");
    }

    /// <summary>The pixels where <paramref name="a"/> and <paramref name="b"/> differ, located against a's boundary band (a pixel whose 3 x 3 neighbourhood holds both values of a).</summary>
    static DiffLocation LocateDiff(bool[] a, bool[] b, int w, int h)
    {
        var L = new DiffLocation();
        if (a == null || b == null || a.Length != w * h || b.Length != a.Length) { L.Diff = -1; return L; }
        var band = new bool[a.Length];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool v = a[y * w + x], mixed = false;
                for (int dy = -1; dy <= 1 && !mixed; dy++)
                    for (int dx = -1; dx <= 1 && !mixed; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx >= 0 && yy >= 0 && xx < w && yy < h && a[yy * w + xx] != v) mixed = true;
                    }
                if (mixed) { band[y * w + x] = true; L.Boundary++; }
            }
        var far = new List<int>();
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == b[i]) continue;
            L.Diff++;
            if (a[i]) L.InFirst++; else L.InSecond++;
            if (band[i]) L.Near++; else far.Add(i);
        }
        if (far.Count == 0) return L;
        var dist = new int[a.Length];
        var q = new Queue<int>();
        for (int i = 0; i < dist.Length; i++) { dist[i] = band[i] ? 0 : int.MaxValue; if (band[i]) q.Enqueue(i); }
        while (q.Count > 0)
        {
            int i = q.Dequeue(), x0 = i % w, y0 = i / w, nd = dist[i] + 1;
            if (nd > 32) continue;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int xx = x0 + dx, yy = y0 + dy;
                    if (xx < 0 || yy < 0 || xx >= w || yy >= h) continue;
                    int j = yy * w + xx;
                    if (dist[j] > nd) { dist[j] = nd; q.Enqueue(j); }
                }
        }
        foreach (int i in far)
        {
            int dd = dist[i];
            L.Far[dd <= 1 ? 0 : dd <= 4 ? 1 : dd <= 9 ? 2 : dd <= 31 ? 3 : 4]++;
            int x = i % w, y = i / w;
            L.MinX = Math.Min(L.MinX, x); L.MaxX = Math.Max(L.MaxX, x); L.MinY = Math.Min(L.MinY, y); L.MaxY = Math.Max(L.MaxY, y);
        }
        return L;
    }

    /// <summary>Copies the camera's depth texture into a float target (G's bench's way, QL4) for the depth rig's camera only.</summary>
    sealed class LookDepthPass : ScriptableRenderPass
    {
        public RTHandle Target;
        public bool Recorded;
        CopyDepthPass copyDepth;
        public LookDepthPass() { renderPassEvent = RenderPassEvent.AfterRenderingTransparents; }
        public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
        {
            var res = frame.Get<UniversalResourceData>();
            if (copyDepth == null) copyDepth = new CopyDepthPass(RenderPassEvent.AfterRenderingTransparents, Shader.Find("Hidden/Universal Render Pipeline/CopyDepth"));
            if (!res.cameraDepthTexture.IsValid()) return;
            copyDepth.Render(rg, frame, rg.ImportTexture(Target), res.cameraDepthTexture, false, "TearLook view depth copy");
            Recorded = true;
        }
        /// <summary>Frees the copy pass's material.</summary>
        public void Dispose() { copyDepth?.Dispose(); copyDepth = null; }
    }

    /// <summary>A camera of its own (1280 x 720, fov 30, near 0.02, no post, no anti-aliasing, the depth texture on) whose depth is read back per pixel.</summary>
    sealed class LookDepthRig : IDisposable
    {
        readonly GameObject go;
        public readonly Camera Cam;
        readonly RenderTexture color, copy;
        readonly RTHandle hCopy;
        readonly LookDepthPass pass;

        public LookDepthRig()
        {
            go = new GameObject("tearlook.depth.camera");
            Cam = go.AddComponent<Camera>();
            Cam.enabled = false; Cam.nearClipPlane = 0.02f; Cam.farClipPlane = 200f; Cam.fieldOfView = 30f; Cam.aspect = (float)LookW / LookH;
            Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = Color.clear; Cam.allowMSAA = false; Cam.allowHDR = false;
            var cd = Cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = false; cd.antialiasing = AntialiasingMode.None; cd.renderShadows = false; cd.requiresDepthOption = CameraOverrideOption.On;
            color = new RenderTexture(new RenderTextureDescriptor(LookW, LookH, GraphicsFormat.R8G8B8A8_UNorm, GraphicsFormat.D32_SFloat_S8_UInt));
            color.Create();
            copy = new RenderTexture(new RenderTextureDescriptor(LookW, LookH, GraphicsFormat.R32_SFloat, GraphicsFormat.None));
            copy.Create();
            hCopy = RTHandles.Alloc(copy);
            Cam.targetTexture = color;
            pass = new LookDepthPass { Target = hCopy };
            RenderPipelineManager.beginCameraRendering += Begin;
        }

        void Begin(ScriptableRenderContext ctx, Camera c)
        {
            if (c == Cam) c.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }

        public void Aim(Vector3 from, Vector3 at)
        {
            Cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
            Cam.aspect = (float)LookW / LookH;
        }

        /// <summary>The raw depth of every pixel (rows as ReadPixels stores them); <paramref name="recorded"/> false when the copy did not run.</summary>
        public float[] Render(out bool recorded)
        {
            var turned = new List<SkinnedMeshRenderer>();
            foreach (var s in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (s && !s.forceMatrixRecalculationPerRender) { s.forceMatrixRecalculationPerRender = true; turned.Add(s); }
            try { pass.Recorded = false; Cam.Render(); Cam.Render(); recorded = pass.Recorded; }
            finally { foreach (var s in turned) if (s) s.forceMatrixRecalculationPerRender = false; }
            var prev = RenderTexture.active;
            RenderTexture.active = copy;
            var t = new Texture2D(LookW, LookH, TextureFormat.RGBAFloat, false, true);
            try
            {
                t.ReadPixels(new Rect(0, 0, LookW, LookH), 0, 0);
                t.Apply();
                var px = t.GetPixels();
                var o = new float[px.Length];
                for (int i = 0; i < px.Length; i++) o[i] = px[i].r;
                return o;
            }
            finally { RenderTexture.active = prev; Object.DestroyImmediate(t); }
        }

        /// <summary>The eye depth (units along the view axis) of a raw depth value.</summary>
        public float Eye(float raw)
        {
            double n = Cam.nearClipPlane, f = Cam.farClipPlane, dr = SystemInfo.usesReversedZBuffer ? raw : 1.0 - raw;
            if (Cam.orthographic) return (float)(n + (1.0 - dr) * (f - n));   // linear depth (the QL7 restatement's orthographic views)
            return (float)(n * f / (dr * (f - n) + n));
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            pass?.Dispose();
            if (Cam) Cam.targetTexture = null;
            hCopy?.Release();
            if (color) Object.DestroyImmediate(color);
            if (copy) Object.DestroyImmediate(copy);
            if (go) Object.DestroyImmediate(go);
        }
    }

    /// <summary>(QL7's control) The faces a camera sees with the mark off: per grid px the CPU's nearest triangle of the renderer as drawn now, by half and side.</summary>
    sealed class FaceCount
    {
        public int Samples, Covered, Outer, Inner, Stray, Other, Compared, Agree, BackFront, FrontBack;
        public bool Flip;
        public double OuterShare => Covered == 0 ? 0 : (double)Outer / Covered;
        public double InnerShare => Covered == 0 ? 0 : (double)Inner / Covered;
        public double AgreeShare => Compared == 0 ? 0 : (double)Agree / Compared;
        public override string ToString() =>
            $"{Covered} of {Samples} grid px covered: outer face {Outer} (the front half seen from its front), inner face {Inner} (the back half from its front {BackFront}, " +
            $"the front half from its back {FrontBack}), inner-flap triangles {Stray}, other {Other}; the GPU's depth (mark off) on the CPU's nearest face within 0.01 on {Agree} of {Compared}" +
            (Flip ? " (the copy's rows flipped)" : "");
    }

    /// <summary>A view's cut set by depth (the lead's 19:3x ruling for QL7): covered = the renderer's depth differs from the reference with it hidden.</summary>
    sealed class DepthCut
    {
        public int CoverOff, CoverOn, Moved, Lost, Nearer, Cut;
        public bool Recorded;
        /// <summary>The cut px (the lead's 22:3x QL7 restatement compares the two sides' masks).</summary>
        public bool[] Mask;
        public FaceCount Faces;
        public override string ToString() =>
            $"cover off {CoverOff} px, cover on {CoverOn} px, depth moved {Moved} px, cover lost {Lost} px, cut {Cut} px (nearer with the mark on {Nearer})" + (Recorded ? "" : "; THE DEPTH COPY DID NOT RUN");
    }

    static bool RayTri(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
    {
        t = 0f;
        var e1 = b - a; var e2 = c - a;
        var p = Vector3.Cross(d, e2);
        float det = Vector3.Dot(e1, p);
        if (Math.Abs(det) < 1e-14f) return false;
        float inv = 1f / det;
        var s = o - a;
        float u = Vector3.Dot(s, p) * inv;
        if (u < 0f || u > 1f) return false;
        var q = Vector3.Cross(s, e1);
        float v = Vector3.Dot(d, q) * inv;
        if (v < 0f || u + v > 1f) return false;
        t = Vector3.Dot(e2, q) * inv;
        return t > 0f;
    }

    /// <summary>
    /// The renderer's view by depth from <paramref name="from"/> towards <paramref name="at"/>, every other renderer of <paramref name="hide"/> off: a reference with the
    /// renderer hidden, then the mark off and on; the faces seen with the mark off (the control) on a 4-px grid.
    /// </summary>
    static DepthCut DepthCutAt(LookDepthRig rig, ClothInstance inst, bool[] kept, IEnumerable<Renderer> hide, Vector3 from, Vector3 at, bool markOff = false)
    {
        var r = inst.Smr;
        var off = hide.Where(x => x && x != r && !x.forceRenderingOff).ToList();
        foreach (var x in off) x.forceRenderingOff = true;
        bool rOff = r.forceRenderingOff;
        try
        {
            rig.Aim(from, at);
            r.forceRenderingOff = true;
            var refRaw = rig.Render(out bool rec0);
            r.forceRenderingOff = false;
            SwitchMark(r, false);
            var rawOff = rig.Render(out bool rec1);
            SwitchMark(r, !markOff);   // markOff: the mark off in both shots (QL7's repeatability control: no cut)
            var rawOn = rig.Render(out bool rec2);
            var v = new DepthCut { Recorded = rec0 && rec1 && rec2, Mask = new bool[rawOff.Length] };
            var eyeOff = new float[rawOff.Length];
            for (int i = 0; i < rawOff.Length; i++)
            {
                bool cOff = rawOff[i] != refRaw[i], cOn = rawOn[i] != refRaw[i];
                float eOff = cOff ? rig.Eye(rawOff[i]) : float.PositiveInfinity, eOn = cOn ? rig.Eye(rawOn[i]) : float.PositiveInfinity;
                eyeOff[i] = eOff;
                if (cOff) v.CoverOff++;
                if (cOn) v.CoverOn++;
                if (cOff && !cOn) { v.Lost++; v.Cut++; v.Mask[i] = true; }
                else if (cOff && cOn)
                {
                    if (eOn - eOff > 0.02f) { v.Moved++; v.Cut++; v.Mask[i] = true; }
                    else if (eOff - eOn > 0.02f) v.Nearer++;
                }
            }
            v.Faces = NearestFaces(rig.Cam, inst, kept, 4, eyeOff);
            return v;
        }
        finally
        {
            SwitchMark(r, true);
            r.forceRenderingOff = rOff;
            foreach (var x in off) if (x) x.forceRenderingOff = false;
        }
    }

    /// <summary>
    /// The CPU's nearest triangle of the instance's renderer as drawn now (BakeMesh) at the centre of every <paramref name="step"/>-th pixel: the front half (the copy's
    /// first half) or the back half (a double-sided copy's appended half, reversed), seen from its front or its back, or a triangle of the inner flaps (a stray
    /// particle); compared with the GPU's eye depth <paramref name="gpuEye"/> (direct or flipped rows, whichever agrees more).
    /// </summary>
    static FaceCount NearestFaces(Camera cam, ClothInstance inst, bool[] kept, int step, float[] gpuEye)
    {
        var fc = new FaceCount();
        int gw = LookW / step, gh = LookH / step;
        var eye = new float[gw * gh];
        var cls = new byte[gw * gh];
        var rays = new Ray[gw * gh];
        for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                int px = x * step + step / 2, py = y * step + step / 2;
                rays[y * gw + x] = cam.ViewportPointToRay(new Vector3((px + 0.5f) / LookW, (py + 0.5f) / LookH, 0f));
                eye[y * gw + x] = float.PositiveInfinity;
            }
        var smr = inst.Smr;
        var baked = new Mesh();
        try
        {
            smr.BakeMesh(baked, true);
            var lv = baked.vertices;
            var tris = baked.triangles;
            var toWorld = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var wv = new Vector3[lv.Length];
            var vp = new Vector3[lv.Length];
            for (int i = 0; i < lv.Length; i++) { wv[i] = toWorld.MultiplyPoint3x4(lv[i]); vp[i] = cam.WorldToViewportPoint(wv[i]); }
            int m = inst.Doubled ? lv.Length / 2 : lv.Length;
            var rp = inst.Sim.Graph.RenderToParticle;
            var co = cam.transform.position; var cf = cam.transform.forward;
            float near = cam.nearClipPlane;
            bool Stray(int v) { if (v >= m) v -= m; return v < rp.Length && rp[v] >= 0 && rp[v] < kept.Length && !kept[rp[v]]; }
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                int x0 = 0, x1 = gw - 1, y0 = 0, y1 = gh - 1;
                if (vp[a].z <= near && vp[b].z <= near && vp[c].z <= near) continue;
                if (vp[a].z > near && vp[b].z > near && vp[c].z > near)
                {
                    float minx = Math.Min(vp[a].x, Math.Min(vp[b].x, vp[c].x)), maxx = Math.Max(vp[a].x, Math.Max(vp[b].x, vp[c].x));
                    float miny = Math.Min(vp[a].y, Math.Min(vp[b].y, vp[c].y)), maxy = Math.Max(vp[a].y, Math.Max(vp[b].y, vp[c].y));
                    x0 = Math.Max(0, (int)Math.Floor(minx * LookW / step) - 1); x1 = Math.Min(gw - 1, (int)Math.Ceiling(maxx * LookW / step) + 1);
                    y0 = Math.Max(0, (int)Math.Floor(miny * LookH / step) - 1); y1 = Math.Min(gh - 1, (int)Math.Ceiling(maxy * LookH / step) + 1);
                    if (x0 > x1 || y0 > y1) continue;
                }
                var A = wv[a]; var B = wv[b]; var C = wv[c];
                var n = Vector3.Cross(B - A, C - A);
                bool back = a >= m, stray = Stray(a) || Stray(b) || Stray(c);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int k = y * gw + x;
                        var ray = rays[k];
                        if (!RayTri(ray.origin, ray.direction, A, B, C, out float tt)) continue;
                        float e = Vector3.Dot(ray.origin + ray.direction * tt - co, cf);
                        if (e <= near || e >= eye[k]) continue;
                        eye[k] = e;
                        bool facing = Vector3.Dot(n, ray.direction) < 0f;
                        cls[k] = stray ? (byte)3 : !back && facing ? (byte)1 : back && facing ? (byte)2 : !back ? (byte)4 : (byte)5;
                    }
            }
        }
        finally { Object.DestroyImmediate(baked); }
        fc.Samples = gw * gh;
        int agreeDirect = 0, agreeFlip = 0;
        for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                int k = y * gw + x;
                if (cls[k] == 0) continue;
                fc.Covered++;
                switch (cls[k])
                {
                    case 1: fc.Outer++; break;
                    case 2: fc.Inner++; fc.BackFront++; break;
                    case 3: fc.Stray++; break;
                    case 4: fc.Inner++; fc.FrontBack++; break;
                    default: fc.Other++; break;
                }
                int px = x * step + step / 2, py = y * step + step / 2;
                if (gpuEye == null) continue;
                fc.Compared++;
                if (Math.Abs(gpuEye[py * LookW + px] - eye[k]) <= 0.01f) agreeDirect++;
                if (Math.Abs(gpuEye[(LookH - 1 - py) * LookW + px] - eye[k]) <= 0.01f) agreeFlip++;
            }
        fc.Flip = agreeFlip > agreeDirect;
        fc.Agree = Math.Max(agreeDirect, agreeFlip);
        return fc;
    }
}
