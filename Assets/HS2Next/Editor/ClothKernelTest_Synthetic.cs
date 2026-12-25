// ClothKernelTest, synthetic fixtures (no character): EM3-EM6, EM8 (the turned quad), EG2, EG4-EG10, EC3-EC5.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

public static partial class ClothKernelTest
{
    static ClothParams Quiet(ClothParams p) { p.SelfCollision = false; return p; }

    static void Headless_A_Synthetic()
    {
        Group("EM3", "weld, seam weld, inner faces, islands on synthetic meshes", EM3);
        Group("EM4", "XPBD update of a distance and a dihedral constraint against a double hand computation", EM4);
        Group("EM5", "max-distance projection and the anchor rule", EM5);
        Group("EM6", "friction on a 20 degree slope", EM6);
        Group("EM8q", "normal rotation: a quad turned 90 degrees", EM8Quad);
        Group("EG2", "gravity and pins: a hanging 21 x 21 sheet", EG2);
        Group("EG4", "long-range attachments on a hanging strip of 50 particles", EG4);
        Group("EG5", "grab: a hem particle follows a moving target; release settles", EG5);
        Group("EG6", "breakable seams", EG6);
        Group("EG7", "self-collision: a folded sheet", EG7);
        Group("EG8", "layers: an outer cylinder over an inner one", EG8);
        Group("EG9", "sleep, and a grab wakes the neighbours", EG9);
        Group("EG10", "the settle criterion and the cap", EG10);
        Group("EC3", "field contact and friction on a still body", EC3);
        Group("EC4", "sphere, capsule and box contacts; a moving shape carries a resting particle", EC4);
        Group("EC5", "the floor's height grid", EC5);
    }

    // ------------------------------------------------------------ EM3

    static void EM3()
    {
        var qa = new List<float3> { new float3(0, 0, 0), new float3(1, 0, 0), new float3(0, 0, 1), new float3(1, 0, 1) };
        var ta = new List<int> { 0, 2, 1, 1, 2, 3 };
        List<float3> Shift(List<float3> q, float3 d) => q.Select(p => p + d).ToList();
        (List<float3>, List<int>) Two(List<float3> b)
        {
            var v = qa.Concat(b).ToList();
            var t = ta.Concat(ta.Select(i => i + 4)).ToList();
            return (v, t);
        }
        ClothGraph Build((List<float3> v, List<int> t) m, ClothBuildOptions o)
        {
            using (var s = MakeSynth(m.v, m.t)) return ClothGraph.Build(s.Mesh, o);
        }
        var on = ClothBuildOptions.Defaults;
        // (a) two quads sharing positions: the shared edge's render vertices weld exactly
        using (var g = Build(Two(Shift(qa, new float3(1, 0, 0))), on))
            Check("two quads sharing positions -> 1 island", g.ParticleCount == 6 && g.ExactWeldParticles == 6 && g.IslandCount == 1 && g.Triangles.Length == 4,
                  $"render vertices 8, particles {g.ParticleCount} (exact {g.ExactWeldParticles}), islands {g.IslandCount}, triangles {g.Triangles.Length}, edges {g.Edges.Length}, interior edges {g.InteriorEdges}");
        // (b) a doubled triangle (other winding, its own render vertices) is kept once; a degenerate one is dropped
        {
            var v = new List<float3> { new float3(0, 0, 0), new float3(1, 0, 0), new float3(0, 0, 1), new float3(0, 0, 0), new float3(1, 0, 0), new float3(0, 0, 1), new float3(2, 0, 0) };
            var t = new List<int> { 0, 2, 1, 3, 4, 5, 0, 1, 6 };
            using (var g = Build((v, t), on))
                Check("a doubled triangle is kept once; a degenerate one dropped", g.Triangles.Length == 1 && g.DroppedInner == 1 && g.DroppedDegenerate == 1,
                      $"triangles {g.Triangles.Length}, inner faces dropped {g.DroppedInner}, degenerate dropped {g.DroppedDegenerate}, particles {g.ParticleCount}, stray {g.StrayCount}");
            var off = on; off.InnerFaces = false;
            using (var g = Build((v, t), off))
                Check("innerFaces off keeps both", g.Triangles.Length == 2 && g.DroppedInner == 0, $"triangles {g.Triangles.Length}");
        }
        // (c) a 1e-6 gap merges only with seamWeld
        {
            var b = Shift(qa, new float3(1, 0, 0));
            b[0] += new float3(1e-6f, 0, 0); b[2] += new float3(1e-6f, 0, 0);
            var m = Two(b);
            using (var g = Build(m, on))
                Check("a 1e-6 gap merges with seamWeld (1 island)", g.ParticleCount == 6 && g.ExactWeldParticles == 8 && g.SeamMerged == 2 && g.IslandCount == 1,
                      $"exact {g.ExactWeldParticles}, merged {g.SeamMerged}, particles {g.ParticleCount}, islands {g.IslandCount}");
            var off = on; off.SeamWeld = false;
            using (var g = Build(m, off))
                Check("without seamWeld it stays open (2 islands)", g.ParticleCount == 8 && g.IslandCount == 2, $"particles {g.ParticleCount}, islands {g.IslandCount}");
        }
        // (d) an island gets attach constraints to its nearest particle of another island within 0.05
        {
            var m = Two(Shift(qa, new float3(1.01f, 0, 0)));
            using (var g = Build(m, on))
                Check("a second island is attached (2 constraints across the 0.01 gap)", g.IslandCount == 2 && g.Attach.Length == 2 && g.AttachRest.Length == 2 && math.abs(g.AttachRest[0] - 0.01f) < 1e-5f,
                      $"islands {g.IslandCount}, largest {g.LargestIsland}, attach {g.Attach.Length} ({string.Join(" ", g.Attach.ToArray().Select(a => a.x + "-" + a.y))}), rest {(g.AttachRest.Length > 0 ? G(g.AttachRest[0]) : "-")}");
            var off = on; off.IslandAttach = false;
            using (var g = Build(m, off))
                Check("islandAttach off: no attach constraint", g.Attach.Length == 0, $"attach {g.Attach.Length}");
        }
    }

    // ------------------------------------------------------------ EM4

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct Em4Job : IJob
    {
        [ReadOnly] public NativeArray<float3> X;
        [ReadOnly] public NativeArray<float> W;
        public float Rest, Alpha, BendRest, BendAlpha;
        public NativeArray<float3> Out;
        public NativeArray<float> Lambda;
        public void Execute()
        {
            ClothMath.Distance(X[0], X[1], W[0], W[1], Rest, Alpha, out float l0, out float3 a, out float3 b);
            Out[0] = a; Out[1] = b; Lambda[0] = l0;
            ClothMath.Dihedral(X[2], X[3], X[4], X[5], W[2], W[3], W[4], W[5], BendRest, BendAlpha, out float l1, out float3 d1, out float3 d2, out float3 d3, out float3 d4);
            Out[2] = d1; Out[3] = d2; Out[4] = d3; Out[5] = d4; Lambda[1] = l1;
        }
    }

    static double3 D(float3 f) => new double3(f.x, f.y, f.z);

    static double DihedralC(double3[] p, double rest)
    {
        double3 e = p[1] - p[0], a = p[2] - p[0], b = p[3] - p[0];
        double3 u = math.cross(e, a), v = math.cross(e, b);
        double d = math.dot(u, v) / (math.length(u) * math.length(v));
        return Math.Acos(Math.Max(-1.0, Math.Min(1.0, d))) - rest;
    }

    static void EM4()
    {
        float h = 1f / 480f;
        foreach (var (label, distAlpha, bendCompliance) in new[] { ("compliance 0", 0f, 0f), ("compliance 1e-6 / 1e-3", 1e-6f / (h * h), 1e-3f) })
        {
            float bendAlpha = bendCompliance / (h * h);
            var x = new NativeArray<float3>(new[]
            {
                new float3(0.1f, 0.2f, 0.3f), new float3(0.5f, -0.1f, 0.4f),
                new float3(0f, 0f, 0f), new float3(1f, 0f, 0f), new float3(0.3f, 0.8f, 0.1f), new float3(0.6f, -0.7f, 0.5f),
            }, Allocator.TempJob);
            var w = new NativeArray<float>(new[] { 1f, 0.5f, 1f, 1f, 0.7f, 1f }, Allocator.TempJob);
            var outp = new NativeArray<float3>(6, Allocator.TempJob);
            var lam = new NativeArray<float>(2, Allocator.TempJob);
            try
            {
                const float rest = 0.3f, bendRest = 2.5f;
                new Em4Job { X = x, W = w, Rest = rest, Alpha = distAlpha, BendRest = bendRest, BendAlpha = bendAlpha, Out = outp, Lambda = lam }.Run();
                // distance by hand (double, from the float inputs)
                double3 xi = D(x[0]), xj = D(x[1]);
                double len = math.length(xi - xj);
                double3 n = (xi - xj) / len;
                double c = len - rest;
                double dl = -c / (w[0] + (double)w[1] + distAlpha);
                double3 dxi = w[0] * dl * n, dxj = -(double)w[1] * dl * n;
                double rel = Math.Max(Rel(outp[0], dxi), Math.Max(Rel(outp[1], dxj), Math.Abs(lam[0] - dl) / Math.Abs(dl)));
                Check($"distance ({label}): λ and Δx within 1e-6 relative", rel <= 1e-6 && math.length(dxi) > 1e-3,
                      $"λ kernel {G(lam[0])} hand {G(dl)}; |Δxi| {G(math.length(dxi))} (present > 1e-3); max relative {rel:E2}");
                // dihedral by hand: C from the angle, ∇C by central differences in double
                var p = new[] { D(x[2]), D(x[3]), D(x[4]), D(x[5]) };
                double cb = DihedralC(p, bendRest);
                var grad = new double3[4];
                const double step = 1e-6;
                for (int k = 0; k < 4; k++)
                    for (int ax = 0; ax < 3; ax++)
                    {
                        var pp = (double3[])p.Clone(); var pm = (double3[])p.Clone();
                        pp[k][ax] += step; pm[k][ax] -= step;
                        double g = (DihedralC(pp, bendRest) - DihedralC(pm, bendRest)) / (2 * step);
                        grad[k][ax] = g;
                    }
                double sum = 0;
                for (int k = 0; k < 4; k++) sum += w[2 + k] * math.lengthsq(grad[k]);
                double dlb = -cb / (sum + bendAlpha);
                double relb = Math.Abs(lam[1] - dlb) / Math.Abs(dlb);
                double maxDx = 0;
                for (int k = 0; k < 4; k++)
                {
                    double3 dx = w[2 + k] * grad[k] * dlb;
                    relb = Math.Max(relb, Rel(outp[2 + k], dx));
                    maxDx = Math.Max(maxDx, math.length(dx));
                }
                Check($"dihedral ({label}): λ and Δx within 1e-6 relative", relb <= 1e-6 && (bendCompliance > 0 || maxDx > 1e-3),
                      $"C {G(cb)}; λ kernel {G(lam[1])} hand {G(dlb)}; max |Δx| {G(maxDx)} (present > 1e-3 at compliance 0); max relative {relb:E2}");
            }
            finally { x.Dispose(); w.Dispose(); outp.Dispose(); lam.Dispose(); }
        }
    }

    static double Rel(float3 got, double3 want)
    {
        double l = math.length(want);
        return l > 0 ? math.length(D(got) - want) / l : math.length(D(got));
    }

    // ------------------------------------------------------------ EM5

    static void EM5()
    {
        var prm = Quiet(ClothParams.Defaults);
        prm.GravityScale = 0f; prm.Damping = 0f; prm.Substeps = 1;
        using (var sim = Particle(new float3(0.4f, 0f, 0f), 0.2f))
        using (var col = new ClothCollision())
        {
            sim.State.Anchor[0] = float3.zero; sim.State.AnchorOut[0] = float3.zero;
            sim.State.P[0] = sim.State.X[0];
            sim.Step(col, prm, ClothLayout.Single);
            float r = math.length(sim.State.X[0]);
            Check("a particle outside its sphere lands on it", math.abs(r - 0.2f) <= 1e-6f, $"started at 0.4, ends at {G(r)} (r 0.2)");
        }
        using (var field = FieldOf(BoxMesh(float3.zero, new float3(0.5f), quaternion.identity), 0.05f))
        using (var sim = Particle(new float3(0f, 0.45f, 0.1f)))
        using (var col = new ClothCollision())
        {
            col.AddField(field, float4x4.identity);
            float d0 = FieldAt(field, sim.State.X[0]);
            sim.State.Anchor[0] = sim.State.X[0];
            var on = ClothParams.Defaults; on.AnchorOut = true;   // the rule behind its switch (off by default)
            ClothSolver.AnchorsOut(sim.State, col, on);
            float d1 = FieldAt(field, sim.State.AnchorOut[0]);
            Check("an anchor at d = -0.05 ends at d >= skinOffset - 1e-4", d0 < 0f && d1 >= 0.025f - 1e-4f,
                  $"the anchor starts at d {G(d0)} (present: inside), a′ at d {G(d1)}; field {field.Dims.x}x{field.Dims.y}x{field.Dims.z}, {F(field.Ms, 1)} ms");
        }
    }

    // ------------------------------------------------------------ EM6

    static void EM6()
    {
        var prm = Quiet(ClothParams.Defaults);
        quaternion q = quaternion.AxisAngle(new float3(0, 0, 1), math.radians(20f));
        float3 c = new float3(0f, -0.5f, 0f);
        float slide(float mus, float muk, out float3 end)
        {
            using (var sim = Particle(c + math.mul(q, new float3(0f, 0.5f + prm.ContactOffset, 0f))))
            using (var col = new ClothCollision())
            {
                col.AddShape(ClothShape.MakeBox(c, q, new float3(5f, 0.5f, 5f), mus, muk));
                float3 start = sim.State.X[0];
                AnchorsHere(sim);
                sim.Step(col, prm, ClothLayout.Single, 120);
                end = sim.State.X[0];
                return math.length(end - start);
            }
        }
        float stay = slide(0.7f, 0.6f, out var e1);
        float go = slide(0.1f, 0.1f, out var e2);
        Check("stays on a 20 degree slope with μs 0.7 (moves < 1e-3 in 120 steps)", stay < 1e-3f, $"moved {G(stay)}");
        Check("slides with μs 0.1 (present: > 0.01)", go > 0.01f, $"moved {G(go)} (down to y {G(e2.y)})");
    }

    // ------------------------------------------------------------ EM8 (quad)

    static void EM8Quad()
    {
        var v = new List<float3> { new float3(0, 0, 0), new float3(1, 0, 0), new float3(0, 0, 1), new float3(1, 0, 1) };
        using (var s = MakeSynth(v, new List<int> { 0, 2, 1, 1, 2, 3 }))
        using (var g = ClothGraph.Build(s.Mesh, ClothBuildOptions.Defaults))
        {
            int n = 4;
            var normals = new NativeArray<float3>(Enumerable.Repeat(new float3(0, 1, 0), n).ToArray(), Allocator.TempJob);
            var tangents = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 1), n).ToArray(), Allocator.TempJob);
            var x = new NativeArray<float3>(g.Reference, Allocator.TempJob);
            var now = new NativeArray<float3>(n, Allocator.TempJob);
            var op = new NativeArray<float3>(n, Allocator.TempJob); var on = new NativeArray<float3>(n, Allocator.TempJob);
            var ot = new NativeArray<float4>(n, Allocator.TempJob); var os = new NativeArray<byte>(n, Allocator.TempJob);
            try
            {
                ClothPorts.ParticleNormals(x, g.Triangles, now);
                var input = new ClothVertexInput
                {
                    RenderToParticle = g.RenderToParticle, BoneIndex = s.Mesh.BoneIndex, BoneWeight = s.Mesh.BoneWeight, SkinMatrices = s.Mesh.SkinMatrices,
                    X = x, RefNormal = g.RefNormal, NowNormal = now, SourcePosition = s.Mesh.Vertices, BaseNormal = normals, BaseTangent = tangents,
                };
                var output = new ClothVertexOutput { Position = op, Normal = on, Tangent = ot, Singular = os };
                ClothPorts.WriteVertices(input, output);
                bool same = true;
                for (int i = 0; i < n; i++) same &= on[i].Equals(normals[i]) && ot[i].Equals(tangents[i]);
                Check("an undeformed quad writes the source normals and tangents bit-equal", same, $"normal 0 {on[0]}, tangent 0 {ot[0]}");
                quaternion r = quaternion.AxisAngle(new float3(0, 0, 1), math.PI / 2);
                for (int i = 0; i < n; i++) x[i] = math.mul(r, g.Reference[i]);
                ClothPorts.ParticleNormals(x, g.Triangles, now);
                ClothPorts.WriteVertices(input, output);
                double err = 0, change = 0;
                for (int i = 0; i < n; i++)
                {
                    err = Math.Max(err, math.length(on[i] - new float3(-1, 0, 0)));
                    err = Math.Max(err, math.length(ot[i].xyz - new float3(0, 1, 0)) + Math.Abs(ot[i].w - 1f));
                    err = Math.Max(err, math.length(op[i] - x[g.RenderToParticle[i]]));
                    change = Math.Max(change, math.length(on[i] - normals[i]));
                }
                Check("a 90 degree turn turns normals and tangents by 90 degrees within 1e-4", err <= 1e-4 && change > 0.5,
                      $"normal {on[0]}, tangent {ot[0]}; max error {err:E2}; the normal changes by {G(change)} (present > 0.5)");
            }
            finally { normals.Dispose(); tangents.Dispose(); x.Dispose(); now.Dispose(); op.Dispose(); on.Dispose(); ot.Dispose(); os.Dispose(); }
        }
    }

    // ------------------------------------------------------------ sheets

    /// <summary>A sheet of n x n particles (spacing d) in the xz plane at y = 0 with the given particles pinned and the others free.</summary>
    static ClothSim SheetSim(int n, float d, IEnumerable<int> pins, ClothBuildOptions? o = null, float3 origin = default)
    {
        var (v, idx) = Sheet(n, n, d, origin, new float3(1, 0, 0), new float3(0, 0, 1));
        using (var s = MakeSynth(v, idx))
        {
            var sim = new ClothSim(ClothGraph.Build(s.Mesh, o ?? ClothBuildOptions.Defaults));
            sim.State.SetMaxDistance(100f);
            foreach (int p in pins) sim.State.SetMaxDistance(sim.Graph.RenderToParticle[p], 0f);
            return sim;
        }
    }

    static void EG2()
    {
        int n = 21;
        var prm = Quiet(ClothParams.Defaults);
        using (var sim = SheetSim(n, 0.05f, new[] { 0, n - 1 }))
        using (var col = new ClothCollision())
        {
            int c0 = sim.Graph.RenderToParticle[0], c1 = sim.Graph.RenderToParticle[n - 1];
            var a0 = sim.State.Anchor[c0]; var a1 = sim.State.Anchor[c1];
            int centre = sim.Graph.RenderToParticle[n * (n / 2) + n / 2];
            sim.Step(col, prm, ClothLayout.Single, 240);
            float pinErr = math.max(math.distance(sim.State.X[c0], a0), math.distance(sim.State.X[c1], a1));
            float drop = -sim.State.X[centre].y;
            Check("pinned corners stay within 1e-6 of their anchors", pinErr <= 1e-6f, $"max {G(pinErr)}");
            Check("the centre drops below the pins (present: drop > 0.1)", drop > 0.1f, $"drop {G(drop)} units after 240 steps; particles {sim.Graph.ParticleCount}, edges {sim.Graph.Edges.Length}, bends {sim.Graph.Bends.Length}");
        }
    }

    static void EG4()
    {
        int n = 50;
        float d = 0.02f;
        var parent = new NativeArray<int>(Enumerable.Range(-1, n).ToArray(), Allocator.TempJob);
        var pos = new NativeArray<float3>(Enumerable.Range(0, n).Select(i => new float3(i * d, 0f, 0f)).ToArray(), Allocator.TempJob);
        var prm = Quiet(ClothParams.Defaults);
        float Run(bool lra, out float maxStretch, out int lraCount)
        {
            using (var sim = new ClothSim(ClothGraph.BuildChain(parent, pos)))
            using (var col = new ClothCollision())
            {
                sim.State.SetMaxDistance(100f);
                sim.State.SetMaxDistance(0, 0f);
                if (lra) sim.State.BuildLongRange(sim.Graph);
                lraCount = sim.State.LongRangeCount;
                double rest = 0; foreach (var r in sim.Graph.EdgeRest) rest += r;
                maxStretch = 0f;
                float s = 0f;
                for (int st = 0; st < 240; st++)
                {
                    sim.Step(col, prm, ClothLayout.Single);
                    double len = 0;
                    foreach (var e in sim.Graph.Edges) len += math.distance(sim.State.X[e.x], sim.State.X[e.y]);
                    s = (float)(len / rest - 1.0);
                    maxStretch = math.max(maxStretch, s);
                }
                return s;
            }
        }
        try
        {
            float with = Run(true, out float withMax, out int lc);
            float without = Run(false, out float withoutMax, out _);
            Check("with long-range attachments the strip stretches <= 1 %", with <= 0.01f, $"stretch at the end {with * 100:F3} % (max {withMax * 100:F3} %), attachments {lc}");
            Check("without them > 1 % (present: printed)", without > 0.01f, $"stretch at the end {without * 100:F3} % (max {withoutMax * 100:F3} %), n 8");
        }
        finally { parent.Dispose(); pos.Dispose(); }
    }

    /// <summary>A hanging sheet: n x n in the xz plane, the row k = 0 pinned, settled for <paramref name="steps"/>.</summary>
    static ClothSim Hanging(int n, float d, ClothParams prm, ClothCollision col, int steps, ClothBuildOptions? o = null)
    {
        var sim = SheetSim(n, d, Enumerable.Range(0, n), o);
        if (steps > 0) sim.Step(col, prm, ClothLayout.Single, steps);
        return sim;
    }

    static void EG5()
    {
        int n = 31;
        var prm = Quiet(ClothParams.Defaults);
        using (var col = new ClothCollision())
        using (var sim = Hanging(n, 0.05f, prm, col, 240))
        {
            int hem = sim.Graph.RenderToParticle[n * (n - 1) + n / 2];
            float3 start = sim.State.X[hem];
            int taken = sim.Grabs.Add(1, sim.State, hem, 0.05f);   // the default compliance (1e-7 by the lead's ruling)
            float3 dir = math.normalize(new float3(0f, 1f, 1f));
            float3 target = start;
            for (int k = 1; k <= 60; k++)
            {
                target = start + dir * (k / 60f);
                sim.Grabs.MoveTo(1, target);
                sim.Step(col, prm, ClothLayout.Single);
            }
            for (int k = 0; k < 120; k++) { sim.Grabs.Hold(); sim.Step(col, prm, ClothLayout.Single); }
            float err = math.distance(sim.State.X[hem], target);
            Check("a grabbed hem particle follows its target within 0.01 at rest (present: the target moved 1 unit)", err <= 0.01f && math.distance(target, start) >= 0.999f,
                  $"particles grabbed {taken}; distance to the target {G(err)}; force {G(sim.Grabs.Force[0])}; target moved {G(math.distance(target, start))}");
            sim.Grabs.Release(1, sim.State);
            var settle = new ClothSettle(sim, col, prm, 1200, ClothLayout.Single);
            settle.Advance(0);
            Check("released, it settles (criterion before the cap)", settle.Settled, $"steps {settle.Steps}, max move last 10 {G(settle.MaxMoveLast10)}, the hem back at {G(math.distance(sim.State.X[hem], start))} from its start");
        }
    }

    static void EG6()
    {
        int n = 5;
        float d = 0.05f;
        var prm = Quiet(ClothParams.Defaults);
        var (va, ia) = Sheet(n, n, d, float3.zero, new float3(1, 0, 0), new float3(0, 0, 1));
        var (vb, ib) = Sheet(n, n, d, new float3(0, 0, (n - 1) * d + 0.05f), new float3(1, 0, 0), new float3(0, 0, 1));
        var v = va.Concat(vb).ToList();
        var idx = ia.Concat(ib.Select(i => i + va.Count)).ToList();
        var o = ClothBuildOptions.Defaults; o.IslandAttach = false;
        ClothSim sim;
        using (var s = MakeSynth(v, idx)) sim = new ClothSim(ClothGraph.Build(s.Mesh, o));
        using (sim)
        using (var col = new ClothCollision())
        {
            sim.State.SetMaxDistance(100f);
            for (int i = 0; i < va.Count; i++) sim.State.SetMaxDistance(sim.Graph.RenderToParticle[i], 0f);
            var pairs = Enumerable.Range(0, n).Select(i => new int2(n * (n - 1) + i, va.Count + i)).ToArray();
            sim.SetSeams(ClothSeams.FromRenderPairs(sim.Graph, pairs, pairs.Select(_ => 1.5f).ToArray(), null));
            // a seam whose two ends are one particle (seam 0) before a real one (seam 1): both keep their slots
            using (var s2 = ClothSeams.FromRenderPairs(sim.Graph, new[] { new int2(pairs[0].x, pairs[0].x), pairs[1] }, new[] { 1.5f, 1.5f }, null))
            {
                var real = new int2(sim.Graph.RenderToParticle[pairs[1].x], sim.Graph.RenderToParticle[pairs[1].y]);
                Check("a seam whose ends are one particle keeps its slot: kernel seam index = definition index",
                      s2.Count == 2 && s2.Inert == 1 && s2.Pairs[0].x == s2.Pairs[0].y && s2.Rest[0] == 0f && s2.Pairs[1].Equals(real),
                      $"count {s2.Count} of 2, inert {s2.Inert}");
            }
            float MaxRatio()
            {
                float m = 0f;
                for (int k = 0; k < sim.Seams.Count; k++) m = math.max(m, math.distance(sim.State.X[sim.Seams.Pairs[k].x], sim.State.X[sim.Seams.Pairs[k].y]) / sim.Seams.Rest[k]);
                return m;
            }
            float hold = 0f;
            for (int k = 0; k < 600; k++) { sim.Step(col, prm, ClothLayout.Single); hold = math.max(hold, MaxRatio()); }
            Check("under break the seams hold over 600 steps (hanging by them)", sim.Seams.BrokenCount == 0 && hold < 1.5f, $"seams {sim.Seams.Count}, max ratio {G(hold)} (break 1.5), broken {sim.Seams.BrokenCount}");
            // save the state (what a save and an undo restore)
            var saved = (x: sim.State.X.ToArray(), p: sim.State.P.ToArray(), v: sim.State.V.ToArray(), f: sim.State.Flags.ToArray(), s: sim.State.Sleep.ToArray(), b: sim.Seams.Broken.ToArray());
            // the grab holds the middle seam's free-side particle (the grab comes after the seams in the substep)
            int far = sim.Graph.RenderToParticle[va.Count + n / 2];
            sim.Grabs.Add(7, sim.State, far, 0.01f, 1e-6f);
            float3 s0 = sim.State.X[far];
            float peak = 0f;
            int firstBroken = -1;
            var brokenAt = new List<int>();
            for (int k = 1; k <= 30; k++)
            {
                sim.Grabs.MoveTo(7, s0 + new float3(0, -1f, 0) * (k / 30f));
                sim.Step(col, prm, ClothLayout.Single);
                peak = math.max(peak, MaxRatio());
                brokenAt.Add(sim.Seams.BrokenCount);
                if (firstBroken < 0 && sim.Seams.BrokenCount > 0) firstBroken = k;
            }
            var brokenFlags = sim.Seams.Broken.ToArray();
            sim.Grabs.Release(7, sim.State);
            sim.Step(col, prm, ClothLayout.Single, 60);
            bool monotone = brokenAt.Zip(brokenAt.Skip(1), (a, b) => b >= a).All(x => x);
            bool stays = Enumerable.Range(0, brokenFlags.Length).All(k => brokenFlags[k] == 0 || sim.Seams.Broken[k] != 0);
            Check("strained past break the seams break, once, and stay broken", firstBroken > 0 && monotone && stays && sim.Seams.BrokenCount > 0,
                  $"first broken at pull step {firstBroken}; broken counts {string.Join(",", brokenAt.Distinct())}; after 60 more steps {sim.Seams.BrokenCount}; strain ratio peak {G(peak)}");
            // undo: the saved state back (positions, velocities, flags, broken flags); the seams are solved again
            sim.State.X.CopyFrom(saved.x); sim.State.P.CopyFrom(saved.p); sim.State.V.CopyFrom(saved.v); sim.State.Flags.CopyFrom(saved.f); sim.State.Sleep.CopyFrom(saved.s); sim.Seams.Broken.CopyFrom(saved.b);
            sim.Step(col, prm, ClothLayout.Single, 60);
            float after = MaxRatio();
            Check("the saved state restored (undo): seams whole and holding", sim.Seams.BrokenCount == 0 && after < 1.5f, $"broken {sim.Seams.BrokenCount}, max ratio {G(after)}");
        }
    }

    // ------------------------------------------------------------ EG7

    /// <summary>The particles closer than <paramref name="limit"/> to a triangle that is not within two edges of them.</summary>
    static int Penetrations(ClothSim sim, float limit, out float minDist)
    {
        var g = sim.Graph;
        int n = g.ParticleCount;
        var ring = new List<int>[n];
        for (int i = 0; i < n; i++) { ring[i] = new List<int>(); for (int k = g.RingStart[i]; k < g.RingStart[i + 1]; k++) ring[i].Add(g.Ring[k]); }
        bool Near(int q, int t) => t == q || ring[q].Contains(t) || ring[q].Intersect(ring[t]).Any();
        int count = 0;
        minDist = float.MaxValue;
        for (int q = 0; q < n; q++)
        {
            float best = float.MaxValue;
            foreach (var t in g.Triangles)
            {
                if (Near(q, t.x) || Near(q, t.y) || Near(q, t.z)) continue;
                var p = ClothMath.ClosestOnTriangle(sim.State.X[q], sim.State.X[t.x], sim.State.X[t.y], sim.State.X[t.z], out _);
                best = math.min(best, math.distance(p, sim.State.X[q]));
            }
            minDist = math.min(minDist, best);
            if (best < limit) count++;
        }
        return count;
    }

    static void EG7()
    {
        int nx = 11, nz = 21;
        float d = 0.05f;
        var v = new List<float3>();
        var idx = new List<int>();
        for (int k = 0; k < nz; k++)
            for (int i = 0; i < nx; i++)
            {
                int fold = (nz - 1) / 2;
                float z = k <= fold ? k * d : (2 * fold - k) * d;
                float y = k <= fold ? 0.005f : 0.04f;
                v.Add(new float3(i * d, y, z));
            }
        for (int k = 0; k + 1 < nz; k++)
            for (int i = 0; i + 1 < nx; i++)
            {
                int a = k * nx + i, b = a + 1, c = a + nx, e = c + 1;
                idx.AddRange(new[] { a, c, b, b, c, e });
            }
        int excluded = 0;
        int Run(bool self, out float minDist, out double ms)
        {
            var prm = ClothParams.Defaults;
            prm.SelfCollision = self;
            using (var s = MakeSynth(v, idx))
            using (var sim = new ClothSim(ClothGraph.Build(s.Mesh, ClothBuildOptions.Defaults)))
            using (var col = new ClothCollision())
            {
                sim.State.SetMaxDistance(100f);
                col.SetFloorPlane(0f);
                var st = sim.Step(col, prm, ClothLayout.Single, 300);
                ms = st.Ms / 300;
                excluded = sim.Graph.ExcludedPairs;
                return Penetrations(sim, prm.Thickness * 0.9f, out minDist);
            }
        }
        int on = Run(true, out float minOn, out double msOn);
        int off = Run(false, out float minOff, out double msOff);
        Check("with self-collision the nearest particle to a non-neighbour triangle is >= 0.75 x thickness", minOn >= 0.75f * 0.01f,
              $"nearest {G(minOn)} (thickness 0.01; bar 0.0075, the lead's ruling F4); against 0.9 x thickness: {on} closer than 0.009; rest-proximity pairs excluded {excluded}; {F(msOn, 3)} ms a step");
        Check("without it penetrations > 0 (present: the control)", off > 0, $"{off} closer than 0.009; nearest {G(minOff)}; {F(msOff, 3)} ms a step");
    }

    // ------------------------------------------------------------ EG8

    static (List<float3> v, List<int> idx) Tube(float radius, int around, int rings, float height, float top = 0f)
    {
        var v = new List<float3>();
        var idx = new List<int>();
        for (int r = 0; r < rings; r++)
            for (int a = 0; a < around; a++)
            {
                float t = 2f * math.PI * a / around;
                v.Add(new float3(radius * math.cos(t), top - height * r / (rings - 1), radius * math.sin(t)));
            }
        for (int r = 0; r + 1 < rings; r++)
            for (int a = 0; a < around; a++)
            {
                int p = r * around + a, q = r * around + (a + 1) % around, s = p + around, u = q + around;
                idx.AddRange(new[] { p, q, s, q, u, s });
            }
        return (v, idx);
    }

    static void EG8()
    {
        var prm = Quiet(ClothParams.Defaults);
        int around = 32, rings = 11;
        // the inner from y 0 to -1 (top ring pinned); the outer from -0.1 to -0.9 (free, max distance 0.05), so it stays over the inner
        ClothSim Make(float radius, bool pinTop)
        {
            var (v, idx) = pinTop ? Tube(radius, around, rings, 1f) : Tube(radius, around, rings - 2, 0.8f, -0.1f);
            using (var s = MakeSynth(v, idx))
            {
                var sim = new ClothSim(ClothGraph.Build(s.Mesh, ClothBuildOptions.Defaults));
                sim.State.SetMaxDistance(pinTop ? 0.1f : 0.05f);
                if (pinTop) for (int a = 0; a < around; a++) sim.State.SetMaxDistance(sim.Graph.RenderToParticle[a], 0f);
                return sim;
            }
        }
        var axis = ClothShape.MakeCapsule(new float3(0, 0.2f, 0), new float3(0, -1.2f, 0), 0.05f);
        string innerAlone;
        using (var inner = Make(0.5f, true))
        using (var col = new ClothCollision())
        {
            col.AddShape(axis);
            inner.Step(col, prm, ClothLayout.Single, 120);
            innerAlone = Sha(inner.State.X);
        }
        using (var inner = Make(0.5f, true))
        using (var outer = Make(0.495f, false))
        using (var colIn = new ClothCollision())
        using (var colOut = new ClothCollision())
        {
            colIn.AddShape(axis);
            colOut.AddShape(axis);
            // the outer starts inside the inner
            float startIn = 0f;
            for (int i = 0; i < outer.State.Count; i++) startIn = math.max(startIn, 0.5f - math.length(outer.State.X[i].xz));
            inner.Step(colIn, prm, ClothLayout.Single, 120);
            colOut.SetLayers(new[] { inner.Graph }, new[] { inner.State }, prm.LayerGap, prm.LayerDepth, 1);
            outer.Step(colOut, prm, ClothLayout.Single, 120);
            string innerWith = Sha(inner.State.X);
            // every outer particle against the inner surface: the signed distance along the outward (radial) side
            float worst = float.MaxValue;
            for (int i = 0; i < outer.State.Count; i++)
            {
                float3 q = outer.State.X[i];
                float best = float.MaxValue; float3 bp = default;
                foreach (var t in inner.Graph.Triangles)
                {
                    var p = ClothMath.ClosestOnTriangle(q, inner.State.X[t.x], inner.State.X[t.y], inner.State.X[t.z], out _);
                    float dd = math.distance(p, q);
                    if (dd < best) { best = dd; bp = p; }
                }
                float3 radial = math.normalize(new float3(bp.x, 0, bp.z));
                float signed = math.dot(q - bp, radial) >= 0f ? best : -best;
                worst = math.min(worst, signed);
            }
            Check("every outer particle ends >= layerGap outside the inner surface (present: the outer starts inside)", startIn > 0f && worst >= prm.LayerGap - 1e-4f,
                  $"the outer starts {G(startIn)} inside; the least outer distance {G(worst)} (gap {prm.LayerGap}, contact at gap + thickness {prm.LayerGap + prm.Thickness}); surface triangles {colOut.LayerTriangles.Length}, cell {G(colOut.LayerInfo[0])}");
            Check("the inner is not moved by the outer (bit-equal to a run without it)", innerWith == innerAlone, $"{innerWith.Substring(0, 16)} vs {innerAlone.Substring(0, 16)}");
            // the outward of the lower layer beside a foreign capsule (another character's, an obstacle's) just outside the inner: still from the axis
            using (var colF = new ClothCollision())
            {
                colF.AddShape(axis);
                colF.AddShape(ClothShape.MakeCapsule(new float3(0.56f, 0.2f, 0), new float3(0.56f, -1.2f, 0), 0.05f));
                colF.SetLayers(new[] { inner.Graph }, new[] { inner.State }, prm.LayerGap, prm.LayerDepth, 1);
                int inward = 0;
                for (int t = 0; t < colF.LayerTriangles.Length; t++)
                {
                    int3 f = colF.LayerTriangles[t];
                    float3 centre = (colF.LayerPositions[f.x] + colF.LayerPositions[f.y] + colF.LayerPositions[f.z]) / 3f;
                    if (!(math.dot(colF.LayerOutward[t], math.normalize(new float3(centre.x, 0, centre.z))) > 0f)) inward++;
                }
                Check("layer outward comes from the wearer's body only: every lower-layer triangle's outward points away from the axis even beside a foreign capsule",
                      colF.LayerTriangles.Length > 0 && inward == 0, $"{inward} of {colF.LayerTriangles.Length} triangles turned inward");
            }
        }
    }

    // ------------------------------------------------------------ EG9, EG10

    static void EG9()
    {
        int n = 11;
        var prm = Quiet(ClothParams.Defaults);
        using (var col = new ClothCollision())
        using (var sim = Hanging(n, 0.05f, prm, col, 0))
        {
            int steps = 0;
            while (steps < 2400 && sim.State.AsleepCount < sim.State.Count - n) { sim.Step(col, prm, ClothLayout.Single, 30); steps += 30; }
            int asleep = sim.State.AsleepCount;
            int mid = sim.Graph.RenderToParticle[n * (n / 2) + n / 2];
            var ring = new List<int>();
            for (int k = sim.Graph.RingStart[mid]; k < sim.Graph.RingStart[mid + 1]; k++) ring.Add(sim.Graph.Ring[k]);
            int ringAsleep = ring.Count(i => (sim.State.Flags[i] & ClothFlags.Asleep) != 0);
            Check("a settled sheet sleeps (present: asleep > 0)", asleep > 0, $"asleep {asleep} of {sim.State.Count - n} free after {steps} steps; the grabbed particle's ring asleep {ringAsleep} of {ring.Count}");
            float3 s0 = sim.State.X[mid];
            sim.Grabs.Add(3, sim.State, mid, 0.01f, 1e-6f);
            for (int k = 1; k <= 10; k++) { sim.Grabs.MoveTo(3, s0 + new float3(0, 0, 0.1f) * (k / 10f)); sim.Step(col, prm, ClothLayout.Single); }
            int ringAwake = ring.Count(i => (sim.State.Flags[i] & ClothFlags.Asleep) == 0);
            Check("a 0.1-unit grab wakes its neighbours", ringAwake == ring.Count, $"ring awake {ringAwake} of {ring.Count}; asleep now {sim.State.AsleepCount}");
        }
    }

    static void EG10()
    {
        int n = 11;
        var prm = Quiet(ClothParams.Defaults);
        using (var col = new ClothCollision())
        using (var sim = Hanging(n, 0.05f, prm, col, 0))
        {
            var s = new ClothSettle(sim, col, prm, 1200, ClothLayout.Single);
            s.Advance(0);
            Check("a hanging sheet's settle ends at the criterion", s.Ended && s.Settled && s.Steps < 1200, $"steps {s.Steps}, settled {s.Settled}, max move last 10 {G(s.MaxMoveLast10)}, asleep {sim.State.AsleepCount}");
        }
        using (var col = new ClothCollision())
        using (var sim = Hanging(n, 0.05f, prm, col, 0))
        {
            var s = new ClothSettle(sim, col, prm, 10, ClothLayout.Single);
            s.Advance(0);
            Check("with settleSteps 10 it ends at 10, settled false", s.Ended && !s.Settled && s.Steps == 10, $"steps {s.Steps}, settled {s.Settled}");
        }
    }

    // ------------------------------------------------------------ EC3-EC5

    static void EC3()
    {
        var prm = Quiet(ClothParams.Defaults);
        using (var field = FieldOf(BoxMesh(float3.zero, new float3(0.5f), quaternion.identity), 0.05f))
        using (var col = new ClothCollision())
        using (var sim = Particle(new float3(0.1f, 0.5f, 0.05f)))
        {
            col.AddField(field, float4x4.identity);
            AnchorsHere(sim);
            // a dragged particle: its anchor is outside the body (d 0.1), so it is pushed to the full contact distance
            sim.State.Anchor[0] = new float3(0.1f, 0.6f, 0.05f); sim.State.AnchorOut[0] = sim.State.Anchor[0];
            ClothSolver.ContactTargets(sim.State, col, prm);
            float d0 = FieldAt(field, sim.State.X[0]);
            sim.Step(col, prm, ClothLayout.Single);
            float d1 = FieldAt(field, sim.State.X[0]);
            float want = prm.SkinOffset + prm.ContactOffset;
            Check("a particle at d = 0 (its anchor outside) ends at d >= skinOffset + thickness / 2 - 1e-4 (present: pushed > 0)", d1 >= want - 1e-4f && d1 - d0 > 0f,
                  $"d {G(d0)} -> {G(d1)} (want {G(want)}; contact distance {G(sim.State.ContactTarget[0])})");
        }
        using (var field = FieldOf(BoxMesh(float3.zero, new float3(0.5f), quaternion.identity), 0.05f))
        using (var col = new ClothCollision())
        using (var sim = Particle(new float3(0.1f, 0.45f, 0.05f)))
        {
            col.AddField(field, float4x4.identity);
            AnchorsHere(sim);
            // the relative contact: the skin put the anchor 0.02 inside; the particle 0.05 inside is pushed out to the anchor's depth only
            sim.State.Anchor[0] = new float3(0.1f, 0.48f, 0.05f); sim.State.AnchorOut[0] = sim.State.Anchor[0];
            ClothSolver.ContactTargets(sim.State, col, prm);
            float da = FieldAt(field, sim.State.Anchor[0]);
            float d0 = FieldAt(field, sim.State.X[0]);
            sim.Step(col, prm, ClothLayout.Single, 10);
            float d1 = FieldAt(field, sim.State.X[0]);
            Check("relative contact: a particle inside goes to its anchor's depth, not further out (within 1e-3)", d0 < da && math.abs(d1 - da) <= 1e-3f && d1 < 0f,
                  $"anchor at d {G(da)}; particle d {G(d0)} -> {G(d1)} after 10 steps; contact distance {G(sim.State.ContactTarget[0])}");
        }
        quaternion q = quaternion.AxisAngle(new float3(0, 0, 1), math.radians(20f));
        using (var field = FieldOf(BoxMesh(float3.zero, new float3(0.5f), q), 0.05f))
        using (var col = new ClothCollision())
        using (var sim = Particle(math.mul(q, new float3(0.1f, 0.5f + 0.03f, 0.05f))))
        {
            col.AddField(field, float4x4.identity);
            AnchorsHere(sim);
            sim.Step(col, prm, ClothLayout.Single, 10);
            float3 a = sim.State.X[0];
            sim.Step(col, prm, ClothLayout.Single, 120);
            float moved = math.distance(sim.State.X[0], a);
            Check("with friction it does not slide on a still body (a 20 degree face, 120 steps)", moved < 1e-3f, $"moved {G(moved)}; d {G(FieldAt(field, sim.State.X[0]))}");
        }
    }

    static void EC4()
    {
        var prm = Quiet(ClothParams.Defaults);
        prm.GravityScale = 0f; prm.Damping = 0f; prm.Substeps = 1;
        double off = prm.ContactOffset;
        // hand computations in double
        double3 Sphere(double3 p, double3 c, double r) { double3 v = p - c; return c + v / math.length(v) * (r + off); }
        double3 Capsule(double3 p, double3 a, double3 b, double r)
        {
            double3 ab = b - a; double t = Math.Max(0, Math.Min(1, math.dot(p - a, ab) / math.dot(ab, ab)));
            double3 c = a + ab * t; double3 v = p - c; return c + v / math.length(v) * (r + off);
        }
        quaternion qb = quaternion.AxisAngle(new float3(0, 1, 0), math.radians(30f));
        var cases = new (string name, ClothShape s, float3 p, double3 want)[]
        {
            ("sphere", ClothShape.MakeSphere(float3.zero, 0.3f), new float3(0.1f, 0.2f, -0.05f), default),
            ("capsule", ClothShape.MakeCapsule(new float3(0, -0.2f, 0), new float3(0, 0.2f, 0), 0.1f), new float3(0.05f, 0.1f, 0.02f), default),
            ("box", ClothShape.MakeBox(float3.zero, qb, new float3(0.3f, 0.2f, 0.1f)), math.mul(qb, new float3(0.25f, 0.05f, 0.02f)), default),
        };
        cases[0].want = Sphere(D(cases[0].p), 0, 0.3);
        cases[1].want = Capsule(D(cases[1].p), new double3(0, -0.2, 0), new double3(0, 0.2, 0), 0.1);
        {
            // the box's nearest face from inside is +x (local): the point goes to x = 0.3 + offset in the box's frame
            var l = new double3(0.25, 0.05, 0.02);
            var lw = new double3(0.3 + off, l.y, l.z);
            var m = new double3x3(new float3x3(qb));
            cases[2].want = math.mul(m, lw);
        }
        foreach (var c in cases)
        {
            using (var sim = Particle(c.p))
            using (var col = new ClothCollision())
            {
                col.AddShape(c.s);
                AnchorsHere(sim);
                sim.Step(col, prm, ClothLayout.Single);
                double err = math.length(D(sim.State.X[0]) - c.want);
                float push = math.distance(sim.State.X[0], c.p);
                Check($"{c.name}: the contact against a hand computation within 1e-5 (present: pushed > 0)", err <= 1e-5 && push > 0f, $"pushed {G(push)}, error {err:E2}");
            }
        }
        // a box moving under a resting particle carries it by friction
        var prm2 = Quiet(ClothParams.Defaults);
        float3 bc = new float3(0f, -0.1f, 0f);
        var box = ClothShape.MakeBox(bc, quaternion.identity, new float3(1f, 0.1f, 1f));
        using (var sim = Particle(new float3(0f, prm2.ContactOffset, 0f)))
        using (var col = new ClothCollision())
        {
            col.AddShape(box);
            AnchorsHere(sim);
            sim.Step(col, prm2, ClothLayout.Single, 30);
            float3 start = sim.State.X[0];
            const float step = 0.001f;
            for (int k = 1; k <= 120; k++)
            {
                box = box.MovedTo(bc + new float3(step * k, 0, 0), quaternion.identity);
                col.Shapes[0] = box;
                sim.Step(col, prm2, ClothLayout.Single, 1, 1f / prm2.Substeps);
            }
            float carried = sim.State.X[0].x - start.x;
            Check("a moving box carries a resting particle by friction (>= 90 % of its 0.12-unit move)", carried >= 0.9f * 0.12f, $"carried {G(carried)}, height {G(sim.State.X[0].y)}");
        }
    }

    static void EC5()
    {
        var prm = Quiet(ClothParams.Defaults);
        int nx = 21, nz = 21;
        float cell = 0.1f;
        float2 origin = new float2(-1f, -1f);
        var h = new float[nx * nz];
        for (int k = 0; k < nz; k++)
            for (int i = 0; i < nx; i++)
            {
                float x = origin.x + i * cell, z = origin.y + k * cell;
                h[i + k * nx] = 0.1f * math.sin(x) * math.cos(z) + 0.05f * x;
            }
        double Height(double x, double z)
        {
            double gx = (x - origin.x) / cell, gz = (z - origin.y) / cell;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            double tx = gx - ix, tz = gz - iz;
            int b = ix + iz * nx;
            return (h[b] * (1 - tx) + h[b + 1] * tx) * (1 - tz) + (h[b + nx] * (1 - tx) + h[b + nx + 1] * tx) * tz;
        }
        using (var sim = Particle(new float3(0.13f, 0.7f, -0.21f)))
        using (var col = new ClothCollision())
        {
            col.SetFloor(origin, cell, new int2(nx, nz), h);
            AnchorsHere(sim);
            float y0 = sim.State.X[0].y;
            sim.Step(col, prm, ClothLayout.Single, 240);
            float3 x = sim.State.X[0];
            double want = Height(x.x, x.z) + prm.ContactOffset;
            double err = Math.Abs(x.y - want);
            Check("a particle falls to h(x, z) + thickness / 2 and rests (present: the fall > 0.5)", err <= 1e-4 && y0 - x.y > 0.5f && math.length(sim.State.V[0]) < 1e-3f,
                  $"fell {G(y0 - x.y)}; y {G(x.y)} against {G(want)} (error {err:E2}); speed {G(math.length(sim.State.V[0]))}");
        }
    }
}
