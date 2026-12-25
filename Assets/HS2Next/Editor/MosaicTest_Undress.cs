// MosaicTest, the rendering rule while garments are slid, taken off, torn and grabbed (OV1-OV7): 7.2's DV1 method
// (MosaicTest_Drape.cs) per moment, on a character that UndressTest.render drives through the runtime's command paths. Images stay in memory and are judged
// by numbers: per moment the view on the member o_mnpb from the one of nine directions that shows it most (16 units away), its footprint. A moment is
// judged (the lead's reading of 11:30) as (v) visible: footprint >= 150 px, (a) 0 marker pixels in the footprint with the mosaic drawn and the marker
// shown there with the mosaic left out (the positive control, in memory), (b) the wide coverage holds the footprint dilated by 1.5 blocks with flat
// blocks; or as (c) covered: footprint 0 px in all nine views and 0 marker pixels in the whole frame; or (the lead's ruling after v3) as (m) marker
// only: a footprint under 150 px with the member seen (above 0 px at full size, or 0 px after erosion while the half-size un-eroded probe of the best
// view saw it) and 0 marker pixels in the whole frame. A moment that is none of these is NOT JUDGED, counted and named. Nothing is checked here: the
// numbers go back to UndressTest, which judges them. The mosaic set's bytes (OV6) and the wide pass under a switch (OV7) are read here too.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next;
using HS2Next.Chara;
using HS2Next.Chara.Mosaic;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class MosaicTest
{
    /// <summary>One walk's numbers (the shape of <see cref="DrapeRuleResult"/>).</summary>
    internal sealed class UndressWalk
    {
        public int Moments, Judged, NotJudged, Markers, NoControl, LeastControl = int.MaxValue, LeastFootprint = int.MaxValue;
        /// <summary>Judged moments by kind (11:30): (v) the member visible, (c) covered in every view (footprint 0, no marker in the frame), (m) marker only
        /// (the member seen under 150 px, no marker in the frame).</summary>
        public int JudgedVisible, JudgedCovered, JudgedMarkerOnly;
        /// <summary>Of the (m) moments, those whose eroded full-size footprint is 0 px while the half-size un-eroded probe of the best view saw the member.</summary>
        public int MarkerOnlyErodedZero;
        public int Covered, Ran, Miss, Blocks, Mixed, Short;
        public readonly List<string> Lines = new List<string>();
        public readonly List<string> NotJudgedNames = new List<string>();
        readonly List<(string label, int cover, int miss)> covers = new List<(string, int, int)>();
        /// <summary>Whether the moment of <paramref name="label"/> was judged (null: no such moment).</summary>
        public readonly Dictionary<string, bool> JudgedOf = new Dictionary<string, bool>(StringComparer.Ordinal);

        internal void Cover(string label, int cover, int miss) => covers.Add((label, cover, miss));

        /// <summary>The short coverage moments (DV1's line): a miss, or coverage under 0.6 x the walk's median.</summary>
        public void Close()
        {
            if (covers.Count == 0) return;
            var cs = covers.Select(x => x.cover).OrderBy(x => x).ToList();
            int med = cs[cs.Count / 2];
            var shortM = covers.Where(x => x.miss > 0 || x.cover < 0.6 * med).ToList();
            Short = shortM.Count;
            Lines.Add($"short coverage moments: {shortM.Count} of {covers.Count} (coverage {cs[0]}..{cs[cs.Count - 1]} px, median {med})" + (shortM.Count > 0 ? " " + string.Join(" ", shortM.Select(x => $"{x.label} {x.cover}/{x.miss}")) : ""));
        }
    }

    /// <summary>The production pipeline, a light, the marker and the two cameras of a walk (DV1's), around UndressTest.render's groups.</summary>
    internal sealed class UndressRender : IDisposable
    {
        readonly Pipeline pipe;
        readonly Texture2D marker;
        readonly Camera camA, camB;
        readonly Light light;
        public bool Ok => pipe.Ok;
        public string Device => UnityEngine.SystemInfo.graphicsDeviceType.ToString();

        public UndressRender()
        {
            pipe = new Pipeline();
            if (!pipe.Ok) return;
            light = NewLight();
            marker = Wv3mChecker(2048, 5);
            camA = NewCam(false, AntialiasingMode.None);
            camB = NewCam(true, AntialiasingMode.None);
        }

        public void Dispose()
        {
            Cleanup();
            pipe.Dispose();
        }

        /// <summary>The cameras and the light in the character's scene (a preview scene when the host made one).</summary>
        string Place(CharaContext ctx)
        {
            var s = ctx.Root.scene;
            bool preview = EditorSceneManager.IsPreviewScene(s);
            foreach (var go in new[] { camA.gameObject, camB.gameObject, light.gameObject })
                if (go.scene != s) SceneManager.MoveGameObjectToScene(go, s);
            camA.scene = preview ? s : default;
            camB.scene = preview ? s : default;
            return (preview ? "preview scene " : "scene ") + s.name;
        }

        /// <summary>The view's direction in the hips' frame (DV1's: from below and in front).</summary>
        public static Vector3 LocalView(CharaContext ctx) => Quaternion.Inverse(ctx.BodyBones["cf_J_Hips"].rotation) * new Vector3(0f, -.8f, .6f).normalized;

        /// <summary>One moment of a walk: DV1's view, footprint, marker, positive control and wide coverage; a moment under 150 px is counted and named.</summary>
        public void Moment(UndressWalk w, CharaContext ctx, Vector3 localView, string label)
        {
            int i = w.Moments++;
            string name = $"m{i:00} {label}";
            var focus = Member(ctx, "o_mnpb");
            if (focus == null) { w.NotJudged++; w.NotJudgedNames.Add(name); w.JudgedOf[label] = false; w.Lines.Add(name + ": no member o_mnpb NOT JUDGED"); return; }
            string where = i == 0 ? "; " + Place(ctx) : "";
            var hips = ctx.BodyBones["cf_J_Hips"];
            foreach (var s in ctx.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var c = MosaicCamera.RegionMatrix(focus).MultiplyPoint3x4(focus.Region.Centroid);
            var n = (hips.rotation * localView).normalized;
            var ax = Vector3.Cross(n, Mathf.Abs(n.y) < .9f ? Vector3.up : Vector3.right).normalized;
            var ay = Vector3.Cross(n, ax);
            float c4 = Mathf.Cos(40f * Mathf.Deg2Rad), s4 = Mathf.Sin(40f * Mathf.Deg2Rad), c7 = Mathf.Cos(70f * Mathf.Deg2Rad), s7 = Mathf.Sin(70f * Mathf.Deg2Rad);
            var views = new[] { n, (c4 * n + s4 * ax).normalized, (c4 * n - s4 * ax).normalized, (c4 * n + s4 * ay).normalized, (c4 * n - s4 * ay).normalized,
                                (c7 * n + s7 * ax).normalized, (c7 * n - s7 * ax).normalized, (c7 * n + s7 * ay).normalized, (c7 * n - s7 * ay).normalized };
            int best = 0, most = -1;
            for (int v = 0; v < views.Length; v++)
            {
                Aim(camA, c, views[v], RvView);
                int half = RvFootprint(camA, RvW / 2, RvH / 2, ctx, 0).Count(b => b);
                if (half > most) { most = half; best = v; }
            }
            Aim(camA, c, views[best], RvView);
            Aim(camB, c, views[best], RvView);
            MosaicWide.Enabled = false;
            Render(camA, RvW, RvH);
            var fp = RvFootprint(camA, RvW, RvH, ctx);
            int fpn = fp.Count(b => b);
            if (fpn == 0 && most == 0)
            {
                // (c) covered in all nine views: the marker on the members, the whole frame read
                int mk0 = 0;
                WithMarker(ctx, () => mk0 = Markers(Render(camA, RvW, RvH), null));
                w.Markers += mk0;
                w.Judged++;
                w.JudgedCovered++;
                w.JudgedOf[label] = true;
                w.Lines.Add($"{name}: footprint 0 px in all nine views, markers in the whole frame {mk0} JUDGED (c covered){where}");
                return;
            }
            if (fpn < RvLeastFootprint)
            {
                // (m) marker only: the member shows but too small for the control; the whole frame read with the marker on the members
                int mk1 = 0;
                WithMarker(ctx, () => mk1 = Markers(Render(camA, RvW, RvH), null));
                if (mk1 == 0)
                {
                    w.Judged++;
                    w.JudgedMarkerOnly++;
                    if (fpn == 0) w.MarkerOnlyErodedZero++;
                    w.JudgedOf[label] = true;
                    w.Lines.Add($"{name}: view {best}, footprint {fpn} px (the most of the nine at half size {most}), markers in the whole frame 0 JUDGED (m marker only){where}");
                    return;
                }
                w.NotJudged++;
                w.NotJudgedNames.Add(name);
                w.JudgedOf[label] = false;
                w.Lines.Add($"{name}: view {best}, footprint {fpn} px (the most of the nine at half size {most}), markers in the whole frame {mk1} NOT JUDGED{where}");
                return;
            }
            w.Judged++;
            w.JudgedVisible++;
            w.JudgedOf[label] = true;
            int mk = 0, ctrl = 0;
            WithMarker(ctx, () =>
            {
                mk = Markers(Render(camA, RvW, RvH), fp);
                WithoutMosaic(ctx, marker, () => ctrl = Markers(Render(camA, RvW, RvH), fp));
            });
            w.Markers += mk;
            if (ctrl == 0) w.NoControl++;
            w.LeastControl = Math.Min(w.LeastControl, ctrl);
            w.LeastFootprint = Math.Min(w.LeastFootprint, fpn);
            Render(camB, RvW, RvH);
            var fpb = RvFootprint(camB, RvW, RvH, ctx, 0);
            var sc = new SeedCount();
            var wd = RvWideSeeded(camB, RvW, RvH, ctx, fpb, sc);   // 73f: the seeds by the judge's own count
            MosaicWide.Enabled = false;
            w.Covered++;
            if (wd.ran) w.Ran++;
            w.Miss += wd.miss; w.Blocks += wd.blocks; w.Mixed += wd.mixed;
            w.Cover(name, wd.cover, wd.miss);
            w.Lines.Add($"{name}: view {best}, footprint {fpn} px, markers {mk}, left out {ctrl}; (b) block {wd.block:F1} px, coverage {wd.cover} px, uncovered {wd.miss} px, {wd.blocks} blocks, {wd.mixed} mixed; {sc}{where}");
        }

        /// <summary>The marker on the members' own textures around <paramref name="a"/> (restored after it: a rebuild between moments keeps its own materials).</summary>
        void WithMarker(CharaContext ctx, Action a)
        {
            var saved = new List<(Material m, Texture t)>();
            foreach (var mm in MosaicSet.StateOf(ctx).Members)
                foreach (var mat in mm.Renderer.sharedMaterials)
                    if (mat && mat.HasProperty("_MainTex") && !saved.Exists(x => x.m == mat)) { saved.Add((mat, mat.GetTexture("_MainTex"))); mat.SetTexture("_MainTex", marker); }
            try { a(); }
            finally { foreach (var (m, t) in saved) if (m) m.SetTexture("_MainTex", t); }
        }

        /// <summary>
        /// OV7 (DV3's form): the wide pass draws on the member's view with the mosaic as it is now, and the set keeps its members; the enqueued passes and the
        /// members counted.
        /// </summary>
        public (bool draws, int members) WideDraws(CharaContext ctx)
        {
            Place(ctx);
            var focus = Member(ctx, "o_mnpb");
            if (focus == null) return (false, 0);
            var hips = ctx.BodyBones["cf_J_Hips"];
            Aim(camB, MosaicCamera.RegionMatrix(focus).MultiplyPoint3x4(focus.Region.Centroid), (hips.rotation * new Vector3(0f, -.8f, .6f)).normalized, RvView);
            MosaicWide.Enabled = true;
            int e0 = MosaicWideFeature.EnqueuedCount;
            Render(camB, RvW, RvH);
            MosaicWide.Enabled = false;
            int members = MosaicSet.StateOf(ctx).Members.Count;
            return (MosaicWideFeature.EnqueuedCount > e0, members);
        }
    }

    /// <summary>The mosaic set as bytes (OV6; the DV2 form: each member's path, mode, renderer, materials and region bones) and its hash and size.</summary>
    internal static string UndressSetBytes(CharaContext ctx) => SetBytes(ctx);
    internal static string UndressSetHash(CharaContext ctx) => SetHash(ctx);
    internal static int UndressSetSize(CharaContext ctx) => MosaicSet.StateOf(ctx).Members.Count;

    /// <summary>The member o_mnpb's region centre (world), or null.</summary>
    internal static Vector3? UndressRegionCentre(CharaContext ctx)
    {
        var m = Member(ctx, "o_mnpb");
        return m == null ? (Vector3?)null : MosaicCamera.RegionMatrix(m).MultiplyPoint3x4(m.Region.Centroid);
    }

    /// <summary>(OV5, OV7) Renderers under <paramref name="root"/> that are a mosaic member of <paramref name="ctx"/> or draw one of its members' materials, or
    /// carry a member's name; their names.</summary>
    internal static List<string> UndressMembersIn(GameObject root, CharaContext ctx)
    {
        var l = new List<string>();
        if (!root) return l;
        var set = MosaicSet.StateOf(ctx).Members;
        var names = new HashSet<string>(set.Where(m => m.Renderer).Select(m => m.Renderer.name), StringComparer.Ordinal) { "o_mnpa", "o_mnpb", "cm_o_dan00", "cm_o_dan_f", "o_dankon", "o_dan_f", "o_gomu" };
        var mats = new HashSet<Material>(set.Where(m => m.Renderer).SelectMany(m => m.Renderer.sharedMaterials).Where(x => x));
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            if (set.Any(m => m.Renderer == r) || names.Contains(r.name) || r.sharedMaterials.Any(x => x && mats.Contains(x))) l.Add(r.name);
        return l;
    }
}
