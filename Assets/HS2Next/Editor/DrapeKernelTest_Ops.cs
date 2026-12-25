// DrapeKernelTest, the garment operations on synthetic fixtures: DM11 (inner flaps on a tube around a box body), DM12 (the
// weight re-paint between two planes), DM13 (the coverage of a box body's vertices), DM14 (the UV raster against a double
// edge-function reference).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Collections;
using Unity.Mathematics;

public static partial class DrapeKernelTest
{
    static void Headless_C_Ops()
    {
        Group("DM11", "inner flaps: a lining flap inside a tube goes, with its residue; > 75 % removes nothing", DM11);
        Group("DM12", "weights: barycentric weights from a plane below, the fill beyond the reach, an island by its closest points", DM12);
        Group("DM13", "coverage per vertex: a box body half covered; the reveal grows by one ring", DM13);
        Group("DM14", "raster: UV triangles at 64 x 64 against a double edge-function reference", DM14);
    }

    // ------------------------------------------------------------ DM11

    /// <summary>A grid patch of (nu + 1) x (nv + 1) render vertices p(i, j) with one normal, appended to a mesh.</summary>
    static void Patch(List<float3> v, List<float3> nrm, List<int> idx, int nu, int nv, Func<int, int, float3> p, float3 normal, bool flip)
    {
        int b = v.Count;
        for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) { v.Add(p(i, j)); nrm.Add(normal); }
        for (int j = 0; j < nv; j++)
            for (int i = 0; i < nu; i++)
            {
                int a = b + j * (nu + 1) + i, c = a + 1, d = a + nu + 1, e = d + 1;
                if (!flip) idx.AddRange(new[] { a, c, e, a, e, d }); else idx.AddRange(new[] { a, e, c, a, d, e });
            }
    }

    /// <summary>A square tube of half size h around the y axis, y from -h to h, four faces of 8 x 8 quads with their own render
    /// vertices; normals outward (or inward).</summary>
    static void Tube(List<float3> v, List<float3> nrm, List<int> idx, float h, bool inward)
    {
        float s = inward ? -1f : 1f;
        const int q = 8;
        float t(int i) => -h + 2f * h * i / q;
        Patch(v, nrm, idx, q, q, (i, j) => new float3(h, t(j), t(i)), new float3(s, 0, 0), inward);
        Patch(v, nrm, idx, q, q, (i, j) => new float3(-h, t(j), t(i)), new float3(-s, 0, 0), !inward);
        Patch(v, nrm, idx, q, q, (i, j) => new float3(t(i), t(j), h), new float3(0, 0, s), !inward);
        Patch(v, nrm, idx, q, q, (i, j) => new float3(t(i), t(j), -h), new float3(0, 0, -s), inward);
    }

    static ClothFlapsResult Flaps(List<float3> v, List<float3> nrm, List<int> idx, BodyField field, out byte[] removed)
    {
        using (var syn = MakeSynth(v, idx))
        using (var g = ClothGraph.Build(syn.Mesh, ClothBuildOptions.Defaults))
        using (var n = new NativeArray<float3>(nrm.ToArray(), Allocator.TempJob))
        using (var rem = new NativeArray<byte>(idx.Count / 3, Allocator.TempJob))
        {
            var r = ClothFlaps.Classify(g, syn.Mesh.Indices, g.Reference, n, syn.Mesh.BoneIndex, syn.Mesh.BoneWeight, syn.Mesh.SkinMatrices, field.Desc(), rem);
            removed = rem.ToArray();
            return r;
        }
    }

    static void DM11()
    {
        var body = BoxMesh(float3.zero, new float3(0.5f, 1f, 0.5f), 8);
        using (var field = FieldOf(body, 0.05f))
        {
            // the tube (normals outward), 0.1 outside the body
            var v = new List<float3>(); var nrm = new List<float3>(); var idx = new List<int>();
            const float h = 0.6f;
            Tube(v, nrm, idx, h, false);
            int tubeTris = idx.Count / 3;
            // the lining flap: from the +x face's bottom rim up inside the tube to y = -0.2, facing the body (-x)
            float z(int i) => -h + 2f * h * i / 8;
            Patch(v, nrm, idx, 8, 4, (i, j) => j == 0 ? new float3(h, -h, z(i)) : new float3(0.58f, -h + 0.1f * j, z(i)), new float3(-1, 0, 0), true);
            int flapTris = idx.Count / 3 - tubeTris;
            // the residue: a tab folding back outward (+x) from the flap's top edge, joined to nothing else
            Patch(v, nrm, idx, 8, 1, (i, j) => new float3(0.58f, -0.2f + 0.1f * j, z(i)), new float3(1, 0, 0), false);
            int tabTris = idx.Count / 3 - tubeTris - flapTris;
            var r = Flaps(v, nrm, idx, field, out byte[] removed);
            int wrong = 0;
            for (int t = 0; t < removed.Length; t++) if ((removed[t] != 0) != (t >= tubeTris)) wrong++;
            Check("the flap's triangles go, with the tab beside them (the residue), and nothing of the tube (present: the flap has >= 20 triangles)",
                  wrong == 0 && r.Flaps == flapTris && r.Residue == tabTris && r.Removed == flapTris + tabTris && !r.TooMany && flapTris >= 20,
                  $"triangles {r.Triangles} (tube {tubeTris}, flap {flapTris}, tab {tabTris}); candidates {r.Candidates}, seeds {r.Seeds}, flaps {r.Flaps}, residue {r.Residue}, removed {r.Removed}, share {G(r.Share)}; wrong {wrong}; {F(r.Ms, 1)} ms");
            // a tube whose every triangle faces the body: more than 75 % would go, nothing goes
            var v2 = new List<float3>(); var n2 = new List<float3>(); var i2 = new List<int>();
            Tube(v2, n2, i2, h, true);
            var r2 = Flaps(v2, n2, i2, field, out byte[] removed2);
            Check("a fixture where > 75 % qualify loses nothing and reports too many (cloth.flapsTooMany)", r2.TooMany && r2.Removed == 0 && removed2.All(b => b == 0) && r2.Share > 0.75f,
                  $"triangles {r2.Triangles}; candidates {r2.Candidates}, seeds {r2.Seeds}, flaps {r2.Flaps}; share {G(r2.Share)}; too many {r2.TooMany}; removed {r2.Removed}");
        }
    }

    // ------------------------------------------------------------ DM12

    static void DM12()
    {
        // the source: a plane at y = 0, x 0..2, z 0..1 (normals +y), weighted to bones 0 and 1 linearly in z (1 - z, z)
        var (sv, si) = Sheet(21, 11, 0.1f, float3.zero, new float3(1, 0, 0), new float3(0, 0, 1));
        // the target: a plane 0.1 above, x 0.03..2.63 (beyond the reach from x 2.33), and an island at y 0.15 facing down
        var (tv, ti) = Sheet(27, 10, 0.1f, new float3(0.03f, 0.1f, 0.03f), new float3(1, 0, 0), new float3(0, 0, 1));
        var (iv, ii) = Sheet(3, 3, 0.1f, new float3(1.0f, 0.15f, 0.4f), new float3(0, 0, 1), new float3(1, 0, 0));
        var v = tv.Concat(iv).ToList();
        var idx = ti.Concat(ii.Select(i => i + tv.Count)).ToList();
        var o = ClothBuildOptions.Defaults; o.IslandAttach = false;
        using (var g = BuildGraph(v, idx, o))
        using (var spos = new NativeArray<float3>(sv.ToArray(), Allocator.TempJob))
        using (var sind = new NativeArray<int>(si.ToArray(), Allocator.TempJob))
        using (var sbi = new NativeArray<int4>(sv.Select(_ => new int4(0, 1, 0, 0)).ToArray(), Allocator.TempJob))
        using (var sbw = new NativeArray<float4>(sv.Select(p => new float4(1f - p.z, p.z, 0f, 0f)).ToArray(), Allocator.TempJob))
        using (var oi = new NativeArray<int4>(g.ParticleCount, Allocator.TempJob))
        using (var ow = new NativeArray<float4>(g.ParticleCount, Allocator.TempJob))
        using (var st = new NativeArray<byte>(g.ParticleCount, Allocator.TempJob))
        {
            var src = new ClothWeightsSource { Positions = spos, Indices = sind, BoneIndex = sbi, BoneWeight = sbw };
            var r = ClothWeights.Transfer(g, g.Reference, src, ClothWeights.DefaultReach, default, default, oi, ow, st);
            Info($"accepted {r.Accepted}, filled {r.Filled}, closest {r.Closest}, kept {r.Kept}, dropped {r.Dropped}, sweeps {r.Sweeps}; distance mean {G(r.MeanDistance)} max {G(r.MaxDistance)}; {F(r.Ms, 1)} ms");
            int island0 = g.RenderToParticle[tv.Count];
            bool InIsland(int p) => g.Island[p] == g.Island[island0];
            // accepted: the barycentric blend of a linear weight is the weight at the closest point (min(x, 2), 0, z): (1 - z, z)
            int acc = 0, accOk = 0; double accWorst = 0;
            for (int p = 0; p < g.ParticleCount; p++)
            {
                if (st[p] != ClothWeights.Accepted) continue;
                acc++;
                double z = g.Reference[p].z;
                double err = PairErr(oi[p], ow[p], 1 - z, z);
                accWorst = Math.Max(accWorst, err);
                if (err <= 1e-6) accOk++;
            }
            int beyond = Enumerable.Range(0, g.ParticleCount).Count(p => !InIsland(p) && g.Reference[p].x > 2.3f);
            int beyondFilled = Enumerable.Range(0, g.ParticleCount).Count(p => !InIsland(p) && g.Reference[p].x > 2.3f && st[p] == ClothWeights.Filled);
            Check("within the reach every particle takes the barycentric weights (within 1e-6, the larger first; present: accepted >= 100)",
                  acc >= 100 && accOk == acc && acc == Enumerable.Range(0, g.ParticleCount).Count(p => !InIsland(p) && g.Reference[p].x < 2.25f),
                  $"accepted {acc}, within 1e-6 {accOk}; worst {E(accWorst)}");
            // filled in the first sweep: the mean of the accepted neighbours' weight sets, renormalised
            int first = 0, firstOk = 0; double fillWorst = 0;
            for (int p = 0; p < g.ParticleCount; p++)
            {
                if (st[p] != ClothWeights.Filled) continue;
                var nb = new List<int>();
                for (int k = g.RingStart[p]; k < g.RingStart[p + 1]; k++) if (st[g.Ring[k]] == ClothWeights.Accepted) nb.Add(g.Ring[k]);
                if (nb.Count == 0) continue;
                first++;
                var sums = new Dictionary<int, double>();
                foreach (int j in nb) for (int q = 0; q < 4; q++) if (ow[j][q] > 0f) { sums.TryGetValue(oi[j][q], out double s); sums[oi[j][q]] = s + ow[j][q] / nb.Count; }
                var top = sums.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key).Take(4).ToList();
                double tot = top.Sum(kv => kv.Value);
                double err = 0;
                for (int q = 0; q < top.Count; q++) err = Math.Max(err, Math.Abs(ow[p][q] - top[q].Value / tot) + (oi[p][q] == top[q].Key ? 0 : 1));
                fillWorst = Math.Max(fillWorst, err);
                if (err <= 1e-6) firstOk++;
            }
            Check("beyond the reach a particle takes its neighbours' mean (the first sweep's within 1e-6; present: filled >= 1)",
                  r.Filled >= 1 && beyondFilled == beyond && first >= 1 && firstOk == first,
                  $"beyond the reach {beyond}, filled {beyondFilled}; first-sweep fills {first}, within 1e-6 {firstOk}; worst {E(fillWorst)}");
            // the island faces away from the source: none accepted, every particle by its closest point without the thresholds
            int isl = 0, islOk = 0; double islWorst = 0;
            for (int p = 0; p < g.ParticleCount; p++)
            {
                if (!InIsland(p)) continue;
                isl++;
                double z = g.Reference[p].z;
                double err = PairErr(oi[p], ow[p], 1 - z, z);
                islWorst = Math.Max(islWorst, err);
                if (st[p] == ClothWeights.Closest && err <= 1e-6) islOk++;
            }
            Check("an island without an accepted particle takes its closest points' weights (within 1e-6)", isl == 9 && islOk == isl && r.Closest == isl,
                  $"island particles {isl}, by the closest point {islOk} (closest in all {r.Closest}); worst {E(islWorst)}");
        }
    }

    /// <summary>The error of a weight set against bone 0 at <paramref name="w0"/> and bone 1 at <paramref name="w1"/> (a zero weight
    /// absent): the largest weight difference, or 1 when another bone has weight, the larger is not first or slots 3 and 4 are used.</summary>
    static double PairErr(int4 bi, float4 bw, double w0, double w1)
    {
        double e = 0, g0 = 0, g1 = 0;
        for (int q = 0; q < 4; q++)
        {
            if (bw[q] == 0f) continue;
            if (bi[q] == 0) g0 += bw[q]; else if (bi[q] == 1) g1 += bw[q]; else e = 1;
        }
        e = Math.Max(e, Math.Max(Math.Abs(g0 - w0), Math.Abs(g1 - w1)));
        if (bw.x < bw.y - 1e-6f || bw.z != 0f || bw.w != 0f) e = 1;
        return e;
    }

    // ------------------------------------------------------------ DM13

    static double3 ClosestD(double3 p, double3 a, double3 b, double3 c)
    {
        // Ericson 5.1.5 in double (the reference)
        double3 ab = b - a, ac = c - a, ap = p - a;
        double d1 = math.dot(ab, ap), d2 = math.dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return a;
        double3 bp = p - b;
        double d3 = math.dot(ab, bp), d4 = math.dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return b;
        double vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + d1 / (d1 - d3) * ab;
        double3 cp = p - c;
        double d5 = math.dot(ab, cp), d6 = math.dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return c;
        double vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + d2 / (d2 - d6) * ac;
        double va = d3 * d6 - d5 * d4;
        if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0) return b + (d4 - d3) / ((d4 - d3) + (d5 - d6)) * (c - b);
        double den = 1 / (va + vb + vc);
        return a + ab * (vb * den) + ac * (vc * den);
    }

    static void DM13()
    {
        // the masked mesh: a box body; the source: a tube of half size 0.55 over its lower half (y -1.1 to 0)
        var (bv, bi) = BoxMesh(float3.zero, new float3(0.5f, 1f, 0.5f), 8);
        var v = new List<float3>(); var nrm = new List<float3>(); var idx = new List<int>();
        const int q = 8;
        float t(int i) => -0.55f + 1.1f * i / q;
        float y(int j) => -1.1f + 1.1f * j / q;
        Patch(v, nrm, idx, q, q, (i, j) => new float3(0.55f, y(j), t(i)), new float3(1, 0, 0), false);
        Patch(v, nrm, idx, q, q, (i, j) => new float3(-0.55f, y(j), t(i)), new float3(-1, 0, 0), true);
        Patch(v, nrm, idx, q, q, (i, j) => new float3(t(i), y(j), 0.55f), new float3(0, 0, 1), true);
        Patch(v, nrm, idx, q, q, (i, j) => new float3(t(i), y(j), -0.55f), new float3(0, 0, -1), false);
        const float reach = ClothCoverage.DefaultReach;
        using (var masked = new NativeArray<float3>(bv.ToArray(), Allocator.TempJob))
        using (var mi = new NativeArray<int>(bi.ToArray(), Allocator.TempJob))
        using (var sp = new NativeArray<float3>(v.ToArray(), Allocator.TempJob))
        using (var sx = new NativeArray<int>(idx.ToArray(), Allocator.TempJob))
        using (var cov = new NativeArray<byte>(bv.Count, Allocator.TempJob))
        using (var rev = new NativeArray<byte>(bv.Count, Allocator.TempJob))
        {
            var st = ClothCoverage.Covered(masked, mi, sp, sx, reach, cov, rev);
            // the reference: every vertex's distance to every source triangle in double
            var refCov = new bool[bv.Count];
            double margin = double.MaxValue;
            for (int k = 0; k < bv.Count; k++)
            {
                double best = double.MaxValue;
                double3 p = D(bv[k]);
                for (int tri = 0; tri < idx.Count; tri += 3)
                    best = Math.Min(best, math.length(p - ClosestD(p, D(v[idx[tri]]), D(v[idx[tri + 1]]), D(v[idx[tri + 2]]))));
                refCov[k] = best <= reach;
                margin = Math.Min(margin, Math.Abs(best - reach));
            }
            int same = Enumerable.Range(0, bv.Count).Count(k => (cov[k] != 0) == refCov[k]);
            int covered = cov.Count(b => b != 0);
            int lowerHalf = Enumerable.Range(0, bv.Count).Count(k => refCov[k] && bv[k].y <= 0.001f);
            Check("the covered vertices are the reference's (double closest points within 0.15; the lower half of the body; present: covered > 0)",
                  same == bv.Count && covered > 0 && lowerHalf == covered && margin > 1e-4,
                  $"vertices {bv.Count}; covered {covered} (all with y <= 0: {lowerHalf}); equal to the reference {same}; the closest distance to the reach {E(margin)}; {F(st.Ms, 2)} ms");
            // the reveal: uncovered vertices and every corner of a triangle with an uncovered corner
            var refRev = new bool[bv.Count];
            for (int k = 0; k < bv.Count; k++) refRev[k] = !refCov[k];
            for (int tri = 0; tri < bi.Count; tri += 3)
                if (!refCov[bi[tri]] || !refCov[bi[tri + 1]] || !refCov[bi[tri + 2]]) { refRev[bi[tri]] = true; refRev[bi[tri + 1]] = true; refRev[bi[tri + 2]] = true; }
            int sameRev = Enumerable.Range(0, bv.Count).Count(k => (rev[k] != 0) == refRev[k]);
            int uncovered = bv.Count - covered, revealed = rev.Count(b => b != 0);
            Check("the reveal is the uncovered vertices grown by one ring (present: revealed > 0, the ring > 0)",
                  sameRev == bv.Count && revealed > uncovered && uncovered > 0 && st.Covered == covered && st.Revealed == revealed,
                  $"uncovered {uncovered}, revealed {revealed} (the ring {revealed - uncovered}); equal to the reference {sameRev}");
        }
    }

    // ------------------------------------------------------------ DM14

    static void DM14()
    {
        const int W = 64, H = 64;
        // T0 a general triangle (reveal 1, 0, 0); T1 shares its edge b-c (reveal 0, 1, 1); T2 a horizontal edge through the
        // centres of row 40 and a vertical one through column 50 (reveal 1, 1, 1); T3 overlaps T0 (reveal 0, 0, 0)
        var uv = new List<float2>
        {
            new float2(0.1f, 0.1f), new float2(0.9f, 0.25f), new float2(0.3f, 0.85f),
            new float2(0.9f, 0.25f), new float2(0.95f, 0.9f), new float2(0.3f, 0.85f),
            new float2(50.5f / W, 40.5f / H), new float2(50.5f / W, 60.5f / H), new float2(30.5f / W, 40.5f / H),
            new float2(0.2f, 0.2f), new float2(0.5f, 0.2f), new float2(0.35f, 0.5f),
        };
        var reveal = new byte[] { 1, 0, 0, 0, 1, 1, 1, 1, 1, 0, 0, 0 };
        var tris = Enumerable.Range(0, 12).ToArray();
        // the reference: every texel centre against every triangle in double (counter-clockwise, top-left ties)
        int[] refCover = new int[W * H];
        bool[] refRaw = new bool[W * H];
        for (int tri = 0; tri < 12; tri += 3)
        {
            double2 a = new double2((double)uv[tri].x * W, (double)uv[tri].y * H), b = new double2((double)uv[tri + 1].x * W, (double)uv[tri + 1].y * H), c = new double2((double)uv[tri + 2].x * W, (double)uv[tri + 2].y * H);
            double ra = reveal[tri], rb = reveal[tri + 1], rc = reveal[tri + 2];
            double area = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            if (area == 0) continue;
            if (area < 0) { var sb = b; b = c; c = sb; double sr = rb; rb = rc; rc = sr; area = -area; }
            bool In(double2 p0, double2 p1, double2 p)
            {
                double e = (p1.x - p0.x) * (p.y - p0.y) - (p1.y - p0.y) * (p.x - p0.x);
                bool tl = (p1.y - p0.y) < 0 || ((p1.y - p0.y) == 0 && (p1.x - p0.x) < 0);
                return e > 0 || (e == 0 && tl);
            }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    var p = new double2(x + 0.5, y + 0.5);
                    if (!In(a, b, p) || !In(b, c, p) || !In(c, a, p)) continue;
                    refCover[y * W + x]++;
                    double eab = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
                    double ebc = (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x);
                    double eca = (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x);
                    if ((ebc * ra + eca * rb + eab * rc) / area >= 0.5) refRaw[y * W + x] = true;
                }
        }
        var refGrown = new bool[W * H];
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                for (int dy = -2; dy <= 2 && !refGrown[y * W + x]; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx >= 0 && yy >= 0 && xx < W && yy < H && refRaw[yy * W + xx]) { refGrown[y * W + x] = true; break; }
                    }
        using (var nuv = new NativeArray<float2>(uv.ToArray(), Allocator.TempJob))
        using (var ni = new NativeArray<int>(tris, Allocator.TempJob))
        using (var nr = new NativeArray<byte>(reveal, Allocator.TempJob))
        using (var raw = new NativeArray<byte>(W * H, Allocator.TempJob))
        using (var grown = new NativeArray<byte>(W * H, Allocator.TempJob))
        using (var covers = new NativeArray<byte>(W * H, Allocator.TempJob))
        using (var covers2 = new NativeArray<byte>(W * H, Allocator.TempJob))
        {
            var s0 = ClothCoverage.Raster(nuv, ni, nr, W, H, 0, raw, covers);
            var s2 = ClothCoverage.Raster(nuv, ni, nr, W, H, 2, grown, covers2);
            int coverDiff = Enumerable.Range(0, W * H).Count(i => covers[i] != refCover[i]);
            int t0 = Enumerable.Range(0, W * H).Count(i => refCover[i] > 0);
            int onRow40 = Enumerable.Range(30, 21).Count(x => refCover[40 * W + x] > 0), onCol50 = Enumerable.Range(40, 21).Count(y => refCover[y * W + 50] > 0);
            int overlapRef = refCover.Count(c => c >= 2);
            Check("the covered texels and their counts equal the double reference exactly (present: >= 100 texels; the ties on row 40 and column 50 met)",
                  coverDiff == 0 && t0 >= 100 && s0.Covered == refCover.Count(c => c > 0) && s0.Overlap == overlapRef && overlapRef > 0,
                  $"texels covered {s0.Covered} (reference {refCover.Count(c => c > 0)}), overlapping {s0.Overlap} (reference {overlapRef}); differing {coverDiff}; covered on row 40 {onRow40}, on column 50 {onCol50}; triangles {s0.Triangles}; {F(s0.Ms, 2)} ms");
            int rawDiff = Enumerable.Range(0, W * H).Count(i => (raw[i] != 0) != refRaw[i]);
            int grownDiff = Enumerable.Range(0, W * H).Count(i => (grown[i] != 0) != refGrown[i]);
            Check("the barycentric reveal (>= 0.5) and the growth by 2 texels equal the reference", rawDiff == 0 && grownDiff == 0 && s0.RevealedRaw > 0 && s2.Revealed > s2.RevealedRaw,
                  $"revealed {s0.RevealedRaw} (reference {refRaw.Count(b => b)}), grown {s2.Revealed} (reference {refGrown.Count(b => b)}); differing {rawDiff} / {grownDiff}");
        }
    }
}
