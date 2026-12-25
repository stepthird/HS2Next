// DrapeKernelTest, the edit solve on synthetic fixtures: DM2 (lifted max distance), DM3 (no gravity, damping 20: a released
// drag stays), DM4 (the compression allowance against a double hand computation), DM5 (the edit targets: source lengths, the
// shrink of moved edges, source dihedrals), DM6 (frozen particles).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Collections;
using Unity.Mathematics;

public static partial class DrapeKernelTest
{
    static void Headless_A_Solve()
    {
        Group("DM2", "lifted max distance: a strip grabbed 3 units away", DM2);
        Group("DM3", "gravity 0 and damping 20: a sheet dragged 1 unit and released stays", DM3);
        Group("DM4", "compression: a compressed edge corrects (1 - allowance) of its error per projection", DM4);
        Group("DM5", "edit targets: source lengths, the shrink of moved edges, source dihedrals", DM5);
        Group("DM6", "frozen: a frozen particle holds bit for bit while its neighbours are dragged, and never sleeps", DM6);
    }

    /// <summary>Drags grab 1 of a sim from <paramref name="start"/> to <paramref name="goal"/> over <paramref name="steps"/>
    /// steps, then holds it <paramref name="hold"/> steps.</summary>
    static void DragTo(ClothSim sim, ClothCollision col, in ClothParams prm, float3 start, float3 goal, int steps, int hold, Action<int> after = null)
    {
        for (int k = 1; k <= steps; k++)
        {
            sim.Grabs.MoveTo(1, start + (goal - start) * (k / (float)steps));
            sim.Step(col, prm, ClothLayout.Single);
            after?.Invoke(k);
        }
        for (int k = 0; k < hold; k++)
        {
            sim.Grabs.Hold();
            sim.Step(col, prm, ClothLayout.Single);
            after?.Invoke(steps + k + 1);
        }
    }

    // ------------------------------------------------------------ DM2

    static void DM2()
    {
        const int nx = 21, nz = 3;
        var (v, idx) = Sheet(nx, nz, 0.05f, new float3(-0.5f, 0f, -0.05f), new float3(1, 0, 0), new float3(0, 0, 1));
        const float maxDistance = 0.5f;
        var res = new Dictionary<bool, (float moved, float target, int taken)>();
        foreach (bool lifted in new[] { true, false })
        {
            using (var col = new ClothCollision())
            using (var sim = SimOf(v, idx, maxDistance))
            {
                TargetsHere(sim);
                var prm = EditParams(lifted);
                int centre = sim.Graph.RenderToParticle[1 * nx + nx / 2];
                float3 start = sim.State.X[centre];
                int taken = sim.Grabs.Add(1, sim.State, centre, 0.2f);
                float3 goal = start + new float3(0f, 3f, 0f);
                DragTo(sim, col, prm, start, goal, 60, 120);
                float moved = math.distance(sim.State.X[centre], start);
                res[lifted] = (moved, math.distance(goal, start), taken);
                Info($"{(lifted ? "lifted" : "not lifted")}: grabbed {taken} of {sim.State.Count}; the centre moved {G(moved)} (target {G(math.distance(goal, start))} away, max distance {maxDistance})");
            }
        }
        Check("lifted: the centre moves >= 2.9 (present: the target is 3 units away)", res[true].moved >= 2.9f && res[true].target >= 2.999f,
              $"moved {G(res[true].moved)}; target {G(res[true].target)} away; grabbed {res[true].taken}");
        Check("not lifted: the centre stays within maxDistance + 1e-4", res[false].moved <= maxDistance + 1e-4f, $"moved {G(res[false].moved)} (max distance {maxDistance})");
    }

    // ------------------------------------------------------------ DM3

    static void DM3()
    {
        const int n = 11;
        var (v, idx) = Sheet(n, n, 0.05f, new float3(-0.25f, 0f, -0.25f), new float3(1, 0, 0), new float3(0, 0, 1));
        float dragMoved = 0f, editMove = float.NaN, gravityMove = float.NaN;
        int editAsleep = 0, taken = 0;
        foreach (bool gravity in new[] { false, true })
        {
            using (var col = new ClothCollision())
            using (var sim = SimOf(v, idx, 100f))
            {
                TargetsHere(sim);
                var prm = EditParams(true);
                if (gravity) { prm.GravityScale = 1f; prm.Damping = ClothParams.Defaults.Damping; }
                int centre = sim.Graph.RenderToParticle[(n / 2) * n + n / 2];
                float3 start = sim.State.X[centre];
                // the drag and its hold run without gravity in both cases; the control releases into 7.1's gravity
                var drag = EditParams(true);
                taken = sim.Grabs.Add(1, sim.State, centre, 0.4f);
                DragTo(sim, col, drag, start, start + new float3(0f, 1f, 0f), 60, 120);
                if (!gravity) dragMoved = math.distance(sim.State.X[centre], start);
                sim.Grabs.Release(1, sim.State);
                var before = sim.State.X.ToArray();
                float max = 0f;
                for (int k = 0; k < 60; k++)
                {
                    sim.Step(col, prm, ClothLayout.Single);
                    for (int i = 0; i < sim.State.Count; i++) max = math.max(max, math.distance(sim.State.X[i], before[i]));
                }
                if (gravity) gravityMove = max;
                else { editMove = max; editAsleep = sim.State.AsleepCount; }
                Info($"{(gravity ? "control, released into gravity 1 and damping 2" : "the edit solve (gravity 0, damping 20)")}: grabbed {taken} of {sim.State.Count}; after the release the largest move over 60 steps {G(max)}; asleep {sim.State.AsleepCount}");
            }
        }
        Check("released, no particle moves more than 1e-5 over 60 steps (present: the drag moved > 0.9)", editMove <= 1e-5f && dragMoved > 0.9f,
              $"largest move {G(editMove)}; the drag moved the centre {G(dragMoved)}; asleep at the end {editAsleep}");
        Check("control: released into gravity the sheet falls (> 0.1 over 60 steps)", gravityMove > 0.1f, $"largest move {G(gravityMove)}");
    }

    // ------------------------------------------------------------ DM4

    /// <summary>One substep of a free two-particle chain (one stretch edge; no gravity, no damping) from x0 and x1, with the edit
    /// target 0.5 (the graph's rest is 1) or the graph's rest; the positions after it.</summary>
    static (float3 x0, float3 x1, float3 y0, float3 y1, double rest) Dm4Step(float allowance, bool useTarget)
    {
        var parent = new NativeArray<int>(new[] { -1, 0 }, Allocator.TempJob);
        var pos = new NativeArray<float3>(new[] { new float3(0f, 0f, 0f), new float3(1f, 0f, 0f) }, Allocator.TempJob);
        ClothSim sim;
        try { sim = new ClothSim(ClothGraph.BuildChain(parent, pos)); }
        finally { parent.Dispose(); pos.Dispose(); }
        using (sim)
        using (var col = new ClothCollision())
        {
            sim.State.SetMaxDistance(100f);
            sim.State.X[0] = new float3(0.1f, 0.2f, 0.3f);
            sim.State.X[1] = sim.State.X[0] + math.normalize(new float3(0.6f, 0.0f, 0.8f)) * 0.4f;
            AnchorsHere(sim);
            sim.State.EnsureEdit(sim.Graph);
            sim.State.EdgeTarget[0] = 0.5f;
            var prm = ClothParams.Defaults;
            prm.Substeps = 1; prm.GravityScale = 0f; prm.Damping = 0f; prm.SelfCollision = false;
            prm.Compression = allowance; prm.UseEdgeTarget = useTarget;
            float3 x0 = sim.State.X[0], x1 = sim.State.X[1];
            double rest = useTarget ? 0.5 : sim.Graph.EdgeRest[0];
            sim.Step(col, prm, ClothLayout.Single);
            return (x0, x1, sim.State.X[0], sim.State.X[1], rest);
        }
    }

    /// <summary>The positions after the projection by hand, in double from the float inputs: Δλ = -C / (w0 + w1), Δx0 = w0 Δλ n,
    /// Δx1 = -w1 Δλ n, times (1 - allowance) when C &lt; 0.</summary>
    static (double3 y0, double3 y1) Dm4Hand(float3 x0, float3 x1, double rest, float allowance)
    {
        double3 a = D(x0), b = D(x1);
        double len = math.length(a - b);
        double3 nrm = (a - b) / len;
        double c = len - rest;
        double dl = -c / 2.0;
        double k = c < 0 ? 1.0 - allowance : 1.0;
        return (a + k * dl * nrm, b - k * dl * nrm);
    }

    /// <summary>One float ulp at the magnitude of v.</summary>
    static double Ulp(double v)
    {
        float f = (float)Math.Abs(v);
        if (!(f > 0f)) f = float.Epsilon;
        return math.asfloat(math.asint(f) + 1) - f;
    }

    /// <summary>The largest |kernel - hand| over the coordinates of both particles, in float ulps at each coordinate's magnitude.</summary>
    static double UlpsOff(float3 y0, float3 y1, double3 h0, double3 h1)
    {
        double worst = 0;
        for (int i = 0; i < 3; i++)
        {
            worst = Math.Max(worst, Math.Abs(y0[i] - h0[i]) / Ulp(h0[i]));
            worst = Math.Max(worst, Math.Abs(y1[i] - h1[i]) / Ulp(h1[i]));
        }
        return worst;
    }

    static void DM4()
    {
        // a two-particle chain (one stretch edge), both free; the edit target 0.5 (the graph's rest is 1), the particles 0.4 apart
        // (0.8 of the target); one substep, no gravity, no damping. The kernel's positions against the double hand computation of
        // the positions from the same float inputs, each coordinate within 4 float ulps (the lead's method after the first result).
        const double maxUlps = 4.0;
        foreach (float allowance in new[] { 0.9f, 0f })
        {
            var r = Dm4Step(allowance, true);
            var (h0, h1) = Dm4Hand(r.x0, r.x1, r.rest, allowance);
            double len = math.length(D(r.x0) - D(r.x1));
            double lenAfter = math.length(D(r.y0) - D(r.y1));
            double share = (lenAfter - len) / (r.rest - len);
            double ulps = UlpsOff(r.y0, r.y1, h0, h1);
            Info($"allowance {allowance}, the edit target 0.5: length {G(len)} -> {G(lenAfter)} (rest {G(r.rest)}); the share of the error corrected {G(share)}; {G(ulps)} ulps from the hand computation");
            if (allowance > 0f)
                Check("allowance 0.9: the edge at 0.8 of its rest corrects 0.1 of its error (each coordinate within 4 float ulps of the double hand computation; present: the error > 0.1)",
                      ulps <= maxUlps && Math.Abs(len - r.rest) > 0.1 * r.rest && Math.Abs(len / r.rest - 0.8) < 1e-6,
                      $"{G(ulps)} ulps; share {G(share)}; error {G(r.rest - len)} of rest {G(r.rest)}");
            else
                Check("allowance 0 corrects as 7.1 (the whole error at compliance 0; each coordinate within 4 float ulps)", ulps <= maxUlps, $"{G(ulps)} ulps; share {G(share)}");
        }
        // the positive control: the kernel with allowance 0.8 against the 0.9 hand computation must miss by more than the bar
        {
            var r = Dm4Step(0.8f, true);
            var (h0, h1) = Dm4Hand(r.x0, r.x1, r.rest, 0.9f);
            double ulps = UlpsOff(r.y0, r.y1, h0, h1);
            double share = (math.length(D(r.y0) - D(r.y1)) - math.length(D(r.x0) - D(r.x1))) / (r.rest - math.length(D(r.x0) - D(r.x1)));
            Check("control: allowance 0.8 fails the 0.9 comparison (the bar sees a 0.1 change of share)", ulps > maxUlps, $"misses by {G(ulps)} ulps; its share {G(share)}");
        }
        // without the edit target the graph's rest (1) is used
        {
            var r = Dm4Step(0.9f, false);
            var (h0, h1) = Dm4Hand(r.x0, r.x1, r.rest, 0.9f);
            double rel = Math.Max(Rel(r.y0 - r.x0, h0 - D(r.x0)), Rel(r.y1 - r.x1, h1 - D(r.x1)));
            Check("without the edit target the graph's rest is used (<= 1e-6 relative)", rel <= 1e-6, $"rest {G(r.rest)}; relative {E(rel)}");
        }
    }

    static double Rel(float3 got, double3 want)
    {
        double l = math.length(want);
        return l > 0 ? math.length(D(got) - want) / l : math.length(D(got));
    }

    // ------------------------------------------------------------ DM5

    /// <summary>A closed fan of five triangles around a centre (6 vertices, 10 edges, 5 interior), radius r, in the xz plane at c.</summary>
    static void Fan(List<float3> v, List<int> idx, float3 c, float r)
    {
        int b = v.Count;
        v.Add(c);
        for (int k = 0; k < 5; k++)
        {
            float a = 2f * math.PI * k / 5f;
            v.Add(c + new float3(math.cos(a), 0.01f * (k & 1), math.sin(a)) * r);
        }
        for (int k = 0; k < 5; k++) idx.AddRange(new[] { b, b + 1 + (k + 1) % 5, b + 1 + k });
    }

    static void DM5()
    {
        var v = new List<float3>();
        var idx = new List<int>();
        Fan(v, idx, new float3(0f, 0f, 0f), 0.1f);
        Fan(v, idx, new float3(1f, 0f, 0f), 0.1f);
        using (var g = BuildGraph(v, idx, ClothBuildOptions.Defaults))
        {
            int np = g.ParticleCount;
            var source = new NativeArray<float3>(g.Reference, Allocator.TempJob);
            var now = new NativeArray<float3>(g.Reference, Allocator.TempJob);
            var et = new NativeArray<float>(g.Edges.Length, Allocator.TempJob);
            var bt = new NativeArray<float>(g.Bends.Length, Allocator.TempJob);
            try
            {
                // fan A (render vertices 0-5): every particle moved 0.03 (>= 0.02); fan B (6-11): only its centre moved 0.05
                var movedA = new HashSet<int>();
                for (int r = 0; r < 6; r++) { int p = g.RenderToParticle[r]; now[p] += new float3(0f, 0.03f, 0f); movedA.Add(p); }
                now[g.RenderToParticle[6]] += new float3(0f, 0.05f, 0f);
                int shrunk = ClothEditSolve.Targets(g, source, now, 0.04f, true, 0.02f, et, bt);
                int movedEdges = 0, okMoved = 0, okKept = 0;
                double worst = 0;
                for (int e = 0; e < g.Edges.Length; e++)
                {
                    int2 ed = g.Edges[e];
                    double l = math.length(D(source[ed.x]) - D(source[ed.y]));
                    bool moved = movedA.Contains(ed.x) && movedA.Contains(ed.y);
                    double want = moved ? l * 0.96 : l;
                    double rel = Math.Abs(et[e] - want) / want;
                    worst = Math.Max(worst, rel);
                    if (moved) { movedEdges++; if (rel <= 1e-6) okMoved++; }
                    else if (rel <= 1e-6) okKept++;
                }
                Check("moved edges (both ends >= 0.02) target L_src x 0.96, the others L_src (present: moved edges 10)",
                      movedEdges == 10 && okMoved == 10 && okKept == g.Edges.Length - 10 && shrunk == 10 && g.Edges.Length == 20,
                      $"edges {g.Edges.Length}; moved {movedEdges} (shrunk by the job {shrunk}); within 1e-6 relative: moved {okMoved}, others {okKept}; worst {E(worst)}");
                int all = ClothEditSolve.Targets(g, source, now, 0.04f, false, 0.02f, et, bt);
                int okAll = 0;
                for (int e = 0; e < g.Edges.Length; e++)
                {
                    int2 ed = g.Edges[e];
                    double l = math.length(D(source[ed.x]) - D(source[ed.y]));
                    if (Math.Abs(et[e] - l * 0.96) / (l * 0.96) <= 1e-6) okAll++;
                }
                Check("with shrinkMovedOnly false all 20 edges target L_src x 0.96", all == 20 && okAll == 20, $"shrunk {all}; within 1e-6 {okAll}");
                int sameBend = 0;
                for (int b = 0; b < g.Bends.Length; b++) if (math.asint(bt[b]) == math.asint(g.BendRest[b])) sameBend++;
                Check("the bending targets are the source's dihedral angles (bit-equal to a graph whose reference is the source)", sameBend == g.Bends.Length && g.Bends.Length == 10,
                      $"interior edges {g.Bends.Length}; equal {sameBend}");
            }
            finally { source.Dispose(); now.Dispose(); et.Dispose(); bt.Dispose(); }
        }
    }

    // ------------------------------------------------------------ DM6

    static void DM6()
    {
        const int n = 11;
        var (v, idx) = Sheet(n, n, 0.05f, new float3(-0.25f, 0f, -0.25f), new float3(1, 0, 0), new float3(0, 0, 1));
        using (var col = new ClothCollision())
        using (var sim = SimOf(v, idx, 100f))
        {
            TargetsHere(sim);
            var prm = EditParams(true);
            var s = sim.State;
            int centre = sim.Graph.RenderToParticle[(n / 2) * n + n / 2];
            int frozen = sim.Graph.RenderToParticle[(n / 2) * n + n / 2 + 1];
            float3 at = s.X[frozen];
            bool froze = s.Freeze(frozen);
            // the grab's rule: within the radius (the centre always), a weight above 0, not kinematic, not frozen
            const float radius = 0.21f;
            int expected = 0;
            for (int i = 0; i < s.Count; i++)
            {
                if (i == frozen) continue;
                float dd = math.distance(s.X[i], s.X[centre]);
                if (i != centre && dd >= radius) continue;
                float tt = math.saturate(dd / radius);
                if (i == centre || 1f - tt * tt * (3f - 2f * tt) > 0f) expected++;
            }
            int taken = sim.Grabs.Add(1, s, centre, radius);
            bool frozenGrabbed = (s.Flags[frozen] & ClothFlags.Grabbed) != 0;
            var ring = new List<int>();
            for (int k = sim.Graph.RingStart[frozen]; k < sim.Graph.RingStart[frozen + 1]; k++) ring.Add(sim.Graph.Ring[k]);
            var ringStart = ring.Select(i => s.X[i]).ToArray();
            bool held = true, neverAsleep = true, still = true;
            int badStep = -1;
            void Watch(int step)
            {
                bool h = BitEqual(s.X[frozen], at) && BitEqual(s.Hold[frozen], at);
                bool a = (s.Flags[frozen] & ClothFlags.Asleep) == 0 && (s.Flags[frozen] & ClothFlags.Frozen) != 0;
                bool st = BitEqual(s.V[frozen], float3.zero);
                if ((!h || !a || !st) && badStep < 0) badStep = step;
                held &= h; neverAsleep &= a; still &= st;
            }
            float3 start = s.X[centre];
            DragTo(sim, col, prm, start, start + new float3(0f, 0.5f, 0f), 60, 60, Watch);
            float ringMoved = ring.Select((i, k) => math.distance(s.X[i], ringStart[k])).Min();
            Check("frozen and not taken by the grab (grabbed = every particle in the radius but the frozen one)", froze && !frozenGrabbed && taken == expected,
                  $"froze {froze}; grabbed {taken} (expected {expected}); the frozen particle grabbed {frozenGrabbed}");
            Check("over 120 drag steps the frozen particle stays at its hold bit for bit, never asleep, no velocity (present: its neighbours move > 0.1)",
                  held && neverAsleep && still && ringMoved > 0.1f,
                  $"held {held}, never asleep {neverAsleep}, velocity 0 {still}{(badStep >= 0 ? ", first bad step " + badStep : "")}; the least moved of its {ring.Count} neighbours {G(ringMoved)}");
            // released: the instance relaxes and falls asleep around it
            sim.Grabs.Release(1, s);
            var settle = new ClothSettle(sim, col, prm, 600, ClothLayout.Single);
            int steps = 0;
            while (!settle.Ended) { settle.Step(); steps++; Watch(120 + steps); }
            int asleepOthers = 0;
            for (int i = 0; i < s.Count; i++) if (i != frozen && (s.Flags[i] & ClothFlags.Asleep) != 0) asleepOthers++;
            Check("after the release the relax ends with the frozen particle at its hold bit for bit and never asleep", held && neverAsleep && still,
                  $"relax {settle.Steps} steps, settled {settle.Settled}; others asleep {asleepOthers} of {s.Count - 1}; frozen {s.FrozenCount}");
        }
    }
}
