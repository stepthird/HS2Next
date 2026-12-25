// A garment's openings (7.3) and the stages of a bounded move (6.3).
// Boundary loops: the graph's edges that belong to exactly one kept triangle, chained at each particle to the next such edge.
// A loop starts at its lowest particle and runs the way its first edge's triangle orients it (at a particle with several
// unused boundary edges the one leaving it in its triangle's winding is taken first, then the lowest other end); loops are
// listed in the order of their first particle. Loops returns EVERY closed loop with its measures (particles in loop order, island,
// centre, mean radius; the extent along an axis on request); which loops are openings is a separate filter of options
// (ClothOpeningRule; the spec's defaults: at least 8 edges, a counted island - one holding at least a quarter of the largest
// island's particles, so both sides of a pair count - and a mean radius of at least 0.25 units), so a later ruling changes the
// options, not this contract (the lead's ruling 2026-11-11 02:59). Naming a loop by the body bone nearest its centre needs the
// character (the runtime's); this file gives the geometry the names use: the extent along an axis (a loop longer along its axis
// than its mean radius is a `front`), whether a limb has left it, and the main opening of each island (its lowest `waist` or
// `hem`). Managed code that both builds run, in index order; nothing here writes the graph or a particle.
using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>A closed boundary loop of a graph with its measures.</summary>
    public sealed class ClothLoop
    {
        /// <summary>The loop's particles in loop order (the first is its lowest index; as many edges as particles).</summary>
        public int[] Particles;
        /// <summary>The island of its particles (<see cref="ClothGraph.Island"/>).</summary>
        public int Island;
        /// <summary>The mean of its particles in the shape it was measured in, and the mean distance to that centre (units).</summary>
        public float3 Centre;
        public float Radius;
        /// <summary>The first edge was walked against its triangle's winding, so the loop was reversed (its first particle kept).</summary>
        public bool Reversed;
        public int Edges => Particles.Length;
    }

    /// <summary>Every closed boundary loop of a graph with the counts of the walk and the islands' sizes.</summary>
    public sealed class ClothLoops
    {
        public readonly List<ClothLoop> Loops = new List<ClothLoop>();
        /// <summary>Boundary edges (in exactly one kept triangle), chains that did not close (counted, not listed), and the islands'
        /// particle counts with the largest one's count.</summary>
        public int BoundaryEdges, OpenChains;
        public int[] IslandSize;
        public int LargestIslandSize;
    }

    /// <summary>Which loops are openings (the filter's options; <see cref="Default"/> holds the spec's values).</summary>
    public struct ClothOpeningRule
    {
        /// <summary>A loop is an opening from this many edges ...</summary>
        public int MinEdges;
        /// <summary>... from this mean radius (units) ...</summary>
        public float MinRadius;
        /// <summary>... on an island holding at least this share of the largest island's particles (a counted island).</summary>
        public float IslandShare;

        /// <summary>The spec's rule (7.1): 8 edges, radius 0.25 units (2.5 cm), the quarter-island rule.</summary>
        public static ClothOpeningRule Default => new ClothOpeningRule { MinEdges = ClothOpenings.MinEdges, MinRadius = ClothOpenings.MinRadius, IslandShare = ClothOpenings.IslandShare };
    }

    public static class ClothOpenings
    {
        /// <summary>The default rule's edges, radius (units) and island share.</summary>
        public const int MinEdges = 8;
        public const float MinRadius = 0.25f;
        public const float IslandShare = 0.25f;

        /// <summary>True when <paramref name="island"/> counts for openings under <paramref name="rule"/>: it holds particles and at
        /// least the rule's share of the largest island's (the default: size x 4 &gt;= the largest).</summary>
        public static bool Counted(ClothLoops loops, int island, in ClothOpeningRule rule) =>
            island >= 0 && island < loops.IslandSize.Length && loops.IslandSize[island] > 0 && (double)loops.IslandSize[island] >= (double)rule.IslandShare * loops.LargestIslandSize;

        public static bool Counted(ClothLoops loops, int island) => Counted(loops, island, ClothOpeningRule.Default);

        /// <summary>True when <paramref name="loop"/> is an opening under <paramref name="rule"/>: enough edges, on a counted island,
        /// a large enough mean radius.</summary>
        public static bool IsOpening(ClothLoops loops, ClothLoop loop, in ClothOpeningRule rule) =>
            loop.Edges >= rule.MinEdges && loop.Radius >= rule.MinRadius && Counted(loops, loop.Island, rule);

        public static bool IsOpening(ClothLoops loops, ClothLoop loop) => IsOpening(loops, loop, ClothOpeningRule.Default);

        /// <summary>The openings among the loops under <paramref name="rule"/>, in loop order.</summary>
        public static List<ClothLoop> Openings(ClothLoops loops, in ClothOpeningRule rule)
        {
            var o = new List<ClothLoop>();
            foreach (var l in loops.Loops) if (IsOpening(loops, l, rule)) o.Add(l);
            return o;
        }

        public static List<ClothLoop> Openings(ClothLoops loops) => Openings(loops, ClothOpeningRule.Default);

        /// <summary>Every closed boundary loop of <paramref name="g"/> measured in its reference shape.</summary>
        public static ClothLoops Loops(ClothGraph g) => Loops(g, g.Reference);

        /// <summary>
        /// Every closed boundary loop of <paramref name="g"/> over its kept triangles, in the order of their first (lowest) particle,
        /// each with its island and its centre and mean radius in <paramref name="shape"/> (per particle); no loop is filtered out
        /// (the opening filter is <see cref="Openings(ClothLoops, in ClothOpeningRule)"/>).
        /// </summary>
        public static ClothLoops Loops(ClothGraph g, NativeArray<float3> shape)
        {
            int n = g.ParticleCount;
            if (shape.Length != n) throw new ArgumentException("loops: " + shape.Length + " positions for " + n + " particles");
            var res = new ClothLoops();
            // islands' sizes
            int islands = 0;
            for (int i = 0; i < n; i++) islands = math.max(islands, g.Island[i] + 1);
            res.IslandSize = new int[islands];
            for (int i = 0; i < n; i++) if (g.Island[i] >= 0) res.IslandSize[g.Island[i]]++;
            for (int k = 0; k < islands; k++) res.LargestIslandSize = math.max(res.LargestIslandSize, res.IslandSize[k]);
            // triangles per edge, and the first triangle's direction of each edge (from -> to as its winding runs)
            var edges = g.Edges;
            int ne = edges.Length;
            var count = new int[ne];
            var dirFrom = new int[ne];
            void Half(int u, int w)
            {
                int e = FindEdge(edges, math.min(u, w), math.max(u, w));
                if (e < 0) return;
                if (count[e]++ == 0) dirFrom[e] = u;
            }
            var tris = g.Triangles;
            for (int t = 0; t < tris.Length; t++)
            {
                int3 f = tris[t];
                Half(f.x, f.y); Half(f.y, f.z); Half(f.z, f.x);
            }
            // per particle, its boundary edges; the edges are sorted by (lower, higher) particle, so filling in edge order lists a
            // particle's edges by ascending other end (the lower ends q < p first, then the higher ends r > p)
            var deg = new int[n + 1];
            for (int e = 0; e < ne; e++) if (count[e] == 1) { deg[edges[e].x + 1]++; deg[edges[e].y + 1]++; res.BoundaryEdges++; }
            for (int i = 0; i < n; i++) deg[i + 1] += deg[i];
            var inc = new int[deg[n]];
            var fill = new int[n];
            for (int e = 0; e < ne; e++) if (count[e] == 1) { inc[deg[edges[e].x] + fill[edges[e].x]++] = e; inc[deg[edges[e].y] + fill[edges[e].y]++] = e; }
            var used = new bool[ne];
            var chain = new List<int>();
            for (int p0 = 0; p0 < n; p0++)
            {
                while (true)
                {
                    int e0 = Next(p0, deg, inc, used, dirFrom);
                    if (e0 < 0) break;
                    chain.Clear();
                    chain.Add(p0);
                    bool firstAgainst = dirFrom[e0] != p0;
                    used[e0] = true;
                    int cur = Other(edges[e0], p0);
                    bool closed = false;
                    while (true)
                    {
                        if (cur == p0) { closed = true; break; }
                        chain.Add(cur);
                        int e = Next(cur, deg, inc, used, dirFrom);
                        if (e < 0) break;
                        used[e] = true;
                        cur = Other(edges[e], cur);
                    }
                    if (!closed) { res.OpenChains++; continue; }
                    var parts = chain.ToArray();
                    if (firstAgainst && parts.Length > 2) Array.Reverse(parts, 1, parts.Length - 1);
                    var loop = new ClothLoop { Particles = parts, Island = g.Island[p0], Reversed = firstAgainst };
                    Measure(loop, shape);
                    res.Loops.Add(loop);
                }
            }
            return res;
        }

        /// <summary>The next unused boundary edge at particle <paramref name="p"/>: one leaving it in its triangle's winding first, then
        /// the lowest other end; -1 when none is left.</summary>
        static int Next(int p, int[] deg, int[] inc, bool[] used, int[] dirFrom)
        {
            int any = -1;
            for (int k = deg[p]; k < deg[p + 1]; k++)
            {
                int e = inc[k];
                if (used[e]) continue;
                if (dirFrom[e] == p) return e;
                if (any < 0) any = e;
            }
            return any;
        }

        static int Other(int2 e, int p) => e.x == p ? e.y : e.x;

        static int FindEdge(NativeArray<int2> edges, int lo, int hi)
        {
            int l = 0, h = edges.Length - 1;
            while (l <= h)
            {
                int m = (l + h) >> 1;
                int2 e = edges[m];
                if (e.x < lo || (e.x == lo && e.y < hi)) l = m + 1;
                else if (e.x == lo && e.y == hi) return m;
                else h = m - 1;
            }
            return -1;
        }

        /// <summary>A loop's centre (the mean of its particles in <paramref name="shape"/>) and mean radius, summed in double in loop
        /// order.</summary>
        public static void Measure(ClothLoop loop, NativeArray<float3> shape)
        {
            var c = double3.zero;
            foreach (int p in loop.Particles) c += (double3)shape[p];
            c /= Math.Max(1, loop.Particles.Length);
            double r = 0;
            foreach (int p in loop.Particles) r += math.distance((double3)shape[p], c);
            loop.Centre = (float3)c;
            loop.Radius = (float)(r / Math.Max(1, loop.Particles.Length));
        }

        /// <summary>The loop's extent along <paramref name="axis"/> (unit): the largest minus the smallest dot(x, axis) of its
        /// particles in <paramref name="shape"/>.</summary>
        public static float Extent(ClothLoop loop, NativeArray<float3> shape, float3 axis)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            foreach (int p in loop.Particles)
            {
                double d = math.dot((double3)shape[p], (double3)axis);
                if (d < lo) lo = d;
                if (d > hi) hi = d;
            }
            return loop.Particles.Length == 0 ? 0f : (float)(hi - lo);
        }

        /// <summary>The `front` rule: a loop longer along its axis than its mean radius is an open front (a jacket's hem, front edges and
        /// collar in one loop): never a main opening, never slid.</summary>
        public static bool IsFront(ClothLoop loop, NativeArray<float3> shape, float3 axis) => Extent(loop, shape, axis) > loop.Radius;

        /// <summary>A limb has left an opening when the ring's centre, projected on the opening's axis (unit, leaving the body), lies
        /// beyond the limb's end by more than the ring's radius.</summary>
        public static bool Left(float3 ringCentre, float3 axis, float3 limbEnd, float radius) => math.dot(ringCentre - limbEnd, axis) > radius;

        /// <summary>
        /// The main openings: per island (ascending island id) the opening with the lowest centre (y) among those
        /// <paramref name="waistOrHem"/> marks (a `waist` or a `hem`, never a `front`); ties to the earlier loop. Returns indices into
        /// <paramref name="openings"/> (the openings a rule kept, so their islands count); an island without such an opening has none.
        /// </summary>
        public static List<int> MainOpenings(IReadOnlyList<ClothLoop> openings, IReadOnlyList<bool> waistOrHem)
        {
            var best = new SortedDictionary<int, int>();
            for (int k = 0; k < openings.Count; k++)
            {
                var o = openings[k];
                if (k >= waistOrHem.Count || !waistOrHem[k]) continue;
                if (!best.TryGetValue(o.Island, out int b) || o.Centre.y < openings[b].Centre.y) best[o.Island] = k;
            }
            return new List<int>(best.Values);
        }
    }

    /// <summary>
    /// The stages of a bounded move (the spec's 6.3): a set of targets moved along their paths in <see cref="Count"/> = ceil(L /
    /// stage) stages (L the longest path), each stage moving every target by the same share of its path (so by at most
    /// <see cref="Stage"/>) and held for <see cref="StepsPer"/> steps; the last stage is held until every grabbed centre is within
    /// <see cref="Reach"/> of its target or <see cref="HoldSteps"/> more steps have run. A move takes at most <see cref="MaxSteps"/>
    /// = Count x StepsPer + HoldSteps steps, known before it starts.
    /// </summary>
    public readonly struct ClothStages
    {
        public const float DefaultStage = 0.05f;
        public const int DefaultStepsPer = 4;
        public const int DefaultHoldSteps = 120;
        public const float DefaultReach = 0.02f;

        public readonly int Count, StepsPer, HoldSteps;
        public readonly float Length, Stage, Reach;

        public ClothStages(float length, float stage = DefaultStage, int stepsPer = DefaultStepsPer, int holdSteps = DefaultHoldSteps, float reach = DefaultReach)
        {
            Length = math.max(0f, length);
            Stage = stage;
            StepsPer = math.max(1, stepsPer);
            HoldSteps = math.max(0, holdSteps);
            Reach = reach;
            // ceil(L / stage) in double from the float values (0.05f is a little above 0.05, so a decimal multiple such as 10.5 gives 210)
            Count = Length > 0f && stage > 0f ? (int)Math.Ceiling((double)Length / stage) : 0;
        }

        /// <summary>The steps of the stages before the hold.</summary>
        public int StageSteps => Count * StepsPer;
        /// <summary>The most steps the move can take.</summary>
        public int MaxSteps => StageSteps + HoldSteps;

        /// <summary>The share of the path reached at the end of stage <paramref name="k"/> (1..Count; 1 for k at or past Count, and for
        /// a move of no stages).</summary>
        public float Fraction(int k) => Count == 0 || k >= Count ? 1f : k <= 0 ? 0f : (float)((double)k / Count);

        /// <summary>The stage (1..Count) whose targets hold during step <paramref name="step"/> (0-based); Count during the hold.</summary>
        public int StageOf(int step) => Count == 0 ? 0 : math.min(Count, step / StepsPer + 1);

        /// <summary>A target of stage <paramref name="k"/> on the straight path from <paramref name="from"/> to <paramref name="to"/>.</summary>
        public float3 At(float3 from, float3 to, int k) => from + (to - from) * Fraction(k);

        /// <summary>True when the move ends after <paramref name="stepsDone"/> steps with the grabbed centres' largest distance to
        /// their targets <paramref name="worst"/>: the stages done and the reach met, or the hold's steps spent.</summary>
        public bool Ended(int stepsDone, float worst) => stepsDone >= StageSteps && (worst <= Reach || stepsDone >= MaxSteps);
    }
}
