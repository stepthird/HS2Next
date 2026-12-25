// UndressKernelTest: the graph build's weld and island attachments given by the caller (the lead's ruling 04:51; a torn garment's graph).
//   OM12  a Weld that says what the positions say gives the default build's graph (counts, batches, every array's digest); one split vertex given its own
//         particle gives one particle more, its triangles' edges apart from its parent's (and without the Weld the split welds back: the reason for it)
//   OM13  AttachPairs equal to the default build's own pairs gives the default graph; a subset gives exactly that subset; invalid pairs are skipped and counted
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Collections;
using Unity.Mathematics;

public static partial class UndressKernelTest
{
    /// <summary>A graph of a synthetic mesh with the caller's weld and attach pairs (null: not created).</summary>
    static ClothGraph BuildGraphWith(IList<float3> v, IList<int> idx, int[] weld, int2[] pairs, ClothBuildOptions? o = null)
    {
        using (var s = MakeSynth(v, idx))
        {
            if (weld != null) s.Mesh.Weld = new NativeArray<int>(weld, Allocator.TempJob);
            if (pairs != null) s.Mesh.AttachPairs = new NativeArray<int2>(pairs, Allocator.TempJob);
            try { return ClothGraph.Build(s.Mesh, o ?? ClothBuildOptions.Defaults); }
            finally
            {
                if (s.Mesh.Weld.IsCreated) s.Mesh.Weld.Dispose();
                if (s.Mesh.AttachPairs.IsCreated) s.Mesh.AttachPairs.Dispose();
            }
        }
    }

    /// <summary>The digest of every array and count of a graph (the weld counts apart: a given weld has no seam merge to count).</summary>
    static string GraphDigest(ClothGraph g)
    {
        var d = new Digest();
        void I(NativeArray<int> a) { d.Add(a.IsCreated ? a.Length : -1); if (a.IsCreated) for (int k = 0; k < a.Length; k++) d.Add(a[k]); }
        void B(NativeArray<byte> a) { d.Add(a.Length); for (int k = 0; k < a.Length; k++) d.Add((int)a[k]); }
        void F3(NativeArray<float3> a) { d.Add(a.Length); for (int k = 0; k < a.Length; k++) d.Add(a[k]); }
        void Fl(NativeArray<float> a) { d.Add(a.Length); for (int k = 0; k < a.Length; k++) d.Add(a[k]); }
        void I2(NativeArray<int2> a) { d.Add(a.Length); for (int k = 0; k < a.Length; k++) { d.Add(a[k].x); d.Add(a[k].y); } }
        void I3(NativeArray<int3> a) { d.Add(a.Length); for (int k = 0; k < a.Length; k++) { d.Add(a[k].x); d.Add(a[k].y); d.Add(a[k].z); } }
        void I4(NativeArray<int4> a) { d.Add(a.Length); for (int k = 0; k < a.Length; k++) { d.Add(a[k].x); d.Add(a[k].y); d.Add(a[k].z); d.Add(a[k].w); } }
        void F4(NativeArray<float4> a) { d.Add(a.Length); for (int k = 0; k < a.Length; k++) { d.Add(a[k].x); d.Add(a[k].y); d.Add(a[k].z); d.Add(a[k].w); } }
        void Bt(ClothBatches b) { I(b.Order); I(b.Start); }
        d.Add(g.RenderVertexCount); d.Add(g.ParticleCount); d.Add(g.DroppedDegenerate); d.Add(g.DroppedInner); d.Add(g.StrayCount); d.Add(g.IslandCount); d.Add(g.LargestIsland);
        d.Add(g.MeanEdge); d.Add(g.SelfExcludeDistance);
        I(g.RenderToParticle); I(g.ParticleVertex); F3(g.BindPosition); I4(g.BoneIndex); F4(g.BoneWeight); I(g.Island); B(g.BuildFlags); F3(g.Reference); F3(g.RefNormal);
        I3(g.Triangles); I2(g.Edges); Fl(g.EdgeRest); I4(g.Bends); Fl(g.BendRest); I2(g.Attach); Fl(g.AttachRest); I2(g.Distance2); Fl(g.Distance2Rest);
        I(g.RingStart); I(g.Ring); I(g.ExclStart); I(g.Excl);
        Bt(g.EdgeBatches); Bt(g.BendBatches); Bt(g.AttachBatches); Bt(g.Distance2Batches);
        return d.Hex;
    }

    static string GraphCounts(ClothGraph g) =>
        $"particles {g.ParticleCount}, triangles {g.Triangles.Length}, edges {g.Edges.Length} ({g.EdgeBatches.Count} batches), bends {g.Bends.Length} ({g.BendBatches.Count}), attach {g.Attach.Length} ({g.AttachBatches.Count}), " +
        $"islands {g.IslandCount}, stray {g.StrayCount}, exact weld {g.ExactWeldParticles}, seam merged {g.SeamMerged}, attach skipped {g.AttachSkipped}";

    /// <summary>The caller's pairs that give a graph its own attachments back: each pair once per end the build flagged attached (that end first).</summary>
    static int2[] OwnPairs(ClothGraph g)
    {
        var l = new List<int2>();
        for (int k = 0; k < g.Attach.Length; k++)
        {
            int2 p = g.Attach[k];
            if ((g.BuildFlags[p.x] & ClothFlags.IslandAttached) != 0) l.Add(new int2(p.x, p.y));
            if ((g.BuildFlags[p.y] & ClothFlags.IslandAttached) != 0) l.Add(new int2(p.y, p.x));
        }
        return l.ToArray();
    }

    static void Headless_D_Weld()
    {
        Group("OM12", "a given weld: the positions' own gives the default graph; a split vertex its own particle with its edges apart", () =>
        {
            // three 8 x 8 sheets side by side (spacing 0.1): the first two share a column of equal positions (the exact weld), the third's first column lies
            // 5e-6 beside the second's last (the seam weld)
            var a = Sheet(8, 8, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            var b = Sheet(8, 8, 0.1f, new float3(0.7f, 0f, 0f), new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            var c = Sheet(8, 8, 0.1f, new float3(1.4f + 5e-6f, 0f, 0f), new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            var m = Join(Join(a, b), c);
            using (var g0 = BuildGraph(m.v, m.idx))
            {
                Info("default: " + GraphCounts(g0));
                var weld = g0.RenderToParticle.ToArray();
                using (var g1 = BuildGraphWith(m.v, m.idx, weld, null))
                {
                    Info("weld given: " + GraphCounts(g1));
                    string h0 = GraphDigest(g0), h1 = GraphDigest(g1);
                    Check("OM12: the weld the positions give, given, builds the default graph (every array's digest; present: render vertices merged)",
                          h0 == h1 && g0.ParticleCount < m.v.Count && g0.SeamMerged > 0 && g1.SeamMerged == 0 && g1.ParticleCount == g0.ParticleCount,
                          $"digest {h0.Substring(0, 16)} vs {h1.Substring(0, 16)}; render vertices {m.v.Count}, particles {g0.ParticleCount} / {g1.ParticleCount}, seam merged {g0.SeamMerged} / {g1.SeamMerged}");
                }
                bool threw = false;
                try { using (BuildGraphWith(m.v, m.idx, Enumerable.Range(0, m.v.Count).Select(i => i == 3 ? 7 : i).ToArray(), null)) { } }
                catch (ArgumentException) { threw = true; }
                Check("OM12: a weld whose ids are not numbered by the lowest render vertex is refused (ArgumentException)", threw);
            }
            // one sheet; its interior vertex v split by the plane through it across the sheet: the positive triangles take a copy v' (its own particle)
            var s = Sheet(9, 9, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            int vi = 4 * 9 + 4;
            using (var gs = BuildGraph(s.v, s.idx))
            {
                var tris = gs.Triangles;
                var fans = ClothFans.Of(tris, gs.ParticleCount);
                var positive = new List<int>();
                int pv = gs.RenderToParticle[vi];
                int fan = ClothTear.SplitSides(gs.Reference, tris, fans, pv, gs.Reference[pv], new float3(1f, 0f, 0f), positive);
                // the render triangles of the positive graph triangles take the copy (graph triangle t is render triangle t here: no triangle dropped)
                var v2 = new List<float3>(s.v) { s.v[vi] };
                var idx2 = new List<int>(s.idx);
                foreach (int t in positive)
                    for (int k = 0; k < 3; k++) if (idx2[3 * t + k] == vi) idx2[3 * t + k] = v2.Count - 1;
                var weld = new int[v2.Count];
                for (int i = 0; i < s.v.Count; i++) weld[i] = gs.RenderToParticle[i];
                weld[v2.Count - 1] = gs.ParticleCount;
                using (var gw = BuildGraphWith(v2, idx2, weld, null))
                using (var gp = BuildGraph(v2, idx2))
                {
                    int dup = gs.ParticleCount;
                    var nb0 = new HashSet<int>(); var nb1 = new HashSet<int>();
                    bool joined = false;
                    for (int e = 0; e < gw.Edges.Length; e++)
                    {
                        int2 ed = gw.Edges[e];
                        if ((ed.x == pv && ed.y == dup) || (ed.x == dup && ed.y == pv)) joined = true;
                        if (ed.x == pv) nb0.Add(ed.y); if (ed.y == pv) nb0.Add(ed.x);
                        if (ed.x == dup) nb1.Add(ed.y); if (ed.y == dup) nb1.Add(ed.x);
                    }
                    bool sameTri = false;
                    for (int t = 0; t < gw.Triangles.Length; t++) { int3 f = gw.Triangles[t]; bool h0 = f.x == pv || f.y == pv || f.z == pv, h1 = f.x == dup || f.y == dup || f.z == dup; sameTri |= h0 && h1; }
                    Info($"split: fan {fan}, positive {positive.Count}; weld given: {GraphCounts(gw)}; by positions: {GraphCounts(gp)}; the parent's neighbours {nb0.Count}, the copy's {nb1.Count}, shared {nb0.Intersect(nb1).Count()}");
                    Check("OM12: one split vertex given its own particle: one particle more, no edge or triangle joins it to its parent, both sides keep edges (present: the plane divides the fan)",
                          positive.Count > 0 && positive.Count < fan && gw.ParticleCount == gs.ParticleCount + 1 && !joined && !sameTri && nb0.Count > 0 && nb1.Count > 0 &&
                          gw.Edges.Length == gs.Edges.Length + 2 && gw.RenderToParticle[v2.Count - 1] == dup,
                          $"particles {gs.ParticleCount} -> {gw.ParticleCount}, edges {gs.Edges.Length} -> {gw.Edges.Length} (the two edges on the plane doubled), joined {joined}, a shared triangle {sameTri}");
                    Check("OM12: without the weld the copy welds back into its parent (the positions alone cannot tear)", gp.ParticleCount == gs.ParticleCount && gp.Edges.Length == gs.Edges.Length,
                          $"particles {gp.ParticleCount}, edges {gp.Edges.Length}");
                }
            }
        });

        Group("OM13", "given attach pairs: the default's own pairs give the default graph; a subset gives exactly that subset; invalid pairs skipped", () =>
        {
            // a sheet 10 x 10 (spacing 0.1) and three small squares 0.02 above it (within the attach range 0.05): three attached islands
            var m = Sheet(10, 10, 0.1f, float3.zero, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f));
            foreach (var at in new[] { new float3(0.22f, 0.02f, 0.22f), new float3(0.52f, 0.02f, 0.62f), new float3(0.72f, 0.02f, 0.32f) })
                m = Join(m, Sheet(3, 3, 0.05f, at, new float3(1f, 0f, 0f), new float3(0f, 0f, 1f)));
            using (var g0 = BuildGraph(m.v, m.idx))
            {
                Info("default: " + GraphCounts(g0));
                var own = OwnPairs(g0);
                using (var g1 = BuildGraphWith(m.v, m.idx, null, own))
                using (var g2 = BuildGraphWith(m.v, m.idx, g0.RenderToParticle.ToArray(), own))
                {
                    string h0 = GraphDigest(g0), h1 = GraphDigest(g1), h2 = GraphDigest(g2);
                    Check("OM13: the default's own pairs, given, build the default graph (alone and with the weld; present: attachments >= 2)",
                          g0.Attach.Length >= 2 && h0 == h1 && h0 == h2 && g1.AttachSkipped == 0,
                          $"attachments {g0.Attach.Length} (given {own.Length} oriented), digest {h0.Substring(0, 16)} vs {h1.Substring(0, 16)} vs {h2.Substring(0, 16)}");
                }
                // a subset: the pairs of the first small island only, plus an invalid pair of each kind (out of range, a particle with itself)
                int island1 = g0.Island[g0.RenderToParticle[100]];
                var subset = own.Where(p => g0.Island[p.x] == island1 || g0.Island[p.y] == island1).ToList();
                var given = new List<int2>(subset) { new int2(0, g0.ParticleCount + 5), new int2(3, 3) };
                using (var g3 = BuildGraphWith(m.v, m.idx, null, given.ToArray()))
                {
                    var want = subset.Select(p => new int2(math.min(p.x, p.y), math.max(p.x, p.y))).Distinct().OrderBy(p => p.x).ThenBy(p => p.y).ToList();
                    var got = Enumerable.Range(0, g3.Attach.Length).Select(k => g3.Attach[k]).ToList();
                    bool same = want.Count == got.Count && want.Zip(got, (p, q) => p.Equals(q)).All(x => x);
                    int flagged = 0, flaggedWant = subset.Select(p => p.x).Distinct().Count();
                    for (int i = 0; i < g3.ParticleCount; i++) if ((g3.BuildFlags[i] & ClothFlags.IslandAttached) != 0) flagged++;
                    bool restsOk = true;
                    for (int k = 0; k < g3.Attach.Length; k++) restsOk &= Math.Abs(g3.AttachRest[k] - math.distance(g3.Reference[g3.Attach[k].x], g3.Reference[g3.Attach[k].y])) <= 1e-6f;
                    Check("OM13: a subset gives exactly that subset (rests from the reference, flags on the given first particles), the 2 invalid pairs skipped and counted",
                          subset.Count > 0 && subset.Count < own.Length && same && flagged == flaggedWant && restsOk && g3.AttachSkipped == 2 && g3.AttachBatches.Count > 0,
                          $"subset {subset.Count} of {own.Length} given -> attachments {got.Count} (want {want.Count}), flagged {flagged} (want {flaggedWant}), skipped {g3.AttachSkipped}");
                }
                using (var g4 = BuildGraphWith(m.v, m.idx, null, Array.Empty<int2>()))
                    Check("OM13: no pairs given: no attachment (a piece a tear made gets none)", g4.Attach.Length == 0 && g4.IslandCount == g0.IslandCount, $"attachments {g4.Attach.Length}, islands {g4.IslandCount}");
            }
        });
    }
}
