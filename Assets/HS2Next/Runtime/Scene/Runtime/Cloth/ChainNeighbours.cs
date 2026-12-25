// (7.4) The neighbours of a part's strands, found without a definition: Unity-free (plain doubles, so the census
// check runs it outside Unity on the same records as the spec's Step 0).
//   strands   a strand is a root-to-leaf path of the part's particles (tips included); its particles are the path from its first simulated
//             particle (the one after the chain's root) to the leaf; its median segment is the upper median of those particles' segment lengths
//             at the start pose; its name is "<root bone>/<leaf bone>", a leaf that is a tip "<root bone>/<last bone>#tip"
//   ring      in the character's root frame at the build, the first particles' angles about the vertical axis (y) through their centroid: with
//             N >= 3 strands and the largest angular gap under 90 degrees the part is a ring; each strand pairs with its angular neighbours
//             (closed), a pair whose first particles lie farther apart than reach x the larger median segment is not formed (an open gap).
//             No layer bins (the lead's ruling, 2026-11-17): a part with two layers of strands at one angle (p_cm_body_ork) may pair across its
//             layers, a named weak point; every measured number (S0-1b, S0-8) was taken with this rule
//   bundle    otherwise each strand pairs with its two nearest other strands (first particles) within reach x its median segment; the union
//   pairs     particle k of one strand with particle k of the other while both exist; a pair whose rest distance is under 0.02 is dropped
//   nothing   no pair, or only coincident ones: independent strands (hair.noNeighbours)
// A definition (HNCG section 7, or the scene entry's copy) replaces the rule's result: its rings (closed, a ring of two is one pair) and pairs
// by strand name, or none. Pairs are kept in ascending (strand a, strand b) order and their particle pairs in depth order: the kernel solves the
// lateral constraints Gauss-Seidel in exactly this order inside the instance's one job (the lead's ruling of 2026-11-17 15:10), so the order is fixed
// and documented here: (strand a, strand b) ascending with a < b, then the depth k ascending. K's bench (IB3) uses this rule.
using System;
using System.Collections.Generic;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>How a part's lateral pairs were found.</summary>
    public enum ChainNeighbourRule
    {
        /// <summary>No pair (independent strands, or a definition with none).</summary>
        None = 0,
        Ring = 1,
        Bundle = 2,
        /// <summary>A definition (the garment store's section 7 or the entry's copy, edits included).</summary>
        Definition = 3,
    }

    /// <summary>One strand of a part (spec 7.1). Positions are the start pose's, in the character's root frame.</summary>
    public sealed class ChainStrand
    {
        public string Name;
        /// <summary>The instance's particle indices from the first simulated particle to the leaf.</summary>
        public int[] Particles;
        /// <summary>Their rest positions (character root frame), one per particle.</summary>
        public double[] X, Y, Z;
        /// <summary>The median segment (upper median of the particles' segment lengths).</summary>
        public double Segment;

        public int Count => Particles?.Length ?? 0;

        internal double Dist(int k, ChainStrand o, int ko)
        {
            double dx = X[k] - o.X[ko], dy = Y[k] - o.Y[ko], dz = Z[k] - o.Z[ko];
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    /// <summary>One lateral constraint: particle A of strand SA with particle B of strand SB at depth D.</summary>
    public struct ChainLateralPair
    {
        public int A, B, StrandA, StrandB, Depth;
        /// <summary>The pair's rest distance (start pose).</summary>
        public double Rest;
    }

    /// <summary>A part's neighbours: the strand pairs and their particle pairs.</summary>
    public sealed class ChainNeighbourSet
    {
        public ChainNeighbourRule Rule;
        /// <summary>The rule the part's strands give (Ring, Bundle or None), also when a definition replaced it.</summary>
        public ChainNeighbourRule Found;
        /// <summary>Strand pairs (a &lt; b) in ascending order.</summary>
        public readonly List<(int a, int b)> Pairs = new List<(int a, int b)>();
        /// <summary>The particle pairs of <see cref="Pairs"/> (depth pairing, rest at least 0.02), in pair then depth order.</summary>
        public readonly List<ChainLateralPair> Constraints = new List<ChainLateralPair>();
        /// <summary>Strands; for a ring its strand count, its largest angular gap (degrees) and whether a neighbour pair was left out.</summary>
        public int Strands, RingSize;
        public double LargestGap;
        public bool OpenGap;
        /// <summary>A ring's strands in angular order (the rule's ring; empty otherwise).</summary>
        public readonly List<int> Ring = new List<int>();
        /// <summary>Pairs were found but every particle pair of them is coincident (no constraint).</summary>
        public bool CoincidentOnly;
        /// <summary>Strand names of a definition that no strand of the part has (kept, not applied).</summary>
        public int Unmatched;

        public bool HasPairs => Constraints.Count > 0;
    }

    public static class ChainNeighbours
    {
        /// <summary>The ring's largest angular gap (degrees, exclusive), the coincident pair limit (units), the smallest median segment.</summary>
        public const double RingGap = 90.0, MinRest = 0.02, MinSegment = 1e-3;

        // ------------------------------------------------------------ strands

        /// <summary>
        /// The strands of a particle set (spec 7.1): every leaf (a particle with a parent and no child) in index order, its path from the
        /// particle after the root to the leaf. <paramref name="parent"/> is -1 for a root. <paramref name="names"/> holds a particle's
        /// bone name, null for a tip. Positions are the start pose's in the character's root frame. A chain of a root alone has no strand.
        /// </summary>
        public static List<ChainStrand> Strands(IReadOnlyList<int> parent, IReadOnlyList<string> names, IReadOnlyList<double> x, IReadOnlyList<double> y, IReadOnlyList<double> z)
        {
            int n = parent.Count;
            var kids = new int[n];
            for (int i = 0; i < n; i++) if (parent[i] >= 0) kids[parent[i]]++;
            var l = new List<ChainStrand>();
            var path = new List<int>();
            var segs = new List<double>();
            for (int leaf = 0; leaf < n; leaf++)
            {
                if (parent[leaf] < 0 || kids[leaf] > 0) continue;
                path.Clear();
                for (int k = leaf; k >= 0; k = parent[k]) path.Add(k);
                path.Reverse();
                int m = path.Count - 1;
                var s = new ChainStrand { Particles = new int[m], X = new double[m], Y = new double[m], Z = new double[m] };
                segs.Clear();
                for (int k = 0; k < m; k++)
                {
                    int i = path[k + 1], j = parent[i];
                    s.Particles[k] = i; s.X[k] = x[i]; s.Y[k] = y[i]; s.Z[k] = z[i];
                    double dx = x[i] - x[j], dy = y[i] - y[j], dz = z[i] - z[j];
                    segs.Add(Math.Sqrt(dx * dx + dy * dy + dz * dz));
                }
                segs.Sort();
                s.Segment = segs[segs.Count / 2];
                string root = names[path[0]] ?? "";
                string leafName = names[leaf] ?? ((parent[leaf] >= 0 ? names[parent[leaf]] : null) ?? "") + "#tip";
                s.Name = root + "/" + leafName;
                l.Add(s);
            }
            return l;
        }

        // ------------------------------------------------------------ the rule

        /// <summary>The rule of spec 7.2-7.4 over a part's strands (rule74.py's, S0-1b); <paramref name="reach"/> is the part's lateralReach (2).</summary>
        public static ChainNeighbourSet Rule(IReadOnlyList<ChainStrand> s, double reach)
        {
            var r = new ChainNeighbourSet { Strands = s.Count };
            int N = s.Count;
            var pairs = new SortedSet<(int a, int b)>();
            if (N >= 2)
            {
                double cx = 0, cz = 0;
                for (int i = 0; i < N; i++) { cx += s[i].X[0]; cz += s[i].Z[0]; }
                cx /= N; cz /= N;
                var ang = new double[N];
                for (int i = 0; i < N; i++) ang[i] = Deg(Math.Atan2(s[i].X[0] - cx, s[i].Z[0] - cz));
                var order = new int[N];
                for (int i = 0; i < N; i++) order[i] = i;
                Array.Sort(order, (p, q) => ang[p] != ang[q] ? ang[p].CompareTo(ang[q]) : p.CompareTo(q));
                double largest = 0;
                for (int i = 0; i < N; i++)
                {
                    double g = Mod360(ang[order[(i + 1) % N]] - ang[order[i]]);
                    if (g == 0 && N == 1) g = 360;
                    largest = Math.Max(largest, g);
                }
                if (N >= 3 && largest < RingGap)
                {
                    r.Found = ChainNeighbourRule.Ring;
                    r.RingSize = N;
                    r.LargestGap = largest;
                    r.Ring.AddRange(order);
                    for (int i = 0; i < N; i++)
                    {
                        int a = order[i], b = order[(i + 1) % N];
                        if (Near(s, a, b, reach, true)) pairs.Add(Ordered(a, b));
                    }
                    r.OpenGap = pairs.Count < N;
                }
                else
                {
                    r.Found = ChainNeighbourRule.Bundle;
                    var cand = new List<(double d, int b)>(N);
                    for (int a = 0; a < N; a++)
                    {
                        cand.Clear();
                        for (int b = 0; b < N; b++) if (b != a) cand.Add((s[a].Dist(0, s[b], 0), b));
                        cand.Sort((p, q) => p.d != q.d ? p.d.CompareTo(q.d) : p.b.CompareTo(q.b));
                        double lim = reach * Math.Max(s[a].Segment, MinSegment);
                        for (int k = 0; k < Math.Min(2, cand.Count); k++) if (cand[k].d <= lim) pairs.Add(Ordered(a, cand[k].b));
                    }
                }
            }
            r.Pairs.AddRange(pairs);
            AddConstraints(r, s);
            if (r.Pairs.Count == 0) r.Rule = ChainNeighbourRule.None;
            else if (r.Constraints.Count == 0) { r.Rule = ChainNeighbourRule.None; r.CoincidentOnly = true; }
            else r.Rule = r.Found;
            if (r.Found == ChainNeighbourRule.None) r.Found = r.Rule;
            return r;
        }

        static bool Near(IReadOnlyList<ChainStrand> s, int a, int b, double reach, bool larger)
        {
            double seg = larger ? Math.Max(Math.Max(s[a].Segment, s[b].Segment), MinSegment) : Math.Max(s[a].Segment, MinSegment);
            return s[a].Dist(0, s[b], 0) <= reach * seg;
        }

        static (int a, int b) Ordered(int a, int b) => a < b ? (a, b) : (b, a);

        static double Deg(double rad) => Mod360(rad * (180.0 / Math.PI));

        static double Mod360(double d)
        {
            d %= 360.0;
            if (d < 0) d += 360.0;
            return d == 360.0 ? 0.0 : d;
        }

        static void AddConstraints(ChainNeighbourSet r, IReadOnlyList<ChainStrand> s)
        {
            foreach (var (a, b) in r.Pairs)
            {
                int m = Math.Min(s[a].Count, s[b].Count);
                for (int k = 0; k < m; k++)
                {
                    double d = s[a].Dist(k, s[b], k);
                    if (d < MinRest) continue;
                    r.Constraints.Add(new ChainLateralPair { A = s[a].Particles[k], B = s[b].Particles[k], StrandA = a, StrandB = b, Depth = k, Rest = d });
                }
            }
        }

        // ------------------------------------------------------------ a definition

        /// <summary>
        /// A definition's pairs over the part's strands (spec 7.6): rings closed in their listed order (a ring of two is one pair), pairs as listed,
        /// <paramref name="none"/> no pair at all. Names no strand has are counted in <see cref="ChainNeighbourSet.Unmatched"/> and left out.
        /// <paramref name="found"/> is the rule's result (kept in <see cref="ChainNeighbourSet.Found"/>).
        /// </summary>
        public static ChainNeighbourSet Defined(IReadOnlyList<ChainStrand> s, IEnumerable<IReadOnlyList<string>> rings, IEnumerable<IReadOnlyList<string>> pairs, bool none,
                                                ChainNeighbourRule found)
        {
            var r = new ChainNeighbourSet { Strands = s.Count, Rule = ChainNeighbourRule.Definition, Found = found };
            if (none) return r;
            var byName = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < s.Count; i++) if (s[i].Name != null && !byName.ContainsKey(s[i].Name)) byName[s[i].Name] = i;
            var set = new SortedSet<(int a, int b)>();
            void Add(string p, string q)
            {
                bool hp = byName.TryGetValue(p ?? "", out int a), hq = byName.TryGetValue(q ?? "", out int b);
                if (!hp || !hq) { r.Unmatched += (hp ? 0 : 1) + (hq ? 0 : 1); return; }
                if (a != b) set.Add(Ordered(a, b));
            }
            if (rings != null)
                foreach (var ring in rings)
                {
                    if (ring == null || ring.Count < 2) continue;
                    if (ring.Count == 2) { Add(ring[0], ring[1]); continue; }
                    for (int i = 0; i < ring.Count; i++) Add(ring[i], ring[(i + 1) % ring.Count]);
                }
            if (pairs != null)
                foreach (var p in pairs) if (p != null && p.Count == 2) Add(p[0], p[1]);
            r.Pairs.AddRange(set);
            AddConstraints(r, s);
            return r;
        }

        /// <summary>The strand pairs of a set as names (ascending pair order), for a reply or a definition.</summary>
        public static List<string[]> PairNames(ChainNeighbourSet set, IReadOnlyList<ChainStrand> s)
        {
            var l = new List<string[]>();
            foreach (var (a, b) in set.Pairs) l.Add(new[] { s[a].Name, s[b].Name });
            return l;
        }

        /// <summary>The set's strand pairs with one pair added or removed (an edit), as a definition's pair list.</summary>
        public static List<string[]> Edited(ChainNeighbourSet set, IReadOnlyList<ChainStrand> s, string p, string q, bool add)
        {
            var l = PairNames(set, s);
            l.RemoveAll(x => (x[0] == p && x[1] == q) || (x[0] == q && x[1] == p));
            if (add) l.Add(new[] { p, q });
            return l;
        }
    }
}
