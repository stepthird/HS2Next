// ChainTest IM5 (spec 6.4, 19.2): the residual stretch at the frame end on the chain-rich variant in dance_00 with contacts and lateral constraints. The lead's
// ruling of 2026-11-17 15:4x: judged (p99 <= 2 %) over the segments whose two particles had no contact in the frame's last substep (the kernel's contact flag);
// the segments held by a contact are reported beside it (their share, p50 / p99 / max, by category), named "a contact wins over length by design; the port turns
// the bone outward". Printed: by category (skirt chains, hair, accessories); by the contact (split by the skinned body field's distance at the particle: within
// its contact radius + 0.02 = the body field, else a garment or another shape); the 10 worst segments with part and depth; the control without the length
// kind (the kernel's test flag KindsOff through ChainInstance.KindsOffForTests).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;

public static partial class ChainTest
{
    struct StretchRow
    {
        public double S;
        public string Part, Cat, Contact;
        public int Particle, Depth;
        /// <summary>The segment's particle or its parent in contact in the last substep.</summary>
        public bool Held;
    }

    static string CategoryOf(string part) =>
        ClothPartKeys.KindOf(part) == ClothPartKeys.Kind.Hair ? "hair" : ClothPartKeys.KindOf(part) == ClothPartKeys.Kind.Clothes ? "skirt chains" : "accessories";

    static List<StretchRow> StretchRows(Host h, string k, List<ChainInstance> l, int frames)
    {
        var rows = new List<StretchRow>();
        var cc = Chara(h, k);
        for (int f = 0; f < frames; f++)
        {
            h.Frames(1);
            if (f < 60) continue;
            foreach (var c in l)
            {
                var s = c.State;
                if (s == null) continue;
                for (int i = 0; i < s.Count; i++)
                {
                    int j = c.ParentOf(i);
                    if (j < 0 || s.Len[i] < 1e-4f) continue;
                    double st = Math.Abs(math.distance(s.XOut[i], s.XOut[j]) / s.Len[i] - 1.0);   // what the port reads (the lead's 15:5x)
                    string contact = "none";
                    bool held = (s.ChainFlags[i] & ChainState.FlagContact) != 0 || (s.ChainFlags[j] & ChainState.FlagContact) != 0;
                    if (held)
                    {
                        int at = (s.ChainFlags[i] & ChainState.FlagContact) != 0 ? i : j;
                        contact = cc != null && BodyAt(cc, s.X[at], out float d, out _) && d < s.Radius[at] + 0.02f ? "body field" : "garment or shape";
                    }
                    int depth = 0;
                    for (int p = j; p >= 0; p = c.ParentOf(p)) depth++;
                    rows.Add(new StretchRow { S = st, Part = c.Part, Cat = CategoryOf(c.Part), Contact = contact, Particle = i, Depth = depth, Held = held });
                }
            }
        }
        return rows;
    }

    static string Quant(List<double> v)
    {
        if (v.Count == 0) return "none";
        v.Sort();
        double Q(double q) => v[(int)Math.Min(v.Count - 1, Math.Floor(q * v.Count))];
        return $"p50 {F(100 * Q(0.5), 3)} %, p90 {F(100 * Q(0.9), 3)} %, p99 {F(100 * Q(0.99), 3)} %, max {F(100 * v[v.Count - 1], 3)} % ({v.Count} segment-frames)";
    }

    static void Headless_L_Stretch()
    {
        Group("IM5", "the residual stretch at the frame end, chain-rich in dance_00 with contacts and lateral constraints: p99 <= 2 % over the segments without a contact (the lead's ruling 15:4x)", () =>
        {
            List<StretchRow> on, off;
            var h = NewHost();
            try
            {
                var k = ChainRich(h);
                var l = AllUnder(h, k);
                Anime(h, k, 11, 5, 0, 0f, 1f);
                on = StretchRows(h, k, l, 240);
            }
            finally { h.Dispose(); }
            var h2 = NewHost();
            int was = ChainInstance.KindsOffForTests;
            try
            {
                ChainInstance.KindsOffForTests = 1 << (ChainKinds.Length - 6);
                var k = ChainRich(h2);
                var l = AllUnder(h2, k);
                Anime(h2, k, 11, 5, 0, 0f, 1f);
                off = StretchRows(h2, k, l, 240);
            }
            finally { ChainInstance.KindsOffForTests = was; h2.Dispose(); }
            var free = on.Where(r => !r.Held).ToList();
            var held = on.Where(r => r.Held).ToList();
            Measure("IM5 without a contact: " + Quant(free.Select(r => r.S).ToList()));
            foreach (var g in free.GroupBy(r => r.Cat).OrderBy(g => g.Key, StringComparer.Ordinal)) Info($"without a contact, {g.Key}: " + Quant(g.Select(r => r.S).ToList()));
            Info($"held by a contact (a contact wins over length by design; the port turns the bone outward): {F(on.Count == 0 ? double.NaN : 100.0 * held.Count / on.Count, 2)} % of the segment-frames; " + Quant(held.Select(r => r.S).ToList()));
            foreach (var g in held.GroupBy(r => r.Cat).OrderBy(g => g.Key, StringComparer.Ordinal)) Info($"held, {g.Key}: " + Quant(g.Select(r => r.S).ToList()));
            foreach (var g in held.GroupBy(r => r.Contact).OrderBy(g => g.Key, StringComparer.Ordinal)) Info($"held, by the contact {g.Key}: " + Quant(g.Select(r => r.S).ToList()));
            Info("all segments: " + Quant(on.Select(r => r.S).ToList()));
            foreach (var r in free.OrderByDescending(r => r.S).Take(10)) Info($"worst without a contact: {r.Part} particle {r.Particle} (depth {r.Depth}): {F(100 * r.S, 2)} %");
            foreach (var r in held.OrderByDescending(r => r.S).Take(5)) Info($"worst held: {r.Part} particle {r.Particle} (depth {r.Depth}, {r.Contact}): {F(100 * r.S, 2)} %");
            var fs = free.Select(r => r.S).OrderBy(x => x).ToList();
            var alloff = off.Where(r => !r.Held).Select(r => r.S).OrderBy(x => x).ToList();
            double p99 = fs.Count > 0 ? fs[(int)Math.Min(fs.Count - 1, Math.Floor(0.99 * fs.Count))] : double.NaN;
            double p99off = alloff.Count > 0 ? alloff[(int)Math.Min(alloff.Count - 1, Math.Floor(0.99 * alloff.Count))] : double.NaN;
            Info($"the control without the length kind: p99 {F(100 * p99off, 2)} % over its segments without a contact");
            Check($"p99 {F(100 * p99, 3)} % <= 2 % over {fs.Count} segment-frames without a contact (present: the control without the length kind {F(100 * p99off, 2)} % > 2 %)",
                  fs.Count > 0 && p99 <= 0.02 && p99off > 0.02, "");
        });
    }
}
