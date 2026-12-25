// DrapeTest.render (graphics edit mode, the production URP asset, -syncShaders): images in memory only, judged by numbers; nothing is written as an image.
//   DO3  double-sided: the top seen from inside (the body hidden, the view from below through the hem) covers more pixels with it than without
//   DO6  a bake of a draped top with flaps removed, double-sided and re-painted weights: the bake's mesh equals the copy (vertices, triangles, weights, bind poses)
//   DY4  the coverage texture: changed texels only where the game hides (R / G below 255) and only to 255 (the max rule per channel, B and A kept);
//        the body UV's overlapping texels counted (present: revealed texels > 0)
//   DY5  pixels: with the top lifted, coverage shows skin where game does not, under the lifted region; the texture repeats bit for bit (present: > 100 px)
//   DY6  the textures are dropped when a switch leaves coverage, the part changes or the character goes (owned textures back to 0)
//   DV1-DV3 the mosaic rule with drapes that expose the body (MosaicTest.DrapeRule): per moment a marker and a positive control; the mosaic set unchanged by
//        coverage; no switch turns the mosaic off. Every walk prints its short coverage moments.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next;
using HS2Next.App;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Collections;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

public static partial class DrapeTest
{
    sealed class RenderPipelineScope : IDisposable
    {
        readonly RenderPipelineAsset d, q;
        readonly bool async;
        public readonly bool Ok;
        public RenderPipelineScope()
        {
            d = GraphicsSettings.defaultRenderPipeline; q = QualitySettings.renderPipeline; async = ShaderUtil.allowAsyncCompilation;
            var prod = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AppPipeline.EditorAssetPath);
            Ok = prod && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            if (!Ok) return;
            ShaderUtil.allowAsyncCompilation = false;
            GraphicsSettings.defaultRenderPipeline = prod; QualitySettings.renderPipeline = prod;
        }
        public void Dispose() { GraphicsSettings.defaultRenderPipeline = d; QualitySettings.renderPipeline = q; ShaderUtil.allowAsyncCompilation = async; }
    }

    public static void RunRender()
    {
        Begin();
        var sw = Stopwatch.StartNew();
        var head = new StringBuilder();
        string report = Arg("-report") ?? Path.Combine(OutDir, "drape_render_report.txt");
        int frameMs = ClothPart.SettleFrameMs;
        try
        {
            services = SceneRuntimeTest.NewServices(head);
            LoadTargets();
            rep.AppendLine($"DrapeTest.render (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}); {Load()}");
            rep.Append(head);
            using (var p = new RenderPipelineScope())
            {
                current = "render";
                if (Check("the production URP asset and a graphics device", p.Ok, SystemInfo.graphicsDeviceType.ToString())) RunParts("Render_");
            }
        }
        catch (Exception e) { current = "run"; Check("run (exception)", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        ClothPart.SettleFrameMs = frameMs;
        End(report, sw, "DrapeTest.RunRender (images in memory only)");
        HS2Next.Motion.Face.FaceSetup.Seed = null;
        services?.Catalog?.UnloadAll();
        Debug.Log($"DRAPE RENDER TEST DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

    /// <summary>One render of a camera in memory (1280 x 720, no anti-aliasing) through the capture service.</summary>
    static Color32[] Shot(Host h, Camera cam)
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

    static Camera ViewCam(Host h, Vector3 from, Vector3 at, float fov = 30f)
    {
        var cam = h.Rt.GetPart<SceneViewCamera>()?.Camera;
        cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
        cam.fieldOfView = fov;
        return cam;
    }

    static int Diff(Color32[] a, Color32[] b, int level = 2)
    {
        int n = 0;
        for (int i = 0; i < a.Length; i++) if (Math.Max(Math.Abs(a[i].r - b[i].r), Math.Max(Math.Abs(a[i].g - b[i].g), Math.Abs(a[i].b - b[i].b))) > level) n++;
        return n;
    }

    static void Render_A_Garment()
    {
        Group("DO3", "double-sided: the top seen from inside covers more pixels with it than without", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var r = h.Rt.FindChara(br);
                var inst = Inst(h, br, top.Value);
                var others = r.Root.GetComponentsInChildren<Renderer>(true).Where(x => x && x != inst.Smr && x.enabled).ToList();
                foreach (var o in others) o.forceRenderingOff = true;
                var hips = Bone(h, br, "cf_J_Hips");
                var neck = Bone(h, br, "cf_J_Neck");
                var cam = ViewCam(h, hips.position + Vector3.down * 0.5f, neck.position, 60f);
                try
                {
                    var none = Shot(h, cam);
                    inst.Smr.forceRenderingOff = true;
                    var empty = Shot(h, cam);
                    inst.Smr.forceRenderingOff = false;
                    int single = Diff(none, empty);
                    SetValue(h, br, top.Value, ClothValues.DoubleSided, true);
                    inst = Inst(h, br, top.Value);
                    var dbl = Shot(h, cam);
                    int both = Diff(dbl, empty);
                    Info($"the top's pixels seen from inside: single-sided {single}, double-sided {both}");
                    Check($"double-sided covers more pixels (present: single-sided {single})", both > single, $"{single} -> {both}");
                }
                finally { foreach (var o in others) if (o) o.forceRenderingOff = false; }
            }
            finally { h.Dispose(); }
        });

        Group("DO6", "a bake of a draped top with flaps removed, double-sided and re-painted weights: the bake's mesh equals the copy", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 120, ExecuteOptions.NotRecorded);
                var res = h.Rt.Model.File.Res;
                var fl = h.Part.Flaps(br, top.Value);
                h.Until(() => fl.Done);
                if (fl.Flaps?.Removed != null)
                    Edit(h, br, b => { var e = b.Find(top.Value); var d = ClothEdits.DefinitionOf(e, res, out string _) ?? new ClothDefinition(top.Value); ClothEdits.SetRemoved(d, fl.Flaps.Removed); ClothEdits.StoreDefinition(e, d, res); return null; });
                SetValue(h, br, top.Value, ClothValues.DoubleSided, true);
                var w = h.Part.RepaintWeights(br, top.Value, ClothReference.Body, out string code, out string err);
                if (w != null) Edit(h, br, b => { ClothEdits.StoreDrape(b.Find(top.Value), w.Drape, res); return null; });
                var inst = Inst(h, br, top.Value);
                var r = h.Rt.FindChara(br);
                var parts = BakeCapture.Parts(r);
                var topPart = parts.FirstOrDefault(p => p.Renderers > 0 && p.Key.StartsWith("clothes0", StringComparison.Ordinal)) ?? parts.FirstOrDefault(p => p.Key == "clothes0");
                var job = BakeJob.OfChara(r, new BakeOptions { Parts = new List<string> { topPart?.Key ?? "clothes0" } });
                try
                {
                    var b = job.Capture.Bake;
                    int ri = b.Renderers.FindIndex(x => x.Node >= 0 && x.Node < b.Nodes.Count && b.Nodes[x.Node].Name == inst.Smr.name && x.Mesh >= 0);
                    var md = ri >= 0 ? b.Meshes[b.Renderers[ri].Mesh].Data : null;
                    var copy = inst.Copy;
                    bool v = md != null && md.V.SequenceEqual(copy.vertices);
                    bool tri = md != null && md.Idx.Length == copy.subMeshCount && Enumerable.Range(0, copy.subMeshCount).All(s => md.Idx[s].SequenceEqual(copy.GetTriangles(s)));
                    // the copy's weights read the way the bake reads them (Mesh.GetAllBoneWeights through BakeMeshes.Weights4, the form the renderer draws;
                    // the lead's ruling after render2): bit for bit; the legacy getter's largest difference printed (it differs by an ulp)
                    var cw4 = BakeMeshes.Weights4(copy, null);
                    bool wts = md != null && md.W != null && cw4 != null && md.W.SequenceEqual(cw4);
                    var legacy = copy.boneWeights;
                    float legacyMax = 0f;
                    int legacyDiff = 0;
                    for (int q = 0; md?.W != null && q < Math.Min(md.W.Length, legacy.Length); q++)
                    {
                        var a = md.W[q]; var l = legacy[q];
                        if (a.Equals(l)) continue;
                        legacyDiff++;
                        legacyMax = Math.Max(legacyMax, Math.Max(Math.Max(Math.Abs(a.weight0 - l.weight0), Math.Abs(a.weight1 - l.weight1)), Math.Max(Math.Abs(a.weight2 - l.weight2), Math.Abs(a.weight3 - l.weight3))));
                    }
                    bool bp = md != null && md.Bp != null && md.Bp.SequenceEqual(copy.bindposes);
                    Info($"flaps {fl.Flaps?.RemovedCount}; weights {(w == null ? code + " " + err : $"changed {w.Changed}, added {w.AddedBones}")}; copy {copy.vertexCount} vertices, {copy.triangles.Length / 3} triangles, {copy.bindposes.Length} bind poses; route {md?.Route}; the legacy boneWeights getter differs from the bake's at {legacyDiff} vertices, largest {G(legacyMax)}");
                    Check("the bake's mesh equals the copy: vertices, triangles, weights (as the bake reads them, GetAllBoneWeights), bind poses", v && tri && wts && bp && inst.Doubled && inst.WeightsActing,
                          md == null ? "no mesh of that renderer in the bake" : $"vertices {v}, triangles {tri}, weights {wts}, bind poses {bp}, doubled {inst.Doubled}, weights acting {inst.WeightsActing}");
                }
                finally { job.Dispose(); }
            }
            finally { h.Dispose(); }
        });
    }

    static void Render_B_Masks()
    {
        Group("DY4", "the coverage texture: changed texels only where the game hides and only to 255 (max per channel); the body UV's overlapping texels counted", () =>
        {
            var (h, br, top) = MaskedScene();
            try
            {
                if (top == null) return;
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, null, out bool _));
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 120, ExecuteOptions.NotRecorded);
                RunSession(h, br, top.Value, Lift(h, br), ExecuteOptions.NotRecorded);
                var m = h.Part.CharaState(br)?.Masks;
                var cov = h.Part.Coverage(br);
                int bad = 0, changed = 0, notHidden = 0;
                string sizes = "";
                foreach (var name in new[] { ClothMaskSet.UpperName, ClothMaskSet.LowerName })
                {
                    var tex = m?.TextureOf(name);
                    var game = m?.GameTextureOf(name);
                    var gb = m?.GameBytes(game);
                    if (!tex || gb == null) { sizes += $" {name}: none"; continue; }
                    var ob = tex.GetRawTextureData<byte>();
                    sizes += $" {name}: {tex.width}x{tex.height} from {game.name} {game.width}x{game.height} {game.graphicsFormat}";
                    for (int i = 0; i + 3 < gb.Length && i + 3 < ob.Length; i += 4)
                    {
                        bool diff = false;
                        for (int c = 0; c < 4; c++)
                        {
                            if (ob[i + c] == gb[i + c]) continue;
                            diff = true;
                            if (c >= 2 || ob[i + c] != 255 || (name == ClothMaskSet.LowerName && c == 1)) bad++;
                            else if (gb[i + c] == 255) notHidden++;
                        }
                        if (diff) changed++;
                    }
                }
                // the body UV's overlaps at the upper texture's size
                int overlap = -1;
                var body = h.Rt.FindChara(br).Context.BodyRenderer;
                var bt = m?.TextureOf(ClothMaskSet.UpperName);
                if (body && bt)
                {
                    var mesh = body.sharedMesh;
                    var uv = new List<Vector2>();
                    mesh.GetUVs(0, uv);
                    using (var nuv = new NativeArray<float2>(uv.Select(x => (float2)x).ToArray(), Allocator.TempJob))
                    using (var idx = new NativeArray<int>(mesh.triangles, Allocator.TempJob))
                    using (var all = new NativeArray<byte>(Enumerable.Repeat((byte)1, uv.Count).ToArray(), Allocator.TempJob))
                    using (var rev = new NativeArray<byte>(bt.width * bt.height, Allocator.TempJob))
                    using (var covers = new NativeArray<byte>(bt.width * bt.height, Allocator.TempJob))
                        overlap = ClothCoverage.Raster(nuv, idx, all, bt.width, bt.height, 0, rev, covers).Overlap;
                }
                Measure($"DY4 textures:{sizes}; changed texels {changed}, outside the max rule {bad}, changed where the game shows {notHidden}; upper revealed texels {cov?.Upper.Texels}; the body UV's overlapping texels {overlap}; first readback {G(m?.ReadbackMs ?? 0)} ms, coverage {G(m?.LastMs ?? 0)} ms");
                Check($"present: revealed texels > 0 ({cov?.Upper.Texels}); every changed texel is a hidden R / G set to 255 (B, A kept)", (cov?.Upper.Texels ?? 0) > 0 && changed > 0 && bad == 0 && notHidden == 0,
                      $"changed {changed}, bad {bad}, where shown {notHidden}");
            }
            finally { h.Dispose(); }
        });

        Group("DY5", "pixels: with the top lifted, coverage shows skin where game does not; the texture repeats bit for bit", () =>
        {
            var (h, br, top) = MaskedScene();
            try
            {
                if (top == null) return;
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 120, ExecuteOptions.NotRecorded);
                var run = RunSession(h, br, top.Value, Lift(h, br), ExecuteOptions.NotRecorded);
                var spine = Bone(h, br, "cf_J_Spine02");
                var cam = ViewCam(h, spine.TransformPoint(new Vector3(0, 0, 12)), spine.position, 25f);
                var game = Shot(h, cam);
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool _));
                var cover = Shot(h, cam);
                var m = h.Part.CharaState(br)?.Masks;
                var t1 = m?.TextureOf(ClothMaskSet.UpperName);
                ulong h1 = t1 ? Bits(t1.GetRawTextureData<byte>().ToArray().Select(x => (float)x)) : 0;
                h.Part.CharaState(br).CoverageDirty = true;
                h.Part.CharaState(br).RefreshCoverage();
                var t2 = m?.TextureOf(ClothMaskSet.UpperName);
                ulong h2 = t2 ? Bits(t2.GetRawTextureData<byte>().ToArray().Select(x => (float)x)) : 0;
                int skin = Diff(cover, game);
                Info($"lift {Res(run)}; pixels that change with coverage {skin}; texture again equal {h1 == h2 && h1 != 0}");
                Check($"present: skin pixels > 100 ({skin}) with coverage against game (the control: game shows none of them)", skin > 100 && run.Session.Moved > 1f, skin.ToString());
                Check("the texture repeats bit for bit in one process", h1 == h2 && h1 != 0);
            }
            finally { h.Dispose(); }
        });

        Group("DY6", "the textures are dropped when a switch leaves coverage, the part changes or the character goes", () =>
        {
            var (h, br, top) = MaskedScene();
            try
            {
                if (top == null) return;
                int t0 = ClothMasks.OwnedTextures;
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 60, ExecuteOptions.NotRecorded);
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool _));
                int made = ClothMasks.OwnedTextures - t0;
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Game, ClothMaskSet.Game, ClothMaskSet.Game, out bool _));
                int afterGame = ClothMasks.OwnedTextures - t0;
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool _));
                var op = new StudioOps(h.Rt).ChangeItem(new[] { br }, "appearance.coord.clothes.top.item", SwapTop);
                h.Rt.ApplyNow(); h.Frames(2);
                int afterSwap = ClothMasks.OwnedTextures - t0;
                h.Ok(new { cmd = "delete", key = br, undo = false }, "delete");
                h.Frames(2);
                int afterGone = ClothMasks.OwnedTextures - t0;
                Info($"textures made {made}; after game {afterGame}; after the top's swap {afterSwap} ({op?.Code ?? "ok"}); after the character went {afterGone}");
                Check($"present: a texture existed ({made}); dropped after game, the swap and the character's end", made > 0 && afterGame == 0 && afterSwap == 0 && afterGone == 0, $"{made} / {afterGame} / {afterSwap} / {afterGone}");
            }
            finally { h.Dispose(); }
        });
    }

    /// <summary>A fresh host with BR-Chan paused at Idle_00 in <see cref="MosaicTest.MaskedOutfit"/> (the coverage rows' fixture, the lead's fixed
    /// rule) and that top as a still instance; null key when it failed.</summary>
    static (Host h, string br, ClothGarmentKey? top) MaskedScene()
    {
        var h = NewHost();
        string br = BrChan(h, physics: false);
        Idle(h, br, 0f, 0f);
        h.Frames(5);
        var ops = new StudioOps(h.Rt);
        foreach (var (path, item) in MosaicTest.MaskedOutfit)
        {
            var op = ops.ChangeItem(new[] { br }, path, item);
            if (op != null && !op.Ok) Check($"the masked outfit: {path} {item}", false, op.Code + " " + op.Message);
        }
        h.Rt.ApplyNow();
        h.Frames(2);
        var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill);
        return (h, br, top);
    }

    /// <summary>DY6's swap: another base-game top (the one before the masked top in id order).</summary>
    const string SwapTop = "illusion.hs2#1";

    /// <summary>A fixed lift of the top over the chest (a drag from below the chest up and forward).</summary>
    static DrapeBegin Lift(Host h, string br)
    {
        var spine = Bone(h, br, "cf_J_Spine01");
        return new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.6f, Strength = 1f, At = spine.TransformPoint(new Vector3(0, -0.5f, 1)), Points = new List<Vector3> { spine.TransformPoint(new Vector3(0, 1.0f, 2.5f)), spine.TransformPoint(new Vector3(0, 2.5f, 2.5f)) }, StepsPer = 60, Relax = true };
    }

    static void Render_C_Mosaic()
    {
        Group("DV1", "the mosaic rule with drapes that expose the body (the top lifted, the bottom pulled down, coverage on): a marker and a positive control per moment", () =>
        {
            // walk 1: BR-Chan's own outfit (the mosaic rule, DV2, DV3); walk 2: the masked outfit, coverage on (the present line; the lead's ruling)
            foreach (bool masked in new[] { false, true })
            {
                string w = masked ? "walk 2 (masked outfit)" : "walk 1";
                MosaicTest.DrapeRuleResult r = null;
                MosaicTest.WithRendering(mh => r = MosaicTest.DrapeRule(mh, masked: masked));
                if (r == null) { Check(w + ": the walk ran", false, "the mosaic test's rendering scope did not open"); continue; }
                foreach (var line in r.Lines) Info((masked ? "DV1 w2 " : "DV1 ") + line);
                if (r.Error != null) { Check(w + ": the walk", false, r.Error); continue; }
                int shortN = r.Short;
                Measure($"DV1 {w}: {r.Moments} moments, {r.Judged} judged; markers {r.Markers}, least left out {r.LeastControl}, least footprint {r.LeastFootprint} px; (b) uncovered {r.Miss} px, {r.Blocks} blocks, {r.Mixed} mixed; short coverage moments: {shortN} of {r.Covered}; coverage textures {r.Textures}");
                Check($"{w} (a) 0 marker pixels in each judged moment's footprint and the marker shows with the mosaic left out (present: {r.Judged} judged >= 30, least control {r.LeastControl} px)",
                      r.Judged >= 30 && r.Markers == 0 && r.NoControl == 0, $"{r.Markers} marker pixels, {r.NoControl} without control");
                Check($"{w} (b) the wide coverage holds each judged moment's dilated footprint, flat blocks", r.Covered == r.Judged && r.Ran == r.Covered && r.Miss == 0 && r.Blocks > 0 && r.Mixed == 0, $"uncovered {r.Miss}, mixed {r.Mixed}");
                if (masked)
                    Check($"{w}: the drapes expose the body with coverage textures on (present: {r.Textures} textures, top moved {G(r.TopMoved)}, bottom moved {G(r.BottomMoved)})", r.Textures > 0 && r.TopMoved > 1f && r.BottomMoved > 1f);
                else
                {
                    Check($"DV2: the mosaic set's renderers, materials and protected bones are byte-equal with coverage on and off (present: {r.SetSize} members)", r.SetSize > 0 && r.SetEqual, r.SetDetail);
                    Check("DV3: no mask switch turns the mosaic off (the set and its drawing under game, off, coverage)", r.NoSwitchOff, r.SwitchDetail);
                }
            }
        });
    }
}
