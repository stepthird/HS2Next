// DrapeTest, the garment operations and the masks on BR-Chan's top (Idle_00 paused, physics and look off), headless:
//   DO1  flaps on the top: the removed count printed; the copy's indices = the source's - 3 x removed; the graph has none of them; restore brings them back
//   DO2  double-sided: 2n vertices, twice the kept triangles per submesh; a back vertex = front - 0.0002 x normal in bind space, normal negated; the port
//        writes the backs; a back triangle's pick maps to its front; off gives n
//   DO5  weights from the garment itself on the undraped top: <= 1 % of the vertices change (the bone set or a weight by > 1e-4; the any-bit count
//        printed); the shape kept <= 1e-5; undo restores the source weights
//   DD6  freeze: a stroke freezes the front particles within r; a drag over them: the frozen particles move 0 in the solve and their render vertices'
//        bind offsets are bit-equal after the commit (spec 7.4a); thaw clears (present: frozen > 0)
//   DD8  push: particles inside the field end outside at the contact distance plus amount (judged on the particles outside a crease of the field; DN7's
//        crease particles counted and their final d printed, the lead's ruling); pull goes deeper and stops at -0.3; 0 solve steps. The 7.2 trial's terms
//        (the lead's ruling 2026-11-10 23:0x), the tool's path (a press, a brush point a frame at 1/60 s for 60 frames at the top's front point, a plain
//        release): at the default strength the centre moves >= 0.005 outward after the commit; a push in at strength 1 takes the centre below the contact
//        distance (present) and every touched particle's field distance at the commit is its distance at the release within 1e-4
//   DY1  coverage per vertex: the top lifted by a fixed drag reveals more body vertices than the top at rest (present: the drag moved > 1)
//   DY2  off writes the gates 0 on the body; game writes nothing (the values equal those before the member)
//   DY3  without a graphics device coverage answers unavailable (one finding) and acts as game
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public static partial class DrapeTest
{
    static void SetValue(Host h, string k, ClothGarmentKey key, string name, JToken v, bool record = false) =>
        Edit(h, k, b => ClothEdits.SetValues(b.Find(key), new JObject { [name] = v }, out bool _), record);

    static void Headless_D_Ops()
    {
        if (!(Want("DO1") || Want("DO2") || Want("DO5") || Want("DD6") || Want("DD8") || Want("DY1") || Want("DY2") || Want("DY3"))) return;
        Group("DO1", "flaps on BR-Chan's top: removed printed; the copy's indices = the source's - 3 x removed; the graph has none of them; restore brings them back", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 120, ExecuteOptions.NotRecorded);
                var run = h.Part.Flaps(br, top.Value);
                h.Until(() => run.Done);
                var f = run.Flaps;
                Measure($"DO1 flaps: {(f == null ? "none" : $"{f.RemovedCount} of {f.Triangles} triangles, too many {f.TooMany}, share {G(f.Share)}")} ({run.ErrorCode ?? "ok"} {run.Error})");
                if (f == null || f.Removed == null) { Check("the classification answered", false, run.ErrorCode + " " + run.Error); return; }
                var res = h.Rt.Model.File.Res;
                Edit(h, br, b => { var e = b.Find(top.Value); var d = ClothEdits.DefinitionOf(e, res, out string _) ?? new ClothDefinition(top.Value); ClothEdits.SetRemoved(d, f.Removed); ClothEdits.StoreDefinition(e, d, res); return null; });
                var inst = Inst(h, br, top.Value);
                int srcIdx = inst.Source.triangles.Length, copyIdx = inst.Copy.triangles.Length;
                var g = inst.Sim.Graph;
                var gt = new HashSet<(int, int, int)>();
                for (int t = 0; t < g.Triangles.Length; t++) { var q = g.Triangles[t]; gt.Add(Sorted(q.x, q.y, q.z)); }
                var idx = inst.SourceIndices;
                var rp = g.RenderToParticle;
                var keptTriples = new HashSet<(int, int, int)>();
                for (int t = 0; t < f.Removed.Length; t++) if (!f.Removed[t]) keptTriples.Add(Sorted(rp[idx[3 * t]], rp[idx[3 * t + 1]], rp[idx[3 * t + 2]]));
                int inGraph = 0;
                for (int t = 0; t < f.Removed.Length; t++)
                {
                    if (!f.Removed[t]) continue;
                    var s = Sorted(rp[idx[3 * t]], rp[idx[3 * t + 1]], rp[idx[3 * t + 2]]);
                    if (gt.Contains(s) && !keptTriples.Contains(s)) inGraph++;
                }
                Check($"removed > 0 ({f.RemovedCount}); the copy's indices = the source's - 3 x removed; none of them in the graph",
                      f.RemovedCount > 0 && copyIdx == srcIdx - 3 * f.RemovedCount && inGraph == 0, $"source {srcIdx}, copy {copyIdx}, in the graph {inGraph}");
                Edit(h, br, b => { var e = b.Find(top.Value); var d = ClothEdits.DefinitionOf(e, res, out string _); ClothEdits.SetRemoved(d, null); ClothEdits.StoreDefinition(e, d, res); return null; });
                inst = Inst(h, br, top.Value);
                Check("restore: the copy's indices back to the source's", inst.Copy.triangles.Length == srcIdx, inst.Copy.triangles.Length.ToString());
            }
            finally { h.Dispose(); }
        });

        Group("DO2", "double-sided: 2n vertices, twice the kept triangles; a back vertex = front - 0.0002 x normal (bind space), normal negated; the port writes the backs; a back pick maps to its front; off gives n", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                SetValue(h, br, top.Value, ClothValues.DoubleSided, true);
                var inst = Inst(h, br, top.Value);
                int n = inst.Key.Vertices;
                var m = inst.Copy;
                bool twice = true;
                for (int s = 0; s < inst.Source.subMeshCount; s++) twice &= m.GetTriangles(s).Length == 2 * inst.Source.GetTriangles(s).Length;
                // a drag writes the copy: the backs follow the fronts
                var run = RunSession(h, br, top.Value, S02Drag(h, br), ExecuteOptions.NotRecorded);
                var v = inst.Copy.vertices;
                var nr = inst.Copy.normals;
                float worst = 0f, worstN = 0f;
                for (int i = 0; i < n; i++)
                {
                    worst = Mathf.Max(worst, (v[n + i] - (v[i] - 0.0002f * nr[i])).magnitude);
                    worstN = Mathf.Max(worstN, (nr[n + i] + nr[i]).magnitude);
                }
                int frontTris = inst.Source.GetTriangles(0).Length / 3;
                bool pick = inst.SourceTriangleOfCopy(frontTris + 5) == inst.SourceTriangleOfCopy(5) && inst.SourceTriangleOfCopy(5) == 5;
                Info($"vertices {m.vertexCount} for {n}; drag {Res(run)}; back offset error {G(worst)}, normal error {G(worstN)}; back pick 5 -> {inst.SourceTriangleOfCopy(frontTris + 5)}");
                Check("2n vertices and twice the triangles per submesh; backs = fronts - 0.0002 x normal, normals negated, after a drag's writes; a back pick maps to its front",
                      inst.Copy.vertexCount == 2 * n && twice && worst <= 1e-6f && worstN <= 1e-6f && pick && run.ErrorCode == null, $"twice {twice}, offset {G(worst)}, normal {G(worstN)}, pick {pick}");
                SetValue(h, br, top.Value, ClothValues.DoubleSided, false);
                inst = Inst(h, br, top.Value);
                Check("off gives n vertices again", inst.Copy.vertexCount == n, inst.Copy.vertexCount.ToString());
            }
            finally { h.Dispose(); }
        });

        Group("DO5", "weights from the garment itself on the undraped top: <= 1 % of the vertices change; the shape kept <= 1e-5; undo restores the source weights", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var before = World(h, br, top.Value);
                ulong mesh0 = MeshHash(Inst(h, br, top.Value).Copy);
                var oiAll = Inst(h, br, top.Value).BoneIndex.ToArray();
                var owAll = Inst(h, br, top.Value).BoneWeight.ToArray();
                var w = h.Part.RepaintWeights(br, top.Value, ClothReference.Original, out string code, out string err);
                if (w == null) { Check("the re-paint answered", false, code + " " + err); return; }
                var res = h.Rt.Model.File.Res;
                Edit(h, br, b => { ClothEdits.StoreDrape(b.Find(top.Value), w.Drape, res); return null; }, record: true, label: "Weights");
                var after = World(h, br, top.Value);
                float shape = 0f;
                for (int i = 0; i < after.Length; i++) shape = Mathf.Max(shape, (after[i] - before[i]).magnitude);
                int n = top.Value.Vertices;
                {
                    // the lead's split (report only): vertices whose bone sets differ only by bones of weight <= 1e-4 (on either side), the rest
                    int tinyOnly = 0, real = 0;
                    float maxTiny = 0f, maxDw = 0f;
                    for (int v = 0; v < n && v < oiAll.Length; v++)
                    {
                        var oi = oiAll[v]; var ow = owAll[v];
                        var ni = new int4(w.Drape.BoneIndices[4 * v], w.Drape.BoneIndices[4 * v + 1], w.Drape.BoneIndices[4 * v + 2], w.Drape.BoneIndices[4 * v + 3]);
                        var nw = new float4(w.Drape.BoneWeights[4 * v], w.Drape.BoneWeights[4 * v + 1], w.Drape.BoneWeights[4 * v + 2], w.Drape.BoneWeights[4 * v + 3]);
                        float Sum(int b, int4 ii, float4 ww) { float t = 0f; for (int q = 0; q < 4; q++) if (ii[q] == b && ww[q] > 0f) t += ww[q]; return t; }
                        bool setDiff = false, setDiffBig = false, wDiff = false;
                        for (int q = 0; q < 4; q++)
                        {
                            if (ow[q] > 0f) { float o = Sum(oi[q], ni, nw); float a = Sum(oi[q], oi, ow); if (o <= 0f) { setDiff = true; if (a > 1e-4f) setDiffBig = true; else maxTiny = Mathf.Max(maxTiny, a); } else { float dw = Mathf.Abs(a - o); maxDw = Mathf.Max(maxDw, dw); if (dw > 1e-4f) wDiff = true; } }
                            if (nw[q] > 0f) { float o = Sum(ni[q], oi, ow); float a = Sum(ni[q], ni, nw); if (o <= 0f) { setDiff = true; if (a > 1e-4f) setDiffBig = true; else maxTiny = Mathf.Max(maxTiny, a); } }
                        }
                        if (setDiffBig || wDiff) real++;
                        else if (setDiff) tinyOnly++;
                    }
                    Info($"DO5 split of the {w.Changed} counted: the bone set differs only by bones of weight <= 1e-4 {tinyOnly} (the largest such weight {G(maxTiny)}); a bone of weight > 1e-4 added or dropped, or a weight changed by > 1e-4: {real} (the largest shared-bone weight change {G(maxDw)})");
                }
                {
                    var instC = Inst(h, br, top.Value);
                    var gC = instC.Sim.Graph;
                    int npC = gC.ParticleCount;
                    var m = instC.Source;
                    var mv = m.vertices; var mbw = m.boneWeights; var mbp = m.bindposes; var mb = instC.SourceBones;
                    var mats = new Matrix4x4[mbp.Length];
                    for (int i = 0; i < mbp.Length; i++) mats[i] = i < mb.Length && mb[i] ? mb[i].localToWorldMatrix * mbp[i] : Matrix4x4.zero;
                    var tri = m.triangles;
                    var sp = new Vector3[mv.Length];
                    for (int i = 0; i < mv.Length; i++)
                    {
                        var ww = mbw[i];
                        var mm = new Matrix4x4();
                        for (int k = 0; k < 16; k++) mm[k] = ww.weight0 * mats[ww.boneIndex0][k] + ww.weight1 * mats[ww.boneIndex1][k] + ww.weight2 * mats[ww.boneIndex2][k] + ww.weight3 * mats[ww.boneIndex3][k];
                        sp[i] = mm.MultiplyPoint3x4(mv[i]);
                    }
                    var sn = new Vector3[mv.Length];
                    for (int t = 0; t < tri.Length; t += 3) { var c = Vector3.Cross(sp[tri[t + 1]] - sp[tri[t]], sp[tri[t + 2]] - sp[tri[t]]); sn[tri[t]] += c; sn[tri[t + 1]] += c; sn[tri[t + 2]] += c; }
                    var pn = new Vector3[npC];
                    var tg = gC.Triangles;
                    for (int t = 0; t < tg.Length; t++) { var f = tg[t]; var c = Vector3.Cross(before[f.y] - before[f.x], before[f.z] - before[f.x]); pn[f.x] += c; pn[f.y] += c; pn[f.z] += c; }
                    var rpC = gC.RenderToParticle;
                    var vertsOf = new List<int>[npC];
                    for (int vv = 0; vv < rpC.Length; vv++) (vertsOf[rpC[vv]] ??= new List<int>()).Add(vv);
                    float reach = instC.Values.WeightReach, cos60 = Mathf.Cos(60f * Mathf.Deg2Rad);
                    var rejected = new bool[npC]; var nonInc = new bool[npC];
                    for (int i = 0; i < npC; i++)
                    {
                        int bestT = -1; float bd = float.MaxValue; Vector3 bb = Vector3.zero;
                        for (int t = 0; t < tri.Length; t += 3)
                        {
                            float3 q = ClothMath.ClosestOnTriangle(before[i], sp[tri[t]], sp[tri[t + 1]], sp[tri[t + 2]], out float3 bc);
                            float d = math.distancesq((float3)before[i], q);
                            if (d < bd) { bd = d; bestT = t; bb = bc; }
                        }
                        if (bestT < 0) { rejected[i] = true; continue; }
                        var nI = (bb.x * sn[tri[bestT]] + bb.y * sn[tri[bestT + 1]] + bb.z * sn[tri[bestT + 2]]).normalized;
                        rejected[i] = Mathf.Sqrt(bd) > reach || Vector3.Dot(pn[i].normalized, nI) < cos60;
                        var own = vertsOf[i] ?? new List<int>();
                        nonInc[i] = !rejected[i] && !(own.Contains(tri[bestT]) || own.Contains(tri[bestT + 1]) || own.Contains(tri[bestT + 2]));
                    }
                    int cI = 0, cII = 0, cIII = 0, cOther = 0;
                    for (int vv = 0; vv < rpC.Length; vv++)
                    {
                        var oi = oiAll[vv]; var ow = owAll[vv];
                        var ni = new int4(w.Drape.BoneIndices[4 * vv], w.Drape.BoneIndices[4 * vv + 1], w.Drape.BoneIndices[4 * vv + 2], w.Drape.BoneIndices[4 * vv + 3]);
                        var nw = new float4(w.Drape.BoneWeights[4 * vv], w.Drape.BoneWeights[4 * vv + 1], w.Drape.BoneWeights[4 * vv + 2], w.Drape.BoneWeights[4 * vv + 3]);
                        float Sm(int bone, int4 ii, float4 wq) { float tt = 0f; for (int q = 0; q < 4; q++) if (ii[q] == bone && wq[q] > 0f) tt += wq[q]; return tt; }
                        bool diff = false;
                        for (int q = 0; q < 4 && !diff; q++)
                        {
                            if (ow[q] > 0f) { float o2 = Sm(oi[q], ni, nw); if (o2 <= 0f || Mathf.Abs(Sm(oi[q], oi, ow) - o2) > 1e-4f) diff = true; }
                            if (nw[q] > 0f && Sm(ni[q], oi, ow) <= 0f) diff = true;
                        }
                        if (!diff) continue;
                        int k = rpC[vv];
                        bool weld = false;
                        var sib = vertsOf[k];
                        if (sib != null) foreach (var o in sib) if (o != vv && (!oiAll[o].Equals(oi) || !owAll[o].Equals(ow))) weld = true;
                        if (rejected[k]) cI++; else if (nonInc[k]) cII++; else if (weld) cIII++; else cOther++;
                    }
                    Info($"DO5 classes of the changed render vertices (the transfer's inputs rebuilt; the 60 degree test against the interpolated vertex normal): (i) the particle rejected {cI}; (ii) accepted on a triangle without its render vertices {cII}; (iii) a welded particle whose render vertices' source weights differ {cIII}; other {cOther}");
                }
                Measure($"DO5 original: changed {w.Changed} of {n} (any bit: {w.ChangedBits}), added bones {w.AddedBones}, dropped {w.Dropped}, filled {w.Filled}, mean {G(w.MeanDistance)}, max {G(w.MaxDistance)}; shape kept {G(shape)}; weights act {Inst(h, br, top.Value).WeightsActing}");
                Check("<= 1 % of the vertices change (bone set or a weight by > 1e-4, the lead's counting rule); the shape kept <= 1e-5", w.Changed <= n / 100 && shape <= 1e-5f, $"changed {w.Changed} (any bit {w.ChangedBits}), shape {G(shape)}");
                foreach (var src in new[] { ClothReference.Body, ClothReference.Top, ClothReference.Bottom })
                {
                    var r2 = h.Part.RepaintWeights(br, top.Value, src, out string c2, out string e2);
                    Info($"{src}: " + (r2 == null ? c2 + " " + e2 : $"changed {r2.Changed} (any bit {r2.ChangedBits}), added {r2.AddedBones}, dropped {r2.Dropped}, filled {r2.Filled}, mean {G(r2.MeanDistance)}, max {G(r2.MaxDistance)}, reference {r2.Reference ?? "-"}"));
                }
                Info("reference rows: top " + (h.Part.ReferenceOf(br, ClothReference.Top) ?? "none") + ", bottom " + (h.Part.ReferenceOf(br, ClothReference.Bottom) ?? "none"));
                h.Session.Commands.Undo();
                h.Rt.ApplyNow();
                var inst = Inst(h, br, top.Value);
                Check("undo restores the source weights (the copy's mesh and the renderer's bones)", !inst.WeightsActing && MeshHash(inst.Copy) == mesh0 && inst.Smr.bones.Length == inst.Source.bindposes.Length,
                      $"acting {inst.WeightsActing}, mesh same {MeshHash(inst.Copy) == mesh0}");

                // a second re-paint that keeps every vertex, after one that added a bone: each vertex stays on the same bones (the internal re-paint
                // called with explicit source parts: the first names one body bone the top lacks, the second only a bone off the character)
                var chara = h.Rt.FindChara(br);
                var i5 = Inst(h, br, top.Value);
                var ownBones = new HashSet<Transform>(i5.SourceBones.Where(t => t));
                var extra = chara.Context.BodyBones.Values
                    .Where(t => t && !ownBones.Contains(t) && t.IsChildOf(chara.Root.transform) && ClothReference.PathOf(i5.Smr, t) != null && ClothReference.BoneAt(i5.Smr, ClothReference.PathOf(i5.Smr, t)) == t)
                    .OrderBy(t => t.name, StringComparer.Ordinal).FirstOrDefault();
                if (extra == null) { Warn("DO5 NOT READ: no body bone the top lacks that its path finds again; the second re-paint over an added bone is not judged"); return; }
                var repaint = typeof(ClothInstance).GetMethod("Repaint", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                DrapeWeights Paint(Transform bone)
                {
                    var p = ClothReference.Skinned(i5.Smr, i5.Source, i5.SourceBones);
                    p.Bones = Enumerable.Repeat(bone, p.Bones.Length).ToArray();
                    return (DrapeWeights)repaint.Invoke(i5, new object[] { new List<ClothReference.Part> { p }, ClothReference.Body, null, chara });
                }
                var w1 = Paint(extra);
                Edit(h, br, b => { ClothEdits.StoreDrape(b.Find(top.Value), w1.Drape, res); return null; });
                i5 = Inst(h, br, top.Value);
                bool acting = i5 != null && i5.WeightsActing;
                DrapeWeights w2 = null;
                string thrown = null;
                var stray = new GameObject("DO5 stray bone");
                try { if (acting) w2 = Paint(stray.transform); }
                catch (System.Reflection.TargetInvocationException ex) { thrown = (ex.InnerException ?? ex).GetType().Name + ": " + (ex.InnerException ?? ex).Message; }
                finally { UnityEngine.Object.DestroyImmediate(stray); }
                int len = i5 != null ? i5.SourceBones.Length : 0, moved = 0, checkedV = 0;
                string problem = w2?.Drape.WeightsProblem(len);
                Transform At(DrapeWeights dw, int k) => k < len ? i5.SourceBones[k] : k - len < dw.Drape.AddedBones.Count ? ClothReference.BoneAt(i5.Smr, dw.Drape.AddedBones[k - len].Path) : null;
                Dictionary<Transform, float> On(DrapeWeights dw, int v)
                {
                    var d = new Dictionary<Transform, float>();
                    for (int q = 0; q < 4; q++)
                    {
                        float wq = dw.Drape.BoneWeights[4 * v + q];
                        if (!(wq > 0f)) continue;
                        var t = At(dw, dw.Drape.BoneIndices[4 * v + q]);
                        if (!t) return null;
                        d[t] = (d.TryGetValue(t, out float s) ? s : 0f) + wq;
                    }
                    return d;
                }
                if (w2 != null && problem == null)
                    for (int v = 0; v < w2.Drape.BoneIndices.Length / 4 && v < w1.Drape.BoneIndices.Length / 4; v++)
                    {
                        checkedV++;
                        var a = On(w1, v);
                        var c = On(w2, v);
                        if (a == null || c == null || a.Count != c.Count || a.Any(x => !c.TryGetValue(x.Key, out float y) || y != x.Value)) moved++;
                    }
                Measure($"DO5 twice: the first re-paint onto {extra.name}: added {w1.AddedBones}, changed {w1.Changed}; the second (every influence off the character): " +
                        (w2 == null ? thrown ?? (acting ? "no answer" : "not run, the first's weights do not act") : $"added {w2.AddedBones}, changed {w2.Changed}, dropped {w2.Dropped}, problem {problem ?? "none"}, vertices on other bones {moved} of {checkedV}"));
                Check($"a second re-paint that keeps every vertex after one that added a bone keeps each vertex on the same bones, the drape names no bone it lacks (present: the first added {w1.AddedBones} and changed {w1.Changed}, its weights act {acting})",
                      w1.AddedBones == 1 && w1.Changed > 0 && acting && w2 != null && problem == null && w2.AddedBones == 1 && checkedV > 0 && moved == 0,
                      thrown ?? (w2 == null ? "no second re-paint" : $"added {w2.AddedBones}, problem {problem ?? "none"}, moved {moved} of {checkedV}"));
            }
            finally { h.Dispose(); }
        });

        Group("DD6", "freeze: a stroke freezes the front particles within r; a drag over them moves them 0 in the solve, bind offsets bit-equal after the commit; thaw clears", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var spine = Bone(h, br, "cf_J_Spine01");
                var at = spine.TransformPoint(new Vector3(0, 0, 3));
                var eye = spine.TransformPoint(new Vector3(0, 0, 8));
                // the frozen region's centre: the freeze stroke's centre particle (the particle nearest its point)
                var xf = World(h, br, top.Value);
                int fc = Enumerable.Range(0, xf.Length).OrderBy(i => (xf[i] - at).sqrMagnitude).First();
                var run = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Freeze, Radius = 0.3f, Strength = 1f, Eye = eye, Points = new List<Vector3> { at } }, ExecuteOptions.From(CommandSource.User));
                int np = h.Part.Instance(br, top.Value).Particles;
                var frozen = new bool[np];
                h.Part.ReadParticles(br, top.Value, null, frozen, null);
                int nf = frozen.Count(x => x);
                var x0 = World(h, br, top.Value);
                var d0 = Inst(h, br, top.Value).Drape;
                var drag = h.Part.BeginSession(br, top.Value, S02Drag(h, br), ExecuteOptions.NotRecorded);
                h.Until(() => drag.Done);
                // the solve's end: the read before the next Apply gives the solver's X (spec 7.6)
                var xs = World(h, br, top.Value);
                h.Rt.ApplyNow();
                float worst = 0f;
                for (int i = 0; i < np; i++) if (frozen[i]) worst = Mathf.Max(worst, (xs[i] - x0[i]).magnitude);
                var rp = Inst(h, br, top.Value).Sim.Graph.RenderToParticle;
                var o0 = d0?.Offsets;
                var o1 = Inst(h, br, top.Value).Drape?.Offsets;
                int fv = 0, offDiff = 0;
                for (int v = 0; v < rp.Length; v++)
                {
                    if (!frozen[rp[v]]) continue;
                    fv++;
                    for (int q = 0; q < 3; q++)
                        if (o0 == null || o1 == null || o0.Length != o1.Length || BitConverter.SingleToInt32Bits(o0[3 * v + q]) != BitConverter.SingleToInt32Bits(o1[3 * v + q])) { offDiff++; break; }
                }
                Info($"freeze {Res(run)}; frozen {nf}; drag {Res(drag)}; frozen moved at most {G(worst)} in the solve; {fv} frozen render vertices, bind offsets not bit-equal {offDiff}");
                Check($"present: frozen > 0 ({nf}) and the drag committed; over them the frozen particles move 0 in the solve and their render vertices' bind offsets are bit-equal after the commit",
                      nf > 0 && drag.Session?.Committed == true && worst == 0f && offDiff == 0, $"in the solve {G(worst)}, offsets not bit-equal {offDiff} of {fv}");
                {
                    var xt = World(h, br, top.Value);
                    int nearest = Enumerable.Range(0, np).OrderBy(i => (xt[i] - at).sqrMagnitude).First();
                    float nearFrozen = Enumerable.Range(0, np).Where(i => frozen[i]).Select(i => (xt[i] - xt[nearest]).magnitude).DefaultIfEmpty(-1f).Min();
                    Info($"the thaw's point: its nearest particle {nearest} ({(frozen[nearest] ? "frozen" : "free")}) is {G((xt[nearest] - at).magnitude)} from the point; the nearest frozen particle is {G(nearFrozen)} from that centre (radius 0.8)");
                }
                // the thaw's point (the lead's fixture after dt3): the frozen region's centre particle where it is before the thaw (the drag slid the rest)
                var tp = World(h, br, top.Value)[fc];
                var thaw = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Thaw, Radius = 0.8f, Strength = 1f, Points = new List<Vector3> { tp } }, ExecuteOptions.From(CommandSource.User));
                h.Part.ReadParticles(br, top.Value, null, frozen, null);
                int left = frozen.Count(x => x);
                Info($"thaw {Res(thaw)}");
                Check("thaw clears the particles within r", left < nf, $"left {left} of {nf}");
            }
            finally { h.Dispose(); }
        });

        Group("DD8", "push: particles inside the field end outside at the contact distance; pull goes deeper; no solve step", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var bake = h.Part.Bake(br, 0.05f);
                h.Until(() => bake.Done);
                var field = h.Part.CharaState(br).Field;
                var x0 = World(h, br, top.Value);
                int inside = 0;
                var contact = ClothValues.Scene(h.Rt.Model.Cloth).SkinOffset + Inst(h, br, top.Value).Values.Thickness * 0.5f;
                var insideIdx = new List<int>();
                for (int i = 0; i < x0.Length; i++) if (field.Sample(x0[i], out float d, out _) && d < contact - 1e-4f) { inside++; insideIdx.Add(i); }
                var pts = insideIdx.Take(64).Select(i => x0[i]).ToList();
                var run = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Push, Radius = 0.2f, Strength = 1f, Points = pts, Amount = 0.001f }, ExecuteOptions.From(CommandSource.User));
                var x1 = World(h, br, top.Value);
                // the field again after the session (a re-bake for another digest disposes the one read before)
                field = h.Part.CharaState(br).Field;
                // DN7 (the lead's ruling after dt4): a particle whose field gradient turned by more than 90 degrees between two of the brush's projections
                // sits in a crease of the body field; the term is judged on the other pushed particles, their count the Present
                var crease = new HashSet<int>(run.Session?.PushCrease ?? Array.Empty<int>());
                var pushed = insideIdx.Take(64).ToList();
                var judged = pushed.Where(i => !crease.Contains(i)).ToList();
                int stillIn = 0;
                var still = new List<string>();
                foreach (var i in judged)
                {
                    float d0 = field.Sample(x0[i], out float a0, out _) ? a0 : float.NaN;
                    if (field != null && field.Sample(x1[i], out float a1, out _) && a1 < contact - 1e-4f) { stillIn++; still.Add($"{i}: {G(d0)} -> {G(a1)}"); }
                }
                var creaseLine = pushed.Where(crease.Contains).Select(i => $"{i}: {G(field.Sample(x1[i], out float c1, out _) ? c1 : float.NaN)}");
                Info($"inside at the start {inside} (contact {G(contact)}); push {Res(run)}; short of the contact distance after the brush's projections (the session's count) {run.Session?.PushShort}");
                Info($"DN7 crease particles among the pushed: {pushed.Count(crease.Contains)} of {pushed.Count} (all the session's crease particles {crease.Count}); their final field distance " + string.Join(", ", creaseLine));
                Info($"the others still inside the contact distance: {stillIn}" + (still.Count > 0 ? ": " + string.Join(", ", still) : ""));
                Check($"present: pushed particles outside any crease ({judged.Count}); after the push none of them is inside the contact distance; 0 solve steps",
                      inside > 0 && judged.Count > 0 && stillIn == 0 && run.Session?.Steps == 0, $"still in {stillIn} of {judged.Count}, steps {run.Session?.Steps}");
            }
            finally { h.Dispose(); }
        });

        Group("DD8", "the tool's rate (7.2 trial): a 1 s push at the default strength moves the centre >= 0.005 outward; a push in's depth survives the commit", () =>
        {
            foreach (bool outward in new[] { true, false })
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    var x0 = World(h, br, top.Value);
                    var at = Bone(h, br, "cf_J_Spine01").TransformPoint(new Vector3(0, 0, 3));
                    int c = Enumerable.Range(0, x0.Length).OrderBy(i => (x0[i] - at).sqrMagnitude).First();
                    float s = outward ? StudioOps.DrapeStrokeStrength : 1f;
                    int undos = h.Session.Commands.UndoList.Count;
                    var run = ToolStroke(h, br, top.Value, outward ? DrapeModes.Push : DrapeModes.Pull, x0[c], s, 60, out var atRelease);
                    if (run == null) continue;
                    var x1 = World(h, br, top.Value);
                    var field = h.Part.CharaState(br)?.Field;
                    var contact = ClothValues.Scene(h.Rt.Model.Cloth).SkinOffset + Inst(h, br, top.Value).Values.Thickness * 0.5f;
                    float d0 = FieldNormal(field, x0[c], out var n);
                    float along = Vector3.Dot(x1[c] - x0[c], n);
                    var e = h.Session.Commands.UndoList;
                    string entry = $"entries {e.Count - undos}, top {(e.Count > 0 ? e[0].Label : "-")}";
                    if (outward)
                    {
                        Measure($"DD8 tool push 1 s (60 frames at 1/60 s, strength {G(s)}, rate {G(ClothBrush.PushRate)}): centre {c} at d {G(d0)} moved {G(along)} along the normal after the commit; {Res(run)}; {entry}");
                        Check("a default-strength push of 1 s (the tool's path) moves the centre >= 0.005 outward after the commit; one entry «Push»", along >= 0.005f && e.Count == undos + 1 && e[0].Label == "Push",
                              $"{G(along)}, {entry}");
                        continue;
                    }
                    // push in: every particle the stroke moved, its field distance at the commit against the release's
                    int judged = 0, inside = 0;
                    float worst = 0f;
                    string worstAt = "";
                    for (int i = 0; i < x0.Length; i++)
                    {
                        if ((atRelease[i] - x0[i]).sqrMagnitude <= 1e-12f) continue;
                        if (field == null || !field.Sample(atRelease[i], out float dr, out _) || !field.Sample(x1[i], out float dc, out _)) continue;
                        judged++;
                        if (dr < contact) inside++;
                        float diff = Mathf.Abs(dc - dr);
                        if (diff > worst) { worst = diff; worstAt = $"{i}: {G(dr)} -> {G(dc)}"; }
                    }
                    float dcR = field != null && field.Sample(atRelease[c], out float q0, out _) ? q0 : float.NaN;
                    float dcC = field != null && field.Sample(x1[c], out float q1, out _) ? q1 : float.NaN;
                    Measure($"DD8 tool push in 1 s (strength 1): centre {c} d {G(d0)} -> {G(dcR)} at the release -> {G(dcC)} at the commit (along the normal {G(along)}); {judged} moved particles, {inside} of them inside the contact distance {G(contact)} at the release; the largest change of d {G(worst)} ({worstAt}); {Res(run)}; {entry}");
                    Check("present: the push in took the centre below the contact distance", dcR < contact, $"{G(dcR)} (contact {G(contact)})");
                    Check("a push in's depth survives the commit: every moved particle's field distance at the commit within 1e-4 of the release's; one entry «Push»",
                          judged > 0 && worst <= 1e-4f && e.Count == undos + 1 && e[0].Label == "Push", $"{judged} judged, worst {G(worst)} ({worstAt}), {entry}");
                }
                finally { h.Dispose(); }
            }
        });

        Group("DY1", "coverage per vertex: the top lifted by a fixed drag reveals more of the body than the top at rest", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool _));
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 120, ExecuteOptions.NotRecorded);
                var c0 = h.Part.Coverage(br);
                var spine = Bone(h, br, "cf_J_Spine01");
                var lift = new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.6f, Strength = 1f, At = spine.TransformPoint(new Vector3(0, -0.5f, 1)), Points = new List<Vector3> { spine.TransformPoint(new Vector3(0, 1.5f, 3)) }, StepsPer = 60, Relax = true };
                var run = RunSession(h, br, top.Value, lift, ExecuteOptions.NotRecorded);
                var c1 = h.Part.Coverage(br);
                Measure($"DY1 upper: at rest {c0?.Upper.State} vertices {c0?.Upper.Vertices} revealed {c0?.Upper.Revealed}; lifted ({Res(run)}) revealed {c1?.Upper.Revealed}");
                Check($"present: the drag moved > 1 ({G(run.Session?.Moved ?? 0)})", (run.Session?.Moved ?? 0) > 1f);
                Check("the lifted top reveals more body vertices than the top at rest", c0 != null && c1 != null && c1.Upper.Vertices > 0 && c1.Upper.Revealed > c0.Upper.Revealed,
                      $"{c0?.Upper.Revealed} -> {c1?.Upper.Revealed}");
            }
            finally { h.Dispose(); }
        });

        Group("DY2", "off writes the gates 0 on the body; game writes nothing (the values equal those before the member)", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var body = h.Rt.FindChara(br).Assembler.ClothesMaskTargets()[0].mats;
                string Gates() => string.Join(",", body.Where(m => m).SelectMany(m => new[] { "_alpha_a", "_alpha_b", "_alpha_d" }.Where(m.HasProperty).Select(p => p + "=" + G(m.GetFloat(p)))));
                string g0 = Gates();
                long w0 = ClothMasks.PropertyWrites;
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Off, ClothMaskSet.Off, null, out bool _));
                string off = Gates();
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Game, ClothMaskSet.Game, ClothMaskSet.Game, out bool _));
                string back = Gates();
                long w1 = ClothMasks.PropertyWrites;
                h.Ok(new { cmd = "chara.clothes", key = br, states = new Dictionary<string, int> { ["top"] = 2 } }, "top off");
                h.Ok(new { cmd = "chara.clothes", key = br, states = new Dictionary<string, int> { ["top"] = 0 } }, "top on");
                long w2 = ClothMasks.PropertyWrites;
                Info($"gates before {g0}; off {off}; game again {back}; writes {w1 - w0} for off and back, {w2 - w1} by a state change without masks");
                Check("off writes the gates 0; game puts the game's values back; with every switch game nothing is written", off.Contains("_alpha_a=0") && off.Contains("_alpha_d=0") && back == g0 && w2 == w1,
                      $"off {off}, back equal {back == g0}, writes after {w2 - w1}");
            }
            finally { h.Dispose(); }
        });

        Group("DY3", "without a graphics device coverage answers unavailable once and acts as game", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var body = h.Rt.FindChara(br).Assembler.ClothesMaskTargets()[0].mats;
                var tex0 = body[0].GetTexture("_AlphaMask");
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 60, ExecuteOptions.NotRecorded);
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, null, null, out bool _));
                var c = h.Part.Coverage(br);
                int findings = h.Rt.Findings.Count(f => f.Code == DrapeFindings.CoverageUnavailable);
                SettleNow(h, br, new[] { top.Value }, 10, ExecuteOptions.NotRecorded);
                int findings2 = h.Rt.Findings.Count(f => f.Code == DrapeFindings.CoverageUnavailable);
                var tex1 = body[0].GetTexture("_AlphaMask");
                Info($"device {SystemInfo.graphicsDeviceType}; upper {c?.Upper.State}, vertices {c?.Upper.Vertices}, revealed {c?.Upper.Revealed}; findings {findings} then {findings2}; texture same {tex0 == tex1}");
                bool headless = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
                Check("without a device: unavailable, one finding, the game's texture stays", !headless || (c?.Upper.State == "unavailable" && findings == 1 && findings2 == 1 && tex0 == tex1),
                      $"{c?.Upper.State}, findings {findings}/{findings2}, texture same {tex0 == tex1}");
            }
            finally { h.Dispose(); }
        });
    }

    /// <summary>The body field's distance at <paramref name="p"/> and its unit gradient (zero when it cannot be read); NaN off the field.</summary>
    static float FieldNormal(BodyField f, Vector3 p, out Vector3 n)
    {
        n = Vector3.zero;
        if (f == null || !f.Sample(p, out float d, out float3 g)) return float.NaN;
        float gl = math.length(g);
        if (gl > 1e-12f) n = (Vector3)(g / gl);
        return d;
    }

    /// <summary>
    /// A stroke as the tool runs it (7.2 trial checks): a press (strength <paramref name="s"/>, the panel's size), then a brush point at <paramref name="p"/> a frame
    /// at 1/60 s for <paramref name="frames"/> frames once the session took its inputs, the positions read at the release into <paramref name="atRelease"/>, a plain
    /// release, the commit. Null when the press is refused.
    /// </summary>
    static DrapeRun ToolStroke(Host h, string br, ClothGarmentKey key, string mode, Vector3 p, float s, int frames, out Vector3[] atRelease)
    {
        atRelease = null;
        var r = StudioOps.For(h.Rt).DrapePress(br, key, new DrapeBegin { Mode = mode, Radius = StudioOps.DrapeRadius, Strength = s, At = p }, ExecuteOptions.From(CommandSource.User));
        if (!Check("the press started (" + mode + ")", r.Ok, r.Code + " " + r.Message)) return null;
        var run = (DrapeRun)r.Value;
        int painted = 0;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (painted < frames && sw.Elapsed.TotalSeconds < 120 && !run.Done)
        {
            h.Frames(1);
            if (h.Part.SessionPoint(br, p, Dt)) painted++;
            else System.Threading.Thread.Sleep(1);
        }
        atRelease = World(h, br, key);
        h.Part.SessionRelease(br, true);
        h.Until(() => run.Done);
        h.Rt.ApplyNow();
        h.Frames(2);
        Info($"{mode}: {painted} brush points at 1/60 s");
        return run;
    }

    static (int, int, int) Sorted(int a, int b, int c)
    {
        if (a > b) (a, b) = (b, a);
        if (b > c) (b, c) = (c, b);
        if (a > b) (a, b) = (b, a);
        return (a, b, c);
    }
}
