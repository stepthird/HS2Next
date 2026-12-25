// Studio colour writes on the Hanmen item replacements (Phase 3.7, package F1): adds mod
// items through the scene runtime (ItemTest's fixture), reports which shader every slot ends on after ShaderMap.ApplyUrp
// (the main bundle copy of Hanmen/Item Cutoff / Item Alpha → the fitted replacement; the older Cutoff copies → the
// v0.9-copies / pattern-copy replacements or GDC/Item Cutoff (gen-2 copy) by ShaderMap.CopyRoutes; the other copies →
// URP/Lit) and runs
// ItemTest.CheckWrites against the expectation file (flagged slots = the test values, nothing else changed). For a
// flagged slot on a replacement it also renders the item before and after the write (mean colour of the item's pixels),
// so a write that lands but has no visible effect shows up.
// Run: -executeMethod HanmenItemCheck.Run [-hmiRefs "guid#no;guid#no"] -> Spike/out/fit/hmi_writes.txt
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HS2Next;
using HS2Next.Content;
using HS2Next.Content.Studio;
using HS2Next.Scenes.Runtime;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;
using Object = UnityEngine.Object;

public static class HanmenItemCheck
{
    const BindingFlags PS = BindingFlags.NonPublic | BindingFlags.Static;
    static readonly string[] DefaultRefs =
    {
        "vivio_sekiro#16", "vivio_sekiro#6", "vivio_sekiro#11", "[Vivio]Grove_Street#4", "[Vivio]Grove_Street#7",
        "[Fouetty]Jungle Forest Pack 03#2", "rose.sc.weapons#2", "Rose.Historical.swords#2",
    };

    static string Arg(string name, string def)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
    }

    public static void Run()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var sb = new StringBuilder("# Hanmen item colour writes (HanmenItemCheck)\n");
        var t = typeof(ItemTest);
        t.GetMethod("Begin", PS).Invoke(null, null);
        var head = new StringBuilder();
        var sv = (HS2Next.Scenes.Runtime.RuntimeServices)t.GetMethod("Services", PS).Invoke(null, new object[] { head });
        t.GetMethod("LoadExpect", PS).Invoke(null, null);
        var rowOf = t.GetMethod("RowOf", PS);
        var expectOf = t.GetMethod("ExpectOf", PS);
        var refs = Arg("-hmiRefs", null)?.Split(';') ?? DefaultRefs;
        int bad = 0;
        foreach (var rf in refs)
        {
            var row = (StudioItem)rowOf.Invoke(null, new object[] { sv, rf });
            if (row == null) { sb.AppendLine($"{rf}: not installed"); continue; }
            var rec = (Newtonsoft.Json.Linq.JObject)expectOf.Invoke(null, new object[] { row });
            using (var s = new ItemTest.Scene(sv))
            {
                var id = s.Add(row.Key);
                var it = s.Item(id);
                if (it == null) { sb.AppendLine($"{rf}: not built"); bad++; continue; }
                var shaders = new SortedDictionary<string, int>(StringComparer.Ordinal);
                int flaggedOnFit = 0;
                foreach (var e in it.Writer.Renderers)
                    for (int k = 0; k < e.Slots.Length; k++)
                    {
                        var m = e.Slots[k]?.Material;
                        if (!m) continue;
                        string sh = m.shader.name;
                        shaders[sh] = shaders.TryGetValue(sh, out var c) ? c + 1 : 1;
                        if (sh.StartsWith("HS2Next/Compatible/Hanmen/Item") && !string.IsNullOrEmpty(ItemMaterialWriter.FlagsOf(it.Component, e.Renderer, k))) flaggedOnFit++;
                    }
                sb.AppendLine($"\n== {rf} {row.Name}: slots by shader after ApplyUrp: " + string.Join(", ", shaders.Select(kv => $"{kv.Key} x{kv.Value}")));
                sb.AppendLine($"   flagged slots on a Hanmen replacement: {flaggedOnFit}");
                var root = it.Instance;
                float before = root ? MeanColour(root) : -1;
                if (rec == null) sb.AppendLine("   no expectation record");
                else
                {
                    var w = ItemTest.CheckWrites(s, id, rec);
                    if (!w.Ok) bad++;
                    sb.AppendLine($"   writes: {(w.Ok ? "OK" : "FAIL")} {w}");
                }
                float after = root ? MeanColour(root) : -1;
                sb.AppendLine($"   mean item colour before / after the writes: {before:F4} / {after:F4}");
            }
        }
        sb.Insert(0, $"SUMMARY: {(bad == 0 ? "OK" : bad + " FAIL")}\n");
        string dir = Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "fit");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "hmi_writes.txt"), sb.ToString().Replace("\r\n", "\n"));
        Debug.Log("HANMEN CHECK DONE");
    }

    // Mean linear colour of the item's own pixels: one URP render framed on its bounds (front light, black background).
    static float MeanColour(GameObject root)
    {
        var rs = root.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return -1;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        var prev = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
        var urp = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.RenderPipelineAsset>(HS2Next.App.AppPipeline.MeasureAssetPath);
        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = urp;
        var camGo = new GameObject("hmi_cam"); var cam = camGo.AddComponent<Camera>();
        var lightGo = new GameObject("hmi_light"); var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(30, 200, 0);
        float d = b.extents.magnitude * 3 + 0.1f;
        cam.transform.position = b.center + new Vector3(0, 0, -d); cam.transform.LookAt(b.center);
        cam.nearClipPlane = d * 0.05f; cam.farClipPlane = d * 4; cam.fieldOfView = 40;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        var rt = new RenderTexture(256, 256, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        cam.targetTexture = rt; cam.Render();
        var tex = new Texture2D(256, 256, TextureFormat.RGBAFloat, false, true);
        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 256, 256), 0, 0); tex.Apply(); RenderTexture.active = null;
        double sum = 0; int n = 0;
        foreach (var p in tex.GetPixels()) { float v = (p.r + p.g + p.b) / 3; if (v > 1e-4f) { sum += v; n++; } }
        cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        Object.DestroyImmediate(camGo); Object.DestroyImmediate(lightGo);
        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline = prev;
        return n > 0 ? (float)(sum / n) : 0;
    }
}
