// ClothTest.render (row ClothTest.render, graphics): what is drawn is the data. Renders go through CaptureService.RenderSync on the host's view camera with
// no anti-aliasing, decoded in memory and compared there; nothing is written as an image, nothing is opened.
//   ER4  a draped garment drawn by its renderer equals a plain mesh renderer holding the CPU-skinned drape (same materials), within the 6.8 bake's
//        tolerance (pixels over 2 levels <= 0.2 % of the footprint, over 8 <= 0.01 %); present: the drape moved >= 10,000 pixels against the undraped
//   ER6  a bake of the draped part stores the drape: the baked mesh of the garment equals the copy the renderer draws (positions, normals, tangents in
//        bits: the own route of readable meshes without blend-shape weight)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next;
using HS2Next.App;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

public static partial class ClothTest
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
        string report = Arg("-report") ?? Path.Combine(OutDir, "cloth_render_report.txt");
        int frameMs = ClothPart.SettleFrameMs;
        try
        {
            services = SceneRuntimeTest.NewServices(head);
            LoadTargets();
            rep.AppendLine($"ClothTest.render (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType}); {Load()}");
            rep.Append(head);
            using (var p = new RenderPipelineScope())
            {
                current = "render";
                if (Check("the production URP asset and a graphics device", p.Ok, SystemInfo.graphicsDeviceType.ToString())) RenderParts();
            }
        }
        catch (Exception e) { current = "run"; Check("run (exception)", false, e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        ClothPart.SettleFrameMs = frameMs;
        End(report, sw, "ClothTest.RunRender (images in memory only)");
        HS2Next.Motion.Face.FaceSetup.Seed = null;
        services?.Catalog?.UnloadAll();
        Debug.Log($"CLOTH RENDER TEST DONE: {passes} PASS, {fails} FAIL");
        if (fails > 0) TestExit.Exit(1);
    }

    /// <summary>One render of the host's view camera in memory: the Studio's reset view around the character, 1280 x 720, no anti-aliasing.</summary>
    static Color32[] RShot(Host h, Transform root)
    {
        var cam = h.Rt.GetPart<SceneViewCamera>()?.Camera;
        var rot = Quaternion.Euler(SceneViewCamera.DefaultRot + new Vector3(0f, root.eulerAngles.y, 0f));
        var pivot = root.position + root.rotation * SceneViewCamera.DefaultPivot;
        cam.transform.SetPositionAndRotation(pivot - rot * Vector3.forward * SceneViewCamera.DefaultDistance, rot);
        cam.fieldOfView = SceneViewCamera.DefaultFov;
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

    static int Level(Color32 a, Color32 b) => Math.Max(Math.Abs(a.r - b.r), Math.Max(Math.Abs(a.g - b.g), Math.Abs(a.b - b.b)));

    static void RenderParts()
    {
        RenderWet();
        Group("EV1", "the mosaic rule measured as 6.7's RV rows, on a draped and a live garment (HERO107's top), marker and positive control per moment", () =>
        {
            MosaicTest.ClothRuleResult d = null, l = null;
            MosaicTest.WithRendering(mh =>
            {
                d = MosaicTest.ClothRule(mh, false);
                l = MosaicTest.ClothRule(mh, true);
            });
            foreach (var r in new[] { d, l })
            {
                if (r == null) { Check("the rule's walk ran", false, "the mosaic test's rendering scope did not open"); continue; }
                foreach (var line in r.Lines) Info($"EV1 {r.Mode} {line}");
                if (r.Error != null) { Check($"{r.Mode}: the walk", false, r.Error); continue; }
                Measure($"EV1 {r.Mode}: {r.Moments} moments, {r.Judged} judged, {r.NotJudged} not judged; markers {r.Markers}, least left out {r.LeastControl}, least footprint {r.LeastFootprint} px; (b) uncovered {r.Miss} px, {r.Blocks} blocks, {r.Mixed} mixed, ran at {r.Ran} of {r.Covered}; the garment moved {F(r.ClothMoved)}");
                Check($"{r.Mode} (a): 0 marker pixels in each judged moment's footprint and the marker shows there with the mosaic left out (present: {r.Judged} moments judged >= 30, least control {r.LeastControl} px)",
                      r.Judged >= 30 && r.Markers == 0 && r.NoControl == 0, $"{r.Markers} marker pixels, {r.NoControl} moments with no control");
                Check($"{r.Mode} (b): the coverage holds each judged moment's footprint dilated by 1.5 blocks, the changed pixels flat blocks", r.Covered == r.Judged && r.Ran == r.Covered && r.Miss == 0 && r.Blocks > 0 && r.Mixed == 0,
                      $"uncovered {r.Miss} px, {r.Blocks} blocks, {r.Mixed} mixed");
                Check($"{r.Mode}: the garment is cloth while the rule is read (present: it moved {F(r.ClothMoved)} > 0.01 from its skinned place)", r.ClothMoved > 0.01f);
            }
        });

        Group("ER4", "drawn = data: the draped garment against a plain mesh holding the CPU-skinned drape", () =>
        {
            var h = NewHost();
            ClothPart.SettleFrameMs = 200;
            try
            {
                string br = BrChan(h);
                Idle(h, br);
                var root = h.Rt.FindChara(br).Root.transform;
                var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
                if (top == null) return;
                var undraped = RShot(h, root);
                var run = SettleNow(h, br, new[] { top.Value }, 200, ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
                var inst = Inst(h, br, top.Value);
                var draped = RShot(h, root);
                // the plain mesh: the copy skinned on the CPU (the renderer's blended matrices), the same materials, the garment's renderer off
                var smr = inst.Smr;
                var world = Skinned(smr);
                var copy = smr.sharedMesh;
                var plain = Object.Instantiate(copy);
                var nrm = copy.normals;
                var tan = copy.tangents;
                var bw = copy.boneWeights; var bp = copy.bindposes; var bones = smr.bones;
                var mats = new Matrix4x4[bp.Length];
                for (int i = 0; i < bp.Length; i++) mats[i] = i < bones.Length && bones[i] ? bones[i].localToWorldMatrix * bp[i] : Matrix4x4.zero;
                var wn = new Vector3[nrm.Length];
                var wt = new Vector4[tan.Length];
                for (int i = 0; i < world.Length; i++)
                {
                    var w = bw[i];
                    var mm = new Matrix4x4();
                    for (int k = 0; k < 16; k++)
                        mm[k] = w.weight0 * mats[w.boneIndex0][k] + w.weight1 * mats[w.boneIndex1][k] + w.weight2 * mats[w.boneIndex2][k] + w.weight3 * mats[w.boneIndex3][k];
                    if (i < nrm.Length) wn[i] = mm.MultiplyVector(nrm[i]).normalized;
                    if (i < tan.Length) { var v = mm.MultiplyVector(tan[i]).normalized; wt[i] = new Vector4(v.x, v.y, v.z, tan[i].w); }
                }
                plain.vertices = world;
                if (nrm.Length > 0) plain.normals = wn;
                if (tan.Length > 0) plain.tangents = wt;
                plain.boneWeights = null;
                plain.bindposes = new Matrix4x4[0];
                plain.RecalculateBounds();
                var go = new GameObject("cloth ER4 plain");
                go.transform.SetParent(h.Rt.FindChara(br).Root.transform.parent, true);
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.transform.localScale = Vector3.one;
                go.layer = smr.gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = plain;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = smr.sharedMaterials;
                // every renderer setting that bears on lighting and shadows, as the garment's renderer has it (the lead's ruling after the located
                // cause: the stand-in drew under rendering layer 1 against the garment's 1024)
                mr.renderingLayerMask = smr.renderingLayerMask;
                mr.shadowCastingMode = smr.shadowCastingMode;
                mr.receiveShadows = smr.receiveShadows;
                mr.lightProbeUsage = smr.lightProbeUsage;
                mr.reflectionProbeUsage = smr.reflectionProbeUsage;
                mr.probeAnchor = smr.probeAnchor;
                mr.motionVectorGenerationMode = smr.motionVectorGenerationMode;
                mr.allowOcclusionWhenDynamic = smr.allowOcclusionWhenDynamic;
                Info($"the stand-in's settings from {smr.name}: rendering layers {mr.renderingLayerMask}, shadows {mr.shadowCastingMode}/{mr.receiveShadows}, light probes {mr.lightProbeUsage}, " +
                     $"reflection probes {mr.reflectionProbeUsage}, probe anchor {(mr.probeAnchor ? mr.probeAnchor.name : "none")}, motion vectors {mr.motionVectorGenerationMode}, occlusion {mr.allowOcclusionWhenDynamic}");
                bool was = smr.forceRenderingOff;
                smr.forceRenderingOff = true;
                Color32[] asData;
                try { asData = RShot(h, root); }
                finally { smr.forceRenderingOff = was; Object.DestroyImmediate(go); Object.DestroyImmediate(plain); }
                int footprint = 0, over2 = 0, over8 = 0, moved = 0;
                // the footprint: where the draped garment and its stand-in draw (they differ from the shot without the garment)
                smr.forceRenderingOff = true;
                Color32[] none;
                try { none = RShot(h, root); }
                finally { smr.forceRenderingOff = was; }
                for (int i = 0; i < draped.Length; i++)
                {
                    if (Level(draped[i], undraped[i]) > 8) moved++;
                    if (Level(draped[i], none[i]) == 0 && Level(asData[i], none[i]) == 0) continue;
                    footprint++;
                    int l = Level(draped[i], asData[i]);
                    if (l > 2) over2++;
                    if (l > 8) over8++;
                }
                double p2 = 100.0 * over2 / Math.Max(1, footprint), p8 = 100.0 * over8 / Math.Max(1, footprint);
                Measure($"ER4 the draped top against its plain stand-in: footprint {footprint} px, over 2 levels {over2} ({F(p2, 3)} %), over 8 {over8} ({F(p8, 3)} %); the drape moved {moved} px; settle {Res(run)}");
                Check($"the renderer draws the data: over 2 levels <= 0.2 %, over 8 <= 0.01 % of the footprint (present: the drape moved {moved} >= 10,000 px)",
                      p2 <= 0.2 && p8 <= 0.01 && moved >= 10000 && footprint > 0, $"{F(p2, 3)} %, {F(p8, 3)} %");
            }
            finally { h.Dispose(); }
        });

        Group("ER6", "a bake of the draped part stores the drape (the own route): the baked garment mesh equals the drawn copy", () =>
        {
            var h = NewHost();
            ClothPart.SettleFrameMs = 200;
            try
            {
                string br = BrChan(h);
                Idle(h, br);
                var top = Use(h, br, "clothes:top", ClothPartEntry.ModeStill, TopRenderer);
                if (top == null) return;
                SettleNow(h, br, new[] { top.Value }, 200, ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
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
                    bool pos = md != null && md.V != null && md.V.SequenceEqual(copy.vertices);
                    bool nrm = md != null && md.N != null && md.N.SequenceEqual(copy.normals);
                    bool tan = md != null && md.T != null && md.T.SequenceEqual(copy.tangents);
                    int differ = 0;
                    var sv = inst.Source.vertices; var cv = copy.vertices;
                    for (int i = 0; i < cv.Length; i++) if (Vector3.Distance(cv[i], sv[i]) > 1e-3f) differ++;
                    Check($"the baked mesh of {inst.Smr.name} holds the copy's positions, normals and tangents bit for bit (present: the drape differs from the undraped on {differ} vertices)",
                          pos && nrm && tan && differ > 0, md == null ? "no mesh of that renderer in the bake" : $"route {md.Route}; positions {pos}, normals {nrm}, tangents {tan}");
                }
                finally { job.Dispose(); }
            }
            finally { h.Dispose(); }
        });
    }
}
