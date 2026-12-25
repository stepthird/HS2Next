// ChainTest, the paint's effect on the instance (spec 12; IP2r, IP3r, IP7r: R's part of IP; the commands and the tool are C's and U's) and a store-like
// definition replacing the rule (IL4r).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class ChainTest
{
    /// <summary>Paints every particle of one chain of the part (by root name) with one value on a channel, through S's edit, applied at once.</summary>
    static void PaintChain(Host h, string k, string part, string root, int particles, string channel, int value, int length = -1)
    {
        EditBlock(h, k, b =>
        {
            var e = b.Chains.FirstOrDefault(x => ClothPartKeys.Same(x.Part, part));
            if (e == null) return "no entry for " + part;
            int n = length < 0 ? particles : length;
            if (length >= 0)
            {
                // a stored array of another length (a swap's leftover): written as it is
                var pc = e.Paint.TryGetValue(root, out var x) ? x : (e.Paint[root] = new ClothPaintedChain());
                var arr = Enumerable.Repeat(value, n).ToArray();
                if (channel == ClothPaintedChain.ShapeName) pc.Shape = arr; else pc.Angle = arr;
                return null;
            }
            return ClothEdits.SetPaint(e, root, particles, channel, Enumerable.Range(0, particles).Select(i => new KeyValuePair<int, int>(i, value)), out _, out _);
        });
        h.Frames(1);
    }

    static void Headless_I_Paint()
    {
        var h = NewHost();
        try
        {
            var br = BrChan(h);
            Idle(h, br);
            string hair = ClothPartKeys.Canonical("hair:back");
            HairUse(h, br, hair);
            h.Frames(30);
            var ch = Inst(h, br, hair);
            if (ch == null) { Check("the back hair's instance", false); return; }
            var c0 = ch.Chains[0];
            string root = c0.RootName;
            int count = c0.ParticleCount;
            int first = Enumerable.Range(0, ch.Particles).First(i => ch.ChainOf(i) == 0 && !ch.IsRoot(i));

            Group("IP2r", "shape 200 % on a chain: its particles' shape doubles (the kernel's stiffness k twice the mapped one)", () =>
            {
                float s0 = ch.State.Params[first].Shape;
                PaintChain(h, br, hair, root, count, ClothPaintedChain.ShapeName, 200);
                float s1 = ch.State.Params[first].Shape;
                int otherChain = Enumerable.Range(0, ch.Particles).FirstOrDefault(i => ch.ChainOf(i) != 0 && !ch.IsRoot(i));
                bool otherSame = otherChain <= 0 || ch.State.Params[otherChain].Shape == s0;
                Check($"{root}: the shape {G(s0)} -> {G(s1)} (x2 within 1e-6); another chain's unchanged (the radius of the paint: its chain only)",
                      Math.Abs(s1 - 2 * s0) <= 1e-6 && otherSame && s0 > 0, "");
                EditBlock(h, br, b => { ClothEdits.ClearPaint(b.Chains.First(x => ClothPartKeys.Same(x.Part, hair))); return null; });
                h.Frames(1);
            });

            Group("IP3r", "an angle of 10 degrees caps the cone: the kernel's cone 2 sin(5 deg); after a swing every painted particle within it of its target", () =>
            {
                PaintChain(h, br, hair, root, count, ClothPaintedChain.AngleName, 10);
                float rho = ch.State.RhoF[first];
                Place(h, br, Vector3.zero, new Vector3(0f, 70f, 0f));
                double worst = 0;
                for (int f = 0; f < 10; f++)
                {
                    h.Frames(1);
                    for (int i = 0; i < ch.Particles; i++)
                    {
                        if (ch.ChainOf(i) != 0 || ch.IsRoot(i) || ch.State.Len[i] < 1e-4f || (ch.State.ChainFlags[i] & ChainState.FlagContact) != 0) continue;   // contacts are last: they may leave the cone
                        float d = math.distance(ch.State.X[i], ch.State.Tgt[i]) - ch.State.RhoF[i] * ch.State.Len[i];
                        worst = Math.Max(worst, d);
                    }
                }
                Place(h, br, Vector3.zero, Vector3.zero);
                EditBlock(h, br, b => { ClothEdits.ClearPaint(b.Chains.First(x => ClothPartKeys.Same(x.Part, hair))); return null; });
                h.Frames(10);
                Check($"the cone factor {G(rho)} = 2 sin(5 deg) {G(2 * Math.Sin(Math.PI / 36))} (1e-6); no painted particle beyond its cone by more than 1e-3 (worst {G(worst)}) after the turn",
                      Math.Abs(rho - 2 * Math.Sin(Math.PI / 36)) <= 1e-6 && worst <= 1e-3, "");
            });

            Group("IP7r", "painted arrays that do not fit the chain (a swap's leftover) are kept and not used: hair.paintMismatch", () =>
            {
                float s0 = ch.State.Params[first].Shape;
                PaintChain(h, br, hair, root, count, ClothPaintedChain.ShapeName, 300, count + 2);
                float s1 = ch.State.Params[first].Shape;
                bool finding = ch.Findings.Contains(ChainFindings.PaintMismatch) && ch.PaintMismatch.Contains(root);
                bool kept = BlockOf(h, br).Chains.First(x => ClothPartKeys.Same(x.Part, hair)).PaintOf(root)?.Shape?.Length == count + 2;
                EditBlock(h, br, b => { ClothEdits.ClearPaint(b.Chains.First(x => ClothPartKeys.Same(x.Part, hair))); return null; });
                h.Frames(1);
                Check($"an array of {count + 2} for {count} particles: the shape unchanged ({G(s0)} = {G(s1)}), the finding names {root}, the array kept", s1 == s0 && finding && kept, "");
            });

            Group("IL4r", "a definition in the entry replaces the rule's pairs; back to the rule without it", () =>
            {
                var rulePairs = ChainNeighbours.PairNames(ch.RuleNeighbours, ch.Strands);
                if (ch.Strands.Count < 2) { Check("two strands", false); return; }
                string a = ch.Strands[0].Name, b2 = ch.Strands[ch.Strands.Count - 1].Name;
                var def = new ClothChainNeighbours { Pairs = new List<string[]> { new[] { a, b2 } } };
                EditBlock(h, br, b => ClothEdits.SetNeighbours(b.Chains.First(x => ClothPartKeys.Same(x.Part, hair)), def, out _));
                h.Frames(1);
                bool defined = ch.Neighbours.Rule == ChainNeighbourRule.Definition && ch.Neighbours.Pairs.Count == 1;
                var names = ChainNeighbours.PairNames(ch.Neighbours, ch.Strands);
                EditBlock(h, br, b => ClothEdits.SetNeighbours(b.Chains.First(x => ClothPartKeys.Same(x.Part, hair)), null, out _));
                h.Frames(1);
                bool back = ch.Neighbours.Rule == ch.RuleNeighbours.Rule && ch.Neighbours.Pairs.Count == ch.RuleNeighbours.Pairs.Count;
                Check($"the definition's one pair [{string.Join(" | ", names.Select(p => p[0] + " ~ " + p[1]))}] in use (present: the rule's {rulePairs.Count} pairs differ); without it the rule's again",
                      defined && back && rulePairs.Count != 1, "");
            });
        }
        finally { h.Dispose(); }
    }
}
