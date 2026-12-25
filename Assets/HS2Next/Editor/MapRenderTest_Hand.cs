// MapRenderTest.hand (Phase 7.4a package C): the owner's hand checks 9 and 10 of the code review of 2026-11-14 turned into a
// graphics row. Play mode with the app's URP asset, maps without characters (as MapRenderTest), cameras rendered into the test's
// own targets and read back into memory: no image is written anywhere. Judged by pixel statistics.
//   HC9  a map mirror seen by a camera whose viewport is a sub-rectangle of its target (as the app's view camera while UI panels
//        are open): inside the mirror's screen footprint (the pixels that change when the mirror renderers are switched off) the
//        sub-window view equals the full-window view of the same pose (review fix P050#1: the hidden reflection camera copied the
//        view's viewport rect and drew the reflection into a part of the mirror's target). The mirrors' targets are cleared to
//        magenta before every render, so a part the reflection does not reach shows. Controls: outside the footprint the two
//        views agree (the comparison is registered); a render with the mirrors not rendered (MapOptions.MaxMirrors 0) must
//        differ from the full-window view inside the footprint by far more than the bar (the footprint was on screen and the
//        statistic sees a wrong reflection).
//   HC10 SpeedTree billboards after the same map is loaded twice (map 0; the second load asked for right after the first one's unload began,
//        as a scene reload does, so its bundle and BillboardAssets are reused; a WARN when they were not): the count of
//        billboard renderers, of billboards whose asset holds a live mapped material, the hook's mapped count, and the billboards
//        alone (every LOD group forced to its billboard level, everything else off) seen from the comparison camera: the covered
//        pixels and their mean luminance equal between the first and the second load (review fix P050#2: the bundle's
//        BillboardAsset kept the destroyed copy of the first load). Control: hiding the billboards empties the view.
// Run: & Tools\unity_batch.ps1 -Method MapRenderHandTest.Run -NoQuit [-MethodArgs @('-syncShaders','-only','HC9')]
// Report: Spike/out/maps/map_hand_report.txt ("SUMMARY: N PASS, M FAIL").
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next;
using HS2Next.Content;
using HS2Next.Content.Studio;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

public static class MapRenderHandTest
{
    static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "maps");
    static string Report => Path.Combine(OutDir, "map_hand_report.txt");
    static StringBuilder rep;
    static int pass, fail, warn;
    static string current = "setup";
    static TestOnly only;

    const string MirrorMap = "illusion.hs2#29", TreeMap = "illusion.hs2#0";
    const int W = 960, H = 540;
    // HC9's bars, set before the first reading: inside the footprint the mean |difference| (0..255, the mean of R, G, B) and the
    // share of pixels differing by more than 24; the control must exceed the mean bar 4 times and the share bar 10 times
    const double MeanBar = 2.0, ShareBar = 0.01;

    static void Check(string what, bool ok, string detail = "")
    {
        if (ok) pass++; else fail++;
        rep.AppendLine($"   {(ok ? "PASS" : "FAIL")} [{current}] {what}{(string.IsNullOrEmpty(detail) ? "" : " - " + detail)}");
    }
    static void Info(string s) => rep.AppendLine("   " + s);
    static void Warn(string s) { warn++; rep.AppendLine($"   WARN [{current}] {s}"); }

    static string[] OnlyArg()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-only");
        return i >= 0 && i + 1 < a.Length ? a[i + 1].Split('+', ',').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray() : null;
    }

    public static void Run()
    {
        Directory.CreateDirectory(OutDir);
        File.WriteAllText(Report, "SUMMARY: 0 PASS, 1 FAIL\nMapRenderTest.hand: started, no result yet\n", new UTF8Encoding(false));
        PlayModeHarness.Start(nameof(MapRenderHandTest) + "." + nameof(Main), Report, 20);
    }

    static IEnumerator Main()
    {
        rep = new StringBuilder(); pass = fail = warn = 0;
        only = TestOnly.Of(OnlyArg());
        var sw = Stopwatch.StartNew();
        rep.AppendLine($"MapRenderTest.hand (Unity {Application.unityVersion}, graphics {SystemInfo.graphicsDeviceType})");
        var pipe = new HS2Next.App.AppPipeline();
        pipe.Apply();
        Info("pipeline: " + pipe.Summary);
        MapShaderHooks.Install();
        var gd = CardResolveTest.BuildDb(null);
        var db = gd.LoadStudioLists(new StudioLoadOptions { EmulateAIInstallGate = false });
        var map = new MapRealization(gd, db, new SceneFindings(), null);
        MainLight.Reset();
        var camGo = new GameObject("map_hand_view");
        var cam = camGo.AddComponent<Camera>();
        cam.enabled = false;
        cam.fieldOfView = 50; cam.nearClipPlane = 0.1f; cam.farClipPlane = 5000;
        int maxMirrors0 = MapOptions.MaxMirrors;
        try
        {
            if (only == null || only.Contains("HC9")) yield return Guard("HC9", "a map mirror seen through a sub-window viewport", Hc9(map, cam));
            if (only == null || only.Contains("HC10")) yield return Guard("HC10", "SpeedTree billboards after the same map is loaded twice", Hc10(map, cam));
        }
        finally { MapOptions.MaxMirrors = maxMirrors0; }
        current = "end";
        var ok = new bool[1];
        map.SetTarget(null, Vec3.Zero, Vec3.Zero);
        yield return PlayModeHarness.WaitUntil(() => { map.Apply(); return !map.IsBusy && map.PendingUnloads == 0; }, 60, ok);
        Object.Destroy(camGo);
        try { gd.UnloadAll(); } catch (Exception) { }
        pipe.Restore();
        if (only?.Unknown.Count > 0) { current = "-only"; Check(TestOnly.CheckName, false, only.UnknownText); }
        rep.Insert(0, $"SUMMARY: {pass} PASS, {fail} FAIL, {warn} WARN\nMAP HAND TEST ({sw.Elapsed.TotalSeconds:F0} s)\n");
        File.WriteAllText(Report, rep.ToString().Replace("\r\n", "\n"), new UTF8Encoding(false));
        Debug.Log($"MAP HAND TEST: {pass} PASS, {fail} FAIL");
        PlayModeHarness.ExitCode = fail > 0 ? 1 : 0;
    }

    static IEnumerator Guard(string id, string title, IEnumerator steps)
    {
        current = id;
        rep.AppendLine($"\n== {id} {title}");
        var t = Stopwatch.StartNew();
        while (true)
        {
            object cur;
            try
            {
                if (!steps.MoveNext()) break;
                cur = steps.Current;
            }
            catch (Exception e) { Check("ran without an exception", false, e.ToString()); break; }
            yield return cur;
        }
        Info($"{id}: {t.Elapsed.TotalSeconds:F1} s");
    }

    static IEnumerator Load(MapRealization map, string mref, bool[] loaded)
    {
        loaded[0] = false;
        var ok = new bool[1];
        map.SetFlags(true, true);
        map.SetTarget(mref, Vec3.Zero, Vec3.Zero);
        yield return PlayModeHarness.WaitUntil(() => { map.Apply(); return !map.IsBusy; }, 600, ok);
        yield return PlayModeHarness.WaitFrames(5);
        loaded[0] = map.State == MapState.Loaded;
    }

    static IEnumerator Unload(MapRealization map)
    {
        var ok = new bool[1];
        map.SetTarget(null, Vec3.Zero, Vec3.Zero);
        yield return PlayModeHarness.WaitUntil(() => { map.Apply(); return !map.IsBusy && map.PendingUnloads == 0; }, 60, ok);
        yield return PlayModeHarness.WaitFrames(3);
    }

    /// <summary>Renders <paramref name="cam"/> into a target (w + x0) × (h + y0) with its viewport the w × h rectangle at (x0, y0)
    /// (bottom-left origin) and reads that rectangle back (in memory).</summary>
    static Color32[] RenderTo(Camera cam, int x0, int y0, Color bg)
    {
        int tw = W + x0, th = H + y0;
        var rt = RenderTexture.GetTemporary(tw, th, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var prev = RenderTexture.active;
        try
        {
            cam.targetTexture = rt;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.rect = new Rect(x0 / (float)tw, y0 / (float)th, W / (float)tw, H / (float)th);
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(x0, y0, W, H), 0, 0);
            tex.Apply(false);
            var px = tex.GetPixels32();
            Object.Destroy(tex);
            return px;
        }
        finally
        {
            RenderTexture.active = prev;
            cam.targetTexture = null;
            cam.rect = new Rect(0, 0, 1, 1);
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    static int Diff(Color32 a, Color32 b) => Math.Abs(a.r - b.r) + Math.Abs(a.g - b.g) + Math.Abs(a.b - b.b);

    /// <summary>Mean |a - b| (0..255, the mean of the channels) and the share of pixels differing by more than 24, over the mask
    /// (or over the pixels outside it).</summary>
    static (double mean, double share, int n) Compare(Color32[] a, Color32[] b, bool[] mask, bool inside)
    {
        double s = 0; int n = 0, big = 0;
        for (int i = 0; i < a.Length; i++)
        {
            if (mask[i] != inside) continue;
            int d = Diff(a[i], b[i]);
            s += d / 3.0; n++;
            if (d / 3.0 > 24) big++;
        }
        return n == 0 ? (0, 0, 0) : (s / n, big / (double)n, n);
    }

    static string Fmt((double mean, double share, int n) r) => $"mean |d| {r.mean:F2}, {100 * r.share:F2} % over 24 ({r.n} px)";

    // ---------------------------------------------------------------- HC9

    static readonly Color Magenta = new Color(1f, 0f, 1f, 1f);

    static List<RenderTexture> MirrorTargets(MapRealization map) =>
        map.Structure.Mirrors.Where(m => m.Renderer).SelectMany(m => m.Renderer.sharedMaterials)
            .Where(mt => mt && mt.HasProperty(MapMirrors.ReflectionTex)).Select(mt => mt.GetTexture(MapMirrors.ReflectionTex) as RenderTexture)
            .Where(t => t).Distinct().ToList();

    static void ClearTargets(List<RenderTexture> targets)
    {
        var prev = RenderTexture.active;
        foreach (var t in targets) { RenderTexture.active = t; GL.Clear(true, true, Magenta); }
        RenderTexture.active = prev;
    }

    static IEnumerator Hc9(MapRealization map, Camera cam)
    {
        var loaded = new bool[1];
        yield return Load(map, MirrorMap, loaded);
        if (!HcLoaded(loaded[0], MirrorMap)) yield break;
        var m = map.Structure.Mirrors.FirstOrDefault(x => x.Stub && x.Renderer && x.Renderer.enabled && x.Renderer.gameObject.activeInHierarchy
            && x.Renderer.sharedMaterials.Any(mt => mt && mt.HasProperty(MapMirrors.ReflectionTex)));
        if (m.Renderer == null) { Check("the map has an active mirror with a reflection slot", false); yield break; }
        var mirrorRenderers = map.Structure.Mirrors.Where(x => x.Renderer).Select(x => x.Renderer).Distinct().ToList();
        var targets = MirrorTargets(map);
        Check("the mirrors' reflection targets are known", targets.Count > 0, targets.Count + " targets, " + mirrorRenderers.Count + " mirror renderers");
        // the pose of MapRenderTest's mirror view: 2.5 units in front of the mirror, a little above and aside, looking at its centre
        var c = m.Renderer.bounds.center;
        var nrm = m.Stub.transform.up;
        var pos = c + nrm * 2.5f + Vector3.up * 0.4f + Vector3.Cross(nrm, Vector3.up).normalized * 0.6f;
        cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(c - pos));
        var bg = new Color(0.19f, 0.30f, 0.47f);
        int x0 = W / 3, y0 = H / 8;   // a viewport offset as a left panel and a bottom bar give it

        ClearTargets(targets);
        int r0 = MapMirrors.RendersTotal;
        var full = RenderTo(cam, 0, 0, bg);
        int rFull = MapMirrors.RendersTotal - r0;
        ClearTargets(targets);
        r0 = MapMirrors.RendersTotal;
        var sub = RenderTo(cam, x0, y0, bg);
        int rSub = MapMirrors.RendersTotal - r0;
        Check("the mirror renders for the full-window camera and for the sub-window camera", rFull > 0 && rSub > 0, $"{rFull} and {rSub} mirror renders");
        Color32[] off;
        foreach (var r in mirrorRenderers) r.enabled = false;
        try { off = RenderTo(cam, 0, 0, bg); }
        finally { foreach (var r in mirrorRenderers) r.enabled = true; }
        var mask = new bool[full.Length];
        int cover = 0;
        for (int i = 0; i < full.Length; i++) { mask[i] = Diff(full[i], off[i]) > 6; if (mask[i]) cover++; }
        double share = cover / (double)full.Length;
        Check("the mirror's footprint is on screen (the pixels the mirror renderers change)", share > 0.01 && share < 0.999, $"{100 * share:F1} % of the view");
        ClearTargets(targets);
        int keep = MapOptions.MaxMirrors;
        MapOptions.MaxMirrors = 0;
        Color32[] none;
        try { none = RenderTo(cam, 0, 0, bg); }
        finally { MapOptions.MaxMirrors = keep; }
        var outside = Compare(full, sub, mask, false);
        var inside = Compare(full, sub, mask, true);
        var control = Compare(full, none, mask, true);
        Info($"HC9: viewport {W} x {H} at ({x0}, {y0}) of {W + x0} x {H + y0}; outside the footprint {Fmt(outside)}; inside {Fmt(inside)}; control (mirrors not rendered) {Fmt(control)}");
        Check("registration: outside the footprint the sub-window view equals the full-window view", outside.n == 0 || outside.mean <= MeanBar && outside.share <= ShareBar, Fmt(outside));
        Check($"the reflection fills the mirror in the sub-window view as in the full-window view (inside the footprint mean |d| <= {MeanBar}, <= {100 * ShareBar} % over 24)",
            inside.n > 0 && inside.mean <= MeanBar && inside.share <= ShareBar, Fmt(inside));
        Check("control: with the mirrors not rendered the footprint differs far beyond the bar (the check sees a wrong reflection)",
            control.mean > 4 * MeanBar && control.share > 10 * ShareBar, Fmt(control));
        yield return Unload(map);
    }

    static bool HcLoaded(bool loaded, string mref)
    {
        Check("map " + mref + " loaded", loaded);
        return loaded;
    }

    // ---------------------------------------------------------------- HC10

    sealed class TreeLoad
    {
        public int Billboards, Alive, Mapped, Assets, Covered;
        public double Luminance;
        public HashSet<BillboardAsset> AssetIds = new HashSet<BillboardAsset>();
        public override string ToString() =>
            $"{Billboards} billboard renderers, {Alive} with a live mapped material, hook mapped {Mapped} of {Assets} assets; billboards alone: {Covered} px, mean luminance {Luminance:F4}";
    }

    static bool IsSpeedTree(Material mt) => mt && mt.shader && mt.shader.name.StartsWith("Universal Render Pipeline/Nature/SpeedTree7", StringComparison.Ordinal);

    static IEnumerator ReadTrees(MapRealization map, Camera cam, TreeLoad t, bool hide)
    {
        var renderers = map.Structure.Renderers.Where(r => r).ToList();
        var brs = renderers.OfType<BillboardRenderer>().Where(b => b.billboard).ToList();
        t.Billboards = brs.Count;
        t.Alive = brs.Count(b => IsSpeedTree(b.billboard.material));
        t.Mapped = MapShaderHooks.Last.BillboardsMapped;
        t.Assets = MapShaderHooks.Last.BillboardAssets;
        foreach (var b in brs) t.AssetIds.Add(b.billboard);
        var enabled0 = renderers.ToDictionary(r => r, r => r.enabled);
        var groups = Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        var terrains = map.Structure.Terrains.Where(x => x && x.drawHeightmap).ToArray();
        try
        {
            // every LOD group at the level that holds its billboard; everything but the billboards off
            foreach (var g in groups)
            {
                var lods = g.GetLODs();
                int k = Array.FindIndex(lods, l => l.renderers != null && l.renderers.Any(r => r is BillboardRenderer));
                if (k >= 0) g.ForceLOD(k);
            }
            foreach (var r in renderers) r.enabled = !hide && r is BillboardRenderer && enabled0[r];
            foreach (var x in terrains) x.drawHeightmap = false;
            yield return PlayModeHarness.WaitFrames(2);
            var px = RenderTo(cam, 0, 0, Color.black);
            double lum = 0; int n = 0;
            foreach (var p in px)
            {
                if (p.r <= 6 && p.g <= 6 && p.b <= 6) continue;
                lum += (0.2126 * p.r + 0.7152 * p.g + 0.0722 * p.b) / 255.0; n++;
            }
            t.Covered = n;
            t.Luminance = n > 0 ? lum / n : 0;
        }
        finally
        {
            foreach (var g in groups) if (g) g.ForceLOD(-1);
            foreach (var r in renderers) if (r) r.enabled = enabled0[r];
            foreach (var x in terrains) if (x) x.drawHeightmap = true;
        }
    }

    static IEnumerator Hc10(MapRealization map, Camera cam)
    {
        // the comparison camera of MapRenderTest (Tools/hs2_compare.py MAP_CAMERA)
        float r20 = 20 * Mathf.Deg2Rad;
        cam.transform.SetPositionAndRotation(new Vector3(0, 10 + 60 * Mathf.Sin(r20), 60 * Mathf.Cos(r20)), Quaternion.Euler(20, 180, 0));
        var loaded = new bool[1];
        yield return Load(map, TreeMap, loaded);
        if (!HcLoaded(loaded[0], TreeMap + " (first load)")) yield break;
        var a = new TreeLoad();
        yield return ReadTrees(map, cam, a, false);
        var hidden = new TreeLoad();
        yield return ReadTrees(map, cam, hidden, true);
        Info("first load: " + a);
        Check("first load: the map has billboards, every one with a live mapped material, and they cover part of the view", a.Billboards > 0 && a.Alive == a.Billboards && a.Mapped == a.Assets && a.Covered > 1000, a.ToString());
        Check("control: hiding the billboards empties the view (the covered pixels were theirs)", hidden.Covered < a.Covered / 20, $"{hidden.Covered} px hidden against {a.Covered}");
        // the second load is asked for right after the first one's unload began (the order a scene reload gives: the unload
        // runs while the same map loads again, so the still-open bundle and its BillboardAssets are reused)
        map.SetTarget(null, Vec3.Zero, Vec3.Zero);
        map.Apply();
        Info($"the second load asked for with the first one's unload under way ({map.PendingUnloads} pending unloads)");
        yield return Load(map, TreeMap, loaded);
        if (!HcLoaded(loaded[0], TreeMap + " (second load)")) yield break;
        var settle = new bool[1];
        yield return PlayModeHarness.WaitUntil(() => { map.Apply(); return map.PendingUnloads == 0; }, 60, settle);
        yield return PlayModeHarness.WaitFrames(3);
        var b = new TreeLoad();
        yield return ReadTrees(map, cam, b, false);
        Info("second load: " + b);
        bool reused = b.AssetIds.Count > 0 && b.AssetIds.SetEquals(a.AssetIds);
        Info("the second load " + (reused ? "reused the bundle's billboard assets (the same objects)" : "made new billboard assets (the bundle was opened again)"));
        if (!reused) Warn("the second load did not reuse the billboard assets: this run cannot show the reload defect");
        Check("second load: the same billboards, every one with a live mapped material, the hook mapped every asset", b.Billboards == a.Billboards && b.Alive == b.Billboards && b.Mapped == b.Assets && b.Assets == a.Assets, b.ToString());
        double dc = Math.Abs(b.Covered - a.Covered) / (double)Math.Max(1, a.Covered), dl = Math.Abs(b.Luminance - a.Luminance) / Math.Max(1e-6, a.Luminance);
        Check("second load: the billboards alone cover the same pixels with the same luminance (within 2 %)", dc <= 0.02 && dl <= 0.02, $"covered {a.Covered} -> {b.Covered} ({100 * dc:F2} %), luminance {a.Luminance:F4} -> {b.Luminance:F4} ({100 * dl:F2} %)");
        yield return Unload(map);
    }
}
