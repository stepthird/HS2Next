// ChainTest, the chain-rich variant and the fixtures' sudden motion (spec 7, 10): the rings of the pleated skirt and «Straight2» (IL2), the carry rule
// (IJ4: a 5-unit move carried, no carry in dance_00 at 20, 60 and 144 frames a second; the rule off by jumpDistance 10), the speed limit (IJ5).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ChainTest
{
    /// <summary>Every chain part of a character under hair physics; the instances.</summary>
    static List<ChainInstance> AllUnder(Host h, string k)
    {
        foreach (var p in ChainParts(h, k)) HairUse(h, k, p);
        h.Frames(2);
        return Chara(h, k)?.Chains.ToList() ?? new List<ChainInstance>();
    }

    static double Deviation(IEnumerable<ChainInstance> l)
    {
        double m = 0;
        foreach (var c in l) m = Math.Max(m, Swing(c));
        return m;
    }

    static int Carries(IEnumerable<ChainInstance> l) => l.Sum(c => c.Carries);

    /// <summary>Every strand tip's deviation from its animated place (x - a), in a fixed order.</summary>
    static List<float3> TipDeviations(IEnumerable<ChainInstance> l)
    {
        var d = new List<float3>();
        foreach (var c in l)
        {
            if (c.State == null) continue;
            foreach (var s in c.Strands) { int t = s.Particles[s.Particles.Length - 1]; d.Add(c.State.X[t] - c.State.A[t]); }
        }
        return d;
    }

    /// <summary>The lead's form of the overshoot (14:5x, as K's IB6): the largest change of a tip's deviation against its deviation just before the move.</summary>
    static double TipChange(List<float3> before, List<float3> now)
    {
        double m = 0;
        for (int i = 0; i < Math.Min(before.Count, now.Count); i++) m = Math.Max(m, math.distance(before[i], now[i]));
        return m;
    }

    /// <summary>The overshoot against a twin (the lead's 16:4x): the largest |(a - a0) - (b - b0)| over the tips, a the move's host and b the twin.</summary>
    static double TwinChange(List<float3> a0, List<float3> a, List<float3> b0, List<float3> b)
    {
        double m = 0;
        int n = Math.Min(Math.Min(a0.Count, a.Count), Math.Min(b0.Count, b.Count));
        for (int i = 0; i < n; i++) m = Math.Max(m, math.length((a[i] - a0[i]) - (b[i] - b0[i])));
        return m;
    }

    sealed class IJ4Result
    {
        public List<float3> T0, T2;
        public List<List<float3>> Rec1 = new List<List<float3>>(), Rec2 = new List<List<float3>>();
        public int Dance0, DanceCarries, Moved, Particles, Instances;
        public List<string> Awake = new List<string>();
        public string LastCarry;
    }

    /// <summary>
    /// One run of IJ4's sequence on a new host at <paramref name="fps"/> with the capture rate set: dance_00 for 4 s, still until every instance
    /// sleeps (at most 10 s), the tips' deviations over 2 s after the 5-unit move (<paramref name="move"/>; the twin makes no move), the rule off,
    /// still again, 2 s after the move back. The two still waits' frame counts are written into <paramref name="waits"/> by the move's run and
    /// replayed by the twin.
    /// </summary>
    static IJ4Result IJ4Run(string fx, int fps, bool move, int[] waits)
    {
        float dt = 1f / fps;
        float capture = Time.captureDeltaTime;
        var r = new IJ4Result();
        var h3 = NewHost();
        try
        {
            Time.captureDeltaTime = dt;
            var k = fx == "BR-Chan" ? BrChan(h3) : fx == "HERO107" ? Hero(h3) : ChainRich(h3);
            var l = AllUnder(h3, k);
            int before0 = Carries(l);
            Anime(h3, k, 11, 5, 0, 0f, 1f);
            h3.Frames(10, dt);
            int dance0 = Carries(l);
            r.Dance0 = dance0 - before0;
            h3.Frames(4 * fps, dt);
            r.DanceCarries = Carries(l) - dance0;
            Idle(h3, k);
            if (move) { waits[0] = 0; for (; waits[0] < 10 * fps && !l.All(c => c.Asleep); waits[0]++) h3.Frames(1, dt); }
            else for (int f = 0; f < waits[0]; f++) h3.Frames(1, dt);
            r.Awake = l.Where(c => !c.Asleep).Select(c => c.Part).ToList();
            r.T0 = TipDeviations(l);
            int c0 = Carries(l);
            if (move) Place(h3, k, new Vector3(5f, 0f, 0f));
            for (int f = 0; f < 2 * fps; f++) { h3.Frames(1, dt); r.Rec1.Add(TipDeviations(l)); }
            r.Moved = Carries(l) - c0;
            // the rule off (the spec's "jumpDistance 10" is beyond the value's limit 5: the kernel's carry rule switched off instead)
            ChainInstance.CarryRuleOffForTests = true;
            if (move) { waits[1] = 0; for (; waits[1] < 10 * fps && !l.All(c => c.Asleep); waits[1]++) h3.Frames(1, dt); }
            else for (int f = 0; f < waits[1]; f++) h3.Frames(1, dt);
            r.T2 = TipDeviations(l);
            if (move) Place(h3, k, new Vector3(0f, 0f, 0f));
            for (int f = 0; f < 2 * fps; f++) { h3.Frames(1, dt); r.Rec2.Add(TipDeviations(l)); }
            r.Particles = l.Sum(c => c.Particles);
            r.Instances = l.Count;
            r.LastCarry = l.Select(c => c.LastCarry).FirstOrDefault(x => x.HasValue)?.Move.ToString("F3");
            return r;
        }
        finally { ChainInstance.CarryRuleOffForTests = false; Time.captureDeltaTime = capture; h3.Dispose(); }
    }

    static void Headless_C_Rich()
    {
        // IL2: the rings of the chain-rich variant, and the vanilla back hair that is not one
        var h = NewHost();
        try
        {
            var k = ChainRich(h);
            Idle(h, k);
            string skirt = ClothPartKeys.Canonical("clothes:bottom"), hair = ClothPartKeys.Canonical("hair:back");
            HairUse(h, k, skirt);
            HairUse(h, k, hair);
            h.Frames(2);
            Group("IL2", "the pleated skirt is a ring of 6 and «Straight2» a ring of 19, found without a definition", () =>
            {
                var s = Inst(h, k, skirt); var a = Inst(h, k, hair);
                Info($"skirt: {s?.Strands.Count} strands, rule {s?.Neighbours.Rule}, ring {s?.Neighbours.RingSize}, largest gap {F(s?.Neighbours.LargestGap ?? 0, 1)} deg (census 74.1), {s?.Neighbours.Pairs.Count} pairs, {s?.LateralPairs} constraints");
                Info($"«Straight2»: {a?.Strands.Count} strands, rule {a?.Neighbours.Rule}, ring {a?.Neighbours.RingSize}, largest gap {F(a?.Neighbours.LargestGap ?? 0, 1)} deg (census 67.7), {a?.Neighbours.Pairs.Count} pairs, {a?.LateralPairs} constraints");
                Check("the pleated skirt: a ring of 6", s != null && s.Neighbours.Rule == ChainNeighbourRule.Ring && s.Neighbours.RingSize == 6, $"{s?.Neighbours.Rule} {s?.Neighbours.RingSize}");
                Check($"«Straight2»: a ring of 19 (the product's build: {a?.Neighbours.Pairs.Count} pairs, {a?.LateralPairs} constraints; the census records (prefab TRS, S0-8): 19 pairs, 231 constraints)",
                      a != null && a.Neighbours.Rule == ChainNeighbourRule.Ring && a.Neighbours.RingSize == 19, $"{a?.Neighbours.Rule} {a?.Neighbours.RingSize}");
            });
        }
        finally { h.Dispose(); }
        Group("IL2c", "control: the vanilla back hair p_c_hair_b_01_03 is not a ring", () =>
        {
            var h2 = NewHost();
            try
            {
                var k = BrChan(h2);
                h2.Ok(new { cmd = "chara.edit.item", key = k, path = "chara.hair.back.item", @ref = VanillaBackHair }, "the vanilla back hair");
                h2.Rt.ApplyNow();
                string hair = ClothPartKeys.Canonical("hair:back");
                HairUse(h2, k, hair);
                h2.Frames(2);
                var a = Inst(h2, k, hair);
                Info($"p_c_hair_b_01_03: {a?.Strands.Count} strands, rule {a?.Neighbours.Rule}, {a?.Neighbours.Pairs.Count} pairs");
                Check("not a ring (present: an instance with strands > 0)", a != null && a.Strands.Count > 0 && a.Neighbours.Rule != ChainNeighbourRule.Ring, $"{a?.Neighbours.Rule}");
            }
            finally { h2.Dispose(); }
        });

        // IJ4 / IJ5 on the three fixtures
        foreach (var fx in new[] { "BR-Chan", "HERO107", "chain-rich" })
        {
            Group("IJ4 " + fx, "the carry rule: a 5-unit move carried with no overshoot (against a twin run without the move); no carry in dance_00 at 20, 60, 144 fps; the rule off: overshoot", () =>
            {
                foreach (int fps in new[] { 20, 60, 144 })
                {
                    // the lead's ruling of 16:4x: the overshoot is the move's run against a twin run stepped the same frames from the identical state
                    // without the move (one host at a time: a second host stops the first one's bridge); the capture rate at the row's rate (the spec's
                    // capture time), so a field bake ends in the frame it is due and the two runs stay equal (their tips before the move printed)
                    var waits = new int[2];
                    var a = IJ4Run(fx, fps, true, waits);
                    var t = IJ4Run(fx, fps, false, waits);
                    bool equal = a.T0.Count == t.T0.Count && a.T0.Zip(t.T0, (x, y) => math.all(x == y)).All(x => x);
                    double over = 0, alone = 0, drift = 0, over2 = 0;
                    for (int f = 0; f < Math.Min(a.Rec1.Count, t.Rec1.Count); f++)
                    {
                        over = Math.Max(over, TwinChange(a.T0, a.Rec1[f], t.T0, t.Rec1[f]));
                        alone = Math.Max(alone, TipChange(a.T0, a.Rec1[f]));
                        drift = Math.Max(drift, TipChange(t.T0, t.Rec1[f]));
                    }
                    for (int f = 0; f < Math.Min(a.Rec2.Count, t.Rec2.Count); f++) over2 = Math.Max(over2, TwinChange(a.T2, a.Rec2[f], t.T2, t.Rec2[f]));
                    Info($"{fx} {fps} fps: the clip's first frames from the T-pose carried {a.Dance0} (a pose jump: correct); asleep before the move {a.Instances - a.Awake.Count} of {a.Instances} after {waits[0]} frames"
                         + (a.Awake.Count > 0 ? $" (awake: {string.Join(", ", a.Awake)})" : "") + $"; the twin's tips equal the move run's before the move: {equal}; the twin's own drift over the span {G(drift)}; the move run alone (the old form) {G(alone)}");
                    // the lead's ruling of 16:0x: the control (the rule off >= 1) judged on BR-Chan and chain-rich; on HERO107 (chains shorter than the bar) printed with its ratio
                    bool controlJudged = fx != "HERO107";
                    if (!controlJudged) Info($"{fx} {fps} fps: the rule off overshoot {G(over2)}, {G(over > 0 ? over2 / over : double.PositiveInfinity)} x the rule on (chains shorter than the bar: not judged)");
                    // the lead's ruling of 19:1x: chain-rich's overshoot printed, not judged until K6 (its «Straight2» never sleeps and drifts: K6's subject)
                    bool overJudged = fx != "chain-rich";
                    if (!overJudged) Info($"{fx} {fps} fps: the overshoot against the twin {G(over)} (printed, not judged until K6: «Straight2» never sleeps)");
                    Check($"{fps} fps: 0 carries in dance_00; the 5-unit move carried ({a.Moved} > 0)" + (overJudged ? " with overshoot <= 0.01 against the twin" : "") + (controlJudged ? "; the rule off: overshoot >= 1" : "") + $" (present: {a.Instances} instances, {a.Particles} particles)",
                          a.DanceCarries == 0 && a.Moved > 0 && (!overJudged || over <= 0.01) && (!controlJudged || over2 >= 1) && a.Particles > 0,
                          $"dance carries {a.DanceCarries}, overshoot {G(over)}, off {G(over2)}; last carry {a.LastCarry}");
                }
            });
        }

        Group("IJ5", "maxSpeed 10: no particle's speed relative to its animated point above it; maxSpeed 0: some above 10 in dance_00", () =>
        {
            var h4 = NewHost();
            try
            {
                var k = ChainRich(h4);
                var l = AllUnder(h4, k);
                // the animated points' velocity over a frame: the positions before the frame kept here (the kernel's own A0 is the frame's end after it)
                var prev = new Dictionary<ChainInstance, float3[]>();
                void Keep() { foreach (var c in l) if (c.State != null) prev[c] = c.State.A.ToArray(); }
                double Fastest()
                {
                    double m = 0;
                    foreach (var c in l)
                    {
                        var s = c.State;
                        if (s == null || !prev.TryGetValue(c, out var a0) || a0.Length != s.Count) continue;
                        for (int i = 0; i < s.Count; i++)
                        {
                            if (c.IsRoot(i)) continue;
                            float3 av = (s.A[i] - a0[i]) * 60f;
                            m = Math.Max(m, math.length(s.V[i] - av));
                        }
                    }
                    return m;
                }
                Anime(h4, k, 11, 5, 0, 0f, 1f);
                double free = 0;
                for (int f = 0; f < 240; f++) { Keep(); h4.Frames(1); free = Math.Max(free, Fastest()); }
                foreach (var c in l) HairSet(h4, k, c.Part, new { maxSpeed = 10f });
                Anime(h4, k, 11, 5, 0, 0f, 1f);
                double limited = 0;
                for (int f = 0; f < 240; f++) { Keep(); h4.Frames(1); limited = Math.Max(limited, Fastest()); }
                Check($"maxSpeed 10: the largest relative speed <= 10.0001 (present: without the limit {F(free, 2)} > 10)", limited <= 10.0001 && free > 10, $"with the limit {G(limited)}");
            }
            finally { h4.Dispose(); }
        });
    }

    static void HairSet(Host h, string k, string part, object values)
    {
        h.Ok(new { cmd = "hair.set", key = k, part, values }, $"hair.set {part}");
        h.Rt.ApplyNow();
    }
}
