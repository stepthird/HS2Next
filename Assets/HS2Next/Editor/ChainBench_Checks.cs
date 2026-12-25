// ChainBench: IB1-IB7 and the neighbour rule the bench uses (rule74's, the lead's ruling of 2026-11-17 13:53).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.ClothKernel;
using HS2Next.Content;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class ChainBench
{
    // ------------------------------------------------------------ IB1

    sealed class CompRow
    {
        public string Part, Label, Root; public int Index, N, Zero; public float Length;
        public Shake Hs2, Sub, Con, A, Faith;
        public float StillSub, StillCon, StillA, StillFaith;
        public (bool, bool, bool) WSub, WCon, WA, WSubFaith;
    }

    static readonly List<CompRow> ib1 = new List<CompRow>();

    static void Bench_A_Census() => Group("IB1", "the census samples (built from the install's bundles) against the HS2 chain: Step 0's tolerance", () =>
    {
        ib1.Clear();
        var prmSub = ChainSettings.Defaults;
        var prmCon = ChainSettings.Defaults; prmCon.ContinuousFit = true;
        var still = M("none"); var shake = M("shake");
        var csv = new List<string> { "label,component,model,tick,x,y,z" };
        foreach (var (part, label, onlyRoot) in Samples)
        {
            Rig rig;
            try { rig = Build(part); }
            catch (Exception e) { Check($"IB1 sample {label}", false, e.Message); continue; }
            var sets = new List<(int idx, ChainSet cs)>();
            for (int i = 0; i < rig.Dbs.Count; i++)
            {
                var cs = SetOf(rig, new[] { rig.Dbs[i] }, label);
                if (cs.N < 2) continue;
                if (onlyRoot != null && cs.RootNames[0] != onlyRoot) continue;   // Step 0 took that one component
                sets.Add((i, cs));
            }
            foreach (var g in new[] { rig.Pivot, rig.Item, rig.Skeleton }) if (g) { trash.Remove(g); Object.DestroyImmediate(g); }
            foreach (var (idx, cs) in sets)
            {
                var r = new CompRow { Part = part, Label = label, Index = idx, N = cs.N, Length = cs.Length, Zero = cs.ZeroSegments, Root = cs.RootNames[0] };
                var hs2Still = RunHs2(part, new[] { idx }, still, 3f);
                var hs2Shake = RunHs2(part, new[] { idx }, shake, 3.5f);
                r.Hs2 = ShakeMetrics(cs, hs2Shake, shake, 0.65f);
                // the product's faithful AnimatePhysics reference (a named column, hair.updateMode)
                var fStill = RunHs2(part, new[] { idx }, still, 3f, faithful: true);
                r.Faith = ShakeMetrics(cs, RunHs2(part, new[] { idx }, shake, 3.5f, faithful: true), shake, 0.65f);
                var bSub = RunB(cs, shake, 3.5f, prmSub);
                r.StillSub = StillError(cs, RunB(cs, still, 3f, prmSub).Last(), hs2Still.Last());
                r.Sub = ShakeMetrics(cs, bSub, shake, 0.65f);
                r.StillCon = StillError(cs, RunB(cs, still, 3f, prmCon).Last(), hs2Still.Last());
                r.Con = ShakeMetrics(cs, RunB(cs, shake, 3.5f, prmCon), shake, 0.65f);
                var aShake = RunA(cs, shake, 3.5f);
                r.StillA = StillError(cs, RunA(cs, still, 3f).Last(), hs2Still.Last());
                r.A = ShakeMetrics(cs, aShake, shake, 0.65f);
                r.WSub = Within(cs.Length, r.StillSub, r.Sub, r.Hs2);
                r.WCon = Within(cs.Length, r.StillCon, r.Con, r.Hs2);
                r.WA = Within(cs.Length, r.StillA, r.A, r.Hs2);
                r.StillFaith = StillError(cs, RunB(cs, still, 3f, prmSub).Last(), fStill.Last());
                r.WSubFaith = Within(cs.Length, r.StillFaith, r.Sub, r.Faith);
                ib1.Add(r);
                // the tips' x over the shake for the plots (the first component of each sample)
                if (idx == sets[0].idx)
                {
                    int tip = cs.Tips.Count > 0 ? cs.Tips[0] : cs.N - 1;
                    for (int k = 0; k < hs2Shake.Count; k++)
                    {
                        csv.Add($"{label},{idx},HS2,{k + 1},{P(hs2Shake[k][tip])}");
                        csv.Add($"{label},{idx},new,{k + 1},{P(bSub[k][tip])}");
                    }
                }
            }
        }
        Csv("ib1_shake_tips.csv", csv);
        bool All((bool a, bool b, bool c) w) => w.a && w.b && w.c;
        int nSub = ib1.Count(r => All(r.WSub)), nCon = ib1.Count(r => All(r.WCon)), nA = ib1.Count(r => All(r.WA)), nFaith = ib1.Count(r => All(r.WSubFaith));
        float maxStill = ib1.Count == 0 ? float.NaN : ib1.Max(r => r.StillSub);
        foreach (var r in ib1)
            Info($"{r.Label} #{r.Index} {r.Root} n {r.N} L {F(r.Length, 2)}{(r.Zero > 0 ? " zero-length " + r.Zero : "")}: HS2 over {F(r.Hs2.Over)} settle {F(r.Hs2.Settle, 2)}; " +
                 $"Substep still {F(r.StillSub, 4)} over {F(r.Sub.Over)} settle {F(r.Sub.Settle, 2)} {(All(r.WSub) ? "within" : "OUT " + r.WSub)}; " +
                 $"Continuous still {F(r.StillCon, 4)} over {F(r.Con.Over)} settle {F(r.Con.Settle, 2)} {(All(r.WCon) ? "within" : "OUT " + r.WCon)}; " +
                 $"A still {F(r.StillA, 3)} over {F(r.A.Over)} settle {F(r.A.Settle, 2)} {(All(r.WA) ? "within" : "out")}; " +
                 $"the faithful AnimatePhysics reference: over {F(r.Faith.Over)} settle {F(r.Faith.Settle, 2)}, Substep {(All(r.WSubFaith) ? "within" : "OUT " + r.WSubFaith)}");
        var outs = ib1.Where(r => !All(r.WSub)).Select(r => $"{r.Label} #{r.Index}").ToList();
        Info("Substep outside the tolerance: " + (outs.Count == 0 ? "none" : string.Join("; ", outs)));
        Info("Continuous outside the tolerance: " + string.Join("; ", ib1.Where(r => !All(r.WCon)).Select(r => $"{r.Label} #{r.Index}")));
        Check($"IB1 components with two or more particles: 78 (Step 0's census samples)", ib1.Count == 78, $"{ib1.Count} components from {Samples.Length} samples");
        Check("IB1 the product chain (ChainFit.Substep) within the tolerance on >= 66 / 78, still error <= 0.02 (control: 7.1's chain A <= 5 / 78; Continuous reported, the ruling of 13:29)",
              nSub >= 66 && maxStill <= 0.02f && nA <= 5,
              $"Substep {nSub} / {ib1.Count} (still max {F(maxStill, 4)}), Continuous {nCon} / {ib1.Count} (still max {F(ib1.Max(r => r.StillCon), 4)}), A {nA} / {ib1.Count}; Step 0's B: 68 / 78; " +
              $"against the product's faithful AnimatePhysics reference (named, hair.updateMode) Substep {nFaith} / {ib1.Count}");
        // the lead's ruling of 14:5x: stop only if Substep misses the bar while Continuous passes it
        if (!(nSub >= 66 && maxStill <= 0.02f) && nCon >= 66 && ib1.Max(r => r.StillCon) <= 0.02f) Info($"STOP for the lead: Substep misses IB1's bar ({nSub}) while Continuous passes ({nCon})");
    });

    // ------------------------------------------------------------ IB2

    static void Bench_B_FrameRate() => Group("IB2", "the solve's frame-rate independence with the anchors at every substep: 60 / 144 / 30 / 20 fps", () =>
    {
        // ten components (every fourth of the first forty, as Step 0), the 1-Hz sway, 3 s
        var comps = ib1.Count > 0 ? ib1.Where((r, i) => i < 40 && i % 4 == 0).ToList() : new List<CompRow>();
        if (comps.Count == 0) { Check("IB2 needs IB1's components", false); return; }
        bool allEqual = true; float worst4 = 0f;
        var sway = M("sway");
        foreach (var r in comps)
        {
            var rig = Build(r.Part);
            var cs = SetOf(rig, new[] { rig.Dbs[r.Index] }, r.Label);
            foreach (var g in new[] { rig.Pivot, rig.Item, rig.Skeleton }) if (g) { trash.Remove(g); Object.DestroyImmediate(g); }
            List<float3[]> Sub(float fps, int n)
            {
                var prm = ChainSettings.Defaults; prm.Substeps = n;
                var t = new List<float3[]>();
                RunSubsteps(cs, sway, 3f, prm, 1f / fps, t);
                return t;
            }
            var b60 = Sub(60, 8);
            foreach (float fps in new[] { 144f, 30f, 20f })
            {
                var b = Sub(fps, 8);
                int m = math.min(b.Count, b60.Count);
                for (int k = 0; k < m && allEqual; k++) for (int i = 0; i < cs.N; i++) if (math.any(b[k][i] != b60[k][i])) { allEqual = false; break; }
            }
            var b4 = Sub(60, 4);
            for (int k = 0; k + 1 < b60.Count && k / 2 < b4.Count; k += 2) worst4 = math.max(worst4, StillError(cs, b60[k + 1], b4[k / 2]));
        }
        Check("IB2 every substep's particles bit-equal at 60, 144, 30 and 20 fps (control: substeps 4 against 8 differ > 1e-4 at common instants)", allEqual && worst4 > 1e-4f,
              $"{comps.Count} components; bit-equal {allEqual}; 4 against 8: {F(worst4, 4)} units");

        // the frame grouping (the lead's ruling of 15:5x): the substeps falling into frames of 60, 144, 30 and 20 fps (still anchors, so the
        // frames' anchors are the same at every substep) leave the simulated particles bit-equal at every common substep, with the contacts and
        // the lateral pairs in play: «Straight2» sagging onto a floor plane with a capsule beside it, sleep off. Control: V1 in the simulation
        // (the pass in the frame's last substep) differs.
        {
            var (part, label, _) = Samples[7];
            var cs = Merged(part, out _);
            var rule = NeighbourRule(cs);
            var pairs = rule.Cons.Select(c => new int2(c.a, c.b)).ToList();
            float lo = cs.Rest.Min(p => p.y), hi = cs.Rest.Max(p => p.y);
            float floorY = lo + 0.25f * (hi - lo);
            var strands = cs.Strands.Where(st => st.Count > 0).ToList();
            float3 mid = cs.Rest[strands[0][strands[0].Count / 2]];
            Dictionary<long, float3[]> Grouped(float fps, int pass, out int contacts)
            {
                var prm = ChainSettings.Defaults; prm.Sag = 0.3f; prm.SleepSubsteps = 0; prm.LengthAfterContacts = pass;
                prm.CollideBody = prm.CollideClothes = false;
                var into = new Dictionary<long, float3[]>();
                using var s = new ChainState(cs.Parent);
                using var col = new ChainCollision();
                for (int i = 0; i < cs.N; i++) s.Params[i] = cs.Prm[i];
                for (int c = 0; c < cs.Roots.Count; c++) s.Roots[c] = cs.Roots[c];
                s.ValuesChanged();
                for (int i = 0; i < cs.N; i++) { s.A[i] = cs.Rest[i]; s.Rot[i] = cs.RestRot[i]; }
                for (int c = 0; c < cs.Roots.Count; c++) s.Owner[c] = cs.OwnerRest[c];
                s.SetPairs(pairs);
                s.Reset();
                col.SetFloorPlane(floorY);
                col.AddShape(ClothShape.MakeCapsule(mid + new float3(-0.6f, 0, 0.3f), mid + new float3(0.6f, 0, 0.3f), 0.4f));
                int n = prm.Substeps;
                double h = (double)prm.StepDt / n, acc = 0;
                long j = 0;
                contacts = 0;
                int frames = (int)math.round(2.0 * fps);
                for (int f = 0; f < frames; f++)
                {
                    acc += 1.0 / fps;
                    int k = math.min((int)math.floor(acc / h + 1e-9), 4 * n);
                    acc = math.max(0, acc - k * h);
                    if (k == 0) continue;
                    j += k;
                    var st = ChainSolver.Step(s, prm, col, null, k, (float)(j * h));
                    contacts = math.max(contacts, st.Contacts);
                    into[j] = s.X.ToArray();
                }
                return into;
            }
            bool Equal(Dictionary<long, float3[]> a, Dictionary<long, float3[]> b, out int common)
            {
                common = 0;
                foreach (var kv in a)
                {
                    if (!b.TryGetValue(kv.Key, out var x)) continue;
                    common++;
                    for (int i = 0; i < x.Length; i++) if (math.any(x[i] != kv.Value[i])) return false;
                }
                return true;
            }
            var g60 = Grouped(60f, ChainLengthPass.OutputTwice, out int contacts60);
            bool same = true; int commonMin = int.MaxValue;
            foreach (float fps in new[] { 144f, 30f, 20f })
            {
                same &= Equal(g60, Grouped(fps, ChainLengthPass.OutputTwice, out _), out int common);
                commonMin = math.min(commonMin, common);
            }
            bool v1Differs = !Equal(Grouped(60f, ChainLengthPass.LastSubstep, out _), Grouped(144f, ChainLengthPass.LastSubstep, out _), out _);
            Check("IB2 the frame grouping: the simulated particles bit-equal at every common substep for frames of 60, 144, 30 and 20 fps with the product's output pass (V1o x2; contacts and lateral pairs in play; control: V1 in the simulation differs between 60 and 144 fps)",
                  same && commonMin > 0 && contacts60 > 0 && v1Differs,
                  $"{label}: bit-equal {same} (common substeps >= {commonMin}); contacts in a frame up to {contacts60}; {pairs.Count} lateral pairs; V1 differs {v1Differs}");
        }
    });

    /// <summary>The product chain stepped one substep a call with the anchors at that substep's time, the frames of <paramref name="frameDt"/>
    /// only grouping the substeps; the particles after every substep.</summary>
    static void RunSubsteps(ChainSet cs, Motion mot, float seconds, ChainSettings prm, float frameDt, List<float3[]> into)
    {
        using var s = new ChainState(cs.Parent);
        using var col = new ChainCollision();
        for (int i = 0; i < cs.N; i++) s.Params[i] = cs.Prm[i];
        for (int c = 0; c < cs.Roots.Count; c++) s.Roots[c] = cs.Roots[c];
        s.ValuesChanged();
        void Pose(double t)
        {
            mot.At((float)t, out var R, out var T);
            for (int i = 0; i < cs.N; i++) { s.A[i] = math.rotate(R, cs.Rest[i]) + T; s.Rot[i] = math.mul(R, cs.RestRot[i]); }
            for (int c = 0; c < cs.Roots.Count; c++) s.Owner[c] = math.rotate(R, cs.OwnerRest[c]) + T;
        }
        Pose(0);
        s.Reset();
        prm.CollideBody = prm.CollideClothes = false;
        int n = math.max(1, prm.Substeps);
        double h = (double)prm.StepDt / n, acc = 0;
        long j = 0;
        int frames = (int)math.round(seconds / frameDt);
        for (int f = 0; f < frames; f++)
        {
            acc += frameDt;
            int k = math.min((int)math.floor(acc / h + 1e-9), 4 * n);
            acc = math.max(0, acc - k * h);
            for (int q = 0; q < k; q++) { j++; double t = j * h; Pose(t); ChainSolver.Step(s, prm, col, null, 1, (float)t); into.Add(s.X.ToArray()); }
        }
    }

    // ------------------------------------------------------------ the neighbour rule (rule74.py exactly; the bench's copy)

    sealed class Rule { public string Kind; public int Strands; public float Gap; public List<int2> Pairs = new List<int2>(); public List<(int a, int b, float rest)> Cons = new List<(int, int, float)>(); }

    static Rule NeighbourRule(ChainSet cs)
    {
        var r = new Rule();
        var strands = cs.Strands.Where(s => s.Count > 0).ToList();
        int N = strands.Count;
        r.Strands = N;
        if (N == 0) { r.Kind = "none"; return r; }
        var firsts = strands.Select(s => (double3)(float3)cs.Rest[s[0]]).ToList();
        var seg = strands.Select(s =>
        {
            var l = s.Select(i => (double)math.distance((double3)(float3)cs.Rest[i], (double3)(float3)cs.Rest[cs.Parent[i]])).OrderBy(x => x).ToList();
            return l[l.Count / 2];
        }).ToList();
        double cx = firsts.Sum(p => p.x) / N, cz = firsts.Sum(p => p.z) / N;
        double Ang(double3 p) { double a = math.degrees(math.atan2(p.x - cx, p.z - cz)) % 360.0; return a < 0 ? a + 360.0 : a; }
        var ang = firsts.Select(Ang).OrderBy(x => x).ToList();
        var gaps = new List<double>();
        for (int i = 0; i < N; i++) { double g = ((ang[(i + 1) % N] - ang[i]) % 360.0 + 360.0) % 360.0; if (g == 0) g = N == 1 ? 360 : 0; gaps.Add(g); }
        r.Gap = (float)gaps.Max();
        var pairs = new SortedSet<(int, int)>();
        if (N >= 3 && gaps.Max() < 90)
        {
            r.Kind = "ring";
            var order = Enumerable.Range(0, N).OrderBy(i => Ang(firsts[i])).ToList();
            for (int i = 0; i < N; i++)
            {
                int a = order[i], b = order[(i + 1) % N];
                if (math.distance(firsts[a], firsts[b]) <= 2.0 * math.max(math.max(seg[a], seg[b]), 1e-3)) pairs.Add((math.min(a, b), math.max(a, b)));
            }
            if (pairs.Count == 0) r.Kind = "none";
        }
        else
        {
            for (int a = 0; a < N; a++)
            {
                var d = Enumerable.Range(0, N).Where(b => b != a).Select(b => (dist: math.distance(firsts[a], firsts[b]), b)).OrderBy(x => x.dist).ThenBy(x => x.b).Take(2);
                foreach (var (dist, b) in d) if (dist <= 2.0 * math.max(seg[a], 1e-3)) pairs.Add((math.min(a, b), math.max(a, b)));
            }
            r.Kind = pairs.Count > 0 ? "bundle" : "none";
        }
        foreach (var (a, b) in pairs)
        {
            r.Pairs.Add(new int2(a, b));
            for (int k = 0; k < math.min(strands[a].Count, strands[b].Count); k++)
            {
                int i = strands[a][k], j = strands[b][k];
                float rest = math.distance(cs.Rest[i], cs.Rest[j]);
                if (rest >= 0.02f) r.Cons.Add((i, j, rest));
            }
        }
        if (r.Kind != "none" && r.Cons.Count == 0) r.Kind = "none (coincident only)";
        return r;
    }

    static ChainSet Merged(string part, out Rig rigOut)
    {
        var rig = Build(part);
        var cs = SetOf(rig, rig.Dbs, part);
        foreach (var g in new[] { rig.Pivot, rig.Item, rig.Skeleton }) if (g) { trash.Remove(g); Object.DestroyImmediate(g); }
        rigOut = rig;
        return cs;
    }

    // ------------------------------------------------------------ IB3

    static void Bench_C_Lateral() => Group("IB3", "the lateral push (S0-8): a sphere of radius 0.8 out through Step 0's strand over 0.6 s; the largest neighbour-gap ratio (judged with R's ChainNeighbours; the bench's port of rule74 and its diagnostic table printed beside)", () =>
    {
        var csv = new List<string> { "sample,model,tick,ratio" };
        var shapes = new List<string> { "sample,model,kind,tick,i,parent,x,y,z,r" };
        // Step 0's pushed strand (bench2: strands[N / 3] of the census order), named by its first simulated particle's bone
        // the bars re-set by the lead at 15:2x (judged first on the run with R's ChainNeighbours; with the bench's port they are printed):
        // «Straight2» <= 1.8 (off >= 5.0), p_c_hair_b_01_03 <= 2.6 (off >= 4.0), the mod skirt <= 1.4 (off >= 1.2 x on), the pleat printed
        foreach (var (idx, bar, offBar, offRel, s08, pushFirst) in new[] {
            (7, 1.8f, 5.0f, 0f, "ring of 19 (gap 67.7), 19 pairs, 231 constraints; ratio 1.42 (off 7.73)", "4.002.L"),
            (12, 1.4f, 0f, 1.2f, "ring of 8 (gap 46.7), 112 constraints; ratio 1.33 (off 1.97)", "cf_J_sk_002_00"),
            (0, 2.6f, 4.0f, 0f, "10 strands, 14 pairs, 36 constraints; ratio 2.35 (off 9.00)", "c_J_hair_BCRa_02"),
            (3, 0f, 0f, 0f, "ring of 6 (gap 74.1), 12 constraints; ratio 1.39 (off 1.39)", "cf_J_Legsk_07_00") })
        {
            var (part, label, _) = Samples[idx];
            var cs = Merged(part, out _);
            var rule = NeighbourRule(cs);
            Info($"{label}: the rule finds {rule.Kind} of {rule.Strands} strands (largest gap {F(rule.Gap, 1)} deg), {rule.Pairs.Count} pairs, {rule.Cons.Count} constraints; S0-8: {s08}");
            var strands = cs.Strands.Where(st => st.Count > 0).ToList();
            var s0 = strands.FirstOrDefault(st => cs.Names[st[0]] == pushFirst);
            if (s0 == null) { Check($"IB3 {label}: Step 0's pushed strand {pushFirst} found", false); continue; }
            bool ring = rule.Kind == "ring";
            float3 mid = ring ? cs.Rest[s0[s0.Count - 1]] : cs.Rest[s0[s0.Count / 2]];
            var firsts = strands.Select(st => cs.Rest[st[0]]).ToList();
            float3 cen = new float3(firsts.Average(p => p.x), mid.y, firsts.Average(p => p.z));
            float3 dir = math.normalizesafe(mid - cen, new float3(1, 0, 0));
            float3 c0 = cen + dir * 0.2f, c1 = mid + dir * 0.8f;
            // the lead's 18:5x ruling (a): the sphere starts OUTSIDE - on the same push line, back from c0 to where it clears every strand
            // particle by 0.1 (plus the particle's radius) at the reset - and moves along the line to the same end point c1 at the old speed
            // (|c1 - c0| / 0.6 s from t = 0.5); the old start overlapped strands, which the old elastic depenetration launched
            float3 pushDir = math.normalizesafe(c1 - c0, dir);
            float speed = math.distance(c1, c0) / 0.6f;
            float Clearance(float3 c) { float m = float.MaxValue; for (int q = 0; q < cs.N; q++) if (cs.Parent[q] >= 0) m = math.min(m, math.distance(cs.Rest[q], c) - 0.8f - cs.Prm[q].Radius); return m; }
            float back = 0f, bestBack = 0f, bestClear = Clearance(c0);
            while (back < 4f && Clearance(c0 - pushDir * back) < 0.1f) { back += 0.02f; float cl = Clearance(c0 - pushDir * back); if (cl > bestClear) { bestClear = cl; bestBack = back; } }
            if (Clearance(c0 - pushDir * back) < 0.1f) back = bestBack;
            float3 sStart = c0 - pushDir * back;
            float run = math.distance(c1, sStart);
            float3 Centre(float t) => sStart + pushDir * math.min(run, speed * math.max(0f, t - 0.5f));
            Info($"{label}: the push sphere starts {F(back, 2)} back from c0 on the push line (clearance {F(Clearance(sStart), 3)} at the reset), {F(run, 2)} to c1 at {F(speed, 2)} units/s");
            float Ratio(float3[] x) { float m = 1f; foreach (var (pa, pb, rest) in rule.Cons) m = math.max(m, math.distance(x[pa], x[pb]) / rest); return m; }
            var pairs = rule.Cons.Select(c => new int2(c.a, c.b)).ToList();
            var res = new Dictionary<string, float>();
            foreach (var (model, lateral, relax, jacobi) in new[] { ("off", 0f, 1f, false), ("lateral", 0.5f, 1f, false), ("Jacobi (diagnostic)", 0.5f, 1f, true), ("Jacobi x1.5 (diagnostic)", 0.5f, 1.5f, true) })
            {
                var prm = ChainSettings.Defaults; prm.Lateral = lateral; prm.LateralBand = 0.25f; prm.LateralRelaxation = relax; prm.LateralJacobi = jacobi;
                var traj = RunB(cs, M("none"), 2.5f, prm,
                    prepare: (st, col) => col.AddShape(ClothShape.MakeSphere(Centre(0f), 0.8f)),
                    perFrame: (t, col) => { var sh = col.Shapes[0]; col.Shapes[0] = sh.MovedTo(Centre(t), quaternion.identity); },
                    pairs: lateral > 0f ? pairs : null);
                float worst = 1f; int worstTick = 0;
                for (int k = 0; k < traj.Count; k++) { float q = Ratio(traj[k]); csv.Add($"{label},{model},{k + 1},{F(q, 4)}"); if (q > worst) { worst = q; worstTick = k; } }
                res[model] = worst;
                if (traj.Count > 0 && (model == "off" || model == "lateral"))
                {
                    var x = traj[worstTick];
                    for (int i = 0; i < cs.N; i++) shapes.Add($"{label},{model},chain,{worstTick + 1},{i},{cs.Parent[i]},{P(x[i])},0");
                    shapes.Add($"{label},{model},sphere,{worstTick + 1},-1,-1,{P(Centre((worstTick + 1) * DT))},0.8");
                }
            }
            Info($"{label} (alpha 1e-4, band 0.25, Substep; the push through {pushFirst}): largest ratio off {F(res["off"], 3)}, the product's Gauss-Seidel {F(res["lateral"], 3)}, Jacobi {F(res["Jacobi (diagnostic)"], 3)}, Jacobi x1.5 {F(res["Jacobi x1.5 (diagnostic)"], 3)}");
            // the judged run (the lead's ruling of 15:10): R's ChainNeighbours on the same strands (the bench's names, a tip null; the build pose,
            // the lateral reach 2), the same push; the ratio over its constraints, the product's Gauss-Seidel against lateral off
            var rStrands = HS2Next.Scenes.Runtime.ChainNeighbours.Strands(cs.Parent, cs.Names.Select(nm => nm == "#tip" ? null : nm).ToList(),
                cs.Rest.Select(q => (double)q.x).ToList(), cs.Rest.Select(q => (double)q.y).ToList(), cs.Rest.Select(q => (double)q.z).ToList());
            var rSet = HS2Next.Scenes.Runtime.ChainNeighbours.Rule(rStrands, 2.0);
            var rCons = rSet.Constraints.Select(c => (a: c.A, b: c.B, rest: (float)c.Rest)).ToList();
            float RatioR(float3[] x) { float m = 1f; foreach (var (pa, pb, rest) in rCons) m = math.max(m, math.distance(x[pa], x[pb]) / rest); return m; }
            float WorstR(bool lateral)
            {
                var prm = ChainSettings.Defaults; prm.Lateral = lateral ? 0.5f : 0f; prm.LateralBand = 0.25f;
                var traj = RunB(cs, M("none"), 2.5f, prm,
                    prepare: (st, col) => col.AddShape(ClothShape.MakeSphere(Centre(0f), 0.8f)),
                    perFrame: (t, col) => { var sh = col.Shapes[0]; col.Shapes[0] = sh.MovedTo(Centre(t), quaternion.identity); },
                    pairs: lateral ? rCons.Select(c => new int2(c.a, c.b)).ToList() : null);
                float w = 1f;
                foreach (var x in traj) w = math.max(w, RatioR(x));
                return w;
            }
            float rOn = WorstR(true), rOff = WorstR(false);
            string rText = $"R's ChainNeighbours: {rSet.Rule} of {rSet.Strands} strands (ring {rSet.RingSize}, largest gap {F(rSet.LargestGap, 1)} deg{(rSet.OpenGap ? ", open gap" : "")}), {rSet.Pairs.Count} pairs, {rSet.Constraints.Count} constraints; largest ratio {F(rOn, 3)}, off {F(rOff, 3)}";
            if (bar > 0f)
            {
                // the lead's 20:5x re-set of the controls (all three subjects): off >= 1.1 x on and off >= 1.25 (the push spreads the strands
                // at least a quarter beyond rest without lateral bands); the absolute ones were calibrated on K5's energetic strands
                float need = math.max(1.1f * rOn, 1.25f);
                Check($"IB3 {label}: largest ratio <= {F(bar, 1)} with R's ChainNeighbours and the product's Gauss-Seidel (control: lateral off >= 1.1 x on and >= 1.25; the old control {(offRel > 0f ? F(offRel, 1) + " x on" : F(offBar, 1))} printed)",
                      rCons.Count > 0 && rOn <= bar && rOff >= need, rText + $"; the old control {(rOff >= (offRel > 0f ? offRel * rOn : offBar) ? "met" : "not met")}");
            }
            else Info($"IB3 {label} (printed, the lead's ruling): {rText}");
            if (bar > 0f)
            {
                float offNeed = offRel > 0f ? offRel * res["lateral"] : offBar;
                string line = $"IB3 {label}: largest ratio <= {F(bar, 1)} (control: lateral off >= {(offRel > 0f ? F(offRel, 1) + " x on" : F(offBar, 1))})";
                // judged first on the run with R's ChainNeighbours (the lead's 15:2x ruling); with the bench's port of the rule: printed
                Info($"{line} with the bench's port of the rule (draft, not judged): {(res["lateral"] <= bar && res["off"] >= offNeed ? "within" : "OUT")} {F(res["lateral"], 3)} / off {F(res["off"], 3)}");
            }
        }
        Csv("ib3_lateral_ratio.csv", csv);
        Csv("ib3_lateral_chains.csv", shapes);
    });

    // ------------------------------------------------------------ IB4

    static void Bench_D_Wind() => Group("IB4", "wind: p_c_hair_b_01_03 in a 3 m/s side wind, K 15: the strands' median tip angle", () =>
    {
        var (part, label, _) = Samples[0];
        var cs = Merged(part, out _);
        var csv = new List<string> { "sample,model,i,parent,x,y,z" };
        float Median(float speed)
        {
            using var wind = new ClothWind();
            var v = ClothWindValues.Defaults; v.Speed = speed; v.Yaw = 90f; v.Gust = 0f; v.Turbulence = 0f; wind.Set(v);
            var prm = ChainSettings.Defaults; prm.WindResponse = 15f;
            var traj = RunB(cs, M("none"), 3f, prm, wind: speed > 0f ? wind : null);
            var x = traj.Last();
            var ang = new List<float>();
            foreach (var st in cs.Strands)
            {
                if (st.Count == 0) continue;
                int root = cs.Parent[st[0]], tip = st[st.Count - 1];
                float3 a0 = cs.Rest[tip] - cs.Rest[root], a1 = x[tip] - x[root];
                ang.Add(math.degrees(math.acos(math.clamp(math.dot(a0, a1) / math.max(1e-9f, math.length(a0) * math.length(a1)), -1f, 1f))));
            }
            ang.Sort();
            for (int i = 0; i < cs.N; i++) csv.Add($"{label},{(speed > 0 ? "wind 30" : "rest")},{i},{cs.Parent[i]},{P(x[i])}");
            return ang.Count == 0 ? float.NaN : ang[ang.Count / 2];
        }
        float a30 = Median(30f), a0w = Median(0f);
        Csv("ib4_wind_chains.csv", csv);
        Check("IB4 the median tip angle in a 30 units/s side wind at K 15: 12-25 deg (control: speed 0 < 0.5 deg)", a30 >= 12f && a30 <= 25f && a0w < 0.5f, $"{F(a30, 2)} deg; speed 0 {F(a0w, 3)} deg");
    });

    // ------------------------------------------------------------ IB5

    static void Bench_E_Sweeps() => Group("IB5", "sweeps: a capsule of radius 0.5 through a strand's middle at 1, 5, 20 units/s; ticks with a particle inside", () =>
    {
        int hs2Total = 0;
        bool newZero = true;
        var csv = new List<string> { "sample,model,v,tick,i,parent,x,y,z,ax,ay,az,bx,by,bz" };
        foreach (int idx in new[] { 0, 7, 3 })
        {
            var (part, label, _) = Samples[idx];
            var cs = Merged(part, out _);
            var st = cs.Strands.First(s => s.Count > 0);
            float3 mid = cs.Rest[st[st.Count / 2]];
            var line = new StringBuilder($"{label}: ");
            foreach (float v in new[] { 1f, 5f, 20f })
            {
                const float span = 3f;
                float t1 = 0.5f + span / v;
                (float3 a, float3 b, float r) Cap(float t)
                {
                    float3 o = new float3(0, 0, -span / 2 + span * math.saturate((t - 0.5f) / (t1 - 0.5f)));
                    return (mid + new float3(-0.6f, 0, 0) + o, mid + new float3(0.6f, 0, 0) + o, 0.5f);
                }
                int Inside(List<float3[]> traj, out float deep, int keep)
                {
                    int ticks = 0; deep = 0f;
                    for (int k = 0; k < traj.Count; k++)
                    {
                        var c = Cap((k + 1) * DT);
                        bool hit = false;
                        for (int i = 0; i < cs.N; i++)
                        {
                            if (cs.Parent[i] < 0) continue;
                            float3 ab = c.b - c.a; float tt = math.saturate(math.dot(traj[k][i] - c.a, ab) / math.dot(ab, ab));
                            float d = c.r - math.distance(traj[k][i], c.a + ab * tt);
                            if (d > 0f) { hit = true; deep = math.max(deep, d); }
                        }
                        if (hit) ticks++;
                    }
                    return ticks;
                }
                var hs2 = RunHs2(part, null, M("none"), t1 + 0.5f, Cap);
                var prm = ChainSettings.Defaults;
                var b = RunB(cs, M("none"), t1 + 0.5f, prm,
                    prepare: (s, col) => { var c = Cap(0f); col.AddShape(ClothShape.MakeCapsule(c.a, c.b, c.r)); },
                    perFrame: (t, col) => { var c = Cap(t); var sh = ClothShape.MakeCapsule(c.a, c.b, c.r); col.Shapes[0] = col.Shapes[0].MovedTo(sh.Center, sh.Rotation); });
                int th = Inside(hs2, out float dh, 0), tb = Inside(b, out float db, 0);
                hs2Total += th;
                if (tb != 0) newZero = false;
                line.Append($"v {v}: HS2 {th} ticks (deepest {F(dh, 3)}), new {tb} ticks (deepest {F(db, 3)}); ");
                int mk = math.min(b.Count - 1, (int)((0.5f + 0.5f * (t1 - 0.5f)) / DT));
                var cm = Cap((mk + 1) * DT);
                for (int i = 0; i < cs.N; i++) csv.Add($"{label},new,{v},{mk + 1},{i},{cs.Parent[i]},{P(b[mk][i])},{P(cm.a)},{P(cm.b)}");
            }
            Info(line.ToString());
        }
        Csv("ib5_sweeps.csv", csv);
        Check("IB5 the new chain: 0 ticks with a particle inside the capsule at 1, 5 and 20 units/s on three samples (control: the HS2 chain >= 1 tick)", newZero && hs2Total >= 1, $"new 0 everywhere: {newZero}; HS2 ticks {hs2Total}");
    });

    // ------------------------------------------------------------ IB6

    /// <summary>IB6's overshoot (the lead's ruling of 14:5x): over the tips, the largest change of dev.x after the jump against dev.x at the
    /// last tick before it (dev = x - the animated rest).</summary>
    static float JumpOvershoot(ChainSet cs, List<float3[]> traj, Motion mot, float jumpAt)
    {
        var tips = cs.Tips.Count > 0 ? cs.Tips : new List<int> { cs.N - 1 };
        int before = -1;
        for (int k = 0; k < traj.Count; k++) if ((k + 1) * DT < jumpAt) before = k;
        if (before < 0) return float.NaN;
        float over = 0f;
        foreach (int i in tips)
        {
            float d0 = (traj[before][i] - mot.Apply((before + 1) * DT, cs.Rest[i])).x;
            for (int k = before + 1; k < traj.Count; k++) over = math.max(over, (traj[k][i] - mot.Apply((k + 1) * DT, cs.Rest[i])).x - d0);
        }
        return over;
    }

    static void Bench_F_Teleport() => Group("IB6", "a 5-unit teleport: the overshoot with the carry rule and without it (the kernel's test flag)", () =>
    {
        float worstWith = 0f, bestWithout = 0f;
        var line = new StringBuilder();
        foreach (int idx in new[] { 0, 3, 7 })
        {
            var (part, label, _) = Samples[idx];
            var cs = Merged(part, out _);
            var jump = M("jump", 5f);
            var on = ChainSettings.Defaults;
            var off = ChainSettings.Defaults; off.CarryRule = false;
            var tOn = RunB(cs, jump, 2.5f, on); var tOff = RunB(cs, jump, 2.5f, off); var tHs = RunHs2(part, null, jump, 2.5f);
            float w = JumpOvershoot(cs, tOn, jump, 0.5f), wo = JumpOvershoot(cs, tOff, jump, 0.5f), hs = JumpOvershoot(cs, tHs, jump, 0.5f);
            float wOld = ShakeMetrics(cs, tOn, jump, 0.5f).Over, woOld = ShakeMetrics(cs, tOff, jump, 0.5f).Over, hsOld = ShakeMetrics(cs, tHs, jump, 0.5f).Over;
            worstWith = math.max(worstWith, w); bestWithout = math.max(bestWithout, wo);
            line.Append($"{label}: with {F(w, 4)} (Step 0's form {F(wOld, 4)}), without {F(wo, 3)} ({F(woOld, 3)}), HS2 {F(hs, 3)} ({F(hsOld, 3)}); ");
        }
        Info(line.ToString());
        Check("IB6 the overshoot with the carry rule (the change of dev.x after the jump against just before it) <= 0.01 on every sample (control: without the rule >= 1.0)", worstWith <= 0.01f && bestWithout >= 1.0f, $"with: worst {F(worstWith, 4)}; without: largest {F(bestWithout, 3)}");
    });

    // ------------------------------------------------------------ the census controls of IM8 and IL6 (ChainKernelTest's checks run on synthetic chains)

    static void Bench_FA_CensusControls() => Group("IM8c", "the census controls: p_acs_ear_cristal1's zero-length segment on its target; boy2239hairf46's coincident pairs dropped", () =>
    {
        // IM8's census sample: every zero-length particle on its target at every frame of the shake (no contact, no lateral)
        var (part, label, root) = Samples.First(x => x.part.Contains("p_acs_ear_cristal1"));
        var rig = Build(part);
        var db = rig.Dbs.FirstOrDefault(d => d.m_Root && d.m_Root.name == root);
        var cs = db != null ? SetOf(rig, new[] { db }, label) : null;
        foreach (var g in new[] { rig.Pivot, rig.Item, rig.Skeleton }) if (g) { trash.Remove(g); Object.DestroyImmediate(g); }
        if (cs == null) { Check("IM8 census: the sample's component", false, "root " + root + " not found"); return; }
        float worst = 0f; int zero = 0; float swing = 0f;
        using (var s = new ChainState(cs.Parent))
        using (var col = new ChainCollision())
        {
            for (int i = 0; i < cs.N; i++) s.Params[i] = cs.Prm[i];
            for (int c = 0; c < cs.Roots.Count; c++) s.Roots[c] = cs.Roots[c];
            s.ValuesChanged();
            var shake = M("shake");
            var prm = ChainSettings.Defaults; prm.CollideBody = prm.CollideClothes = false;
            for (int f = 0; f <= 180; f++)
            {
                float t = f * DT;
                shake.At(t, out var R, out var T);
                for (int i = 0; i < cs.N; i++) { s.A[i] = math.rotate(R, cs.Rest[i]) + T; s.Rot[i] = math.mul(R, cs.RestRot[i]); }
                for (int c = 0; c < cs.Roots.Count; c++) s.Owner[c] = math.rotate(R, cs.OwnerRest[c]) + T;
                if (f == 0) { s.Reset(); continue; }
                ChainSolver.Step(s, prm, col, null, 8, t);
                for (int i = 0; i < cs.N; i++)
                {
                    if (s.Parent[i] < 0) continue;
                    swing = math.max(swing, math.distance(s.X[i], s.A[i]));
                    if (s.Len[i] < 1e-4f) { worst = math.max(worst, math.distance(s.X[i], s.Tgt[i])); if (f == 1) zero++; }
                }
            }
        }
        Check("IM8 (the census control) p_acs_ear_cristal1: its zero-length particle on its target within 1e-6 at every frame of the shake (degenerate particles counted)",
              zero >= 1 && worst <= 1e-6f && swing > 0.01f, $"zero-length particles {zero}, worst |x - t| {G(worst)}, the chain swung {F(swing, 3)}");
        // IL6's census sample: the coincident pairs of boy2239hairf46's rule (rest < 0.02) dropped by SetPairs
        current = "IL6c";
        var (p2, l2, r2) = Samples.First(x => x.part.Contains("boy2239hairf46"));
        var rig2 = Build(p2);
        var db2 = rig2.Dbs.FirstOrDefault(d => d.m_Root && d.m_Root.name == r2);
        var cs2 = db2 != null ? SetOf(rig2, new[] { db2 }, l2) : null;
        foreach (var g in new[] { rig2.Pivot, rig2.Item, rig2.Skeleton }) if (g) { trash.Remove(g); Object.DestroyImmediate(g); }
        if (cs2 == null) { Check("IL6 census: the sample's component", false, "root " + r2 + " not found"); return; }
        // every depth-paired couple of every rule pair, coincident ones included (the rule's constraints drop them; here SetPairs must)
        var rule = NeighbourRule(cs2);
        var strands = cs2.Strands.Where(st => st.Count > 0).ToList();
        var all = new List<int2>();
        int coincident = 0;
        foreach (var pr in rule.Pairs)
            for (int k = 0; k < math.min(strands[pr.x].Count, strands[pr.y].Count); k++)
            {
                int i = strands[pr.x][k], j = strands[pr.y][k];
                all.Add(new int2(i, j));
                if (math.distance(cs2.Rest[i], cs2.Rest[j]) < 0.02f) coincident++;
            }
        int kept;
        bool coincidentKept = false;
        using (var s = new ChainState(cs2.Parent))
        {
            for (int i = 0; i < cs2.N; i++) s.A[i] = cs2.Rest[i];
            kept = s.SetPairs(all);
            for (int k = 0; k < s.Pairs.Length; k++) if (math.distance(s.A[s.Pairs[k].x], s.A[s.Pairs[k].y]) < 0.02f) coincidentKept = true;
        }
        Check("IL6 (the census control) boy2239hairf46: no coincident pair (rest < 0.02) kept (control: the rule's pairs hold coincident couples)",
              !coincidentKept && coincident > 0 && kept == all.Count - coincident, $"rule {rule.Kind}, {rule.Pairs.Count} pairs, {all.Count} couples of which {coincident} coincident; kept {kept}");
    });

    // ------------------------------------------------------------ IB7

    static AppHost guardHost;

    sealed class AppHost
    {
        public HS2Next.App.AppCore App;
        public void Dispose() { try { App?.Dispose(); } catch { } }
    }

    static Func<UnityEngine.SceneManagement.Scene> savedMake;
    static Action<UnityEngine.SceneManagement.Scene> savedFree;

    static partial void CloseGuardHost()
    {
        guardHost?.Dispose();
        guardHost = null;
        if (savedMake != null) { HS2Next.Scenes.Runtime.RagdollWorld.MakeScene = savedMake; HS2Next.Scenes.Runtime.RagdollWorld.FreeScene = savedFree; savedMake = null; savedFree = null; }
    }

    /// <summary>Ruling 5's guard: true when a character is loaded in the process (a body or head renderer of a character exists, as a scene
    /// object or as an asset), with what was found.</summary>
    public static bool CharacterLoaded(out string why)
    {
        why = null;
        foreach (var smr in Resources.FindObjectsOfTypeAll<SkinnedMeshRenderer>())
        {
            if (!smr) continue;
            string n = smr.name;
            if (n.StartsWith("o_body", StringComparison.Ordinal) || n == "o_head") { why = $"a character's renderer {n} is loaded ({(smr.gameObject.scene.IsValid() ? "in a scene" : "as an asset")})"; return true; }
        }
        return false;
    }

    /// <summary>Writes the PNG plots of the bench's CSV with Tools/chain_bench_plot.py, unless a character is loaded (then nothing, and why).</summary>
    static List<string> WriteImages(string pngDir, out string refused)
    {
        refused = null;
        if (CharacterLoaded(out string why)) { refused = "no image written: " + why; return new List<string>(); }
        Directory.CreateDirectory(pngDir);
        var before = new HashSet<string>(Directory.GetFiles(pngDir, "*.png"));
        var psi = new ProcessStartInfo("python", $"-I \"{Path.Combine(ContentSettings.ProjectRoot, "Tools", "chain_bench_plot.py")}\" \"{BenchDir}\" \"{pngDir}\"")
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = ContentSettings.ProjectRoot,
        };
        using (var p = Process.Start(psi))
        {
            string so = p.StandardOutput.ReadToEnd(), se = p.StandardError.ReadToEnd();
            p.WaitForExit(120000);
            Info("plot: exit " + p.ExitCode + " " + so.Trim().Replace("\n", " | ") + (se.Length > 0 ? " stderr: " + se.Trim().Replace("\n", " | ") : ""));
        }
        return Directory.GetFiles(pngDir, "*.png").Where(f => !before.Contains(f) || File.GetLastWriteTimeUtc(f) > DateTime.UtcNow.AddMinutes(-5)).Select(Path.GetFileName).OrderBy(x => x, StringComparer.Ordinal).ToList();
    }

    static void Bench_G_Images() => Group("IB7", "the bench's images: only with -images, only chains, primitives and curves; refused while a character is loaded", () =>
    {
        string pngDir = Path.Combine(BenchDir, "png");
        bool loadedBefore = CharacterLoaded(out string whyBefore);
        Info("a character loaded before the images: " + (loadedBefore ? whyBefore : "none"));
        var written = new List<string>();
        if (Flag("-images"))
        {
            written = WriteImages(pngDir, out string refused);
            Info(refused ?? ("images: " + string.Join(", ", written)));
        }
        else Info("-images not given: no image written (the CSV under " + BenchDir + ")");
        // the guard's control: a character loaded in this process, then the images refused (no file written or changed)
        string refusedWith = null; int filesBefore = Directory.Exists(pngDir) ? Directory.GetFiles(pngDir).Length : 0; bool changed = false;
        try
        {
            var s = HS2Next.App.AppSettings.Defaults(Array.Empty<string>());
            s.Content = CardResolveTest.Settings;
            s.UserData = Path.Combine(OutDir, "bench_guard", "userdata");
            s.Bridge.OutputDir = Path.Combine(OutDir, "bench_guard", "bridge");
            var services = SceneRuntimeTest.NewServices(new StringBuilder());
            savedMake = HS2Next.Scenes.Runtime.RagdollWorld.MakeScene; savedFree = HS2Next.Scenes.Runtime.RagdollWorld.FreeScene;
            HS2Next.Scenes.Runtime.RagdollWorld.MakeScene = () => UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            HS2Next.Scenes.Runtime.RagdollWorld.FreeScene = sc => UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(sc);
            guardHost = new AppHost { App = HS2Next.App.AppCore.ForTests(services, s) };
            var t = TestTargets.Load(Arg("-targets"));
            string rel = t.visual.female;
            foreach (var pre in new[] { "chara/female/", "chara/male/" }) if (rel.StartsWith(pre, StringComparison.OrdinalIgnoreCase)) rel = rel.Substring(pre.Length);
            guardHost.App.Call(Newtonsoft.Json.JsonConvert.SerializeObject(new { cmd = "chara.load", path = rel, sex = "female" }));
            for (int i = 0; i < 3; i++) guardHost.App.Frame(DT);
            var stamp = DateTime.UtcNow;
            WriteImages(pngDir, out refusedWith);
            changed = Directory.Exists(pngDir) && Directory.GetFiles(pngDir).Any(f => File.GetLastWriteTimeUtc(f) >= stamp);
        }
        finally { CloseGuardHost(); }
        int filesAfter = Directory.Exists(pngDir) ? Directory.GetFiles(pngDir).Length : 0;
        Check("IB7 images only with -images (the list printed); with a character loaded no image is written and the reason is said (the guard's control)",
              !loadedBefore && (Flag("-images") ? written.Count > 0 : true) && refusedWith != null && !changed && filesAfter == filesBefore,
              $"written {written.Count}; with a character loaded: {refusedWith ?? "NOT REFUSED"}; files {filesBefore} -> {filesAfter}");
    });
}
