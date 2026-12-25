// TearLookTest.render (Phase 7.3a, package R's rows written by agent Re, 12.1, 12.2, 17.2): graphics parts LookR_X4..X6 (TearLookTest.RunRender,
// -syncShaders, the production URP asset), images in memory only and judged by numbers; nothing is written as an image. Both variants (the plain use at the origin;
// the panel's «Make cloth» with the root at (0, 10, 0)).
//   QL5   the consumers show the cut: CaptureService (1280 x 720, its default SMAA), the character thumbnail in the View framing (504 x 704, SMAA) and a planar mirror
//         (PlanarMirrors through MosaicTest_Wet's WetMirrorRig) each give a cut set (covered with the mark off and not with it on, each against a reference of the
//         same state with the garment hidden) whose count is the camera's within the anti-aliasing footprint: |n - n_camera| <= the px within 1 px of the
//         camera cut set's boundary (both sides), the camera being a URP camera of this file without AA at the consumer's pose, projection and size (the lead's
//         ruling 23:3x); present: cut px > 0; two unmarked draws give 0 (repeatability). The thumbnail's Front framing is printed (the default pose
//         suspends the cloth: neither the drape nor the tears show, a named finding; expected 0). The planar mirror is not compared with a second camera (the
//         lead's ruling after the 01:45 result, a method changed after a result: the test's comparison camera drew nothing of the mirror's view): (i) the mirror
//         shows the cut (cut px > 0 with the look on, 0 between two unmarked draws); (ii) every px the look takes away was a garment px with the look off; present:
//         the mirror's cover off > 0
//   QV8   the fringe against M2: a frayed tear across o_mnpb's region (QV1's stroke) on the masked bottom; the judge's own seeds (MosaicTest.SeededPixels: per block
//         of the wide pass's grid the member's visible px, seeded by SeedK 0.25) are covered by the wide pass (the seeded px dilated by 1.5 blocks), at «Bold» and at
//         the widest «Fray width»; control: the look off, the judge's visible member count is lower than with the look on
//   QE4d  QE4 drawn (the lead's terms of 23:3x): a heavy set's flapped hole (85 %, R3's seed A) on BR-Chan's top (plain) and the trial skirt (both variants), seen
//         from 1.0 unit out along the hole's axis: (a) the drawn cut set by depth > 0; (b) the tongues' visible px (a 2-px grid: the CPU's nearest garment face is
//         tongue cloth - a triangle with all three corners on tongue particles, or one holding a tongue particle hit inside the hole's circle about its axis, where
//         the hole left nothing but the tongues - and the GPU depth with every renderer shown agrees within 0.01) > 0; the px on triangles with all three corners on
//         tongue particles (the tongues' tip parts, within the look's cut band of both cut sides) printed; (c) no tongue px behind the body: where a tongue triangle is hit its
//         eye depth is not farther than the body drawn alone by more than 0.02 (count 0; over 0.005 printed); present: tongue grid px > 0
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next;
using HS2Next.Chara;
using HS2Next.Chara.Mosaic;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static partial class UndressTest
{
    /// <summary>A URP camera of this file (no AA; post-processing as asked), rendered into a target of the asked size and read back in memory.</summary>
    sealed class XCam : IDisposable
    {
        public readonly GameObject Go;
        public readonly Camera Cam;
        public bool InvertCulling;

        public XCam(bool post = false)
        {
            Go = new GameObject("tearlook.re.camera");
            Cam = Go.AddComponent<Camera>();
            Cam.enabled = false; Cam.fieldOfView = 30f; Cam.nearClipPlane = 0.05f; Cam.farClipPlane = 500f;
            Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = new Color(0.25f, 0.25f, 0.3f, 1f); Cam.allowMSAA = false; Cam.allowHDR = true;
            var cd = Cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = post; cd.antialiasing = AntialiasingMode.None; cd.renderShadows = false;
        }

        public void Aim(Vector3 from, Vector3 at, float fov, float near, float far)
        {
            Cam.ResetWorldToCameraMatrix(); Cam.ResetProjectionMatrix();
            Cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
            Cam.fieldOfView = fov; Cam.nearClipPlane = near; Cam.farClipPlane = far;
        }

        public void Pose(Vector3 position, Quaternion rotation, float fov, float near, float far)
        {
            Cam.ResetWorldToCameraMatrix(); Cam.ResetProjectionMatrix();
            Cam.transform.SetPositionAndRotation(position, rotation);
            Cam.fieldOfView = fov; Cam.nearClipPlane = near; Cam.farClipPlane = far;
        }

        void Draw(RenderTexture rt, bool customProjection)
        {
            var turned = new List<SkinnedMeshRenderer>();
            foreach (var s in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (s && !s.forceMatrixRecalculationPerRender) { s.forceMatrixRecalculationPerRender = true; turned.Add(s); }
            bool inv = GL.invertCulling;
            try
            {
                Cam.targetTexture = rt;
                if (!customProjection) Cam.aspect = rt.width / (float)rt.height;
                if (InvertCulling) GL.invertCulling = !inv;
                Cam.Render();
            }
            finally
            {
                GL.invertCulling = inv;
                Cam.targetTexture = null;
                foreach (var s in turned) if (s) s.forceMatrixRecalculationPerRender = false;
            }
        }

        /// <summary>An 8-bit sRGB shot (as a capture stores it).</summary>
        public Color32[] Shot(int w, int h, bool customProjection = false)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 };
            try
            {
                Draw(rt, customProjection);
                var req = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32);
                req.WaitForCompletion();
                return req.hasError ? new Color32[w * h] : req.GetData<Color32>().ToArray();
            }
            finally { rt.Release(); Object.DestroyImmediate(rt); }
        }

        /// <summary>A linear float shot (MosaicTest.Render's form: the mosaic judge reads it).</summary>
        public Color[] ShotF(int w, int h)
        {
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            try
            {
                Draw(rt, false);
                var req = AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBAHalf);
                req.WaitForCompletion();
                var px = new Color[w * h];
                if (!req.hasError)
                {
                    var d = req.GetData<ushort>();
                    for (int i = 0; i < px.Length; i++)
                        px[i] = new Color(Mathf.HalfToFloat(d[4 * i]), Mathf.HalfToFloat(d[4 * i + 1]), Mathf.HalfToFloat(d[4 * i + 2]), Mathf.HalfToFloat(d[4 * i + 3]));
                }
                return px;
            }
            finally { rt.Release(); Object.DestroyImmediate(rt); }
        }

        public void Dispose() { if (Go) Object.DestroyImmediate(Go); }
    }

    /// <summary>A consumer's cut set: per state of the mark (off, then on; or off in both: <paramref name="lookOff"/>, a repeatability control) a shot with the garment and one without it,
    /// every other renderer of <paramref name="hide"/> off; covered = differs from that state's reference (any channel by more than 2); cut = covered off, not on.</summary>
    static (int cut, int coverOff, int coverOn, bool[] mask) XCutWith(Func<Color32[]> shot, Renderer r, IEnumerable<Renderer> hide, bool lookOff = false)
    {
        var off = hide.Where(x => x && x != r && !x.forceRenderingOff).ToList();
        foreach (var x in off) x.forceRenderingOff = true;
        bool rOff = r.forceRenderingOff;
        try
        {
            SwitchMark(r, false);
            r.forceRenderingOff = false;
            var plain = shot();
            r.forceRenderingOff = true;
            var refOff = shot();
            SwitchMark(r, !lookOff);
            r.forceRenderingOff = false;
            var marked = shot();
            r.forceRenderingOff = true;
            var refOn = shot();
            var a = DiffMask(plain, refOff);
            var b = DiffMask(marked, refOn);
            int cut = 0, co = 0, cn = 0;
            var mask = new bool[a.Length];
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i]) co++;
                if (b[i]) cn++;
                if (a[i] && !b[i]) { mask[i] = true; cut++; }
            }
            return (cut, co, cn, mask);
        }
        finally
        {
            SwitchMark(r, true);
            r.forceRenderingOff = rOff;
            foreach (var x in off) if (x) x.forceRenderingOff = false;
        }
    }

    /// <summary>(QL5's planar mirror, the lead's ruling after the 01:45 result; the mirror is not compared with a second camera) (i) the mirror shows the cut:
    /// cut px &gt; 0 with the look on and 0 between two unmarked draws; (ii) every cut px was a garment px with the look off (the cut set inside the mirror's cover-off
    /// set, 0 px outside); present: the mirror's cover off &gt; 0.</summary>
    static void XMirrorLines(string id, Func<Color32[]> mirror, Renderer garment, List<Renderer> all)
    {
        var off = all.Where(x => x && x != garment && !x.forceRenderingOff).ToList();
        foreach (var x in off) x.forceRenderingOff = true;
        bool gOff = garment.forceRenderingOff;
        Color32[] plain, refOff, marked, refOn, plain2;
        try
        {
            SwitchMark(garment, false);
            garment.forceRenderingOff = false;
            plain = mirror();
            garment.forceRenderingOff = true;
            refOff = mirror();
            SwitchMark(garment, true);
            garment.forceRenderingOff = false;
            marked = mirror();
            garment.forceRenderingOff = true;
            refOn = mirror();
            // repeatability: the mark off in both draws (the second draw unmarked again)
            SwitchMark(garment, false);
            garment.forceRenderingOff = false;
            plain2 = mirror();
        }
        finally
        {
            SwitchMark(garment, true);
            garment.forceRenderingOff = gOff;
            foreach (var x in off) if (x) x.forceRenderingOff = false;
        }
        var coverOff = DiffMask(plain, refOff);
        var coverOn = DiffMask(marked, refOn);
        var coverLookOff = DiffMask(plain2, refOff);
        // (ii) read from the draws: the px the look takes away (the marked draw shows the reference there and differs from the unmarked draw); each must
        // have been a garment px with the look off (in the cover-off set)
        var changed = DiffMask(marked, plain);
        int co = 0, cn = 0, cut = 0, cutOff = 0, removed = 0, outside = 0;
        for (int i = 0; i < coverOff.Length && i < coverOn.Length && i < coverLookOff.Length && i < changed.Length; i++)
        {
            if (coverOff[i]) co++;
            if (coverOn[i]) cn++;
            if (coverOff[i] && !coverOn[i]) cut++;
            if (coverOff[i] && !coverLookOff[i]) cutOff++;
            if (changed[i] && !coverOn[i]) { removed++; if (!coverOff[i]) outside++; }
        }
        Info($"{id} a planar mirror ({coverOff.Length} px; not compared with a second camera, the lead's ruling): cover off {co}, on {cn}; the cut {cut} px; two unmarked draws {cutOff} px; the px the look takes away {removed}, outside the cover-off set {outside}");
        Check($"{id} a planar mirror (i): the mirror shows the cut ({cut} px > 0 with the look on, {cutOff} between two unmarked draws) (present: the mirror's cover off {co} > 0)",
              co > 0 && cut > 0 && cutOff == 0, $"cover off {co}, on {cn}, cut {cut}, unmarked twice {cutOff}");
        Check($"{id} a planar mirror (ii): every px the look takes away was a garment px with the look off ({outside} of {removed} outside the cover-off set) (present: the mirror's cover off {co} > 0)",
              co > 0 && removed > 0 && outside == 0, $"removed {removed}, outside {outside}");
    }

    /// <summary>The px within 1 px of a mask's boundary (a 3 x 3 neighbourhood holding both values), both sides.</summary>
    static int XBand(bool[] m, int w, int h)
    {
        int n = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool v = m[y * w + x], mixed = false;
                for (int dy = -1; dy <= 1 && !mixed; dy++)
                    for (int dx = -1; dx <= 1 && !mixed; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx >= 0 && yy >= 0 && xx < w && yy < h && m[yy * w + xx] != v) mixed = true;
                    }
                if (mixed) n++;
            }
        return n;
    }

    static Color32[] XDecode(byte[] png)
    {
        var t = new Texture2D(2, 2);
        try { t.LoadImage(png); return t.GetPixels32(); }
        finally { Object.DestroyImmediate(t); }
    }

    static Color32[] XWithSkin(Func<Color32[]> f)
    {
        var turned = new List<SkinnedMeshRenderer>();
        foreach (var s in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (s && !s.forceMatrixRecalculationPerRender) { s.forceMatrixRecalculationPerRender = true; turned.Add(s); }
        try { return f(); }
        finally { foreach (var s in turned) if (s) s.forceMatrixRecalculationPerRender = false; }
    }

    /// <summary>One QL5 consumer against its camera: the two cut sets, the band, the footprint line and the repeatability line.</summary>
    static void XConsumer(string id, string what, Func<Color32[]> consumer, Func<Color32[]> camera, int w, int h, Renderer garment, List<Renderer> all)
    {
        var c = XCutWith(consumer, garment, all);
        var k = XCutWith(camera, garment, all);
        var z = XCutWith(consumer, garment, all, true);
        int band = k.mask.Length == w * h ? XBand(k.mask, w, h) : -1;
        int diff = Math.Abs(c.cut - k.cut);
        Info($"{id} {what} ({w} x {h}): the consumer's cut {c.cut} px (cover off {c.coverOff}, on {c.coverOn}); the camera's cut {k.cut} px (cover off {k.coverOff}, on {k.coverOn}), its boundary band {band} px; two unmarked draws: {z.cut} px");
        Check($"{id} {what}: the cut set's count is the camera's within the anti-aliasing footprint (|{c.cut} - {k.cut}| = {diff} <= {band}) (present: cut px {c.cut} > 0, the camera's {k.cut} > 0)",
              c.cut > 0 && k.cut > 0 && band >= 0 && diff <= band && c.coverOff > 0, $"consumer {c.cut}, camera {k.cut}, band {band}");
        Check($"{id} {what}: repeatability: two unmarked draws give 0 cut px ({z.cut})", z.cut == 0 && z.coverOff > 0, $"cover off {z.coverOff}, on {z.coverOn}");
    }

    static void LookR_X4_Consumers()
    {
        Group("QL5", "CaptureService, the character thumbnail (View framing) and a planar mirror show the cut: each consumer's cut count is the camera's within the anti-aliasing footprint (present: cut px > 0; two unmarked draws: 0); the thumbnail's Front framing printed (a named finding: no tear in the default pose)", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!Check("QL5: the production URP asset and a graphics device", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
                if (!MarkDeclared) { Check("QL5: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (Inst(h, br, key) == null) { Check("QL5" + vt + ": the top as cloth", false, "none"); continue; }
                        string err = XFrayedTop(h, br, key, out Vector3 holeAt);
                        var inst = Inst(h, br, key);
                        var row = LookRow(h, br, key);
                        if (!Check($"QL5{vt}: the frayed top (setup; present: operations {inst.TearOperations}, mark {row?.Mark ?? "-"})", err == null && row?.Mark == ClothLook.MarkOn, err)) continue;
                        var smr = inst.Smr;
                        var cr = h.Rt.FindChara(br);
                        var all = cr.Root.GetComponentsInChildren<Renderer>(true).ToList();
                        var (fwd, _) = Axes(h, br);
                        var from = holeAt + fwd * 2.5f;
                        var view = LookCam(h, from, holeAt, 30f);
                        using (var xc = new XCam())
                        {
                            // CaptureService (its default anti-aliasing) against the camera at the same pose and size
                            var req0 = new HS2Next.Screenshots.CaptureRequest { Width = 1280, Height = 720, MaxPixels = HS2Next.Screenshots.CaptureLimits.HardMaxPixels };
                            Info($"QL5{vt}: CaptureService's request: {req0.Width} x {req0.Height}, anti-aliasing {req0.Aa}; the view at the hole's point {V(holeAt)} from 2.5 units in front, fov {F(view.fieldOfView, 1)}");
                            Func<Color32[]> capture = () => XWithSkin(() => XDecode(HS2Next.Screenshots.CaptureService.RenderSync(h.Rt, view, new HS2Next.Screenshots.CaptureRequest
                            {
                                Width = 1280, Height = 720, MaxPixels = HS2Next.Screenshots.CaptureLimits.HardMaxPixels,
                            }).Png));
                            xc.Aim(from, holeAt, view.fieldOfView, view.nearClipPlane, view.farClipPlane);
                            XConsumer("QL5" + vt, "CaptureService", capture, () => xc.Shot(1280, 720), 1280, 720, smr, all);
                            // the character thumbnail, View framing (the character as shown) against the camera at the view's pose, field of view and 504 x 704
                            Func<Color32[]> thumb = () => XWithSkin(() =>
                            {
                                var t = CharaThumbnail.CaptureTexture(cr, CharaThumbnailFraming.View, view, null, out _);
                                try { return t ? t.GetPixels32() : new Color32[ThumbnailCapture.Width * ThumbnailCapture.Height]; }
                                finally { if (t) Object.DestroyImmediate(t); }
                            });
                            xc.Aim(from, holeAt, view.fieldOfView, view.nearClipPlane, view.farClipPlane);
                            XConsumer("QL5" + vt, "the character thumbnail (View framing)", thumb, () => xc.Shot(ThumbnailCapture.Width, ThumbnailCapture.Height), ThumbnailCapture.Width, ThumbnailCapture.Height, smr, all);
                            // the Front framing (printed; the lead's named finding: the default pose suspends the cloth)
                            Func<Color32[]> front = () => XWithSkin(() =>
                            {
                                var t = CharaThumbnail.CaptureTexture(cr, CharaThumbnailFraming.Front, null, null, out _);
                                try { return t ? t.GetPixels32() : new Color32[ThumbnailCapture.Width * ThumbnailCapture.Height]; }
                                finally { if (t) Object.DestroyImmediate(t); }
                            });
                            var fr = XCutWith(front, smr, all);
                            Info($"QL5{vt} the character thumbnail (Front framing; a named finding, expected 0: the default pose suspends the cloth, so its source mesh is drawn unmarked - neither the drape nor the tears show, as since 7.1): cut {fr.cut} px (cover off {fr.coverOff}, on {fr.coverOn}){(fr.cut != 0 ? " - NOT 0: to the lead" : "")}");
                        }
                        // a planar mirror: a puddle in front of her, the hidden camera 10 units in front and 0.5 below the plane looking at the hole's point
                        float floor = cr.Root.transform.position.y - 0.1f;
                        using (var mr = new WetMirrorRig(floor, 1f))
                        using (var vc = new XCam())
                        {
                            var fh = new Vector3(fwd.x, 0f, fwd.z).normalized;
                            var below = new Vector3(holeAt.x, mr.Plane - 0.5f, holeAt.z) + fh * 10f;
                            vc.Cam.fieldOfView = 30f;
                            mr.Place(vc.Cam, holeAt, below);
                            Func<Color32[]> mirror = () => { vc.Shot(1280, 720); return mr.Bytes(); };
                            mirror();
                            Info($"QL5{vt}: the mirror: plane y {F(mr.Plane, 3)}, renders {mr.Renders}, its target {mr.W} x {mr.H} (the hidden camera {mr.TargetW} x {mr.TargetH}, at {V(mr.CameraPosition)})");
                            if (!Check($"QL5{vt}: the mirror renders (setup; present: renders {mr.Renders}, target {mr.W} x {mr.H})", mr.Renders > 0 && mr.W > 0 && mr.H > 0, "no mirror render")) continue;
                            // the lead's ruling after the 01:45 result (a method changed after a result): the test's comparison camera drew nothing of the mirror's
                            // view (cover 0), so the mirror is not compared with a second camera; it gets its own terms
                            XMirrorLines("QL5" + vt, mirror, smr, all);
                        }
                    }
                    finally { h.Dispose(); }
                }
            }
        });
    }

    // ------------------------------------------------------------ QV8: the fringe against M2

    static List<Renderer> XBlendedOf(CharaContext ctx) => ctx.Root.GetComponentsInChildren<Renderer>(false)
        .Where(r => r.enabled && !r.forceRenderingOff && r.sharedMaterials.Any(m => m) && r.sharedMaterials.Where(m => m).All(m => m.renderQueue > 2500)).ToList();

    sealed class XSeedJudge
    {
        public bool Ran;
        public float Block;
        public int Seeded, Miss, Cover;
        public MosaicTest.SeedCount Sc = new MosaicTest.SeedCount();
        public override string ToString() => Ran ? $"block {F(Block, 1)} px, coverage {Cover} px, seeded member px {Seeded}, uncovered (1.5 blocks round them) {Miss} px; {Sc}" : "the wide pass did not run";
    }

    /// <summary>The wide pass's grid and coverage from a debug render, the judge's own seeds on that grid, and the seeded px dilated by 1.5 blocks against the
    /// coverage (MosaicTest's RvWide way; the wide pass's switch restored).</summary>
    static XSeedJudge XJudge(XCam cam, int w, int h, CharaContext ctx)
    {
        var j = new XSeedJudge();
        bool en = MosaicWide.Enabled, dbg = MosaicWide.DebugView;
        try
        {
            MosaicWide.Enabled = true;
            MosaicWide.DebugView = true;
            int e0 = MosaicWideFeature.EnqueuedCount;
            var debug = cam.ShotF(w, h);
            MosaicWide.DebugView = false;
            MosaicWide.Enabled = false;
            if (MosaicWideFeature.EnqueuedCount == e0 || MosaicWideFeature.LastGroups.Count == 0) return j;
            var g = MosaicWideFeature.LastGroups[0];
            j.Ran = true;
            j.Block = g.Block;
            var cov = debug.Select(x => x.r > 0.5f).ToArray();
            j.Cover = cov.Count(x => x);
            j.Sc.Ran = true;
            j.Sc.Block = g.Block;
            var seeded = MosaicTest.SeededPixels(cam.Cam, () => cam.ShotF(w, h), w, h, MosaicSet.StateOf(ctx).Members, XBlendedOf(ctx), g.Block, g.Anchor, j.Sc, null, m => MosaicTest.SurfaceBySpec(m, ctx));
            j.Seeded = seeded.Count(x => x);
            float B = g.Block;
            int ir = Mathf.CeilToInt(1.5f * B);
            float r2 = 1.5f * B * 1.5f * B;
            var seen = (bool[])cov.Clone();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!seeded[y * w + x]) continue;
                    for (int dy = -ir; dy <= ir; dy++)
                        for (int dx = -ir; dx <= ir; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx < 0 || yy < 0 || xx >= w || yy >= h || dx * dx + dy * dy > r2) continue;
                            if (!seen[yy * w + xx]) { j.Miss++; seen[yy * w + xx] = true; }
                        }
                }
            return j;
        }
        finally { MosaicWide.Enabled = en; MosaicWide.DebugView = dbg; }
    }

    static void LookR_X5_Fringe()
    {
        Group("QV8", "the fringe against M2: a frayed tear across o_mnpb's region; every block the judge seeds by 0.25 is covered by the wide pass, at «Bold» and at the widest «Fray width»; control: the look off, the judge's visible member count is lower", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!Check("QV8: the production URP asset and a graphics device", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
                if (!MarkDeclared) { Check("QV8: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                var user = ExecuteOptions.From(CommandSource.User);
                const int W = 960, H = 540;
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(3), MaskedBottom);
                    try
                    {
                        if (keys == null) continue;
                        var key = keys[0];
                        var ctx = h.Rt.FindChara(br).Context;
                        var c = MosaicTest.UndressRegionCentre(ctx);
                        if (!Check($"QV8{vt}: the member o_mnpb (setup)", c != null, "none")) continue;
                        var x = Here(h, br, key);
                        var kept = KeptParticles(h, br, key);
                        var (_, right) = Axes(h, br);
                        int p = LookNearestKept(x, kept, c.Value);
                        var stroke = SurfaceLine(x, kept, x[p] - right * 0.4f, x[p] + right * 0.4f, 6);
                        var run = Wait(h, h.Ops.UndressTear(br, MaskedBottom, key.Renderer, stroke, null, user), "cloth.tear");
                        h.Frames(WalkFrames);
                        h.Rt.ApplyNow();
                        HideAccessories(h, br);
                        var row = LookRow(h, br, key);
                        if (!Check($"QV8{vt}: the frayed tear over the region (setup; present: operations {Inst(h, br, key)?.TearOperations}, {F(Vector3.Distance(x[p], c.Value), 3)} from its centre, mark {row?.Mark ?? "-"})",
                                   run.ErrorCode == null && (Inst(h, br, key)?.TearOperations ?? 0) >= 1 && row?.Mark == ClothLook.MarkOn, $"{run.ErrorCode} {run.Error}")) continue;
                        var lv = MosaicTest.UndressRender.LocalView(ctx);
                        var n = (ctx.BodyBones["cf_J_Hips"].rotation * lv).normalized;
                        using (var cam = new XCam(true))
                        {
                            cam.Aim(c.Value + n * 1.2f, c.Value, 30f, 0.05f, 500f);
                            var bold = XJudge(cam, W, H, ctx);
                            Info($"QV8{vt} «Bold» (fray width {F(LookRow(h, br, key)?.Values?.FrayWidth ?? -1f, 3)}): {bold}");
                            Check($"QV8{vt} «Bold»: every block the judge seeds is covered (uncovered {bold.Miss} px) (present: seeds {bold.Sc.Seeds} >= 1, visible member px {bold.Sc.Visible} > 0)",
                                  bold.Ran && bold.Sc.Seeds >= 1 && bold.Sc.Visible > 0 && bold.Miss == 0, bold.ToString());
                            string e1 = LookValues(h, br, key, new { frayWidth = ClothValues.MaxFrayWidth });
                            h.Frames(2); HideAccessories(h, br);
                            var wide = XJudge(cam, W, H, ctx);
                            Info($"QV8{vt} the widest «Fray width» ({F(LookRow(h, br, key)?.Values?.FrayWidth ?? -1f, 3)}{(e1 == null ? "" : ", refused: " + e1)}): {wide}");
                            Check($"QV8{vt} the widest «Fray width»: every block the judge seeds is covered (uncovered {wide.Miss} px) (present: seeds {wide.Sc.Seeds} >= 1, visible member px {wide.Sc.Visible} > 0)",
                                  e1 == null && wide.Ran && wide.Sc.Seeds >= 1 && wide.Sc.Visible > 0 && wide.Miss == 0, wide.ToString());
                            string e2 = LookValues(h, br, key, new { look = false });
                            h.Frames(2); HideAccessories(h, br);
                            var off = XJudge(cam, W, H, ctx);
                            Info($"QV8{vt} the look off (mark {LookRow(h, br, key)?.Mark ?? "none"}{(e2 == null ? "" : ", refused: " + e2)}): {off}");
                            Check($"QV8{vt}: control: with the look off the cloth hides more of the member: the judge's visible member px {off.Sc.Visible} < {bold.Sc.Visible} at «Bold» (the widest {wide.Sc.Visible}); the look off's seeds covered too (uncovered {off.Miss})",
                                  e2 == null && off.Ran && off.Sc.Visible < bold.Sc.Visible && off.Miss == 0, off.ToString());
                        }
                    }
                    finally { h.Dispose(); }
                }
            }
        });
    }

    // ------------------------------------------------------------ QE4d: the flapped hole drawn

    static readonly (string name, bool trial, string part, string renderer, bool panel)[] XQe4Fixtures =
    {
        ("BR-Chan's top", false, "clothes:top", TopRenderer, false),
        ("the trial skirt", true, "clothes:bottom", null, false),
        ("the trial skirt", true, "clothes:bottom", null, true),
    };

    static void LookR_X6_Tongues()
    {
        Group("QE4d", "QE4 drawn: a heavy set's flapped hole from 1.0 unit out along its axis: (a) the drawn cut set > 0; (b) the tongues' visible px > 0; (c) no tongue px behind the body's depth by more than 0.02 (present: tongue grid px > 0)", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!Check("QE4d: the production URP asset and a graphics device", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
                if (!MarkDeclared) { Check("QE4d: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                foreach (var fx in XQe4Fixtures)
                {
                    string vt = Vt(fx.panel);
                    string id = $"QE4d{vt} {fx.name}";
                    var (h, k, key) = DmTarget(false, fx.trial, fx.part, fx.renderer, fx.panel);
                    try
                    {
                        if (key.Renderer == null || Inst(h, k, key) == null)
                        {
                            if (fx.trial) { Warn($"development input absent: {fx.name}{vt}; QE4d not read there"); continue; }
                            Check(id + ": the garment as cloth (setup)", false, "none");
                            continue;
                        }
                        HideAccessories(h, k);
                        var run = DmClick(h, k, key, ClothDamage.Heavy, DmSeedA, out var r, out _);
                        var q = run?.Session?.Quick;
                        var fh = q?.Ops.FirstOrDefault(o => o.Kind == "hole" && o.Made && o.Flaps > 0);
                        var tongue = new HashSet<int>();
                        if (fh != null) foreach (var t in fh.FlapTongues) foreach (int pp in t) tongue.Add(pp);
                        Info($"{id}: {DmText(q)}");
                        if (!Check($"{id}: the heavy set's flapped hole (setup; present: tongues {fh?.Flaps ?? 0} >= 3, tongue particles {tongue.Count})", r.Ok && run?.ErrorCode == null && fh != null && fh.Flaps >= 3 && tongue.Count > 0,
                                   $"{r.Code} {run?.ErrorCode} {run?.Error}; {(q?.NoFlapPlace == true ? q.NoFlapText : "")}")) continue;
                        HideAccessories(h, k);
                        var inst = Inst(h, k, key);
                        var smr = inst.Smr;
                        var kept = KeptParticles(h, k, key);
                        var ctx = h.Rt.FindChara(k).Context;
                        var body = ctx.BodyRenderer;
                        var all = h.Rt.FindChara(k).Root.GetComponentsInChildren<Renderer>(true).ToList();
                        var axis = fh.Axis.normalized;
                        var from = fh.At + axis * 1.0f;
                        DepthCut dc;
                        float[] gpuAll, gpuBody;
                        Camera cam;
                        bool recAll;
                        using (var rig = new LookDepthRig())
                        {
                            dc = DepthCutAt(rig, inst, kept, all, from, fh.At);
                            rig.Aim(from, fh.At);
                            gpuAll = rig.Render(out recAll);
                            gpuBody = DepthWith(rig, all, body, false);
                            for (int i = 0; i < gpuAll.Length; i++) gpuAll[i] = rig.Eye(gpuAll[i]);
                            for (int i = 0; i < gpuBody.Length; i++) gpuBody[i] = rig.Eye(gpuBody[i]);
                            cam = rig.Cam;
                            var cnt = XTongueCount(cam, inst, tongue, gpuAll, gpuBody, 2, fh.At, axis, fh.Radius);
                            Info($"{id}: the hole at {V(fh.At)} r {F(fh.Radius, 3)}, k {fh.Flaps}, axis {V(axis)}; the view 1.0 unit out along it: {dc}; tongues: {cnt}");
                            Check($"{id} (a): the drawn cut set by depth ({dc.Cut} px > 0) (present: cover off {dc.CoverOff} px)", dc.Recorded && dc.Cut > 0, dc.ToString());
                            Check($"{id} (b): the tongues' visible px from outside ({cnt.Visible} > 0; the CPU's nearest face tongue cloth, the GPU's depth with every renderer shown on it within 0.01; rows {(cnt.Flip ? "flipped" : "direct")})", recAll && cnt.Visible > 0, cnt.ToString());
                            Check($"{id} (c): no tongue px behind the body by more than 0.02 ({cnt.Behind02}; over 0.005: {cnt.Behind005}, information) (present: tongue grid px {cnt.TonguePx} > 0, the body behind {cnt.WithBody})", cnt.TonguePx > 0 && cnt.Behind02 == 0, cnt.ToString());
                        }
                    }
                    finally { h?.Dispose(); }
                }
            }
        });
    }

    sealed class XTongues
    {
        public int Samples, GarmentPx, TonguePx, Visible, VisibleWhole, WithBody, Behind02, Behind005, Agree;
        public bool Flip;
        public override string ToString() => $"grid {Samples} px: garment {GarmentPx}, tongue cloth nearest {Visible} visible (the GPU agrees; of them on a triangle with all three corners on the tongues {VisibleWhole}), tongue triangles hit {TonguePx} (the body behind {WithBody}; tongue farther than the body by > 0.02 {Behind02}, > 0.005 {Behind005}); the GPU's depth on the CPU's garment face within 0.01 on {Agree} ({(Flip ? "flipped" : "direct")} rows)";
    }

    /// <summary>
    /// On a grid of <paramref name="step"/> px: the CPU's nearest garment triangle (BakeMesh now) and nearest tongue triangle (all three corners' particles in
    /// <paramref name="tongue"/>) per ray, against the GPU's eye depth with every renderer shown and with the body alone (rows direct or flipped, whichever agrees more
    /// on the garment's px). A nearest hit is tongue cloth when its triangle has all three corners on <paramref name="tongue"/>, or holds one of its particles and the
    /// hit lies inside the hole's circle (closer than <paramref name="radius"/> to the line through <paramref name="centre"/> along <paramref name="axis"/>): the hole
    /// took every other triangle there.
    /// </summary>
    static XTongues XTongueCount(Camera cam, ClothInstance inst, HashSet<int> tongue, float[] gpuAll, float[] gpuBody, int step, Vector3 centre, Vector3 axis, float radius)
    {
        var o = new XTongues();
        int gw = LookW / step, gh = LookH / step;
        var eyeG = new float[gw * gh];
        var eyeT = new float[gw * gh];
        var isT = new bool[gw * gh];
        var isCloth = new bool[gw * gh];
        var ax = axis.normalized;
        bool InCircle(Vector3 p)
        {
            var d = p - centre;
            return (d - Vector3.Dot(d, ax) * ax).sqrMagnitude < radius * radius;
        }
        var rays = new Ray[gw * gh];
        for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                int px = x * step + step / 2, py = y * step + step / 2;
                rays[y * gw + x] = cam.ViewportPointToRay(new Vector3((px + 0.5f) / LookW, (py + 0.5f) / LookH, 0f));
                eyeG[y * gw + x] = float.PositiveInfinity; eyeT[y * gw + x] = float.PositiveInfinity;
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
            bool T(int v) { if (v >= m) v -= m; return v < rp.Length && rp[v] >= 0 && tongue.Contains(rp[v]); }
            var co = cam.transform.position; var cf = cam.transform.forward;
            float near = cam.nearClipPlane;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                if (vp[a].z <= near && vp[b].z <= near && vp[c].z <= near) continue;
                int x0 = 0, x1 = gw - 1, y0 = 0, y1 = gh - 1;
                if (vp[a].z > near && vp[b].z > near && vp[c].z > near)
                {
                    float minx = Math.Min(vp[a].x, Math.Min(vp[b].x, vp[c].x)), maxx = Math.Max(vp[a].x, Math.Max(vp[b].x, vp[c].x));
                    float miny = Math.Min(vp[a].y, Math.Min(vp[b].y, vp[c].y)), maxy = Math.Max(vp[a].y, Math.Max(vp[b].y, vp[c].y));
                    x0 = Math.Max(0, (int)Math.Floor(minx * LookW / step) - 1); x1 = Math.Min(gw - 1, (int)Math.Ceiling(maxx * LookW / step) + 1);
                    y0 = Math.Max(0, (int)Math.Floor(miny * LookH / step) - 1); y1 = Math.Min(gh - 1, (int)Math.Ceiling(maxy * LookH / step) + 1);
                    if (x0 > x1 || y0 > y1) continue;
                }
                bool ta = T(a), tb = T(b), tc = T(c);
                bool tt = ta && tb && tc, tany = ta || tb || tc;
                var A = wv[a]; var B = wv[b]; var C = wv[c];
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int k = y * gw + x;
                        var ray = rays[k];
                        if (!RayTri(ray.origin, ray.direction, A, B, C, out float hit)) continue;
                        var at = ray.origin + ray.direction * hit;
                        float e = Vector3.Dot(at - co, cf);
                        if (e <= near) continue;
                        if (e < eyeG[k]) { eyeG[k] = e; isT[k] = tt; isCloth[k] = tany && InCircle(at); }
                        if (tt && e < eyeT[k]) eyeT[k] = e;
                    }
            }
        }
        finally { Object.DestroyImmediate(baked); }
        o.Samples = gw * gh;
        // the rows' order: the one in which the GPU's depth agrees more with the CPU's garment faces
        int direct = 0, flip = 0;
        for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                int k = y * gw + x;
                if (float.IsInfinity(eyeG[k])) continue;
                int px = x * step + step / 2, py = y * step + step / 2;
                if (Math.Abs(gpuAll[py * LookW + px] - eyeG[k]) <= 0.01f) direct++;
                if (Math.Abs(gpuAll[(LookH - 1 - py) * LookW + px] - eyeG[k]) <= 0.01f) flip++;
            }
        o.Flip = flip > direct;
        o.Agree = Math.Max(direct, flip);
        for (int y = 0; y < gh; y++)
            for (int x = 0; x < gw; x++)
            {
                int k = y * gw + x;
                int px = x * step + step / 2, py = y * step + step / 2;
                int gi = (o.Flip ? (LookH - 1 - py) : py) * LookW + px;
                if (!float.IsInfinity(eyeG[k]))
                {
                    o.GarmentPx++;
                    bool agrees = Math.Abs(gpuAll[gi] - eyeG[k]) <= 0.01f;
                    if ((isT[k] || isCloth[k]) && agrees) o.Visible++;
                    if (isT[k] && agrees) o.VisibleWhole++;
                }
                if (float.IsInfinity(eyeT[k])) continue;
                o.TonguePx++;
                float eb = gpuBody[gi];
                if (!(eb < 0.999f * cam.farClipPlane)) continue;   // no body at this px (the far plane)
                o.WithBody++;
                if (eyeT[k] > eb + 0.02f) o.Behind02++;
                if (eyeT[k] > eb + 0.005f) o.Behind005++;
            }
        return o;
    }
}
