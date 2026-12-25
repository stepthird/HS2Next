// Tearing by stretch (7.3): the step-end report of overstretched edges and the split
// choice of a vertex's triangle fan (Mueller, Heidelberger, Hennix, Ratcliff, "Position Based Dynamics", 2007: an edge
// stretched past a threshold splits one of its vertices; a plane through the vertex perpendicular to the edge divides its
// triangles, and the triangles on one side take a duplicate of the vertex).
// The report is one Burst job on the step's end positions (every edge with |x_i - x_j| > limit x its rest; ordered by the
// preference key, then the ratio descending, then the edge index; at most MaxPerStep taken). The split choice is managed code
// that both builds run (7.1's rule 2), in index order. Neither writes a particle: the runtime splits the render mesh, rebuilds
// the graph and re-makes the state.
// 7.3a: a stretch tear runs from its tip. With ClothParams.TearRuns the preference key is 1 for an
// edge either of whose particles carries a tip flag (ClothParams.TearTips: the runtime flags both particles of every split the
// gesture made), else 0; without it the key is 7.3's constant 0, so the report is 7.3's to the bit. ClothParams.TearTipFactor (default 1)
// lets an edge at a tip be over at limit x factor (a tip goes on at less stretch than cloth starts tearing); at 1 nothing changes.
using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>An overstretched edge of a step-end report.</summary>
    public struct ClothTearCandidate
    {
        /// <summary>The edge's index in <see cref="ClothGraph.Edges"/>.</summary>
        public int Edge;
        /// <summary>Its particles (the lower index first, as the graph keeps them).</summary>
        public int A, B;
        /// <summary>|x_A - x_B| / its rest at the step's end.</summary>
        public float Ratio;
        /// <summary>The preference key (<see cref="ClothTear.Preference(int)"/>: 0 for every edge in 7.3; with <see cref="ClothParams.TearRuns"/>
        /// <see cref="ClothTear.Preference(int, int, NativeArray{byte})"/>: 1 at a tear's tip, else 0).</summary>
        public float Preference;
    }

    /// <summary>The split a taken edge gets (<see cref="ClothTear.Choose"/>).</summary>
    public struct ClothSplitChoice
    {
        /// <summary>The particle split (-1 when <see cref="Skipped"/>).</summary>
        public int Vertex;
        /// <summary>The edge's other particle (the plane's normal points from <see cref="Vertex"/> to it).</summary>
        public int Other;
        /// <summary>The plane's normal as tested: x_Other - x_Vertex (not normalised; the plane passes through x_Vertex).</summary>
        public float3 Normal;
        /// <summary>The unit pull direction (the normal normalised; zero for a zero-length edge), what the tear log records.</summary>
        public float3 Pull;
        /// <summary>The fan's triangles and those on the positive side (the side that takes the duplicate).</summary>
        public int Fan, Positive;
        /// <summary>The first end tried (the one with more triangles) did not divide its fan, so the other was tried.</summary>
        public bool TriedOther;
        /// <summary>Neither end's plane divides its fan: the edge is not torn this step.</summary>
        public bool Skipped;
    }

    /// <summary>The triangles of each particle (a fan index over a triangle list), ascending: Tri[Start[i] .. Start[i + 1]).</summary>
    public sealed class ClothFans
    {
        public readonly int[] Start, Tri;
        public int Particles => Start.Length - 1;

        ClothFans(int[] start, int[] tri) { Start = start; Tri = tri; }

        /// <summary>Particle <paramref name="i"/>'s triangle count.</summary>
        public int Count(int i) => Start[i + 1] - Start[i];

        /// <summary>The fan index of <paramref name="tris"/> (particle triangles; a triangle that names a particle twice is listed
        /// once for it) over <paramref name="particles"/> particles.</summary>
        public static ClothFans Of(NativeArray<int3> tris, int particles)
        {
            var start = new int[particles + 1];
            for (int t = 0; t < tris.Length; t++)
            {
                int3 f = tris[t];
                start[f.x + 1]++;
                if (f.y != f.x) start[f.y + 1]++;
                if (f.z != f.x && f.z != f.y) start[f.z + 1]++;
            }
            for (int i = 0; i < particles; i++) start[i + 1] += start[i];
            var tri = new int[start[particles]];
            var fill = new int[particles];
            for (int t = 0; t < tris.Length; t++)
            {
                int3 f = tris[t];
                tri[start[f.x] + fill[f.x]++] = t;
                if (f.y != f.x) tri[start[f.y] + fill[f.y]++] = t;
                if (f.z != f.x && f.z != f.y) tri[start[f.z] + fill[f.z]++] = t;
            }
            return new ClothFans(start, tri);
        }
    }

    public static class ClothTear
    {
        /// <summary>At most this many edges are taken from one step's report (the spec's decision: a pull opens a tear a few edges a
        /// step, so the user sees it run and can stop).</summary>
        public const int MaxPerStep = 8;
        /// <summary>The value <c>tearLimit</c>'s default (the values are the model's; this is the kernel's copy for fixtures).</summary>
        public const float DefaultLimit = 3f;

        /// <summary>
        /// The preference key of an edge: candidates with a larger key are taken first, before the ratio decides. 0 for every edge
        /// in 7.3 (the place where a later ruling may prefer an edge at a tear's tip or on the boundary without changing the
        /// report's contract; OM11), and the key of every report without <see cref="ClothParams.TearRuns"/> (7.3a).
        /// </summary>
        public static float Preference(int edge) => 0f;

        /// <summary>
        /// (7.3a) The key of a running stretch tear: 1 when either particle of the edge (<paramref name="a"/>,
        /// <paramref name="b"/>) carries a tip flag in <paramref name="tips"/>, else 0 (<see cref="IsTip"/>). The report uses it with
        /// <see cref="ClothParams.TearRuns"/>; so once a tear starts, the next splits continue it from its ends, in the order of their stretch.
        /// </summary>
        public static float Preference(int a, int b, NativeArray<byte> tips) => IsTip(tips, a) || IsTip(tips, b) ? 1f : 0f;

        /// <summary>(7.3a) Particle <paramref name="i"/> is a tip: its byte in <paramref name="tips"/> is not 0. A particle at or beyond the
        /// array's length is not a tip; an array that is not created holds none.</summary>
        public static bool IsTip(NativeArray<byte> tips, int i) => i >= 0 && i < tips.Length && tips[i] != 0;

        /// <summary>True when candidate <paramref name="a"/> is taken before <paramref name="b"/>: the preference descending, then the
        /// ratio descending, then the edge index ascending.</summary>
        public static bool Before(in ClothTearCandidate a, in ClothTearCandidate b) =>
            a.Preference > b.Preference || (a.Preference == b.Preference && (a.Ratio > b.Ratio || (a.Ratio == b.Ratio && a.Edge < b.Edge)));

        /// <summary>
        /// The overstretched edges of positions <paramref name="x"/>: every edge (i, j) of <paramref name="edges"/> whose rest is above 0
        /// and |x_i - x_j| &gt; <paramref name="limit"/> x rest, ordered as <see cref="Before"/>, at most <paramref name="max"/> into
        /// <paramref name="into"/> (cleared first). Returns the number over the limit (before the cap). One Burst job.
        /// </summary>
        public static int Overstretched(NativeArray<float3> x, NativeArray<int2> edges, NativeArray<float> rest, float limit, NativeList<ClothTearCandidate> into, int max = MaxPerStep) =>
            Overstretched(x, edges, rest, limit, into, max, 0f);

        /// <summary>
        /// (7.3, the lead's ruling 07:36 (4)) The same with each rest taken as at least <paramref name="minRest"/>: an edge is over when |x_i - x_j| &gt;
        /// limit x max(rest, minRest), and its ratio is against that (so an edge of a tiny rest is not torn by a few millimetres). 0: today's report.
        /// </summary>
        public static int Overstretched(NativeArray<float3> x, NativeArray<int2> edges, NativeArray<float> rest, float limit, NativeList<ClothTearCandidate> into, int max, float minRest) =>
            Overstretched(x, edges, rest, limit, into, max, minRest, false, default);

        /// <summary>
        /// (7.3a) The same with the running stretch tear's key: with <paramref name="runs"/> each candidate's
        /// <see cref="ClothTearCandidate.Preference"/> is <see cref="Preference(int, int, NativeArray{byte})"/> of its particles in
        /// <paramref name="tips"/> (so the edges at a tear's tips come first, each group by ratio, then index); without it the key is 7.3's 0
        /// whatever <paramref name="tips"/> holds. In the Editor a <paramref name="tips"/> array that was disposed (a copy kept across a
        /// <see cref="ClothTearTips.Resize"/>) is refused with the job system's exception.
        /// </summary>
        public static int Overstretched(NativeArray<float3> x, NativeArray<int2> edges, NativeArray<float> rest, float limit, NativeList<ClothTearCandidate> into, int max, float minRest,
                                        bool runs, NativeArray<byte> tips) =>
            Overstretched(x, edges, rest, limit, into, max, minRest, runs, tips, 1f);

        /// <summary>
        /// (7.3a, the lead's ruling 2026-11-12 15:5x) The same with the tips' own limit: with <paramref name="runs"/> and <paramref name="tips"/>
        /// created, an edge with a tip end is over when |x_i - x_j| &gt; <paramref name="limit"/> x <paramref name="tipFactor"/> x max(rest,
        /// <paramref name="minRest"/>), every other edge against <paramref name="limit"/> as before (<see cref="ClothParams.TearTipFactor"/>). At 1 the
        /// tip test is not computed, so the report is bit-equal to the overload without the factor; a factor not above 0 or not finite reads as 1.
        /// The ratio stays |x_i - x_j| / the rest.
        /// </summary>
        public static int Overstretched(NativeArray<float3> x, NativeArray<int2> edges, NativeArray<float> rest, float limit, NativeList<ClothTearCandidate> into, int max, float minRest,
                                        bool runs, NativeArray<byte> tips, float tipFactor)
        {
            if (rest.Length != edges.Length) throw new ArgumentException("overstretched: " + rest.Length + " rests for " + edges.Length + " edges");
            if (!runs) tips = default;
            if (!(tipFactor > 0f) || float.IsInfinity(tipFactor) || !tips.IsCreated) tipFactor = 1f;
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            // the job's member is outside the container checks (it may be an array that is not created): check a created one here
            if (tips.IsCreated) AtomicSafetyHandle.CheckReadAndThrow(NativeArrayUnsafeUtility.GetAtomicSafetyHandle(tips));
#endif
            var count = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                new ReportJob { X = x, Edges = edges, Rest = rest, Limit = limit, Max = math.max(0, max), MinRest = math.max(0f, minRest), Runs = runs, Tips = tips, TipFactor = tipFactor, Out = into, Count = count }.Run();
                return count[0];
            }
            finally { count.Dispose(); }
        }

        /// <summary>(7.3, the lead's ruling 07:36 (4)) The least rest a stretch tear measures an edge against: half the median of the graph's edge rests
        /// (<see cref="ClothGraph.EdgeRest"/>, positive ones; 0 for a graph without edges). Computed once per graph and kept until the
        /// graph's next <see cref="ClothGraph.SetReference"/>.</summary>
        public static float MinRestOf(ClothGraph g)
        {
            int n = g.EdgeRest.Length;
            if (n == 0) return 0f;
            if (!float.IsNaN(g.MinTearRestCache)) return g.MinTearRestCache;
            float v = 0f;
            var r = new NativeArray<float>(g.EdgeRest, Allocator.Temp);
            try
            {
                r.Sort();
                int lo = 0;
                while (lo < n && !(r[lo] > 0f)) lo++;
                if (lo < n) v = 0.5f * r[lo + (n - lo) / 2];
            }
            finally { r.Dispose(); }
            g.MinTearRestCache = v;
            return v;
        }

        /// <summary>The overstretched edges of a state now against the rests its solve uses (<see cref="ClothState.EdgeTarget"/> with
        /// <see cref="ClothParams.UseEdgeTarget"/>, else <see cref="ClothGraph.EdgeRest"/>) at <see cref="ClothParams.TearLimit"/>, each rest at least
        /// <see cref="MinRestOf"/> (the lead's ruling 07:36 (4)); with <see cref="ClothParams.TearRuns"/> the key of the tips in
        /// <see cref="ClothParams.TearTips"/> (7.3a).</summary>
        public static int Overstretched(ClothGraph g, ClothState s, in ClothParams prm, NativeList<ClothTearCandidate> into, int max = MaxPerStep) =>
            Overstretched(s.X, g.Edges, RestsOf(g, s, prm), prm.TearLimit, into, max, MinRestOf(g), prm.TearRuns, prm.TearTips, prm.TearTipFactor);

        /// <summary>The rests a solve with <paramref name="prm"/> uses for the stretch (and so for the report).</summary>
        public static NativeArray<float> RestsOf(ClothGraph g, ClothState s, in ClothParams prm)
        {
            if (!prm.UseEdgeTarget) return g.EdgeRest;
            if (s.EdgeTarget.Length != g.Edges.Length) throw new InvalidOperationException("the report's rests: the edit targets are not set (ClothState.EnsureEdit)");
            return s.EdgeTarget;
        }

        /// <summary>The step-end report into the state (<see cref="ClothState.TearReport"/>, created on the first call;
        /// <see cref="ClothState.TearOver"/>); returns the number over the limit. <see cref="ClothSolver.Step"/> calls it when
        /// <see cref="ClothParams.TearLimit"/> is above 0.</summary>
        public static int Report(ClothGraph g, ClothState s, in ClothParams prm)
        {
            if (!s.TearReport.IsCreated) s.TearReport = new NativeList<ClothTearCandidate>(MaxPerStep, Allocator.Persistent);
            int over = Overstretched(g, s, prm, s.TearReport, MaxPerStep);
            s.TearOver = over;
            return over;
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ReportJob : IJob
        {
            [ReadOnly] public NativeArray<float3> X;
            [ReadOnly] public NativeArray<int2> Edges;
            [ReadOnly] public NativeArray<float> Rest;
            public float Limit;
            public int Max;
            public float MinRest;
            /// <summary>(7.3a) The running stretch tear: the key from <see cref="Tips"/>; off: 7.3's constant.</summary>
            public bool Runs;
            /// <summary>(7.3a) The tip flags (may be an array that is not created: no tip; checked by the caller in the Editor).</summary>
            [ReadOnly, NativeDisableContainerSafetyRestriction] public NativeArray<byte> Tips;
            /// <summary>(7.3a) The tips' share of the limit (1: the tip test is not computed; set to 1 by the caller without Runs or Tips).</summary>
            public float TipFactor;
            public NativeList<ClothTearCandidate> Out;
            public NativeArray<int> Count;

            public void Execute()
            {
                Out.Clear();
                int over = 0;
                for (int e = 0; e < Edges.Length; e++)
                {
                    float rest = Rest[e];
                    if (!(rest > 0f)) continue;
                    rest = math.max(rest, MinRest);
                    int2 ed = Edges[e];
                    float len = math.distance(X[ed.x], X[ed.y]);
                    // (7.3a) a tip's own limit: only with a factor other than 1 (then Runs is on and Tips created); else the limit as in 7.3
                    float lim = Limit;
                    bool tipTested = false, tip = false;
                    if (TipFactor != 1f)
                    {
                        tip = IsTip(Tips, ed.x) || IsTip(Tips, ed.y);
                        tipTested = true;
                        if (tip) lim = Limit * TipFactor;
                    }
                    if (!(len > lim * rest)) continue;
                    over++;
                    if (Max == 0) continue;
                    float key = !Runs ? Preference(e) : tipTested ? (tip ? 1f : 0f) : Preference(ed.x, ed.y, Tips);
                    var c = new ClothTearCandidate { Edge = e, A = ed.x, B = ed.y, Ratio = len / rest, Preference = key };
                    // insertion into the taken list (kept in order, at most Max)
                    int n = Out.Length;
                    if (n == Max && !Before(c, Out[n - 1])) continue;
                    int at = n;
                    while (at > 0 && Before(c, Out[at - 1])) at--;
                    if (n < Max) Out.Add(c);
                    for (int k = math.min(n, Max - 1); k > at; k--) Out[k] = Out[k - 1];
                    Out[at] = c;
                }
                Count[0] = over;
            }
        }

        // ------------------------------------------------------------ the split (managed, index order)

        /// <summary>
        /// The fan of particle <paramref name="v"/> (its triangles in <paramref name="tris"/>, ascending) divided by the plane through
        /// <paramref name="planePoint"/> with normal <paramref name="normal"/> (not necessarily unit): a triangle whose centroid c has
        /// dot(c - planePoint, normal) &gt; 0 is on the positive side (it takes the duplicate); the others keep <paramref name="v"/>.
        /// The positive triangles go into <paramref name="positive"/> (cleared first, ascending). Returns the fan's size; the plane
        /// divides the fan when 0 &lt; positive &lt; fan.
        /// </summary>
        public static int SplitSides(NativeArray<float3> x, NativeArray<int3> tris, ClothFans fans, int v, float3 planePoint, float3 normal, List<int> positive)
        {
            positive?.Clear();
            int fan = 0;
            for (int k = fans.Start[v]; k < fans.Start[v + 1]; k++)
            {
                int t = fans.Tri[k];
                int3 f = tris[t];
                float3 c = (x[f.x] + x[f.y] + x[f.z]) / 3f;
                fan++;
                if (math.dot(c - planePoint, normal) > 0f) positive?.Add(t);
            }
            return fan;
        }

        /// <summary>The fan of <paramref name="v"/> divided by the plane through x_v with normal <paramref name="normal"/> (the rule of
        /// a stretch tear); see <see cref="SplitSides(NativeArray{float3}, NativeArray{int3}, ClothFans, int, float3, float3, List{int})"/>.</summary>
        public static int SplitSides(NativeArray<float3> x, NativeArray<int3> tris, ClothFans fans, int v, float3 normal, List<int> positive) =>
            SplitSides(x, tris, fans, v, x[v], normal, positive);

        /// <summary>
        /// The split of a taken edge (the spec's 8.2): of its two particles the one with more triangles in <paramref name="fans"/> (ties:
        /// the lower index) is split by the plane through it whose normal is the edge's direction from it to the other end; when that
        /// plane leaves its whole fan on one side, the other end is tried with the direction from it to the first; when neither
        /// divides its fan the edge is skipped this step. <paramref name="positive"/> receives the triangles that take the
        /// duplicate (ascending; empty when skipped). Positions <paramref name="x"/> are the particles' now.
        /// </summary>
        public static ClothSplitChoice Choose(NativeArray<float3> x, NativeArray<int3> tris, ClothFans fans, int2 edge, List<int> positive)
        {
            int a = edge.x, b = edge.y;
            int ca = fans.Count(a), cb = fans.Count(b);
            int first = ca > cb || (ca == cb && a < b) ? a : b;
            int second = first == a ? b : a;
            positive ??= new List<int>();
            var r = new ClothSplitChoice { Vertex = -1, Other = -1 };
            for (int pass = 0; pass < 2; pass++)
            {
                int v = pass == 0 ? first : second, o = pass == 0 ? second : first;
                float3 n = x[o] - x[v];
                int fan = SplitSides(x, tris, fans, v, x[v], n, positive);
                int pos = positive.Count;
                if (pos > 0 && pos < fan)
                {
                    r.Vertex = v; r.Other = o; r.Normal = n; r.Pull = math.normalizesafe(n); r.Fan = fan; r.Positive = pos; r.TriedOther = pass == 1;
                    return r;
                }
            }
            positive.Clear();
            r.Skipped = true;
            r.TriedOther = true;
            return r;
        }

        /// <summary>The split of a taken edge on a graph's kept triangles (<paramref name="fans"/> = <see cref="ClothFans.Of"/> of
        /// <see cref="ClothGraph.Triangles"/>) at the state's positions.</summary>
        public static ClothSplitChoice Choose(ClothGraph g, ClothState s, ClothFans fans, in ClothTearCandidate c, List<int> positive) =>
            Choose(s.X, g.Triangles, fans, new int2(c.A, c.B), positive);
    }
}
