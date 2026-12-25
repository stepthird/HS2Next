// UndressKernelTest on synthetic fixtures: OM1 the openings (boundary loops, the radius and island rules, pairs, the `front`
// rule, a limb that left, the main openings), OM2 and OM11 the step-end report (the limit, the order, the cap, the preference
// key, through ClothSolver.Step), OM3 the split plane of a vertex's fan, OM4 the Detached flag, OM7 the stages of a bounded move.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Collections;
using Unity.Mathematics;

public static partial class UndressKernelTest
{
    static void Headless_A_Synthetic()
    {
        Group("OM1", "openings: a tube with two rims, a 14-edge button hole and a small second island; a pair; an open front", () =>
        {
            // the tube: 64 segments x 41 rings, radius 1, height 2 (ring spacing 0.05); a hole of 3 x 4 quads (14 boundary edges)
            const int S = 64, R = 41;
            var tube = Tube(S, R, 1f, 2f, float3.zero, 360f, (i, k) => i >= 10 && i < 13 && k >= 10 && k < 14);
            var ann = Annulus(16, 0.5f, 0.6f, new float3(5f, 1f, 0f));
            var m = Join(tube, ann);
            using (var g = BuildGraph(m.v, m.idx))
            {
                var res = ClothOpenings.Loops(g);
                var loops = res.Loops;
                Info($"particles {g.ParticleCount}, triangles {g.Triangles.Length}, islands {g.IslandCount} (sizes {string.Join(", ", res.IslandSize)}), boundary edges {res.BoundaryEdges}, open chains {res.OpenChains}");
                foreach (var l in loops) Info($"loop from {l.Particles[0]}: {l.Edges} edges, island {l.Island} (counted {ClothOpenings.Counted(res, l.Island)}), centre ({G(l.Centre.x)}, {G(l.Centre.y)}, {G(l.Centre.z)}), radius {G(l.Radius)}, opening {ClothOpenings.IsOpening(res, l)}, reversed {l.Reversed}");
                Check("loops found (present: loops >= 3)", loops.Count >= 3 && loops.Count == 5 && res.OpenChains == 0, $"loops {loops.Count} (want 5: two rims, the button, the second island's two), open chains {res.OpenChains}");
                var op = ClothOpenings.Openings(res);
                bool rims = op.Count == 2 && op[0].Particles[0] == 0 && op[1].Particles[0] == (R - 1) * S && op.All(o => o.Edges == S && math.abs(o.Radius - 1f) < 1e-4f && o.Island == g.Island[0]);
                Check("two openings, the rims, in particle order with their radii", rims,
                      string.Join("; ", op.Select(o => $"from {o.Particles[0]}: {o.Edges} edges, radius {G(o.Radius)}, island {o.Island}")));
                var button = loops.FirstOrDefault(l => l.Edges == 14);
                Check("the 14-edge button loop is excluded (radius under 0.25, its island counted)", button != null && !ClothOpenings.IsOpening(res, button) && ClothOpenings.Counted(res, button.Island) && button.Radius < ClothOpenings.MinRadius,
                      button == null ? "no 14-edge loop" : $"from {button.Particles[0]}, radius {G(button.Radius)}, counted {ClothOpenings.Counted(res, button.Island)}");
                var second = loops.Where(l => l.Island != g.Island[0]).ToList();
                Check("the second island's loops are excluded (16 edges, radius >= 0.25, the island under a quarter of the largest)",
                      second.Count == 2 && second.All(l => l.Edges == 16 && l.Radius >= ClothOpenings.MinRadius && !ClothOpenings.Counted(res, l.Island) && !ClothOpenings.IsOpening(res, l)),
                      string.Join("; ", second.Select(l => $"{l.Edges} edges, radius {G(l.Radius)}, island {l.Island} of {res.IslandSize[l.Island]} particles (largest {res.LargestIslandSize})")));
                // each loop runs as its first edge's triangle orients it: every step (p_k -> p_k+1) is a half-edge of a triangle
                var half = new HashSet<long>();
                for (int t = 0; t < g.Triangles.Length; t++)
                {
                    int3 f = g.Triangles[t];
                    half.Add(((long)f.x << 32) | (uint)f.y); half.Add(((long)f.y << 32) | (uint)f.z); half.Add(((long)f.z << 32) | (uint)f.x);
                }
                int along = 0, total = 0;
                foreach (var l in loops)
                    for (int k = 0; k < l.Edges; k++)
                    {
                        int p = l.Particles[k], q = l.Particles[(k + 1) % l.Edges];
                        total++;
                        if (half.Contains(((long)p << 32) | (uint)q)) along++;
                    }
                Check("every loop runs along its triangles' winding (a consistently wound mesh)", along == total && total > 0, $"{along} of {total} loop edges");
                // the front rule and a limb that left, on the rims (axis down for the bottom rim)
                var up = new float3(0f, 1f, 0f);
                Check("a full rim is not a `front` (extent along its axis 0 < radius)", !ClothOpenings.IsFront(op[0], g.Reference, up) && !ClothOpenings.IsFront(op[1], g.Reference, up),
                      $"extents {G(ClothOpenings.Extent(op[0], g.Reference, up))}, {G(ClothOpenings.Extent(op[1], g.Reference, up))}");
                var down = -up;
                bool left1 = ClothOpenings.Left(new float3(0f, -1.2f, 0f), down, float3.zero, 1f);
                bool left0 = ClothOpenings.Left(new float3(0f, -0.8f, 0f), down, float3.zero, 1f);
                Check("a limb has left a ring whose centre lies beyond the limb's end by more than its radius", left1 && !left0, $"1.2 beyond, radius 1: {left1}; 0.8 beyond: {left0}");
                var main = ClothOpenings.MainOpenings(op, op.Select(_ => true).ToList());
                Check("the main opening of the tube is its lowest rim", main.Count == 1 && main[0] == 0, "main " + string.Join(", ", main));
                // the filter follows its options (the lead's ruling 02:59): every loop is returned, the spec's rule is the default
                var def = ClothOpeningRule.Default;
                int nDefault = ClothOpenings.Openings(res, def).Count;
                var smallRadius = def; smallRadius.MinRadius = 0.1f;
                var anyIsland = def; anyIsland.IslandShare = 0.01f;
                var manyEdges = def; manyEdges.MinEdges = 65;
                int nSmall = ClothOpenings.Openings(res, smallRadius).Count, nAny = ClothOpenings.Openings(res, anyIsland).Count, nMany = ClothOpenings.Openings(res, manyEdges).Count;
                Check("the opening filter is a function of its options, the spec's values the default (every loop returned)",
                      def.MinEdges == 8 && def.MinRadius == 0.25f && def.IslandShare == 0.25f && nDefault == 2 && nSmall == 3 && nAny == 4 && nMany == 0 && loops.Count == 5,
                      $"default (8, 0.25, 0.25): {nDefault}; radius 0.1: {nSmall} (the button joins); island share 0.01: {nAny} (the second island joins); 65 edges: {nMany}; loops {loops.Count}");
            }

            // a pair: two equal tubes, each island counted, a main opening each
            var pair = Join(Tube(32, 21, 0.5f, 1f, float3.zero), Tube(32, 21, 0.5f, 1f, new float3(3f, 0f, 0f)));
            using (var g = BuildGraph(pair.v, pair.idx))
            {
                var res = ClothOpenings.Loops(g);
                var op = ClothOpenings.Openings(res);
                var main = ClothOpenings.MainOpenings(op, op.Select(_ => true).ToList());
                Check("a pair: both islands count, four openings, a main opening each (the lower rims)",
                      g.IslandCount == 2 && op.Count == 4 && op.All(o => ClothOpenings.Counted(res, o.Island)) && main.Count == 2 && op[main[0]].Island != op[main[1]].Island && main.All(k => op[k].Centre.y < 0.5f),
                      $"islands {g.IslandCount} ({string.Join(", ", res.IslandSize)}), openings {op.Count}, main {string.Join(", ", main.Select(k => $"island {op[k].Island} y {G(op[k].Centre.y)}"))}");
            }

            // an open front: a tube sheet over 270 degrees: its boundary is one loop (hem, front edges, collar) longer along its axis than its radius
            var front = Tube(48, 21, 0.5f, 2f, float3.zero, 270f);
            using (var g = BuildGraph(front.v, front.idx))
            {
                var res = ClothOpenings.Loops(g);
                var l = res.Loops.FirstOrDefault();
                float ext = l != null ? ClothOpenings.Extent(l, g.Reference, new float3(0f, 1f, 0f)) : 0f;
                Check("an open front: one loop, extent along the axis > its mean radius, so `front`", res.Loops.Count == 1 && l.Edges == 2 * 47 + 2 * 20 && ClothOpenings.IsFront(l, g.Reference, new float3(0f, 1f, 0f)),
                      l == null ? "no loop" : $"loops {res.Loops.Count}, edges {l.Edges}, extent {G(ext)}, radius {G(l.Radius)}, opening {ClothOpenings.IsOpening(res, l)}");
            }
        });

        Group("OM2", "the step-end report: the limit, the order (ratio, then index), at most 8 a step, through ClothSolver.Step", () =>
        {
            // a strip of 12 x 2 vertices at spacing 0.125 (lengths and ratios exact in binary)
            var strip = Sheet(12, 2, 0.125f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            using (var g = BuildGraph(strip.v, strip.idx))
            using (var into = new NativeList<ClothTearCandidate>(8, Allocator.TempJob))
            {
                var rest = new NativeArray<float>(g.EdgeRest, Allocator.TempJob);
                try
                {
                // one edge at ratio 7: its rest a seventh of its length
                int e7 = Enumerable.Range(0, g.Edges.Length).First(e => math.abs(g.EdgeRest[e] - 0.125f) < 1e-6f);
                rest[e7] = g.EdgeRest[e7] / 7f;
                int over6 = ClothTear.Overstretched(g.Reference, g.Edges, rest, 6f, into, 8);
                float ratio = into.Length > 0 ? into[0].Ratio : 0f;
                bool at6 = over6 == 1 && into.Length == 1 && into[0].Edge == e7;
                int over75 = ClothTear.Overstretched(g.Reference, g.Edges, rest, 7.5f, into, 8);
                Check("an edge at ratio 7 is reported at limit 6 and not at 7.5 (present: its ratio)", at6 && over75 == 0 && into.Length == 0 && math.abs(ratio - 7f) < 1e-5f,
                      $"edge {e7} ({g.Edges[e7].x}, {g.Edges[e7].y}): ratio {G(ratio)}; at 6: over {over6}; at 7.5: over {over75}");
                // (the lead's ruling 07:36 (4)) a tiny rest is measured against half the median rest: the same edge (rest 0.125 / 7, length 0.125) is not
                // reported at limit 6 when its rest is taken as at least half the strip's median rest (0.0625: ratio 2)
                float minRest = ClothTear.MinRestOf(g);
                int overTiny = ClothTear.Overstretched(g.Reference, g.Edges, rest, 6f, into, 8, minRest);
                int overTiny1 = ClothTear.Overstretched(g.Reference, g.Edges, rest, 1.9f, into, 8, minRest);
                float ratioFloor = into.Length > 0 ? into[0].Ratio : 0f;
                Check("a tiny-rest edge is measured against half the median rest: not reported at limit 6, reported at 1.9 with ratio 2 (present: the floor 0.0625)",
                      math.abs(minRest - 0.0625f) < 1e-7f && overTiny == 0 && overTiny1 == 1 && into.Length == 1 && into[0].Edge == e7 && math.abs(ratioFloor - 2f) < 1e-5f,
                      $"half the median rest {G(minRest)}; at 6: over {overTiny}; at 1.9: over {overTiny1}, ratio {G(ratioFloor)}");
                // twelve edges over: ratios 9, 8, 8 (equal bits: index order), 7.5, ... ; at most 8 taken
                for (int e = 0; e < rest.Length; e++) rest[e] = g.EdgeRest[e];
                var unit = Enumerable.Range(0, g.Edges.Length).Where(e => g.EdgeRest[e] == 0.125f).ToList();
                float[] ratios = { 9f, 8f, 8f, 7.5f, 7f, 6.5f, 10f, 6.25f, 12f, 6.125f, 11f, 16f };
                var chosen = new List<(int e, float r)>();
                for (int k = 0; k < ratios.Length && k < unit.Count; k++) { int e = unit[(k * 5) % unit.Count]; if (chosen.Any(c => c.e == e)) e = unit.First(x => chosen.All(c => c.e != x)); rest[e] = 0.125f / ratios[k]; chosen.Add((e, ratios[k])); }
                int over = ClothTear.Overstretched(g.Reference, g.Edges, rest, 6f, into, ClothTear.MaxPerStep);
                var taken = Enumerable.Range(0, into.Length).Select(k => into[k]).ToList();
                var want = chosen.OrderByDescending(c => 0.125f / (0.125f / c.r)).ThenBy(c => c.e).Take(8).Select(c => c.e).ToList();
                bool order = taken.Select(c => c.Edge).SequenceEqual(want);
                var eights = taken.Where(c => c.Ratio == taken.Where(x => math.abs(x.Ratio - 8f) < 1e-4f).Select(x => x.Ratio).FirstOrDefault()).Select(c => c.Edge).ToList();
                Check("at most 8 taken of 12 over, ordered by ratio descending, then edge index (equal ratios by index)", over == ratios.Length && taken.Count == 8 && order && eights.Count == 2 && eights[0] < eights[1],
                      $"over {over}, taken {taken.Count}: " + string.Join(", ", taken.Select(c => $"e{c.Edge} {G(c.Ratio)}")) + $"; the two at 8: {string.Join(" < ", eights)}");
                }
                finally { rest.Dispose(); }
            }

            // through ClothSolver.Step: a strip pinned at its left end, its right end pulled 10 units in one step (grab compliance 1e-9)
            var big = Sheet(21, 3, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            string shaOff = null, shaOn = null, repDirect = null, repStep = null;
            int overStep = 0, overState = 0, overOff = -1, taken0 = 0;
            bool createdOff = true;
            foreach (bool armed in new[] { false, true })
                using (var sim = SimOf(big.v, big.idx, 0.5f))
                using (var col = new ClothCollision())
                {
                    var s = sim.State;
                    for (int i = 0; i < s.Count; i++) if (s.X[i].x < 0.05f) s.SetMaxDistance(i, 0f);
                    var prm = DragParams();
                    using (var start = new NativeArray<float3>(s.X, Allocator.TempJob)) ClothEditSolve.StartRests(sim.Graph, s, start, 0f, ClothEditSolve.DefaultShrinkMoved);
                    prm.TearLimit = armed ? ClothTear.DefaultLimit : 0f;
                    int c = Nearest(s.X, new float3(2f, 0f, 0.1f));
                    sim.Grabs.Add(1, s, c, 0.15f, 1e-9f);
                    sim.Grabs.MoveTo(1, s.X[c] + new float3(10f, 0f, 0f));
                    var st = sim.Step(col, prm);
                    if (!armed) { shaOff = Sha(s.X); overOff = st.Overstretched; createdOff = s.TearReport.IsCreated; continue; }
                    shaOn = Sha(s.X);
                    overStep = st.Overstretched; overState = s.TearOver; taken0 = s.TearReport.Length;
                    var dg = new Digest();
                    for (int k = 0; k < s.TearReport.Length; k++) { dg.Add(s.TearReport[k].Edge); dg.Add(s.TearReport[k].Ratio); }
                    repStep = dg.Hex;
                    using (var into = new NativeList<ClothTearCandidate>(8, Allocator.TempJob))
                    {
                        int o2 = ClothTear.Overstretched(sim.Graph, s, prm, into);
                        var d2 = new Digest();
                        for (int k = 0; k < into.Length; k++) { d2.Add(into[k].Edge); d2.Add(into[k].Ratio); }
                        repDirect = d2.Hex + "/" + o2;
                    }
                }
            Check("ClothSolver.Step with TearLimit 0 reports nothing and creates no report", overOff == 0 && !createdOff, $"overstretched {overOff}, report created {createdOff}");
            Check("with TearLimit 3 the step reports what a direct call on its end positions finds (present: over > 8)", overStep > 8 && overStep == overState && taken0 == ClothTear.MaxPerStep && repDirect == repStep + "/" + overStep,
                  $"over {overStep} (state {overState}), taken {taken0}, report {repStep?.Substring(0, 16)} = direct {repDirect?.Substring(0, 16)} ({repDirect?.Split('/')[1]})");
            Check("the report writes no particle: the step's positions equal the step's with the report off", shaOff == shaOn && shaOff != null, $"{shaOff?.Substring(0, 16)} vs {shaOn?.Substring(0, 16)}");
        });

        Group("OM11", "the tear preference key is 0 for every edge; the candidates' order is ratio descending, then index", () =>
        {
            var big = Sheet(21, 11, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            using (var sim = SimOf(big.v, big.idx, 0.5f))
            using (var col = new ClothCollision())
            using (var all = new NativeList<ClothTearCandidate>(64, Allocator.TempJob))
            {
                var s = sim.State;
                for (int i = 0; i < s.Count; i++) if (s.X[i].x < 0.05f) s.SetMaxDistance(i, 0f);
                var prm = DragParams();
                using (var start = new NativeArray<float3>(s.X, Allocator.TempJob)) ClothEditSolve.StartRests(sim.Graph, s, start, 0f, ClothEditSolve.DefaultShrinkMoved);
                int c = Nearest(s.X, new float3(2f, 0f, 0.5f));
                sim.Grabs.Add(1, s, c, 0.3f, 1e-9f);
                sim.Grabs.MoveTo(1, s.X[c] + new float3(2f, 0.5f, 0.3f));
                sim.Step(col, prm);
                int nonZero = 0;
                for (int e = 0; e < sim.Graph.Edges.Length; e++) if (ClothTear.Preference(e) != 0f) nonZero++;
                prm.TearLimit = 1.5f;
                int over = ClothTear.Overstretched(sim.Graph, s, prm, all, 100000);
                var list = Enumerable.Range(0, all.Length).Select(k => all[k]).ToList();
                var sorted = list.OrderByDescending(x => x.Ratio).ThenBy(x => x.Edge).ToList();
                bool same = list.Select(x => x.Edge).SequenceEqual(sorted.Select(x => x.Edge));
                bool distinctRatios = list.Select(x => x.Ratio).Distinct().Count() >= 2;
                Check("Preference(edge) is 0 for every edge and in every candidate", nonZero == 0 && list.All(x => x.Preference == 0f), $"edges {sim.Graph.Edges.Length}, non-zero keys {nonZero}");
                Check("the candidates' order equals ratio descending, then index (present: candidates >= 2)", same && list.Count >= 2 && over == list.Count && distinctRatios,
                      $"candidates {list.Count} (over {over}); first {string.Join(", ", list.Take(5).Select(x => $"e{x.Edge} {G(x.Ratio)}"))}; last {string.Join(", ", list.Skip(Math.Max(0, list.Count - 3)).Select(x => $"e{x.Edge} {G(x.Ratio)}"))}");
                using (var top8 = new NativeList<ClothTearCandidate>(8, Allocator.TempJob))
                {
                    ClothTear.Overstretched(sim.Graph, s, prm, top8);
                    Check("the 8 taken are the first 8 of the full order", Enumerable.Range(0, top8.Length).Select(k => top8[k].Edge).SequenceEqual(list.Take(8).Select(x => x.Edge)), $"taken {top8.Length}");
                }
            }
        });

        Group("OM3", "the split plane: a fan of 6 divided 3 and 3; a one-sided plane tries the other end; neither -> skipped", () =>
        {
            // a regular fan of 6 around particle 0 in the xz plane
            var v = new List<float3> { float3.zero };
            for (int k = 0; k < 6; k++) { double a = Math.PI / 3 * k; v.Add(new float3((float)Math.Cos(a), 0f, (float)Math.Sin(a))); }
            var idx = new List<int>();
            for (int k = 1; k <= 6; k++) idx.AddRange(new[] { 0, k, k % 6 + 1 });
            using (var g = BuildGraph(v, idx))
            {
                var fans = ClothFans.Of(g.Triangles, g.ParticleCount);
                var pos = new List<int>();
                float a15 = (float)(Math.PI / 12);
                int fan = ClothTear.SplitSides(g.Reference, g.Triangles, fans, 0, new float3((float)Math.Cos(a15), 0f, (float)Math.Sin(a15)), pos);
                Check("a plane through the centre divides the fan of 6 into 3 and 3", fan == 6 && pos.Count == 3 && pos.SequenceEqual(pos.OrderBy(x => x)), $"fan {fan}, positive {pos.Count} (triangles {string.Join(", ", pos)})");
            }
            // a half disc around 0 (rim at 0, 45, 90, 135, 180 degrees): the edge to the 90-degree rim particle (3)
            var hv = new List<float3> { float3.zero };
            for (int k = 0; k < 5; k++) { double a = Math.PI / 4 * k; hv.Add(new float3((float)Math.Cos(a), 0f, (float)Math.Sin(a))); }
            var hidx = new List<int> { 0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 5 };
            using (var g = BuildGraph(hv, hidx))
            {
                var fans = ClothFans.Of(g.Triangles, g.ParticleCount);
                var pos = new List<int>();
                var ch = ClothTear.Choose(g.Reference, g.Triangles, fans, new int2(0, 3), pos);
                Check("neither end divides its fan: skipped", ch.Skipped && ch.Vertex == -1 && pos.Count == 0, $"skipped {ch.Skipped}, vertex {ch.Vertex}, fans 0: {fans.Count(0)}, 3: {fans.Count(3)}");
            }
            // the same half disc with two triangles beyond particle 3: 0 (4 triangles, the lower index on a tie) is one-sided, 3 divides 2 / 4
            var hv2 = new List<float3>(hv) { new float3(0f, 0f, 2f) };
            var hidx2 = new List<int>(hidx) { 2, 6, 3, 3, 6, 4 };
            using (var g = BuildGraph(hv2, hidx2))
            {
                var fans = ClothFans.Of(g.Triangles, g.ParticleCount);
                var pos = new List<int>();
                var ch = ClothTear.Choose(g.Reference, g.Triangles, fans, new int2(0, 3), pos);
                Check("a one-sided plane tries the other end", !ch.Skipped && ch.Vertex == 3 && ch.Other == 0 && ch.TriedOther && ch.Fan == 4 && ch.Positive == 2 && pos.Count == 2,
                      $"vertex {ch.Vertex}, other {ch.Other}, tried other {ch.TriedOther}, fan {ch.Fan}, positive {ch.Positive} (triangles {string.Join(", ", pos)}), pull ({G(ch.Pull.x)}, {G(ch.Pull.y)}, {G(ch.Pull.z)})");
            }
            // an irregular fan around particle 6 (the higher index has more triangles, so it is tried first)
            var iv = new List<float3>();
            foreach (double deg in new[] { 0.0, 50.0, 110.0, 180.0, 240.0, 310.0 }) { double a = deg * Math.PI / 180; iv.Add(new float3((float)Math.Cos(a), 0f, (float)Math.Sin(a))); }
            iv.Add(float3.zero);
            var iidx = new List<int>();
            for (int k = 0; k < 6; k++) iidx.AddRange(new[] { 6, k, (k + 1) % 6 });
            using (var g = BuildGraph(iv, iidx))
            {
                var fans = ClothFans.Of(g.Triangles, g.ParticleCount);
                var pos = new List<int>();
                var ch = ClothTear.Choose(g.Reference, g.Triangles, fans, new int2(0, 6), pos);
                Check("the end with more triangles is split first (the higher index here)", !ch.Skipped && ch.Vertex == 6 && !ch.TriedOther && ch.Fan == 6 && ch.Positive == 4,
                      $"vertex {ch.Vertex}, fan {ch.Fan}, positive {ch.Positive} (triangles {string.Join(", ", pos)})");
            }
        });

        Group("OM4", "Detached: no max-distance projection, never pinned, no long-range attachment; every other particle bit-equal", () =>
        {
            // two separate sheets (no island attach: 2 units apart), max distance 0.1, gravity, 60 steps, nothing sleeps
            var a = Sheet(11, 11, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            var b = Sheet(11, 11, 0.1f, new float3(3f, 0f, 0f), new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            var m = Join(a, b);
            int na = a.v.Count;
            var prm = ClothParams.Defaults;
            prm.SleepSubsteps = 1 << 30;
            string shaA0 = null, shaA1 = null;
            float maxB0 = 0f, maxB1 = 0f;
            int detached = 0;
            foreach (bool detach in new[] { false, true })
                using (var sim = SimOf(m.v, m.idx, 0.1f))
                {
                    var s = sim.State;
                    if (detach) for (int i = na; i < s.Count; i++) if (s.Detach(i)) detached++;
                    using (var col = new ClothCollision())
                        for (int k = 0; k < 60; k++) sim.Step(col, prm);
                    float mb = 0f;
                    for (int i = na; i < s.Count; i++) mb = math.max(mb, math.distance(s.X[i], s.AnchorOut[i]));
                    if (!detach) { shaA0 = Sha(s.X, 0, na); maxB0 = mb; }
                    else { shaA1 = Sha(s.X, 0, na); maxB1 = mb; }
                }
            Check("a detached particle is not projected to its max distance (present: it moved > its max distance)", maxB1 > 0.1f + 1e-3f && maxB0 <= 0.1f + 1e-4f && detached == 121,
                  $"sheet B's largest distance from its anchor after 60 steps: attached {G(maxB0)}, detached {G(maxB1)} (max distance 0.1; {detached} detached)");
            Check("every other particle's step is bit-equal to the step without the flag", shaA0 == shaA1 && shaA0 != null, $"sheet A {shaA0?.Substring(0, 16)} vs {shaA1?.Substring(0, 16)}");

            // pins and long-range attachments: a sheet pinned along one edge, a stray vertex
            var c = Sheet(6, 6, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            c.v.Add(new float3(2f, 0f, 0f));   // in no triangle: stray
            using (var sim = SimOf(c.v, c.idx, 0.2f))
            {
                var s = sim.State;
                int stray = c.v.Count - 1, far = 35, mid = 14;
                for (int i = 0; i < 6; i++) s.SetMaxDistance(i, 0f);
                s.BuildLongRange(sim.Graph);
                int lra0 = s.LongRangeCount;
                bool hadTarget = s.LraTarget[far] >= 0;
                s.Detach(far);
                bool dropped = s.LraTarget[far] < 0 && s.LongRangeCount == lra0 - 1;
                s.SetMaxDistance(far, 0f);
                bool notPinned = (s.Flags[far] & ClothFlags.Pinned) == 0 && s.InvMass[far] == 1f;
                s.Detach(mid);
                s.BuildLongRange(sim.Graph);
                bool noneBuilt = s.LraTarget[far] < 0 && s.LraTarget[mid] < 0 && s.LraTarget[mid + 1] >= 0;
                bool pinDetached = s.Detach(0) && (s.Flags[0] & ClothFlags.Pinned) == 0 && s.InvMass[0] == 1f;
                bool strayPinned = s.Detach(stray) && (s.Flags[stray] & ClothFlags.Pinned) != 0 && s.InvMass[stray] == 0f;
                bool rejoin = s.Rejoin(far, 0f) && (s.Flags[far] & (ClothFlags.Pinned | ClothFlags.Detached)) == ClothFlags.Pinned && s.InvMass[far] == 0f;
                Check("Detach drops the long-range attachment, a max distance of 0 does not pin it, a later build gives it none, a pin is released, a stray stays pinned, Rejoin pins again",
                      hadTarget && dropped && notPinned && noneBuilt && pinDetached && strayPinned && rejoin && s.DetachedCount == 3,
                      $"had {hadTarget}, dropped {dropped} (long range {lra0} -> {lra0 - 1}), not pinned {notPinned}, none built {noneBuilt}, pin released {pinDetached}, stray pinned {strayPinned}, rejoin {rejoin}, detached now {s.DetachedCount}");
            }
        });

        Group("OM7", "stages: a move of L units takes ceil(L / 0.05) stages of 4 steps and at most 120 held steps", () =>
        {
            var cases = new (float L, int stages, int max)[] { (1f, 20, 200), (0.5f, 10, 160), (10.5f, 210, 960), (7.5f, 150, 720), (0.05f, 1, 124), (0.051f, 2, 128), (0f, 0, 120), (3.7f, 74, 416) };
            var got = cases.Select(c => { var st = new ClothStages(c.L); return (c, st.Count, st.MaxSteps); }).ToList();
            Check("the counts: stages = ceil(L / 0.05), steps at most 4 x stages + 120 (OD2's 10.5 units: 960; the lead's ruling 02:59)", got.All(x => x.Count == x.c.stages && x.MaxSteps == x.c.max),
                  string.Join("; ", got.Select(x => $"L {G(x.c.L)}: {x.Count} stages, at most {x.MaxSteps} steps")));
            var one = new ClothStages(1f);
            var from = new float3(0f, 0f, 0f); var to = new float3(0f, 1f, 0f);
            float worstStep = 0f;
            for (int k = 1; k <= one.Count; k++) worstStep = math.max(worstStep, math.distance(one.At(from, to, k), one.At(from, to, k - 1)));
            Check("every stage moves the target by at most 0.05 and the last reaches the end", worstStep <= ClothStages.DefaultStage + 1e-6f && one.At(from, to, one.Count).Equals(to) && one.StageOf(0) == 1 && one.StageOf(4) == 2 && one.StageOf(10000) == one.Count,
                  $"largest stage move {G(worstStep)}; stage of step 0 {one.StageOf(0)}, of step 4 {one.StageOf(4)}");
            // a run: a free sheet in the edit solve, one particle grabbed (radius 0) and moved 1 unit up in stages
            var sh = Sheet(11, 11, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            using (var sim = SimOf(sh.v, sh.idx, 0.5f))
            using (var col = new ClothCollision())
            {
                var s = sim.State;
                var prm = DragParams();
                using (var start = new NativeArray<float3>(s.X, Allocator.TempJob)) ClothEditSolve.StartRests(sim.Graph, s, start, 0f, ClothEditSolve.DefaultShrinkMoved);
                int c = Nearest(s.X, new float3(0.5f, 0f, 0.5f));
                float3 p0 = s.X[c], p1 = p0 + new float3(0f, 1f, 0f);
                sim.Grabs.Add(1, s, c, 0f, ClothEditSolve.GrabCompliance(0.8f));
                var plan = new ClothStages(math.distance(p0, p1));
                int steps = 0;
                float reach = float.MaxValue;
                while (true)
                {
                    float3 target = plan.At(p0, p1, plan.StageOf(steps));
                    sim.Grabs.MoveTo(1, target);
                    sim.Step(col, prm);
                    steps++;
                    reach = math.distance(s.X[c], p1);
                    if (plan.Ended(steps, reach)) break;
                    if (steps > 10000) break;
                }
                Check("a staged move of 1 unit ends within its bound (present: L >= 1)", plan.Length >= 1f && steps >= plan.StageSteps && steps <= plan.MaxSteps,
                      $"L {G(plan.Length)}: {plan.Count} stages, {steps} steps (stage steps {plan.StageSteps}, bound {plan.MaxSteps}), the centre's distance to its target at the end {G(reach)} (reach {G(plan.Reach)})");
            }
        });
    }
}
