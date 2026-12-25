// ChainKernelTest.Run: the chain kernel on synthetic chains, fields and garments (no character): IM1 (the response fit), IM3 (a constant
// force's still offset), IM4 (the cone), IM8 (a zero-length segment), IL3 (lateral bits for any worker count), IL6 (coincident pairs
// dropped), IC3 (a skinned-field contact and friction), IW1 / IW2 (the wind off and its noise), IR1 (one process, the same state twice),
// and the kernel's own checks (the best-fit rotation, the garment contact).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Collections;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;

public static partial class ChainKernelTest
{
    const float Step = 1f / 60f;

    // ------------------------------------------------------------ a synthetic chain

    /// <summary>Strands hanging from roots (rest positions in the root frame), driven by a rigid motion of the frame.</summary>
    sealed class Synth : IDisposable
    {
        public ChainState S;
        public readonly List<float3> Rest = new List<float3>();
        public readonly List<int> Parent = new List<int>();
        public ChainCollision C = new ChainCollision();
        public ChainSettings Prm = ChainSettings.Defaults;
        public float Time;

        /// <summary>One strand: root at <paramref name="root"/>, <paramref name="n"/> particles below it at <paramref name="seg"/> along <paramref name="dir"/>.</summary>
        public Synth Strand(float3 root, int n, float seg, float3 dir)
        {
            int r = Rest.Count;
            Rest.Add(root); Parent.Add(-1);
            for (int i = 0; i < n; i++) { Rest.Add(root + dir * (seg * (i + 1))); Parent.Add(i == 0 ? r : Rest.Count - 2); }
            return this;
        }

        public Synth Build(ChainParams p)
        {
            S = new ChainState(Parent);
            for (int i = 0; i < S.Count; i++) S.Params[i] = p;
            Pose(quaternion.identity, float3.zero);
            S.Reset();
            return this;
        }

        public void Pose(quaternion q, float3 t)
        {
            for (int i = 0; i < S.Count; i++) { S.A[i] = math.rotate(q, Rest[i]) + t; S.Rot[i] = q; }
            for (int c = 0; c < S.ChainCount; c++) S.Owner[c] = S.A[S.ChainStart[c]];
        }

        /// <summary>One frame of k substeps.</summary>
        public ChainStepStats Frame(int k = 8, ClothWind wind = null)
        {
            Time += k * Prm.H;
            return ChainSolver.Step(S, Prm, C, wind, k, Time);
        }

        public void Dispose() { S?.Dispose(); C?.Dispose(); }
    }

    static ChainParams P(float d, float e, float s, float inert = 0f, float r = 0.05f) => ChainParams.Of(d, e, s, inert, r);

    // ------------------------------------------------------------ IM1

    static double EigErr(double2 m, double2 l)
    {
        double ml = math.length(m), ll = math.length(l);
        double em = ll > 1e-12 ? math.abs(ml - ll) / ll : ml;
        double am = math.atan2(m.y, m.x), al = math.atan2(l.y, l.x);
        double ea = math.abs(al) > 1e-9 ? math.abs(am - al) / math.abs(al) : math.abs(am);
        return math.max(em, ea);
    }

    static double PairErr(double2 m1, double2 m2, double2 l1, double2 l2)
    {
        // pair by modulus then angle
        double2[] M = { m1, m2 }, L = { l1, l2 };
        Array.Sort(M, (a, b) => math.length(a) != math.length(b) ? math.length(a).CompareTo(math.length(b)) : math.atan2(a.y, a.x).CompareTo(math.atan2(b.y, b.x)));
        Array.Sort(L, (a, b) => math.length(a) != math.length(b) ? math.length(a).CompareTo(math.length(b)) : math.atan2(a.y, a.x).CompareTo(math.atan2(b.y, b.x)));
        return math.max(EigErr(M[0], L[0]), EigErr(M[1], L[1]));
    }

    static void Headless_A_Fit() => Group("IM1", "the response fit: the n-substep map's 60-Hz eigenvalues against HS2's per-step ones", () =>
    {
        double[] grid = { 0.05, 0.2, 0.5, 0.9 };
        foreach (int n in new[] { 8, 4, 16 })
        {
            var de = new NativeArray<float2>(16, Allocator.TempJob);
            var sub = new NativeArray<double2>(16, Allocator.TempJob);
            var con = new NativeArray<double2>(16, Allocator.TempJob);
            try
            {
                int k = 0;
                foreach (var d in grid) foreach (var e in grid) de[k++] = new float2((float)d, (float)e);
                ChainSolver.Fit(de, n, Step, false, sub);
                ChainSolver.Fit(de, n, Step, true, con);
                double worst = 0, worstC = 0;
                var cells = new List<string>();
                for (int i = 0; i < 16; i++)
                {
                    double d = de[i].x, e = de[i].y;
                    ChainFit.Hs2Eigen(d, e, out var l1, out var l2);
                    ChainFit.StepEigen(sub[i].x, sub[i].y, n, Step, out var s1, out var s2);
                    ChainFit.StepEigen(con[i].x, con[i].y, n, Step, out var c1, out var c2);
                    double es = PairErr(s1, s2, l1, l2), ec = PairErr(c1, c2, l1, l2);
                    worst = math.max(worst, es); worstC = math.max(worstC, ec);
                    cells.Add($"({F(d, 2)},{F(e, 2)}) sub {F(100 * es, 3)} % cont {F(100 * ec, 1)} %");
                }
                // the per-step mapping (Bs): alpha = dt^2 (1 - e)/e, D = (1 - d)^(1/n)
                double bd = 0.2, be = 0.3;
                ChainFit.Hs2Eigen(bd, be, out var bl1, out var bl2);
                ChainFit.StepEigen(Step * Step * (1 - be) / be, math.pow(1 - bd, 1.0 / n), n, Step, out var b1, out var b2);
                double eb = PairErr(b1, b2, bl1, bl2);
                // the edges
                ChainFit.Substep(0.2, 0.0, n, Step, out double a0, out double d0);
                ChainFit.Substep(0.2, 0.999, n, Step, out double a1, out double d1);
                ChainFit.Substep(0.999, 0.5, n, Step, out double a2, out double d2);
                ChainFit.Hs2Eigen(1.0, 0.5, out var el1, out var el2);
                ChainFit.StepEigen(a2, d2, n, Step, out var em1, out var em2);
                double edgeErr = math.max(math.abs(math.length(em1) - math.length(el1)) + math.abs(math.length(em2) - math.length(el2)), 0);
                ChainFit.Hs2Eigen(0.999, 0.5, out var en1, out var en2);
                double edgeNear = math.abs(math.length(em1) - math.length(en1)) + math.abs(math.length(em2) - math.length(en2));
                Info($"n {n}: " + string.Join("; ", cells));
                Check($"IM1 n {n}: Substep within 2 % (modulus and angle) on all 16 (d, e); Continuous printed; Bs > 10 % at (0.2, 0.3); edges e 0 -> no target, e 0.999 -> hard, d 0.999 -> D 0",
                      worst <= 0.02 && eb > 0.10 && a0 == -1.0 && a1 == 0.0 && d2 == 0.0 && edgeErr < 1e-6,
                      $"Substep worst {F(100 * worst, 4)} %, Continuous worst {F(100 * worstC, 2)} %, Bs at (0.2, 0.3) {F(100 * eb, 2)} %; e 0: alpha {a0} D {F(d0, 6)}; e 0.999: alpha {a1}; d 0.999: D {d2}, |eig| against HS2 at d 1 {G(edgeErr)} (at d 0.999 {G(edgeNear)}: the edge rule)");
            }
            finally { de.Dispose(); sub.Dispose(); con.Dispose(); }
        }
    });

    // ------------------------------------------------------------ IM3

    /// <summary>A single particle under a constant HS2 force F with the length kind off (the offset alone): its offset from the target after
    /// 600 frames (or where it fell asleep), the root at y <paramref name="height"/>; sleep on or off (SleepSubsteps 0).</summary>
    static float3 StillOffset(float d, float e, float3 F3, float gravityScale, float height, bool sleep, out bool asleep)
    {
        using var s = new Synth().Strand(new float3(0, height, 0), 1, 1f, new float3(0, -1, 0));
        var p = P(d, e, 0f); p.GravityScale = gravityScale;
        s.Build(p);
        s.S.Roots[0] = ChainRootValues.Of(float3.zero, F3, float3.zero, 1f);
        s.S.ValuesChanged();
        s.Prm.KindsOff = 1 << (ChainKinds.Length - ChainKinds.Target);   // the length kind off: the offset alone
        s.Prm.CollideBody = s.Prm.CollideClothes = false;
        if (!sleep) s.Prm.SleepSubsteps = 0;
        for (int f = 0; f < 600; f++) s.Frame();
        asleep = s.S.Asleep;
        return s.S.X[1] - s.S.A[1];
    }

    static void Headless_B_Force() => Group("IM3", "a constant force: a single particle's still offset F (1 - e)/e (the sleep off; IM3s with it on)", () =>
    {
        float3 F3 = new float3(0.02f, -0.01f, 0.005f);
        foreach (float e in new[] { 0.1f, 0.5f, 0.9f })
        {
            float3 want = F3 * (1f - e) / e;
            float3 got = StillOffset(0.2f, e, F3, 1f, 0f, false, out _);
            float3 high = StillOffset(0.2f, e, F3, 1f, 10f, false, out _);
            ChainFit.Substep(0.2, e, 8, Step, out double alpha, out _);
            double fk = (1.0 / alpha) * (1 - e) / e;
            float3 without = StillOffset(0.2f, e, F3, (float)(1.0 / fk), 0f, false, out _);   // f_i = 1: the force not scaled
            float err = math.length(got - want), errHigh = math.length(high - want);
            float ratio = math.length(want) / math.max(1e-12f, math.length(without));
            Check($"IM3 e {e}: the still offset F (1 - e)/e within 1e-4, the root at the origin, the sleep off (control: without f_i the offset differs by > 10 x); at y 10 printed, not judged",
                  err <= 1e-4f && ratio > 10f,
                  $"origin: offset {V(got, 6)} want {V(want, 6)}, |error| {G(err)}; without f_i {V(without, 7)} (x {F(ratio, 1)}); root at y 10: |error| {G(errHigh)} (float32 ulp at 10 units 9.5e-7)");
        }
        // IM3s (the lead's ruling of 14:3x): the sleep on (7.1's rule: < 1e-5 for 30 substeps): the shortfall of the asleep position from the
        // still offset over the census's p10 / p50 / p90 values; WARN above 0.01 units; the control: the sleep off < 1e-4 for the same values
        current = "IM3s";
        float worst = 0f; string at = "";
        bool controlOk = true; string controlWorst = "";
        float controlRatio = 0f;
        var floor = new List<string>();
        var table = new System.Text.StringBuilder();
        foreach (float e in new[] { 0.016f, 0.061f, 0.1f, 0.5f })
            foreach (float d in new[] { 0.1f, 0.2f, 0.629f })
            {
                float3 want = F3 * (1f - e) / e;
                float on = math.length(StillOffset(d, e, F3, 1f, 0f, true, out bool slept) - want);
                float off = math.length(StillOffset(d, e, F3, 1f, 0f, false, out _) - want);
                table.Append($"(d {d}, e {e}): {G(on)}{(slept ? "" : " awake")} / off {G(off)}; ");
                if (on > worst) { worst = on; at = $"(d {d}, e {e})"; }
                // the control (the lead's ruling of 14:5x): the sleep off within max(1e-4, 1e-3 x the offset)
                float allowed = math.max(1e-4f, 1e-3f * math.length(want));
                if (off > allowed) controlOk = false;
                if (off / allowed > controlRatio) { controlRatio = off / allowed; controlWorst = $"{G(off)} of {G(allowed)} at (d {d}, e {e})"; }
                if (off > on) floor.Add($"(d {d}, e {e})");
            }
        Info("IM3s the shortfall of the asleep position from the still offset (sleep on / off): " + table);
        if (worst > 0.01f) Warn($"IM3s the shortfall with the sleep on exceeds 0.01 units: {G(worst)} at {at}");
        Check($"IM3s reported: the worst shortfall with the sleep on {G(worst)} at {at} (WARN above 0.01); the control: the sleep off within max(1e-4, 1e-3 x the offset) for the same values",
              controlOk, $"sleep off: the nearest the allowance {controlWorst}; where the sleep off is farther than the sleep on (the float32 floor at that pull rate, not the sleep): {(floor.Count == 0 ? "none" : string.Join(", ", floor))}");
    });

    // ------------------------------------------------------------ IM4

    static void Headless_C_Cone() => Group("IM4", "the cone: a particle pushed outside ends on the cone of theta = 2 asin(1 - s)", () =>
    {
        foreach (float st in new[] { 0.2f, 0.5f, 0.8f })
        {
            using var s = new Synth().Strand(new float3(0, 10, 0), 1, 1f, new float3(0, -1, 0));
            s.Build(P(0.999f, 0f, st));   // no target, the velocity dropped: the cone and the length alone
            s.Prm.CollideBody = s.Prm.CollideClothes = false;
            // pushed sideways theta + 20 degrees from its rest direction
            float theta = 2f * math.asin(1f - st);
            float ang = theta + math.radians(20f);
            s.S.X[1] = s.S.A[0] + new float3(math.sin(ang), -math.cos(ang), 0f);
            s.S.P[1] = s.S.X[1];
            float push = math.distance(s.S.X[1], s.S.A[1]) - 2f * math.sin(theta * 0.5f);
            for (int f = 0; f < 60; f++) s.Frame();
            float3 a = math.normalize(s.S.X[1] - s.S.X[0]), b = math.normalize(s.S.A[1] - s.S.A[0]);
            float phi = math.acos(math.clamp(math.dot(a, b), -1f, 1f));
            float rho = 2f * math.sin(theta * 0.5f);
            float coneErr = math.abs(math.distance(s.S.X[1], s.S.A[1]) - rho);
            float lenErr = math.abs(math.distance(s.S.X[1], s.S.X[0]) - 1f);
            Check($"IM4 s {st}: on the cone of theta {F(math.degrees(theta), 2)} deg: | |x - t| - rho | <= 1e-6 and the length kept (control: the push beyond the cone > 0.1)",
                  coneErr <= 1e-6f && lenErr <= 1e-6f && push > 0.1f,
                  $"| |x - t| - rho | {G(coneErr)}, angle {F(math.degrees(phi), 6)} deg, length error {G(lenErr)}, push {F(push, 3)}");
        }
    });

    // ------------------------------------------------------------ IM8

    static void Headless_D_Degenerate() => Group("IM8", "a zero-length segment's particle sits on its target", () =>
    {
        // a strand whose second segment has length 0 (two particles at one point), swung by a sideways motion
        var sy = new Synth();
        sy.Rest.Add(new float3(0, 10, 0)); sy.Parent.Add(-1);
        sy.Rest.Add(new float3(0, 9, 0)); sy.Parent.Add(0);
        sy.Rest.Add(new float3(0, 9, 0)); sy.Parent.Add(1);
        sy.Rest.Add(new float3(0, 8, 0)); sy.Parent.Add(2);
        using var s = sy.Build(P(0.1f, 0.05f, 0.1f));
        s.Prm.CollideBody = s.Prm.CollideClothes = false;
        float worst = 0f, swing = 0f;
        int degenerate = 0;
        for (int f = 0; f < 120; f++)
        {
            float t = f / 60f;
            s.Pose(quaternion.identity, new float3(math.sin(t * 6f), 0, 0));
            s.Frame();
            float3 tgt = s.S.X[1] + math.rotate(s.S.Rot[1], s.S.Q[2]);
            worst = math.max(worst, math.distance(s.S.X[2], tgt));
            swing = math.max(swing, math.distance(s.S.X[3], s.S.A[3]));
        }
        for (int i = 0; i < s.S.Count; i++) if (s.S.Parent[i] >= 0 && s.S.Len[i] < 1e-4f) degenerate++;
        Check("IM8 the zero-length segment's particle on its target within 1e-6 (degenerate particles counted; the census sample p_acs_ear_cristal1 is ChainBench's)",
              worst <= 1e-6f && degenerate == 1 && swing > 0.05f, $"worst |x - t| {G(worst)}, degenerate {degenerate}, the strand swung {F(swing, 3)}");
    });

    // ------------------------------------------------------------ IL3, IL6

    static Synth Fan(int strands, float spread, ChainParams p)
    {
        var s = new Synth();
        for (int k = 0; k < strands; k++)
        {
            float a = 2f * math.PI * k / strands;
            s.Strand(new float3(math.cos(a) * spread, 10, math.sin(a) * spread), 5, 0.6f, new float3(0, -1, 0));
        }
        s.Build(p);
        var pairs = new List<int2>();
        int per = 6;
        for (int k = 0; k < strands; k++)
        {
            int m = (k + 1) % strands;
            for (int d = 1; d < per; d++) pairs.Add(new int2(k * per + d, m * per + d));
        }
        s.S.SetPairs(pairs);
        return s;
    }

    static void Headless_E_Lateral() => Group("IL3", "lateral corrections: workers 1 and 8 give equal bits; coincident pairs dropped (IL6)", () =>
    {
        int workers = JobsUtility.JobWorkerCount;
        string Run(int w, out int pairs, out float moved)
        {
            JobsUtility.JobWorkerCount = math.min(w, JobsUtility.JobWorkerMaximumCount);
            using var s = Fan(8, 0.5f, P(0.2f, 0.05f, 0.1f));
            s.Prm.CollideBody = s.Prm.CollideClothes = false;
            s.C.AddShape(ClothShape.MakeSphere(new float3(0, 8.5f, 0), 0.3f));
            pairs = s.S.Pairs.Length;
            moved = 0f;
            for (int f = 0; f < 240; f++)
            {
                // the sphere pushes out through the fan
                float r = math.min(1.2f, 0.3f + f * 0.01f);
                s.C.Shapes[0] = ClothShape.MakeSphere(new float3(0, 8.5f, 0), r);
                s.Pose(quaternion.identity, new float3(0.3f * math.sin(f / 20f), 0, 0));
                s.Frame();
            }
            for (int i = 0; i < s.S.Count; i++) moved = math.max(moved, math.distance(s.S.X[i], s.S.A[i]));
            return Sha(s.S.X);
        }
        try
        {
            string h1 = Run(1, out int p1, out float m1), h8 = Run(8, out int p8, out float m8);
            Check("IL3 workers 1 and 8: the particles' bits equal (control: pairs > 0, the push moved the strands > 0.05)", h1 == h8 && p1 > 0 && m1 > 0.05f,
                  $"sha {h1} / {h8}; pairs {p1}; moved {F(m1, 3)}");
        }
        finally { JobsUtility.JobWorkerCount = workers; }
        current = "IL6";
        using (var s = new Synth().Strand(new float3(0, 10, 0), 3, 0.5f, new float3(0, -1, 0)).Strand(new float3(0.01f, 10, 0), 3, 0.5f, new float3(0, -1, 0)).Strand(new float3(0.5f, 10, 0), 3, 0.5f, new float3(0, -1, 0)))
        {
            s.Build(P(0.2f, 0.1f, 0.1f));
            var pairs = new List<int2> { new int2(1, 5), new int2(2, 6), new int2(3, 7), new int2(1, 9), new int2(2, 10), new int2(3, 11) };
            int kept = s.S.SetPairs(pairs);
            bool coincidentKept = false;
            for (int k = 0; k < s.S.Pairs.Length; k++) { var pr = s.S.Pairs[k]; if (math.distance(s.S.A[pr.x], s.S.A[pr.y]) < 0.02f) coincidentKept = true; }
            Check("IL6 coincident pairs (rest < 0.02) dropped (control: the three coincident pairs were given; the census sample is ChainBench's)", !coincidentKept && kept == 3,
                  $"given {pairs.Count} (3 at 0.01 apart), kept {kept}");
        }
    });

    // ------------------------------------------------------------ IC3

    /// <summary>A box mesh as a one-bone skinned field part (identity bind; its skin matrix places it).</summary>
    static SkinnedField BoxField(float3 c, float3 h, out List<IDisposable> owned)
    {
        owned = new List<IDisposable>();
        var (v, idx) = BoxMeshK(c, h, quaternion.identity, 10);
        var part = new BodyFieldPart
        {
            Vertices = new NativeArray<float3>(v.ToArray(), Allocator.TempJob),
            Indices = new NativeArray<int>(idx.ToArray(), Allocator.TempJob),
            BoneIndex = new NativeArray<int4>(v.Count, Allocator.TempJob),
            BoneWeight = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), v.Count).ToArray(), Allocator.TempJob),
        };
        try { return SkinnedField.Bake(part, 0.05f); }
        finally { part.Vertices.Dispose(); part.Indices.Dispose(); part.BoneIndex.Dispose(); part.BoneWeight.Dispose(); }
    }

    static (List<float3> v, List<int> idx) BoxMeshK(float3 c, float3 h, quaternion q, int div)
    {
        var v = new List<float3>();
        var idx = new List<int>();
        void Face(float3 n, float3 u, float3 w)
        {
            int start = v.Count;
            for (int j = 0; j <= div; j++)
                for (int i = 0; i <= div; i++)
                {
                    float su = -1f + 2f * i / div, sw = -1f + 2f * j / div;
                    v.Add(c + math.mul(q, (n + u * su + w * sw) * h));
                }
            for (int j = 0; j < div; j++)
                for (int i = 0; i < div; i++)
                {
                    int a = start + j * (div + 1) + i, b = a + 1, d0 = a + div + 1, e = d0 + 1;
                    idx.AddRange(new[] { a, b, e, a, e, d0 });
                }
        }
        Face(new float3(1, 0, 0), new float3(0, 1, 0), new float3(0, 0, 1));
        Face(new float3(-1, 0, 0), new float3(0, 0, 1), new float3(0, 1, 0));
        Face(new float3(0, 1, 0), new float3(0, 0, 1), new float3(1, 0, 0));
        Face(new float3(0, -1, 0), new float3(1, 0, 0), new float3(0, 0, 1));
        Face(new float3(0, 0, 1), new float3(1, 0, 0), new float3(0, 1, 0));
        Face(new float3(0, 0, -1), new float3(0, 1, 0), new float3(1, 0, 0));
        return (v, idx);
    }

    static void SetSkin1(SkinnedField f, float4x4 m, bool jump = false)
    {
        var a = new NativeArray<float4x4>(new[] { m }, Allocator.TempJob);
        try { f.SetSkin(a, jump); } finally { a.Dispose(); }
    }

    static void Headless_F_Contact() => Group("IC3", "the skinned field's contact: a particle 0.05 inside ends at d >= r - 1e-4; friction holds a resting particle", () =>
    {
        using var box = BoxField(float3.zero, new float3(1f, 1f, 1f), out _);
        // the box's bone moved and turned: the field follows its skin matrix
        var place = float4x4.TRS(new float3(3f, 2f, -1f), quaternion.EulerXYZ(0.3f, 0.5f, 0.1f), new float3(1f));
        SetSkin1(box, place, true);
        float3 topOut = math.transform(place, new float3(0f, 1f, 0f));
        float3 up = math.rotate(place, new float3(0f, 1f, 0f));
        using (var s = new Synth().Strand(topOut + up * 1.5f, 1, 1.5f - (-0.05f), -up))
        {
            s.Build(P(0.999f, 0f, 0f, 0f, 0.05f));
            s.Prm.KindsOff = (1 << (ChainKinds.Length - ChainKinds.Target)) | (1 << (ChainKinds.Cone - ChainKinds.Target));
            s.Prm.CollideClothes = false;
            s.C.AddBody(box);
            // placed 0.05 inside the top face
            float3 inside = topOut - up * 0.05f;
            s.S.X[1] = inside; s.S.P[1] = inside;
            s.Frame(1);
            var pts = new NativeArray<float3>(new[] { s.S.X[1] }, Allocator.TempJob);
            var nodes = new NativeArray<int>(new[] { -1 }, Allocator.TempJob);
            var d = new NativeArray<float>(1, Allocator.TempJob); var n = new NativeArray<float3>(1, Allocator.TempJob); var m = new NativeArray<float3>(1, Allocator.TempJob); var ok = new NativeArray<byte>(1, Allocator.TempJob);
            try
            {
                box.Query(pts, nodes, d, n, m, ok);
                float r = s.S.Radius[1];
                Check("IC3 a particle placed 0.05 inside a moved and turned skinned box ends at d >= r - 1e-4 in one substep (control: pushed > 0)",
                      ok[0] != 0 && d[0] >= r - 1e-4f && math.distance(s.S.X[1], inside) > 0f, $"d {F(d[0], 6)}, r {F(r, 4)}, pushed {F(math.distance(s.S.X[1], inside), 4)}, contacts {s.S.Contacts}");
            }
            finally { pts.Dispose(); nodes.Dispose(); d.Dispose(); n.Dispose(); m.Dispose(); ok.Dispose(); }
        }
        // friction: a free particle (no kind, sag gravity) resting on the box's top tilted 20 degrees about z (tan 20 = 0.36 < 0.7)
        var tilt = float4x4.TRS(float3.zero, quaternion.RotateZ(math.radians(20f)), new float3(1f));
        SetSkin1(box, tilt, true);
        float3 top = math.transform(tilt, new float3(0f, 1.06f, 0f));
        using (var s = new Synth().Strand(top + new float3(0, 3, 0), 1, 1f, new float3(0, -1, 0)))
        {
            s.Build(P(0.1f, 0f, 0f, 0f, 0.05f));
            s.Prm.KindsOff = 0xF;
            s.Prm.Sag = 0.1f;
            s.Prm.CollideClothes = false;
            s.C.AddBody(box);
            s.S.X[1] = top; s.S.P[1] = top; s.S.V[1] = float3.zero;
            for (int f = 0; f < 30; f++) s.Frame();
            float3 rest = s.S.X[1];
            for (int f = 0; f < 60; f++) s.Frame();
            float drift = math.distance(s.S.X[1], rest);
            // the control: the same on a 50-degree slope (tan 50 = 1.19 > 0.7) slides
            var steep = float4x4.TRS(float3.zero, quaternion.RotateZ(math.radians(50f)), new float3(1f));
            SetSkin1(box, steep, true);
            s.C.Clear(); s.C.AddBody(box);
            float3 top2 = math.transform(steep, new float3(0f, 1.06f, 0f));
            s.S.X[1] = top2; s.S.P[1] = top2; s.S.V[1] = float3.zero;
            s.S.Wake();
            for (int f = 0; f < 30; f++) s.Frame();
            float slid = math.distance(s.S.X[1], top2);
            Check("IC3 friction holds a resting particle on a 20-degree slope: drift over 60 frames <= 1e-4 (control: on 50 degrees it slides > 0.05)",
                  drift <= 1e-4f && slid > 0.05f, $"drift {G(drift)}, slid {F(slid, 3)}");
        }
    });

    // ------------------------------------------------------------ IW1, IW2

    static void Headless_G_Wind() => Group("IW1", "wind speed 0 is bit-equal to no wind; the noise by its seed (IW2)", () =>
    {
        string Run(ClothWind w, out float tip)
        {
            using var s = Fan(6, 0.4f, P(0.2f, 0.05f, 0.1f));
            s.Prm.CollideBody = s.Prm.CollideClothes = false;
            for (int f = 0; f < 120; f++) { s.Pose(quaternion.RotateY(0.3f * math.sin(f / 15f)), float3.zero); s.Frame(8, w); }
            tip = 0f;
            for (int i = 0; i < s.S.Count; i++) tip = math.max(tip, math.distance(s.S.X[i], s.S.A[i]));
            return Sha(s.S.X);
        }
        using var w0 = new ClothWind();
        var v0 = ClothWindValues.Defaults; v0.Speed = 0f; w0.Set(v0);
        using var w30 = new ClothWind();
        var v30 = ClothWindValues.Defaults; v30.Speed = 30f; v30.Yaw = 90f; w30.Set(v30);
        string a = Run(null, out float t0), b = Run(w0, out _), c = Run(w30, out float t30);
        Check("IW1 speed 0 bit-equal to no wind (control: speed 30 moves the tips > 0.05 more)", a == b && a != c && t30 - t0 > 0.05f, $"sha none {a}, speed 0 {b}, speed 30 {c}; tip deviation {F(t0, 3)} -> {F(t30, 3)}");
        current = "IW2";
        var pts = new NativeArray<float3>(1000, Allocator.TempJob);
        var o1 = new NativeArray<float3>(1000, Allocator.TempJob); var o2 = new NativeArray<float3>(1000, Allocator.TempJob); var o3 = new NativeArray<float3>(1000, Allocator.TempJob);
        try
        {
            for (int i = 0; i < 1000; i++) pts[i] = new float3((i % 10) * 0.7f - 3f, (i / 10 % 10) * 0.9f, (i / 100) * 1.3f - 6f);
            using var wa = new ClothWind(); using var wb = new ClothWind(); using var wc = new ClothWind();
            var v = ClothWindValues.Defaults; v.Speed = 30f; v.Turbulence = 0.5f; v.Gust = 0.5f; v.Seed = 7;
            wa.Set(v); wb.Set(v); v.Seed = 8; wc.Set(v);
            wa.Sample(pts, 3.25f, o1); wb.Sample(pts, 3.25f, o2); wc.Sample(pts, 3.25f, o3);
            float spread = 0f;
            for (int i = 0; i < 1000; i++) spread = math.max(spread, math.distance(o1[i], o1[0]));
            Check("IW2 the same seed gives equal bits, another seed differs (the field varies over the points)", Sha(o1) == Sha(o2) && Sha(o1) != Sha(o3) && spread > 1f,
                  $"seed 7 {Sha(o1)} / {Sha(o2)}, seed 8 {Sha(o3)}; spread {F(spread, 2)} units/s");
        }
        finally { pts.Dispose(); o1.Dispose(); o2.Dispose(); o3.Dispose(); }
    });

    // ------------------------------------------------------------ IR1

    static void Headless_H_Repeat() => Group("IR1", "one process: 600 steps twice from the same state give equal bits", () =>
    {
        using var box = BoxField(new float3(0f, 7f, 0f), new float3(1.2f, 1f, 0.6f), out _);
        string Run(out float moved, out int contacts)
        {
            using var s = Fan(8, 0.5f, P(0.2f, 0.05f, 0.1f, 0.5f, 0.1f));
            using var wind = new ClothWind();
            var v = ClothWindValues.Defaults; v.Speed = 20f; v.Yaw = 30f; wind.Set(v);
            moved = 0f; contacts = 0;
            for (int f = 0; f < 600; f++)
            {
                float t = f / 60f;
                SetSkin1(box, float4x4.Translate(new float3(0.4f * math.sin(t * 2f), 0, 0)), f == 0);
                s.C.Clear(); s.C.AddBody(box);
                s.Pose(quaternion.RotateY(0.5f * math.sin(t * 3f)), new float3(0, 0.2f * math.sin(t * 5f), 0));
                s.Frame(8, wind);
                contacts += s.S.Contacts;
                for (int i = 0; i < s.S.Count; i++) moved = math.max(moved, math.distance(s.S.X[i], s.S.A[i]));
            }
            return Sha(s.S.X) + Sha(s.S.V);
        }
        string a = Run(out float m1, out int c1), b = Run(out _, out _);
        Check("IR1 the same state and steps twice: particles and velocities bit-equal (control: the chain moves > 0.05, contacts > 0)", a == b && m1 > 0.05f && c1 > 0,
              $"{a} / {b}; moved {F(m1, 3)}, contacts {c1}");
    });

    // ------------------------------------------------------------ the kernel's own: the best-fit rotation, the garment contact, the carry

    static void Headless_I_BestFit() => Group("KB", "the best-fit rotation (Kabsch in Horn's form, 16 power iterations)", () =>
    {
        var rnd = new Unity.Mathematics.Random(0x74);
        float worstExact = 0f; bool optimal = true; int cases = 0;
        for (int c = 0; c < 50; c++)
        {
            int k = 2 + c % 3;
            var cur = new NativeArray<float3>(k, Allocator.TempJob); var want = new NativeArray<float3>(k, Allocator.TempJob); var w = new NativeArray<float>(k, Allocator.TempJob);
            try
            {
                quaternion R = math.normalize(new quaternion(rnd.NextFloat4(-1f, 1f)));
                bool noisy = c >= 25;
                for (int i = 0; i < k; i++) { cur[i] = rnd.NextFloat3(-1f, 1f); want[i] = math.rotate(R, cur[i]) + (noisy ? rnd.NextFloat3(-0.2f, 0.2f) : float3.zero); w[i] = rnd.NextFloat(0.2f, 2f); }
                quaternion start = ClothMath.FromTo(math.normalize(cur[0]), math.normalize(want[0]));
                quaternion q = ChainSolver.BestFit(cur, want, w, start);
                float Res(quaternion r) { float s = 0f; for (int i = 0; i < k; i++) s += w[i] * math.distancesq(math.rotate(r, cur[i]), want[i]); return s; }
                if (!noisy) worstExact = math.max(worstExact, math.sqrt(Res(q)));
                float r0 = Res(q);
                foreach (var ax in new[] { new float3(1, 0, 0), new float3(0, 1, 0), new float3(0, 0, 1) })
                    foreach (float da in new[] { -1e-2f, 1e-2f })
                        if (Res(math.mul(quaternion.AxisAngle(ax, da), q)) < r0 - 1e-5f) optimal = false;
                cases++;
            }
            finally { cur.Dispose(); want.Dispose(); w.Dispose(); }
        }
        Check("the best-fit rotation recovers an exact rotation (residual <= 1e-4) and no nearby turn lowers a noisy residual", worstExact <= 1e-4f && optimal && cases == 50,
              $"{cases} cases; exact residual worst {G(worstExact)}; optimal {optimal}");
    });

    static void Headless_J_Garment() => Group("KG", "the garment surface: skinned, oriented by the field, a one-sided contact, a particle left inside is counted", () =>
    {
        // a body box and a garment: a sheet 0.15 above its top (two bones: the sheet moves with bone 1)
        using var box = BoxField(float3.zero, new float3(1f, 1f, 1f), out _);
        SetSkin1(box, float4x4.identity, true);
        using var g = new GarmentSurface();
        var (sv, sidx) = Sheet(21, 21, 0.1f, new float3(-1f, 1.15f, -1f), new float3(1, 0, 0), new float3(0, 0, 1));
        var v = new NativeArray<float3>(sv.ToArray(), Allocator.TempJob);
        var ind = new NativeArray<int>(sidx.ToArray(), Allocator.TempJob);
        var bi = new NativeArray<int4>(Enumerable.Repeat(new int4(1, 0, 0, 0), sv.Count).ToArray(), Allocator.TempJob);
        var bw = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), sv.Count).ToArray(), Allocator.TempJob);
        var skin = new NativeArray<float4x4>(new[] { float4x4.identity, float4x4.Translate(new float3(0, 0.05f, 0)) }, Allocator.TempJob);
        try
        {
            int slot = g.Add(v, ind, bi, bw, 2);
            g.SetSkin(slot, skin);
            g.Update(0.3f);
            g.Orient(new[] { box });
            g.Update(0.3f);
            int oriented = g.Oriented(slot);
            float3 p0 = g.Position(slot, 0);
            // a strand above, its tip pushed just under the sheet: out to r + gap on the outer side
            using var s = new Synth().Strand(new float3(0.03f, 3f, 0.03f), 1, 1.75f, new float3(0, -1, 0));
            s.Build(P(0.999f, 0f, 0f, 0f, 0.02f));
            s.Prm.KindsOff = 0xF;
            s.Prm.CollideBody = false;
            s.C.Garments = g;
            float sheetY = 1.2f;
            s.S.X[1] = new float3(0.03f, sheetY - 0.02f, 0.03f); s.S.P[1] = new float3(0.03f, sheetY + 0.01f, 0.03f);
            s.Frame(1);
            float after = s.S.X[1].y - sheetY;
            // began 0.08 inside: left there and counted
            s.S.X[1] = new float3(0.03f, sheetY - 0.08f, 0.03f); s.S.P[1] = s.S.X[1]; s.S.V[1] = float3.zero;
            s.Frame(1);
            float left = s.S.X[1].y - sheetY;
            int inside = s.S.InsideGarment;
            // another slot's garment is not met when the mask leaves it out
            s.Prm.GarmentMask = ~(1UL << slot);
            s.S.X[1] = new float3(0.03f, sheetY - 0.02f, 0.03f); s.S.P[1] = new float3(0.03f, sheetY + 0.01f, 0.03f);
            s.Frame(1);
            float masked = s.S.X[1].y - sheetY;
            Check("the sheet skinned by its bone (+0.05), every triangle oriented away from the body box, a particle 0.02 under it out at r + gap (0.03), one that began 0.08 inside left and counted, a masked garment not met",
                  math.abs(p0.y - 1.2f) < 1e-6f && oriented == g.Triangles && math.abs(after - 0.03f) < 1e-4f && left < -0.05f && inside == 1 && masked < 0f,
                  $"vertex 0 y {F(p0.y, 6)}; oriented {oriented}/{g.Triangles}; after {F(after, 5)}; left {F(left, 4)} (inside count {inside}); masked {F(masked, 4)}");
        }
        finally { v.Dispose(); ind.Dispose(); bi.Dispose(); bw.Dispose(); skin.Dispose(); }

        // the culling's cell-bounds prefilter keeps the same triangles and hash as every cell of the range (a moving sheet, points over a corner)
        {
            var (sv2, sidx2) = Sheet(41, 41, 0.05f, new float3(-1f, 0f, -1f), new float3(1, 0, 0), new float3(0, 0, 1));
            var v2 = new NativeArray<float3>(sv2.ToArray(), Allocator.TempJob);
            var ind2 = new NativeArray<int>(sidx2.ToArray(), Allocator.TempJob);
            var bi2 = new NativeArray<int4>(Enumerable.Repeat(new int4(0, 0, 0, 0), sv2.Count).ToArray(), Allocator.TempJob);
            var bw2 = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), sv2.Count).ToArray(), Allocator.TempJob);
            var sk = new NativeArray<float4x4>(1, Allocator.TempJob);
            var pts = new NativeArray<float3>(12, Allocator.TempJob);
            using var ga = new GarmentSurface();
            using var gb = new GarmentSurface { CellBoundsCull = false };
            try
            {
                int sa = ga.Add(v2, ind2, bi2, bw2, 1), sb = gb.Add(v2, ind2, bi2, bw2, 1);
                bool same = true; int keptMin = int.MaxValue, keptMax = 0;
                for (int f = 0; f < 12; f++)
                {
                    sk[0] = float4x4.Translate(new float3(0.03f * f, 0.01f * f, 0f));
                    ga.SetSkin(sa, sk); gb.SetSkin(sb, sk);
                    for (int q = 0; q < pts.Length; q++) pts[q] = new float3(0.5f + 0.04f * q - 0.02f * f, 0.1f + 0.02f * (q % 3), 0.5f - 0.03f * q);
                    ga.Update(0.05f, pts, 0.15f); gb.Update(0.05f, pts, 0.15f);
                    var va = ga.View; var vb = gb.View;
                    keptMin = math.min(keptMin, va.Triangles.Length); keptMax = math.max(keptMax, va.Triangles.Length);
                    if (va.Triangles.Length != vb.Triangles.Length || va.Info[0] != vb.Info[0] || va.Info[1] != vb.Info[1]) { same = false; break; }
                    for (int t = 0; t < va.Triangles.Length && same; t++) if (math.any(va.Triangles[t] != vb.Triangles[t]) || math.any(va.CellMin[t] != vb.CellMin[t])) same = false;
                    for (int k = 0; k < 2 && same; k++)
                    {
                        if (va.Hash[k].Length != vb.Hash[k].Length) { same = false; break; }
                        for (int e = 0; e < va.Hash[k].Length; e++) if (va.Hash[k][e] != vb.Hash[k][e]) { same = false; break; }
                    }
                }
                Check("the culling's cell-bounds prefilter: the same kept triangles, cells and hash as every cell of the range over 12 frames (control: the points keep some triangles, not all)",
                      same && keptMin > 0 && keptMax < ga.Triangles, $"same {same}; kept {keptMin}-{keptMax} of {ga.Triangles}");
                // a jump (R's carry frames): the skin teleports 5 units with the points; Jump() makes the frame's move 0 (Prev = Pos) and keeps the
                // triangles at the new place; control: the same teleport without it moves 5
                float Teleport(GarmentSurface g, int slot, bool withJump, out int kept)
                {
                    sk[0] = float4x4.Translate(new float3(0.03f * 11, 0.01f * 11, 0f) + new float3(5f, 0f, 0f));   // the loop's last place + 5
                    g.SetSkin(slot, sk);
                    for (int q = 0; q < pts.Length; q++) pts[q] += new float3(5f, 0f, 0f);
                    if (withJump) g.Jump();
                    g.Update(0.05f, pts, 0.15f);
                    kept = g.ActiveTriangles;
                    return g.Moved;
                }
                int keptBefore = ga.ActiveTriangles;
                float movedJump = Teleport(ga, sa, true, out int keptJump);
                for (int q = 0; q < pts.Length; q++) pts[q] -= new float3(5f, 0f, 0f);
                gb.SkinNearOnly = false;   // the control skins every vertex (near-only would skin none at the new place)
                float movedPlain = Teleport(gb, sb, false, out _);
                Check("a jump: Jump() takes the frame's garment positions as the previous ones too (move 0) and keeps the triangles at the new place (control: without it the frame's move is the teleport)",
                      movedJump == 0f && keptJump > 0 && math.abs(movedPlain - 5f) < 1e-3f,
                      $"move with Jump() {F(movedJump, 4)}; kept {keptJump} (before {keptBefore}); move without {F(movedPlain, 3)}");
                PathCoverage();
                ResetGuard();
                NearOnlyHole();
                DepenetrationCheck();
            }
            finally { v2.Dispose(); ind2.Dispose(); bi2.Dispose(); bw2.Dispose(); sk.Dispose(); pts.Dispose(); }
        }
    });

    /// <summary>The lead's rulings of 16:0x and 16:2x: the skinned region covers every particle's whole path of the frame at any frame rate.
    /// A strand pressed onto a long garment sheet (2 x 8 units, moving 0.2 units/s; sag 0.3) swept along it at 20 units/s for 7.5 units, at 20,
    /// 60 and 144 fps, the surface fed in both forms (the points X and A with <see cref="ChainSolver.GarmentReach"/>; the spheres of
    /// <see cref="ChainSolver.GarmentSpheres"/>, the lead's 16:3x reductions): inside every particle's swept capsule of the frame (its start to
    /// its end, grown by its contact distance and 0.03) 0 vertices not skinned in the frame and 0 triangles not kept, more than 100
    /// vertex-frames inside the region at every rate. Control: a region built from the frame's start cells alone (the points X only, a
    /// constant reach 0.4) misses some at 20 fps (printed at 60 and 144 fps).</summary>
    static void PathCoverage()
    {
        var (rest, idx) = Sheet(41, 161, 0.05f, new float3(-1f, 0f, -1f), new float3(1, 0, 0), new float3(0, 0, 1));
        // form 0: the control (X only, reach 0.4); 1: the points X and A with GarmentReach; 2: the spheres
        (int stale, int missing, int inRegion, float reach) Run(float fps, int form, float seconds = 0.45f)
        {
            using var g = new GarmentSurface();
            var v = new NativeArray<float3>(rest.ToArray(), Allocator.TempJob);
            var ind = new NativeArray<int>(idx.ToArray(), Allocator.TempJob);
            var bi = new NativeArray<int4>(rest.Count, Allocator.TempJob);
            var bw = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), rest.Count).ToArray(), Allocator.TempJob);
            var sk = new NativeArray<float4x4>(1, Allocator.TempJob);
            int stale = 0, missing = 0, inRegion = 0; float reachMax = 0f;
            try
            {
                int slot = g.Add(v, ind, bi, bw, 1);
                // six particles 0.25 apart along x, 0.04 above the sheet (inside the contact distance 0.06) and pressed onto it by the sag, at z -0.5
                using var s = new Synth().Strand(new float3(-0.8f, 0.04f, -0.5f), 6, 0.25f, new float3(1, 0, 0));
                s.Build(P(0.1f, 0.05f, 0.5f, 0f, 0.05f));
                s.Prm.CollideBody = false; s.Prm.SleepSubsteps = 0; s.Prm.Sag = 0.3f;
                s.C.Garments = g;
                int n = s.Prm.Substeps;
                double h = (double)s.Prm.StepDt / n, acc = 0, time = 0;
                int frames = (int)math.round(seconds * fps);
                var x0 = new float3[s.S.Count];
                for (int f = 0; f < frames; f++)
                {
                    time += 1.0 / fps; acc += 1.0 / fps;
                    int k = math.min((int)math.floor(acc / h + 1e-9), 4 * n);
                    acc = math.max(0, acc - k * h);
                    if (k == 0) continue;
                    float t = (float)time;
                    s.Pose(quaternion.identity, new float3(0f, 0f, 20f * math.max(0f, t - 0.05f)));   // still for 0.05 s, then 20 units/s along z
                    float3 skinT = new float3(0f, 0f, 0.2f * t);
                    sk[0] = float4x4.Translate(skinT);
                    g.SetSkin(slot, sk);
                    if (form == 2)
                    {
                        var sph = new NativeArray<float4>(ChainSolver.SimulatedCount(s.S), Allocator.TempJob);
                        int ns = ChainSolver.GarmentSpheres(s.S, s.Prm, k, sph, 0);
                        for (int q = 0; q < ns; q++) reachMax = math.max(reachMax, sph[q].w);
                        g.Update(0.05f, sph);
                        sph.Dispose();
                    }
                    else
                    {
                        bool helper = form == 1;
                        var pts = new NativeArray<float3>(helper ? 2 * s.S.Count : s.S.Count, Allocator.TempJob);
                        for (int q = 0; q < s.S.Count; q++) { if (helper) { pts[2 * q] = s.S.X[q]; pts[2 * q + 1] = s.S.A[q]; } else pts[q] = s.S.X[q]; }
                        float pr = helper ? ChainSolver.GarmentReach(s.S, s.Prm, k) : 0.4f;
                        reachMax = math.max(reachMax, pr);
                        g.Update(0.05f, pts, pr);
                        pts.Dispose();
                    }
                    for (int q = 0; q < s.S.Count; q++) x0[q] = s.S.X[q];
                    s.Time += k * s.Prm.H;
                    ChainSolver.Step(s.S, s.Prm, s.C, null, k, s.Time);
                    if (f == 0) continue;   // the first frame skins every vertex
                    // the frame's swept capsules: each simulated particle from its start to its end, grown by its contact distance
                    var kept = new HashSet<int3>();
                    var view = g.View;
                    for (int q = 0; q < view.Triangles.Length; q++) kept.Add(view.Triangles[q]);
                    var near = new bool[rest.Count];
                    for (int vi = 0; vi < rest.Count; vi++)
                    {
                        float3 pv = rest[vi] + skinT;
                        for (int q = 0; q < s.S.Count && !near[vi]; q++)
                        {
                            if (s.S.Parent[q] < 0) continue;
                            float rc = math.max(0.05f + s.Prm.GarmentGap, s.Prm.GarmentDeep) + 0.03f;
                            float3 a = x0[q], b = s.S.X[q], ab = b - a;
                            float u = math.saturate(math.dot(pv - a, ab) / math.max(1e-12f, math.dot(ab, ab)));
                            if (math.distance(pv, a + ab * u) <= rc) near[vi] = true;
                        }
                        if (!near[vi]) continue;
                        inRegion++;
                        if (!g.Fresh(slot, vi)) stale++;
                    }
                    for (int q = 0; q + 2 < idx.Count; q += 3)
                        if (near[idx[q]] && near[idx[q + 1]] && near[idx[q + 2]] && !kept.Contains(new int3(idx[q], idx[q + 1], idx[q + 2]))) missing++;
                }
            }
            finally { v.Dispose(); ind.Dispose(); bi.Dispose(); bw.Dispose(); sk.Dispose(); }
            return (stale, missing, inRegion, reachMax);
        }
        var line = new List<string>();
        bool ok = true;
        foreach (int form in new[] { 1, 2 })
            foreach (float fps in new[] { 20f, 60f, 144f })
            {
                var r = Run(fps, form);
                ok &= r.stale == 0 && r.missing == 0 && r.inRegion > 100;
                line.Add($"{(form == 1 ? "points" : "spheres")} {fps} fps: stale {r.stale}, triangles not kept {r.missing} of the region's {r.inRegion} vertex-frames (reach up to {F(r.reach, 3)})");
            }
        var c = Run(20f, 0);
        line.Add($"control, the frame's start cells alone (X, reach 0.4) at 20 fps: stale {c.stale}, triangles not kept {c.missing} of {c.inRegion}");
        foreach (float fps in new[] { 60f, 144f })
        {
            var c2 = Run(fps, 0);
            line.Add($"(printed) the control at {fps} fps: stale {c2.stale}, triangles not kept {c2.missing} of {c2.inRegion}");
        }
        Check("the garment surface covers every particle's whole path of the frame (the lead's rulings of 16:0x, 16:2x and 16:3x): a strand pressed onto a moving sheet swept at 20 units/s, at 20, 60 and 144 fps, the points form and the spheres form: 0 vertices not skinned and 0 triangles not kept inside the frame's swept capsules, > 100 vertex-frames inside at every rate (control: the frame's start cells alone miss some at 20 fps)",
              ok && (c.stale > 0 || c.missing > 0), string.Join("; ", line));
    }

    /// <summary>The lead's 17:1x defect, the method of 18:2x: after a reset the colliders' previous places may be from long ago (the garments
    /// last updated far away); the first stepped frame takes them as unmoved. Three runs from the same reset of a strand lying in a garment
    /// sheet's plane: A the guard on with the sheet's previous places 5 units away along x (stale), B the guard off (ChainSettings.NoResetGuard)
    /// with the same stale places, C the reference with Jump() (previous = current). A must be bit-equal to C; the control B differs from C by
    /// more than 1e-4. Printed beside: the old form (the largest move along x, 0.21 in both A and B: the contact push bends the strand; the
    /// friction's part is about 0.0025).</summary>
    static void ResetGuard()
    {
        (float3[] x, float drag) Run(bool guard, bool jump)
        {
            var (rest, idx) = Sheet(21, 21, 0.1f, new float3(-1f, 0f, -1f), new float3(1, 0, 0), new float3(0, 0, 1));
            using var g = new GarmentSurface();
            var v = new NativeArray<float3>(rest.ToArray(), Allocator.TempJob);
            var ind = new NativeArray<int>(idx.ToArray(), Allocator.TempJob);
            var bi = new NativeArray<int4>(rest.Count, Allocator.TempJob);
            var bw = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), rest.Count).ToArray(), Allocator.TempJob);
            var sk = new NativeArray<float4x4>(1, Allocator.TempJob);
            try
            {
                int slot = g.Add(v, ind, bi, bw, 1);
                using var s = new Synth().Strand(new float3(-0.6f, 0f, 0f), 4, 0.3f, new float3(1, 0, 0));
                s.Build(P(0.1f, 0.05f, 0.5f, 0f, 0.05f));
                s.Prm.CollideBody = false; s.Prm.SleepSubsteps = 0; s.Prm.NoResetGuard = !guard;
                s.C.Garments = g;
                // the sheet last updated 5 units away (the garments' previous places), then at the strand
                sk[0] = float4x4.Translate(new float3(5f, 0f, 0f)); g.SetSkin(slot, sk); g.Update(0.05f);
                sk[0] = float4x4.identity; g.SetSkin(slot, sk);
                g.SkinNearOnly = false;
                if (jump) g.Jump();
                s.S.Reset();
                var sph = new NativeArray<float4>(ChainSolver.SimulatedCount(s.S), Allocator.TempJob);
                int ns = ChainSolver.GarmentSpheres(s.S, s.Prm, 8, sph, 0);
                g.Update(0.05f, sph.GetSubArray(0, ns));
                sph.Dispose();
                s.Frame(8);
                float drag = 0f;
                for (int i = 0; i < s.S.Count; i++) if (s.S.Parent[i] >= 0) drag = math.max(drag, math.abs(s.S.X[i].x - s.S.A[i].x));
                return (s.S.X.ToArray(), drag);
            }
            finally { v.Dispose(); ind.Dispose(); bi.Dispose(); bw.Dispose(); sk.Dispose(); }
        }
        var a = Run(true, false); var b = Run(false, false); var c = Run(true, true);
        bool aEqC = true; float bOff = 0f;
        for (int i = 0; i < c.x.Length; i++) { if (math.any(a.x[i] != c.x[i])) aEqC = false; bOff = math.max(bOff, math.distance(b.x[i], c.x[i])); }
        Check("the first stepped frame after a reset takes the colliders as unmoved (the lead's 17:1x defect; the method of 18:2x): with the sheet's previous places 5 units away, the guard's run is bit-equal to the reference with Jump() (control, ChainSettings.NoResetGuard: differs by more than 1e-4)",
              aEqC && bOff > 1e-4f, $"A = C bit for bit {aEqC}; B against C {F(bOff, 5)}; the old form (the largest move along x): A {F(a.drag, 4)}, B {F(b.drag, 4)}, C {F(c.drag, 4)} - the contact push bends the strand in every run, the friction's part is the difference");
    }

    /// <summary>The lead's 18:3x ruling, the inelastic depenetration: a particle reset 0.2 inside a box field (its animated pose there) is
    /// pushed out in its first substep without velocity (|v| < 1 unit/s); control (ChainSettings.ElasticDepenetration, the rule before): the
    /// push becomes velocity (> 50 units/s).</summary>
    static void DepenetrationCheck()
    {
        float Run(bool elastic, out float y)
        {
            using var box = BoxField(float3.zero, new float3(1f, 1f, 1f), out _);
            SetSkin1(box, float4x4.identity, true);
            using var s = new Synth().Strand(new float3(0f, 1.5f, 0f), 1, 0.7f, new float3(0, -1, 0));
            s.Build(P(0.2f, 0.1f, 0.3f, 0f, 0.05f));
            s.Prm.CollideClothes = false; s.Prm.SleepSubsteps = 0; s.Prm.ElasticDepenetration = elastic;
            s.C.AddBody(box);
            s.S.Reset();
            s.Frame(1);
            y = s.S.X[1].y;
            return math.length(s.S.V[1]);
        }
        float vIn = Run(false, out float yIn), vEl = Run(true, out float yEl);
        Check("the inelastic depenetration (the lead's 18:3x ruling): a particle reset 0.2 inside a box field leaves its first substep at the surface with |v| < 1 unit/s (control, the elastic rule: > 50 units/s)",
              vIn < 1f && yIn > 1.0f && vEl > 50f, $"|v| {F(vIn, 4)} units/s at y {F(yIn, 4)} (the top face at 1, r 0.05); elastic {F(vEl, 1)} units/s at y {F(yEl, 4)}");
    }

    /// <summary>The lead's 17:3x ruling: every vertex of an active renderer is skinned every frame. (1) On KG's moving sheet with points over
    /// a corner, near-only skinning and full skinning keep the same triangles, cells and hash (12 frames); (2) the hole: a sheet out of a
    /// strand's reach for 5 frames moved into it in one frame keeps its triangles there; control: near-only skinning misses them.</summary>
    static void NearOnlyHole()
    {
        var (rest, idx) = Sheet(41, 41, 0.05f, new float3(-1f, 0f, -1f), new float3(1, 0, 0), new float3(0, 0, 1));
        (List<int3[]> kept, List<int> hashLen, int nearKept) Run(bool nearOnly, bool jumpIn)
        {
            using var g = new GarmentSurface { SkinNearOnly = nearOnly };
            var v = new NativeArray<float3>(rest.ToArray(), Allocator.TempJob);
            var ind = new NativeArray<int>(idx.ToArray(), Allocator.TempJob);
            var bi = new NativeArray<int4>(rest.Count, Allocator.TempJob);
            var bw = new NativeArray<float4>(Enumerable.Repeat(new float4(1, 0, 0, 0), rest.Count).ToArray(), Allocator.TempJob);
            var sk = new NativeArray<float4x4>(1, Allocator.TempJob);
            var pts = new NativeArray<float3>(12, Allocator.TempJob);
            var kept = new List<int3[]>(); var hl = new List<int>(); int nearKept = 0;
            try
            {
                int slot = g.Add(v, ind, bi, bw, 1);
                for (int f = 0; f < 12; f++)
                {
                    float3 tr = jumpIn ? (f < 6 ? new float3(4f, 0f, 0f) : float3.zero) : new float3(0.03f * f, 0.01f * f, 0f);
                    sk[0] = float4x4.Translate(tr);
                    g.SetSkin(slot, sk);
                    for (int q = 0; q < pts.Length; q++) pts[q] = new float3(0.5f + 0.04f * q - 0.02f * f, 0.1f + 0.02f * (q % 3), 0.5f - 0.03f * q);
                    g.Update(0.05f, pts, 0.15f);
                    var view = g.View;
                    kept.Add(view.Triangles.ToArray());
                    hl.Add(view.Hash[1].Length);
                    if (jumpIn && f == 6) nearKept = view.Triangles.Length;
                }
            }
            finally { v.Dispose(); ind.Dispose(); bi.Dispose(); bw.Dispose(); sk.Dispose(); pts.Dispose(); }
            return (kept, hl, nearKept);
        }
        var full = Run(false, false); var near = Run(true, false);
        bool same = true;
        for (int f = 0; f < full.kept.Count && same; f++)
            same = full.kept[f].Length == near.kept[f].Length && full.hashLen[f] == near.hashLen[f] && full.kept[f].SequenceEqual(near.kept[f]);
        Check("full skinning keeps the same triangles and hash as near-only skinning on KG's moving sheet (12 frames; the lead's 17:3x ruling)", same && full.kept.Sum(k => k.Length) > 0,
              $"same {same}; kept {string.Join("/", full.kept.Select(k => k.Length))}");
        var holeFull = Run(false, true); var holeNear = Run(true, true);
        Check("the hole: a sheet 4 units out of the strand's reach for 6 frames, moved into it in one frame, keeps its triangles there with full skinning (control: near-only skinning keeps none)",
              holeFull.nearKept > 0 && holeNear.nearKept == 0, $"kept at the jump-in frame: full {holeFull.nearKept}, near-only {holeNear.nearKept}");
    }

    /// <summary>The lead's 17:3x reductions (3) and (4): a body field queried only inside its world box, the output pass's contacts only for a
    /// particle in contact in the last substep or moved by the length round: the particles (X, V) and the output (XOut) bit-equal to every
    /// query made (ChainSettings.NoFieldSkip, OutputAllContacts), a strand swung through a box field and out of its box (120 frames).</summary>
    static void Headless_L_Skips() => Group("KS", "the kernel's skipped queries leave the same bits: the body field outside its world box, the output pass away from contacts", () =>
    {
        using var box = BoxField(float3.zero, new float3(1f, 1f, 1f), out _);
        SetSkin1(box, float4x4.identity, true);
        (List<float3[]> x, List<float3[]> v, List<float3[]> o, int contactFrames, int outsideFrames) Run(bool skip)
        {
            using var s = new Synth().Strand(new float3(0f, 1.6f, 0f), 6, 0.3f, new float3(0, -1, 0));
            s.Build(P(0.2f, 0.1f, 0.3f, 0f, 0.05f));
            s.Prm.CollideClothes = false; s.Prm.SleepSubsteps = 0;
            s.Prm.NoFieldSkip = !skip; s.Prm.OutputAllContacts = !skip;
            s.C.AddBody(box);
            var lx = new List<float3[]>(); var lv = new List<float3[]>(); var lo = new List<float3[]>();
            int cf = 0, of = 0;
            float grow = 0.3f + 0.05f;
            for (int f = 0; f < 120; f++)
            {
                float t = (f + 1) / 60f;
                s.Pose(quaternion.identity, new float3(4f * math.sin(math.PI * t), 0f, 0.3f * math.sin(3f * t)));
                var st = s.Frame(8);
                if (st.Contacts > 0) cf++;
                bool outside = false;
                for (int i = 1; i < s.S.Count; i++) if (math.any(math.abs(s.S.X[i]) > 1f + grow)) outside = true;
                if (outside) of++;
                lx.Add(s.S.X.ToArray()); lv.Add(s.S.V.ToArray()); lo.Add(s.S.XOut.ToArray());
            }
            return (lx, lv, lo, cf, of);
        }
        var a = Run(true); var b = Run(false);
        bool Eq(List<float3[]> p, List<float3[]> q) { for (int f = 0; f < p.Count; f++) for (int i = 0; i < p[f].Length; i++) if (math.any(p[f][i] != q[f][i])) return false; return true; }
        bool ex = Eq(a.x, b.x), ev = Eq(a.v, b.v), eo = Eq(a.o, b.o);
        Check("the particles and the output bit-equal with the skips and without (control: frames with contacts > 0 and frames with a particle outside the field's grown box > 0)",
              ex && ev && eo && a.contactFrames > 0 && a.outsideFrames > 0, $"X {ex}, V {ev}, XOut {eo}; frames with contacts {a.contactFrames}, with a particle outside the box {a.outsideFrames} of 120");
    });

    /// <summary>K6's diagnostic (printed, not judged): a Straight2-like strand in free air (13 particles 0.5 apart hanging from a pinned root,
    /// d 0.2, e 0.05, s 0.085, inert 0.7, r 0.046) kicked once - its 7th particle displaced 0.5 sideways at frame 0 - for 3 s: the largest speed
    /// and the kinetic energy per second, with every kind on, the target off, the cone off and the length alone (KindsOff); and the same with
    /// a 19-strand ring's lateral pairs.</summary>
    static void Headless_M_Kick() => Group("KX", "K6's diagnostic: a Straight2-like strand kicked once in free air, by kind (printed)", () =>
    {
        foreach (var (name, off, ftl) in new[] { ("the settings as run", -1, -1f), ("every kind, FTL off", 0, 0f), ("target off, FTL off", 1, 0f), ("cone off, FTL off", 2, 0f), ("length only, FTL off", 3, 0f), ("every kind + FTL 0.9", 0, 0.9f), ("every kind + FTL 0.5", 0, 0.5f), ("length only + FTL 0.9", 3, 0.9f) })
        {
            using var s = new Synth().Strand(new float3(0f, 10f, 0f), 13, 0.5f, new float3(0, -1, 0));
            s.Build(P(0.2f, 0.05f, 0.085f, 0.7f, 0.046f));
            s.Prm.CollideBody = false; s.Prm.CollideClothes = false; s.Prm.SleepSubsteps = 0; if (off >= 0) s.Prm.KindsOff = off; if (ftl >= 0f) s.Prm.FtlDamping = ftl;
            s.S.Reset();
            s.S.X[7] = s.S.X[7] + new float3(0.5f, 0f, 0f); s.S.P[7] = s.S.X[7];
            float vmax = 0f; int at = 0;
            var perSecond = new double[3];
            for (int f = 0; f < 180; f++)
            {
                s.Frame(8);
                double e = 0;
                for (int i = 1; i < s.S.Count; i++) { float v = math.length(s.S.V[i]); e += v * v; if (v > vmax) { vmax = v; at = f; } }
                perSecond[f / 60] = math.max(perSecond[f / 60], e);
            }
            Info($"KX {name}: the largest speed {F(vmax, 2)} units/s at frame {at}; the largest sum of v^2 in seconds 1 / 2 / 3: {perSecond[0]:0.0} / {perSecond[1]:0.0} / {perSecond[2]:0.0}");
        }
    });

    static (List<float3> v, List<int> idx) Sheet(int nx, int nz, float d, float3 origin, float3 u, float3 w)
    {
        var v = new List<float3>();
        var idx = new List<int>();
        for (int k = 0; k < nz; k++)
            for (int i = 0; i < nx; i++) v.Add(origin + u * (i * d) + w * (k * d));
        for (int k = 0; k + 1 < nz; k++)
            for (int i = 0; i + 1 < nx; i++)
            {
                int a = k * nx + i, b = a + 1, c = a + nx, e = c + 1;
                idx.AddRange(new[] { a, c, b, b, c, e });
            }
        return (v, idx);
    }

    static void Headless_K_Carry() => Group("KJ", "the carry rule: a 5-unit teleport carried rigidly; the threshold scales with the frame's substeps (ruling 1)", () =>
    {
        float Over(bool rule, int k, float move, out int carried)
        {
            using var s = new Synth().Strand(new float3(0, 10, 0), 5, 0.6f, new float3(0, -1, 0));
            s.Build(P(0.2f, 0.05f, 0.1f, 0.5f));
            s.Prm.CarryRule = rule;
            s.Prm.CollideBody = s.Prm.CollideClothes = false;
            for (int f = 0; f < 60; f++) s.Frame(k);
            s.Pose(quaternion.identity, new float3(move, 0, 0));
            s.Frame(k);
            carried = s.S.CarriedLastFrame;
            float over = 0f;
            for (int f = 0; f < 180; f++) { s.Frame(k); for (int i = 0; i < s.S.Count; i++) over = math.max(over, math.distance(s.S.X[i], s.S.A[i])); }
            return over;
        }
        float with = Over(true, 8, 5f, out int c1), without = Over(false, 8, 5f, out int c0);
        // a 0.6-unit move in a frame of 24 substeps (20 fps) is under 0.5 x 3 = 1.5: not carried; in a frame of 8 it is
        Over(true, 24, 0.6f, out int c24);
        Over(true, 8, 0.6f, out int c8);
        Check("a 5-unit teleport with the rule: overshoot <= 0.01 (control: without the rule >= 1.0); 0.6 units at 20 fps not carried, at 60 fps carried",
              with <= 0.01f && without >= 1.0f && c1 == 1 && c0 == 0 && c24 == 0 && c8 == 1, $"overshoot with {F(with, 5)} (carried {c1}), without {F(without, 3)}; 0.6 units: k 24 carried {c24}, k 8 carried {c8}");
    });
}
