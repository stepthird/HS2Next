// MosaicTest, the rendering rule with cloth: measured as 6.7's RV rows were, on a draped and on a live garment, images in memory only and
// judged by numbers. HERO107 wears his top as cloth (every other garment and accessory hidden, his member on as in the clothed views, the marker on the member's own
// texture); the idle row runs and the view follows the member from the one of nine directions that shows it most at each moment (16 units away). Per moment:
//   (a) 0 marker pixels in the footprint, and the marker shows in that footprint with the mosaic left out (the positive control);
//   (b) the coverage of the wide method holds the footprint dilated by 1.5 blocks, the changed pixels form flat blocks.
// A moment under 150 px of footprint is not judged. ClothTest.render reports the numbers (ClothRule returns them; nothing is checked here).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next;
using HS2Next.Chara.Mosaic;
using HS2Next.Content;
using HS2Next.Motion.Animation;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using static MakerTestKit;
using Object = UnityEngine.Object;

public static partial class MosaicTest
{
    internal sealed class ClothRuleResult
    {
        public string Mode;
        public int Moments, Judged, NotJudged, Markers, NoControl, LeastControl = int.MaxValue, LeastFootprint = int.MaxValue;
        public int Covered, Ran, Miss, Blocks, Mixed;
        public float ClothMoved;
        public string Error;
        public readonly List<string> Lines = new List<string>();
    }

    /// <summary>The rule at <paramref name="moments"/> moments of the idle row with HERO107's top as cloth, still (draped first) or live.</summary>
    internal static ClothRuleResult ClothRule(MakerCoreTest.Harness h, bool live, int moments = RvMoments)
    {
        var res = new ClothRuleResult { Mode = live ? "live" : "draped" };
        var idle = CharaAnimation.Resolve(h.Catalog.LoadStudioLists(), ContentIds.Vanilla, 19, 0, 0);
        MakerEditTest.Node node = null;
        var saved = new List<(Material m, Texture t)>();
        int frameMs = ClothPart.SettleFrameMs;
        try
        {
            node = NodeOf(h, MaleCard);
            var rt = node.Runtime;
            var part = new ClothPart();
            rt.AddPart(part, part.Dispose);
            var ctx = node.Real.Context;
            for (int k = 1; k < ctx.Clothes.Length; k++) if (ctx.Clothes[k]) ctx.Clothes[k].SetActive(false);
            foreach (var a in ctx.Accessories) if (a?.Object) a.Object.SetActive(false);
            var nDan = HS2Next.Chara.Edit.EditContext.Find(ctx.Body.transform, "N_dan");
            if (nDan) nDan.gameObject.SetActive(true);
            foreach (var s in ctx.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var focus = Member(ctx, "cm_o_dan00");
            if (focus == null) { res.Error = "no member cm_o_dan00"; return res; }
            var anim = CharaAnimation.Of(ctx.Root);
            if (idle != null && anim != null) { anim.Load(idle); anim.Speed = 1f; }
            rt.SetPaused(true);
            rt.Step(RvSettle, RvDt);
            // the top as cloth
            var worn = part.Worn(node.Id)?.FirstOrDefault(p => ClothPartKeys.Same(p.Part, "clothes:top"));
            var w = worn?.Renderers.Where(x => x.Readable).OrderByDescending(x => x.Vertices).FirstOrDefault();
            if (w == null) { res.Error = "HERO107 wears no readable top"; return res; }
            var block = ((CharaNodeState)rt.Model.Find(node.Id).State).Cloth.Clone();
            ClothEdits.Use(block, w.Key, live ? ClothPartEntry.ModeLive : ClothPartEntry.ModeStill, null, out _);
            var er = node.Session.Commands.Execute(new ClothEditCommand(node.Id, block), ExecuteOptions.NotRecorded);
            if (!er.Ok) { res.Error = "the cloth edit: " + er.Message; return res; }
            rt.Apply();
            var inst = part.CharaState(node.Id)?.Instances.FirstOrDefault(i => i.Key.Equals(w.Key));
            if (inst == null) { res.Error = "no instance of " + w.Key; return res; }
            var srcV = inst.Source.vertices;
            if (!live)
            {
                ClothPart.SettleFrameMs = 200;
                var run = part.Settle(node.Id, new[] { w.Key }, 120, ExecuteOptions.NotRecorded);
                for (int f = 0; f < 4000 && !run.Done; f++) rt.Step(1, RvDt);
                rt.Apply();
                inst = part.CharaState(node.Id).Instances.First(i => i.Key.Equals(w.Key));
                res.Lines.Add("the settle: " + (run.ErrorCode ?? string.Join(", ", run.Results.Select(r => $"{r.Steps} steps, settled {r.Settled}"))));
            }
            var hips = ctx.BodyBones["cf_J_Hips"];
            var localView = Quaternion.Inverse(hips.rotation) * new Vector3(0f, -.8f, .6f).normalized;
            var marker = Wv3mChecker(2048, 5);
            foreach (var mm in MosaicSet.StateOf(ctx).Members)
                foreach (var mat in mm.Renderer.sharedMaterials)
                    if (mat && mat.HasProperty("_MainTex") && !saved.Exists(x => x.m == mat)) { saved.Add((mat, mat.GetTexture("_MainTex"))); mat.SetTexture("_MainTex", marker); }
            NewLight();
            var camA = NewCam(false, AntialiasingMode.None);
            var camB = NewCam(true, AntialiasingMode.None);
            float moved = 0f;
            for (int i = 0; i < moments; i++)
            {
                if (i > 0) rt.Step(RvActiveFrames, RvDt);
                res.Moments++;
                var cv = inst.Copy ? inst.Copy.vertices : srcV;
                if (live)
                {
                    var x = inst.Sim.State.X;
                    var a = inst.Sim.State.Anchor;
                    for (int q = 0; q < x.Length; q++) moved = Mathf.Max(moved, Unity.Mathematics.math.distance(x[q], a[q]));
                }
                else for (int q = 0; q < cv.Length; q++) moved = Mathf.Max(moved, Vector3.Distance(cv[q], srcV[q]));
                // the view that shows the member most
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
                    int fpHalf = RvFootprint(camA, RvW / 2, RvH / 2, ctx, 0).Count(b => b);
                    if (fpHalf > most) { most = fpHalf; best = v; }
                }
                Aim(camA, c, views[best], RvView);
                Aim(camB, c, views[best], RvView);
                // (a)
                MosaicWide.Enabled = false;
                Render(camA, RvW, RvH);
                var fp = RvFootprint(camA, RvW, RvH, ctx);
                int fpn = fp.Count(b => b);
                if (fpn < RvLeastFootprint) { res.NotJudged++; res.Lines.Add($"m{i:00}: view {best}, footprint {fpn} px NOT JUDGED"); continue; }
                res.Judged++;
                var px = Render(camA, RvW, RvH);
                int mk = Markers(px, fp), ctrl = 0;
                WithoutMosaic(ctx, marker, () => ctrl = Markers(Render(camA, RvW, RvH), fp));
                res.Markers += mk;
                if (ctrl == 0) res.NoControl++;
                res.LeastControl = Math.Min(res.LeastControl, ctrl);
                res.LeastFootprint = Math.Min(res.LeastFootprint, fpn);
                // (b)
                Render(camB, RvW, RvH);
                var fpb = RvFootprint(camB, RvW, RvH, ctx, 0);
                var sc = new SeedCount();
                var wd = RvWideSeeded(camB, RvW, RvH, ctx, fpb, sc);   // 73f: the seeds by the judge's own count
                res.Covered++;
                if (wd.ran) res.Ran++;
                res.Miss += wd.miss; res.Blocks += wd.blocks; res.Mixed += wd.mixed;
                res.Lines.Add($"m{i:00}: view {best}, footprint {fpn} px, markers {mk}, left out {ctrl}; (b) block {wd.block:F1} px, coverage {wd.cover} px, uncovered {wd.miss} px, {wd.blocks} blocks, {wd.mixed} mixed; {sc}");
            }
            res.ClothMoved = moved;
        }
        catch (Exception e) { res.Error = e.GetType().Name + ": " + e.Message + " " + e.StackTrace; }
        finally
        {
            foreach (var (m, t) in saved) if (m) m.SetTexture("_MainTex", t);
            MosaicWide.Enabled = false;
            ClothPart.SettleFrameMs = frameMs;
            Cleanup();
            node?.Dispose();
        }
        return res;
    }
}
