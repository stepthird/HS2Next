// ChainKernelTest's K7 group (the lead's rulings of 2026-11-17 21:3x and 21:4x): the time reductions that must leave the same bits.
// (1) the garment surface's block compaction against the serial scans (GarmentSurface.SerialCompaction); (4') the substeps' garment skip by
// the triangle inequality against testing every candidate (ChainSettings.NoGarmentSkip); (2) a character's instances as one group job on the
// garments' frame handle (ChainSolver.ScheduleGroup, the deferred garment view) against one job an instance after the garments' frame completed.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

public static partial class ChainKernelTest
{
    static bool BitEq(float a, float b) => math.asuint(a) == math.asuint(b);
    static bool BitEq(float3 a, float3 b) => math.all(math.asuint(a) == math.asuint(b));
    static bool BitEq(float4 a, float4 b) => math.all(math.asuint(a) == math.asuint(b));

    static void Headless_N_K7() => Group("K7", "K7's reductions leave the same bits: the block compaction, the garment skip, the group job on the garments' handle", () =>
    {
        // (1) a 41 x 81 sheet (6400 triangles in 25 blocks), a moving skin, twelve points over a part of it; the slot off for one frame
        {
            var (sv, sidx) = Sheet(41, 81, 0.05f, new float3(-1f, 0f, -2f), new float3(1, 0, 0), new float3(0, 0, 1));
            var v = new NativeArray<float3>(sv.ToArray(), Allocator.TempJob);
            var ind = new NativeArray<int>(sidx.ToArray(), Allocator.TempJob);
            var bi = new NativeArray<int4>(sv.Count, Allocator.TempJob);
            var bw = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), sv.Count).ToArray(), Allocator.TempJob);
            var sk = new NativeArray<float4x4>(1, Allocator.TempJob);
            var pts = new NativeArray<float3>(12, Allocator.TempJob);
            using var ga = new GarmentSurface();
            using var gs = new GarmentSurface { SerialCompaction = true };
            try
            {
                int sa = ga.Add(v, ind, bi, bw, 1), ss = gs.Add(v, ind, bi, bw, 1);
                bool same = true; string where = "-";
                int keptMin = int.MaxValue, keptMax = 0; float movedMax = 0f;
                for (int f = 0; f < 16 && same; f++)
                {
                    sk[0] = float4x4.Translate(new float3(0.02f * f, 0.005f * f, 0f));
                    ga.SetSkin(sa, sk); gs.SetSkin(ss, sk);
                    bool on = f != 6;
                    ga.SetActive(sa, on); gs.SetActive(ss, on);
                    for (int q = 0; q < pts.Length; q++) pts[q] = new float3(0.5f + 0.04f * q - 0.02f * f, 0.1f + 0.005f * f + 0.02f * (q % 3), -1.5f + 0.03f * q + 0.1f * f);
                    ga.Update(0.05f, pts, 0.15f); gs.Update(0.05f, pts, 0.15f);
                    var a = ga.View; var b = gs.View;
                    if (on) { keptMin = math.min(keptMin, a.Triangles.Length); keptMax = math.max(keptMax, a.Triangles.Length); }
                    movedMax = math.max(movedMax, a.Info[2]);
                    for (int k = 0; k < 4; k++) if (!BitEq(a.Info[k], b.Info[k])) { same = false; where = $"frame {f} info[{k}]"; }
                    if (a.Triangles.Length != b.Triangles.Length) { same = false; where = $"frame {f} the count"; break; }
                    for (int t = 0; t < a.Triangles.Length && same; t++)
                        if (math.any(a.Triangles[t] != b.Triangles[t]) || math.any(a.CellMin[t] != b.CellMin[t]) || a.Slot[t] != b.Slot[t] || !BitEq(a.Outward[t], b.Outward[t]) || !BitEq(a.Sphere[t], b.Sphere[t]))
                        { same = false; where = $"frame {f} triangle {t}"; }
                    for (int k = 0; k < 2 && same; k++)
                    {
                        if (a.Hash[k].Length != b.Hash[k].Length) { same = false; where = $"frame {f} hash {k}'s length"; break; }
                        for (int e = 0; e < a.Hash[k].Length; e++) if (a.Hash[k][e] != b.Hash[k][e]) { same = false; where = $"frame {f} hash {k}"; break; }
                    }
                    if (same && a.HashCell[0].Length != b.HashCell[0].Length) { same = false; where = $"frame {f} the hash cells' length"; }
                    for (int e = 0; e < a.HashCell[0].Length && same; e++) if (math.any(a.HashCell[0][e] != b.HashCell[0][e])) { same = false; where = $"frame {f} the hash cells"; }
                }
                Check("(1) the block compaction: the same kept triangles (order, outward sides, slots, spheres, first cells), hash and info (cell, mask, largest move, reach) bit for bit as the serial scans over 16 frames (control: kept 1..all-1, a move > 0)",
                      same && keptMin > 0 && keptMax < ga.Triangles && movedMax > 0f,
                      $"same {same} ({where}); kept {keptMin}-{keptMax} of {ga.Triangles} triangles in {(ga.Triangles + 255) / 256} blocks; the largest move {F(movedMax, 4)}");
            }
            finally { v.Dispose(); ind.Dispose(); bi.Dispose(); bw.Dispose(); sk.Dispose(); pts.Dispose(); }
        }

        // (4') and (2): nine strands (an instance each) of six particles 0.25 apart lying 0.04 over a garment sheet (sagging onto it) above a box
        // body field, swept fast over it (0.4 sin(pi t) along x, 0.3 sin(3 t) along z) for 120 frames; three runs: A the product with one job an
        // instance after the garments' frame completed (counting the candidates), B every candidate tested (NoGarmentSkip), C the group job on
        // the garments' frame handle (a job of 8 instances and one alone)
        {
            var (rest, idx) = Sheet(41, 41, 0.05f, new float3(-1f, 0f, -1f), new float3(1, 0, 0), new float3(0, 0, 1));
            using var box = BoxField(new float3(0f, -0.6f, 0f), new float3(1.5f, 0.5f, 1.5f), out _);
            SetSkin1(box, float4x4.identity, true);
            (List<float3[]> x, List<float3[]> v, List<float3[]> o, long tested, long fail, long skippable, int contactFrames) Run(int mode)
            {
                using var g = new GarmentSurface();
                var gv = new NativeArray<float3>(rest.ToArray(), Allocator.TempJob);
                var gi = new NativeArray<int>(idx.ToArray(), Allocator.TempJob);
                var gb = new NativeArray<int4>(rest.Count, Allocator.TempJob);
                var gw = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), rest.Count).ToArray(), Allocator.TempJob);
                var sk = new NativeArray<float4x4>(1, Allocator.TempJob);
                var strands = new List<Synth>();
                var lx = new List<float3[]>(); var lv = new List<float3[]>(); var lo = new List<float3[]>();
                long tested = 0, fail = 0, skippable = 0; int cf = 0;
                try
                {
                    int slot = g.Add(gv, gi, gb, gw, 1);
                    for (int j = 0; j < 9; j++)
                    {
                        var s = new Synth().Strand(new float3(-0.8f, 0.04f, -0.8f + 0.2f * j), 6, 0.25f, new float3(1, 0, 0));
                        strands.Add(s);
                        s.Build(P(0.1f, 0.05f, 0.5f, 0f, 0.05f));
                        s.Prm.SleepSubsteps = 0; s.Prm.Sag = 0.3f;
                        s.Prm.NoGarmentSkip = mode == 1;
                        s.Prm.CountGarment = mode == 0;
                        s.C.Garments = g;
                        s.C.AddBody(box);
                    }
                    var d = new ChainSubstep[strands.Count];
                    for (int f = 0; f < 120; f++)
                    {
                        float t = (f + 1) / 60f;
                        foreach (var s in strands) s.Pose(quaternion.identity, new float3(0.4f * math.sin(math.PI * t), 0f, 0.3f * math.sin(3f * t)));
                        sk[0] = float4x4.Translate(new float3(0f, 0f, 0.05f * math.sin(2f * t)));
                        g.SetSkin(slot, sk);
                        int nSph = strands.Sum(s => ChainSolver.SimulatedCount(s.S));
                        var sph = new NativeArray<float4>(math.max(1, nSph), Allocator.TempJob);
                        int ns = 0;
                        foreach (var s in strands) ns += ChainSolver.GarmentSpheres(s.S, s.Prm, 8, sph, ns);
                        try
                        {
                            if (mode == 2)
                            {
                                var gh = g.Schedule(0.05f, sph.GetSubArray(0, ns));
                                try
                                {
                                    for (int j = 0; j < strands.Count; j++)
                                    {
                                        var s = strands[j];
                                        s.Time += 8 * s.Prm.H;
                                        d[j] = ChainSolver.Data(s.S, s.Prm, s.C, null, 8, s.Time, true);
                                    }
                                    ChainSolver.ScheduleGroup(d, strands.Count, gh).Complete();
                                }
                                finally { gh.Complete(); }
                            }
                            else
                            {
                                g.Update(0.05f, sph.GetSubArray(0, ns));
                                foreach (var s in strands) s.Frame(8);
                            }
                        }
                        finally { sph.Dispose(); }
                        bool contact = false;
                        foreach (var s in strands)
                        {
                            lx.Add(s.S.X.ToArray()); lv.Add(s.S.V.ToArray()); lo.Add(s.S.XOut.ToArray());
                            tested += s.S.Ints[13]; fail += s.S.Ints[14]; skippable += s.S.Ints[15];
                            if (s.S.Ints[7] > 0) contact = true;
                        }
                        if (contact) cf++;
                    }
                }
                finally
                {
                    foreach (var s in strands) s.Dispose();
                    gv.Dispose(); gi.Dispose(); gb.Dispose(); gw.Dispose(); sk.Dispose();
                }
                return (lx, lv, lo, tested, fail, skippable, cf);
            }
            var A = Run(0); var B = Run(1); var C = Run(2);
            string Diff(List<float3[]> p, List<float3[]> q)
            {
                int n = 0; float most = 0f;
                for (int f = 0; f < p.Count; f++) for (int i = 0; i < p[f].Length; i++) if (!BitEq(p[f][i], q[f][i])) { n++; most = math.max(most, math.distance(p[f][i], q[f][i])); }
                return n == 0 ? "equal" : $"{n} differ (largest {most:0.###e+0})";
            }
            bool Same(params string[] d) => d.All(x => x == "equal");
            string bx = Diff(A.x, B.x), bv = Diff(A.v, B.v), bo = Diff(A.o, B.o);
            Check("(4') the substeps' garment skip by the triangle inequality: the particles (X, V) and the output (XOut) bit-equal to testing every candidate, 9 strands x 120 frames (control: frames with contacts > 0, skippable candidates > 0)",
                  Same(bx, bv, bo) && A.contactFrames > 0 && A.skippable > 0,
                  $"X {bx}, V {bv}, XOut {bo}; frames with contacts {A.contactFrames} of 120; candidates tested in the substeps {A.tested}, failing the sphere test {A.fail} ({F(100.0 * A.fail / math.max(1, A.tested), 1)} %), skippable {A.skippable} ({F(100.0 * A.skippable / math.max(1, A.tested), 1)} %)");
            string cx = Diff(A.x, C.x), cv = Diff(A.v, C.v), co = Diff(A.o, C.o);
            Check("(2) the group job on the garments' frame handle (a job of 8 instances and one alone, the deferred garment view): the particles and the output bit-equal to one job an instance after the garments' frame completed",
                  Same(cx, cv, co) && A.contactFrames > 0, $"X {cx}, V {cv}, XOut {co}");
        }
    });

    /// <summary>K8 (the lead's 23:5x defect, found by T's metric under scene.step): an asleep chain's output pass read the garment candidates of its
    /// last stepped frame, indices into an active-triangle list the surface has rebuilt since. A sheet 2 x 4 (41 x 81 vertices, rows along z
    /// in triangle order); strand A (6 particles, r 0.05) lies on its far end and falls asleep there in contact; strand B (10 particles, r 0.1)
    /// lies on its near end (its triangles come first in the list) for 90 frames, then is lifted 3 units off: the list shrinks to A's
    /// triangles. Per frame with A asleep, A's candidate indices against the list's length; the job exceptions logged meanwhile (Burst's
    /// safety checks); control: StaleGarmentCandidates (the broadphase on stepped frames only, the defect's path) shows them.</summary>
    static void Headless_O_K8() => Group("K8", "an asleep chain's output pass reads this frame's garment candidates (the lead's 23:5x defect)", () =>
    {
        var (rest, idx) = Sheet(41, 81, 0.05f, new float3(-1f, 0f, -2f), new float3(1, 0, 0), new float3(0, 0, 1));
        (int asleep, int bad, int exceptions, int listMax, int listMin, int contactAsleep) Run(bool stale)
        {
            using var g = new GarmentSurface();
            var gv = new NativeArray<float3>(rest.ToArray(), Allocator.TempJob);
            var gi = new NativeArray<int>(idx.ToArray(), Allocator.TempJob);
            var gb = new NativeArray<int4>(rest.Count, Allocator.TempJob);
            var gw = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), rest.Count).ToArray(), Allocator.TempJob);
            var sk = new NativeArray<float4x4>(new[] { float4x4.identity }, Allocator.TempJob);
            int exceptions = 0;
            void OnLog(string msg, string trace, UnityEngine.LogType type) { if (msg != null && msg.Contains("IndexOutOfRange")) System.Threading.Interlocked.Increment(ref exceptions); }
            UnityEngine.Application.logMessageReceivedThreaded += OnLog;
            var a = new Synth().Strand(new float3(-0.5f, 0.04f, 1.5f), 6, 0.15f, new float3(1, 0, 0));
            var b = new Synth().Strand(new float3(-0.8f, 0.04f, -1.6f), 10, 0.15f, new float3(1, 0, 0));
            int asleep = 0, bad = 0, listMax = 0, listMin = int.MaxValue, contactAsleep = 0;
            try
            {
                int slot = g.Add(gv, gi, gb, gw, 1);
                g.SetSkin(slot, sk);
                a.Build(P(0.1f, 0.05f, 0.5f, 0f, 0.05f)); b.Build(P(0.1f, 0.05f, 0.5f, 0f, 0.1f));
                foreach (var s in new[] { a, b })
                {
                    s.Prm.CollideBody = false; s.Prm.Sag = 0.3f; s.Prm.StaleGarmentCandidates = stale;
                    s.C.Garments = g;
                }
                b.Prm.SleepSubsteps = 0;
                for (int f = 0; f < 180; f++)
                {
                    float t = (f + 1) / 60f;
                    b.Pose(quaternion.identity, new float3(0.05f * math.sin(4f * t), f < 90 ? 0f : 3f, 0f));
                    var sph = new NativeArray<float4>(ChainSolver.SimulatedCount(a.S) + ChainSolver.SimulatedCount(b.S), Allocator.TempJob);
                    int ns = ChainSolver.GarmentSpheres(a.S, a.Prm, 8, sph, 0);
                    ns += ChainSolver.GarmentSpheres(b.S, b.Prm, 8, sph, ns);
                    g.Update(0.05f, sph.GetSubArray(0, ns));
                    sph.Dispose();
                    a.Frame(8); b.Frame(8);
                    int len = g.ActiveTriangles;
                    listMax = math.max(listMax, len); listMin = math.min(listMin, len);
                    if (a.S.Ints[3] == 0) continue;
                    asleep++;
                    bool inContact = false;
                    for (int i = 0; i < a.S.Count; i++)
                    {
                        if ((a.S.ChainFlags[i] & ChainState.FlagContact) != 0) inContact = true;
                        for (int j = 0; j < a.S.GCandN[i]; j++) if (a.S.GCand[i * ChainState.MaxGarmentCandidates + j] >= len) bad++;
                    }
                    if (inContact) contactAsleep++;
                }
            }
            finally
            {
                UnityEngine.Application.logMessageReceivedThreaded -= OnLog;
                a.Dispose(); b.Dispose();
                gv.Dispose(); gi.Dispose(); gb.Dispose(); gw.Dispose(); sk.Dispose();
            }
            return (asleep, bad, exceptions, listMax, listMin, contactAsleep);
        }
        var p = Run(false); var c = Run(true);
        string T((int asleep, int bad, int exceptions, int listMax, int listMin, int contactAsleep) r) =>
            $"A asleep {r.asleep} of 180 frames ({r.contactAsleep} in contact), candidate indices outside the list {r.bad}, job exceptions {r.exceptions}; the list {r.listMin}-{r.listMax} triangles";
        Check("K8 an asleep chain's output: no garment candidate index outside the frame's active list and no job exception (control: the stale candidates of the defect show both)",
              p.bad == 0 && p.exceptions == 0 && p.contactAsleep > 0 && p.listMin < p.listMax && c.bad > 0 && c.exceptions > 0, $"product: {T(p)}; control: {T(c)}");
    });
}
