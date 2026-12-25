// Studio item materials by shader (Phase 3.1, item shader work): loads Studio item prefabs through the catalog and lists
// their renderers' materials (shader, render queue, loaded keywords), with the -fitItem spec "bundle:prefab" that
// SkinFit's Probe / Sweep / Real take. Also checks the bundle copies of selected shaders against the Editor's built-in
// shader of the same name (property names / types / defaults, pass names).
// Run:
//   -executeMethod ItemShaderScan.Items [-itemBundles "a;b"] [-itemZipmods "name part;name part"] [-itemShaders "A;B"]
//                                       [-itemVanilla] [-itemMax N] [-itemOut name]
//       -> Spike/out/fit/items_<name>.tsv (one row per material slot) and items_<name>.txt (shader summary, specs,
//          property comparison of the -itemShaders bundle copies with Shader.Find of the same name)
// Items are selected by bundle path, zipmod file name part or (with -itemVanilla) all vanilla items; -itemShaders keeps
// only rows (and specs) with those shaders.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Content;
using HS2Next.Content.Studio;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

public static class ItemShaderScan
{
    static string FitDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "fit");
    static string Arg(string name, string def)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : def;
    }
    static bool Flag(string n) => Environment.GetCommandLineArgs().Contains(n);
    static string Norm(string p) => (p ?? "").Replace('\\', '/').ToLowerInvariant();

    public static void Items()
    {
        ShaderUtil.allowAsyncCompilation = false;
        Directory.CreateDirectory(FitDir);
        var bundles = new HashSet<string>((Arg("-itemBundles", "") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(Norm));
        var zipParts = (Arg("-itemZipmods", "") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.ToLowerInvariant()).ToArray();
        var shaders = (Arg("-itemShaders", "") ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
        bool vanilla = Flag("-itemVanilla");
        int max = int.Parse(Arg("-itemMax", "100000"));
        string outName = Arg("-itemOut", "scan");

        var gd = CardResolveTest.BuildDb(null);
        var db = gd.LoadStudioLists();
        var tsv = new StringBuilder("key\tvanilla\tname\tspec\trenderer\tslot\tmaterial\tshader\tqueue\tkeywords\tmesh\n");
        var counts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var specs = new SortedDictionary<string, List<string>>(StringComparer.Ordinal);
        var copies = new Dictionary<string, Shader>();
        int n = 0, missing = 0;
        foreach (var it in db.Items.All)
        {
            string zipName = it.Zipmod != null ? Path.GetFileName(it.Zipmod.Path).ToLowerInvariant() : "";
            bool want = bundles.Contains(Norm(it.BundlePath)) || (zipParts.Length > 0 && zipParts.Any(z => zipName.Contains(z))) || (vanilla && it.IsVanilla);
            if (!want) continue;
            if (n >= max) break;
            n++;
            GameObject go;
            try { go = gd.LoadAsset<GameObject>(it); }
            catch (Exception e) { tsv.AppendLine($"{it.Key}\t{it.IsVanilla}\t{it.Name}\t{it.BundlePath}:{it.FileName}\t(load error {e.GetType().Name})\t\t\t\t\t"); missing++; continue; }
            if (!go) { missing++; continue; }
            string spec = it.BundlePath + ":" + it.FileName;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var ms = r.sharedMaterials;
                var mf = r.GetComponent<MeshFilter>();   // not ?. : a missing component is a fake null in the Editor
                var mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : mf ? mf.sharedMesh : null;
                string meshInfo = !mesh ? "-" : $"{(r is SkinnedMeshRenderer ? "skinned " : "")}{mesh.vertexCount}v" +
                    (mesh.HasVertexAttribute(VertexAttribute.Normal) ? " normal" : " NO-normal") +
                    (mesh.HasVertexAttribute(VertexAttribute.Tangent) ? " tangent" : " NO-tangent") +
                    (mesh.HasVertexAttribute(VertexAttribute.Color) ? " colour" : "") + $" scale {r.transform.lossyScale.ToString("F3")}";
                for (int s = 0; s < ms.Length; s++)
                {
                    var m = ms[s];
                    string shn = m && m.shader ? m.shader.name : "(null)";
                    if (shaders.Length > 0 && !shaders.Contains(shn)) continue;
                    counts[shn] = counts.TryGetValue(shn, out var k) ? k + 1 : 1;
                    if (!specs.TryGetValue(shn, out var l)) specs[shn] = l = new List<string>();
                    if (!l.Contains(spec)) l.Add(spec);
                    if (m && m.shader && !copies.ContainsKey(shn)) copies[shn] = m.shader;
                    var kw = m ? HS2Next.MaterialCopies.KeywordsOf(m) : new string[0];
                    tsv.AppendLine($"{it.Key}\t{it.IsVanilla}\t{it.Name}\t{spec}\t{r.name}\t{s}\t{(m ? m.name : "null")}\t{shn}\t{(m ? m.renderQueue : 0)}\t{string.Join(" ", kw)}\t{meshInfo}");
                }
            }
        }
        var sb = new StringBuilder($"# items scanned {n}, not loaded {missing}\n\n== material slots by shader\n");
        foreach (var kv in counts.OrderByDescending(x => x.Value)) sb.AppendLine($"  {kv.Value,5}  {kv.Key}{(HS2Next.ShaderMap.Fitted.ContainsKey(kv.Key) ? "  [fitted]" : "")}");
        sb.AppendLine("\n== -fitItem specs by shader (first 12)");
        foreach (var kv in specs) sb.AppendLine($"  {kv.Key}:\n    " + string.Join("\n    ", kv.Value.Take(12)));
        sb.AppendLine("\n== bundle copies vs the Editor's shader of the same name");
        foreach (var kv in copies.Where(c => shaders.Length == 0 || shaders.Contains(c.Key)))
            sb.AppendLine(CompareWithEditor(kv.Value));
        File.WriteAllText(Path.Combine(FitDir, "items_" + outName + ".tsv"), tsv.ToString().Replace("\r\n", "\n"));
        File.WriteAllText(Path.Combine(FitDir, "items_" + outName + ".txt"), sb.ToString().Replace("\r\n", "\n"));
        gd.UnloadAll();
        Debug.Log("ITEMSCAN DONE");
    }

    static string Describe(Shader s, int i)
    {
        var t = s.GetPropertyType(i);
        string def = t == ShaderPropertyType.Texture ? s.GetPropertyTextureDefaultName(i)
            : t == ShaderPropertyType.Color || t == ShaderPropertyType.Vector ? s.GetPropertyDefaultVectorValue(i).ToString("F3")
            : s.GetPropertyDefaultFloatValue(i).ToString("0.###", CultureInfo.InvariantCulture);
        return $"{s.GetPropertyName(i)}:{t}={def}";
    }

    // Property list and pass names of a bundle copy against Shader.Find(name) (the Editor's built-in or project shader).
    static string CompareWithEditor(Shader copy)
    {
        var sb = new StringBuilder($"-- {copy.name}");
        var ed = Shader.Find(copy.name);
        if (!ed || ed == copy) { sb.Append(": no Editor shader of that name"); return sb.ToString(); }
        var a = Enumerable.Range(0, copy.GetPropertyCount()).Select(i => Describe(copy, i)).ToList();
        var b = Enumerable.Range(0, ed.GetPropertyCount()).Select(i => Describe(ed, i)).ToList();
        sb.Append($": properties copy {a.Count}, editor {b.Count}; only in copy [{string.Join(", ", a.Except(b))}]; only in editor [{string.Join(", ", b.Except(a))}]");
        var pa = PassNames(copy); var pb = PassNames(ed);
        sb.Append($"\n   passes copy [{string.Join(", ", pa)}]\n   passes editor [{string.Join(", ", pb)}]");
        sb.Append($"\n   keywords copy [{string.Join(" ", copy.keywordSpace.keywordNames)}]");
        return sb.ToString();
    }

    static List<string> PassNames(Shader s)
    {
        var m = new Material(s);
        var l = Enumerable.Range(0, m.passCount).Select(i => m.GetPassName(i)).ToList();
        UnityEngine.Object.DestroyImmediate(m);
        return l;
    }
}
