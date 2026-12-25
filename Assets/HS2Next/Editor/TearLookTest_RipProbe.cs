// TearLookTest (Phase 7.3a, R3b): the rip in the UI's pose (the lead's brief after the integration: through the UI a rip was never made on BR-Chan's top, every
// place failing "march boundary (other)"; the cause measured by the probe: in the UI's pose her top's rings are the two cuffs only, and the term in space
// stopped every rip from them at the separate cuff layer over the sleeve's end; the lead's ruling: the term along the mesh, Bpt below).
//   QRP1  (the line of record, in TearLookTest's full row) BR-Chan added by the UI's op with the app's defaults (her animation as loaded, physics and the look
//         on), her root at (0, 10, 0), her top made cloth by the panel's «Make cloth», waited to stillness (7.2's rule): three 50 % clicks with the panel's
//         budget (U's seeds of QP1 and OPQ1) make a rip in 3 of 3 and no rip row fails every place for "boundary (other)"; Present: the rings printed (the two
//         cuffs) and the probe's marches through of 512 before the click under the product's rule
// Run by name only (prints; no row runs them):
//   QRP2  R3's headless fixture (Idle_00 at time 0, physics and the look off; the panel's «Make cloth», root (0, 10, 0)) and QRP3 the UI's pose: the fixture,
//         the openings, the three clicks, and the rip's march re-run by the probe (ClothDamage's RipMarch copied: the ring drawn by weight, the start by
//         arclength, the inward direction +-25 degrees - not snapped to the weave -, the near and far steps, the projection terms) over 512 places before the
//         click and after the first click: per stopped march the boundary that stops it (the ring or opening it belongs to, or "not a ring: <what>"), the
//         distance in space at the stop, the same two points' distance in the rest shape (the product's rest: RestOfParticle) and in the build's reference
//         shape, and along the mesh (edges between them); the candidates' table - the marches each stop rule lets through: S (in space on the drape, the rule
//         before R3b), A (the same test in the rest shape), Aref (in the reference shape), B (a triangle whose corners lie within one mean edge along the mesh
//         of another ring's boundary edge; the graph's rest lengths), Brest (the same over the rest shape's edge lengths and its mean edge), Bpt (the distance
//         along the mesh from the march's point through its triangle's corners under one rest mean edge: the product's since R3b)
//   QRP4  (information, the lead's request for the owner's trial) the trial outfit's jacket and skirt in the UI's pose, the panel's «Make cloth», 50 % and 85 %,
//         three seeds: the rings by name, rips made / skipped per seed and where they start (the opening, the region, the first direction's rise)
// Nothing is viewed: numbers and names only.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using Unity.Mathematics;
using UnityEngine;

public static partial class UndressTest
{
    /// <summary>U's UI clicks at 50 % on her top: QP1 (u73a_c7), OPQ1's first and second click (u73a_c7).</summary>
    static readonly uint[] RpSeeds = { 2747725124u, 0x5f5c0e4du, 0x64e23f0du };
    /// <summary>The probe's places per state (one row's 8 x 64) and its own draw's seed.</summary>
    const int RpPlacesN = 512, RpDrawSeed = 7302;
    /// <summary>The mesh distance's cap (edges).</summary>
    const int RpHopCap = 64;

    // ------------------------------------------------------------ the garment as the probe reads it

    sealed class RpRing
    {
        public string Name;
        public int[] P;
        public HashSet<int> Set;
        public double Length, Weight;
        public float[] DOther;   // per particle: the geodesic distance (the graph's rest lengths) to a boundary edge of another ring (rule B)
        public int[] LOther;     // the loop that distance reaches
        public float[] DOtherR;  // the same over the rest shape's edge lengths (rule Brest)
        public int[] LOtherR;
    }

    sealed class RpGeo
    {
        public int N, SourceVertices;
        public float3[] X, Rest, Ref;
        public int3[] Tri;
        public int[] TriIsl;
        public float3[] Lo, Hi;
        public float Me, MeRest;
        public readonly Dictionary<int, List<int>> ByIsland = new Dictionary<int, List<int>>();
        public readonly Dictionary<long, int> EdgeTri = new Dictionary<long, int>();
        public readonly List<int2> Boundary = new List<int2>();
        public int[] BoundaryLoop;    // per boundary edge: its loop (-1: an open chain's edge)
        public string[] LoopLabel;
        public int[] LoopAdded;       // per loop: particles from the click's cuts (render vertices past the source's)
        public ClothLoops Loops;
        public List<int>[] Adj;
        public List<float>[] AdjW, AdjWr;
        public int[] ParticleVertex;
    }

    static long RpKey(int a, int b) => ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);

    /// <summary>DrapeSession.DamageRings' rule on the listing (every loop): an opening's ring; a band's ring is the loop holding the most of its particles
    /// (at least 8 and a quarter of the loop).</summary>
    static List<RpRing> RpRings(List<ClothOpeningRow> rows, float3[] x)
    {
        var res = new List<RpRing>();
        if (rows == null) return res;
        foreach (var r in rows)
        {
            if (!r.Opening || r.Name == null || r.Particles == null || r.Particles.Length == 0) continue;
            int[] ring = r.Particles;
            if (r.Kind == ClothOpeningKinds.Band)
            {
                var band = new HashSet<int>(r.Particles);
                ring = null;
                int best = 0;
                foreach (var l in rows)
                {
                    if (l.Kind != ClothOpeningKinds.Loop || l.Particles == null || l.Particles.Length < 3) continue;
                    int inside = l.Particles.Count(band.Contains);
                    if (inside >= 8 && 4 * inside >= l.Particles.Length && inside > best) { best = inside; ring = l.Particles; }
                }
                if (ring == null) continue;
            }
            if (ring.Length < 3) continue;
            double len = 0;
            for (int i = 0; i < ring.Length; i++) len += math.distance(x[ring[i]], x[ring[(i + 1) % ring.Length]]);
            res.Add(new RpRing { Name = r.Name, P = ring, Set = new HashSet<int>(ring), Length = len, Weight = len * ClothDamage.OpeningWeight(r.Name) });
        }
        return res;
    }

    static RpGeo RpGeoOf(Host h, string k, ClothGarmentKey key, List<RpRing> rings, List<ClothOpeningRow> rows)
    {
        var inst = Inst(h, k, key);
        var g = inst.Sim.Graph;
        int n = g.ParticleCount;
        var G = new RpGeo { N = n, Me = Mathf.Max(1e-4f, g.MeanEdge) };
        G.X = Here(h, k, key).Select(v => (float3)v).ToArray();
        G.Ref = g.Reference.ToArray();
        G.ParticleVertex = g.ParticleVertex.ToArray();
        var torn = inst.Torn;
        var sa = inst.SourceArrays;
        G.SourceVertices = torn != null ? torn.SourceVertices : sa.VertexCount;
        G.Rest = new float3[n];
        for (int p = 0; p < n; p++)
        {
            int v = G.ParticleVertex[p];
            G.Rest[p] = torn != null ? new float3(torn.Position(v, 0), torn.Position(v, 1), torn.Position(v, 2)) : new float3(sa.Positions[3 * v], sa.Positions[3 * v + 1], sa.Positions[3 * v + 2]);
        }
        G.Tri = g.Triangles.ToArray();
        int t = G.Tri.Length;
        G.TriIsl = new int[t];
        G.Lo = new float3[t];
        G.Hi = new float3[t];
        var count = new Dictionary<long, int>();
        for (int i = 0; i < t; i++)
        {
            int3 c = G.Tri[i];
            G.Lo[i] = math.min(G.X[c.x], math.min(G.X[c.y], G.X[c.z]));
            G.Hi[i] = math.max(G.X[c.x], math.max(G.X[c.y], G.X[c.z]));
            int isl = g.Island[c.x];
            G.TriIsl[i] = isl;
            if (isl >= 0)
            {
                if (!G.ByIsland.TryGetValue(isl, out var l)) G.ByIsland[isl] = l = new List<int>();
                l.Add(i);
            }
            foreach (var (u, w) in new[] { (c.x, c.y), (c.y, c.z), (c.z, c.x) })
            {
                long kk = RpKey(u, w);
                count[kk] = (count.TryGetValue(kk, out int m) ? m : 0) + 1;
                if (!G.EdgeTri.ContainsKey(kk)) G.EdgeTri[kk] = i;
            }
        }
        foreach (var kv in count) if (kv.Value == 1) G.Boundary.Add(new int2((int)(kv.Key >> 32), (int)(kv.Key & 0xffffffffL)));
        // the graph's edges with their rest lengths (rule B, the mesh distances)
        G.Adj = new List<int>[n];
        G.AdjW = new List<float>[n];
        G.AdjWr = new List<float>[n];
        for (int p = 0; p < n; p++) { G.Adj[p] = new List<int>(); G.AdjW[p] = new List<float>(); G.AdjWr[p] = new List<float>(); }
        var E = g.Edges;
        var ER = g.EdgeRest;
        double sr = 0;
        for (int e = 0; e < E.Length; e++)
        {
            int a = E[e].x, b = E[e].y;
            float w = e < ER.Length ? ER[e] : math.distance(G.Ref[a], G.Ref[b]);
            float wr = math.distance(G.Rest[a], G.Rest[b]);
            G.Adj[a].Add(b); G.AdjW[a].Add(w); G.AdjWr[a].Add(wr);
            G.Adj[b].Add(a); G.AdjW[b].Add(w); G.AdjWr[b].Add(wr);
            sr += wr;
        }
        G.MeRest = E.Length > 0 ? (float)(sr / E.Length) : G.Me;
        // every closed boundary loop and what it is
        G.Loops = ClothOpenings.Loops(g, g.Reference);
        var loopOfEdge = new Dictionary<long, int>();
        int L = G.Loops.Loops.Count;
        G.LoopLabel = new string[L];
        G.LoopAdded = new int[L];
        for (int li = 0; li < L; li++)
        {
            var lp = G.Loops.Loops[li].Particles;
            for (int i = 0; i < lp.Length; i++) loopOfEdge[RpKey(lp[i], lp[(i + 1) % lp.Length])] = li;
            var set = new HashSet<int>(lp);
            double len = 0;
            for (int i = 0; i < lp.Length; i++) len += math.distance(G.X[lp[i]], G.X[lp[(i + 1) % lp.Length]]);
            int added = lp.Count(p => G.ParticleVertex[p] >= G.SourceVertices);
            G.LoopAdded[li] = added;
            var ring = rings.FirstOrDefault(r => r.Set.SetEquals(set));
            var row = rows?.FirstOrDefault(r => r.Kind == ClothOpeningKinds.Loop && r.Loop == li);
            string listing = row == null ? "not in the listing" :
                $"listing: candidate {row.Candidate}, q {F(row.Q, 2)}, chain {row.Chain ?? "-"}, in the band {row.InBand}, opening {row.Opening}, name {row.Name ?? "-"}";
            G.LoopLabel[li] = ring != null ? $"ring {ring.Name} (loop #{li}, {lp.Length} particles)"
                : added > 0 ? $"not a ring: a rim of the click's cuts (loop #{li}, {lp.Length} particles, {added} added by the cuts, {F(len, 2)} long)"
                : $"not a ring: loop #{li} ({lp.Length} particles, {F(len, 2)} long now, island {G.Loops.Loops[li].Island}; {listing})";
        }
        G.BoundaryLoop = G.Boundary.Select(e => loopOfEdge.TryGetValue(RpKey(e.x, e.y), out int li) ? li : -1).ToArray();
        // rule B: per ring the geodesic rest distance to the boundary edges of every other ring (and every other boundary)
        foreach (var r in rings)
        {
            var src = new List<(int p, int loop)>();
            for (int i = 0; i < G.Boundary.Count; i++)
            {
                var e = G.Boundary[i];
                if (r.Set.Contains(e.x) && r.Set.Contains(e.y)) continue;
                src.Add((e.x, G.BoundaryLoop[i]));
                src.Add((e.y, G.BoundaryLoop[i]));
            }
            r.DOther = RpDijkstra(G, src, out r.LOther, false);
            r.DOtherR = RpDijkstra(G, src, out r.LOtherR, true);
        }
        return G;
    }

    /// <summary>Multi-source Dijkstra over the graph's edges (rest lengths): the distance and the source's loop per particle.</summary>
    static float[] RpDijkstra(RpGeo G, List<(int p, int loop)> sources, out int[] loopOf, bool restLengths)
    {
        var d = Enumerable.Repeat(float.PositiveInfinity, G.N).ToArray();
        loopOf = Enumerable.Repeat(-2, G.N).ToArray();
        var open = new SortedSet<(float, int)>();
        foreach (var (p, loop) in sources)
        {
            if (p < 0 || p >= G.N || d[p] == 0f) continue;
            d[p] = 0f;
            loopOf[p] = loop;
            open.Add((0f, p));
        }
        while (open.Count > 0)
        {
            var (dd, p) = open.Min;
            open.Remove(open.Min);
            if (dd > d[p]) continue;
            var a = G.Adj[p];
            var w = restLengths ? G.AdjWr[p] : G.AdjW[p];
            for (int i = 0; i < a.Count; i++)
            {
                int q = a[i];
                float nd = dd + w[i];
                if (nd < d[q])
                {
                    if (!float.IsPositiveInfinity(d[q])) open.Remove((d[q], q));
                    d[q] = nd;
                    loopOf[q] = loopOf[p];
                    open.Add((nd, q));
                }
            }
        }
        return d;
    }

    /// <summary>Edges between a triangle's corners and either end of an edge (breadth first; -1 beyond <see cref="RpHopCap"/>), and the rest geodesic.</summary>
    static (int hops, float geo) RpMeshDistance(RpGeo G, int3 corners, int2 edge)
    {
        var dist = new Dictionary<int, int>();
        var queue = new Queue<int>();
        foreach (int c in new[] { corners.x, corners.y, corners.z }) if (!dist.ContainsKey(c)) { dist[c] = 0; queue.Enqueue(c); }
        int hops = -1;
        while (queue.Count > 0)
        {
            int p = queue.Dequeue();
            if (p == edge.x || p == edge.y) { hops = dist[p]; break; }
            if (dist[p] >= RpHopCap) continue;
            foreach (int q in G.Adj[p]) if (!dist.ContainsKey(q)) { dist[q] = dist[p] + 1; queue.Enqueue(q); }
        }
        float geo = float.PositiveInfinity;
        if (hops >= 0)
        {
            // Dijkstra from the corners, ended at the first end of the edge it settles
            var d = new Dictionary<int, float>();
            var open = new SortedSet<(float, int)>();
            foreach (int c in new[] { corners.x, corners.y, corners.z }) if (!d.ContainsKey(c)) { d[c] = 0f; open.Add((0f, c)); }
            while (open.Count > 0)
            {
                var (dd, p) = open.Min;
                open.Remove(open.Min);
                if (p == edge.x || p == edge.y) { geo = dd; break; }
                var a = G.Adj[p];
                var w = G.AdjW[p];
                for (int i = 0; i < a.Count; i++)
                {
                    int q = a[i];
                    float nd = dd + w[i];
                    if (!d.TryGetValue(q, out float old) || nd < old)
                    {
                        if (d.ContainsKey(q)) open.Remove((old, q));
                        d[q] = nd;
                        open.Add((nd, q));
                    }
                }
            }
        }
        return (hops, geo);
    }

    // ------------------------------------------------------------ the march (ClothDamage's RipMarch rule, copied)

    sealed class RpStep
    {
        public float3 At, Bary;
        public int Tri;
        public float Along;
        public bool Past;
        public float DSpace, TSpace, DRing, DRest, DRef, DGeo, DGeoR, DGeoP;
        public int ESpace, ERest, ERef, LGeo, LGeoR, LGeoP;
    }

    sealed class RpMarch
    {
        public int Place;
        public RpRing Ring;
        public double S;
        public float Length;
        public string End;   // null: the whole length; surface, turn, frame
        public readonly List<RpStep> Steps = new List<RpStep>();
    }

    static float RpSeg(float3 p, float3 a, float3 b, out float t)
    {
        float3 ab = b - a;
        float l2 = math.lengthsq(ab);
        t = l2 > 1e-20f ? math.clamp(math.dot(p - a, ab) / l2, 0f, 1f) : 0f;
        return math.distance(p, a + t * ab);
    }

    static float3 RpBary(float3[] pos, int3 c, float3 b) => b.x * pos[c.x] + b.y * pos[c.y] + b.z * pos[c.z];

    static void RpMeasure(RpGeo G, RpRing ring, RpStep st)
    {
        int3 c = G.Tri[st.Tri];
        float3 pr = RpBary(G.Rest, c, st.Bary), pf = RpBary(G.Ref, c, st.Bary);
        st.DSpace = st.DRest = st.DRef = st.DRing = float.PositiveInfinity;
        st.ESpace = st.ERest = st.ERef = -1;
        for (int i = 0; i < G.Boundary.Count; i++)
        {
            var e = G.Boundary[i];
            float d = RpSeg(st.At, G.X[e.x], G.X[e.y], out float tt);
            if (ring.Set.Contains(e.x) && ring.Set.Contains(e.y)) { st.DRing = Math.Min(st.DRing, d); continue; }
            if (d < st.DSpace) { st.DSpace = d; st.ESpace = i; st.TSpace = tt; }
            float dr = RpSeg(pr, G.Rest[e.x], G.Rest[e.y], out _);
            if (dr < st.DRest) { st.DRest = dr; st.ERest = i; }
            float df = RpSeg(pf, G.Ref[e.x], G.Ref[e.y], out _);
            if (df < st.DRef) { st.DRef = df; st.ERef = i; }
        }
        st.DGeo = st.DGeoR = st.DGeoP = float.PositiveInfinity;
        st.LGeo = st.LGeoR = st.LGeoP = -2;
        foreach (int p in new[] { c.x, c.y, c.z })
        {
            if (ring.DOther[p] < st.DGeo) { st.DGeo = ring.DOther[p]; st.LGeo = ring.LOther[p]; }
            if (ring.DOtherR[p] < st.DGeoR) { st.DGeoR = ring.DOtherR[p]; st.LGeoR = ring.LOtherR[p]; }
            float viaCorner = ring.DOtherR[p] + math.distance(pr, G.Rest[p]);
            if (viaCorner < st.DGeoP) { st.DGeoP = viaCorner; st.LGeoP = ring.LOtherR[p]; }
        }
    }

    static float3 RpRingAt(RpGeo G, RpRing ring, double s, out int pa, out int pb, out float3 tangent)
    {
        int m = ring.P.Length;
        s %= ring.Length;
        if (s < 0) s += ring.Length;
        for (int i = 0; i < m; i++)
        {
            pa = ring.P[i];
            pb = ring.P[(i + 1) % m];
            float3 a = G.X[pa], b = G.X[pb];
            double l = math.distance(a, b);
            if (s <= l || i == m - 1)
            {
                tangent = math.normalizesafe(b - a);
                return a + (b - a) * (float)(l > 0 ? Math.Min(1.0, s / l) : 0.0);
            }
            s -= l;
        }
        pa = pb = ring.P[0];
        tangent = float3.zero;
        return G.X[pa];
    }

    static bool RpProject(RpGeo G, int island, float3 q, out float3 at, out int tri, out float3 bary)
    {
        at = q;
        tri = -1;
        bary = float3.zero;
        if (!G.ByIsland.TryGetValue(island, out var list)) return false;
        float bd = float.PositiveInfinity;
        foreach (int i in list)
        {
            float3 dq = math.max(math.max(G.Lo[i] - q, q - G.Hi[i]), float3.zero);
            if (math.lengthsq(dq) >= bd) continue;
            int3 c = G.Tri[i];
            float3 a = G.X[c.x], b = G.X[c.y], d = G.X[c.z];
            if (!(math.lengthsq(math.cross(b - a, d - a)) > 1e-20f)) continue;
            float3 p = ClothMath.ClosestOnTriangle(q, a, b, d, out float3 bc);
            float dd = math.distancesq(p, q);
            if (dd < bd) { bd = dd; at = p; tri = i; bary = bc; }
        }
        return tri >= 0;
    }

    static RpMarch RpMarchOf(RpGeo G, BodyField f, RpRing ring, double s, double angleDraw, float length)
    {
        var m = new RpMarch { Ring = ring, S = s, Length = length };
        float3 at0 = RpRingAt(G, ring, s, out int pa, out int pb, out float3 tangent);
        if (!G.EdgeTri.TryGetValue(RpKey(pa, pb), out int tri)) { m.End = "frame"; return m; }
        int3 c = G.Tri[tri];
        float3 n = math.normalizesafe(math.cross(G.X[c.y] - G.X[c.x], G.X[c.z] - G.X[c.x]));
        float3 cen = (G.X[c.x] + G.X[c.y] + G.X[c.z]) / 3f;
        if (f != null && f.Sample(cen, out _, out float3 gr) && math.dot(gr, n) < 0f) n = -n;
        float3 inward = math.normalizesafe(math.cross(n, tangent));
        if (math.dot(inward, cen - at0) < 0f) inward = -inward;
        if (!(math.lengthsq(inward) > 0.5f)) { m.End = "frame"; return m; }
        float3 dir = ClothDamage.Rotate(inward, n, math.radians((float)(angleDraw * 50.0 - 25.0)));
        int island = G.TriIsl[tri];
        float free = 2f * G.Me;
        float3 cur = at0, head = math.normalizesafe(dir - math.dot(dir, n) * n, dir), nc = n;
        float far = length / Math.Max(2, (int)Math.Ceiling(length / 0.15f)), near = far / 3f, along = 0f;
        for (int guard = 0; along < length - 1e-4f && guard < 1024; guard++)
        {
            bool inNear = along < free;
            float step = math.min(inNear ? near : far, length - along);
            float3 q = cur + head * step;
            if (!RpProject(G, island, q, out float3 at, out int t, out float3 bary)) { m.End = "surface"; return m; }
            if (math.distance(at, q) > (inNear ? 1f : 0.5f) * step) { m.End = "surface"; return m; }
            along += step;
            var st = new RpStep { At = at, Tri = t, Bary = bary, Along = along, Past = along > free };
            RpMeasure(G, ring, st);
            m.Steps.Add(st);
            int3 cc = G.Tri[t];
            float3 nt = math.normalizesafe(math.cross(G.X[cc.y] - G.X[cc.x], G.X[cc.z] - G.X[cc.x]), nc);
            if (math.dot(nt, nc) < 0f) nt = -nt;
            float3 hh = at - cur;
            hh -= math.dot(hh, nt) * nt;
            if (!(math.lengthsq(hh) > 1e-10f)) { m.End = "turn"; return m; }
            head = math.normalize(hh);
            cur = at;
            nc = nt;
        }
        return m;
    }

    static readonly string[] RpRules = { "S (space on the drape, the rule before R3b)", "A (rest shape)", "Aref (reference shape)", "B (mesh, a triangle's corners, the graph's rest lengths)",
                                         "Brest (mesh, a triangle's corners, the rest shape's edge lengths)", "Bpt (mesh from the point through its triangle's corners, rest lengths: the product's since R3b)" };
    /// <summary>The product's rule since R3b (an index of <see cref="RpRules"/>).</summary>
    const int RpProductRule = 5;

    static bool RpStops(RpGeo G, RpStep st, int rule) => rule switch
    {
        0 => st.DSpace < G.Me,
        1 => st.DRest < G.MeRest,
        2 => st.DRef < G.Me,
        3 => st.DGeo <= G.Me,
        4 => st.DGeoR <= G.MeRest,
        _ => st.DGeoP < G.MeRest,
    };

    /// <summary>A march's end under a stop rule: (why, the stop step, the stop's boundary loop).</summary>
    static (string why, RpStep at, int loop) RpOutcome(RpGeo G, RpMarch m, int rule)
    {
        if (m.End == "frame") return ("frame", null, -1);
        foreach (var st in m.Steps)
            if (st.Past && RpStops(G, st, rule))
            {
                int e = rule == 0 ? st.ESpace : rule == 1 ? st.ERest : rule == 2 ? st.ERef : -1;
                int loop = rule == 3 ? st.LGeo : rule == 4 ? st.LGeoR : rule == 5 ? st.LGeoP : e >= 0 ? G.BoundaryLoop[e] : -1;
                return ("boundary (other)", st, loop);
            }
        return (m.End == null ? "through" : "march " + m.End, null, -1);
    }

    static string RpLoopName(RpGeo G, int loop) => loop >= 0 && loop < G.LoopLabel.Length ? G.LoopLabel[loop] : loop == -1 ? "not a ring: an edge of an open boundary chain" : "-";

    static string RpStats(IEnumerable<double> v, int d = 2)
    {
        var l = v.Where(x => !double.IsNaN(x) && !double.IsInfinity(x)).OrderBy(x => x).ToList();
        if (l.Count == 0) return "-";
        return $"{F(l[0], d)} / {F(l[l.Count / 2], d)} / {F(l[l.Count - 1], d)}";
    }

    // ------------------------------------------------------------ the prints

    /// <summary>The fixture in words: root, animation, motion switches, bones, the graph, the boundary loops and the openings.</summary>
    static void RpFixture(string id, Host h, string k, ClothGarmentKey key, List<ClothOpeningRow> rows, List<RpRing> rings, RpGeo G)
    {
        var ch = h.Rt.FindChara(k);
        var st = h.Rt.Model.Find(k)?.State as CharaNodeState;
        var an = st?.Anime;
        string motion;
        try { var r = h.Call(new { cmd = "chara.motion", key = k }); motion = $"physics {r["physics"]}, look {r["look"]}"; }
        catch (Exception e) { motion = "chara.motion: " + e.GetType().Name; }
        var root = ch?.Root ? ch.Root.transform.position : Vector3.zero;
        var bones = ch?.Context?.BodyBones;
        string Bone(string name) => bones != null && bones.TryGetValue(name, out var b) && b ? name + " " + V(b.position - root) : name + " -";
        Measure($"{id} the fixture: root {V(root)}; the animation {(an?.Ref == null ? "none" : an.Ref.Source + " " + an.Ref.Group + "/" + an.Ref.Category + "/" + an.Ref.No)} speed {F(an?.Speed ?? 0, 2)} time {F(an?.Time ?? 0, 3)}; {motion}; " +
                $"still for {F(h.Part.StillFor(k), 2)} s, busy {h.Part.Busy(k)}; bones from the root: {Bone("cf_J_Hips")}, {Bone("cf_J_Spine02")}, {Bone("cf_J_ArmUp00_L")}, {Bone("cf_J_ArmLow01_L")}, {Bone("cf_J_Hand_L")}, " +
                $"{Bone("cf_J_ArmUp00_R")}, {Bone("cf_J_ArmLow01_R")}, {Bone("cf_J_Hand_R")}");
        var inst = Inst(h, k, key);
        var g = inst.Sim.Graph;
        int islands = 0;
        for (int i = 0; i < g.ParticleCount; i++) islands = Math.Max(islands, g.Island[i] + 1);
        Measure($"{id} the graph: particles {g.ParticleCount}, triangles {g.Triangles.Length}, islands {islands}, mean edge {F(G.Me, 4)} (rest {F(G.MeRest, 4)}), boundary edges {G.Boundary.Count}, " +
                $"closed loops {G.Loops.Loops.Count}, open chains {G.Loops.OpenChains}, torn {inst.Torn != null}");
        var big = Enumerable.Range(0, G.Loops.Loops.Count).Where(li => G.Loops.Loops[li].Particles.Length >= 8).ToList();
        Info($"{id} the loops of 8 edges and more: " + string.Join("; ", big.Select(li => RpLoopName(G, li))));
        Measure($"{id} the openings (the listing's rows that are openings): " + string.Join("; ", (rows ?? new List<ClothOpeningRow>()).Where(r => r.Opening).Select(r => $"{r.Name} {r.Kind} {r.Particles?.Length ?? 0} particles (loop #{r.Loop}, chain {r.Chain ?? "-"})")) +
                "; the rips' rings (DamageRings' rule): " + string.Join("; ", rings.Select(r => $"{r.Name} {r.P.Length} particles {F(r.Length, 2)} long, weight {F(r.Weight, 2)}")));
    }

    /// <summary>The probe's marches over a state: the tally per rule, and with <paramref name="table"/> every candidate rule and the stopped marches' boundaries
    /// and distances (else the product's rule only). The marches through under the product's rule.</summary>
    static int RpReplay(string id, string what, Host h, string k, ClothGarmentKey key, List<RpRing> rings, RpGeo G, bool table)
    {
        var f = h.Part.CharaState(k)?.Field;
        if (rings.Count == 0) { Measure($"{id} {what}: no ring, no march"); return 0; }
        var rnd = new System.Random(RpDrawSeed);
        float2 lr = ClothDamage.LengthOf(ClothDamage.Medium);
        double total = rings.Sum(r => r.Weight);
        var marches = new List<RpMarch>();
        for (int i = 0; i < RpPlacesN; i++)
        {
            double u = rnd.NextDouble() * total;
            var ring = rings[rings.Count - 1];
            foreach (var r in rings) { if (u < r.Weight) { ring = r; break; } u -= r.Weight; }
            double s = rnd.NextDouble() * ring.Length, ang = rnd.NextDouble();
            float len = lr.x + (lr.y - lr.x) * (float)rnd.NextDouble();
            var m = RpMarchOf(G, f, ring, s, ang, len);
            m.Place = i + 1;
            marches.Add(m);
        }
        // per rule: the outcomes and, for the boundary stops, which loop
        int productThrough = marches.Count(m => RpOutcome(G, m, RpProductRule).why == "through");
        for (int rule = 0; rule < RpRules.Length; rule++)
        {
            if (!table && rule != RpProductRule) continue;
            var outs = marches.Select(m => RpOutcome(G, m, rule)).ToList();
            var byWhy = outs.GroupBy(o => o.why).OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + " " + x.Count());
            var byLoop = outs.Where(o => o.why == "boundary (other)").GroupBy(o => o.loop).OrderByDescending(x => x.Count()).Select(x => x.Count() + " at " + RpLoopName(G, x.Key));
            Measure($"{id} {what}, rule {RpRules[rule]}: {RpPlacesN} marches: {string.Join(", ", byWhy)}; the boundary stops by loop: {string.Join("; ", byLoop)}");
            foreach (var rg in rings)
            {
                var mine = marches.Where(m => m.Ring == rg).Select(m => RpOutcome(G, m, rule)).ToList();
                Info($"{id} {what}, rule {RpRules[rule].Split(' ')[0]}, from {rg.Name} ({rg.P.Length} particles): {mine.Count} marches, through {mine.Count(o => o.why == "through")}, boundary (other) {mine.Count(o => o.why == "boundary (other)")}");
            }
        }
        if (!table) return productThrough;
        // the rule before R3b (S): the stopped marches in numbers
        var stops = marches.Select(m => (m, o: RpOutcome(G, m, 0))).Where(x => x.o.why == "boundary (other)").ToList();
        var det = new List<(RpMarch m, RpStep st, int loop, double dSp, double dRest, double dRef, int hops, double geo)>();
        foreach (var (m, o) in stops)
        {
            var st = o.at;
            int3 c = G.Tri[st.Tri];
            var e = G.Boundary[st.ESpace];
            float3 qRest = math.lerp(G.Rest[e.x], G.Rest[e.y], st.TSpace), qRef = math.lerp(G.Ref[e.x], G.Ref[e.y], st.TSpace);
            double dRest = math.distance(RpBary(G.Rest, c, st.Bary), qRest) / G.MeRest;
            double dRef = math.distance(RpBary(G.Ref, c, st.Bary), qRef) / G.Me;
            var (hops, geo) = RpMeshDistance(G, c, e);
            det.Add((m, st, o.loop, st.DSpace / G.Me, dRest, dRef, hops, geo / G.Me));
        }
        foreach (var grp in det.GroupBy(x => x.loop).OrderByDescending(x => x.Count()))
        {
            var l = grp.ToList();
            Measure($"{id} {what}, rule S's stops at {RpLoopName(G, grp.Key)}: {l.Count}; along the march at the stop (units, min / median / max) {RpStats(l.Select(x => (double)x.st.Along))} " +
                    $"of lengths {RpStats(l.Select(x => (double)x.m.Length))}; in mean edges - in space {RpStats(l.Select(x => x.dSp))}, the same two points in the rest shape {RpStats(l.Select(x => x.dRest))}, " +
                    $"in the reference shape {RpStats(l.Select(x => x.dRef))}, along the mesh (rest geodesic) {RpStats(l.Select(x => x.geo))}; edges between them {RpStats(l.Where(x => x.hops >= 0).Select(x => (double)x.hops), 0)}, " +
                    $"not connected within {RpHopCap}: {l.Count(x => x.hops < 0)}; from rings {string.Join(", ", l.GroupBy(x => x.m.Ring.Name).Select(x => x.Key + " " + x.Count()))}");
        }
        foreach (var x in det.Take(8))
        {
            var e = G.Boundary[x.st.ESpace];
            Info($"{id} {what}: place {x.m.Place} from {x.m.Ring.Name} at s {F(x.m.S, 3)} (length {F(x.m.Length, 2)}): stopped at {F(x.st.Along, 3)} along, point {V((Vector3)x.st.At)} on triangle {x.st.Tri}, " +
                 $"by the boundary edge {e.x}-{e.y} of {RpLoopName(G, x.loop)}: in space {F(x.dSp, 2)} mean edges, the same two points in the rest shape {F(x.dRest, 2)}, in the reference shape {F(x.dRef, 2)}, " +
                 $"along the mesh {(x.hops < 0 ? "not connected within " + RpHopCap : x.hops + " edges, " + F(x.geo, 2) + " mean edges")}; its own ring {F(x.st.DRing / G.Me, 2)} mean edges away");
        }
        // places where rules S and B differ (the headless rows' rips change as little as the rule allows)
        foreach (int rb in new[] { 1, 3, 4, 5 })
        {
            int sOnly = 0, bOnly = 0, both = 0, neither = 0;
            foreach (var m in marches)
            {
                bool s = RpOutcome(G, m, 0).why == "through", b = RpOutcome(G, m, rb).why == "through";
                if (s && b) both++; else if (s) sOnly++; else if (b) bOnly++; else neither++;
            }
            Measure($"{id} {what}: marches through under S and {RpRules[rb].Split(' ')[0]} {both}, S only {sOnly}, {RpRules[rb].Split(' ')[0]} only {bOnly}, neither {neither}");
        }
        return productThrough;
    }

    /// <summary>A click's rip rows in words (every redraw line).</summary>
    static string RpRipRows(DrapeQuickTear q) => q == null ? "no record" : string.Join(" | ", q.Ops.Select((o, i) => (o, i)).Where(x => x.o.Kind == "rip").Select(x =>
        $"#{x.i} rip {(x.o.Made ? "made from " + x.o.Opening + " at place " + x.o.Places : "SKIPPED")}: length {F(x.o.Length, 2)}, places {x.o.Places}, tries {x.o.Tries}, {F(x.o.Ms, 0)} ms in {x.o.Frames} frame(s); " +
        (x.o.Redrawn.Count > 0 ? string.Join(" / ", x.o.Redrawn) : "no redraw")));


    /// <summary>
    /// The UI's fixture headless: BR-Chan added by the UI's op with the app's defaults (her animation as loaded, physics and the look on), with the trial outfit
    /// put on when <paramref name="trial"/> (absent: a WARN "development input absent"), her root at (0, 10, 0) and <paramref name="part"/> made cloth by the panel's
    /// «Make cloth», waited to stillness (7.2's rule). The key, or null.
    /// </summary>
    static (Host h, string k, ClothGarmentKey? key) RpUiFixture(string id, string part, string renderer, bool trial)
    {
        var h = NewHost();
        var add = h.Ops.AddChara(TestTargets.Abs(targets.visual.female), null, null, -1, new CardAddOptions { UseCardState = false }, ExecuteOptions.From(CommandSource.User));
        if (!Check($"{id}: the UI's op adds BR-Chan (present)", add.Ok && add.NewIds.Count > 0, add.Message)) return (h, null, null);
        string k = add.NewIds[0];
        h.Until(() => h.Rt.FindChara(k)?.State == RealizationState.Built, 180);
        h.Rt.ApplyNow();
        h.Frames(3);
        if (trial)
        {
            int put = 0;
            foreach (var (path, guid, oid, what) in TrialOutfit)
            {
                string rf = TrialRef(h, k, path, guid, oid);
                if (rf == null) { Warn($"development input absent: {what} ({guid}#{oid}) is not in the catalogue; it is not worn"); continue; }
                var op = h.Ops.ChangeItem(new[] { k }, "appearance." + path, rf);
                if (op != null && !op.Ok) { Warn($"{what}: {path} {rf}: {op.Code} {op.Message}"); continue; }
                put++;
            }
            h.Rt.ApplyNow();
            h.Frames(3);
            if (put < 2) { Warn($"development input absent: the trial outfit ({put} items worn); {id} not read there"); return (h, k, null); }
        }
        var key = PanelCloth(h, k, part, renderer, place: true);
        if (key == null) return (h, k, null);
        h.Until(() => h.Part.StillFor(k) >= ClothChara.StillSeconds && h.Part.Busy(k) == ClothBusy.None, 15);
        Check($"{id}: «Make cloth» on {key.Value.Renderer}, the field ready, she stands still (present)", Inst(h, k, key.Value) != null && h.Part.StillFor(k) >= ClothChara.StillSeconds,
              $"still for {F(h.Part.StillFor(k), 2)} s, busy {h.Part.Busy(k)}");
        return (h, k, key);
    }

    /// <summary>The fixture's prints, the probe's marches (every candidate rule with <paramref name="table"/>, else the product's), three 50 % clicks with the
    /// panel's budget and their rip rows; QRP1's line of record when <paramref name="judged"/>.</summary>
    static void RpProbe(string id, Host h, string k, ClothGarmentKey key, bool table, bool judged)
    {
        var rows = h.Part.Openings(k, key, true);
        var x0 = Here(h, k, key).Select(v => (float3)v).ToArray();
        var rings = RpRings(rows, x0);
        var G = RpGeoOf(h, k, key, rings, rows);
        RpFixture(id, h, k, key, rows, rings, G);
        int through = RpReplay(id, "before the click", h, k, key, rings, G, table);
        int made = 0, allBoundary = 0;
        for (int si = 0; si < RpSeeds.Length; si++)
        {
            uint seed = RpSeeds[si];
            var run = DmClick(h, k, key, ClothDamage.Medium, seed, out var r, out double ms, action: true);
            var q = run?.Session?.Quick;
            Measure($"{id} the click at 50 % seed {seed} (the panel's budget; {Load()}): the click to its entry {F(ms, 0)} ms; {DmText(q)}");
            Measure($"{id} seed {seed}: the rip rows: {RpRipRows(q)}");
            Check($"{id} seed {seed}: the click ran (print only)", run != null && run.Done && run.ErrorCode == null && q != null, run?.ErrorCode ?? (r.Ok ? "" : r.Code + " " + r.Message));
            if (q != null)
            {
                if (q.Rips > 0) made++;
                allBoundary += q.Ops.Count(o => o.Kind == "rip" && !o.Made && o.Tries == 0 && o.Redrawn.Any(w => w.StartsWith("places failed: march boundary (other) " + o.Places, StringComparison.Ordinal)));
            }
            if (table && si == 0 && q != null)
            {
                // the state the rip row met (its tears and holes cut) with the rings of the click's start - are the start's rings' edges still boundary edges?
                var rows1 = h.Part.Openings(k, key, true);
                var G1 = RpGeoOf(h, k, key, rings, rows1);
                var bset = new HashSet<long>(G1.Boundary.Select(e => RpKey(e.x, e.y)));
                Measure($"{id} after the first click: particles {G1.N} (before {G.N}), boundary edges {G1.Boundary.Count}; the start's rings' edges still boundary edges: " +
                        string.Join(", ", rings.Select(rg => rg.Name + " " + Enumerable.Range(0, rg.P.Length).Count(i => bset.Contains(RpKey(rg.P[i], rg.P[(i + 1) % rg.P.Length]))) + " of " + rg.P.Length)));
                RpReplay(id, "after the first click (its cuts in; the start's rings)", h, k, key, rings, G1, table);
            }
            if (run?.Session?.Committed == true) DmUndo(h);
        }
        string ringsText = rings.Count == 0 ? "none" : string.Join(", ", rings.Select(rg => rg.Name + " " + rg.P.Length + " particles"));
        if (judged)
            Check($"{id}: the line of record (the lead's brief for R3b): BR-Chan's top in the UI's pose makes its rips - rips made >= 1 in {RpSeeds.Length} of {RpSeeds.Length} clicks at 50 %, no rip row failing every place for boundary (other) (Present: the rings, the probe's marches through before the click)",
                  made == RpSeeds.Length && allBoundary == 0 && rings.Count > 0 && through > 0,
                  $"rips made in {made} of {RpSeeds.Length} clicks; rip rows failing every place for boundary (other): {allBoundary}; the rings {ringsText}; the marches through under the product's rule {through} of {RpPlacesN}");
        else Measure($"{id} (print) rips made in {made} of {RpSeeds.Length} clicks at 50 %; rip rows failing every place for boundary (other): {allBoundary}; the rings {ringsText}; the marches through under the product's rule {through} of {RpPlacesN}");
    }

    /// <summary>(QRP4) A click's rips in words: made or skipped, where they start (the opening, the region, the point) and the first direction's rise (its dot
    /// with up: above 0 runs up), places and tries, the tally.</summary>
    static string RpRipStarts(DrapeQuickTear q) => q == null ? "no record" : string.Join(" | ", q.Ops.Select((o, i) => (o, i)).Where(x => x.o.Kind == "rip").Select(x =>
        x.o.Made
            ? $"#{x.i} rip made from {x.o.Opening} ({x.o.Region}) at {V(x.o.At)}, rise {F(Vector3.Dot(x.o.FirstDir, Vector3.up), 2)}, length {F(x.o.Length, 2)}, place {x.o.Places}, tries {x.o.Tries}"
            : $"#{x.i} rip SKIPPED: places {x.o.Places}, tries {x.o.Tries}; {(x.o.Redrawn.Count > 0 ? x.o.Redrawn[x.o.Redrawn.Count - 1] : "no redraw")}"));

    static void LookH_D5_RipProbe()
    {
        Group("QRP1", "(R3b, the line of record) BR-Chan's top in the UI's pose headless (the UI's add with the app's defaults: her animation as loaded, physics and the look on; root (0, 10, 0); the panel's «Make cloth»; stillness): three 50 % clicks with the panel's budget make a rip in 3 of 3, no rip row failing every place for boundary (other)", () =>
        {
            var (h, k, key) = RpUiFixture("QRP1", "clothes:top", TopRenderer, false);
            try
            {
                if (key == null) return;
                RpProbe("QRP1", h, k, key.Value, false, true);
            }
            finally { h.Dispose(); }
        });
        // run by name only (prints: no row runs them)
        if (only == null) return;
        Group("QRP2", "(print; R3b's probe, the contrast) BR-Chan's top in R3's headless fixture (Idle_00 at time 0, physics and the look off; the panel's «Make cloth», root (0, 10, 0)): the fixture, the openings, the clicks, the probe's marches and the candidates' table", () =>
        {
            var (h, k, key) = TearTarget(false, "clothes:top", TopRenderer, true);
            try
            {
                if (!Check("QRP2: the headless fixture (present)", Inst(h, k, key) != null)) return;
                RpProbe("QRP2", h, k, key, true, false);
            }
            finally { h.Dispose(); }
        });
        Group("QRP3", "(print; R3b's probe) BR-Chan's top in the UI's pose: QRP1's fixture with the probe's marches and the candidates' table", () =>
        {
            Info("QRP3 other placement rules of the click that measure proximity in space on the draped shape (read from ClothDamage.cs / DrapeQuickTear.cs; not touched in this phase, the lead's ruling): " +
                 "tears - DamageTearRun's start (QuickToBoundary < Me) and every point of DamageMarch / SeamLine (QuickToBoundary < Me, every boundary, no ring exempt; QD1, QD2, QE2); " +
                 "mesh holes - DamageHoleRun's centre clearance r + 1.3 A_h + Me (QuickToBoundary), its 'near a line' / 'near a hole' (QD1, QD9); small holes - DamageSmallHolesRun's r + Me (QD1); " +
                 "the outer-surface ray QuickOuter (0.3 units through the drape) for tears, holes and small holes and a rip's dry run OuterShare (QD1, QD2); the seam weight SeamNear (2 Me, a weight, not a rule); " +
                 "pieces: by the value field over the garment's edges (Dijkstra on the mesh) - not in space");
            var (h, k, key) = RpUiFixture("QRP3", "clothes:top", TopRenderer, false);
            try
            {
                if (key == null) return;
                RpProbe("QRP3", h, k, key.Value, true, false);
            }
            finally { h.Dispose(); }
        });
        Group("QRP4", "(information, the lead's request for the owner's trial) the trial outfit's jacket and skirt in the UI's pose, the panel's «Make cloth», 50 % and 85 %, three seeds: the rings by name, rips made / skipped per seed and where they start", () =>
        {
            foreach (var (name, part) in new[] { ("the trial jacket", "clothes:top"), ("the trial skirt", "clothes:bottom") })
            {
                var (h, k, key) = RpUiFixture("QRP4 " + name, part, null, true);
                try
                {
                    if (key == null) continue;
                    var rows = h.Part.Openings(k, key.Value, true);
                    var rings = RpRings(rows, Here(h, k, key.Value).Select(v => (float3)v).ToArray());
                    Measure($"QRP4 {name} ({key.Value.Renderer}): the openings: " + string.Join("; ", (rows ?? new List<ClothOpeningRow>()).Where(r => r.Opening).Select(r => $"{r.Name} {r.Kind} {r.Particles?.Length ?? 0} particles (loop #{r.Loop}, chain {r.Chain ?? "-"})")) +
                            "; the rips' rings: " + (rings.Count == 0 ? "none" : string.Join("; ", rings.Select(r => $"{r.Name} {r.P.Length} particles {F(r.Length, 2)} long, weight {F(r.Weight, 2)}"))));
                    foreach (float a in new[] { ClothDamage.Medium, ClothDamage.Heavy })
                        foreach (uint seed in RpSeeds)
                        {
                            var run = DmClick(h, k, key.Value, a, seed, out var r, out double ms, action: true);
                            var q = run?.Session?.Quick;
                            Measure($"QRP4 {name} at {F(100 * a, 0)} % seed {seed}: rips {q?.Rips} of {q?.RipsWanted}, tears {q?.Tears}, holes {q?.Holes}, pieces {q?.Pieces}, skipped {q?.Skipped}; openings [{q?.OpeningsText}]; " +
                                    $"the rips' distance fields {F(q?.RipFieldMs ?? 0, 1)} ms ({q?.RipFields}); {RpRipStarts(q)}");
                            Check($"QRP4 {name} at {F(100 * a, 0)} % seed {seed}: the click ran (print only)", run != null && run.Done && run.ErrorCode == null && q != null, run?.ErrorCode ?? (r.Ok ? "" : r.Code + " " + r.Message));
                            if (run?.Session?.Committed == true) DmUndo(h);
                        }
                }
                finally { h.Dispose(); }
            }
        });
    }
}
