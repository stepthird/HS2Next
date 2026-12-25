// TearLookTest (Phase 7.3a): the tear look at run time on the clothed targets of Tools/targets.json, by numbers.
//   TearLookTest.Run        headless, edit mode; report Spike/out/tearlook/tearlook_report.txt
//   TearLookTest.RunRender  graphics edit mode (-syncShaders), images in memory only; report Spike/out/tearlook/tearlook_render_report.txt
// The harness is UndressTest's (7.3): this file and Editor/TearLookTest_*.cs are partial files of UndressTest whose parts carry the prefixes LookH_ (headless)
// and LookR_ (graphics), so UndressTest.Run and RunRender (prefixes Headless_ and Render_) never run them and every 7.3 helper (hosts, targets, both variants,
// Burst waits by real time) serves the checks here. A part is a static method LookH_<letter><n>_<name>() or LookR_...; the parts run in ordinal order and open
// their groups with Group(id, title, action); -only QM1+QS2 runs those groups. Part letters by package (phase73a_R_split.md): R stage 1 A, stage 4 M (headless)
// and V (graphics); R2 (shot holes) S; R3 (damage, the running tear) D and E. Nothing is viewed: every result is a number; a tear or hole that exposes the body
// is judged by numbers and the mosaic rows only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Rendering;

public static class TearLookTest
{
    /// <summary>The reports' folder: Spike/out/tearlook.</summary>
    public static string OutDir => Path.Combine(ContentSettings.ProjectRoot, "Spike", "out", "tearlook");

    /// <summary>Headless, edit mode.</summary>
    public static void Run() => UndressTest.RunLook(false);

    /// <summary>Graphics edit mode (-syncShaders; images in memory only).</summary>
    public static void RunRender() => UndressTest.RunLook(true);
}

public static partial class UndressTest
{
    internal static void RunLook(bool graphics)
    {
        Directory.CreateDirectory(TearLookTest.OutDir);
        string report = Arg("-report") ?? Path.Combine(TearLookTest.OutDir, graphics ? "tearlook_render_report.txt" : "tearlook_report.txt");
        // Made holes and pieces count their triangles outer / under for the prints (off in the product).
        ClothDamage.LayerPrints = true;
        try { RunRow(graphics ? "LookR_" : "LookH_", report, graphics ? "TearLookTest.RunRender (graphics)" : "TearLookTest.Run (headless)"); }
        finally { ClothDamage.LayerPrints = false; }
    }

    // ------------------------------------------------------------ the look

    /// <summary>The character's tear look after its pending refresh (null: no worn renderer has tear state).</summary>
    static ClothLook LookOf(Host h, string k) { h.Rt.ApplyNow(); return h.Part.LookNow(k); }

    /// <summary>The look's row of a garment (null: no tear state).</summary>
    static ClothLook.Row LookRow(Host h, string k, ClothGarmentKey key) => LookOf(h, k)?.RowOf(key);

    /// <summary>The garment shaders declare the mark (G's set is in the tree): the checks of the mark itself run; otherwise they print a WARN.</summary>
    static bool MarkDeclared
    {
        get
        {
            var sh = Shader.Find("HS2Next/AIT Clothes True");
            return sh && sh.keywordSpace.FindKeyword(ClothLook.KeywordName).isValid;
        }
    }

    /// <summary>A change of the garment's look entry (made when absent, taken out when it ends empty), applied at once.</summary>
    static CommandResult LookEdit(Host h, string k, ClothGarmentKey key, Func<ClothLookEntry, string> change, bool record = false)
    {
        return Edit(h, k, b =>
        {
            var e = ClothLooks.Ensure(b, key, out string why);
            if (e == null) return why ?? "no entry";
            string w = change(e);
            ClothLooks.Prune(b, e);
            return w;
        }, record);
    }

    /// <summary>Look values of a garment (S's SetValues, scope Look), applied at once; null or why not.</summary>
    static string LookValues(Host h, string k, ClothGarmentKey key, object values)
    {
        string why = null;
        Edit(h, k, b => { why = ClothLooks.SetValues(b, key, JObject.FromObject(values), out _); return why; });
        return why;
    }

    /// <summary>Small holes added at rest-space centres (from "tool"), applied at once; the count held after.</summary>
    static int AddHoles(Host h, string k, ClothGarmentKey key, IEnumerable<(Vector3 rest, float r)> holes, bool record = false)
    {
        LookEdit(h, k, key, e =>
        {
            long seed = 1;
            foreach (var (p, r) in holes) ClothLooks.AddHole(e, ClothSmallHole.Of(p.x, p.y, p.z, r, seed++, ClothSmallHole.FromTool), out _);
            return null;
        }, record);
        return BlockOf(h, k).FindLook(key)?.Holes.Count ?? 0;
    }

    /// <summary>Every small hole of a garment removed, applied at once.</summary>
    static void ClearHoles(Host h, string k, ClothGarmentKey key) => LookEdit(h, k, key, e => { ClothLooks.ClearHoles(e); return null; });

    /// <summary>Channel 6 of a mesh as floats (4 a vertex; null when the mesh has none).</summary>
    static float[] Channel6(Mesh m)
    {
        if (!m || !m.HasVertexAttribute(VertexAttribute.TexCoord6)) return null;
        var l = new List<Vector4>();
        m.GetUVs(6, l);
        var o = new float[4 * l.Count];
        for (int i = 0; i < l.Count; i++) { o[4 * i] = l[i].x; o[4 * i + 1] = l[i].y; o[4 * i + 2] = l[i].z; o[4 * i + 3] = l[i].w; }
        return o;
    }

    static bool HasChannel6(Mesh m) => m && m.HasVertexAttribute(VertexAttribute.TexCoord6);

    /// <summary>The materials of a renderer in words: shader, keywords (sorted) and every declared property's value bits (the look's hidden ones too).</summary>
    static string MaterialSig(Renderer r)
    {
        if (!r) return "-";
        var sb = new StringBuilder();
        foreach (var m in r.sharedMaterials)
        {
            if (!m) { sb.Append("null;"); continue; }
            var sh = m.shader;
            sb.Append(sh ? sh.name : "-").Append('|').Append(string.Join(",", (m.shaderKeywords ?? Array.Empty<string>()).OrderBy(x => x, StringComparer.Ordinal)));
            int n = sh ? sh.GetPropertyCount() : 0;
            for (int i = 0; i < n; i++)
            {
                string p = sh.GetPropertyName(i);
                sb.Append('|').Append(p).Append('=');
                switch (sh.GetPropertyType(i))
                {
                    case ShaderPropertyType.Float:
                    case ShaderPropertyType.Range: sb.Append(BitConverter.SingleToInt32Bits(m.GetFloat(p))); break;
                    case ShaderPropertyType.Int: sb.Append(m.GetInteger(p)); break;
                    case ShaderPropertyType.Color: { var c = m.GetColor(p); sb.Append(Bits(new[] { c.r, c.g, c.b, c.a }).ToString("x16")); break; }
                    case ShaderPropertyType.Vector: { var v = m.GetVector(p); sb.Append(Bits(new[] { v.x, v.y, v.z, v.w }).ToString("x16")); break; }
                    case ShaderPropertyType.Texture: { var t = m.GetTexture(p); sb.Append(t ? t.name + "#" + t.GetHashCode() : "null"); break; }
                }
            }
            if (sh)
            {
                var kw = sh.keywordSpace.FindKeyword(ClothLook.KeywordName);
                sb.Append("|mark=").Append(kw.isValid ? (m.IsKeywordEnabled(kw) ? "on" : "off") : "none");
            }
            sb.Append(';');
        }
        return sb.ToString();
    }

    /// <summary>The renderer of a worn garment.</summary>
    static SkinnedMeshRenderer SmrOf(Host h, string k, ClothGarmentKey key)
    {
        var inst = Inst(h, k, key);
        if (inst != null) return inst.Smr;
        var row = h.Part.LookNow(k)?.RowOf(key);
        if (row != null) return row.Smr;
        var root = h.Rt.FindChara(k)?.Root;
        if (!root) return null;
        foreach (var s in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (s.name == key.Renderer && s.sharedMesh && s.sharedMesh.vertexCount == key.Vertices) return s;
        return null;
    }

    /// <summary>The character node of a scene with one character (after a load).</summary>
    static string OnlyChara(Host h)
    {
        foreach (var n in h.Rt.Model.PreOrder()) if (n.State is CharaNodeState) return n.Id;
        return null;
    }

    /// <summary>The 73f player's fixtures (seam 1, T0): Cache/fixtures73a (gitignored; the development input).</summary>
    static string Fixtures73f => Path.Combine(ContentSettings.ProjectRoot, "Cache", "fixtures73a");

    /// <summary>
    /// A fixed «Tear» stroke (vertical on the garment's back panel at mid height, 0.8 units, 8 points on the kept cloth) and a hole of radius 0.2 at its front
    /// (0.2 below the centroid) on a cloth garment through StudioOps (7.3's commands' path); each must add one operation. Null or why not.
    /// </summary>
    static string TearAndHole(Host h, string k, ClothGarmentKey key) => TearAndHole(h, k, key, out _);

    /// <summary>As <see cref="TearAndHole(Host, string, ClothGarmentKey)"/>; <paramref name="holeAt"/> is the hole's point (world, when it was cut).</summary>
    static string TearAndHole(Host h, string k, ClothGarmentKey key, out Vector3 holeAt)
    {
        holeAt = default;
        var user = ExecuteOptions.From(CommandSource.User);
        var x = Here(h, k, key);
        int back = BackParticle(h, k, key, x);
        var stroke = SurfaceLine(x, KeptParticles(h, k, key), x[back] + Vector3.up * 0.4f, x[back] - Vector3.up * 0.4f, 8);
        int ops0 = Inst(h, k, key)?.TearOperations ?? 0;
        string e = RunErr(h, h.Ops.UndressTear(k, key.Part, key.Renderer, stroke, null, user), "tear");
        if (e != null) return e;
        int ops1 = Inst(h, k, key)?.TearOperations ?? 0;
        if (ops1 != ops0 + 1) return "the stroke on the back made " + (ops1 - ops0) + " operations";
        FrontLine(h, k, key, -0.2f, 0.3f, 3, out int front);
        x = Here(h, k, key);
        holeAt = x[front];
        e = RunErr(h, h.Ops.UndressCut(k, key.Part, key.Renderer, "hole", null, x[front], 0.2f, o: user), "hole");
        if (e != null) return e;
        int ops2 = Inst(h, k, key)?.TearOperations ?? 0;
        return ops2 == ops1 + 1 ? null : "the hole made " + (ops2 - ops1) + " operations";
    }
}
