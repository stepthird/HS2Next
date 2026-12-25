// MosaicTest, the seeds of the wide mosaic by the judge's own count (the 73f section: the wide mosaic follows
// what is visible; the owner's decision of 2026-11-11, the lead's rulings D2 / D3). Images stay in memory and are judged by numbers.
// The judge classifies the members by the spec, not by the pass's flags: a body-surface member is o_mnpa or o_mnpb as a skinned member
// of a character's body object (SPEC 5.5 item 2 (i)); every other member, and every standalone member (a bake's, an item's) whatever its
// name, is 3D. From its own images, apart from the pass: the members flat in the unlit test view with the character's blended renderers off (yellow:
// the members on the body's surface, cyan: the 3D members; the pixels where a member wins the depth test), the same members flat black
// and flat white with the blended renderers on (the opacity of the layers over a member pixel: 1 - the largest channel of white - black),
// and the surface members alone (every other renderer and the 3D members off: the member's own pixels). Per block of the wide pass's
// grid: a seed when it holds a 3D member pixel, or when its surface-member pixels are at least MosaicWidePass.SeedK of the surface
// members' own pixels in it; a pixel under layers at least MosaicLayerPass.Theta opaque counts as not visible. The walks' judge then
// asks the wide coverage to hold the seeded blocks' member pixels dilated by 1.5 blocks (RvWide); blocks below SeedK need none.
using System.Collections.Generic;
using System.Linq;
using HS2Next;
using HS2Next.Chara;
using HS2Next.Chara.Mosaic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public static partial class MosaicTest
{
    internal sealed class SeedCount
    {
        public int Blocks, Seeds, Seeds3D, BelowK, Hidden, Visible, Visible3D;
        public float Block;
        public bool Ran;
        public override string ToString() => Ran
            ? $"seeds {Seeds} of {Blocks} blocks with a member px ({Seeds3D} by a 3D member, {BelowK} below k), member px {Visible} (3D {Visible3D}), under layers >= {MosaicLayerPass.Theta:0.##} {Hidden}"
            : "seeds: the wide pass did not run";
    }

    static Texture2D seedYellow, seedCyan, seedBlack, seedWhite;

    /// <summary>Every member drawn flat with the texture <paramref name="of"/> gives it (unlit test view; post-processing, AA and the wide pass
    /// off), everything else as it is; the members' material values come back.</summary>
    static Color[] KindRender(Camera cam, int w, int h, CharaContext ctx, System.Func<MosaicMember, Texture2D> of) =>
        KindRender(cam, MosaicSet.StateOf(ctx).Members, of, () => Render(cam, w, h));

    static Color[] KindRender(Camera cam, IList<MosaicMember> list, System.Func<MosaicMember, Texture2D> of, System.Func<Color[]> image)
    {
        var urp = cam.GetComponent<UniversalAdditionalCameraData>();
        bool post = urp.renderPostProcessing; var aa = urp.antialiasing; bool wide = MosaicWide.Enabled;
        urp.renderPostProcessing = false; urp.antialiasing = AntialiasingMode.None; MosaicWide.Enabled = false;
        var saved = new List<(Material m, Texture t, Vector2 sc, Vector2 of, float mode, Color c)>();
        foreach (var mm in list)
        {
            if (mm == null || !mm.Renderer) continue;
            var tex = of(mm);
            foreach (var mat in mm.Renderer.sharedMaterials)
            {
                if (!mat || saved.Exists(x => x.m == mat)) continue;
                saved.Add((mat, mat.GetTexture("_MainTex"), mat.GetTextureScale("_MainTex"), mat.GetTextureOffset("_MainTex"), mat.GetFloat("_MosaicMode"), mat.GetColor("_Color")));
                mat.SetTexture("_MainTex", tex); mat.SetTextureScale("_MainTex", Vector2.one); mat.SetTextureOffset("_MainTex", Vector2.zero);
                mat.SetFloat("_MosaicMode", 1f); mat.SetColor("_Color", Color.white);
            }
        }
        Shader.SetGlobalFloat(UnlitId, 1f);
        try { return image(); }
        finally
        {
            foreach (var x in saved)
            {
                x.m.SetTexture("_MainTex", x.t); x.m.SetTextureScale("_MainTex", x.sc); x.m.SetTextureOffset("_MainTex", x.of);
                x.m.SetFloat("_MosaicMode", x.mode); x.m.SetColor("_Color", x.c);
            }
            Shader.SetGlobalFloat(UnlitId, 0f); urp.renderPostProcessing = post; urp.antialiasing = aa; MosaicWide.Enabled = wide;
        }
    }

    /// <summary>The character's renderers drawn blended (every material in the transparent range), active now.</summary>
    static List<Renderer> BlendedOf(CharaContext ctx) => ctx.Root.GetComponentsInChildren<Renderer>(false)
        .Where(r => r.enabled && !r.forceRenderingOff && r.sharedMaterials.Any(m => m) && r.sharedMaterials.Where(m => m).All(m => m.renderQueue > 2500)).ToList();

    static void Off(List<Renderer> rs, System.Action a)
    {
        var saved = rs.Select(r => r.forceRenderingOff).ToList();
        foreach (var r in rs) r.forceRenderingOff = true;
        try { a(); }
        finally { for (int i = 0; i < rs.Count; i++) rs[i].forceRenderingOff = saved[i]; }
    }

    /// <summary>The seeded member pixels of the view by the judge's own count, on the grid (block, anchor) of the wide pass's first group.</summary>
    internal static bool[] SeededPixels(Camera cam, int w, int h, CharaContext ctx, float block, Vector2 anchor, SeedCount sc) =>
        SeededPixels(cam, () => Render(cam, w, h), w, h, MosaicSet.StateOf(ctx).Members, BlendedOf(ctx), block, anchor, sc, null, m => SurfaceBySpec(m, ctx));

    /// <summary>The judge's own classification: o_mnpa or o_mnpb as a skinned member of <paramref name="owner"/>'s body object (not the body
    /// itself); false for every other member and for a standalone member (<paramref name="owner"/> null) whatever its name.</summary>
    internal static bool SurfaceBySpec(MosaicMember m, CharaContext owner)
    {
        if (owner == null || !owner.Body || m == null || !(m.Renderer is SkinnedMeshRenderer s) || s == owner.BodyRenderer) return false;
        if (!s.transform.IsChildOf(owner.Body.transform)) return false;
        string n = s.name.Replace("(Clone)", "").Replace("(Instance)", "").Trim();
        return n == "o_mnpa" || n == "o_mnpb";
    }

    /// <summary>The same on any image of <paramref name="w"/> x <paramref name="h"/> (a camera's, a mirror's) of the members in
    /// <paramref name="list"/>, with <paramref name="blendedLayers"/> the layers that count for M1 (a character's own; none for a standalone group)
    /// and <paramref name="surface"/> the judge's classification (SurfaceBySpec; null: every member 3D).</summary>
    internal static bool[] SeededPixels(Camera cam, System.Func<Color[]> image, int w, int h, IList<MosaicMember> list, List<Renderer> blendedLayers, float block, Vector2 anchor, SeedCount sc, IList<Renderer> keep = null, System.Func<MosaicMember, bool> surface = null)
    {
        if (!seedYellow) seedYellow = Flat("seed_yellow", new Color32(255, 255, 0, 255));
        if (!seedCyan) seedCyan = Flat("seed_cyan", new Color32(0, 255, 255, 255));
        if (!seedBlack) seedBlack = Flat("seed_black", new Color32(0, 0, 0, 255));
        if (!seedWhite) seedWhite = Flat("seed_white", new Color32(255, 255, 255, 255));
        var members = list.Where(m => m != null && m.Renderer).ToList();
        var blended = blendedLayers ?? new List<Renderer>();
        Color[] kinds = null, black = null, white = null, alone = null;
        bool Surface(MosaicMember m) => surface != null && surface(m);
        Off(blended, () => kinds = KindRender(cam, members, m => Surface(m) ? seedYellow : seedCyan, image));
        // a standalone group (blendedLayers null) has no layer that counts: no opacity images; members without a surface member need no
        // "alone" image (each render here holds GPU memory until the batch ends: MosaicTest.render runs close to the device's budget)
        if (blendedLayers != null)
        {
            black = KindRender(cam, members, m => seedBlack, image);
            white = KindRender(cam, members, m => seedWhite, image);
        }
        if (members.Any(Surface))
        {
            var memberRs = new HashSet<Renderer>(members.Select(m => m.Renderer));
            var others = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => !memberRs.Contains(r) && (keep == null || !keep.Contains(r))).ToList();   // keep: what makes the image (a mirror's surface)
            others.AddRange(members.Where(m => !Surface(m)).Select(m => m.Renderer));
            Off(others, () => alone = KindRender(cam, members, m => seedYellow, image));
        }
        bool Yellow(Color c) => c.r > 0.9f && c.g > 0.9f && c.b < 0.1f;
        bool Cyan(Color c) => c.r < 0.1f && c.g > 0.9f && c.b > 0.9f;
        float B = Mathf.Max(1f, block);
        var vis = new Dictionary<long, int>(); var all = new Dictionary<long, int>(); var v3 = new Dictionary<long, int>();
        var keyOf = new long[w * h];
        var visible = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                long key = ((long)Mathf.FloorToInt((x + 0.5f - anchor.x) / B) << 32) ^ (uint)Mathf.FloorToInt((y + 0.5f - anchor.y) / B);
                keyOf[i] = key;
                bool s = Yellow(kinds[i]), t = Cyan(kinds[i]);
                if (alone != null && Yellow(alone[i])) all[key] = all.TryGetValue(key, out var a0) ? a0 + 1 : 1;
                if (!s && !t) continue;
                float opacity = black == null ? 0f : 1f - Mathf.Max(white[i].r - black[i].r, Mathf.Max(white[i].g - black[i].g, white[i].b - black[i].b));
                if (opacity >= MosaicLayerPass.Theta) { sc.Hidden++; continue; }
                visible[i] = true;
                if (t) { sc.Visible3D++; v3[key] = v3.TryGetValue(key, out var a1) ? a1 + 1 : 1; }
                else { sc.Visible++; vis[key] = vis.TryGetValue(key, out var a2) ? a2 + 1 : 1; }
            }
        var seeded = new HashSet<long>();
        foreach (var key in vis.Keys.Concat(v3.Keys).Distinct())
        {
            sc.Blocks++;
            if (v3.ContainsKey(key)) { seeded.Add(key); sc.Seeds3D++; continue; }
            int f = all.TryGetValue(key, out var ff) ? ff : 0;
            if (vis[key] >= MosaicWidePass.SeedK * f) seeded.Add(key); else sc.BelowK++;
        }
        sc.Seeds = seeded.Count;
        var o = new bool[w * h];
        for (int i = 0; i < o.Length; i++) o[i] = visible[i] && seeded.Contains(keyOf[i]);
        return o;
    }

    /// <summary>The record of a member renderer and the character it belongs to (null for a standalone member), or (null, null).</summary>
    internal static (MosaicMember m, MosaicState s) RecordOf(Renderer r)
    {
        foreach (var s in MosaicSet.LiveStates()) foreach (var m in s.Members) if (m != null && m.Renderer == r) return (m, s);
        foreach (var m in MosaicSet.Standalone()) if (m != null && m.Renderer == r) return (m, null);
        return (null, null);
    }

    /// <summary>
    /// A group's grid by the judge (SPEC 5.6 item 4 and its 73f note), apart from the pass: the bounds are the box around the members' region
    /// spheres (the region's centroid through its skinning matrix: the blend of the region bones' matrices by their weights, else the
    /// renderer's own; radius = the region's radius times that matrix's largest axis scale); D = 2 x the box's half-diagonal x the pixels per
    /// unit at the box centre's view depth; the anchor is the box centre projected into the render target (x right, y up); B in render pixels
    /// = s x max(4, ceil(L / 100), round(D / (12 s))), s the capture's downscale <paramref name="k"/> (render scale 1), L the output's long
    /// side. The projection is the camera's own from its field of view (or orthographic size) at the target's aspect.
    /// </summary>
    internal static (float block, Vector2 anchor, float diameter) JudgeGrid(Camera cam, int width, int height, int k, IList<MosaicMember> unit)
    {
        var box = new Bounds();
        bool any = false;
        foreach (var m in unit)
        {
            if (m == null || !m.Renderer) continue;
            var reg = m.Region ?? new MosaicRegion();
            var M = m.Renderer.localToWorldMatrix;
            if (m.RegionBones.Length > 0)
            {
                var acc = new Matrix4x4();
                bool bone = false;
                for (int i = 0; i < m.RegionBones.Length; i++)
                {
                    if (!m.RegionBones[i]) continue;
                    var bm = m.RegionBones[i].localToWorldMatrix * m.RegionBind[i];
                    for (int e = 0; e < 16; e++) acc[e] += bm[e] * m.RegionWeights[i];
                    bone = true;
                }
                if (bone) M = acc;
            }
            var c = M.MultiplyPoint3x4(reg.Centroid);
            float sMax = Mathf.Max(((Vector3)M.GetColumn(0)).magnitude, Mathf.Max(((Vector3)M.GetColumn(1)).magnitude, ((Vector3)M.GetColumn(2)).magnitude));
            if (!any) { box = new Bounds(c, Vector3.zero); any = true; }
            box.Encapsulate(new Bounds(c, Vector3.one * (2f * reg.Radius * sMax)));
        }
        if (!any) return (0f, Vector2.zero, 0f);
        float aspect = width / (float)height;
        bool ortho = cam.orthographic;
        var proj = ortho ? Matrix4x4.Ortho(-cam.orthographicSize * aspect, cam.orthographicSize * aspect, -cam.orthographicSize, cam.orthographicSize, cam.nearClipPlane, cam.farClipPlane)
                         : Matrix4x4.Perspective(cam.fieldOfView, aspect, cam.nearClipPlane, cam.farClipPlane);
        var vp = cam.worldToCameraMatrix.MultiplyPoint(box.center);
        float z = Mathf.Max(-vp.z, cam.nearClipPlane);
        var clip = proj * new Vector4(vp.x, vp.y, vp.z, 1f);
        float w = ortho ? 1f : clip.w;
        if (!ortho && w <= 1e-6f) return (0f, Vector2.zero, 0f);
        var anchor = new Vector2((clip.x / w * 0.5f + 0.5f) * width, (clip.y / w * 0.5f + 0.5f) * height);
        float ppu = height * Mathf.Abs(proj.m11) / (ortho ? 2f : 2f * Mathf.Max(z, 1e-4f));
        float diameter = 2f * box.extents.magnitude * ppu;
        float s = Mathf.Max(1, k);
        int longOut = Mathf.CeilToInt(Mathf.Max(width, height) / s);
        float block = s * Mathf.Max(4f, Mathf.Max(Mathf.Ceil(longOut / 100f), Mathf.Round(diameter / s / 12f)));
        return (block, anchor, diameter);
    }

    /// <summary>
    /// The walks' (b) under the 73f rule: the wide pass's grid from a coverage render, the seeded member pixels by the judge's own count,
    /// then RvWide on them (coverage against their 1.5-block dilation; the changed pixels against the grid). <paramref name="fp"/> (the walk's
    /// own visible footprint) is not used for the expectation; blocks below SeedK need no cover.
    /// </summary>
    static (bool ran, float block, int groups, int cover, int miss, int blocks, int mixed, int changed) RvWideSeeded(Camera cam, int w, int h, CharaContext ctx, bool[] fp, SeedCount sc)
    {
        MosaicWide.Enabled = true;
        MosaicWide.DebugView = true;
        int e0 = MosaicWideFeature.EnqueuedCount;
        Render(cam, w, h);
        MosaicWide.DebugView = false;
        MosaicWide.Enabled = false;
        if (MosaicWideFeature.EnqueuedCount == e0 || MosaicWideFeature.LastGroups.Count == 0) return RvWide(cam, w, h, fp);
        var g = MosaicWideFeature.LastGroups[0];
        sc.Ran = true;
        sc.Block = g.Block;
        var seeded = SeededPixels(cam, w, h, ctx, g.Block, g.Anchor, sc);
        return RvWide(cam, w, h, seeded);
    }
}
