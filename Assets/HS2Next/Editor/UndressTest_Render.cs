// UndressTest.render (graphics edit mode, the production URP asset, -syncShaders, 15.5, 17.2): images in memory only,
// judged by numbers; nothing is written as an image. Every group runs in both variants (the lead's rule of 05:47): the fixture's plain use at the origin,
// and the panel's «Make cloth» with her root at (0, 10, 0).
//   OB5   the masked outfit's top taken off with C's stage D: the item in group 731406 at the garment's area-weighted centroid; its mesh equals the copy at
//         stage D as the bake stored it (vertices, triangles, weights, bind poses: 7.2 DO6's form; the built renderer's readback printed); undo removes it
//         and puts the state and the drape back;
//         redo makes them (present: the item's triangles)
//   OB6   a torn garment's bake equals its copy (a hole on her top's back: added vertices, removed triangles; present: added > 0)
//   OB8g  a piece's item (UndressTest_Piece.cs, part Render_L_Piece): at stage D the copy draws the piece alone and the capture equals it; undo / redo
//   (OB7's map part is the player row's, UndressCheck.player: a map does not load in this edit-mode host; the lead's ruling after v1a)
//   OT10  coverage after a hole over the masked bottom's front at the hips (lower coverage): the revealed body vertices increase (present: the reveal before)
//   OV1-OV5  the five walks of 15.5 (36 moments each, MosaicTest's DV1 method: a marker and a positive control per moment; the bar, the lead's reading of
//         11:30 and after v3: at least 30 of 36 judged and at least 18 of them visible (v); a moment covered in all nine views (c) or with a footprint
//         under 150 px (m) is judged by 0 markers in the whole frame):
//         OV1 her bottom and the masked outfit's slid from the waist to the knees by cloth.slide in 18 stages each; OV2 cloth.takeoff of the masked top,
//         then the masked bottom, then her inner bottom (12 moments each: the stages' boundaries and fractions from a first take-off without the item,
//         undone; the frame the state turns off and the item appears; 30 frames later); OV3 cloth.cut hole over the masked bottom's front at the hips,
//         then the idle row plays; OV4 a grab of the masked top's hem moved 2 units away by cloth.grab.move in 36 stages (the masked bottom's slot off);
//         OV5 the items of the three take-offs on the floor, she beside them, the idle row plays
//   OV6   the mosaic set's bytes equal before and after each operation (slide, tear, cut, hole, grab, follow, take-off; present: the set's size)
//   OV7   no switch turns the mosaic off (masks game / off / coverage x tearable false / true, and after a take-off: the wide pass draws, the set keeps its
//         members); the baked item holds no mosaic member
// The fixture of the walks hides what 7.2's DV1 hid, by the clothes state (a slot off; accessories inactive): the region shows when the garments leave it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using HS2Next.Chara;
using HS2Next.ClothKernel;
using HS2Next.Content.Studio;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Bake;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using UnityEngine;

public static partial class UndressTest
{
    const int WalkMoments = 36, WalkLeastJudged = 30, WalkLeastVisible = 18, WalkFrames = 8;
    const string MaskedTop = "clothes:top", MaskedBottom = "clothes:bottom", InnerBottom = "clothes:innerBottom";

    static int[] KindsFrom(int from) => Enumerable.Range(from, Math.Max(0, 8 - from)).ToArray();

    /// <summary>
    /// A walk's scene: BR-Chan (physics and look off) still at Idle_00; <paramref name="masked"/>: MosaicTest.MaskedOutfit worn (7.2's coverage fixture);
    /// the clothes kinds <paramref name="off"/> off by state (not recorded); accessories inactive; the parts made cloth by the variant (panel: her root at
    /// (0, 10, 0) and «Make cloth»), the field ready; the three mask switches at coverage. Keys in the parts' order, or null.
    /// </summary>
    static (Host h, string br, List<ClothGarmentKey> keys) WalkScene(bool panel, bool masked, int[] off, params string[] parts)
    {
        var h = NewHost();
        string br = BrChan(h, physics: false);
        Idle(h, br);
        if (masked)
            foreach (var (path, item) in MosaicTest.MaskedOutfit)
            {
                var op = h.Ops.ChangeItem(new[] { br }, path, item);
                if (op != null && !op.Ok) { Check($"the masked outfit: {path} {item} (setup)", false, op.Code + " " + op.Message); return (h, br, null); }
            }
        h.Rt.ApplyNow();
        h.Frames(2);
        if (off.Length > 0)
        {
            var st = h.Ops.SetClothesStates(new[] { br }, off.Select(k => (k, 2)).ToList(), false, ExecuteOptions.NotRecorded);
            if (!st.Ok) { Check("the fixture's slots off (setup)", false, st.Code + " " + st.Message); return (h, br, null); }
            h.Rt.ApplyNow();
            h.Frames(2);
        }
        HideAccessories(h, br);
        var keys = new List<ClothGarmentKey>();
        for (int i = 0; i < parts.Length; i++)
        {
            string renderer = parts[i] == "clothes:bottom" && !masked ? BottomRenderer : parts[i] == "clothes:top" && !masked ? TopRenderer : Worn(h, br, parts[i])?.Renderer;
            if (renderer == null) { Check("a worn readable renderer on " + parts[i] + " (setup)", false, "none"); return (h, br, null); }
            var k = panel ? PanelCloth(h, br, parts[i], renderer, i == 0) : Use(h, br, parts[i], ClothPartEntry.ModeStill, renderer);
            if (k == null) return (h, br, null);
            keys.Add(k.Value);
        }
        if (!panel && BakeField(h, br) == null) return (h, br, null);
        Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool _));
        h.Rt.ApplyNow();
        h.Frames(2);
        Info($"scene ({VariantText(panel)}): {(masked ? "the masked outfit" : "her own outfit")}, kinds off [{string.Join(", ", off)}], cloth {string.Join(", ", keys.Select(k => k.Part + " " + k.Renderer))}, masks coverage");
        return (h, br, keys);
    }

    static void HideAccessories(Host h, string br)
    {
        var ctx = h.Rt.FindChara(br)?.Context;
        if (ctx?.Accessories == null) return;
        foreach (var a in ctx.Accessories) if (a?.Object && a.Object.activeSelf) a.Object.SetActive(false);
    }

    /// <summary>One moment of a walk on her member (the accessories kept inactive; <paramref name="apply"/>: the model applied first).</summary>
    static void WalkMoment(MosaicTest.UndressRender r, MosaicTest.UndressWalk w, Host h, string br, Vector3 lv, string label, bool apply = true)
    {
        if (apply) h.Rt.ApplyNow();
        HideAccessories(h, br);
        r.Moment(w, h.Rt.FindChara(br).Context, lv, label);
    }

    /// <summary>A walk's lines, its numbers and DV1's two checks: (a) markers and the control in at least 30 of 36 judged moments, (b) the wide coverage.</summary>
    static void JudgeWalk(string id, string vt, MosaicTest.UndressWalk w)
    {
        w.Close();
        foreach (var l in w.Lines) Info(id + vt + " " + l);
        string least = w.LeastControl == int.MaxValue ? "-" : w.LeastControl.ToString();
        Measure($"{id}{vt}: {w.Moments} moments, {w.Judged} judged ({w.JudgedVisible} v visible, {w.JudgedCovered} c covered, {w.JudgedMarkerOnly} m marker only, {w.MarkerOnlyErodedZero} of them 0 px after erosion){(w.NotJudged > 0 ? " (not judged: " + string.Join("; ", w.NotJudgedNames) + ")" : "")}; markers {w.Markers}, least left out {least}, least footprint {(w.LeastFootprint == int.MaxValue ? "-" : w.LeastFootprint.ToString())} px; (b) uncovered {w.Miss} px, {w.Blocks} blocks, {w.Mixed} mixed; short coverage moments {w.Short} of {w.Covered}");
        Check($"{id}{vt} (a) 0 marker pixels in each judged moment (v: in the footprint, the marker shown there with the mosaic left out; c, m: in the whole frame) (present: {w.Judged} of {w.Moments} moments judged, {w.JudgedVisible} v + {w.JudgedCovered} c + {w.JudgedMarkerOnly} m; at least {WalkLeastJudged} of {WalkMoments} and {WalkLeastVisible} v; least control {least} px)",
              w.Moments == WalkMoments && w.Judged >= WalkLeastJudged && w.JudgedVisible >= WalkLeastVisible && w.Markers == 0 && w.NoControl == 0, $"{w.Markers} marker pixels, {w.NoControl} without control");
        Check($"{id}{vt} (b) the wide coverage holds each visible moment's dilated footprint, flat blocks", w.JudgedVisible > 0 && w.Covered == w.JudgedVisible && w.Ran == w.Covered && w.Miss == 0 && w.Blocks > 0 && w.Mixed == 0,
              $"uncovered {w.Miss} px, mixed {w.Mixed}, the pass ran in {w.Ran} of {w.Covered}");
    }

    /// <summary>The kept free particle at the garment's mid height farthest behind her (along -forward).</summary>
    static int BackParticle(Host h, string k, ClothGarmentKey key, Vector3[] x)
    {
        var st = Inst(h, k, key).Sim.State;
        var (fwd, _) = Axes(h, k);
        float lo = float.PositiveInfinity, hi = float.NegativeInfinity;
        for (int i = 0; i < x.Length; i++) { lo = Math.Min(lo, x[i].y); hi = Math.Max(hi, x[i].y); }
        float y0 = lo + 0.4f * (hi - lo), y1 = lo + 0.7f * (hi - lo);
        int best = -1;
        float bz = float.PositiveInfinity;
        for (int i = 0; i < x.Length; i++)
        {
            if ((st.Flags[i] & (ClothFlags.Stray | ClothFlags.Frozen)) != 0 || st.InvMass[i] <= 0f || x[i].y < y0 || x[i].y > y1) continue;
            float d = Vector3.Dot(x[i], fwd);
            if (d < bz) { bz = d; best = i; }
        }
        return best;
    }

    /// <summary>cloth.cut's hole (radius <paramref name="radius"/>) at the garment's kept particle nearest the member o_mnpb's region centre; the run, the
    /// point and its distance from the centre.</summary>
    static (DrapeRun run, Vector3 at, float dist) HoleOverRegion(Host h, string br, string part, ClothGarmentKey key, float radius)
    {
        var c = MosaicTest.UndressRegionCentre(h.Rt.FindChara(br).Context);
        if (c == null) { Check("the member o_mnpb (setup)", false, "none"); return (new DrapeRun { Done = true, ErrorCode = "internal", Error = "no member" }, Vector3.zero, float.NaN); }
        var x = Here(h, br, key);
        var stray = StrayMask(Inst(h, br, key));
        int best = -1;
        float bd = float.PositiveInfinity;
        for (int i = 0; i < x.Length; i++)
        {
            if (stray[i]) continue;
            float d = Vector3.Distance(x[i], c.Value);
            if (d < bd) { bd = d; best = i; }
        }
        var at = x[best];
        var run = Wait(h, h.Ops.UndressCut(br, part, key.Renderer, "hole", at: at, radius: radius, o: ExecuteOptions.From(CommandSource.User)), "cloth.cut hole");
        Info($"the hole: at the kept particle {best} {V(at)}, {F(bd, 3)} from the region's centre {V(c.Value)}, radius {F(radius, 2)}: {run.ErrorCode ?? "ok"} {run.Error}; removed {run.Session?.Removed}, added {run.Session?.Added}, clipped {run.Session?.Clipped}");
        return (run, at, bd);
    }

    /// <summary>A take-off through cloth.takeoff's op (StudioOps.UndressTakeOff), waited by real time; the run (null when refused) and the item.</summary>
    static (TakeOffRun run, TakeOffMade made) TakeOffItem(Host h, string br, string part, bool item = true, Vector3? at = null)
    {
        var op = h.Ops.UndressTakeOff(br, part, null, item, at, o: ExecuteOptions.From(CommandSource.User));
        if (!op.Ok) { Info($"cloth.takeoff {part}: refused {op.Code} {op.Message}"); return (null, null); }
        var run = op.Value as TakeOffRun;
        h.Until(() => run == null || run.Done, 180);
        h.Rt.ApplyNow();
        h.Frames(2);
        return (run, run?.Result?.StageD?.Value as TakeOffMade);
    }

    /// <summary>The drawn points (vertices referenced by a triangle) of an item's renderers, world, as drawn now.</summary>
    static List<Vector3> ItemDrawn(Host h, string item, out int triangles)
    {
        triangles = 0;
        var l = new List<Vector3>();
        var holder = h.Rt.FindItem(item)?.HolderObject;
        if (!holder) return l;
        foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
        {
            Mesh m = null;
            bool baked = false;
            if (r is SkinnedMeshRenderer s && s.sharedMesh) { m = new Mesh(); s.BakeMesh(m, true); baked = true; }
            else if (r.GetComponent<MeshFilter>() is MeshFilter mf && mf.sharedMesh) m = mf.sharedMesh;
            if (!m) continue;
            var v = m.vertices;
            var used = new bool[v.Length];
            for (int sm = 0; sm < m.subMeshCount; sm++)
            {
                var t = m.GetTriangles(sm);
                triangles += t.Length / 3;
                foreach (int i in t) used[i] = true;
            }
            var M = baked ? Matrix4x4.TRS(r.transform.position, r.transform.rotation, Vector3.one) : r.transform.localToWorldMatrix;
            for (int i = 0; i < v.Length; i++) if (used[i]) l.Add(M.MultiplyPoint3x4(v[i]));
            if (baked) UnityEngine.Object.DestroyImmediate(m);
        }
        return l;
    }

    static void Render_C_Bake()
    {
        using (var rend = new MosaicTest.UndressRender())
        {
            if (!Check("the production URP asset and a graphics device (the bake and coverage groups)", rend.Ok, rend.Device)) return;

            Group("OB5", "the masked outfit's top taken off with graphics (C's stage D): the item in group 731406 at the garment's centroid, its mesh = the copy at stage D; undo and redo", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, new int[0], MaskedTop);
                    try
                    {
                        if (keys == null) continue;
                        var key = keys[0];
                        var dm = typeof(StudioOps).GetMethod("UndressStageD", BindingFlags.Instance | BindingFlags.NonPublic);
                        if (!Check($"OB5{vt}: C's stage D (StudioOps.UndressStageD) found (setup)", dm != null)) continue;
                        var ops = h.Ops;
                        var inst0 = Inst(h, br, key);
                        ulong copyBefore = MeshHash(inst0.Copy);
                        string drapeBefore = DrapeName(h, br, key);
                        int stateBefore = ClothesStates(h, br)[0];
                        int undo0 = Entries(h);
                        Vector3[] dv = null;
                        int[][] di = null;
                        BoneWeight[] dw = null;
                        Matrix4x4[] dbp = null;
                        Vector3 centroid = Vector3.zero;
                        double area = 0;
                        int dCalls = 0;
                        var run = h.Part.TakeOff(br, new TakeOffBegin
                        {
                            Part = MaskedTop,
                            StageD = f =>
                            {
                                dCalls++;
                                // the copy at stage D as drawn (the fallen shape), and its posed surface's area-weighted centroid (6.8's formula)
                                var inst = Inst(h, br, f.Fell[0]);
                                var copy = inst.Copy;
                                dv = copy.vertices;
                                di = Enumerable.Range(0, copy.subMeshCount).Select(s => copy.GetTriangles(s)).ToArray();
                                dw = BakeMeshes.Weights4(copy, null);
                                dbp = copy.bindposes;
                                var posed = new Mesh();
                                inst.Smr.BakeMesh(posed, true);
                                var M = Matrix4x4.TRS(inst.Smr.transform.position, inst.Smr.transform.rotation, Vector3.one);
                                var world = posed.vertices.Select(p => M.MultiplyPoint3x4(p)).ToArray();
                                UnityEngine.Object.DestroyImmediate(posed);
                                double sx = 0, sy = 0, sz = 0, sa = 0;
                                BakeMeshes.Accumulate(world, di, Enumerable.Repeat(MeshTopology.Triangles, di.Length).ToArray(), ref sx, ref sy, ref sz, ref sa);
                                area = sa;
                                if (sa > 0) centroid = new Vector3((float)(sx / sa), (float)(sy / sa), (float)(sz / sa));
                                return (OpResult)dm.Invoke(ops, new object[] { f, true, "clothes0", null, ExecuteOptions.From(CommandSource.User) });
                            },
                        });
                        h.Until(() => run.Done, 180);
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var res = run.Result;
                        var made = res.StageD?.Value as TakeOffMade;
                        string item = made?.Item;
                        var ist = item == null ? null : h.Rt.Model.Find(item)?.State as ItemNodeState;
                        var holder = item == null ? null : h.Rt.FindItem(item)?.HolderObject;
                        Info($"OB5{vt}: take-off {run.ErrorCode ?? "ok"} {run.Error}; steps {res.SlideSteps} / {res.LiftSteps} / {res.FallSteps}, D calls {dCalls}; item {item ?? "none"} ({made?.Name}; unavailable {made?.Unavailable ?? "-"}), ref {ist?.Ref}, group {ist?.Group}, category {ist?.Category}");
                        // the item's mesh against the copy at D
                        SkinnedMeshRenderer ism = null;
                        if (holder) ism = holder.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.sharedMesh && dv != null && s.sharedMesh.vertexCount == dv.Length)
                                          ?? holder.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s => s.sharedMesh);
                        var im = ism ? ism.sharedMesh : null;
                        // the item's bake mesh as the bake stored it (the scene's resources; DO6's form, the lead's ruling after v1a)
                        MeshData sd = null;
                        string sdInfo = "no bake on the item";
                        if (ist?.Bake != null)
                        {
                            var set = BakeBlobSet.Gather(ist.Bake.Id, ist.Bake.Main, ist.Bake.Data, h.Rt.Model.File.Res, null, null, "OB5");
                            sdInfo = $"stored set {set.Status}";
                            if (set.Main != null)
                            {
                                var bd = BakeBlobs.FromMain(set.Main);
                                int sri = bd.Renderers.FindIndex(q => q.Node >= 0 && q.Node < bd.Nodes.Count && bd.Nodes[q.Node].Name == key.Renderer && q.Mesh >= 0);
                                var blob = sri >= 0 ? set.Get(bd.Meshes[bd.Renderers[sri].Mesh].Blob) : null;
                                if (blob != null) sd = BakeBlobs.FromMesh(BakeMeshData.FromBlob(blob), bd.Meshes[bd.Renderers[sri].Mesh].Name);
                                sdInfo += $", renderers {bd.Renderers.Count}, meshes {bd.Meshes.Count}, the garment's renderer {sri}, its mesh {(sd == null ? "none" : sd.V.Length + " vertices")}";
                            }
                        }
                        bool v = sd != null && dv != null && sd.V.SequenceEqual(dv);
                        bool tri = sd != null && di != null && sd.Idx.Length == di.Length && Enumerable.Range(0, di.Length).All(s => sd.Idx[s].SequenceEqual(di[s]));
                        bool wts = sd?.W != null && dw != null && sd.W.SequenceEqual(dw);
                        bool bp = sd?.Bp != null && dbp != null && sd.Bp.SequenceEqual(dbp);
                        // the built renderer's readback (information): the weights through the legacy setter read back by GetAllBoneWeights
                        var iw = im ? BakeMeshes.Weights4(im, null) : null;
                        int wDiff = 0, iDiff = 0;
                        float wMax = 0f;
                        for (int q = 0; iw != null && dw != null && q < Math.Min(iw.Length, dw.Length); q++)
                        {
                            var a = iw[q]; var c = dw[q];
                            if (a.Equals(c)) continue;
                            wDiff++;
                            if (a.boneIndex0 != c.boneIndex0 || a.boneIndex1 != c.boneIndex1 || a.boneIndex2 != c.boneIndex2 || a.boneIndex3 != c.boneIndex3) iDiff++;
                            wMax = Math.Max(wMax, Math.Max(Math.Max(Math.Abs(a.weight0 - c.weight0), Math.Abs(a.weight1 - c.weight1)), Math.Max(Math.Abs(a.weight2 - c.weight2), Math.Abs(a.weight3 - c.weight3))));
                        }
                        Info($"OB5{vt}: {sdInfo}; the built renderer's mesh against the copy at D (information): vertices {(im && dv != null && im.vertices.SequenceEqual(dv))}, bind poses {(im && dbp != null && im.bindposes.SequenceEqual(dbp))}, weights read back differ at {wDiff} vertices ({iDiff} with other bone indices), the largest weight difference {G(wMax)}");
                        int itemTris = im ? Enumerable.Range(0, im.subMeshCount).Sum(s => im.GetTriangles(s).Length / 3) : 0;
                        var pos = holder ? holder.transform.position : Vector3.positiveInfinity;
                        float off = holder ? Vector3.Distance(pos, centroid) : float.PositiveInfinity;
                        Info($"OB5{vt}: the copy at D {dv?.Length} vertices, {di?.Sum(x => x.Length / 3)} triangles in {di?.Length} submeshes, {dbp?.Length} bind poses, area {F(area, 3)}, centroid {V(centroid)}; the item's renderer {(ism ? ism.name : "none")} {im?.vertexCount} vertices, {itemTris} triangles, {im?.bindposes.Length} bind poses, at {V(pos)} ({F(off, 5)} from the centroid)");
                        Check($"OB5{vt}: the item in group {AppItemRows.Group}, at the garment's area-weighted centroid within 0.005 (present: the item's triangles {itemTris})",
                              run.ErrorCode == null && dCalls == 1 && ist != null && ist.Group == AppItemRows.Group && off <= 0.005f && itemTris > 0, $"group {ist?.Group}, off {F(off, 5)}, D calls {dCalls}");
                        Check($"OB5{vt}: the item's bake mesh as stored equals the copy at stage D: vertices, triangles, weights (as the bake reads them), bind poses (DO6's form)", v && tri && wts && bp,
                              $"vertices {v}, triangles {tri}, weights {wts}, bind poses {bp}");
                        // undo: the item gone, the state and the drape back; redo: both made again
                        int entries = Entries(h) - undo0;
                        string label = TopLabel(h);
                        var u = h.Session.Commands.Undo();
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        bool gone = item != null && h.Rt.Model.Find(item) == null;
                        int stU = ClothesStates(h, br)[0];
                        var instU = Inst(h, br, key);
                        ulong copyU = instU?.Copy ? MeshHash(instU.Copy) : 0;
                        string drapeU = DrapeName(h, br, key);
                        var rd = h.Session.Commands.Redo();
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        bool back = item != null && h.Rt.Model.Find(item) != null;
                        int stR = ClothesStates(h, br)[0];
                        Check($"OB5{vt}: one entry «Take off»; undo removes the item and puts the state and the drape back (the copy's bits as before); redo makes them",
                              entries == 1 && label == "Take off" && u.Ok && gone && stU == stateBefore && copyU == copyBefore && drapeU == drapeBefore && rd.Ok && back && stR == 2,
                              $"entries +{entries} «{label}»; undo {u.Code ?? "ok"}: item gone {gone}, state {stU} (before {stateBefore}), copy {(copyU == copyBefore ? "equal" : "differs")}, drape {drapeU} (before {drapeBefore}); redo {rd.Code ?? "ok"}: item back {back}, state {stR}");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("OB6", "a torn garment's bake equals its copy: a hole on her top's back (added vertices, removed triangles); present: added > 0", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, panel);
                    try
                    {
                        if (key.Renderer == null) continue;
                        var x = Here(h, k, key);
                        int p = BackParticle(h, k, key, x);
                        var run = Wait(h, h.Ops.UndressCut(k, "clothes:top", key.Renderer, "hole", at: x[p], radius: 0.2f, o: ExecuteOptions.From(CommandSource.User)), "cloth.cut hole");
                        var inst = Inst(h, k, key);
                        var r = h.Rt.FindChara(k);
                        var job = BakeJob.OfChara(r, new BakeOptions { Parts = new List<string> { "clothes0" } });
                        try
                        {
                            var b = job.Capture.Bake;
                            int ri = b.Renderers.FindIndex(q => q.Node >= 0 && q.Node < b.Nodes.Count && b.Nodes[q.Node].Name == inst.Smr.name && q.Mesh >= 0);
                            var md = ri >= 0 ? b.Meshes[b.Renderers[ri].Mesh].Data : null;
                            var copy = inst.Copy;
                            bool v = md != null && md.V.SequenceEqual(copy.vertices);
                            bool tri = md != null && md.Idx.Length == copy.subMeshCount && Enumerable.Range(0, copy.subMeshCount).All(s => md.Idx[s].SequenceEqual(copy.GetTriangles(s)));
                            var cw4 = BakeMeshes.Weights4(copy, null);
                            bool wts = md != null && md.W != null && cw4 != null && md.W.SequenceEqual(cw4);
                            bool bp = md != null && md.Bp != null && md.Bp.SequenceEqual(copy.bindposes);
                            Info($"OB6{vt}: the hole at particle {p} {V(x[p])}: {run.ErrorCode ?? "ok"}; removed {run.Session?.Removed}, added {run.Session?.Added}; the instance: source {inst.SourceVertexCount} vertices, added {inst.AddedVertices}, operations {inst.TearOperations}, doubled {inst.Doubled}; copy {copy.vertexCount} vertices, {copy.triangles.Length / 3} triangles; route {md?.Route}");
                            Check($"OB6{vt}: the torn garment's bake equals its copy: vertices, triangles, weights, bind poses (present: added {inst.AddedVertices} > 0, removed {run.Session?.Removed} > 0)",
                                  run.ErrorCode == null && inst.AddedVertices > 0 && (run.Session?.Removed ?? 0) > 0 && v && tri && wts && bp,
                                  md == null ? "no mesh of that renderer in the bake" : $"vertices {v}, triangles {tri}, weights {wts}, bind poses {bp}");
                        }
                        finally { job.Dispose(); }
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("OT10", "coverage after a hole over the masked bottom's front at the hips (lower coverage): the revealed body vertices increase (present: the reveal before)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(3), MaskedBottom);
                    try
                    {
                        if (keys == null) continue;
                        // the coverage computed before the first read (DrapeTest DY5's refresh; the lead's ruling after v1a)
                        // the bottom draped first by a settle that is not recorded (DY4's; the lead's ruling 11:30): coverage is computed for a draped garment only
                        var st0 = h.Part.Settle(br, new[] { keys[0] }, 120, ExecuteOptions.NotRecorded);
                        h.Until(() => st0.Done);
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var cst = h.Part.CharaState(br);
                        cst.CoverageDirty = true;
                        cst.RefreshCoverage();
                        var c0 = h.Part.Coverage(br)?.Lower;
                        string s0 = c0?.State;
                        int r0 = c0?.Revealed ?? -1, v0 = c0?.Vertices ?? -1, t0 = c0?.Texels ?? -1;
                        var (run, at, dist) = HoleOverRegion(h, br, MaskedBottom, keys[0], 0.5f);
                        h.Rt.ApplyNow();
                        h.Frames(2);
                        var c1 = h.Part.Coverage(br)?.Lower;
                        Info($"OT10{vt}: the settle {(st0.Done ? st0.ErrorCode ?? "ok" : "not done")}; lower coverage before: state {s0}, revealed {r0} of {v0} vertices, {t0} texels; after the hole: state {c1?.State}, revealed {c1?.Revealed} of {c1?.Vertices}, {c1?.Texels} texels");
                        Check($"OT10{vt}: the revealed body vertices increase after the hole (present: the reveal before {r0} of {v0}, state {s0})",
                              run.ErrorCode == null && (run.Session?.Removed ?? 0) > 0 && s0 == "coverage" && v0 > 0 && c1?.State == "coverage" && (c1?.Revealed ?? -1) > r0, $"{r0} -> {c1?.Revealed}");
                    }
                    finally { h.Dispose(); }
                }
            });
        }
    }

    static void Render_V_Walks()
    {
        using (var rend = new MosaicTest.UndressRender())
        {
            if (!Check("the production URP asset and a graphics device (the walks)", rend.Ok, rend.Device)) return;

            Group("OV1", "the undress gesture: her bottom and the masked outfit's slid from the waist to the knees by cloth.slide in 18 stages, a moment after each (36 moments)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var w = new MosaicTest.UndressWalk();
                    var present = new List<string>();
                    bool ok = true;
                    foreach (bool masked in new[] { false, true })
                    {
                        string who = masked ? "masked" : "own";
                        var (h, br, keys) = WalkScene(panel, masked, KindsFrom(masked ? 3 : 2), MaskedBottom);
                        try
                        {
                            if (keys == null) { ok = false; continue; }
                            var key = keys[0];
                            var r = h.Rt.FindChara(br);
                            var lv = MosaicTest.UndressRender.LocalView(r.Context);
                            var row = h.Part.Openings(br, key)?.FirstOrDefault(o => o.Main);
                            if (row == null) { ok = false; present.Add(who + ": no main band"); continue; }
                            var kl = AdvancedPoseResolver.Resolve(r, "cf_J_LegLow01_L");
                            var kr = AdvancedPoseResolver.Resolve(r, "cf_J_LegLow01_R");
                            float uk = row.ProjectOnPath((kl.position + kr.position) * 0.5f), total = uk - row.PathAt;
                            float moved = 0f;
                            int refused = 0;
                            var crossed = new HashSet<string>();
                            for (int s = 1; s <= 18; s++)
                            {
                                var run = Wait(h, h.Ops.UndressSlide(br, MaskedBottom, key.Renderer, null, total / 18f, null, o: ExecuteOptions.From(CommandSource.User)), "cloth.slide");
                                if (run.ErrorCode != null) refused++;
                                else { moved += run.Session?.Moved ?? 0f; foreach (var c in run.Session?.Crossed ?? new List<string>()) crossed.Add(c); }
                                WalkMoment(rend, w, h, br, lv, $"{who} stage {s}");
                            }
                            present.Add($"{who} {key.Renderer}: the band at {F(row.PathAt, 3)} on its path, the knees at {F(uk, 3)}: asked {F(total, 3)} in 18 stages, moved {F(moved, 3)}, refused {refused}, crossed [{string.Join(", ", crossed)}]");
                            ok &= refused == 0 && total > 2f && moved >= 0.8f * total;
                        }
                        finally { h.Dispose(); }
                    }
                    JudgeWalk("OV1", vt, w);
                    Check($"OV1{vt}: present: both bottoms slid to the knees (moved >= 0.8 of the asked arclength; ON11), no slide refused", ok, string.Join("; ", present));
                }
            });

            Group("OV2", "the removal's frames: cloth.takeoff of the masked top, then the masked bottom, then her inner bottom; moments at the stages' boundaries and the frame the state turns off and the item appears (36 moments)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(4), MaskedTop, MaskedBottom, InnerBottom);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (keys == null) continue;
                        var lv = MosaicTest.UndressRender.LocalView(h.Rt.FindChara(br).Context);
                        bool ok = true;
                        string lastOff = null;
                        var present = new List<string>();
                        foreach (var (part, kind) in new[] { (MaskedTop, 0), (MaskedBottom, 1), (InnerBottom, 3) })
                        {
                            string name = part.Substring("clothes:".Length);
                            // pass 1: the same take-off without the item (fixed steps: pass 2 repeats its stages), then undone
                            var (r1, _) = TakeOffItem(h, br, part, false);
                            int S = r1?.Result?.SlideSteps ?? 0, L = r1?.Result?.LiftSteps ?? 0, Fa = r1?.Result?.FallSteps ?? 0;
                            var u = h.Session.Commands.Undo();
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            bool undone = u.Ok && ClothesStates(h, br)[kind] == 0;
                            int Q(int n, int a, int b) => Math.Max(1, (int)Math.Ceiling(n * (double)a / b));
                            var marks = new List<(string label, int stage, int at)>
                            {
                                ("A 1/5", 0, Q(S, 1, 5)), ("A 2/5", 0, Q(S, 2, 5)), ("A 3/5", 0, Q(S, 3, 5)), ("A 4/5", 0, Q(S, 4, 5)),
                                ("B start", 1, 1), ("B 1/2", 1, Q(L, 1, 2)), ("C start", 2, 1), ("C 1/3", 2, Q(Fa, 1, 3)), ("C 2/3", 2, Q(Fa, 2, 3)),
                            };
                            WalkMoment(rend, w, h, br, lv, name + " start");
                            int frameMs = ClothPart.SettleFrameMs;
                            ClothPart.SettleFrameMs = 1;
                            TakeOffRun run = null;
                            int late = 0;
                            try
                            {
                                var op = h.Ops.UndressTakeOff(br, part, null, true, null, o: ExecuteOptions.From(CommandSource.User));
                                run = op.Ok ? op.Value as TakeOffRun : null;
                                int mi = 0;
                                var sw = Stopwatch.StartNew();
                                while (run != null && !run.Done && sw.Elapsed.TotalSeconds < 180)
                                {
                                    h.App.Frame(Dt);
                                    System.Threading.Thread.Sleep(1);
                                    var rs = run.Result;
                                    while (mi < marks.Count && (marks[mi].stage == 0 ? rs.SlideSteps : marks[mi].stage == 1 ? rs.LiftSteps : rs.FallSteps) >= marks[mi].at)
                                    {
                                        WalkMoment(rend, w, h, br, lv, $"{name} {marks[mi].label} (steps {rs.SlideSteps}/{rs.LiftSteps}/{rs.FallSteps}{(run.Done ? ", after D" : "")})", apply: false);
                                        mi++;
                                    }
                                }
                                for (; mi < marks.Count; mi++, late++) WalkMoment(rend, w, h, br, lv, $"{name} {marks[mi].label} (not reached before the end)");
                            }
                            finally { ClothPart.SettleFrameMs = frameMs; }
                            h.Rt.ApplyNow();
                            var made = run?.Result?.StageD?.Value as TakeOffMade;
                            var holder = made?.Item == null ? null : h.Rt.FindItem(made.Item)?.HolderObject;
                            int state = ClothesStates(h, br)[kind];
                            lastOff = name + " off";
                            WalkMoment(rend, w, h, br, lv, lastOff, apply: false);
                            h.Frames(30);
                            WalkMoment(rend, w, h, br, lv, name + " off + 30 frames");
                            var rs2 = run?.Result;
                            bool same = rs2 != null && rs2.SlideSteps == S && rs2.LiftSteps == L && rs2.FallSteps == Fa;
                            present.Add($"{name}: pass 1 {S}/{L}/{Fa} (undone {undone}), pass 2 {rs2?.SlideSteps}/{rs2?.LiftSteps}/{rs2?.FallSteps} {run?.ErrorCode ?? (run == null ? "refused" : "ok")}, marks after the end {late}, forced {rs2?.Forced}, state {state}, item {made?.Item ?? "none"} shown {(holder ? holder.activeInHierarchy : false)}");
                            ok &= run != null && run.ErrorCode == null && undone && same && late == 0 && state == 2 && holder && holder.activeInHierarchy;
                        }
                        JudgeWalk("OV2", vt, w);
                        bool lastJudged = lastOff != null && w.JudgedOf.TryGetValue(lastOff, out bool j) && j;
                        Check($"OV2{vt}: the frame in which the last lower garment's slot turns off is a judged moment ({lastOff})", lastJudged);
                        Check($"OV2{vt}: present: three take-offs ended with the slot off and the item shown, each stage's moments in its frames (pass 2's steps = pass 1's)", ok, string.Join("; ", present));
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("OV3", "a hole over a protected region: cloth.cut hole over the masked bottom's front at the hips (lower coverage on), then the idle row plays (36 moments)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(3), MaskedBottom);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (keys == null) continue;
                        var lv = MosaicTest.UndressRender.LocalView(h.Rt.FindChara(br).Context);
                        var (run, at, dist) = HoleOverRegion(h, br, MaskedBottom, keys[0], 0.5f);
                        WalkMoment(rend, w, h, br, lv, "the hole");
                        Idle(h, br, 0f, 1f);
                        for (int i = 1; i < WalkMoments; i++)
                        {
                            h.Frames(WalkFrames);
                            WalkMoment(rend, w, h, br, lv, $"idle +{i * WalkFrames} frames");
                        }
                        JudgeWalk("OV3", vt, w);
                        Check($"OV3{vt}: present: the hole removed triangles over the region ({F(dist, 3)} from its centre)", run.ErrorCode == null && (run.Session?.Removed ?? 0) > 0, $"removed {run.Session?.Removed}");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("OV4", "a garment pulled away by a grab: the masked top's hem grabbed and moved 2 units away by cloth.grab.move in 36 stages (the masked bottom's slot off; 36 moments)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, new[] { 1 }.Concat(KindsFrom(3)).ToArray(), MaskedTop);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (keys == null) continue;
                        var key = keys[0];
                        var ctx = h.Rt.FindChara(br).Context;
                        var lv = MosaicTest.UndressRender.LocalView(ctx);
                        var x0 = Here(h, br, key);
                        var row = h.Part.Openings(br, key)?.FirstOrDefault(o => o.Main);
                        var hips = ctx.BodyBones["cf_J_Hips"].position;
                        var (fwd, _) = Axes(h, br);
                        if (!Check($"OV4{vt}: the top's hem band (setup)", row != null && row.Particles.Length > 0)) continue;
                        int p = row.Particles.OrderByDescending(i => Vector3.Dot(x0[i] - hips, fwd)).First();
                        var away = Vector3.ProjectOnPlane(x0[p] - hips, Vector3.up).normalized;
                        string gid = GrabOf(h.Ok(new { cmd = "cloth.grab", key = br, part = MaskedTop, renderer = key.Renderer, at = Arr(x0[p]), to = Arr(x0[p]), undo = false }, "cloth.grab of the hem"));
                        For(h, 0.3);
                        int refused = 0;
                        float reach = float.NaN;
                        for (int s = 1; s <= WalkMoments; s++)
                        {
                            var to = x0[p] + away * (2f * s / WalkMoments);
                            var run = Wait(h, h.Ops.UndressGrabMove(br, MaskedTop, key.Renderer, gid, ClothPoint.World(new Vec3(to.x, to.y, to.z)), null, ExecuteOptions.From(CommandSource.User)), "cloth.grab.move");
                            if (run.ErrorCode != null) refused++; else reach = run.Session?.Reach ?? float.NaN;
                            WalkMoment(rend, w, h, br, lv, $"stage {s} ({F(2f * s / WalkMoments, 3)} away)");
                        }
                        var x1 = Here(h, br, key);
                        float movedP = Vector3.Distance(x1[p], x0[p]);
                        JudgeWalk("OV4", vt, w);
                        Check($"OV4{vt}: present: the hem's grabbed particle moved >= 1.5 away (grab {gid}, the last reach printed), no move refused",
                              gid != null && refused == 0 && movedP >= 1.5f, $"particle {p} moved {F(movedP, 3)}, the last reach {F(reach, 4)}, refused {refused}");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("OV5", "the items on the floor: the masked top, bottom and her inner bottom taken off (three items), she beside them, the idle row plays (36 moments); no item holds a mosaic member", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, true, KindsFrom(4), MaskedTop, MaskedBottom, InnerBottom);
                    var w = new MosaicTest.UndressWalk();
                    try
                    {
                        if (keys == null) continue;
                        var ctx = h.Rt.FindChara(br).Context;
                        var lv = MosaicTest.UndressRender.LocalView(ctx);
                        int size0 = MosaicTest.UndressSetSize(ctx);
                        string set0 = MosaicTest.UndressSetHash(ctx);
                        var items = new List<string>();
                        var lines = new List<string>();
                        int memberHits = 0;
                        var (fwd, _) = Axes(h, br);
                        float feet = ClothFloor.FeetOf(h.Rt.FindChara(br));
                        foreach (var part in new[] { MaskedTop, MaskedBottom, InnerBottom })
                        {
                            var (run, made) = TakeOffItem(h, br, part);
                            if (made?.Item == null) { lines.Add($"{part}: no item ({run?.ErrorCode} {made?.Unavailable})"); continue; }
                            items.Add(made.Item);
                            var holder = h.Rt.FindItem(made.Item)?.HolderObject;
                            var hits = MosaicTest.UndressMembersIn(holder, ctx);
                            memberHits += hits.Count;
                            var pts = ItemDrawn(h, made.Item, out int tris);
                            float lowest = pts.Count > 0 ? pts.Min(q => q.y) : float.NaN;
                            float ahead = holder ? Vector3.Dot(holder.transform.position - ctx.BodyBones["cf_J_Hips"].position, fwd) : float.NaN;
                            lines.Add($"{part}: item {made.Item} \"{made.Name}\", renderers [{string.Join(", ", holder ? holder.GetComponentsInChildren<Renderer>(true).Select(x => x.name) : Enumerable.Empty<string>())}], {tris} triangles, lowest {F(lowest, 3)} (feet {F(feet, 3)}), {F(ahead, 3)} in front of her hips; mosaic members in it {hits.Count}{(hits.Count > 0 ? " [" + string.Join(", ", hits) + "]" : "")}");
                        }
                        foreach (var l in lines) Info("OV5" + vt + " " + l);
                        Idle(h, br, 0f, 1f);
                        for (int i = 0; i < WalkMoments; i++)
                        {
                            if (i > 0) h.Frames(WalkFrames);
                            WalkMoment(rend, w, h, br, lv, $"idle +{i * WalkFrames} frames");
                        }
                        JudgeWalk("OV5", vt, w);
                        int size1 = MosaicTest.UndressSetSize(ctx);
                        Check($"OV5{vt} (OV7): the baked items hold no mosaic member; her set keeps its members (present: {items.Count} items, the set's size {size0})",
                              items.Count == 3 && memberHits == 0 && size0 > 0 && size1 == size0, $"items {items.Count}, member hits {memberHits}, set {size0} -> {size1} ({set0} -> {MosaicTest.UndressSetHash(ctx)})");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("OV6", "the mosaic set's renderers, materials and protected bones byte-equal with and without each operation (slide, tear, cut, hole, grab, follow, take-off)", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, false, KindsFrom(2), MaskedTop, MaskedBottom);
                    try
                    {
                        if (keys == null) continue;
                        var top = keys[0];
                        var bottom = keys[1];
                        var ctx = h.Rt.FindChara(br).Context;
                        int size = MosaicTest.UndressSetSize(ctx);
                        var rows = new List<string>();
                        bool equal = true, present = true;
                        void Op(string what, Func<(bool did, string detail)> act)
                        {
                            string before = MosaicTest.UndressSetBytes(ctx);
                            var (did, detail) = act();
                            h.Rt.ApplyNow();
                            h.Frames(2);
                            ctx = h.Rt.FindChara(br).Context;
                            string after = MosaicTest.UndressSetBytes(ctx);
                            bool eq = before == after;
                            equal &= eq;
                            present &= did;
                            rows.Add($"{what}: {(eq ? "equal" : "DIFFERS")} ({MosaicTest.UndressSetHash(ctx)}); the operation {(did ? "acted" : "DID NOT ACT")}: {detail}");
                        }
                        var o = ExecuteOptions.From(CommandSource.User);
                        Op("slide (her bottom's waist by 1)", () => { var r = Wait(h, h.Ops.UndressSlide(br, MaskedBottom, bottom.Renderer, null, 1f, null, o: o), "cloth.slide"); return (r.ErrorCode == null && (r.Session?.Moved ?? 0f) > 0.5f, $"moved {F(r.Session?.Moved ?? 0f, 3)}"); });
                        Op("tear (S0-3's 1-unit pull of her tearable top)", () =>
                        {
                            TearValues(h, br, top, new { tearable = true });
                            var r = TearRun(h, br, top, S03Drag(h, br, top, true, 1f, out _), "Drag");
                            return (r.ErrorCode == null && (r.Session?.Splits ?? 0) > 0, $"splits {r.Session?.Splits}");
                        });
                        Op("cut (a line across her bottom's front)", () =>
                        {
                            var x = Here(h, br, bottom);
                            int p = FrontParticle(Inst(h, br, bottom), x);
                            var (fwd, right) = Axes(h, br);
                            var pts = Enumerable.Range(-2, 5).Select(i => x[p] + right * (0.2f * i)).ToList();
                            var r = Wait(h, h.Ops.UndressCut(br, MaskedBottom, bottom.Renderer, "line", points: pts, o: o), "cloth.cut line");
                            return (r.ErrorCode == null && (r.Session?.Clipped ?? 0) > 0, $"clipped {r.Session?.Clipped}, added {r.Session?.Added}");
                        });
                        Op("hole (radius 0.2 on her top's back)", () =>
                        {
                            var x = Here(h, br, top);
                            int p = BackParticle(h, br, top, x);
                            var r = Wait(h, h.Ops.UndressCut(br, MaskedTop, top.Renderer, "hole", at: x[p], radius: 0.2f, o: o), "cloth.cut hole");
                            return (r.ErrorCode == null && (r.Session?.Removed ?? 0) > 0, $"removed {r.Session?.Removed}");
                        });
                        string gid = null;
                        Vector3 gp = Vector3.zero;
                        Op("grab (her top's front to its point)", () =>
                        {
                            var x = Here(h, br, top);
                            int p = FrontParticle(Inst(h, br, top), x);
                            gp = x[p];
                            gid = GrabOf(h.Ok(new { cmd = "cloth.grab", key = br, part = MaskedTop, renderer = top.Renderer, at = Arr(gp), to = Arr(gp), undo = false }, "cloth.grab"));
                            For(h, 0.3);
                            return (gid != null && (h.Part.Grabs(br)?.Count ?? 0) > 0, $"grab {gid}, grabs {h.Part.Grabs(br)?.Count}");
                        });
                        Op("follow (cloth.grab.move 0.3 forward)", () =>
                        {
                            var to = gp + Axes(h, br).fwd * 0.3f;
                            var r = Wait(h, h.Ops.UndressGrabMove(br, MaskedTop, top.Renderer, gid, ClothPoint.World(new Vec3(to.x, to.y, to.z)), null, o), "cloth.grab.move");
                            return (r.ErrorCode == null && gid != null, $"reach {F(r.Session?.Reach ?? -1f, 4)}");
                        });
                        Op("take-off (her top, with the item)", () =>
                        {
                            var (r, made) = TakeOffItem(h, br, MaskedTop);
                            return (r != null && r.ErrorCode == null && made?.Item != null, $"item {made?.Item ?? "none"}, state {ClothesStates(h, br)[0]}");
                        });
                        foreach (var l in rows) Info("OV6" + vt + " " + l);
                        Check($"OV6{vt}: the mosaic set's bytes equal before and after each of the 7 operations (present: the set's size {size}; each operation acted)", size > 0 && equal && present && rows.Count == 7,
                              $"{rows.Count(l => l.Contains(": equal"))} of {rows.Count} equal, acted {present}");
                    }
                    finally { h.Dispose(); }
                }
            });

            Group("OV7", "no switch turns the mosaic off (masks game / off / coverage x tearable false / true, and after a take-off): the wide pass draws, the set keeps its members; the item holds no member", () =>
            {
                foreach (bool panel in Variants)
                {
                    string vt = Vt(panel);
                    var (h, br, keys) = WalkScene(panel, false, KindsFrom(2), MaskedTop, MaskedBottom);
                    try
                    {
                        if (keys == null) continue;
                        var ctx = h.Rt.FindChara(br).Context;
                        int size = MosaicTest.UndressSetSize(ctx);
                        var rows = new List<string>();
                        bool all = true;
                        foreach (var m in new[] { ClothMaskSet.Game, ClothMaskSet.Off, ClothMaskSet.Coverage })
                            foreach (bool tearable in new[] { false, true })
                            {
                                Edit(h, br, b => ClothEdits.SetMasks(b, m, m, m, out bool _));
                                foreach (var k in keys) TearValues(h, br, k, new { tearable });
                                h.Rt.ApplyNow();
                                h.Frames(2);
                                ctx = h.Rt.FindChara(br).Context;
                                var (draws, members) = rend.WideDraws(ctx);
                                all &= draws && members == size;
                                rows.Add($"masks {m}, tearable {tearable}: the wide pass drew {draws}, members {members}");
                            }
                        var (run, made) = TakeOffItem(h, br, MaskedTop);
                        ctx = h.Rt.FindChara(br).Context;
                        var (d2, m2) = rend.WideDraws(ctx);
                        var hits = made?.Item == null ? null : MosaicTest.UndressMembersIn(h.Rt.FindItem(made.Item)?.HolderObject, ctx);
                        all &= d2 && m2 == size;
                        rows.Add($"after the top's take-off (state {ClothesStates(h, br)[0]}, item {made?.Item ?? "none"}): the wide pass drew {d2}, members {m2}; members in the item {hits?.Count.ToString() ?? "-"}");
                        foreach (var l in rows) Info("OV7" + vt + " " + l);
                        Check($"OV7{vt}: under each of the 7 switch states the wide pass draws and the set keeps its {size} members (present: the set's size)", size > 0 && all && rows.Count == 7, string.Join("; ", rows.Where(l => !l.Contains("drew True") || !l.Contains("members " + size))));
                        Check($"OV7{vt}: the baked item holds no mosaic member (present: the item exists)", made?.Item != null && hits != null && hits.Count == 0, hits == null ? "no item" : string.Join(", ", hits));
                    }
                    finally { h.Dispose(); }
                }
            });
        }
    }
}
