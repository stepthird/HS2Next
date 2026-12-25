// DrapeKernelTest, the kernel parts of Rule P2b (the edit solve as ruled after the runtime's probes): DM15 (quasi-static), DM16 (the
// release's contacts-only passes), DM17 (the plastic re-take of the stretch, bending and island-attach rests), DM18 (the friction
// override); DM19 (P2c: the release's contact references re-taken; added by R under the kernel rules). Synthetic fixtures, kept away from the
// coordinate 0 where a check compares positions bit for bit. DM20 (the 7.2 trial, the lead's ruling): a seam of kind ClothSeams.KindStepEnd (a fastened
// button) tests its break on the step's end positions, so a transient inside a substep does not break it; the same button of kind 1 breaks.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

public static partial class DrapeKernelTest
{
    static void Headless_E_RuleP2b()
    {
        Group("DM15", "quasi-static: velocities 0 after every substep; a released sheet with every constraint satisfied moves 0", DM15);
        Group("DM16", "the release's contacts-only passes: 50 particles inside a box field end outside within 8 passes; a contest reports its remainder", DM16);
        Group("DM17", "the plastic re-take: every stretch, bending and attach constraint satisfied; 10 quasi-static steps move nothing", DM17);
        Group("DM18", "the friction override changes the friction projection and nothing else", DM18);
        Group("DM19", "P2c: a particle left inside after the passes takes its field distance (floored at -0.3) as its contact reference; 10 quasi-static steps then move 0", DM19);
        Group("DM20", "a fastened button (kind 2) tests its break at the step's end: it survives a soft grab's transient inside the substeps that breaks the same button of kind 1", DM20);
    }

    /// <summary>The edit solve's values of Rule P2b for these fixtures: gravity 0, quasi-static, max distance lifted, compression 0.9,
    /// the state's stretch, bending and attach targets.</summary>
    static ClothParams P2bParams(bool quasi)
    {
        var p = ClothEditSolve.Params(ClothParams.Defaults, ClothEditSolve.DefaultCompression, true);
        p.QuasiStatic = quasi;
        p.UseAttachTarget = true;
        return p;
    }

    static float MaxMove(NativeArray<float3> x, float3[] before)
    {
        float m = 0f;
        for (int i = 0; i < x.Length; i++) m = math.max(m, math.distance(x[i], before[i]));
        return m;
    }

    // ------------------------------------------------------------ DM15

    static void DM15()
    {
        const int n = 11;
        var (v, idx) = Sheet(n, n, 0.05f, new float3(0.75f, 1f, 0.75f), new float3(1, 0, 0), new float3(0, 0, 1));
        // (a) a drag, one substep a step so every substep is seen; with and without the flag
        var maxV = new Dictionary<bool, float>();
        int nonZeroAfter = 0, stepsSeen = 0;
        foreach (bool quasi in new[] { true, false })
        {
            using (var col = new ClothCollision())
            using (var sim = SimOf(v, idx, 100f))
            {
                ClothEditSolve.Retake(sim.Graph, sim.State, sim.State.X);
                var prm = P2bParams(quasi);
                prm.Substeps = 1;
                int centre = sim.Graph.RenderToParticle[(n / 2) * n + n / 2];
                float3 start = sim.State.X[centre];
                sim.Grabs.Add(1, sim.State, centre, 0.2f);
                float m = 0f;
                for (int k = 1; k <= 30; k++)
                {
                    sim.Grabs.MoveTo(1, start + new float3(0f, 0.5f, 0f) * (k / 30f));
                    sim.Step(col, prm, ClothLayout.Single);
                    for (int i = 0; i < sim.State.Count; i++)
                    {
                        float3 vi = sim.State.V[i];
                        m = math.max(m, math.length(vi));
                        if (quasi && !BitEqual(vi, float3.zero)) nonZeroAfter++;
                    }
                    if (quasi) stepsSeen++;
                }
                maxV[quasi] = m;
                Info($"{(quasi ? "quasi-static" : "control without the flag")}: a drag of 0.5 over 30 one-substep steps; the largest speed after a substep {G(m)}; the centre moved {G(math.distance(sim.State.X[centre], start))}");
            }
        }
        Check("quasi-static: every particle's velocity is 0 after every substep of a drag (present: without the flag the speeds are > 0)",
              nonZeroAfter == 0 && stepsSeen == 30 && maxV[false] > 0f, $"non-zero after a substep {nonZeroAfter} over {stepsSeen} substeps of {v.Count} particles; the control's largest speed {G(maxV[false])}");
        // (b) a sheet at rest with every constraint satisfied (rests re-taken from it), released with a velocity on every particle
        var moved = new Dictionary<bool, float>();
        foreach (bool quasi in new[] { true, false })
        {
            using (var col = new ClothCollision())
            using (var sim = SimOf(v, idx, 100f))
            {
                ClothEditSolve.Retake(sim.Graph, sim.State, sim.State.X);
                for (int i = 0; i < sim.State.Count; i++) sim.State.V[i] = new float3(0.3f, 0f, 0.1f);
                var before = sim.State.X.ToArray();
                var prm = P2bParams(quasi);
                for (int k = 0; k < 10; k++) sim.Step(col, prm, ClothLayout.Single);
                moved[quasi] = MaxMove(sim.State.X, before);
            }
        }
        Check("released with a velocity, a quasi-static sheet with every constraint satisfied moves 0 over 10 steps (present: without the flag it moves > 1e-3)",
              moved[true] == 0f && moved[false] > 1e-3f, $"quasi-static {G(moved[true])}; the control {G(moved[false])}");
    }

    // ------------------------------------------------------------ DM16

    static void DM16()
    {
        // (a) 50 particles 0.1 inside a box's +z face; anchors outside (the relative contact's distance is the full one)
        var box = BoxMesh(float3.zero, new float3(1f, 1f, 1f), 8);
        using (var field = FieldOf(box, 0.05f))
        using (var col = new ClothCollision())
        {
            col.AddField(field, float4x4.identity);
            var (v, idx) = Sheet(10, 5, 0.05f, new float3(-0.45f, -0.2f, 0.9f), new float3(1, 0, 0), new float3(0, 1, 0));
            using (var sim = SimOf(v, idx, 100f))
            {
                var prm = ClothParams.Defaults;
                for (int i = 0; i < sim.State.Count; i++) { sim.State.Anchor[i] = sim.State.X[i] + new float3(0f, 0f, 0.6f); sim.State.AnchorOut[i] = sim.State.Anchor[i]; }
                ClothSolver.ContactTargets(sim.State, col, prm);
                float full = prm.SkinOffset + prm.ContactOffset;
                var before = sim.State.X.ToArray();
                var r = ClothEditSolve.ContactPasses(sim, col, prm);
                int outside = 0;
                float worst = float.MaxValue;
                for (int i = 0; i < sim.State.Count; i++) { float d = FieldAt(field, sim.State.X[i]); worst = math.min(worst, d); if (d >= full - 1e-5f) outside++; }
                Check("50 particles inside a box field end at their contact distance within 8 passes (present: 50 inside at the start)",
                      r.Before == 50 && r.After == 0 && r.Passes >= 1 && r.Passes <= 8 && outside == 50,
                      $"inside before {r.Before}, passes {r.Passes}, inside after {r.After}; at the contact distance by the field {outside} of {sim.State.Count} (the least {G(worst)}, contact {G(full)}); moved at most {G(MaxMove(sim.State.X, before))}");
            }
        }
        // (b) a contest: a gap of 0.02 between two body fields, narrower than two contact distances; every pass pushes each
        // particle out of one field into the other
        var boxA = BoxMesh(new float3(-0.5f, 0f, 0f), new float3(0.5f, 1f, 1f), 8);
        var boxB = BoxMesh(new float3(0.52f, 0f, 0f), new float3(0.5f, 1f, 1f), 8);
        using (var fa = FieldOf(boxA, 0.05f))
        using (var fb = FieldOf(boxB, 0.05f))
        using (var col = new ClothCollision())
        {
            col.AddField(fa, float4x4.identity);
            col.AddField(fb, float4x4.identity);
            var (v, idx) = Sheet(5, 4, 0.05f, new float3(0.01f, -0.1f, -0.1f), new float3(0, 1, 0), new float3(0, 0, 1));
            using (var sim = SimOf(v, idx, 100f))
            {
                var prm = ClothParams.Defaults;
                for (int i = 0; i < sim.State.Count; i++) { sim.State.Anchor[i] = sim.State.X[i] + new float3(0f, 3f, 0f); sim.State.AnchorOut[i] = sim.State.Anchor[i]; }
                ClothSolver.ContactTargets(sim.State, col, prm);
                var r = ClothEditSolve.ContactPasses(sim, col, prm);
                Check("a contest that cannot converge runs all 8 passes and reports its remainder", r.Passes == 8 && r.After > 0 && r.Before == sim.State.Count,
                      $"particles {sim.State.Count}; inside before {r.Before}, passes {r.Passes}, still inside {r.After}");
            }
        }
    }

    // ------------------------------------------------------------ DM17

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct RestErrorJob : IJob
    {
        [ReadOnly] public NativeArray<float3> X;
        [ReadOnly] public NativeArray<int2> Edges, Attach;
        [ReadOnly] public NativeArray<int4> Bends;
        [ReadOnly] public NativeArray<float> EdgeRest, BendRest, AttachRest;
        public NativeArray<float> EdgeErr, BendErr, AttachErr;
        public void Execute()
        {
            for (int e = 0; e < Edges.Length; e++) EdgeErr[e] = math.length(X[Edges[e].x] - X[Edges[e].y]) - EdgeRest[e];
            for (int b = 0; b < Bends.Length; b++)
            {
                int4 q = Bends[b];
                BendErr[b] = (ClothMath.DihedralAngle(X[q.x], X[q.y], X[q.z], X[q.w], out float a) ? a : math.PI) - BendRest[b];
            }
            for (int k = 0; k < Attach.Length; k++) AttachErr[k] = math.length(X[Attach[k].x] - X[Attach[k].y]) - AttachRest[k];
        }
    }

    static void DM17()
    {
        // two sheets 0.01 apart (an island attached to the larger one), stretched 1.3 x along x and bent
        var (va, ia) = Sheet(8, 8, 0.05f, new float3(1f, 1f, 1f), new float3(1, 0, 0), new float3(0, 0, 1));
        var (vb, ib) = Sheet(4, 4, 0.05f, new float3(1.36f, 1f, 1.1f), new float3(1, 0, 0), new float3(0, 0, 1));
        var v = va.Concat(vb).ToList();
        var idx = ia.Concat(ib.Select(i => i + va.Count)).ToList();
        using (var col = new ClothCollision())
        using (var sim = SimOf(v, idx, 100f))
        {
            var g = sim.Graph;
            var s = sim.State;
            for (int i = 0; i < s.Count; i++)
            {
                float3 p = s.X[i];
                float u = p.x - 1f;
                s.X[i] = new float3(1f + 1.3f * u, p.y + 0.2f * math.sin(3f * u) + 0.05f * (p.z - 1f) * (p.z - 1f), p.z);
            }
            int strained = 0;
            for (int e = 0; e < g.Edges.Length; e++) if (math.distance(s.X[g.Edges[e].x], s.X[g.Edges[e].y]) > 1.1f * g.EdgeRest[e]) strained++;
            // the re-take from the stretched shape; the graph's rests stay
            var graphRest = g.EdgeRest.ToArray();
            ClothEditSolve.Retake(g, s, s.X);
            bool graphKept = g.EdgeRest.ToArray().SequenceEqual(graphRest);
            var ee = new NativeArray<float>(g.Edges.Length, Allocator.TempJob);
            var be = new NativeArray<float>(g.Bends.Length, Allocator.TempJob);
            var ae = new NativeArray<float>(g.Attach.Length, Allocator.TempJob);
            try
            {
                new RestErrorJob
                {
                    X = s.X, Edges = g.Edges, Attach = g.Attach, Bends = g.Bends, EdgeRest = s.EdgeTarget, BendRest = s.BendTarget, AttachRest = s.AttachTarget,
                    EdgeErr = ee, BendErr = be, AttachErr = ae,
                }.Run();
                int eZero = ee.Count(x => x == 0f), bZero = be.Count(x => x == 0f), aZero = ae.Count(x => x == 0f);
                int eUlp = Enumerable.Range(0, ee.Length).Count(k => Math.Abs(ee[k]) <= Ulp(s.EdgeTarget[k]));
                int aUlp = Enumerable.Range(0, ae.Length).Count(k => Math.Abs(ae[k]) <= Ulp(s.AttachTarget[k]));
                Check("after the re-take every stretch, bending and attach constraint's error is 0 (bit, or within 1 ulp of the length; present: > 100 edges stretched over 10 %, attach constraints > 0)",
                      eUlp == ee.Length && bZero == be.Length && aUlp == ae.Length && strained > 100 && ae.Length > 0 && graphKept,
                      $"edges {ee.Length}: 0 bit {eZero}, within 1 ulp {eUlp}; interior edges {be.Length}: 0 bit {bZero}; attach {ae.Length}: 0 bit {aZero}, within 1 ulp {aUlp}; stretched > 10 %: {strained}; the graph's rests unchanged {graphKept}");
            }
            finally { ee.Dispose(); be.Dispose(); ae.Dispose(); }
            var before = s.X.ToArray();
            var prm = P2bParams(true);
            for (int k = 0; k < 10; k++) sim.Step(col, prm, ClothLayout.Single);
            int movedN = Enumerable.Range(0, s.Count).Count(i => !BitEqual(s.X[i], before[i]));
            Check("a quasi-static solve of 10 steps from the re-taken shape moves nothing (no contacts; bit for bit)", movedN == 0,
                  $"particles moved {movedN} of {s.Count}; the largest move {G(MaxMove(s.X, before))}");
        }
    }

    // ------------------------------------------------------------ DM18

    /// <summary>A particle sliding under gravity on a box field's top face (y 1) or on a floor plane at y 1, 30 steps: its positions and
    /// velocities after each step.</summary>
    static (float3[] x, float3[] v) Slide(float instS, float instK, bool over, float overS, float overK, BodyField field)
    {
        var parent = new NativeArray<int>(new[] { -1 }, Allocator.TempJob);
        var pos = new NativeArray<float3>(new[] { new float3(0.1f, 1.02f, 0.1f) }, Allocator.TempJob);
        ClothSim sim;
        try { sim = new ClothSim(ClothGraph.BuildChain(parent, pos)); }
        finally { parent.Dispose(); pos.Dispose(); }
        var xs = new List<float3>(); var vs = new List<float3>();
        using (sim)
        using (var col = new ClothCollision())
        {
            if (field != null) col.AddField(field, float4x4.identity);
            else col.SetFloorPlane(1f);
            sim.State.SetMaxDistance(0, 100f);
            AnchorsHere(sim);
            sim.State.V[0] = new float3(1f, 0f, 0.5f);
            var prm = ClothParams.Defaults;
            prm.StaticFriction = instS; prm.KineticFriction = instK;
            prm.OverrideFriction = over; prm.OverrideStaticFriction = overS; prm.OverrideKineticFriction = overK;
            ClothSolver.ContactTargets(sim.State, col, prm);
            for (int k = 0; k < 30; k++)
            {
                sim.Step(col, prm, ClothLayout.Single);
                xs.Add(sim.State.X[0]); vs.Add(sim.State.V[0]);
            }
        }
        return (xs.ToArray(), vs.ToArray());
    }

    static bool Same((float3[] x, float3[] v) a, (float3[] x, float3[] v) b) =>
        a.x.Length == b.x.Length && Enumerable.Range(0, a.x.Length).All(k => BitEqual(a.x[k], b.x[k]) && BitEqual(a.v[k], b.v[k]));

    static void DM18()
    {
        // a particle sliding under gravity on a box field's top face and on a floor plane: 7.1's friction 0.7 / 0.6 against none
        var box = BoxMesh(float3.zero, new float3(1f, 1f, 1f), 8);
        using (var field = FieldOf(box, 0.05f))
        {
            foreach (var (label, f) in new[] { ("the body field", field), ("the floor", (BodyField)null) })
            {
                var a = Slide(0.7f, 0.6f, false, 0f, 0f, f);
                var a2 = Slide(0.2f, 0.1f, true, 0.7f, 0.6f, f);
                var b = Slide(0.7f, 0.6f, true, 0f, 0f, f);
                var b2 = Slide(0f, 0f, false, 0f, 0f, f);
                float slideA = math.distance(a.x[a.x.Length - 1].xz, new float2(0.1f, 0.1f)), slideB = math.distance(b.x[b.x.Length - 1].xz, new float2(0.1f, 0.1f));
                double dy = Enumerable.Range(0, a.x.Length).Max(k => (double)Math.Abs(a.x[k].y - b.x[k].y));
                Check($"{label}: the override takes the place of the instance's friction and changes nothing else (bit for bit over 30 steps: 0.2 / 0.1 overridden to 0.7 / 0.6 equals 0.7 / 0.6, 0.7 / 0.6 overridden to 0 equals 0; present: the slide differs by > 1e-3)",
                      Same(a, a2) && Same(b, b2) && slideB - slideA > 1e-3f,
                      $"equal: {Same(a, a2)} / {Same(b, b2)}; slide over 30 steps with 0.7 / 0.6 {G(slideA)}, with 0 {G(slideB)}; the height with and without friction differs by at most {G(dy)}");
            }
        }
    }

    // ------------------------------------------------------------ DM20

    static void DM20()
    {
        // a 3 x 2 sheet (spacing 0.05, off the origin): a button between render vertices 0 and 2 (not neighbours; rest 0.1, break 1 + 0.05 / 0.1 = 1.5),
        // vertex 0 frozen; vertex 5 (a neighbour of 2) grabbed alone with the drag's default compliance (strength 0.8) and its target moved 3 units away
        // along the row in one step: each substep's edges drag vertex 2 after it before the seams are projected, and the seam pulls it back
        var (v, idx) = Sheet(3, 2, 0.05f, new float3(1f, 1f, 1f), new float3(1, 0, 0), new float3(0, 0, 1));
        var lines = new List<string>();
        var res = new Dictionary<string, (bool broken, float endDist, float rest)>();
        foreach (var layout in new[] { ClothLayout.Single, ClothLayout.Batches })
            foreach (byte kind in new byte[] { 1, ClothSeams.KindStepEnd })
                using (var col = new ClothCollision())
                using (var sim = SimOf(v, idx, 100f))
                {
                    var g = sim.Graph;
                    int a = g.RenderToParticle[2], b = g.RenderToParticle[0], p = g.RenderToParticle[5];
                    sim.SetSeams(ClothSeams.FromRenderPairs(g, new[] { new int2(2, 0) }, new[] { 1.5f }, new[] { kind }));
                    var st = sim.State;
                    st.Freeze(b);
                    ClothEditSolve.Retake(g, st, st.X);
                    var prm = P2bParams(true);
                    sim.Grabs.Add(1, st, p, 0f, ClothEditSolve.GrabCompliance(0.8f));
                    float3 p0 = st.X[p];
                    sim.Grabs.MoveTo(1, p0);
                    sim.Grabs.Hold();
                    sim.Grabs.MoveTo(1, p0 + new float3(3f, 0f, 0f));
                    var ends = new List<string>();
                    float endDist = 0f;
                    for (int k = 0; k < 3; k++)
                    {
                        sim.Step(col, prm, layout);
                        sim.Grabs.Hold();
                        endDist = math.distance(st.X[a], st.X[b]);
                        ends.Add(G(endDist) + (sim.Seams.Broken[0] != 0 ? " broken" : ""));
                    }
                    string key = layout + " kind " + kind;
                    res[key] = (sim.Seams.Broken[0] != 0, endDist, sim.Seams.Rest[0]);
                    lines.Add($"{key}: rest {G(sim.Seams.Rest[0])}, the ends at each step's end {string.Join(", ", ends)}; the grabbed neighbour moved {G(math.distance(st.X[p], p0))}");
                }
        foreach (var l in lines) Info(l);
        bool ok = true;
        foreach (var layout in new[] { ClothLayout.Single, ClothLayout.Batches })
        {
            var plain = res[layout + " kind 1"];
            var fast = res[layout + " kind " + ClothSeams.KindStepEnd];
            ok &= plain.broken && !fast.broken && fast.endDist <= fast.rest + 0.05f;
        }
        Check("a fastened button (kind 2) survives the transient (its distance at each step's end within rest + 0.05) that breaks the same button of kind 1; both layouts",
              ok, string.Join("; ", res.Select(kv => kv.Key + " broken " + kv.Value.broken + ", end distance " + G(kv.Value.endDist))));
    }

    // ------------------------------------------------------------ DM19

    static void DM19()
    {
        // DM16 (b)'s contest: a gap of 0.02 between two body fields leaves particles inside after the passes; the whole fixture moved by
        // (1, 1, 1) off the origin (the lead's ruling after the first run: positions compared bit for bit, the header's rule)
        var boxA = BoxMesh(new float3(0.5f, 1f, 1f), new float3(0.5f, 1f, 1f), 8);
        var boxB = BoxMesh(new float3(1.52f, 1f, 1f), new float3(0.5f, 1f, 1f), 8);
        using (var fa = FieldOf(boxA, 0.05f))
        using (var fb = FieldOf(boxB, 0.05f))
        using (var col = new ClothCollision())
        {
            col.AddField(fa, float4x4.identity);
            col.AddField(fb, float4x4.identity);
            var (v, idx) = Sheet(5, 4, 0.05f, new float3(1.01f, 0.9f, 0.9f), new float3(0, 1, 0), new float3(0, 0, 1));
            using (var sim = SimOf(v, idx, 100f))
            {
                var prm = P2bParams(true);
                var st = sim.State;
                for (int i = 0; i < st.Count; i++) { st.Anchor[i] = st.X[i] + new float3(0f, 3f, 0f); st.AnchorOut[i] = st.Anchor[i]; }
                ClothSolver.ContactTargets(st, col, prm);
                st.EnsureEdit(sim.Graph);
                var r = ClothEditSolve.ContactPasses(sim, col, prm);
                // the expected references: a particle still closer than its contact distance takes its least body-field distance, floored at -0.3
                float full = prm.SkinOffset + prm.ContactOffset;
                var t0 = st.ContactTarget.ToArray();
                var expect = new float[st.Count];
                int inside = 0;
                for (int i = 0; i < st.Count; i++)
                {
                    float target = prm.RelativeContact ? math.min(full, t0[i]) : full;
                    float dmin = float.MaxValue;
                    for (int k = 0; k < col.Fields.Length; k++) if (col.Fields[k].Body != 0 && ClothMath.SampleWorld(col.Fields[k], st.X[i], out float d, out _)) dmin = math.min(dmin, d);
                    if (dmin < target) { expect[i] = math.max(dmin, -0.3f); inside++; }
                    else expect[i] = t0[i];
                }
                int retaken = ClothEditSolve.RetakeContactTargets(sim, col, prm);
                int wrong = 0;
                for (int i = 0; i < st.Count; i++) if (BitConverter.SingleToInt32Bits(st.ContactTarget[i]) != BitConverter.SingleToInt32Bits(expect[i])) wrong++;
                // the relax: the rests re-taken from the shape, 10 quasi-static steps
                ClothEditSolve.Retake(sim.Graph, st, st.X);
                var before = st.X.ToArray();
                for (int k = 0; k < 10; k++) sim.Step(col, prm, ClothLayout.Single);
                float moved = MaxMove(st.X, before);
                Check($"present: particles left inside after the passes ({r.After}); each takes its field distance floored at -0.3 as its reference (the others keep theirs); 10 quasi-static steps then move 0",
                      r.After > 0 && inside == r.After && retaken == inside && wrong == 0 && moved == 0f,
                      $"inside after the passes {r.After}, by the fields {inside}, re-taken {retaken}, references not as expected {wrong}; moved {G(moved)}");
            }
        }
    }
}
