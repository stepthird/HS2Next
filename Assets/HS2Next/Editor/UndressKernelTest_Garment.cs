// UndressKernelTest on the targets: OM9 (with TearLimit 0 and no Detached flag every step is 7.2's: EK1's settle of BR-Chan's top
// gives the drape recorded before the first 7.3 kernel change, armed or not, and a drag of the settled top gives one drape with the
// report off and armed), OR5 (the report and the split choices of a pull repeat for worker counts 0, 1 and the default and both
// layouts, on a synthetic sheet and on BR-Chan's top) and OMX (the boundary loops and openings of the targets' garments, reports).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Collections;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

public static partial class UndressKernelTest
{
    const string TopRenderer = "o_top_h2main_2_t_a";
    const string BottomRenderer = "o_bot_h2mcon_a";
    const string HeroTopRenderer = "o_top_01_cm";

    /// <summary>7.1's EK1 drape of BR-Chan's top, recorded on 6cd0c5b7 (before the first 7.3 kernel change) by the row
    /// ClothKernelTest alone (run_tests -Only ClothKernelTest, 2026-11-11 02:27, 55 PASS / 0 FAIL) and DrapeKernelTest's DM1
    /// (02:28, 47 PASS / 0 FAIL); the same as 7.2's record.</summary>
    const string Ek1Drape = "e333aff7b5f35f32e28d0a0f281452d911dee2064b3e943e8fc5e469cfb2889c";
    /// <summary>7.2's DK1 drag (DrapeTest, the lead's -Quick 20261111-0118 on 5898be3e): checked by DrapeTest alone, printed here.</summary>
    const string Dk1Drape = "47ba309338c8166458bf6b5e858c8dd065be9af494579622bc4c2ab5ee8b4651";

    static void Headless_B_Garment()
    {
        if (!(Want("OM9") || Want("OR5") || Want("OMX"))) return;
        Env e = null;
        Garment top = null;
        BodyField field = null;
        ClothCollision col = null;
        var sw = Stopwatch.StartNew();
        try
        {
            e = Env.Get();
            string br = e.BrChan();
            var ctx = e.Ctx(br);
            Info($"BR-Chan built and posed Idle_00 ({sw.Elapsed.TotalSeconds:F1} s since the part began; {Load()})");
            var r = WornRenderer(ctx, 0, TopRenderer, out string why);
            if (!r) { current = "OM9"; Check("BR-Chan's top renderer", false, why); return; }
            top = GarmentOf(r);
            field = BakeBody(ctx, 0.05f, out string finfo);
            Info($"top {r.name}: {top.Mesh.Vertices.Length} render vertices, {top.Mesh.Indices.Length / 3} triangles; body field 0.05: {field.Dims.x}x{field.Dims.y}x{field.Dims.z}, {F(field.Ms, 1)} ms; {finfo}");
            col = new ClothCollision();
            col.AddField(field, float4x4.identity);
            var prm = ClothParams.Defaults;
            float3 fwd = math.normalize((float3)(Vector3)ctx.BodyBones["cf_J_Spine01"].forward);

            Group("OM9", "identity: with TearLimit 0 and no Detached flag every step is 7.2's (EK1's settle; a drag with the report off and armed)", () =>
            {
                var runs = new List<(string label, string sha, int steps, bool settled, int moved, int over, int detached)>();
                ClothSim kept = null;
                try
                {
                    foreach (int variant in new[] { 0, 1 })
                    {
                        var sim = NewSim(top, col, prm);
                        var p = prm;
                        string label = "7.1's values (TearLimit 0)";
                        if (variant == 1) { p.TearLimit = ClothTear.DefaultLimit; label = "the report armed at 3 (the report writes no particle)"; }
                        var s = new ClothSettle(sim, col, p, 600, ClothLayout.Auto);
                        s.Advance(0);
                        using (var d = Write(sim, top)) runs.Add((label, Sha(d.Position), s.Steps, s.Settled, Moved(d, top, 0.01f), sim.State.TearOver, sim.State.DetachedCount));
                        var last = runs[runs.Count - 1];
                        Info($"{label}: steps {last.steps}, settled {last.settled}, drape {last.sha.Substring(0, 16)}, over the limit at the last step {last.over}, detached {last.detached}");
                        if (variant == 0) kept = sim; else sim.Dispose();
                    }
                    Check("EK1's settle gives the drape recorded before the 7.3 kernel change (present: the drape differs from the undraped by > 0.01 on >= 100 vertices)",
                          runs[0].sha == Ek1Drape && runs[0].moved >= 100 && runs[0].detached == 0,
                          $"SHA-256 {runs[0].sha} (recorded {Ek1Drape.Substring(0, 16)}); vertices moved > 0.01: {runs[0].moved} of {top.Mesh.Vertices.Length}; steps {runs[0].steps}; detached {runs[0].detached}");
                    Check("the same drape with the report armed", runs[1].sha == Ek1Drape, $"{runs[1].sha.Substring(0, 16)}; over the limit at its last step {runs[1].over}");

                    // a drag of the settled top (the particle farthest in front, radius 0.4, strength 0.8, 1 unit forward over 8 points x 4 steps,
                    // the edit solve of a drag), then the relax: the report off, and armed at a limit nothing reaches
                    var dr = new List<(string label, string sha, int over)>();
                    using (var snap = new NativeArray<float3>(kept.State.X, Allocator.TempJob))
                    using (var snapV = new NativeArray<float3>(kept.State.V, Allocator.TempJob))
                    using (var snapF = new NativeArray<byte>(kept.State.Flags, Allocator.TempJob))
                    using (var snapS = new NativeArray<int>(kept.State.Sleep, Allocator.TempJob))
                    {
                        foreach (int variant in new[] { 0, 1 })
                        {
                            var s = kept.State;
                            NativeArray<float3>.Copy(snap, s.X); NativeArray<float3>.Copy(snap, s.P); NativeArray<float3>.Copy(snap, s.X0);
                            NativeArray<float3>.Copy(snapV, s.V); NativeArray<byte>.Copy(snapF, s.Flags); NativeArray<int>.Copy(snapS, s.Sleep);
                            var ep = DragParams();
                            ep.TearLimit = variant == 0 ? 0f : 1e6f;
                            ClothEditSolve.StartRests(kept.Graph, s, snap, 0f, ClothEditSolve.DefaultShrinkMoved);
                            int centre = FrontParticle(s, fwd);
                            float3 start = s.X[centre];
                            kept.Grabs.Add(1, s, centre, 0.4f, ClothEditSolve.GrabCompliance(0.8f));
                            int over = 0;
                            for (int k = 1; k <= 8; k++) { kept.Grabs.MoveTo(1, start + fwd * (k / 8f)); for (int j = 0; j < 4; j++) over += kept.Step(col, ep).Overstretched; }
                            kept.Grabs.Release(1, s);
                            ClothEditSolve.ContactPasses(kept, col, ep);
                            ClothEditSolve.Retake(kept.Graph, s, s.X);
                            var rp = ep; rp.OverrideFriction = false; rp.UseAttachTarget = true;
                            var relax = new ClothSettle(kept, col, rp, 120);
                            relax.Advance(0);
                            dr.Add((variant == 0 ? "report off" : "report armed at 1e6", Sha(s.X), over));
                            Info($"drag ({dr[dr.Count - 1].label}): the centre moved {G(math.distance(s.X[centre], start))}, relax {relax.Steps} steps, settled {relax.Settled}, particles {Sha(s.X).Substring(0, 16)}, reported {over}");
                        }
                    }
                    Check("a drag of the settled top gives the same particles with the report off and armed", dr.Count == 2 && dr[0].sha == dr[1].sha && dr[1].over == 0,
                          $"{dr[0].sha.Substring(0, 16)} vs {dr[1].sha.Substring(0, 16)}");
                    Info($"7.2's DK1 drag {Dk1Drape.Substring(0, 16)} is the runtime's (DrapeTest alone, OI2); 7.1's player drape f08dd104 is ClothCheck.player's (T)");
                    Measure($"OM9 settle of BR-Chan's top: {runs[0].steps} steps ({Load()})");
                }
                finally { kept?.Dispose(); }
            });

            Group("OR5", "the report and the split choices repeat for any worker count and both layouts", () =>
            {
                int workers = JobsUtility.JobWorkerCount;
                var cases = new[] { ("default workers, one job", workers, ClothLayout.Single), ("default workers, batches", workers, ClothLayout.Batches),
                                    ("0 workers, batches", 0, ClothLayout.Batches), ("1 worker, batches", 1, ClothLayout.Batches) };
                try
                {
                    // a synthetic sheet pulled hard at one corner
                    var sh = Sheet(31, 31, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
                    var synth = new List<(string label, string hex, int cand, int split, int skipped)>();
                    foreach (var (label, w, layout) in cases)
                    {
                        JobsUtility.JobWorkerCount = w;
                        using (var sim = SimOf(sh.v, sh.idx, 0.5f))
                        using (var c0 = new ClothCollision())
                            synth.Add(Pull(label, sim, c0, Nearest(sim.State.X, new float3(3f, 0f, 3f)), new float3(1f, 0.5f, 1f) * 0.6f, 0.4f, 1e-8f, layout, s0 => { for (int i = 0; i < s0.Count; i++) if (s0.X[i].x < 0.05f) s0.SetMaxDistance(i, 0f); }));
                    }
                    Check("a pulled sheet: one digest of every step's report and split choices (present: candidates >= 1)", synth.Select(x => x.hex).Distinct().Count() == 1 && synth[0].cand >= 1,
                          string.Join("; ", synth.Select(x => $"{x.label}: {x.hex.Substring(0, 16)} ({x.cand} candidates, {x.split} splits, {x.skipped} skipped)")));
                    // BR-Chan's top as built: the front particle pulled 2 units forward (S0-3's pull: 2 units reach a stretch of 24.7) at the default limit
                    var tops = new List<(string label, string hex, int cand, int split, int skipped)>();
                    foreach (var (label, w, layout) in cases)
                    {
                        JobsUtility.JobWorkerCount = w;
                        using (var sim = NewSim(top, col, prm))
                            tops.Add(Pull(label, sim, col, FrontParticle(sim.State, fwd), fwd * (2f / 8f), 0.4f, ClothEditSolve.GrabCompliance(0.8f), layout, null));
                    }
                    Check("BR-Chan's top pulled 2 units: one digest for every worker count and layout (present: candidates >= 1)", tops.Select(x => x.hex).Distinct().Count() == 1 && tops[0].cand >= 1,
                          string.Join("; ", tops.Select(x => $"{x.label}: {x.hex.Substring(0, 16)} ({x.cand} candidates, {x.split} splits, {x.skipped} skipped)")));
                }
                finally { JobsUtility.JobWorkerCount = workers; }
            });

            Group("OMX", "the boundary loops and openings of the targets' garments (reports)", () =>
            {
                var list = new List<(string who, SkinnedMeshRenderer r)> { ("BR-Chan", r) };
                var rb = WornRenderer(ctx, 1, BottomRenderer, out string whyB);
                if (rb) list.Add(("BR-Chan", rb)); else Info("BR-Chan's bottom: " + whyB);
                try
                {
                    string he = e.Hero();
                    var rh = WornRenderer(e.Ctx(he), 0, HeroTopRenderer, out string whyH);
                    if (rh) list.Add(("HERO107", rh)); else Info("HERO107's top: " + whyH);
                }
                catch (Exception ex) { Info("HERO107 not built: " + ex.Message); }
                foreach (var (who, rr) in list)
                    using (var gd = GarmentOf(rr))
                    using (var g = ClothGraph.Build(gd.Mesh, ClothBuildOptions.Defaults))
                    {
                        var t = Stopwatch.StartNew();
                        var res = ClothOpenings.Loops(g);
                        double ms = t.Elapsed.TotalMilliseconds;
                        var big = res.Loops.Where(l => l.Edges >= ClothOpenings.MinEdges).ToList();
                        Measure($"{who} {rr.name}: {g.ParticleCount} particles, islands {g.IslandCount} (largest {res.LargestIslandSize}; counted {Enumerable.Range(0, res.IslandSize.Length).Count(k => ClothOpenings.Counted(res, k))}), boundary edges {res.BoundaryEdges}, loops {res.Loops.Count} (>= 8 edges {big.Count}), open chains {res.OpenChains}, openings {ClothOpenings.Openings(res).Count}; {F(ms, 2)} ms");
                        foreach (var l in big.Where(l => ClothOpenings.Counted(res, l.Island) || l.Radius >= ClothOpenings.MinRadius))
                            Info($"  loop from {l.Particles[0]}: {l.Edges} edges, island {l.Island} ({res.IslandSize[l.Island]} particles, counted {ClothOpenings.Counted(res, l.Island)}), centre y {G(l.Centre.y)}, radius {G(l.Radius)}, extent along y {G(ClothOpenings.Extent(l, g.Reference, new float3(0f, 1f, 0f)))}, opening {ClothOpenings.IsOpening(res, l)}");
                    }
                // the report's and the split choice's cost on BR-Chan's top as built (every edge at the default limit)
                using (var sim = NewSim(top, col, prm))
                using (var into = new NativeList<ClothTearCandidate>(8, Allocator.TempJob))
                {
                    var p = prm; p.TearLimit = ClothTear.DefaultLimit;
                    var t = Stopwatch.StartNew();
                    for (int k = 0; k < 20; k++) ClothTear.Overstretched(sim.Graph, sim.State, p, into);
                    double repMs = t.Elapsed.TotalMilliseconds / 20;
                    t.Restart();
                    var fans = ClothFans.Of(sim.Graph.Triangles, sim.Graph.ParticleCount);
                    double fanMs = t.Elapsed.TotalMilliseconds;
                    var pos = new List<int>();
                    t.Restart();
                    int n = math.min(1000, sim.Graph.Edges.Length);
                    for (int k = 0; k < n; k++) ClothTear.Choose(sim.State.X, sim.Graph.Triangles, fans, sim.Graph.Edges[k], pos);
                    double chooseUs = t.Elapsed.TotalMilliseconds * 1000.0 / n;
                    Measure($"BR-Chan's top ({sim.Graph.Edges.Length} edges): the report {F(repMs, 3)} ms; the fan index {F(fanMs, 2)} ms; a split choice {F(chooseUs, 1)} us ({Load()})");
                }
            });
        }
        finally
        {
            col?.Dispose();
            field?.Dispose();
            top?.Dispose();
        }
    }

    /// <summary>The free particle farthest along <paramref name="fwd"/>.</summary>
    static int FrontParticle(ClothState s, float3 fwd)
    {
        int centre = 0;
        float best = float.MinValue;
        for (int i = 0; i < s.Count; i++) { float z = math.dot(s.X[i], fwd); if (z > best && (s.Flags[i] & ClothFlags.Pinned) == 0) { best = z; centre = i; } }
        return centre;
    }

    /// <summary>
    /// A pull in the edit solve of a drag at the default tear limit: particle <paramref name="centre"/> grabbed (radius, compliance) and
    /// moved by <paramref name="perPoint"/> at each of 8 points, 4 steps each, in <paramref name="layout"/>. Every step's report
    /// (over, then each taken candidate's edge and ratio bits) and the split choice of each taken candidate on the graph's kept
    /// triangles (vertex, other, fan, positive, the positive triangles) go into one digest. Nothing is split: the choices are read
    /// on the unsplit graph.
    /// </summary>
    static (string label, string hex, int cand, int split, int skipped) Pull(string label, ClothSim sim, ClothCollision c, int centre, float3 perPoint, float radius, float compliance,
                                                                          ClothLayout layout, Action<ClothState> setup)
    {
        var s = sim.State;
        setup?.Invoke(s);
        var p = DragParams();
        p.TearLimit = ClothTear.DefaultLimit;
        using (var start = new NativeArray<float3>(s.X, Allocator.TempJob)) ClothEditSolve.StartRests(sim.Graph, s, start, 0f, ClothEditSolve.DefaultShrinkMoved);
        var fans = ClothFans.Of(sim.Graph.Triangles, sim.Graph.ParticleCount);
        float3 at = s.X[centre];
        sim.Grabs.Add(1, s, centre, radius, compliance);
        var dg = new Digest();
        var pos = new List<int>();
        int cand = 0, split = 0, skipped = 0;
        for (int k = 1; k <= 8; k++)
        {
            sim.Grabs.MoveTo(1, at + perPoint * k);
            for (int j = 0; j < 4; j++)
            {
                var st = sim.Step(c, p, layout);
                dg.Add(st.Overstretched);
                for (int q = 0; q < s.TearReport.Length; q++)
                {
                    var cd = s.TearReport[q];
                    cand++;
                    dg.Add(cd.Edge); dg.Add(cd.Ratio);
                    var ch = ClothTear.Choose(sim.Graph, s, fans, cd, pos);
                    if (ch.Skipped) skipped++; else split++;
                    dg.Add(ch.Vertex); dg.Add(ch.Other); dg.Add(ch.Fan); dg.Add(ch.Positive);
                    foreach (int t in pos) dg.Add(t);
                }
            }
        }
        dg.Add(s.X[centre]);
        return (label, dg.Hex, cand, split, skipped);
    }
}
