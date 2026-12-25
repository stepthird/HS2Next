// DrapeTest, more of the tools and the re-settle on BR-Chan (Idle_00 paused, physics and look off), headless:
//   DF5  EN1: a clothes part with an unreadable mesh among the catalogue's first 200 rows: cloth.use answers unsupported with the sentence
//   DO4  avoidOthers: after a re-settle the top's particles within layerGap + thickness of her inner top (not cloth), measured the solver's way: at most
//        DN8's 50 within LayerDepth (the lead's ruling after L1 / L1'; DN8 named and routed to 7.5's layer work)
//   DD2  (spec 7.4a) the bottom's lowest front hem particle pulled 3 units down: centre at release >= 2.5; relax settled within 120; ratio >= 0.9
//   DD14 (spec 7.4a) after DD2's drag, DD2's region frozen (every particle within 1.0 of DD2's grab start, by Freeze) and a second drag of the same
//        bottom (the hem particle opposite DD2's grab through the hips' vertical axis, 1 unit down): the frozen vertices' bind offsets and DD2's centre
//        bit-equal
//   DD3  relax false commits with 0 relax steps
//   DD7  pin: the multipliers follow m <- m - m w s min(1, 10 dt) point by point; pinned particles stay at the skinned drape in a re-settle after a pose change
//   DD9  a local bump (the lead's fixture: «Freeze all», thaw within 0.8 of the grab's centre, a 0.5-unit drag outward): smooth (10 one-point strokes) lowers
//        its summed Laplacian; restore, 20 points (s = 1; one-point strokes following the bump's centre particle; the lead's terms after dt5): (a) relax
//        false - every touched particle's distance to the source is its start x prod(1 - 0.0833 w) within 1e-5; (b) relax true - the patch's mean
//        distance <= 0.75 of its start; both commit after
//        their release passes and relax (present: the bump > 0.1)
//   DD10 a button between two vertices; a drag across it breaks it at ratio 1.5 (the entry's broken); removed again (the definition stored; the strain printed).
//        The 7.2 trial's fastened button (the lead's rulings 2026-11-10 23:0x): the Button op on two front particles about 0.2 apart pulls them within the gap
//        (2 x the garment's thickness), one entry «Button», the definition holds a button of break 1 + 0.05 / rest; a later drag of its region 0.5 out
//        leaves it whole (distance <= rest + 0.05); with one end frozen, a drag pulling the other 0.1 away breaks it (the entry's broken); Shift + Button
//        (a seam) keeps the distance (<= 1e-6)
//   DJ2  a re-settle to Chair_A from a drape: steps, settled, max move reported (DN2)
//   DJ3  resettleAuto: a pose change while paused gives exactly one re-settle 0.5 s later; a playing animation none (present: the pose digest changed); a cancel of the field
//        of an automatic re-settle holds (no new re-settle within 1.5 s, the field stays cancelled)
//   DJ4  «Let it fall» is 7.1's settle (its reply and entry «Drape»); its creep from a drape reported (DN1)
//   DJ5  coverage is recomputed at a re-settle's end
//   DO7  a re-settle solves lower layers first (the results in layer order)
//   DF6  a renderer hidden by its clothes state reads hidden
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
    static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        // Ericson, Real-Time Collision Detection 5.1.5
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f) return a;
        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3) return b;
        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + d1 / (d1 - d3) * ab;
        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6) return c;
        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + d2 / (d2 - d6) * ac;
        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (d4 - d3) / ((d4 - d3) + (d5 - d6)) * (c - b);
        float den = 1f / (va + vb + vc);
        return a + ab * (vb * den) + ac * (vc * den);
    }

    static ClothRun RestUnderEditSolve(Host h, string k, ClothGarmentKey key)
    {
        var pre = h.Part.Resettle(k, new[] { key }, null, ExecuteOptions.NotRecorded);
        h.Until(() => pre.Done);
        h.Rt.ApplyNow();
        return pre;
    }

    static void Headless_F_More()
    {
        if (!(Want("DO4") || Want("DF5") || Want("DD2") || Want("DD14") || Want("DD3") || Want("DD7") || Want("DD9") || Want("DD10") || Want("DJ2") || Want("DJ3") || Want("DJ4") || Want("DJ5") || Want("DO7") || Want("DF6"))) return;

        Group("DD2", "the bottom's front hem pulled 3 units down: centre at release >= 2.5, relax settled within 120, ratio >= 0.9", () =>
        {
            var h = NewHost();
            try
            {
                string br = BrChan(h, physics: false);
                Idle(h, br, 0f, 0f);
                h.Ok(new { cmd = "cloth.set", scope = "scene", values = new { floor = "none" } }, "floor none");
                var bottom = Use(h, br, "clothes:bottom");
                if (bottom == null) return;
                var pre = RestUnderEditSolve(h, br, bottom.Value);
                var x = World(h, br, bottom.Value);
                var hips = Bone(h, br, "cf_J_Hips");
                // the hem's front: the lowest particle in front of the hips
                int lo = -1;
                for (int i = 0; i < x.Length; i++)
                {
                    var l = hips.InverseTransformPoint(x[i]);
                    if (l.z < 0f) continue;
                    if (lo < 0 || x[i].y < x[lo].y) lo = i;
                }
                var at = x[lo];
                var b = new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 1f, At = at, Points = new List<Vector3> { at + Vector3.down * 1.5f, at + Vector3.down * 3f }, StepsPer = 60, Relax = true };
                var run = RunSession(h, br, bottom.Value, b, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                var r = run.Session;
                Measure($"DD2 the bottom {bottom.Value.Renderer}: pre-rest {Res(pre)}; drag {Res(run)}; at release {G(r?.MovedAtRelease ?? -1)}, at commit {G(r?.Moved ?? -1)}; release passes {r?.ContactsBefore} -> {r?.ContactsAfter} in {r?.ContactPasses}");
                Check("the centre at the release >= 2.5; the relax settled within 120 steps; the centre at the commit >= 0.9 x at the release",
                      run.ErrorCode == null && r != null && r.MovedAtRelease >= 2.5f && r.Settled && r.RelaxSteps <= 120 && r.Moved >= 0.9f * r.MovedAtRelease,
                      $"{Res(run)}; ratio {G(r != null && r.MovedAtRelease > 0 ? r.Moved / r.MovedAtRelease : -1)}");
            }
            finally { h.Dispose(); }
        });

        Group("DD14", "after DD2, DD2's region frozen and a second drag of the same bottom: the frozen vertices and DD2's centre bit-equal", () =>
        {
            var h = NewHost();
            try
            {
                string br = BrChan(h, physics: false);
                Idle(h, br, 0f, 0f);
                h.Ok(new { cmd = "cloth.set", scope = "scene", values = new { floor = "none" } }, "floor none");
                var bottom = Use(h, br, "clothes:bottom");
                if (bottom == null) return;
                RestUnderEditSolve(h, br, bottom.Value);
                var x0 = World(h, br, bottom.Value);
                var hips = Bone(h, br, "cf_J_Hips");
                int lo = -1;
                for (int i = 0; i < x0.Length; i++)
                {
                    var l = hips.InverseTransformPoint(x0[i]);
                    if (l.z < 0f) continue;
                    if (lo < 0 || x0[i].y < x0[lo].y) lo = i;
                }
                var at = x0[lo];
                var b = new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 1f, At = at, Points = new List<Vector3> { at + Vector3.down * 1.5f, at + Vector3.down * 3f }, StepsPer = 60, Relax = true };
                var run = RunSession(h, br, bottom.Value, b, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                h.Frames(2);
                int c = Inst(h, br, bottom.Value).Sim.Graph.RenderToParticle[run.Session.Centre];
                // DD2's region: the particles within 1.0 of the grab's start in DD2's start shape, frozen where they are now (one freeze point each)
                var region = Enumerable.Range(0, x0.Length).Where(i => (x0[i] - x0[c]).magnitude <= 1.0f).ToList();
                var now = World(h, br, bottom.Value);
                var fr = RunSession(h, br, bottom.Value, new DrapeBegin { Mode = DrapeModes.Freeze, Radius = 0.001f, Strength = 1f, Points = region.Select(i => now[i]).ToList(), Relax = false }, new ExecuteOptions { Source = CommandSource.User, Label = "Freeze" });
                h.Frames(2);
                var inst = Inst(h, br, bottom.Value);
                var rp = inst.Sim.Graph.RenderToParticle;
                var regionSet = new HashSet<int>(region);
                int frozenOk = region.Count(i => inst.Sim.State.IsFrozen(i));
                var d1 = inst.Drape;
                var x1 = World(h, br, bottom.Value);
                // the second drag: the hem particle opposite DD2's grab (hips-local (-x, y, -z) of the grab's start), 1 unit down
                var lc = hips.InverseTransformPoint(x0[c]);
                var mirror = hips.TransformPoint(new Vector3(-lc.x, lc.y, -lc.z));
                int j = BorderParticles(inst.Sim.Graph).OrderBy(i => (x0[i] - mirror).sqrMagnitude).First();
                var b2 = new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 1f, At = x1[j], Points = new List<Vector3> { x1[j] + Vector3.down * 1f }, StepsPer = 120, Relax = true };
                var run2 = RunSession(h, br, bottom.Value, b2, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                h.Frames(2);
                var x2 = World(h, br, bottom.Value);
                var d2 = Inst(h, br, bottom.Value).Drape;
                rp = Inst(h, br, bottom.Value).Sim.Graph.RenderToParticle;   // the second drag's commit rebuilt the instance
                int verts = 0, offDiff = 0;
                for (int v = 0; v < rp.Length; v++)
                {
                    if (!regionSet.Contains(rp[v])) continue;
                    verts++;
                    for (int q = 0; q < 3; q++)
                        if (d1?.Offsets == null || d2?.Offsets == null || d1.Offsets.Length != d2.Offsets.Length || BitConverter.SingleToInt32Bits(d1.Offsets[3 * v + q]) != BitConverter.SingleToInt32Bits(d2.Offsets[3 * v + q])) { offDiff++; break; }
                }
                bool centreSame = BitConverter.SingleToInt32Bits(x2[c].x) == BitConverter.SingleToInt32Bits(x1[c].x) && BitConverter.SingleToInt32Bits(x2[c].y) == BitConverter.SingleToInt32Bits(x1[c].y)
                                  && BitConverter.SingleToInt32Bits(x2[c].z) == BitConverter.SingleToInt32Bits(x1[c].z);
                Measure($"DD14 DD2 {Res(run)}; freeze {Res(fr)}: region {region.Count} particles, frozen {frozenOk}; second drag at hem particle {j} ({G((x1[j] - x1[c]).magnitude)} from DD2's centre) {Res(run2)}; frozen render vertices {verts}, bind offsets not bit-equal {offDiff}; DD2's centre moved {G((x2[c] - x1[c]).magnitude)}");
                Check($"present: DD2's region frozen ({frozenOk} of {region.Count}) and the second drag committed; the frozen vertices' bind offsets and DD2's centre bit-equal",
                      region.Count > 0 && frozenOk == region.Count && run2.Session?.Committed == true && verts > 0 && offDiff == 0 && centreSame,
                      $"offsets not bit-equal {offDiff} of {verts}, centre same {centreSame}");
            }
            finally { h.Dispose(); }
        });

        Group("DD3", "relax false commits with 0 relax steps", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var b = S02Drag(h, br);
                b.Relax = false;
                var run = RunSession(h, br, top.Value, b, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                Check("committed with 0 relax steps", run.ErrorCode == null && run.Session.Committed && run.Session.RelaxSteps == 0 && run.Session.Steps > 0, Res(run));
            }
            finally { h.Dispose(); }
        });

        Group("DD7", "pin: the multipliers follow the formula point by point; pinned particles follow the skin in a re-settle after a pose change", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var inst = Inst(h, br, top.Value);
                int np = inst.Sim.Graph.ParticleCount;
                var x = World(h, br, top.Value);
                var spine = Bone(h, br, "cf_J_Spine01");
                var at = spine.TransformPoint(new Vector3(0, 0, 3));
                int c = Enumerable.Range(0, np).OrderBy(i => (x[i] - at).sqrMagnitude).First();
                float r = 0.3f, s = 0.5f, dt = ClothBrush.CommandDt;
                var m0 = new byte[np];
                h.Part.ReadParticles(br, top.Value, null, null, m0);
                // the expected multipliers of the vertices of one point at c (per render vertex, its particle's weight)
                var expected = new float[np];
                for (int i = 0; i < np; i++)
                {
                    float w = ClothBrush.Falloff((x[i] - x[c]).magnitude, r);
                    float m = m0[i];
                    float nm = m - m * w * s * Mathf.Min(1f, 10f * dt);
                    expected[i] = nm < 1f ? 0f : nm;
                }
                var run = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Pin, Radius = r, Strength = s, Points = new List<Vector3> { x[c] } }, new ExecuteOptions { Source = CommandSource.User, Label = "Pin" });
                var m1 = new byte[np];
                h.Part.ReadParticles(br, top.Value, null, null, m1);
                int off = 0, pinned = 0;
                for (int i = 0; i < np; i++)
                {
                    int want = (int)Mathf.Clamp(Mathf.Floor(expected[i] + 0.5f), 0, 255);
                    if (m1[i] != want && (inst.Sim.State.Flags[i] & ClothFlags.Stray) == 0) off++;
                }
                // strength 1 for 26 points: a pinned centre (the formula keeps 1 - min(1, 10 dt) = 0.833 per point: 100 drops below 1 after 26)
                var run2 = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Pin, Radius = r, Strength = 1f, Points = Enumerable.Repeat(x[c], 26).ToList() }, new ExecuteOptions { Source = CommandSource.User, Label = "Pin" });
                h.Part.ReadParticles(br, top.Value, null, null, m1);
                var pins = Enumerable.Range(0, np).Where(i => m1[i] == 0 && (Inst(h, br, top.Value).Sim.State.Flags[i] & ClothFlags.Stray) == 0).ToList();
                pinned = pins.Count;
                Idle(h, br, 0.5f, 0f);
                h.Frames(3);
                var carried = World(h, br, top.Value);
                var rs = h.Part.Resettle(br, null, null, ExecuteOptions.NotRecorded);
                h.Until(() => rs.Done);
                h.Rt.ApplyNow();
                var after = World(h, br, top.Value);
                float worst = pins.Count == 0 ? 0f : pins.Max(i => (after[i] - carried[i]).magnitude);
                Info($"pin {Res(run)}; multipliers off the formula {off}; pin x26 {Res(run2)}; pinned {pinned}; re-settle {Res(rs)}; pinned moved {G(worst)}");
                Check($"the multipliers follow the formula (present: pinned > 0 after the strong stroke: {pinned})", off == 0 && pinned > 0, $"off {off}");
                Check("pinned particles stay at the skinned drape (<= 1e-5)", worst <= 1e-5f, G(worst));
            }
            finally { h.Dispose(); }
        });

        Group("DD9", "a local bump (freeze all, thaw within 0.8, a 0.5-unit drag outward): smooth lowers its summed Laplacian; restore after 20 points brings the patch's mean distance to the source to <= 0.75 of its start", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                // the local bump (the lead's fixture after dt4): «Freeze all», thaw the particles within 0.8 of the grab's centre, drag that centre 0.5
                // units outward (the spine's forward axis there) with the relax on
                var spine = Bone(h, br, "cf_J_Spine01");
                var x0 = World(h, br, top.Value);
                var at = spine.TransformPoint(new Vector3(0, 0, 3));
                int centre = Enumerable.Range(0, x0.Length).OrderBy(i => (x0[i] - at).sqrMagnitude).First();
                var fz = StudioOps.For(h.Rt).DrapeFreeze(br, "clothes:top", TopRenderer, true, new ExecuteOptions { Source = CommandSource.User, Label = "Freeze" });
                h.Rt.ApplyNow();
                var th = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Thaw, Radius = 0.8f, Strength = 1f, Points = new List<Vector3> { x0[centre] } }, new ExecuteOptions { Source = CommandSource.User, Label = "Freeze" });
                var out0 = spine.TransformDirection(Vector3.forward).normalized;
                var xd = World(h, br, top.Value);
                var drag = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 1f, Centre = centre, At = xd[centre], Points = new List<Vector3> { xd[centre] + out0 * 0.5f }, StepsPer = 60, Relax = true }, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                var inst = Inst(h, br, top.Value);
                var g = inst.Sim.Graph;
                int np = g.ParticleCount;
                int frozenLeft = Enumerable.Range(0, np).Count(i => inst.Sim.State.IsFrozen(i));
                var x = World(h, br, top.Value);
                var patch = Enumerable.Range(0, np).Where(i => (x[i] - x[centre]).magnitude < 0.4f).ToList();
                float Lap(Vector3[] p)
                {
                    var sum = new Vector3[np]; var cnt = new int[np];
                    for (int e = 0; e < g.Edges.Length; e++) { var ed = g.Edges[e]; sum[ed.x] += p[ed.y]; cnt[ed.x]++; sum[ed.y] += p[ed.x]; cnt[ed.y]++; }
                    float t = 0f;
                    foreach (var i in patch) if (cnt[i] > 0) t += (sum[i] / cnt[i] - p[i]).magnitude;
                    return t;
                }
                var src = new NativeArray<float3>(np, Allocator.TempJob);
                var skin = new NativeArray<float4x4>(inst.Bindposes.Length, Allocator.TempJob);
                float Dist(Vector3[] p)
                {
                    inst = Inst(h, br, top.Value);
                    inst.ReadSkin(skin);
                    inst.SourceAt(skin, src);
                    return patch.Sum(i => (p[i] - (Vector3)src[i]).magnitude) / Math.Max(1, patch.Count);
                }
                try
                {
                    float bump = drag.Session?.Moved ?? 0f;
                    float lap0 = Lap(x);
                    // smooth: 10 one-point strokes, each at the bump's centre particle where the previous commit left it
                    DrapeRun sm = null;
                    var xs = x;
                    for (int k = 0; k < 10; k++)
                    {
                        sm = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Smooth, Radius = 0.4f, Strength = 1f, Points = new List<Vector3> { xs[centre] } }, new ExecuteOptions { Source = CommandSource.User, Label = "Smooth" });
                        xs = World(h, br, top.Value);
                    }
                    var x1 = xs;
                    float lap1 = Lap(x1);
                    // restore: 20 one-point strokes following the centre; the patch is the particles within r of the centre at the first stroke
                    patch = Enumerable.Range(0, np).Where(i => (x1[i] - x1[centre]).magnitude < 0.4f).ToList();
                    float d0 = Dist(x1);
                    // (a) relax false: the brush formula exactly - each touched particle's distance to the source x prod(1 - 0.5 w s min(1, 10 dt))
                    float[] Dists(Vector3[] p) { inst = Inst(h, br, top.Value); inst.ReadSkin(skin); inst.SourceAt(skin, src); var o = new float[np]; for (int i = 0; i < np; i++) o[i] = (p[i] - (Vector3)src[i]).magnitude; return o; }
                    var dStart = Dists(x1);
                    var factor = Enumerable.Repeat(1.0, np).ToArray();
                    var touchedA = new bool[np];
                    float rate = 0.5f * 1f * Mathf.Min(1f, 10f * ClothBrush.CommandDt);
                    var xa = x1;
                    int restoredA = 0;
                    var passesMoved = new HashSet<int>();
                    for (int k = 0; k < 20; k++)
                    {
                        var stA = Inst(h, br, top.Value).Sim.State;
                        for (int i = 0; i < np; i++)
                        {
                            if (stA.IsFrozen(i) || stA.InvMass[i] <= 0f) continue;
                            float wk = ClothBrush.Falloff((xa[i] - xa[centre]).magnitude, 0.4f);
                            if (wk > 0f) { factor[i] *= 1.0 - rate * wk; touchedA[i] = true; }
                        }
                        var ra = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Restore, Radius = 0.4f, Strength = 1f, Points = new List<Vector3> { xa[centre] }, Relax = false }, new ExecuteOptions { Source = CommandSource.User, Label = "Restore" });
                        if (ra.Session?.Committed == true) restoredA++;
                        foreach (var q in ra.Session?.PassesMoved ?? Array.Empty<int>()) passesMoved.Add(q);
                        xa = World(h, br, top.Value);
                    }
                    var dEnd = Dists(xa);
                    double errA = 0; int nA = 0;
                    // judged on the touched particles the release passes did not move (the lead's option (1)); the moved ones counted
                    int movedA = 0;
                    for (int i = 0; i < np; i++)
                    {
                        if (!touchedA[i]) continue;
                        if (passesMoved.Contains(i)) { movedA++; continue; }
                        nA++;
                        errA = Math.Max(errA, Math.Abs(dEnd[i] - dStart[i] * factor[i]));
                    }
                    for (int k = 0; k < restoredA; k++) h.Session.Commands.Undo();
                    h.Rt.ApplyNow();
                    // (b) relax true: the patch's mean distance after the commits
                    DrapeRun rs = null;
                    var xr = World(h, br, top.Value);
                    float d0b = Dist(xr);
                    int restored = 0;
                    for (int k = 0; k < 20; k++)
                    {
                        rs = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Restore, Radius = 0.4f, Strength = 1f, Points = new List<Vector3> { xr[centre] } }, new ExecuteOptions { Source = CommandSource.User, Label = "Restore" });
                        if (rs.Session?.Committed == true) restored++;
                        xr = World(h, br, top.Value);
                    }
                    var x2 = xr;
                    float d1 = Dist(x2);
                    Info($"freeze all {(fz?.Ok == true ? "ok" : fz?.Code + " " + fz?.Message)}; thaw {Res(th)}; frozen after the drag {frozenLeft} of {np}; drag {Res(drag)}; bump {G(bump)}; smooth (10 strokes, the last {Res(sm)}): Laplacian sum {G(lap0)} -> {G(lap1)}");
                    Info($"restore (a) relax false: {restoredA} of 20 strokes committed; {nA} touched particles the release passes did not move ({movedA} moved by them, not judged); the largest difference from start x prod(1 - {G(rate)} w) {G(errA)}; undone, the patch back to {G(d0b)} (it was {G(d0)})");
                    Info($"restore (b) relax true: {restored} of 20 strokes committed, the last {Res(rs)}: patch distance to the source {G(d0b)} -> {G(d1)}, ratio {G(d0b > 0 ? d1 / d0b : -1)} ({patch.Count} particles)");
                    Check($"present: the bump > 0.1 ({G(bump)}); smooth lowers the summed Laplacian", bump > 0.1f && lap1 < lap0, $"{G(lap0)} -> {G(lap1)}");
                    Check("restore (a), relax false: every touched particle the release passes did not move has its distance to the source = its start x prod(1 - 0.0833 w) within 1e-5 (present: such particles > 0)", nA > 0 && errA <= 1e-5, $"{nA} judged, {movedA} moved by the passes, max error {G(errA)}");
                    Check("restore (b), relax true: the patch's mean distance to the source after 20 points <= 0.75 of its start", d0b > 0f && d1 <= 0.75f * d0b, $"{G(d0b)} -> {G(d1)}, ratio {G(d0b > 0 ? d1 / d0b : -1)}");
                    Check("both commit after their release passes and relax (spec 7.4a: no solve during a stroke)",
                          sm?.Session?.Committed == true && rs?.Session?.Committed == true && sm.Session.Steps == 0 && rs.Session.Steps == 0 && sm.Session.RelaxSteps > 0 && rs.Session.RelaxSteps > 0,
                          $"smooth committed {sm?.Session?.Committed}, steps {sm?.Session?.Steps} + relax {sm?.Session?.RelaxSteps}; restore committed {rs?.Session?.Committed}, steps {rs?.Session?.Steps} + relax {rs?.Session?.RelaxSteps}");
                }
                finally { src.Dispose(); skin.Dispose(); }
            }
            finally { h.Dispose(); }
        });

        Group("DD10", "a button: added between two vertices, broken by a drag across it at ratio 1.5 (the entry's broken), removed", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var res = h.Rt.Model.File.Res;
                var x = World(h, br, top.Value);
                var inst = Inst(h, br, top.Value);
                var spine = Bone(h, br, "cf_J_Spine01");
                var at = spine.TransformPoint(new Vector3(0, 0, 3));
                var pv = inst.Sim.Graph.ParticleVertex;
                int c = Enumerable.Range(0, x.Length).OrderBy(i => (x[i] - at).sqrMagnitude).First();
                // a partner 0.3-0.5 units away, sideways
                int o = Enumerable.Range(0, x.Length).Where(i => { float d = (x[i] - x[c]).magnitude; return d > 0.3f && d < 0.5f; }).OrderBy(i => Mathf.Abs(x[i].y - x[c].y)).First();
                int va = pv[c], vb = pv[o];
                Edit(h, br, b => { var e = b.Find(top.Value); var d = ClothEdits.DefinitionOf(e, res, out string _) ?? new ClothDefinition(top.Value); if (ClothEdits.AddSeam(d, va, vb, 1.5f, ClothSeam.KindButton, out string why) < 0) return why; ClothEdits.StoreDefinition(e, d, res); return null; }, true, "Button");
                var row0 = h.Part.Instance(br, top.Value);
                var run = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.15f, Strength = 1f, Centre = c, At = x[c], Points = new List<Vector3> { x[c] + (x[c] - x[o]).normalized * 0.6f }, StepsPer = 60 }, new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                var x1 = World(h, br, top.Value);
                var e1 = BlockOf(h, br).Find(top.Value);
                float ratio = (x1[c] - x1[o]).magnitude / Mathf.Max(1e-4f, (x[c] - x[o]).magnitude);
                Info($"button {va}-{vb} (rest {G((x[c] - x[o]).magnitude)}); seams {row0?.Seams}; drag {Res(run)}; strain ratio after {G(ratio)}; broken {string.Join(",", e1.Broken)}");
                Check("the button was added and the drag across it broke it (the entry's broken)", row0 != null && row0.Seams == 1 && e1.Broken.Contains(0) && ratio > 1.5f, $"seams {row0?.Seams}, broken [{string.Join(",", e1.Broken)}], ratio {G(ratio)}");
                Edit(h, br, b => { var e = b.Find(top.Value); var d = ClothEdits.DefinitionOf(e, res, out string _); var why = ClothEdits.RemoveSeam(d, e, 0); if (why != null) return why; ClothEdits.StoreDefinition(e, d, res); return null; }, true, "Button");
                Check("removed", (h.Part.Instance(br, top.Value)?.Seams ?? -1) == 0);
            }
            finally { h.Dispose(); }
        });

        Group("DD10", "the fastened button (7.2 trial): two points about 0.2 apart within the gap; whole through a drag of its region; broken by a pull of 0.1; a seam keeps the distance", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var res = h.Rt.Model.File.Res;
                var ops = StudioOps.For(h.Rt);
                var x = World(h, br, top.Value);
                var inst = Inst(h, br, top.Value);
                var pv = inst.Sim.Graph.ParticleVertex.ToArray();
                float gap = 2f * inst.Values.Thickness;
                var at = Bone(h, br, "cf_J_Spine01").TransformPoint(new Vector3(0, 0, 3));
                int c = Enumerable.Range(0, x.Length).OrderBy(i => (x[i] - at).sqrMagnitude).First();
                int o = Enumerable.Range(0, x.Length).Where(i => { float d = (x[i] - x[c]).magnitude; return d > 0.18f && d < 0.22f; }).OrderBy(i => Mathf.Abs(x[i].y - x[c].y)).First();
                int va = pv[c], vb = pv[o];
                int undos = h.Session.Commands.UndoList.Count;
                var r = ops.DrapeButtonAdd(br, "clothes:top", TopRenderer, va, vb, false, new ExecuteOptions { Source = CommandSource.User, Label = "Button" }, true);
                if (!Check("the fastening started", r.Ok && r.Value is DrapeRun, r.Code + " " + r.Message)) return;
                var run = (DrapeRun)r.Value;
                h.Until(() => run.Done);
                h.Rt.ApplyNow();
                h.Frames(2);
                var x1 = World(h, br, top.Value);
                var e1 = BlockOf(h, br).Find(top.Value);
                var def = ClothEdits.DefinitionOf(e1, res, out string _);
                int k = def?.Seams.FindIndex(s => (s.A == va && s.B == vb) || (s.A == vb && s.B == va)) ?? -1;
                var seam = k >= 0 ? def.Seams[k] : null;
                var sims = Inst(h, br, top.Value)?.Sim?.Seams;
                float rest = sims != null && k >= 0 && k < sims.Count ? sims.Rest[k] : float.NaN;
                float d1 = (x1[c] - x1[o]).magnitude;
                var rs = run.Session;
                var es = h.Session.Commands.UndoList;
                Measure($"DD10 fasten: particles {c}, {o} (vertices {va}, {vb}) {G((x[c] - x[o]).magnitude)} apart -> {G(d1)} at the commit (gap {G(gap)}); result start {G(rs?.ButtonStart ?? -1)}, at release {G(rs?.ButtonAtRelease ?? -1)}, end {G(rs?.ButtonEnd ?? -1)}, closed {rs?.ButtonClosed}; steps {rs?.Steps} + relax {rs?.RelaxSteps}, settled {rs?.Settled}; rest {G(rest)}, break {G(seam?.Break ?? -1)} (1 + 0.05 / rest = {G(1f + 0.05f / rest)}), kind {seam?.Kind}; entries {es.Count - undos} {(es.Count > 0 ? es[0].Label : "-")}");
                Check("the Button op fastens: the two points within the gap at the commit; one entry «Button»; the definition holds a fastened button (kind 2) of break 1 + 0.05 / rest",
                      run.ErrorCode == null && d1 <= gap && es.Count == undos + 1 && es[0].Label == "Button" && seam != null && seam.Kind == ClothSeam.KindFastened && Mathf.Abs(seam.Break - (1f + 0.05f / rest)) <= 1e-3f * seam.Break,
                      $"{run.ErrorCode} {run.Error}; distance {G(d1)} (gap {G(gap)}), break {G(seam?.Break ?? -1)}, rest {G(rest)}, entries {es.Count - undos}");
                // a later drag of its region, 0.5 out along the body field's normal: the button stays whole
                var field = h.Part.CharaState(br)?.Field;
                var mid = 0.5f * (x1[c] + x1[o]);
                int c2 = Enumerable.Range(0, x1.Length).OrderBy(i => (x1[i] - mid).sqrMagnitude).First();
                FieldNormal(field, x1[c2], out var n);
                var drag = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Drag, Radius = 0.4f, Strength = 0.8f, Centre = c2, At = x1[c2], Points = new List<Vector3> { x1[c2] + n * 0.25f, x1[c2] + n * 0.5f }, StepsPer = 4 },
                                      new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                var x2 = World(h, br, top.Value);
                var e2 = BlockOf(h, br).Find(top.Value);
                float d2 = (x2[c] - x2[o]).magnitude;
                Info($"the drag of its region (centre {c2}, 0.5 along the normal): {Res(drag)}; the ends {G(d2)} apart; broken [{string.Join(",", e2.Broken)}]");
                Check("a later drag of its region 0.5 out: the button whole (not in the entry's broken), the ends within its rest + 0.05",
                      drag.ErrorCode == null && (drag.Session?.Moved ?? 0f) > 0.3f && !e2.Broken.Contains(k) && d2 <= rest + 0.05f, $"moved {G(drag.Session?.Moved ?? 0)}, distance {G(d2)}, broken [{string.Join(",", e2.Broken)}]");
                // one end frozen, the other pulled 0.1 away: broken
                float half = 0.5f * Mathf.Max(d2, 1e-3f);
                var fz = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Freeze, Radius = half, Strength = 1f, Points = new List<Vector3> { x2[o] } }, ExecuteOptions.NotRecorded);
                var u = (x2[c] - x2[o]).normalized;
                var pull = RunSession(h, br, top.Value, new DrapeBegin { Mode = DrapeModes.Drag, Radius = half, Strength = 1f, Centre = c, At = x2[c], Points = new List<Vector3> { x2[c] + u * 0.05f, x2[c] + u * 0.1f }, StepsPer = 30 },
                                      new ExecuteOptions { Source = CommandSource.User, Label = "Drag" });
                var x3 = World(h, br, top.Value);
                var e3 = BlockOf(h, br).Find(top.Value);
                float d3 = (x3[c] - x3[o]).magnitude;
                Info($"the end {o} frozen ({Res(fz)}); the pull of {c} by 0.1: {Res(pull)}; the ends {G(d3)} apart (rest + 0.05 = {G(rest + 0.05f)}); broken [{string.Join(",", e3.Broken)}]");
                Check("one end frozen, the other pulled 0.1 away: the button broken, listed in the entry's broken (present: the ends farther apart than rest + 0.05)",
                      pull.ErrorCode == null && e3.Broken.Contains(k) && d3 > rest + 0.05f, $"distance {G(d3)}, broken [{string.Join(",", e3.Broken)}]");
            }
            finally { h.Dispose(); }
            // Shift + Button: a seam that keeps the distance
            var (h2, br2, top2) = TopScene();
            try
            {
                if (top2 == null) return;
                var x = World(h2, br2, top2.Value);
                var pv = Inst(h2, br2, top2.Value).Sim.Graph.ParticleVertex.ToArray();
                var at = Bone(h2, br2, "cf_J_Spine01").TransformPoint(new Vector3(0, 0, 3));
                int c = Enumerable.Range(0, x.Length).OrderBy(i => (x[i] - at).sqrMagnitude).First();
                int o = Enumerable.Range(0, x.Length).Where(i => { float d = (x[i] - x[c]).magnitude; return d > 0.18f && d < 0.22f; }).OrderBy(i => Mathf.Abs(x[i].y - x[c].y)).First();
                int undos = h2.Session.Commands.UndoList.Count;
                var r = StudioOps.For(h2.Rt).DrapeButtonAdd(br2, "clothes:top", TopRenderer, pv[c], pv[o], true, new ExecuteOptions { Source = CommandSource.User, Label = "Button" }, false);
                h2.Rt.ApplyNow();
                h2.Frames(2);
                var x1 = World(h2, br2, top2.Value);
                var def = ClothEdits.DefinitionOf(BlockOf(h2, br2).Find(top2.Value), h2.Rt.Model.File.Res, out string _);
                var made = def?.Seams.LastOrDefault();
                float dd = Mathf.Abs((x1[c] - x1[o]).magnitude - (x[c] - x[o]).magnitude);
                var es = h2.Session.Commands.UndoList;
                Info($"Shift + Button: {(r.Ok ? "ok" : r.Code + " " + r.Message)}; distance {G((x[c] - x[o]).magnitude)} -> {G((x1[c] - x1[o]).magnitude)}; kind {made?.Kind}, break {G(made?.Break ?? -1)}; entries {es.Count - undos}");
                Check("Shift + Button: a seam (kind seam, break 1.5) that keeps the distance (<= 1e-6); one entry «Button»", r.Ok && made != null && made.Kind == ClothSeam.KindSeam && made.Break == 1.5f && dd <= 1e-6f && es.Count == undos + 1 && es[0].Label == "Button",
                      $"kind {made?.Kind}, change {G(dd)}, entries {es.Count - undos}");
            }
            finally { h2.Dispose(); }
        });

        Group("DJ2", "a re-settle to Chair_A from a drape: steps, settled and max move reported (DN2)", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 300, ExecuteOptions.NotRecorded);
                h.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 1, no = 11, time = 0f, speed = 0f }, "Chair_A");
                h.Frames(5);
                var run = h.Part.Resettle(br, null, null, ExecuteOptions.NotRecorded);
                h.Until(() => run.Done);
                Measure($"DJ2 Chair_A from a drape: {Res(run)}");
                Check("the re-settle ran to its end (reported)", run.Done && run.ErrorCode == null, Res(run));
            }
            finally { h.Dispose(); }
        });

        Group("DJ3", "resettleAuto: a pose change while paused gives exactly one re-settle 0.5 s later; a playing animation none; a cancel of its field holds", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 60, ExecuteOptions.NotRecorded);
                var w = h.Rt.Model.Cloth?.Clone() ?? new SceneClothWorld();
                ClothValues.SetMany(w, new JObject { [ClothValues.ResettleAuto] = true }, out bool _);
                h.Session.Commands.Execute(new ClothWorldEditCommand(w, ClothEditCommand.LabelCloth), ExecuteOptions.NotRecorded);
                h.Rt.ApplyNow();
                int a0 = h.Part.AutoResettles;
                h.Until(() => false, 1.0);
                int noChange = h.Part.AutoResettles - a0;
                string d0 = h.Part.CharaState(br).LastSolveDigest;
                Idle(h, br, 0.5f, 0f);
                var sv0 = ClothValues.Scene(h.Rt.Model.Cloth);
                string d1 = h.Part.CharaState(br).PoseDigest(sv0.Voxel, sv0.SkinOffset);   // the pose right after the paused change
                var sw = System.Diagnostics.Stopwatch.StartNew();
                double firstAt = -1;
                h.Until(() => { if (firstAt < 0 && h.Part.AutoResettles > a0) firstAt = sw.Elapsed.TotalSeconds; return false; }, 2.5);
                int one = h.Part.AutoResettles - a0;
                h.Until(() => h.Part.Busy(br) == ClothBusy.None, 60);
                // a playing animation: none
                h.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 0, no = 0, time = 0f, speed = 1f }, "the idle row playing");
                int a1 = h.Part.AutoResettles;
                h.Until(() => false, 2.0);
                int playing = h.Part.AutoResettles - a1;
                Info($"before the pose change {noChange}; after it {one} (first at {G(firstAt)} s); while playing {playing}");
                Check("present: the pose digest changed", d1 != null && d0 != d1, $"{d0} -> {d1}");
                Check("exactly one re-settle about 0.5 s after the change; none before it; none while playing", noChange == 0 && one == 1 && firstAt >= 0.5 && playing == 0, $"{noChange} / {one} at {G(firstAt)} s / {playing}");
                // a cancel of the field an automatic re-settle waits for holds (after the playing step, so that its "none while playing" is not the cancel's)
                h.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 1, no = 11, time = 0f, speed = 0f }, "Chair_A");
                int a2 = h.Part.AutoResettles;
                h.Until(() => h.Part.AutoResettles > a2, 2.5);
                int cancelled = h.Part.CancelField(br);
                if (h.Part.AutoResettles == a2) Check("an automatic re-settle within 2.5 s of the change to Chair_A", false, "none");
                else if (cancelled == 0) Warn("DJ3 cancel NOT READ: no field bake ran when the automatic re-settle started (the field was ready before the cancel)");
                else
                {
                    h.Until(() => false, 1.5);
                    int after = h.Part.AutoResettles - a2;
                    string state = h.Part.DrapeField(br).State;
                    var busy = h.Part.Busy(br);
                    Check("a cancel of the field of an automatic re-settle holds: no new re-settle within 1.5 s, the field stays cancelled, nothing busy",
                          after == 1 && state == "cancelled" && busy == ClothBusy.None, $"re-settles {after}, field {state}, busy {busy}");
                }
            }
            finally { h.Dispose(); }
        });

        Group("DJ4", "«Let it fall» is 7.1's settle (its reply and entry «Drape»); its creep from a drape reported (DN1)", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                ClothPart.SettleFrameMs = 200;
                var r1 = SettleNow(h, br, new[] { top.Value }, 300, ExecuteOptions.From(CommandSource.User));
                var x1 = World(h, br, top.Value);
                var r2 = SettleNow(h, br, new[] { top.Value }, 300, ExecuteOptions.From(CommandSource.User));
                var x2 = World(h, br, top.Value);
                var mv = Enumerable.Range(0, x1.Length).Select(i => (x2[i] - x1[i]).magnitude).OrderBy(v => v).ToList();
                Measure($"DJ4 «Let it fall» twice: {Res(r1)} / {Res(r2)}; creep p50 {G(mv[mv.Count / 2])}, max {G(mv.Last())}");
                Check("a 7.1 settle with its entry «Drape»", r2.ErrorCode == null && h.Session.Commands.UndoList.FirstOrDefault()?.Label == ClothEditCommand.LabelDrape);
            }
            finally { h.Dispose(); }
        });

        Group("DJ5", "coverage is recomputed at a re-settle's end", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                Edit(h, br, b => ClothEdits.SetMasks(b, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool _));
                ClothPart.SettleFrameMs = 200;
                SettleNow(h, br, new[] { top.Value }, 60, ExecuteOptions.NotRecorded);
                RunSession(h, br, top.Value, S02Drag(h, br), ExecuteOptions.NotRecorded);
                var c0 = h.Part.Coverage(br);
                h.Ok(new { cmd = "chara.anime", key = br, group = 19, category = 1, no = 11, time = 0f, speed = 0f }, "Chair_A");
                h.Frames(5);
                var run = h.Part.Resettle(br, null, 200, ExecuteOptions.NotRecorded);
                h.Until(() => run.Done);
                h.Rt.ApplyNow();
                var c1 = h.Part.Coverage(br);
                Info($"upper revealed {c0?.Upper.Revealed} -> {c1?.Upper.Revealed}; lower {c0?.Lower.Revealed} -> {c1?.Lower.Revealed}; re-settle {Res(run)}");
                Check("the reveal count changes with the drape", c0 != null && c1 != null && (c0.Upper.Revealed != c1.Upper.Revealed || c0.Lower.Revealed != c1.Lower.Revealed));
            }
            finally { h.Dispose(); }
        });

        Group("DO7", "a re-settle solves lower layers first", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                var bottom = Use(h, br, "clothes:bottom");
                var inner = Use(h, br, "clothes:innerTop");
                var run = h.Part.Resettle(br, null, 40, ExecuteOptions.NotRecorded);
                h.Until(() => run.Done);
                var layers = run.Results.Select(r => Inst(h, br, r.Key)?.Layer ?? -1).ToList();
                Info("results: " + string.Join(", ", run.Results.Select(r => r.Key.Part + " " + r.Key.Renderer + " layer " + (Inst(h, br, r.Key)?.Layer ?? -1))));
                bool ordered = true;
                for (int i = 1; i < layers.Count; i++) ordered &= layers[i] >= layers[i - 1];
                Check("the results in layer order (lower first)", run.Results.Count >= 2 && ordered, string.Join(" ", layers));
            }
            finally { h.Dispose(); }
        });

        Group("DF5", "EN1: a clothes part with an unreadable mesh among the catalogue's first 200 rows: cloth.use answers unsupported with the sentence (a part with both kinds warns)", () =>
        {
            var h = NewHost();
            try
            {
                string br = BrChan(h, physics: false);
                Idle(h, br, 0f, 0f);
                var cat = services.Catalog;
                var rows = new List<HS2Next.Content.ListEntry>();
                foreach (int c in new[] { 240, 241 })
                    rows.AddRange(cat.EntriesOf(c).Where(e => e != null));
                rows = rows.OrderBy(e => e.IsVanilla ? 0 : 1).ToList();
                int tried = 0;
                string found = null, part = null;
                ClothWornRenderer bad = null;
                bool mixed = false;
                foreach (var e in rows)
                {
                    if (tried >= 200) break;
                    tried++;
                    string kind = e.Category == 240 ? "top" : "bottom";
                    var op = new StudioOps(h.Rt).ChangeItem(new[] { br }, "appearance.coord.clothes." + kind + ".item", e.Key.ToString());
                    if (op == null || !op.Ok) continue;
                    h.Rt.ApplyNow();
                    var wp = h.Part.Worn(br)?.FirstOrDefault(p => ClothPartKeys.Same(p.Part, "clothes:" + kind));
                    var u = wp?.Renderers.FirstOrDefault(r => !r.Readable);
                    if (u == null) continue;
                    found = e.Key.ToString(); part = wp.Part; bad = u; mixed = wp.Renderers.Any(r => r.Readable);
                    break;
                }
                if (found == null) { Warn($"DF5 NOT READ: no clothes part with an unreadable mesh among the first {tried} rows"); return; }
                var reply = h.Call(new { cmd = "cloth.use", key = br, part });
                string want = ClothInstance.UnreadableText(bad.Renderer, part, found);
                bool ok = (bool?)reply["ok"] == true;
                string text = h.LastText;
                Info($"the part {part} of {found} (after {tried} rows): {bad.Renderer} unreadable, readable ones too {mixed}; reply {Short(text)}");
                Check($"present: the unreadable renderer found ({bad.Renderer}); cloth.use answers {(mixed ? "ok with a warning" : "unsupported")} with the sentence",
                      text.Contains(want) && (mixed ? ok : (string)reply["code"] == "unsupported"), want);
            }
            finally { h.Dispose(); }
        });

        Group("DO4", "avoidOthers: after a re-settle the top's particles within layerGap + thickness of her inner top (not cloth), measured the solver's way; DN8 (the lower-layer contact misses particles between the inner garment's triangles) reported", () =>
        {
            var counts = new List<(int within, int beyond)>();
            int innerTris = 0;
            foreach (bool avoid in new[] { true, false })
            {
                var (h, br, top) = TopScene();
                try
                {
                    if (top == null) return;
                    SetValue(h, br, top.Value, ClothValues.AvoidOthers, avoid);
                    var r = h.Rt.FindChara(br);
                    var inner = h.Part.Worn(br)?.FirstOrDefault(p => ClothPartKeys.Same(p.Part, "clothes:innerTop"));
                    var smr = inner == null ? null : r.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(s2 => inner.Renderers.Any(w => w.Renderer == s2.name) && s2.gameObject.activeInHierarchy && s2.sharedMesh && s2.sharedMesh.isReadable);
                    if (!smr) { Check("present: an inner top that is not cloth", false, "none"); return; }
                    var run = h.Part.Resettle(br, null, 300, ExecuteOptions.NotRecorded);
                    h.Until(() => run.Done);
                    // the solver's end (the read before the next Apply), measured the solver's way: the signed distance to the inner top's closest
                    // triangle (edges and vertices included), outward by the body field at that point
                    var inst = Inst(h, br, top.Value);
                    var x = World(h, br, top.Value);
                    var prm = inst.Params(ClothValues.Scene(h.Rt.Model.Cloth), true);
                    float gap = prm.LayerGap + prm.Thickness;
                    var sk = ClothReference.Skinned(smr, smr.sharedMesh);
                    innerTris = sk.Indices.Length / 3;
                    var f = h.Part.CharaState(br).Field;
                    int within = 0, beyond = 0;
                    for (int i = 0; i < x.Length; i++)
                    {
                        float best = float.MaxValue, signedBest = 0f;
                        for (int t = 0; t < sk.Indices.Length; t += 3)
                        {
                            Vector3 a = sk.Positions[sk.Indices[t]], b = sk.Positions[sk.Indices[t + 1]], c = sk.Positions[sk.Indices[t + 2]];
                            var q = ClosestOnTriangle(x[i], a, b, c);
                            float l = (x[i] - q).magnitude;
                            if (l >= best) continue;
                            var fn = Vector3.Cross(b - a, c - a).normalized;
                            if (f != null && f.Sample(q, out float _, out var g) && Vector3.Dot(fn, (Vector3)(float3)g) < 0f) fn = -fn;
                            best = l;
                            signedBest = Vector3.Dot(x[i] - q, fn) >= 0f ? l : -l;
                        }
                        if (best > 0.1f) continue;
                        if (signedBest <= -prm.LayerDepth) beyond++;
                        else if (signedBest < gap - 1e-4f) within++;
                    }
                    counts.Add((within, beyond));
                    Info($"avoidOthers {avoid}: re-settle {Res(run)}; the top's particles within the gap {G(gap)} of the inner top {smr.name} ({innerTris} triangles), the solver's measure: within LayerDepth {within}, beyond LayerDepth {beyond}");
                    h.Rt.ApplyNow();
                }
                finally { h.Dispose(); }
            }
            Info($"DN8: the lower-layer contact misses outer particles whose projection falls between the inner garment's triangles (50 within LayerDepth on BR-Chan's top over her inner top when named); this run {(counts.Count > 0 ? counts[0].within : -1)}");
            Check($"present: the inner top's triangles > 0 ({innerTris}); with avoidOthers the solver-measured count within LayerDepth is at most DN8's 50 (without it {(counts.Count > 1 ? counts[1].within : -1)}, printed)",
                  innerTris > 0 && counts.Count == 2 && counts[0].within <= 50, string.Join(" / ", counts.Select(c => c.within + " within, " + c.beyond + " beyond")));
        });

        Group("DF6", "a renderer hidden by its clothes state reads hidden", () =>
        {
            var (h, br, top) = TopScene();
            try
            {
                if (top == null) return;
                bool before = h.Part.IsHidden(br, top.Value);
                h.Ok(new { cmd = "chara.clothes", key = br, states = new Dictionary<string, int> { ["top"] = 1 } }, "top half");
                h.Frames(2);
                bool half = h.Part.IsHidden(br, top.Value);
                h.Ok(new { cmd = "chara.clothes", key = br, states = new Dictionary<string, int> { ["top"] = 0 } }, "top on");
                h.Frames(2);
                Check("present: the state half; the top reads hidden then, not before", !before && half, $"before {before}, half {half}");
            }
            finally { h.Dispose(); }
        });
    }
}
