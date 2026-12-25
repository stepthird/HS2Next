// MosaicTest, the rendering rule with drapes that expose the body: measured as 6.7's RV rows were, images in memory only,
// judged by numbers. BR-Chan wears her top and bottom as cloth (her other garments and accessories hidden), the masks at coverage; the top lifted over the
// chest and the bottom pulled down by fixed drags (the runtime's command path); the idle row runs and the view follows her member from the one of nine
// directions that shows it most at each moment (16 units away). Per moment: (a) 0 marker pixels in the footprint, the marker shows there with the mosaic
// left out (the positive control); (b) the wide coverage holds the footprint dilated by 1.5 blocks, the changed pixels flat blocks. A moment under 150 px
// of footprint is not judged. DV2: the mosaic set (members, their materials and region bones) byte-equal with coverage on and off. DV3: under each switch
// state the set's members stay and the wide pass draws. DrapeTest.render reports the numbers (DrapeRule returns them; nothing is checked here).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HS2Next;
using HS2Next.Chara;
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
    internal sealed class DrapeRuleResult
    {
        public int Moments, Judged, NotJudged, Markers, NoControl, LeastControl = int.MaxValue, LeastFootprint = int.MaxValue;
        public int Covered, Ran, Miss, Blocks, Mixed, Short, Textures, SetSize;
        public float TopMoved, BottomMoved;
        public bool SetEqual, NoSwitchOff;
        public string SetDetail = "", SwitchDetail = "", Error;
        public readonly List<string> Lines = new List<string>();
    }

    /// <summary>
    /// The mosaic set as bytes: each member's renderer path, its materials (name, shader, keywords, every float, colour, vector and texture property by
    /// name, render queue; <see cref="MaterialLeakProbe.State"/>) and region bones. One line per member.
    /// </summary>
    static string SetBytes(CharaContext ctx)
    {
        var sb = new StringBuilder();
        foreach (var m in MosaicSet.StateOf(ctx).Members)
        {
            sb.Append(m.Path).Append('|').Append(m.Mode).Append('|').Append(m.Renderer ? m.Renderer.name : "null").Append('|');
            foreach (var mat in m.Materials)
            {
                if (!mat) { sb.Append("null;"); continue; }
                sb.Append(mat.name).Append(',').Append(mat.shader ? mat.shader.name : "-").Append(',').Append(string.Join(" ", mat.shaderKeywords)).Append(';');
                sb.Append(string.Join("&", MaterialLeakProbe.State(mat).Select(kv => kv.Key + "=" + kv.Value))).Append(';');
            }
            foreach (var b in m.RegionBones) sb.Append(b ? b.name : "null").Append(',');
            sb.Append('\n');
        }
        return sb.ToString();
    }

    static string SetHash(CharaContext ctx) => HashOf(SetBytes(ctx));

    static string HashOf(string bytes)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(bytes))).Replace("-", "").Substring(0, 16);
    }

    /// <summary>Where two <see cref="SetBytes"/> texts first differ: the member line and the first differing material entry, at most 300 characters.</summary>
    static string FirstSetDifference(string a, string b)
    {
        var la = a.Split('\n'); var lb = b.Split('\n');
        for (int i = 0; i < Math.Max(la.Length, lb.Length); i++)
        {
            string x = i < la.Length ? la[i] : "(none)", y = i < lb.Length ? lb[i] : "(none)";
            if (x == y) continue;
            var sa = x.Split('&', ';'); var sb = y.Split('&', ';');
            int j = 0;
            while (j < sa.Length && j < sb.Length && sa[j] == sb[j]) j++;
            string s = $"member line {i} ({x.Split('|')[0]}): '{(j < sa.Length ? sa[j] : "(none)")}' -> '{(j < sb.Length ? sb[j] : "(none)")}'";
            return s.Length > 300 ? s.Substring(0, 300) + "..." : s;
        }
        return "no difference";
    }

    /// <summary>
    /// The masked outfit of the coverage rows (DY4-DY6, DV1's second walk), chosen once by the lead's fixed rule from runtime evidence (16:40,
    /// phase72_R runs\mask_fixture.txt): on BR-Chan the first base-game female top, bottom and bra in id order whose game mask hides at least 1 % of
    /// its texels after the masks unit - top 240 #2 (body _AlphaMask cf_bodymask_01, 4.45 %), bottom 241 #3 (_AlphaMask2 cf_bodybotmask_short,
    /// 2.58 %, MaskLowerType 1), bra 242 #1 with that top (cf_bramask_01, 37.41 %). BR-Chan's own top and bottom carry no game mask.
    /// </summary>
    internal static readonly (string path, string item)[] MaskedOutfit =
    {
        ("appearance.coord.clothes.top.item", "illusion.hs2#2"),
        ("appearance.coord.clothes.bottom.item", "illusion.hs2#3"),
        ("appearance.coord.clothes.innerTop.item", "illusion.hs2#1"),
    };

    /// <summary>DV1's walk; <paramref name="masked"/>: the second walk on <see cref="MaskedOutfit"/> (the bra kept on), coverage on.</summary>
    internal static DrapeRuleResult DrapeRule(MakerCoreTest.Harness h, int moments = RvMoments, bool masked = false)
    {
        var res = new DrapeRuleResult();
        var idle = CharaAnimation.Resolve(h.Catalog.LoadStudioLists(), ContentIds.Vanilla, 19, 0, 0);
        MakerEditTest.Node node = null;
        var saved = new List<(Material m, Texture t)>();
        try
        {
            node = NodeOf(h, FemaleCard);
            var rt = node.Runtime;
            var part = new ClothPart();
            rt.AddPart(part, part.Dispose);
            if (masked)
            {
                var ops = new StudioOps(rt);
                foreach (var (path, item) in MaskedOutfit)
                {
                    var op = ops.ChangeItem(new[] { node.Id }, path, item);
                    res.Lines.Add($"the masked outfit: {path} {item} {(op == null || op.Ok ? "worn" : op.Code + " " + op.Message)}");
                }
                rt.Apply();
            }
            var ctx = node.Real.Context;
            for (int k = masked ? 3 : 2; k < ctx.Clothes.Length; k++) if (ctx.Clothes[k]) ctx.Clothes[k].SetActive(false);
            foreach (var a in ctx.Accessories) if (a?.Object) a.Object.SetActive(false);
            foreach (var s in ctx.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var focus = Member(ctx, "o_mnpb");
            if (focus == null) { res.Error = "no member o_mnpb"; return res; }
            var anim = CharaAnimation.Of(ctx.Root);
            if (idle != null && anim != null) { anim.Load(idle); anim.Speed = 1f; }
            rt.SetPaused(true);
            rt.Step(RvSettle, RvDt);
            // the top and the bottom as cloth, the masks at coverage
            var worn = part.Worn(node.Id);
            ClothWornRenderer Pick(string p) => worn?.FirstOrDefault(q => ClothPartKeys.Same(q.Part, p))?.Renderers.Where(x => x.Readable).OrderByDescending(x => x.Vertices).FirstOrDefault();
            var wt = Pick("clothes:top");
            var wb = Pick("clothes:bottom");
            if (wt == null || wb == null) { res.Error = "BR-Chan wears no readable top or bottom"; return res; }
            var block = ((CharaNodeState)rt.Model.Find(node.Id).State).Cloth.Clone();
            ClothEdits.Use(block, wt.Key, ClothPartEntry.ModeStill, null, out _);
            ClothEdits.Use(block, wb.Key, ClothPartEntry.ModeStill, null, out _);
            ClothEdits.SetMasks(block, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out _);
            node.Session.Commands.Execute(new ClothEditCommand(node.Id, block), ExecuteOptions.NotRecorded);
            rt.Apply();
            var r = node.Real;
            var spine = AdvancedPoseResolver.Resolve(r, "cf_J_Spine01");
            var hips = ctx.BodyBones["cf_J_Hips"];
            // the fixed drags: the top up over the chest, the bottom down; the sessions tick with the scene clock paused and still (frames without a
            // step: the walk's start state does not depend on how many frames a session took; the lead's ruling after render2's m00)
            DrapeRun Drag(ClothGarmentKey key, Vector3 at, List<Vector3> path)
            {
                var run = part.BeginSession(node.Id, key, new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.6f, Strength = 1f, At = at, Points = path, StepsPer = 60, Relax = true }, ExecuteOptions.NotRecorded);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (!run.Done && sw.Elapsed.TotalSeconds < 120) { rt.Tick(RvDt); System.Threading.Thread.Sleep(1); }
                rt.Apply();
                return run;
            }
            var rTop = Drag(wt.Key, spine.TransformPoint(new Vector3(0, -0.5f, 1)), new List<Vector3> { spine.TransformPoint(new Vector3(0, 1.0f, 2.5f)), spine.TransformPoint(new Vector3(0, 2.5f, 2.5f)) });
            var bx = new Vector3[part.Instance(node.Id, wb.Key)?.Particles ?? 0];
            part.WorldNow(node.Id, wb.Key, bx);
            int lo = -1;
            for (int i = 0; i < bx.Length; i++) { var l = hips.InverseTransformPoint(bx[i]); if (l.z < 0f) continue; if (lo < 0 || bx[i].y < bx[lo].y) lo = i; }
            var rBot = lo >= 0 ? Drag(wb.Key, bx[lo], new List<Vector3> { bx[lo] + Vector3.down * 1.5f, bx[lo] + Vector3.down * 3f }) : null;
            res.TopMoved = rTop.Session?.Moved ?? 0f;
            res.BottomMoved = rBot?.Session?.Moved ?? 0f;
            res.Textures = ClothMasks.OwnedTextures;
            res.Lines.Add($"the drags: top {(rTop.ErrorCode ?? "ok")} moved {rTop.Session?.Moved:F3}, bottom {(rBot?.ErrorCode ?? "ok")} moved {rBot?.Session?.Moved:F3}; coverage textures {res.Textures}; the clock's steps {rt.Clock.Steps}");

            // DV2 / DV3: the mosaic set and its drawing under every switch state
            string bytesOn = SetBytes(ctx);
            string setOn = HashOf(bytesOn);
            res.SetSize = MosaicSet.StateOf(ctx).Members.Count;
            var states = new[] { ClothMaskSet.Game, ClothMaskSet.Off, ClothMaskSet.Coverage };
            var hashes = new List<string>();
            var differs = new List<string>();
            var camT = NewCam(true, AntialiasingMode.None);
            bool allDraw = true;
            foreach (var st in states)
            {
                var b2 = ((CharaNodeState)rt.Model.Find(node.Id).State).Cloth.Clone();
                ClothEdits.SetMasks(b2, st, st, st, out _);
                node.Session.Commands.Execute(new ClothEditCommand(node.Id, b2), ExecuteOptions.NotRecorded);
                rt.Apply();
                string bytes = SetBytes(ctx);
                string hash = HashOf(bytes);
                hashes.Add(hash);
                if (hash != setOn) differs.Add(st + ": " + FirstSetDifference(bytesOn, bytes));
                Aim(camT, MosaicCamera.RegionMatrix(focus).MultiplyPoint3x4(focus.Region.Centroid), (hips.rotation * new Vector3(0f, -.8f, .6f)).normalized, RvView);
                MosaicWide.Enabled = true;
                int e0 = MosaicWideFeature.EnqueuedCount;
                Render(camT, RvW, RvH);
                MosaicWide.Enabled = false;
                allDraw &= MosaicWideFeature.EnqueuedCount > e0 && MosaicSet.StateOf(ctx).Members.Count == res.SetSize;
            }
            res.SetEqual = hashes.All(x => x == setOn);
            res.SetDetail = "set " + setOn + "; game / off / coverage " + string.Join(" / ", hashes) + (differs.Count > 0 ? "; differs: " + string.Join("; ", differs) : "");
            res.NoSwitchOff = allDraw;
            res.SwitchDetail = "the wide pass drew under each state " + allDraw;
            // the marker on the members' own textures
            var localView = Quaternion.Inverse(hips.rotation) * new Vector3(0f, -.8f, .6f).normalized;
            var marker = Wv3mChecker(2048, 5);
            foreach (var mm in MosaicSet.StateOf(ctx).Members)
                foreach (var mat in mm.Renderer.sharedMaterials)
                    if (mat && mat.HasProperty("_MainTex") && !saved.Exists(x => x.m == mat)) { saved.Add((mat, mat.GetTexture("_MainTex"))); mat.SetTexture("_MainTex", marker); }
            NewLight();
            var camA = NewCam(false, AntialiasingMode.None);
            var camB = NewCam(true, AntialiasingMode.None);
            var covers = new List<(int i, int cover, int miss)>();
            for (int i = 0; i < moments; i++)
            {
                if (i > 0) rt.Step(RvActiveFrames, RvDt);
                else
                {
                    var blk = ((CharaNodeState)rt.Model.Find(node.Id).State).Cloth;
                    res.Lines.Add($"m00's state: drapes top {blk.Find(wt.Key)?.Drape} bottom {blk.Find(wb.Key)?.Drape}; pose digest {part.CharaState(node.Id)?.PoseDigest(0.05f, 0.01f)}");
                }
                res.Moments++;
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
                Render(camB, RvW, RvH);
                var fpb = RvFootprint(camB, RvW, RvH, ctx, 0);
                var sc = new SeedCount();
                var wd = RvWideSeeded(camB, RvW, RvH, ctx, fpb, sc);   // 73f: the seeds by the judge's own count
                res.Covered++;
                if (wd.ran) res.Ran++;
                res.Miss += wd.miss; res.Blocks += wd.blocks; res.Mixed += wd.mixed;
                covers.Add((i, wd.cover, wd.miss));
                res.Lines.Add($"m{i:00}: view {best}, footprint {fpn} px, markers {mk}, left out {ctrl}; (b) block {wd.block:F1} px, coverage {wd.cover} px, uncovered {wd.miss} px, {wd.blocks} blocks, {wd.mixed} mixed; {sc}");
            }
            if (covers.Count > 0)
            {
                var cs = covers.Select(x => x.cover).OrderBy(x => x).ToList();
                int med = cs[cs.Count / 2];
                var shortM = covers.Where(x => x.miss > 0 || x.cover < 0.6 * med).ToList();
                res.Short = shortM.Count;
                res.Lines.Add($"short coverage moments: {shortM.Count} of {covers.Count} (coverage {cs[0]}..{cs[cs.Count - 1]} px, median {med})" + (shortM.Count > 0 ? " " + string.Join(" ", shortM.Select(x => $"m{x.i:00} {x.cover}/{x.miss}")) : ""));
            }
        }
        catch (Exception e) { res.Error = e.GetType().Name + ": " + e.Message + " " + e.StackTrace; }
        finally
        {
            foreach (var (m, t) in saved) if (m) m.SetTexture("_MainTex", t);
            MosaicWide.Enabled = false;
            Cleanup();
            node?.Dispose();
        }
        return res;
    }
}
