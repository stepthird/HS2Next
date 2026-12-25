// TearLookTest.render (Phase 7.3a, package R's rows written by agent Re, 17.2): graphics parts LookR_X2, LookR_X3 (TearLookTest.RunRender,
// -syncShaders, the production URP asset), images in memory only and judged by numbers; nothing is written as an image. Both variants (the plain use at the origin;
// the panel's «Make cloth» with the root at (0, 10, 0)).
//   QL6  the wet film (WetFilm, a stain over her torn, frayed top through wet.attach and a full spread): the film draws nothing over a pixel the look cut and keeps
//        drawing elsewhere (present: film px > 0); control: the film with the mark off draws on cut pixels; a wet unbind (wet.dry) leaves the mark and the cut
//        (the bar after the 00:10 probe, the lead's ruling: 0 film px over the cut beyond 1 px of its boundary, those within at most 2 % of the boundary band;
//        its 2 % term missed at 1.25 units (the 00:35 run), restated by the lead: (i) no film px over the cut farther than 1 px from its boundary at 5 and 2.5
//        units, 2 px at 1.25 units; (ii) those within printed with their share of that band, no bar; tried first on a garment not read before at 1.25 units,
//        the trial skirt; the film shader's surface offset printed once, for the named finding)
//   QL1h QL1's half on a real garment: BR-Chan's top with a heavy damage set (85 %, R3's seed A); each pass drawn alone through a renderer list into float targets
//        (UniversalForward, DepthOnly, DepthNormals, MotionVectors) with a backstop quad behind: the same set of cut pixels as the colour pass (0 px differ)
//        (present: the look's cut px >= 1,000); control: with the mark off the look cuts 0 px in every pass
//        (the probe fixed after the 23:55 result by the lead's ruling: the quad's own colour as the backstop, the list's drawn px and the camera's own render printed,
//        a sanity shot of the same view through the capture service; QL6 gained its locating probe, print only)
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static partial class UndressTest
{
    // ------------------------------------------------------------ QL6: the wet film

    /// <summary>The live wet film renderer of a garment renderer (under the wet part's root), or null.</summary>
    static SkinnedMeshRenderer XFilmOf(Host h, string k, Renderer garment)
    {
        var rig = h.Rt.GetPart<WetPart>()?.RigOf(k);
        if (rig == null || !garment) return null;
        foreach (var s in rig.Slots.Values)
            if (s.Film != null && s.Target?.Renderer == garment && s.Film.Renderer) return s.Film.Renderer;
        return null;
    }

    /// <summary>The pixels a renderer draws over the rest (shown against hidden), every renderer of <paramref name="hide"/> but <paramref name="keep"/> off.</summary>
    static bool[] XDrawn(Host h, Renderer r, IEnumerable<Renderer> hide, IEnumerable<Renderer> keep, Vector3 from, Vector3 at)
    {
        var keepSet = new HashSet<Renderer>(keep);
        var off = hide.Where(x => x && x != r && !keepSet.Contains(x) && !x.forceRenderingOff).ToList();
        foreach (var x in off) x.forceRenderingOff = true;
        bool rOff = r.forceRenderingOff;
        try
        {
            var cam = LookCam(h, from, at, 30f);
            r.forceRenderingOff = false;
            var with = LookShot(h, cam);
            r.forceRenderingOff = true;
            var without = LookShot(h, cam);
            return DiffMask(with, without);
        }
        finally
        {
            r.forceRenderingOff = rOff;
            foreach (var x in off) if (x) x.forceRenderingOff = false;
        }
    }

    /// <summary>
    /// (QL6's locating probe, print only; the lead's ruling after the 23:55 result) The film's px over the cut set located: within 1 px of the cut set's
    /// boundary or not; inside the small holes' projected discs (the hole's rest centre found on the copy by channel 6, where that vertex is drawn now, the radius
    /// x 1.5 + 2 px) or not; and the film material's mark, look vectors and hole texture against the garment's materials.
    /// </summary>
    static string XFilmProbe(Host h, string k, ClothGarmentKey key, SkinnedMeshRenderer smr, SkinnedMeshRenderer film, bool[] filmOn, bool[] cut, Vector3 from, Vector3 at)
    {
        const int W = 1280, H = 720;
        var sb = new System.Text.StringBuilder();
        // the boundary band of the cut set
        int over = 0, inBand = 0, inDisc = 0, both = 0;
        var band = new bool[cut.Length];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                bool v = cut[y * W + x], mixed = false;
                for (int dy = -1; dy <= 1 && !mixed; dy++)
                    for (int dx = -1; dx <= 1 && !mixed; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx >= 0 && yy >= 0 && xx < W && yy < H && cut[yy * W + xx] != v) mixed = true;
                    }
                band[y * W + x] = mixed;
            }
        // the small holes' discs on the image (the capture's projection: the view's field of view at 1280 x 720)
        var row = LookRow(h, k, key);
        var discs = new List<(Vector2 c, float r, string text)>();
        var ch = Channel6(smr.sharedMesh);
        var baked = new Mesh();
        try
        {
            smr.BakeMesh(baked, true);
            var lv = baked.vertices;
            var toWorld = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
            var view = Matrix4x4.TRS(from, Quaternion.LookRotation(at - from, Vector3.up), Vector3.one).inverse;
            view = Matrix4x4.Scale(new Vector3(1, 1, -1)) * view;
            var proj = Matrix4x4.Perspective(30f, (float)W / H, 0.3f, 1000f);
            foreach (var hole in row?.Holes ?? new List<ClothSmallHole>())
            {
                int best = -1; float bd = float.PositiveInfinity;
                for (int v = 0; ch != null && v < ch.Length / 4 && v < lv.Length; v++)
                {
                    float dx = ch[4 * v] - hole.At.X, dy = ch[4 * v + 1] - hole.At.Y, dz = ch[4 * v + 2] - hole.At.Z, d = dx * dx + dy * dy + dz * dz;
                    if (d < bd) { bd = d; best = v; }
                }
                if (best < 0) continue;
                var wp = toWorld.MultiplyPoint3x4(lv[best]);
                var vp = view.MultiplyPoint(wp);
                var cp = proj * new Vector4(vp.x, vp.y, vp.z, 1f);
                if (cp.w <= 1e-6f) { discs.Add((Vector2.zero, 0f, $"hole r {G(hole.R)} behind the camera")); continue; }
                var px = new Vector2((cp.x / cp.w * 0.5f + 0.5f) * W, (cp.y / cp.w * 0.5f + 0.5f) * H);
                float ppu = H / (2f * Mathf.Max(-vp.z, 1e-4f) * Mathf.Tan(15f * Mathf.Deg2Rad));
                float rpx = hole.R * ppu * 1.5f + 2f;
                discs.Add((px, rpx, $"hole r {G(hole.R)} (its vertex {Mathf.Sqrt(bd):F4} from the centre) at px ({px.x:F0}, {px.y:F0}), disc {rpx:F1} px"));
            }
        }
        finally { Object.DestroyImmediate(baked); }
        int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1;
        for (int i = 0; i < cut.Length; i++)
        {
            if (!(cut[i] && filmOn[i])) continue;
            over++;
            int x = i % W, y = i / W;
            bool b = band[i], d = discs.Any(q => q.r > 0 && (new Vector2(x + 0.5f, y + 0.5f) - q.c).sqrMagnitude <= q.r * q.r);
            if (b) inBand++;
            if (d) inDisc++;
            if (b && d) both++;
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
        }
        sb.Append($"the film's px over the cut {over}: within 1 px of the cut set's boundary {inBand}, inside a small hole's disc {inDisc} (both {both}), neither {over - inBand - inDisc + both}");
        if (maxX >= 0) sb.Append($" (their box x {minX}-{maxX}, y {minY}-{maxY})");
        sb.Append("; small holes: ").Append(discs.Count == 0 ? "none" : string.Join("; ", discs.Select(q => q.text)));
        // the materials
        WetFilm wf = null;
        var rig = h.Rt.GetPart<WetPart>()?.RigOf(k);
        if (rig != null) foreach (var s in rig.Slots.Values) if (s.Film != null && s.Film.Renderer == film) wf = s.Film;
        string M(Material m)
        {
            if (!m) return "none";
            var kw = ClothLook.KeywordOf(m);
            string tex = m.HasProperty(ClothLook.PropertyPrefix + "HoleTex") ? (m.GetTexture(ClothLook.PropertyPrefix + "HoleTex") is Texture t ? t.name + "#" + t.GetHashCode() : "null") : "no property";
            string vec(string n) => m.HasProperty(ClothLook.PropertyPrefix + n) ? m.GetVector(ClothLook.PropertyPrefix + n).ToString("G6") : "no property";
            return $"{m.shader?.name}: mark {(kw.isValid ? (m.IsKeywordEnabled(kw) ? "on" : "off") : "not declared")}, Fray {vec("Fray")}, Rag {vec("Rag")}, Misc {vec("Misc")}, hole texture {tex}";
        }
        var gm = smr.sharedMaterials.FirstOrDefault(m => ClothLook.KeywordOf(m).isValid);
        sb.Append($"; the row: mark {row?.Mark}, holes {row?.Holes.Count}; the garment's material {M(gm)}; the film's material {M(wf?.Material)}");
        return sb.ToString();
    }

    /// <summary>(QL6's bar, restated by the lead after the 00:35 run, a change of the check after a result) The film's px over the cut set: (i) those farther than
    /// <paramref name="reach"/> px from the cut set's boundary must be 0 (1 px at 5 and 2.5 units, 2 px at 1.25 units); (ii) those within it are printed with
    /// their share of the boundary band of that width, no bar.</summary>
    static void XFilmBarCheck(string id, bool[] filmOn, CutView cut, int film, int reach)
    {
        const int W = 1280, H = 720;
        int band = 0, within = 0, beyond = 0;
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                bool v = cut.Mask[i], mixed = false;
                for (int dy = -reach; dy <= reach && !mixed; dy++)
                    for (int dx = -reach; dx <= reach && !mixed; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx >= 0 && yy >= 0 && xx < W && yy < H && cut.Mask[yy * W + xx] != v) mixed = true;
                    }
                if (mixed) band++;
                if (!(v && filmOn[i])) continue;
                if (mixed) within++; else beyond++;
            }
        Info($"{id} (ii), printed, no bar: the film px over the cut within {reach} px of its boundary {within} = {F(band > 0 ? 100.0 * within / band : 0.0, 2)} % of that band ({band} px)");
        Check($"{id} (i): no film px over a cut pixel farther than {reach} px from the cut set's boundary ({beyond}) (present: film px {film} > 0, cut px {cut.Cut} > 0)",
              cut.Cut > 0 && film > 0 && beyond == 0, $"beyond {beyond}, within {within}, band {band}; {cut}");
    }

    /// <summary>(QL6, printed once for the finding, the lead's ruling) What the film's shader does to its surface: its material's offset-like properties and
    /// the pass's polygon offset.</summary>
    static string XFilmSurface(Renderer film)
    {
        var m = film ? film.sharedMaterial : null;
        if (!m || !m.shader) return "no material";
        var s = m.shader;
        var words = new List<string>();
        for (int i = 0; i < s.GetPropertyCount(); i++)
        {
            string n = s.GetPropertyName(i);
            if (n.IndexOf("Offset", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Bias", StringComparison.OrdinalIgnoreCase) < 0 &&
                n.IndexOf("Push", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("Inflate", StringComparison.OrdinalIgnoreCase) < 0) continue;
            var t = s.GetPropertyType(i);
            string val = t == ShaderPropertyType.Float || t == ShaderPropertyType.Range ? G(m.GetFloat(n)) : t == ShaderPropertyType.Vector ? m.GetVector(n).ToString("G4") : t.ToString();
            words.Add($"{n} = {val}");
        }
        return $"shader {s.name}, material {m.name}; its offset-like properties: {(words.Count == 0 ? "none" : string.Join(", ", words))} (Hidden_WetFilm.shader's pass draws with 'Offset [_WetFilmOffsetFactor], [_WetFilmOffsetUnits]', a polygon offset in depth)";
    }

    /// <summary>The frayed top of QB1's fixture: a «Tear» stroke on the back, a hole at the front, two small holes; null or why not. (Moved here from
    /// TearLookTest_Rows.cs, unchanged, so this file compiles without it.)</summary>
    static string XFrayedTop(Host h, string br, ClothGarmentKey key, out Vector3 holeAt)
    {
        string err = TearAndHole(h, br, key, out holeAt);
        var inst = Inst(h, br, key);
        if (inst == null) return err ?? "no instance";
        var sp = inst.SourcePositions;
        AddHoles(h, br, key, new[] { ((Vector3)sp[sp.Length / 3], 0.05f), ((Vector3)sp[2 * sp.Length / 3], 0.05f) });
        h.Frames(2);
        return err;
    }

    static int XCount(bool[] m) { int n = 0; if (m != null) foreach (var b in m) if (b) n++; return n; }
    static int XBoth(bool[] a, bool[] b) { int n = 0; if (a != null && b != null) for (int i = 0; i < a.Length && i < b.Length; i++) if (a[i] && b[i]) n++; return n; }

    static void LookR_X2_WetFilm()
    {
        Group("QL6", "the wet film draws nothing over a cut pixel and keeps drawing elsewhere; a wet unbind (wet.dry) does not remove the mark (present: film px > 0)", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!Check("QL6: the production URP asset and a graphics device", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
                if (!MarkDeclared) { Check("QL6: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (Inst(h, br, key) == null) { Check("QL6" + vt + ": the top as cloth", false, "none"); continue; }
                        string err = XFrayedTop(h, br, key, out Vector3 holeAt);
                        var inst = Inst(h, br, key);
                        var row = LookRow(h, br, key);
                        if (!Check($"QL6{vt}: the frayed top (setup; present: operations {inst.TearOperations}, mark {row?.Mark ?? "-"})", err == null && row?.Mark == ClothLook.MarkOn, err)) continue;
                        var smr = inst.Smr;
                        // a stain at the hole's point, spread to its full shape (the stain's own time)
                        var a = h.Ok(new { cmd = "wet.attach", key = br, target = new[] { holeAt.x, holeAt.y, holeAt.z } }, "wet.attach at her top");
                        var block = ((CharaNodeState)h.Rt.Model.Find(br).State).Wet.Clone();
                        var st = block.CurrentStain;
                        if (st != null) st.T = st.Shape.Spread;
                        var ed = h.Session.Commands.Execute(new WetEditCommand(br, block, WetEditCommand.LabelEdit));
                        h.Rt.ApplyNow();
                        h.Frames(4);
                        var film = XFilmOf(h, br, smr);
                        if (!Check($"QL6{vt}: a stain over the top and its film (setup; present: the film {(film ? film.name : "none")}, the stain's time {F(st?.T ?? -1f, 2)})", film && ed.Status == CommandStatus.Ok, Short(h.LastText) + " " + ed)) continue;
                        var (fwd, _) = Axes(h, br);
                        var all = h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).Cast<Renderer>().Concat(new Renderer[] { film }).ToList();
                        var from = holeAt + fwd * 2.5f;
                        // the cut set (the film hidden), the film's pixels over the garment with the mark on, then with the mark off on garment and film (the control)
                        var cut = CutSetAt(h, smr, all, from, holeAt);
                        var filmOn = XDrawn(h, film, all, new Renderer[] { smr }, from, holeAt);
                        SwitchMark(smr, false); WetFilm.RefreshOf(smr);
                        bool[] filmOff;
                        try { filmOff = XDrawn(h, film, all, new Renderer[] { smr }, from, holeAt); }
                        finally { SwitchMark(smr, true); WetFilm.RefreshOf(smr); }
                        int fOn = XCount(filmOn), fOff = XCount(filmOff), overCut = XBoth(filmOn, cut.Mask), offOverCut = XBoth(filmOff, cut.Mask);
                        Info($"QL6{vt}: the view at the hole's point {V(holeAt)} from 2.5 units in front: the garment's cut set {cut}; the film draws {fOn} px with the mark on ({overCut} of them on cut px), {fOff} px with the mark off ({offOverCut} on the cut px)");
                        Info($"QL6{vt} probe (print, the lead's ruling after the 23:55 result): {XFilmProbe(h, br, key, smr, film, filmOn, cut.Mask, from, holeAt)}");
                        // the lead's bar restated after the 00:35 run (a change of the check after a result; the 2 % term of 00:13 missed at 1.25 units): (i) no film px
                        // over the cut farther than 1 px from its boundary at 5 and 2.5 units, 2 px at 1.25 units; (ii) those within printed with their share, no bar;
                        // tried first on a garment not read before (below)
                        if (!panel) Info($"QL6: the film's surface (printed once, for the finding): {XFilmSurface(film)}");
                        XFilmBarCheck($"QL6{vt} at 2.5 units", filmOn, cut, fOn, 1);
                        Check($"QL6{vt}: control: the film with the mark off draws on the cut pixels ({offOverCut} px > 0)", offOverCut > 0, $"film off {fOff}, over the cut {offOverCut}");
                        foreach (var (d, reach) in new[] { (5f, 1), (1.25f, 2) })
                        {
                            var fromD = holeAt + fwd * d;
                            var cutD = CutSetAt(h, smr, all, fromD, holeAt);
                            var filmD = XDrawn(h, film, all, new Renderer[] { smr }, fromD, holeAt);
                            XFilmBarCheck($"QL6{vt} at {F(d, 2)} units", filmD, cutD, XCount(filmD), reach);
                        }
                        // a wet unbind: the stain dried; the garment keeps its mark and its cut
                        h.Ok(new { cmd = "wet.dry", key = br }, "wet.dry");
                        h.Rt.ApplyNow();
                        h.Frames(4);
                        var (m1, _) = MarkState(smr, null);
                        var film1 = XFilmOf(h, br, smr);
                        var cut1 = CutSetAt(h, smr, h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).ToList(), from, holeAt);
                        Check($"QL6{vt}: a wet unbind (wet.dry) leaves the mark ({m1} marked, row {LookRow(h, br, key)?.Mark ?? "none"}) and the cut ({cut1.Cut} px) (present: the film after it {(film1 ? (film1.enabled ? "drawn" : "off") : "gone")}, before {fOn} px)",
                              m1 > 0 && LookRow(h, br, key)?.Mark == ClothLook.MarkOn && cut1.Cut > 0, $"{cut1}");
                    }
                    finally { h.Dispose(); }
                }
                // the restated bar's trial on a garment not read before (the lead's ruling after the 00:35 run): the trial skirt, plain, at 1.25 units; (i) with
                // 2 px must hold there (BR-Chan's lower top, the first candidate of the 00:49 run, was dropped by the lead's ruling after it: the stain's ray
                // meets nothing on the character there, and the refused wet.attach wrote a FAIL)
                bool tried = false, absent = false;
                foreach (var (name, trial, part, rnd) in new[] { ("the trial skirt", true, "clothes:bottom", (string)null) })
                {
                    if (tried) break;
                    var (h, k, key) = DmTarget(false, trial, part, rnd, false);
                    try
                    {
                        if (key.Renderer == null) { absent = true; Warn($"development input absent: {name}; QL6's trial not read there"); continue; }
                        if (Inst(h, k, key) == null) { Info($"QL6T {name}: not made cloth (skipped)"); continue; }
                        string err = XFrayedTop(h, k, key, out Vector3 holeAt);
                        var row = LookRow(h, k, key);
                        if (err != null || row?.Mark != ClothLook.MarkOn) { Info($"QL6T {name}: no frayed hole ({err}; mark {row?.Mark ?? "-"}) (skipped)"); continue; }
                        var smr = Inst(h, k, key).Smr;
                        h.Ok(new { cmd = "wet.attach", key = k, target = new[] { holeAt.x, holeAt.y, holeAt.z } }, "wet.attach at the trial garment");
                        var block = ((CharaNodeState)h.Rt.Model.Find(k).State).Wet.Clone();
                        var st = block.CurrentStain;
                        if (st != null) st.T = st.Shape.Spread;
                        h.Session.Commands.Execute(new WetEditCommand(k, block, WetEditCommand.LabelEdit));
                        h.Rt.ApplyNow();
                        h.Frames(4);
                        var film = XFilmOf(h, k, smr);
                        if (!film) { Info($"QL6T {name}: the stain made no film on this garment (skipped)"); continue; }
                        var (fwd, _) = Axes(h, k);
                        var all = h.Rt.FindChara(k).Root.GetComponentsInChildren<Renderer>(true).Cast<Renderer>().Concat(new Renderer[] { film }).ToList();
                        var from = holeAt + fwd * 1.25f;
                        var cut = CutSetAt(h, smr, all, from, holeAt);
                        if (cut.Cut <= 0) { Info($"QL6T {name}: the measure reads no cut px at 1.25 units ({cut}) (skipped)"); continue; }
                        var filmOn = XDrawn(h, film, all, new Renderer[] { smr }, from, holeAt);
                        tried = true;
                        Info($"QL6T {name}: the view at the hole's point {V(holeAt)} from 1.25 units in front: the cut set {cut}");
                        XFilmBarCheck($"QL6T {name} at 1.25 units (the case not read before the restated bar)", filmOn, cut, XCount(filmOn), 2);
                    }
                    finally { h.Dispose(); }
                }
                if (!tried && !absent) Check("QL6T: a garment not read before on which the fixture, the film and the cut read (present)", false, "not the trial skirt");
            }
        });
    }

    // ------------------------------------------------------------ QL1h: every pass alone on a real garment

    /// <summary>Draws the renderers of one layer with one LightMode through a renderer list into float colour and depth targets cleared to (1, 1, 1, 0) and far,
    /// with a backstop quad behind the garment (after the list; before it for a blended colour pass): the quad shows where the pass wrote no depth.</summary>
    sealed class XPassProbe : ScriptableRenderPass
    {
        public string Tag = "UniversalForward";
        public bool BackstopFirst;
        public int Mask;
        public RTHandle Color, Depth;
        public Mesh Quad; public Matrix4x4 QuadMatrix; public Material QuadMat;
        public bool Recorded;

        sealed class Data { public RendererListHandle List; public Mesh Quad; public Matrix4x4 M; public Material Mat; public bool First; }

        public XPassProbe() { renderPassEvent = RenderPassEvent.AfterRenderingTransparents; }

        public override void RecordRenderGraph(RenderGraph rg, ContextContainer frame)
        {
            var cam = frame.Get<UniversalCameraData>();
            var rd = frame.Get<UniversalRenderingData>();
            var ld = frame.Get<UniversalLightData>();
            var ds = RenderingUtils.CreateDrawingSettings(new ShaderTagId(Tag), rd, cam, ld, SortingCriteria.CommonOpaque);
            ds.perObjectData |= PerObjectData.MotionVectors;
            var fs = new FilteringSettings(RenderQueueRange.all, Mask);
            var color = rg.ImportTexture(Color);
            var depth = rg.ImportTexture(Depth);
            using (var b = rg.AddRasterRenderPass<Data>("TearLook Re pass probe " + Tag, out var d))
            {
                d.List = rg.CreateRendererList(new RendererListParams(rd.cullResults, ds, fs));
                d.Quad = Quad; d.M = QuadMatrix; d.Mat = QuadMat; d.First = BackstopFirst;
                b.UseRendererList(d.List);
                b.SetRenderAttachment(color, 0, AccessFlags.Write);
                b.SetRenderAttachmentDepth(depth, AccessFlags.Write);
                b.AllowPassCulling(false);
                b.AllowGlobalStateModification(true);
                b.UseAllGlobalTextures(true);
                b.SetRenderFunc(static (Data d, RasterGraphContext ctx) =>
                {
                    ctx.cmd.ClearRenderTarget(true, true, new Color(1, 1, 1, 0));
                    if (d.First) ctx.cmd.DrawMesh(d.Quad, d.M, d.Mat, 0, 0);
                    ctx.cmd.DrawRendererList(d.List);
                    if (!d.First) ctx.cmd.DrawMesh(d.Quad, d.M, d.Mat, 0, 0);
                });
            }
            Recorded = true;
        }
    }

    /// <summary>A camera of its own culling one free layer, its float targets, the backstop quad and its material (QL1h).</summary>
    sealed class XPassRig : IDisposable
    {
        public const int W = 1280, H = 720;
        public readonly GameObject Go;
        public readonly Camera Cam;
        public readonly int Layer;
        readonly RenderTexture camTarget, color, depth;
        readonly RTHandle hColor, hDepth;
        readonly Mesh quad;
        readonly Material quadMat;
        XPassProbe probe;

        public XPassRig(int layer)
        {
            Layer = layer;
            Go = new GameObject("tearlook.re.passes");
            Cam = Go.AddComponent<Camera>();
            Cam.enabled = false; Cam.nearClipPlane = 0.05f; Cam.farClipPlane = 500f; Cam.fieldOfView = 30f; Cam.aspect = (float)W / H;
            Cam.cullingMask = 1 << layer; Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = UnityEngine.Color.clear; Cam.allowMSAA = false; Cam.allowHDR = true;
            var cd = Cam.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = false; cd.antialiasing = AntialiasingMode.None; cd.renderShadows = false; cd.requiresDepthOption = CameraOverrideOption.On;
            camTarget = new RenderTexture(new RenderTextureDescriptor(W, H, GraphicsFormat.R32G32B32A32_SFloat, GraphicsFormat.D32_SFloat_S8_UInt));
            camTarget.Create();
            Cam.targetTexture = camTarget;
            color = new RenderTexture(new RenderTextureDescriptor(W, H, GraphicsFormat.R32G32B32A32_SFloat, GraphicsFormat.None)); color.Create();
            depth = new RenderTexture(new RenderTextureDescriptor(W, H, GraphicsFormat.None, GraphicsFormat.D32_SFloat)); depth.Create();
            hColor = RTHandles.Alloc(color); hDepth = RTHandles.Alloc(depth);
            quad = new Mesh { name = "tearlook.re.backstop" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(-0.5f, 0.5f, 0) };
            quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            quad.RecalculateBounds();
            quadMat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            quadMat.SetColor("_BaseColor", new Color(0.25f, 0.5f, 0.75f, 1f));
            quadMat.SetFloat("_Cull", 0f);
            RenderPipelineManager.beginCameraRendering += Begin;
        }

        void Begin(ScriptableRenderContext ctx, Camera c)
        {
            if (c == Cam && probe != null) c.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(probe);
        }

        public void Aim(Vector3 from, Vector3 at)
        {
            Cam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
            Cam.aspect = (float)W / H;
        }

        /// <summary>The quad's colour as the float target holds it (linear; its gamma value also accepted).</summary>
        static readonly Color QuadColour = new Color(0.25f, 0.5f, 0.75f, 1f);
        static bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) < 2e-3f && Mathf.Abs(a.g - b.g) < 2e-3f && Mathf.Abs(a.b - b.b) < 2e-3f;
        public static bool IsBackstop(Color c) => Near(c, QuadColour.linear) || Near(c, QuadColour);

        /// <summary>(the lead's ruling after the 23:55 result) One pass drawn alone with a known backstop colour: the backstop's px; also the px left at the clear
        /// colour (the quad not drawn there either) and the px the camera's own render drew (its target's alpha above 0).</summary>
        public bool[] Draw(string tag, bool backstopFirst, out int backstopN, out int clearN, out int cameraDrawn)
        {
            backstopN = clearN = cameraDrawn = 0;
            if (!Render(tag, backstopFirst)) return null;
            var px = Read(color);
            var o = new bool[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                o[i] = IsBackstop(px[i]);
                if (o[i]) backstopN++;
                else if (Mathf.Abs(px[i].r - 1f) < 2e-3f && Mathf.Abs(px[i].g - 1f) < 2e-3f && Mathf.Abs(px[i].b - 1f) < 2e-3f && px[i].a < 2e-3f) clearN++;
            }
            foreach (var c in Read(camTarget)) if (c.a > 0f) cameraDrawn++;
            return o;
        }

        static Color[] Read(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBAFloat, false, true);
            try { tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(); return tex.GetPixels(); }
            finally { RenderTexture.active = prev; Object.DestroyImmediate(tex); }
        }

        /// <summary>One pass drawn alone into the rig's targets; false when the probe did not record.</summary>
        bool Render(string tag, bool backstopFirst)
        {
            float dist = 6f;
            var t = Cam.transform;
            float hgt = 2f * dist * Mathf.Tan(Cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.5f;
            var m = Matrix4x4.TRS(t.position + t.forward * dist, t.rotation, new Vector3(hgt * Cam.aspect, hgt, 1f));
            probe = new XPassProbe { Tag = tag, BackstopFirst = backstopFirst, Mask = 1 << Layer, Color = hColor, Depth = hDepth, Quad = quad, QuadMatrix = m, QuadMat = quadMat };
            var turned = new List<SkinnedMeshRenderer>();
            foreach (var s in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (s && !s.forceMatrixRecalculationPerRender) { s.forceMatrixRecalculationPerRender = true; turned.Add(s); }
            try
            {
                Cam.Render(); Cam.Render();
                return probe.Recorded;
            }
            finally { probe = null; foreach (var s in turned) if (s) s.forceMatrixRecalculationPerRender = false; }
        }

        public void Dispose()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            if (Cam) Cam.targetTexture = null;
            hColor?.Release(); hDepth?.Release();
            if (camTarget) Object.DestroyImmediate(camTarget);
            if (color) Object.DestroyImmediate(color);
            if (depth) Object.DestroyImmediate(depth);
            if (quad) Object.DestroyImmediate(quad);
            if (quadMat) Object.DestroyImmediate(quadMat);
            if (Go) Object.DestroyImmediate(Go);
        }
    }

    static readonly string[] XPassTags = { "UniversalForward", "DepthOnly", "DepthNormals", "MotionVectors" };

    static void LookR_X3_Passes()
    {
        Group("QL1h", "QL1's half on a real garment: BR-Chan's top with a heavy damage set, each pass drawn alone (colour, depth-only, depth-normal, motion vectors) into float targets gives the colour pass's set of cut pixels (0 px differ) (present: the look's cut px >= 1,000; the mark off: 0)", () =>
        {
            using (var pl = new LookPipeline())
            {
                if (!Check("QL1h: the production URP asset and a graphics device", pl.Ok, SystemInfo.graphicsDeviceType.ToString())) return;
                if (!MarkDeclared) { Check("QL1h: the garment shaders declare _HS2_TEAR (G's set)", false, "not in this tree"); return; }
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (Inst(h, br, key) == null) { Check("QL1h" + vt + ": the top as cloth", false, "none"); continue; }
                        var run = DmClick(h, br, key, ClothDamage.Heavy, DmSeedA, out var r, out _);
                        var q = run?.Session?.Quick;
                        var inst = Inst(h, br, key);
                        var row = LookRow(h, br, key);
                        Info($"QL1h{vt}: the heavy set: {DmText(q)}");
                        if (!Check($"QL1h{vt}: the heavy set on her top (setup; present: operations {inst?.TearOperations}, mark {row?.Mark ?? "-"})", r.Ok && run?.ErrorCode == null && (inst?.TearOperations ?? 0) >= 3 && row?.Mark == ClothLook.MarkOn, $"{r.Code} {run?.ErrorCode} {run?.Error}")) continue;
                        var smr = inst.Smr;
                        int layer = CharaThumbnail.FreeLayer(h.Rt.Root ? h.Rt.Root.transform : smr.transform.root, default);
                        if (!Check($"QL1h{vt}: a free layer for the probe (setup: {layer})", layer >= 0, "none")) continue;
                        bool blended = smr.sharedMaterials.Any(m => m && m.renderQueue > 2500);
                        var (fwd, _) = Axes(h, br);
                        // the view aims at the kept particles' world centroid (the lead's ruling after the 00:10 result: the renderer's bounds centre lies at her hips)
                        var xs = Here(h, br, key);
                        var kp = KeptParticles(h, br, key);
                        var centre = Vector3.zero; int nc = 0;
                        for (int i = 0; i < xs.Length; i++) if (kp[i]) { centre += xs[i]; nc++; }
                        centre /= Math.Max(1, nc);
                        int oldLayer = smr.gameObject.layer;
                        var res = new Dictionary<string, (bool[] on, bool[] off, bool[] off2)>();
                        var drawn = new List<string>();
                        using (var rig = new XPassRig(layer))
                        {
                            smr.gameObject.layer = layer;
                            try
                            {
                                rig.Aim(centre + fwd * 4.0f, centre);
                                foreach (var tag in XPassTags)
                                {
                                    bool first = blended && tag == "UniversalForward";
                                    SwitchMark(smr, true);
                                    var on = rig.Draw(tag, first, out int bOn, out int cOn, out int camOn);
                                    SwitchMark(smr, false);
                                    var off = rig.Draw(tag, first, out int bOff, out int cOff, out int camOff);
                                    var off2 = rig.Draw(tag, first, out _, out _, out _);   // the mark off in both draws: repeatability, the cut must be 0
                                    SwitchMark(smr, true);
                                    res[tag] = (on, off, off2);
                                    drawn.Add($"{tag}: backstop px on {bOn} / off {bOff}, left at the clear colour {cOn} / {cOff}, drawn by the list {XPassRig.W * XPassRig.H - bOn - cOn} / {XPassRig.W * XPassRig.H - bOff - cOff}, the camera's own render drew {camOn} / {camOff}");
                                }
                            }
                            finally { SwitchMark(smr, true); smr.gameObject.layer = oldLayer; }
                        }
                        Info($"QL1h{vt} (the probe's fix, the lead's ruling after the 23:55 result; on / off): {string.Join("; ", drawn)}");
                        // the sanity shot: the same view through LookShot (the capture service, the garment alone), the look's cut set by colour
                        var sanity = CutSetAt(h, smr, h.Rt.FindChara(br).Root.GetComponentsInChildren<Renderer>(true).ToList(), centre + fwd * 4.0f, centre);
                        Info($"QL1h{vt} sanity (the same view through the capture service): {sanity}");
                        var col = res["UniversalForward"];
                        if (!Check($"QL1h{vt}: the colour pass drawn alone (setup: the probe recorded)", col.on != null && col.off != null, "the probe did not run")) continue;
                        int look = 0; for (int i = 0; i < col.on.Length; i++) if (col.on[i] && !col.off[i]) look++;
                        var parts = new List<string>(); bool same = true;
                        var offParts = new List<string>(); bool offZero = true;
                        foreach (var tag in XPassTags)
                        {
                            var p = res[tag];
                            if (p.on == null || p.off == null || p.off2 == null) { parts.Add(tag + " did not record"); same = false; offZero = false; continue; }
                            int d = 0, lookP = 0, lookOff = 0;
                            for (int i = 0; i < p.on.Length; i++) { if (p.on[i] != col.on[i]) d++; if (p.on[i] && !p.off[i]) lookP++; if (p.off2[i] && !p.off[i]) lookOff++; }
                            if (tag != "UniversalForward") { same &= d == 0; parts.Add($"{tag} {d} px differ (its look cut {lookP})"); }
                            offZero &= lookOff == 0;
                            offParts.Add($"{tag} {lookOff}");
                        }
                        Info($"QL1h{vt}: the view {F(4.0, 1)} units in front of the kept particles' centroid {V(centre)}, layer {layer}, blended {blended}; backstop px with the mark on {XCount(col.on)}, off {XCount(col.off)}");
                        Check($"QL1h{vt}: each pass drawn alone gives the colour pass's set of cut pixels: {string.Join(", ", parts)} (present: the look's cut px {look} >= 1,000)", same && look >= 1000, string.Join("; ", parts));
                        Check($"QL1h{vt}: repeatability: two unmarked draws give 0 cut px in every pass ({string.Join(", ", offParts)})", offZero, string.Join("; ", offParts));
                    }
                    finally { h.Dispose(); }
                }
            }
        });
    }
}
