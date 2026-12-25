// The tear look's file, model and pure arithmetic (format revision 6 widened again, no new revision, 9.5-9.7, 10.3, 14): QM2 the edge distance on a
// grid with a straight slit and a hole (the analytic distance at every vertex) and on a two-layer shell torn on its top layer (the lower layer beyond the rim's reach stays far);
// QM3 the tear edges on a mesh holding hems, a UV seam, a removed-flap boundary, a slit, a hole, a stretch split and a removed piece, and «Fray the hems» adding the main island's
// hems and never a small part's; QM4 the removal closure and the renumbering (an independent later operation kept and equal to a fresh log of the kept operations, a dependent
// one going with its parent, all removed = untorn); QM6 section 7 never changes the replay; QS1 files without the new state keep their bytes (the committed fixtures, the 73f
// player's files when the developer's copy is present); QS3 `looks`, section 7 and HNCG section 6 written and read bit for bit, unknown members and sections kept; QS5 section 7
// shorter or longer than section 5; QS6 the limits (the 65th hole merges, the 65th entry and hole kept and inactive). Also the look values, the presets, the hole merge, the
// weak spots and the groups. Synthetic meshes, ids and values; the 73f files are read from Cache/fixtures73a (the developer's copy, gitignored and not exported; each absent
// file prints "WARN development input absent: Cache/fixtures73a/<file>", which the row counts).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;

namespace HS2Next.Save.Tests
{
    public static class DocTests_TearLook73a
    {
        static bool Same(byte[] a, byte[] b) => a != null && b != null && a.SequenceEqual(b);
        static int BitsOf(float f) => BitConverter.ToInt32(BitConverter.GetBytes(f), 0);
        static bool BitsAll(float[] a, float[] b) => a == null && b == null || a != null && b != null && a.Length == b.Length && Enumerable.Range(0, a.Length).All(i => BitsOf(a[i]) == BitsOf(b[i]));
        static string Text(byte[] b) => new UTF8Encoding(false).GetString(b);
        static string F(double x) => x.ToString("R", System.Globalization.CultureInfo.InvariantCulture);

        public static void Run(TestRunner t)
        {
            QM2(t);
            QM3(t);
            QM4(t);
            QM6(t);
            QS1(t);
            QS3(t);
            QS5(t);
            QS6(t);
            LookValues(t);
            Holes(t);
            WeakSpots(t);
            Groups(t);
            HoleGroups(t);
            FarValue(t);
            HoleScale(t);
            ShallowCopy(t);
        }

        // ---------------- CharaCloth.ShallowCopy (R2's approved design for shot holes, item 2) ----------------

        static void ShallowCopy(TestRunner t)
        {
            var b = LookBlock();
            ClothEdits.Use(b, DocTests_Tear73.TornKey, null, null, out _);
            string j0 = b.ToJson();
            var c = b.ShallowCopy();
            t.Check(c.ToJson() == j0 && ReferenceEquals(c.Parts, b.Parts) && ReferenceEquals(c.Chains, b.Chains) && ReferenceEquals(c.Masks, b.Masks) &&
                    !ReferenceEquals(c.Looks, b.Looks) && c.Looks.Count == b.Looks.Count && c.Looks.Zip(b.Looks, ReferenceEquals).All(x => x),
                "SC: the copy writes the original's JSON; it shares parts, chains and masks, and holds a new looks list of the same entries");
            int n0 = b.Looks.Count;
            c.Looks.Add(new ClothLookEntry(new ClothGarmentKey("clothes:shoes", "o_shoe", "test.mod#207", 247, 50)));
            t.Check(b.Looks.Count == n0 && b.ToJson() == j0 && c.Looks.Count == n0 + 1, "SC: an entry added to the copy's looks leaves the original's count and JSON unchanged");
            var c2 = b.ShallowCopy();
            int h0 = b.Looks[0].Holes.Count;
            var e = c2.Looks[0].Clone();
            c2.Looks[0] = e;
            ClothLooks.AddHole(e, ClothSmallHole.Of(0.9f, 0.1f, 0f, 0.05f, 31, ClothSmallHole.FromShot), out _);
            t.Check(b.Looks[0].Holes.Count == h0 && b.ToJson() == j0, "SC: a hole added to a cloned entry of the copy leaves the original entry's holes unchanged");
            t.Check(c2.Looks[0].Holes.Count == h0 + 1 && c2.ToJson() != j0, "SC: present: the copy holds the new hole");
        }

        // ---------------- the hole scale (the lead's ruling of 19:53, "small holes stay small") ----------------

        static void HoleScale(TestRunner t)
        {
            var bold = ClothValues.Look(null, "clothes:top", "x");
            double sb = bold.HoleScale(0.05);
            double cut = 0.05 + sb * bold.Ragged;
            t.Check(bold.Ragged == 0.10f && bold.FrayWidth == 0.10f && Math.Abs(sb - 1.0 / 6) < 1e-6 && Math.Abs(cut - 0.0667) < 5e-5,
                "HS: at «Bold» (ragged 0.10, frayWidth 0.10) a hole of r 0.05 has sigma 1/6 (" + F(sb) + ") and a mean cut radius r + sigma x ragged = 0.0667 (" + F(cut) + ")");
            var fineSet = new ClothValueSet();
            ClothValues.SetMany(fineSet, ClothValues.LookPreset(ClothValues.PresetFine), "clothes:top", "x", ClothValueScope.Look, out _);
            var fine = ClothValues.Look(fineSet, "clothes:top", "x");
            double sf = fine.HoleScale(0.05);
            t.Check(fine.Ragged == 0.02f && fine.FrayWidth == 0.03f && Math.Abs(sf - 5.0 / 7) < 1e-6, "HS: at «Fine» (ragged 0.02, frayWidth 0.03) sigma = 5/7 (" + F(sf) + ")");
            double s = 2.0 * bold.Ragged + bold.FrayWidth;
            t.Check(bold.HoleScale(s) == 1.0 && bold.HoleScale(0.5) == 1.0 && ClothLookValues.HoleScale(0.31, 0.1, 0.1) == 1.0, "HS: r >= 2 x ragged + frayWidth gives 1");
            t.Check(ClothLookValues.HoleScale(0.05, 0, 0) == 1.0 && ClothLookValues.HoleDistance(0.08, 0.05, 0, 0) == 0.08 - 0.05, "HS: both lengths 0 give 1 (the plain distance)");
            // the normalized distance is continuous in r across sigma = 1 (at r = 2 x ragged + frayWidth)
            const double D = 0.6, eps = 1e-7;
            double fl = bold.HoleDistance(D, s - eps), fm = bold.HoleDistance(D, s), fh = bold.HoleDistance(D, s + eps);
            t.Check(Math.Abs(fl - fm) < 1e-5 && Math.Abs(fh - fm) < 1e-5 && fm == D - s, "HS: the normalized distance is continuous in r across sigma = 1 (" + F(fl) + ", " + F(fm) + ", " + F(fh) + ")");
            t.Check(bold.HoleDistance(0.06, 0.05) == (0.06 - 0.05) / bold.HoleScale(0.05) && bold.HoleDistance(0.04, 0.05) < 0, "HS: inside the hole negative, outside (|p - c| - r) / sigma");
            t.Check(ClothLookValues.HoleScale(0, 0.1, 0.1) == 0 && double.IsPositiveInfinity(ClothLookValues.HoleDistance(0.01, 0, 0.1, 0.1)), "HS: a hole of no radius has sigma 0 and no effect");
        }

        // ---------------- the far value (the lead's ruling, from R) ----------------

        static void FarValue(TestRunner t)
        {
            // at the limits' values the reach R and DMax stay below the far value, so a vertex no tear edge reaches is never inside the look's reach
            var widest = ClothValues.Look(ClothValueSet.From(JObject.Parse("{\"frayWidth\": 0.30, \"ragged\": 0.15, \"edgeBand\": 0.05}")), "clothes:top", "x");
            t.Check(widest.FrayWidth == ClothValues.MaxFrayWidth && widest.Ragged == ClothValues.MaxRagged && widest.EdgeBand == ClothValues.MaxEdgeBand &&
                    ClothLookDerive.Far > widest.Reach && ClothLookDerive.Far > widest.DMax,
                "FV: at the limits (frayWidth 0.30, ragged 0.15, edgeBand 0.05) the far value " + F(ClothLookDerive.Far) + " is above R " + F(widest.Reach) + " and DMax " + F(widest.DMax));
        }

        // ---------------- meshes and resolved operations ----------------

        /// <summary>A planar grid of (w + 1) x (h + 1) vertices <paramref name="step"/> apart in x and y (z 0), two triangles a cell ((a, b, d), (a, d, c)), one submesh, UV0.</summary>
        public static ClothMeshArrays Plane(int w, int h, double step)
        {
            int n = (w + 1) * (h + 1);
            var m = new ClothMeshArrays { VertexCount = n, Positions = new float[3 * n] };
            m.UvDims[0] = 2;
            m.Uvs[0] = new float[2 * n];
            for (int j = 0; j <= h; j++)
                for (int i = 0; i <= w; i++)
                {
                    int v = j * (w + 1) + i;
                    m.Positions[3 * v] = (float)(i * step);
                    m.Positions[3 * v + 1] = (float)(j * step);
                    m.Uvs[0][2 * v] = i / (float)w;
                    m.Uvs[0][2 * v + 1] = j / (float)h;
                }
            var ix = new List<int>();
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    int a = j * (w + 1) + i, b = a + 1, c = a + w + 1, d = c + 1;
                    ix.AddRange(new[] { a, b, d, a, d, c });
                }
            m.SubMeshes.Add(ix.ToArray());
            return m;
        }

        /// <summary>Builds one resolved operation against a torn mesh without changing it (splits by a side test on centroids, removals, a cut through a triangle).</summary>
        sealed class Ob
        {
            readonly ClothTornMesh w;
            public readonly ClothTearOp Op;
            readonly List<double[]> newPos = new List<double[]>();
            readonly Dictionary<int, int[]> tri = new Dictionary<int, int[]>();
            readonly Dictionary<int, int> sub = new Dictionary<int, int>();
            readonly HashSet<int> dead = new HashSet<int>();
            int total;

            public Ob(ClothTornMesh w, byte kind)
            {
                this.w = w;
                Op = new ClothTearOp { Kind = kind };
                total = w.TriangleTotal;
            }

            public int VertexCount => w.VertexCount + Op.Vertices.Count;
            public double[] Pos(int v) => v < w.VertexCount ? new double[] { w.Position(v, 0), w.Position(v, 1), w.Position(v, 2) } : newPos[v - w.VertexCount];

            public int AddVertex(int a, int b, float t)
            {
                Op.Vertices.Add(new ClothTearVertex(a, b, t));
                var pa = Pos(a);
                var pb = Pos(b);
                newPos.Add(new[] { pa[0] + (pb[0] - pa[0]) * t, pa[1] + (pb[1] - pa[1]) * t, pa[2] + (pb[2] - pa[2]) * t });
                return VertexCount - 1;
            }

            public List<int> Live()
            {
                var l = new List<int>();
                for (int id = 0; id < total; id++) if (!dead.Contains(id) && (id >= w.TriangleTotal || w.IsAlive(id))) l.Add(id);
                return l;
            }

            public int[] Corners(int id) => tri.TryGetValue(id, out var c) ? c : new[] { w.Corner(id, 0), w.Corner(id, 1), w.Corner(id, 2) };
            int Sub(int id) => id < w.TriangleTotal ? w.SubMeshOf(id) : sub[id];

            public double[] Centroid(int id)
            {
                var p = Corners(id).Select(Pos).ToArray();
                return new[] { (p[0][0] + p[1][0] + p[2][0]) / 3, (p[0][1] + p[1][1] + p[2][1]) / 3, (p[0][2] + p[1][2] + p[2][2]) / 3 };
            }

            public void Repoint(int id, int[] c) { Op.Triangles.Add(ClothTriangleChange.RepointOf(id, c[0], c[1], c[2])); tri[id] = c; }
            public void Remove(int id) { Op.Triangles.Add(ClothTriangleChange.RemoveOf(id)); dead.Add(id); }

            public int Append(int from, int[] c)
            {
                int s = Sub(from);
                Op.Triangles.Add(ClothTriangleChange.AppendOf(from, c[0], c[1], c[2], s));
                sub[total] = s;
                tri[total] = c;
                return total++;
            }

            /// <summary>Splits vertex v: the live triangles round it whose centroid passes <paramref name="plus"/> take a copy. The copy's index, or -1 (nothing made).</summary>
            public int Split(int v, Func<double[], bool> plus)
            {
                var fan = Live().Where(id => Corners(id).Contains(v)).ToList();
                var pos = fan.Where(id => plus(Centroid(id))).ToList();
                if (pos.Count == 0 || pos.Count == fan.Count) return -1;
                int dup = AddVertex(v, v, 0f);
                foreach (int id in pos) Repoint(id, Corners(id).Select(x => x == v ? dup : x).ToArray());
                return dup;
            }

            /// <summary>A cut through triangle id: a vertex half-way along its first edge and its split copy; the triangle re-pointed to one half, the other appended. The appended id.</summary>
            public int CutTriangle(int id)
            {
                var c = Corners(id);
                int x = AddVertex(Math.Min(c[0], c[1]), Math.Max(c[0], c[1]), 0.5f);
                int y = AddVertex(x, x, 0f);
                Repoint(id, new[] { x, c[1], c[2] });
                return Append(id, new[] { c[0], y, c[2] });
            }
        }

        static int Add(TestRunner t, ClothDrape d, ClothTornMesh wk, Ob b, uint seed, uint group = 0, byte flags = 0, string what = null)
        {
            b.Op.Seed = seed;
            b.Op.Group = group;
            b.Op.Flags = flags;
            int i = ClothEdits.AppendTear(d, b.Op, wk, out string why);
            if (i < 0) t.Check(false, (what ?? "an operation") + " appended (" + why + ")");
            return i;
        }

        static bool SameArrays(ClothMeshArrays a, ClothMeshArrays b) => DocTests_Tear73.SameArrays(a, b);

        static List<(ushort id, byte[] payload)> Sections(byte[] b) => DocTests_Tear73.Sections(b);

        /// <summary>A version-2 drape blob of <paramref name="n"/> vertices from its sections, as given (no check).</summary>
        static byte[] Blob(int n, IEnumerable<(ushort id, byte[] payload)> sections)
        {
            var o = new List<byte>();
            o.AddRange(Encoding.ASCII.GetBytes("HNCS"));
            o.AddRange(BitConverter.GetBytes((ushort)2));
            var l = sections.ToList();
            o.AddRange(BitConverter.GetBytes((ushort)l.Count));
            o.AddRange(BitConverter.GetBytes((uint)n));
            foreach (var (id, p) in l)
            {
                o.AddRange(BitConverter.GetBytes(id));
                o.AddRange(BitConverter.GetBytes((uint)p.Length));
                o.AddRange(p);
            }
            return o.ToArray();
        }

        /// <summary>Section 7's payload: version, count, then (group, flags) per entry.</summary>
        static byte[] Tags(ushort version, params (uint g, byte f)[] entries)
        {
            var o = new List<byte>();
            o.AddRange(BitConverter.GetBytes(version));
            o.AddRange(BitConverter.GetBytes((uint)entries.Length));
            foreach (var (g, f) in entries) { o.AddRange(BitConverter.GetBytes(g)); o.Add(f); }
            return o.ToArray();
        }

        static float[] Px(ClothTornMesh m, int v) => new[] { m.Position(v, 0), m.Position(v, 1), m.Position(v, 2) };

        // ---------------- QM2: the distance ----------------

        static void QM2(TestRunner t)
        {
            // (1) a 20 x 20 grid 0.05 apart: a slit along x = 0.5 from y = 0.3 to 0.7 (the vertices between split, the right side takes the copies) and a square hole
            // [0.1, 0.3]^2 (its triangles removed); every vertex of a kept triangle at the analytic distance, the others far.
            const int W = 20;
            int Vg(int i, int j) => j * (W + 1) + i;
            var src = Plane(W, W, 0.05);
            var d = new ClothDrape(src.VertexCount);
            var wk = new ClothTornMesh(src);
            var b1 = new Ob(wk, ClothTearOp.KindBrush);
            for (int j = 7; j <= 13; j++) b1.Split(Vg(10, j), c => c[0] > 0.5);
            Add(t, d, wk, b1, 11, 0, 0, "QM2: the slit");
            var b2 = new Ob(wk, ClothTearOp.KindHole);
            foreach (int id in b2.Live()) { var c = b2.Centroid(id); if (c[0] > 0.1 && c[0] < 0.3 && c[1] > 0.1 && c[1] < 0.3) b2.Remove(id); }
            Add(t, d, wk, b2, 12, 0, 0, "QM2: the hole");
            var pw = ClothLookDerive.WeldByPosition(src);
            var weld = ClothLookDerive.WeldOf(pw, d.Tear, wk, pw.Length == 0 ? 0 : pw.Max() + 1);
            var edges = ClothLookDerive.TearEdges(src, wk, weld, null, false);
            var dist = ClothLookDerive.Distances(wk, edges, 2f, out int reached);
            var s0 = Px(wk, Vg(10, 6));
            var s1 = Px(wk, Vg(10, 14));
            var lo = Px(wk, Vg(2, 2));
            var hi = Px(wk, Vg(6, 6));
            var kept = new bool[wk.VertexCount];
            foreach (var ix in wk.ToArrays().SubMeshes) foreach (int v in ix) kept[v] = true;
            int bad = 0, near = 0, far = 0;
            double worst = 0;
            for (int v = 0; v < wk.VertexCount; v++)
            {
                double x = wk.Position(v, 0), y = wk.Position(v, 1), z = wk.Position(v, 2);
                double exp;
                if (!kept[v]) exp = ClothLookDerive.Far;
                else
                {
                    double es = ClothLookDerive.SegmentDistance(x, y, z, s0[0], s0[1], s0[2], s1[0], s1[1], s1[2]);
                    double dx = Math.Max(Math.Max(lo[0] - x, 0), x - hi[0]), dy = Math.Max(Math.Max(lo[1] - y, 0), y - hi[1]);
                    exp = Math.Min(es, Math.Sqrt(dx * dx + dy * dy));
                }
                double err = Math.Abs(dist[v] - exp);
                worst = Math.Max(worst, err);
                if (err > 1e-6) bad++;
                if (dist[v] < 0.05) near++;
                if (dist[v] == ClothLookDerive.Far) far++;
            }
            t.Info("QM2 grid: present: " + wk.VertexCount + " vertices (" + wk.AddedVertices + " added), " + edges.Count + " tear edges (" + edges.Boundary + " boundary, " + edges.Hems +
                   " hems), " + reached + " reached, " + near + " with d < 0.05, " + far + " far; worst error " + F(worst));
            t.Equal(0, bad, "QM2 grid: every vertex at the analytic distance to the slit and the hole within 1e-6 (the hems not counted), the hole's inner vertices far");
            t.Check(edges.Count == 2 * 8 + 16 && near >= 20 && far == 9, "QM2 grid: present: 32 tear edges (the slit's two lips of 8, the hole's 16), " + near + " vertices nearer than 0.05, the hole's 9 inner vertices far");
            var dist2 = ClothLookDerive.Distances(wk, edges, 2f, out _);
            t.Check(BitsAll(dist, dist2), "QM2 grid: the same arrays give the same bits");
            var stream = ClothLookDerive.LookStream(wk, dist);
            bool sx = true;
            for (int v = 0; v < wk.VertexCount; v++)
                sx &= BitsOf(stream[4 * v]) == BitsOf(wk.Position(v, 0)) && BitsOf(stream[4 * v + 1]) == BitsOf(wk.Position(v, 1)) && BitsOf(stream[4 * v + 2]) == BitsOf(wk.Position(v, 2)) &&
                      BitsOf(stream[4 * v + 3]) == BitsOf(dist[v]);
            t.Check(sx && stream.Length == 4 * wk.VertexCount, "QM2 grid: the look stream is (the torn arrays' position bit for bit, d) per vertex");
            var all = ClothLookDerive.Derive(src, wk, weld, null, false, 2f, out var e2, out int r2);
            t.Check(BitsAll(all, stream) && r2 == reached && e2.Count == edges.Count, "QM2 grid: Derive gives the same stream");
            var farOnly = ClothLookDerive.LookStream(wk, null);
            t.Check(Enumerable.Range(0, wk.VertexCount).All(v => farOnly[4 * v + 3] == ClothLookDerive.Far), "QM2: without distances every w is far (" + F(ClothLookDerive.Far) + ")");

            // (2) a two-layer shell: a lower layer at z 0 and an upper one at z 0.004 joined at the rim x = 0 (they share that column), 50 x 25 cells 0.02 apart; a slit on
            // the upper layer at x = 0.9. At «Bold»'s reach (DMax 0.55 since the trial fix F3's band 0, was 0.565; graph reach 0.825) the lower layer, 0.004 under the slit but 1.8 away through the rim, stays far.
            const int W2 = 50, H2 = 25;
            const double S2 = 0.02;
            int nb = (W2 + 1) * (H2 + 1);
            int Vb(int i, int j) => j * (W2 + 1) + i;
            int Vt(int i, int j) => i == 0 ? Vb(0, j) : nb + j * W2 + (i - 1);
            int n2 = nb + W2 * (H2 + 1);
            var shell = new ClothMeshArrays { VertexCount = n2, Positions = new float[3 * n2] };
            for (int j = 0; j <= H2; j++)
                for (int i = 0; i <= W2; i++)
                {
                    shell.Positions[3 * Vb(i, j)] = (float)(i * S2);
                    shell.Positions[3 * Vb(i, j) + 1] = (float)(j * S2);
                    if (i == 0) continue;
                    shell.Positions[3 * Vt(i, j)] = (float)(i * S2);
                    shell.Positions[3 * Vt(i, j) + 1] = (float)(j * S2);
                    shell.Positions[3 * Vt(i, j) + 2] = 0.004f;
                }
            var six = new List<int>();
            foreach (var V in new Func<int, int, int>[] { Vb, Vt })
                for (int j = 0; j < H2; j++)
                    for (int i = 0; i < W2; i++)
                        six.AddRange(new[] { V(i, j), V(i + 1, j), V(i + 1, j + 1), V(i, j), V(i + 1, j + 1), V(i, j + 1) });
            shell.SubMeshes.Add(six.ToArray());
            var sd = new ClothDrape(n2);
            var sw = new ClothTornMesh(shell);
            var sb = new Ob(sw, ClothTearOp.KindBrush);
            for (int j = 5; j <= 20; j++) sb.Split(Vt(45, j), c => c[0] > 0.9 && c[2] > 0.002);
            Add(t, sd, sw, sb, 13, 0, 0, "QM2: the shell's slit");
            var spw = ClothLookDerive.WeldByPosition(shell);
            var sweld = ClothLookDerive.WeldOf(spw, sd.Tear, sw, spw.Length == 0 ? 0 : spw.Max() + 1);
            var se = ClothLookDerive.TearEdges(shell, sw, sweld, null, false);
            float bold = ClothValues.Look(null, "clothes:top", "o_shell").DMax;
            var sdist = ClothLookDerive.Distances(sw, se, bold, out _);
            int lowerFar = 0, lower = 0, topNear = 0;
            for (int j = 0; j <= H2; j++)
                for (int i = 1; i <= W2; i++)
                {
                    lower++;
                    if (sdist[Vb(i, j)] == ClothLookDerive.Far) lowerFar++;
                    if (sdist[Vt(i, j)] < 0.05f) topNear++;
                }
            for (int v = n2; v < sw.VertexCount; v++) if (sdist[v] < 0.05f) topNear++;
            var wide = ClothLookDerive.Distances(sw, se, 3f, out _);
            float under = wide[Vb(45, 12)];
            t.Info("QM2 shell: present: DMax " + F(bold) + ", " + se.Count + " tear edges, upper-layer vertices with d < 0.05: " + topNear + "; lower layer far: " + lowerFar + " of " + lower +
                   "; with a reach of 4.5 the vertex under the slit reads " + F(under));
            t.Check(bold == 0.55f && 1.5 * bold < 0.9, "QM2 shell: «Bold»'s DMax is R + 0.05 = 0.55 (graph reach 0.825 < the slit's 0.9 from the rim)");
            t.Check(topNear >= 20, "QM2 shell: present: upper-layer vertices with d < 0.05 >= 20 (" + topNear + ")");
            t.Equal(lower, lowerFar, "QM2 shell: every lower-layer vertex beyond the rim's reach stays far (" + F(ClothLookDerive.Far) + ")");
            t.Check(under < 0.005f && under > 0.003f, "QM2 shell: positive control: reached through the rim (a reach of 4.5), the vertex 0.004 under the slit reads 0.004 (" + F(under) + ")");
        }

        // ---------------- QM3: the tear edges ----------------

        /// <summary>QM3's mesh: a 12 x 8 grid 0.1 apart whose cells from column 6 on draw column 6 through duplicate render vertices (a UV seam, welded by position); a
        /// button (two triangles, 4 vertices) apart, in submesh 1.</summary>
        static ClothMeshArrays Qm3Mesh(out Func<int, int, int> vg, out int seam0, out int button0)
        {
            const int W = 12, H = 8;
            int ng = (W + 1) * (H + 1);
            int n = ng + (H + 1) + 4;
            var m = new ClothMeshArrays { VertexCount = n, Positions = new float[3 * n] };
            int Vg(int i, int j) => j * (W + 1) + i;
            vg = Vg;
            seam0 = ng;
            button0 = ng + H + 1;
            for (int j = 0; j <= H; j++)
                for (int i = 0; i <= W; i++)
                {
                    m.Positions[3 * Vg(i, j)] = (float)(i * 0.1);
                    m.Positions[3 * Vg(i, j) + 1] = (float)(j * 0.1);
                }
            for (int j = 0; j <= H; j++) { m.Positions[3 * (ng + j)] = (float)(6 * 0.1); m.Positions[3 * (ng + j) + 1] = (float)(j * 0.1); }
            var bp = new[] { 0.2f, 0.2f, 0.3f, 0.2f, 0.3f, 0.3f, 0.2f, 0.3f };
            for (int k = 0; k < 4; k++) { m.Positions[3 * (button0 + k)] = bp[2 * k]; m.Positions[3 * (button0 + k) + 1] = bp[2 * k + 1]; m.Positions[3 * (button0 + k) + 2] = 0.5f; }
            int s0 = seam0;
            int C(int i, int j, bool right) => i == 6 && right ? s0 + j : Vg(i, j);
            var ix = new List<int>();
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    bool r = i >= 6;
                    int a = C(i, j, r), b = C(i + 1, j, r), c = C(i, j + 1, r), d = C(i + 1, j + 1, r);
                    ix.AddRange(new[] { a, b, d, a, d, c });
                }
            m.SubMeshes.Add(ix.ToArray());
            int b0 = button0;
            m.SubMeshes.Add(new[] { b0, b0 + 1, b0 + 2, b0, b0 + 2, b0 + 3 });
            return m;
        }

        static void QM3(TestRunner t)
        {
            var src = Qm3Mesh(out var Vg, out int seam0, out int button0);
            int T = src.TriangleCount;
            // the definition's removed triangles: the cells x 0.9-1.1, y 0.5-0.7 (an inner flap)
            var removed = new bool[T];
            for (int j = 5; j <= 6; j++) for (int i = 9; i <= 10; i++) { removed[2 * (j * 12 + i)] = true; removed[2 * (j * 12 + i) + 1] = true; }
            var d = new ClothDrape(src.VertexCount);
            var wk = new ClothTornMesh(src);
            var slit = new Ob(wk, ClothTearOp.KindBrush);
            var lip = new[] { 3, 4, 5 }.Select(j => slit.Split(Vg(3, j), c => c[0] > 0.3)).ToArray();
            Add(t, d, wk, slit, 21, 0, 0, "QM3: the slit");
            var hole = new Ob(wk, ClothTearOp.KindHole);
            foreach (int id in hole.Live()) { var c = hole.Centroid(id); if (c[2] == 0 && c[0] > 0.7 && c[0] < 0.9 && c[1] > 0.1 && c[1] < 0.3) hole.Remove(id); }
            Add(t, d, wk, hole, 22, 0, 0, "QM3: the hole");
            var str = new Ob(wk, ClothTearOp.KindStretch);
            int sv = str.Split(Vg(5, 6), c => c[0] > 0.5);
            Add(t, d, wk, str, 23, 0, 0, "QM3: the stretch split");
            var piece = new Ob(wk, ClothTearOp.KindRemove);
            foreach (int id in piece.Live()) { var c = piece.Centroid(id); if (c[2] == 0 && c[0] < 0.2 && c[1] > 0.7) piece.Remove(id); }
            Add(t, d, wk, piece, 24, 0, 0, "QM3: the removed piece");

            var pw = ClothLookDerive.WeldByPosition(src);
            var weld = ClothLookDerive.WeldOf(pw, d.Tear, wk, pw.Length == 0 ? 0 : pw.Max() + 1);
            int P(int i, int j) => weld[Vg(i, j)];
            long K(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            var expSlit = new[] { K(P(3, 2), P(3, 3)), K(P(3, 3), P(3, 4)), K(P(3, 4), P(3, 5)), K(P(3, 5), P(3, 6)),
                                  K(P(3, 2), weld[lip[0]]), K(weld[lip[0]], weld[lip[1]]), K(weld[lip[1]], weld[lip[2]]), K(weld[lip[2]], P(3, 6)) };
            var expHole = new[] { K(P(7, 1), P(8, 1)), K(P(8, 1), P(9, 1)), K(P(7, 3), P(8, 3)), K(P(8, 3), P(9, 3)), K(P(7, 1), P(7, 2)), K(P(7, 2), P(7, 3)), K(P(9, 1), P(9, 2)), K(P(9, 2), P(9, 3)) };
            var expStretch = new[] { K(P(5, 5), P(5, 6)), K(P(5, 6), P(5, 7)), K(weld[sv], P(5, 5)), K(weld[sv], P(5, 7)) };
            var expPiece = new[] { K(P(0, 7), P(1, 7)), K(P(1, 7), P(2, 7)), K(P(2, 7), P(2, 8)) };
            var expected = expSlit.Concat(expHole).Concat(expStretch).Concat(expPiece).Distinct().OrderBy(x => x).ToList();
            var e = ClothLookDerive.TearEdges(src, wk, weld, removed, false);
            var got = Enumerable.Range(0, e.Count).Select(k => K(e.A[k], e.B[k])).ToList();
            bool sorted = Enumerable.Range(1, Math.Max(0, got.Count - 1)).All(k => got[k] > got[k - 1]) && Enumerable.Range(0, e.Count).All(k => e.A[k] < e.B[k]);
            t.Info("QM3: present: classes slit " + expSlit.Length + ", hole " + expHole.Length + ", stretch split " + expStretch.Length + ", removed piece " + expPiece.Length +
                   "; the mesh's boundary " + e.Boundary + " edges, hems " + e.Hems + " (outer 37, the flap's rim 8, the button 4), islands " + e.Islands + " (largest " + e.LargestIsland + ")");
            t.Check(got.SequenceEqual(expected) && sorted, "QM3: exactly the expected tear edges, ascending (" + got.Count + " of " + expected.Count + ")");
            t.Check(expSlit.Length >= 1 && expHole.Length >= 1 && expStretch.Length >= 1 && expPiece.Length >= 1, "QM3: present: each class >= 1 edge");
            t.Check(e.Hems == 49 && e.HemsFrayed == 0, "QM3: the hems (37 outer, 8 the removed flap's rim, 4 the button's) are not tear edges; the UV seam is no edge at all");
            // «Fray the hems»: the main island's hems join (37 outer + 8 rim), the button's never
            var ef = ClothLookDerive.TearEdges(src, wk, weld, removed, true);
            var gotF = Enumerable.Range(0, ef.Count).Select(k => K(ef.A[k], ef.B[k])).ToList();
            var bw = Enumerable.Range(button0, 4).Select(v => weld[v]).ToList();
            bool noButton = gotF.All(k => !bw.Contains((int)(k >> 32)) && !bw.Contains((int)(k & 0xffffffff)));
            t.Check(ef.HemsFrayed == 45 && gotF.Count == expected.Count + 45 && expected.All(gotF.Contains) && noButton,
                "QM3: «Fray the hems» adds the main island's 45 hems and never the button's (" + ef.HemsFrayed + ", " + gotF.Count + ")");
            // the removed flap given back: its rim is no hem any more
            var e0 = ClothLookDerive.TearEdges(src, wk, weld, null, false);
            t.Check(e0.Hems == 41 && e0.Count == expected.Count, "QM3: without the removed flap: 41 hems, the same tear edges");
        }

        // ---------------- QM4: RemoveOps ----------------

        static ClothDrape Qm4Log(TestRunner t, ClothMeshArrays src, bool withB, out ClothTornMesh wk, out List<string> names)
        {
            const int W = 8;
            int Vg(int i, int j) => j * (W + 1) + i;
            var d = new ClothDrape(src.VertexCount);
            var w = new ClothTornMesh(src);
            names = new List<string>();
            // A: a slit along x = 0.2 (group 0)
            var a = new Ob(w, ClothTearOp.KindBrush);
            foreach (int j in new[] { 2, 3, 4 }) a.Split(Vg(2, j), c => c[0] > 0.2);
            Add(t, d, w, a, 101, 0, 0, "QM4: A"); names.Add("A");
            int bCopy = -1, bRepointed = -1;
            if (withB)
            {
                // B: a slit along x = 0.6 and a cut through cell (7, 1) (group 7, from a damage set, ragged)
                var b = new Ob(w, ClothTearOp.KindBrush);
                foreach (int j in new[] { 2, 3, 4 }) { int x = b.Split(Vg(6, j), c => c[0] > 0.6); if (j == 3) bCopy = x; }
                b.CutTriangle(2 * (1 * W + 7));
                bRepointed = b.Op.Triangles.First(c => c.Action == ClothTriangleChange.Repoint).Triangle;
                Add(t, d, w, b, 102, 7, ClothTearOp.FlagDamage | ClothTearOp.FlagRagged, "QM4: B"); names.Add("B");
                // C: the copy B made at (0.6, 0.3) split again (depends on B by its parent)
                var c3 = new Ob(w, ClothTearOp.KindStretch);
                c3.Split(bCopy, c => c[1] > 0.3);
                Add(t, d, w, c3, 103, 0, ClothTearOp.FlagRunning, "QM4: C"); names.Add("C");
            }
            // D: a slit along x = 0.4 at the top (group 8)
            var dd = new Ob(w, ClothTearOp.KindBrush);
            foreach (int j in new[] { 6, 7 }) dd.Split(Vg(4, j), c => c[0] > 0.4);
            Add(t, d, w, dd, 104, 8, ClothTearOp.FlagDamage, "QM4: D"); names.Add("D");
            // H: a cut through cell (1, 7) (it appends a triangle)
            var h = new Ob(w, ClothTearOp.KindCut);
            int appended = h.CutTriangle(2 * (7 * W + 1));
            Add(t, d, w, h, 105, 0, 0, "QM4: H"); names.Add("H");
            // I: H's appended triangle re-pointed (its corners turned): depends on H only
            var ii = new Ob(w, ClothTearOp.KindCut);
            var cc = ii.Corners(appended);
            ii.Repoint(appended, new[] { cc[1], cc[2], cc[0] });
            Add(t, d, w, ii, 106, 0, 0, "QM4: I"); names.Add("I");
            if (withB)
            {
                // E: a triangle B re-pointed, removed (depends on B by the triangle)
                var e = new Ob(w, ClothTearOp.KindHole);
                e.Remove(bRepointed);
                Add(t, d, w, e, 107, 0, 0, "QM4: E"); names.Add("E");
            }
            wk = w;
            return d;
        }

        static byte[] LogBytes(ClothTearLog log, int n) =>
            ClothBlobs.WriteDrape(new ClothDrape(n) { Tear = log, TearOffsets = new float[3 * log.AddedVertices] });

        static void QM4(TestRunner t)
        {
            var src = Plane(8, 8, 0.1);
            int n = src.VertexCount;
            var d = Qm4Log(t, src, true, out var wk, out var names);
            // offsets committed (the added vertices moved off their parents), so section 6 carries values
            var torn = ClothTearLog.TornOffsets(d);
            for (int i = 0; i < torn.Length; i++) torn[i] += i >= 3 * n ? 0.001f * (i % 17) - 0.008f : 0.0005f * (i % 5);
            ClothEdits.SetTornOffsets(d, torn);
            var before = d.Clone();
            var gone = d.Tear.Closure(new[] { 1 }, out int dep);
            string goneText = string.Join(",", Enumerable.Range(0, gone.Length).Where(i => gone[i]).Select(i => names[i]));
            t.Info("QM4: present: the log " + string.Join(", ", names) + " (" + d.Tear.Operations.Count + " ops, " + d.AddedVertices + " added vertices, " + d.Tear.Operations.Sum(o => o.Triangles.Count(c => c.Action == ClothTriangleChange.Append)) +
                   " appended triangles); taking B out takes " + goneText + " (" + dep + " dependents)");
            t.Check(goneText == "B,C,E" && dep == 2, "QM4: B's closure is B with C (its new vertex's parent is B's) and E (it removes a triangle B re-pointed); A, D, H, I stay");
            int left = ClothEdits.MendOps(d, new[] { 1 }, src, out var wm, out var removed, out int dependents, out string why);
            t.Check(left == 4 && removed.SequenceEqual(new[] { 1, 2, 6 }) && dependents == 2, "QM4: MendOps: 4 left, B, C, E removed, 2 dependents (" + why + ")");
            // a fresh log of the kept operations, made the same way on the source
            var fresh = Qm4Log(t, src, false, out var wf, out var fnames);
            t.Check(string.Join(",", fnames) == "A,D,H,I", "QM4: the fresh log holds A, D, H, I");
            t.Check(Same(LogBytes(d.Tear, n), LogBytes(fresh.Tear, n)), "QM4: the kept operations renumbered equal a fresh log of them on the source (sections 5 and 7: resolved results, seeds, groups, flags; the digest)");
            t.Check(d.Tear.Digest.SequenceEqual(fresh.Tear.Digest) && SameArrays(wm.ToArrays(), wf.ToArrays()), "QM4: the mended working mesh's arrays and digest bit-equal the fresh replay's");
            var rep = ClothTearLog.ReplayOf(d, src, out string code, out _);
            t.Check(rep != null && code == null && SameArrays(rep.ToArrays(), wm.ToArrays()), "QM4: the mended drape replays to the working mesh");
            // section 6: the staying added vertices keep their values bit for bit
            var expOff = new List<float>();
            int k0 = 0;
            for (int i = 0; i < before.Tear.Operations.Count; i++)
            {
                int cnt = before.Tear.Operations[i].Vertices.Count;
                if (!removed.Contains(i)) for (int k = 3 * k0; k < 3 * (k0 + cnt); k++) expOff.Add(before.TearOffsets[k]);
                k0 += cnt;
            }
            t.Check(BitsAll(expOff.ToArray(), d.TearOffsets) && BitsAll(before.Offsets, d.Offsets), "QM4: section 6 keeps the staying vertices' values bit for bit (" + d.TearOffsets.Length / 3 + " vertices), section 1 unchanged");
            t.Check(d.Tear.Operations[1].Group == 8 && d.Tear.Operations[1].Flags == ClothTearOp.FlagDamage && d.Tear.Operations[0].Seed == 101 && d.Tear.Operations[3].Seed == 106,
                "QM4: the kept operations keep their seeds, groups and flags");
            // the closure from an earlier operation: H takes I with it
            var g2 = before.Tear.Closure(new[] { 4 }, out int dep2);
            t.Check(Enumerable.Range(0, g2.Length).Where(i => g2[i]).SequenceEqual(new[] { 4, 5 }) && dep2 == 1, "QM4: H's closure is H and I (I re-points the triangle H appended)");
            // all removed: untorn
            var all = before.Clone();
            int l0 = ClothEdits.MendOps(all, Enumerable.Range(0, all.Tear.Operations.Count), src, out var w0, out var r0, out _, out _);
            t.Check(l0 == 0 && !all.HasTear && all.TearOffsets == null && w0.AddedVertices == 0 && r0.Length == 7 && all.OffsetsOnly, "QM4: every operation removed: untorn (no log, no section 6, offsets only)");
            var none = before.Clone();
            t.Check(ClothEdits.MendOps(none, new int[0], src, out _, out var rn, out _, out _) == 7 && rn.Length == 0 && Same(ClothBlobs.WriteDrape(none), ClothBlobs.WriteDrape(before)),
                "QM4: nothing asked: nothing changes");
            // the source of another mesh: refused, nothing changes
            var other = before.Clone();
            t.Check(ClothEdits.MendOps(other, new[] { 1 }, Plane(7, 8, 0.1), out _, out _, out _, out string why2) < 0 && why2.StartsWith(ClothFindings.TearMismatch, StringComparison.Ordinal) &&
                    Same(ClothBlobs.WriteDrape(other), ClothBlobs.WriteDrape(before)), "QM4: another mesh: cloth.tearMismatch, nothing changes (" + why2 + ")");
            bool threw = false;
            try { before.Tear.Closure(new[] { 99 }, out _); } catch (ArgumentOutOfRangeException) { threw = true; }
            t.Check(threw, "QM4: an operation outside the log throws");
        }

        // ---------------- QM6: section 7 never changes the replay ----------------

        static void QM6(TestRunner t)
        {
            var plain = DocTests_Tear73.TornDrape();
            var tagged = plain.Clone();
            var tags = new (uint g, byte f)[] { (1, ClothTearOp.FlagDamage), (1, ClothTearOp.FlagDamage | ClothTearOp.FlagRagged), (2, ClothTearOp.FlagFlaps), (0, 0), (3, ClothTearOp.FlagPiece) };
            for (int i = 0; i < tags.Length; i++) { tagged.Tear.Operations[i].Group = tags[i].g; tagged.Tear.Operations[i].Flags = tags[i].f; }
            var pb = ClothBlobs.WriteDrape(plain);
            var tb = ClothBlobs.WriteDrape(tagged);
            var ps = Sections(pb);
            var ts = Sections(tb);
            t.Equal("1,2,3,4,5,6,9", string.Join(",", ps.Select(s => s.id)), "QM6: the plain drape: sections 1-6 and 9, no 7");
            t.Equal("1,2,3,4,5,6,7,9", string.Join(",", ts.Select(s => s.id)), "QM6: the tagged drape: section 7 between 6 and the unknown 9");
            t.Check(ps.Where(s => s.id != 7).Zip(ts.Where(s => s.id != 7), (a, b) => a.id == b.id && Same(a.payload, b.payload)).All(x => x), "QM6: every other section byte-equal with and without section 7");
            var back = ClothBlobs.ReadDrape(tb);
            var src = DocTests_Tear73.Grid();
            var m1 = ClothTearLog.ReplayOf(ClothBlobs.ReadDrape(pb), src, out string c1, out _);
            var m2 = ClothTearLog.ReplayOf(back, src, out string c2, out _);
            t.Check(m1 != null && m2 != null && c1 == null && c2 == null && SameArrays(m1.ToArrays(), m2.ToArrays()) && m1.ComputeDigest().SequenceEqual(m2.ComputeDigest()),
                "QM6: present: " + plain.Tear.Operations.Count + " ops; the torn mesh is the same bits with and without section 7");
            t.Check(Enumerable.Range(0, 5).All(i => back.Tear.Operations[i].Group == tags[i].g && back.Tear.Operations[i].Flags == tags[i].f) && Same(tb, ClothBlobs.WriteDrape(back)),
                "QM6: the groups and flags read back and write the same bytes");
            t.Check(BitsAll(ClothTearLog.TornOffsets(back), ClothTearLog.TornOffsets(plain)), "QM6: the offsets over the torn mesh the same");
            var s7 = ts.First(s => s.id == 7).payload;
            t.Check(s7.Length == 6 + 5 * 5 && InfraFixtures.U16(s7, 0) == 1 && InfraFixtures.U32(s7, 2) == 5 && InfraFixtures.U32(s7, 6) == 1 && s7[10] == ClothTearOp.FlagDamage &&
                    InfraFixtures.U32(s7, 6 + 4 * 5) == 3 && s7[6 + 4 * 5 + 4] == ClothTearOp.FlagPiece, "QM6: section 7's layout: u16 version 1, u32 count, then u32 group and u8 flags per operation");
        }

        // ---------------- QS1: files without the new state keep their bytes ----------------

        public static readonly DateTime Clock73f = new DateTime(2026, 11, 12, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>The nine files the 73f player wrote for this phase's seam 1 (package T0), as the developer keeps them in Cache/fixtures73a (gitignored, not exported).</summary>
        public static readonly string[] Names73f =
        {
            "t73a_t0_f0_control.hs2nscene", "t73a_t0_f1_quick.hs2nscene", "t73a_t0_f1p_quick_make.hs2nscene", "t73a_t0_f2_quick_grab.hs2nscene", "t73a_t0_f3a_cut_line.hs2nscene",
            "t73a_t0_f3b_cut_line_hole.hs2nscene", "t73a_t0_f3c_cut_line_hole_tear.hs2nscene", "t73a_t0_f4_stretch.hs2nscene", "t73a_t0_fx_nocloth.hs2nscene",
        };

        /// <summary>The folder of the developer's copy of the 73f player's files: Cache/fixtures73a under the project (beside Tests/SaveFormat); null without a fixtures folder.</summary>
        public static string Files73f(string fixturesRoot) =>
            string.IsNullOrEmpty(fixturesRoot) ? null : Path.GetFullPath(Path.Combine(fixturesRoot, "..", "..", "Cache", "fixtures73a"));

        /// <summary>The paths of <paramref name="names"/> in Cache/fixtures73a that exist; each absent one prints the line "WARN development input absent: Cache/fixtures73a/&lt;file&gt;"
        /// (the row counts these WARNs; they are not passes).</summary>
        static List<string> Present73f(TestRunner t, string what, params string[] names)
        {
            string dir = Files73f(t.FixturesDir);
            var l = new List<string>();
            foreach (var name in names)
            {
                string p = dir == null ? null : Path.Combine(dir, name);
                if (p != null && File.Exists(p)) l.Add(p);
                else t.Info("WARN development input absent: Cache/fixtures73a/" + name + " (" + what + ")");
            }
            return l;
        }

        static void QS1(TestRunner t)
        {
            // the committed tear fixture of 7.3: read and written again byte for byte; its log has no section 7 and every operation is its own group
            string tf = DocTests_Tear73.FixturePath(t.FixturesDir);
            if (!File.Exists(tf)) t.Check(false, "QS1: fixture " + tf + " present");
            else
            {
                var file = File.ReadAllBytes(tf);
                var l = SceneContainer.Load(file, InfraFixtures.LOpts());
                t.Check(l.Ok && l.Findings.Count == 0 && Same(file, l.Value.ToBytes(DocTests_Cloth.FixtureOptions())), "QS1: " + DocTests_Tear73.FixtureFile + " loads with no finding and is written again byte for byte");
                foreach (var en in ContainerReader.Read(file).Entries.Where(x => x.Name.StartsWith("res/", StringComparison.Ordinal) && ClothBlobs.IsDrape(x.Data)))
                {
                    var dd = ClothBlobs.ReadDrape(en.Data);
                    t.Check(dd.Tear != null && !dd.Tear.HasTags && dd.TagsKept == null && dd.Tear.GroupCount == dd.Tear.Operations.Count && dd.Tear.LastGroup().SequenceEqual(new[] { dd.Tear.Operations.Count - 1 }) &&
                            Same(en.Data, ClothBlobs.WriteDrape(dd)), "QS1: the 7.3 fixture's torn drape: no section 7, every operation its own group, the same bytes");
                }
            }
            // the 73f player's files (seam 1, package T0): each loads with no finding and is written again byte for byte, every blob too
            var present = Present73f(t, "QS1", Names73f);
            {
                var opts = new SaveOptions { Clock = () => Clock73f, Thumbnail = ThumbnailMode.Keep, Registry = new ExtRegistry(), AppVersion = "1.4.0" };
                int files = 0, drapes = 0, logs = 0, ops = 0, defs = 0;
                foreach (var path in present)
                {
                    files++;
                    string name = Path.GetFileName(path);
                    var file = File.ReadAllBytes(path);
                    var l = SceneContainer.Load(file, InfraFixtures.LOpts());
                    t.Check(l.Ok && l.Findings.Count == 0, "QS1 73f: " + name + " loads with no finding (" + l + ")");
                    if (!l.Ok) continue;
                    var again = l.Value.ToBytes(opts);
                    t.Check(Same(file, again), "QS1 73f: " + name + " written again byte for byte (the whole file)\n    " + DocIo.FirstDiff(file, again));
                    var sj = Text(ContainerReader.Read(file).Get("scene.json").Data);
                    t.Check(!sj.Contains("\"looks\"") && !sj.Contains("\"tearRuns\"") && !sj.Contains("\"damage\""), "QS1 73f: " + name + " holds no look and no new value");
                    foreach (var en in ContainerReader.Read(file).Entries.Where(x => x.Name.StartsWith("res/", StringComparison.Ordinal)))
                    {
                        if (ClothBlobs.IsDrape(en.Data))
                        {
                            drapes++;
                            var dd = ClothBlobs.ReadDrape(en.Data);
                            bool ok = Same(en.Data, ClothBlobs.WriteDrape(dd)) && dd.TagsKept == null && !Sections(en.Data).Any(s => s.id == 7);
                            if (dd.Tear != null)
                            {
                                logs++;
                                ops += dd.Tear.Operations.Count;
                                ok &= !dd.Tear.HasTags && dd.Tear.GroupCount == dd.Tear.Operations.Count && dd.Tear.LastGroup().SequenceEqual(new[] { dd.Tear.Operations.Count - 1 });
                            }
                            t.Check(ok, "QS1 73f: " + name + "'s drape " + en.Name.Substring(4, 8) + ": no section 7, every operation its own group, written to the same bytes");
                        }
                        else if (ClothBlobs.IsDefinition(en.Data))
                        {
                            defs++;
                            var df = ClothBlobs.ReadDefinition(en.Data);
                            t.Check(df.WeakSpots == null && Same(en.Data, ClothBlobs.WriteDefinition(df)), "QS1 73f: " + name + "'s definition: no weak spots, the same bytes");
                        }
                    }
                }
                t.Info("QS1 73f: present: " + files + " of " + Names73f.Length + " files, " + drapes + " drapes (" + logs + " tear logs, " + ops + " operations), " + defs + " definitions");
                if (present.Count == Names73f.Length)
                    t.Check(files >= 9 && logs >= 7 && ops >= 15 && defs >= 1, "QS1 73f: present: the 9 files, their 7 tear logs and the definition");
            }
            // the new values at their defaults leave no member and no byte
            var block = DocTests_Drape72.Block();
            string j0 = block.ToJson();
            ClothEdits.SetValues(block.Parts[1], JObject.Parse("{\"tearRuns\": false, \"damage\": 0.5}"), out bool ch);
            t.Check(!ch && block.ToJson() == j0, "QS1: tearRuns false and damage 0.5 are the defaults: the entry keeps its text");
            var key = block.Parts[1].Key;
            t.Check(ClothLooks.SetValues(block, key, ClothValues.LookPreset(ClothValues.PresetBold), out bool ch2) == null && !ch2 && block.Looks.Count == 0 && block.ToJson() == j0,
                "QS1: the look values at «Bold» (the defaults) leave no entry and no byte");
            t.Check(ClothLooks.SetValues(block, key, JObject.Parse("{\"seed\": " + ClothValues.LookSeedOf(key.Part, key.Renderer) + ", \"look\": true, \"frayHems\": false}"), out bool ch3) == null && !ch3 &&
                    block.ToJson() == j0, "QS1: the renderer's own seed, look on and frayHems off are the defaults too");
            var e = ClothLooks.Ensure(block, key, out _);
            ClothLooks.AddHole(e, ClothSmallHole.Of(0.1f, 0.2f, 0.3f, 0.05f, 9, ClothSmallHole.FromShot), out _);
            t.Check(block.ToJson() != j0, "QS1: positive control: a hole is written");
            ClothLooks.ClearHoles(e);
            ClothLooks.Prune(block, e);
            t.Check(block.ToJson() == j0 && block.IsEmpty == DocTests_Drape72.Block().IsEmpty, "QS1: its hole removed, the emptied entry leaves: the block's bytes are as before");
            var pv = ClothValues.Part(null, null, null, "clothes:top");
            t.Check(!pv.TearRuns && pv.Damage == 0.5f, "QS1: the defaults as they act: tearRuns off, damage 0.5");
        }

        // ---------------- QS3: round trips ----------------

        static readonly ClothGarmentKey TopKey = new ClothGarmentKey("clothes:top", "o_top_look", "test.mod#205", 240, DocTests_Tear73.GridVertices);
        static readonly ClothGarmentKey SkirtKey = new ClothGarmentKey("clothes:bottom", "o_bot_look", "test.mod#206", 241, 120);

        /// <summary>A block with two look entries (every value on the top, holes of every source on both), unknown members in an entry and a hole, masks.</summary>
        public static CharaCloth LookBlock()
        {
            var b = new CharaCloth();
            ClothEdits.SetMasks(b, "coverage", "coverage", null, out _);
            ClothLooks.SetValues(b, SkirtKey, JObject.Parse("{\"frayWidth\": 0.2, \"frayHems\": true}"), out _);
            ClothLooks.SetValues(b, TopKey, JObject.Parse("{\"look\": false, \"frayWidth\": 0.03, \"threads\": 0.6, \"threadPitch\": 0.006, \"threadLength\": 0.6, \"ragged\": 0.02, \"raggedSize\": 0.06, " +
                                                          "\"edgeTint\": -0.4, \"edgeBand\": 0.004, \"frayHems\": true, \"seed\": 4242}"), out _);
            var top = b.FindLook(TopKey);
            ClothLooks.AddHole(top, ClothSmallHole.Of(0.1f, 0.25f, -0.0f, 0.05f, 3141592653L, ClothSmallHole.FromShot), out _);
            ClothLooks.AddHole(top, ClothSmallHole.Of(0.3f, 1e-7f, 0.02f, 0.012f, 2, ClothSmallHole.FromTool), out _);
            ClothLooks.AddHole(b.FindLook(SkirtKey), ClothSmallHole.Of(-0.5f, 2.5f, 0.125f, 0.035f, 77, ClothSmallHole.FromDamage), out _);
            top.Holes[1].Unknown = new JsonLeftovers();
            top.Holes[1].Unknown.Add("future", new JValue(1));
            b.FindLook(SkirtKey).Unknown = new JsonLeftovers();
            b.FindLook(SkirtKey).Unknown.Add("later", JObject.Parse("{\"a\": [1, 2]}"));
            return b;
        }

        static void QS3(TestRunner t)
        {
            var b = LookBlock();
            var f = new FindingList();
            var back = CharaCloth.Parse(b.ToJson(), f);
            t.Check(back.ToJson() == b.ToJson() && f.Count == 0, "QS3: a block with looks: write -> read -> write equal, no finding");
            var jo = b.ToJObject();
            t.Equal("masks,looks", string.Join(",", jo.Properties().Select(p => p.Name)), "QS3: looks after masks");
            var looks = (JArray)jo["looks"];
            t.Equal("clothes:bottom,clothes:top", string.Join(",", looks.Select(x => (string)x["part"])), "QS3: entries by part key then renderer");
            t.Equal("part,renderer,ref,category,vertices,values,holes,later", string.Join(",", ((JObject)looks[0]).Properties().Select(p => p.Name)), "QS3: an entry's members, the unknown one kept last");
            t.Equal("look,frayWidth,threads,threadPitch,threadLength,ragged,raggedSize,edgeTint,edgeBand,frayHems,seed", string.Join(",", ((JObject)looks[1]["values"]).Properties().Select(p => p.Name)),
                "QS3: the values in the table's order");
            t.Equal("at,r,seed,from,future", string.Join(",", ((JObject)looks[1]["holes"][1]).Properties().Select(p => p.Name)), "QS3: a hole's members, the unknown one kept");
            var h0 = back.FindLook(TopKey).Holes[0];
            t.Check(h0.Seed == 3141592653L && h0.From == "shot" && BitsOf(h0.At.Z) == 0 && h0.R == 0.05f && BitsOf(back.FindLook(TopKey).Holes[1].At.Y) == BitsOf(1e-7f),
                "QS3: a hole's floats bit for bit (-0 written as 0.0, as every float of the format), a seed above 2^31");
            var lv = ClothValues.Look(back.FindLook(TopKey).Values, TopKey.Part, TopKey.Renderer);
            t.Check(!lv.Look && lv.FrayWidth == 0.03f && lv.EdgeTint == -0.4f && lv.Seed == 4242 && lv.FrayHems, "QS3: the values act as read");
            // with strands and an unknown member of the block
            var withMore = CharaCloth.Parse(b.ToJson().TrimEnd('}') + ", \"strands\": {\"x\": 1}, \"zz\": 2}");
            t.Equal("masks,looks,strands,zz", string.Join(",", withMore.ToJObject().Properties().Select(p => p.Name)), "QS3: looks before strands, unknown members after");
            // an unknown 'from', a looks-only block
            var f2 = new FindingList();
            var odd = CharaCloth.Parse("{\"looks\": [{\"part\": \"clothes:top\", \"renderer\": \"r\", \"ref\": \"a.b#1\", \"category\": 240, \"vertices\": 3, \"holes\": [{\"at\": [0, 0, 0], \"r\": 0.1, \"seed\": 1, \"from\": \"laser\"}]}]}", f2);
            t.Check(!odd.IsEmpty && odd.Looks[0].Holes[0].From == "laser" && f2.Count == 1 && f2[0].Code == "json.unknownEnum" && odd.ToJson().Contains("\"laser\""),
                "QS3: an unknown source is kept (json.unknownEnum); a block holding only looks is not empty");
            foreach (var bad in new[]
            {
                "{\"looks\": [{\"part\": \"clothes:top\", \"renderer\": \"r\", \"ref\": \"a.b#1\", \"category\": 240, \"vertices\": 3, \"holes\": [{\"at\": [0, 0], \"r\": 0.1, \"seed\": 1, \"from\": \"tool\"}]}]}",
                "{\"looks\": [{\"part\": \"clothes:top\", \"renderer\": \"r\", \"ref\": \"a.b#1\", \"category\": 240, \"vertices\": 3, \"holes\": [{\"at\": [0, 0, 0], \"seed\": 1, \"from\": \"tool\"}]}]}",
                "{\"looks\": [{\"part\": \"clothes:top\", \"renderer\": \"r\", \"ref\": \"a.b#1\", \"category\": 240, \"holes\": []}]}",
                "{\"looks\": {}}",
                "{\"looks\": [{\"part\": \"clothes:top\", \"renderer\": \"r\", \"ref\": \"a.b#1\", \"category\": 240, \"vertices\": 3, \"values\": []}]}",
            })
            {
                bool failed = false;
                try { CharaCloth.Parse(bad); } catch (SaveFormatException) { failed = true; }
                t.Check(failed, "QS3: a look entry of a wrong shape fails the read: " + bad.Substring(0, Math.Min(60, bad.Length)) + "...");
            }

            // HNCS section 7 and HNCG section 6
            var d = DocTests_Tear73.TornDrape();
            d.Tear.Operations[2].Group = 5;
            d.Tear.Operations[3].Group = 5;
            d.Tear.Operations[3].Flags = 0x80 | ClothTearOp.FlagFlaps;
            var db = ClothBlobs.WriteDrape(d);
            var dback = ClothBlobs.ReadDrape(db);
            t.Check(Same(db, ClothBlobs.WriteDrape(dback)) && Same(db, ClothBlobs.WriteDrape(dback.Clone())) && dback.Tear.Operations[3].Flags == (0x80 | ClothTearOp.FlagFlaps),
                "QS3: a drape with section 7: write -> read -> write byte-stable (and from a Clone); a flag bit this version does not name is kept");
            var def = DocTests_Tear73.TornDefinition();
            ClothWeakSpots.Paint(def, new[] { 0, 5, 48 }, new[] { 0.5f, 1f, 0.25f }, true);
            def.Unknown.Add(new ClothSection { Id = 9, Payload = new byte[] { 1, 2 } });
            var fb = ClothBlobs.WriteDefinition(def);
            var fback = ClothBlobs.ReadDefinition(fb);
            var fsec = DefSections(fb);
            t.Check(Same(fb, ClothBlobs.WriteDefinition(fback)) && fback.WeakSpots.SequenceEqual(def.WeakSpots) && string.Join(",", fsec.Select(s => s.id)) == "4,5,6,9",
                "QS3: a definition with weak spots: sections 4, 5, 6 and the unknown 9, write -> read -> write byte-stable");
            var p6 = fsec.First(s => s.id == 6).payload;
            t.Check(p6.Length == 4 + DocTests_Tear73.GridVertices && InfraFixtures.U32(p6, 0) == DocTests_Tear73.GridVertices && p6[4] == 255 && p6[4 + 5] == 255 && p6[4 + 48] == 192 && p6[4 + 1] == 128,
                "QS3: section 6's layout: u32 n, then a byte per vertex (128 unpainted, raised by round(amount x 255), held at 255)");
            var other = def.Clone();
            other.WeakSpots = new byte[7];
            var ob = ClothBlobs.ReadDefinition(ClothBlobs.WriteDefinition(other));
            var fl = new FindingList();
            t.Check(ob.WeakSpots.Length == 7 && ob.WeakSpotsFor(DocTests_Tear73.GridVertices, fl, "def") == null && fl.Count == 1 && fl[0].Code == ClothFindings.DefMismatch,
                "QS3: weak spots of another vertex count are kept and not used (cloth.defMismatch)");
            foreach (var (what, payload) in new[] { ("4 bytes short", new byte[] { 3, 0, 0, 0, 1, 2 }), ("2 extra bytes", new byte[] { 1, 0, 0, 0, 9, 9, 9 }), ("no count", new byte[] { 1 }) })
            {
                var raw = new List<byte>(ClothBlobs.WriteDefinition(new ClothDefinition(TopKey)));
                raw[6] = 1;
                raw.AddRange(BitConverter.GetBytes((ushort)6));
                raw.AddRange(BitConverter.GetBytes((uint)payload.Length));
                raw.AddRange(payload);
                t.Check(!ClothBlobs.TryReadDefinition(raw.ToArray(), out _, out string err), "QS3: a weak spots section of " + what + " does not read (" + err + ")");
            }

            // a scene with looks, a tagged drape and a painted definition: save -> load -> save byte-identical; a looks-only block makes revision 6
            var sc = InfraFixtures.SmallScene(1, 0);
            var chara = (CharaNodeState)sc.Scene.Nodes.First(x => x.State is CharaNodeState).State;
            chara.Cloth = LookBlock();
            var e = ClothEdits.Use(chara.Cloth, DocTests_Tear73.TornKey, null, null, out _);
            ClothEdits.StoreDrape(e, d, sc.Res);
            ClothEdits.StoreDefinition(e, def, sc.Res);
            var file = sc.ToBytes(InfraFixtures.Opts());
            var l = SceneContainer.Load(file, InfraFixtures.LOpts());
            t.Check(l.Ok && l.Findings.Count == 0 && Same(file, l.Value.ToBytes(InfraFixtures.Opts())), "QS3: a scene holding looks, section 7 and HNCG section 6: save -> load -> save byte-identical");
            var only = InfraFixtures.SmallScene(1, 0);
            var none = InfraFixtures.SmallScene(1, 0);
            var oc = (CharaNodeState)only.Scene.Nodes.First(x => x.State is CharaNodeState).State;
            oc.Cloth = new CharaCloth();
            ClothLooks.AddHole(ClothLooks.Ensure(oc.Cloth, TopKey, out _), ClothSmallHole.Of(0, 0, 0, 0.05f, 1, ClothSmallHole.FromShot), out _);
            int rOnly = Revision(only.ToBytes(InfraFixtures.Opts())), rNone = Revision(none.ToBytes(InfraFixtures.Opts()));
            t.Check(rOnly == 6 && rNone < 6, "QS3: a block holding only looks makes the scene revision 6 (" + rOnly + "; without it " + rNone + ")");
        }

        static int Revision(byte[] file) => (int)JObject.Parse(Text(ContainerReader.Read(file).Get("manifest.json").Data))["formatVersion"];

        static List<(ushort id, byte[] payload)> DefSections(byte[] b)
        {
            var l = new List<(ushort, byte[])>();
            int count = InfraFixtures.U16(b, 6);
            int p = 8 + 4 + (int)InfraFixtures.U32(b, 8);
            for (int i = 0; i < count; i++)
            {
                ushort id = InfraFixtures.U16(b, p);
                int len = (int)InfraFixtures.U32(b, p + 2);
                l.Add((id, b.Skip(p + 6).Take(len).ToArray()));
                p += 6 + len;
            }
            return l;
        }

        // ---------------- QS5: section 7 shorter or longer than section 5 ----------------

        static void QS5(TestRunner t)
        {
            var d = DocTests_Tear73.TornDrape(false);
            int ops = d.Tear.Operations.Count;
            var plain = Sections(ClothBlobs.WriteDrape(d));
            byte[] With(byte[] s7) => Blob(d.Vertices, plain.Concat(new[] { ((ushort)7, s7) }).OrderBy(s => s.Item1));
            // shorter: the missing entries are their own groups
            var shorter = ClothBlobs.ReadDrape(With(Tags(1, (4, 8), (4, 8), (9, 1))));
            t.Check(shorter.Tear.Operations.Select(o => o.Group).SequenceEqual(new uint[] { 4, 4, 9, 0, 0 }) && shorter.Tear.GroupOf(3).SequenceEqual(new[] { 3 }) && shorter.Tear.GroupCount == 4,
                "QS5: section 7 of 3 entries for " + ops + " operations: the last two are their own groups");
            var sb = Sections(ClothBlobs.WriteDrape(shorter)).First(s => s.id == 7).payload;
            t.Check(InfraFixtures.U32(sb, 2) == ops, "QS5: written back with " + ops + " entries");
            // longer: the extra entries are dropped and not written back
            var longer = ClothBlobs.ReadDrape(With(Tags(1, (1, 0), (1, 0), (2, 0), (2, 0), (3, 0), (3, 0), (4, 0))));
            var lb = Sections(ClothBlobs.WriteDrape(longer)).First(s => s.id == 7).payload;
            t.Check(longer.Tear.Operations.Select(o => o.Group).SequenceEqual(new uint[] { 1, 1, 2, 2, 3 }) && InfraFixtures.U32(lb, 2) == ops && lb.Length == 6 + 5 * ops,
                "QS5: section 7 of 7 entries: the first 5 act, the 2 extra are dropped and not written back");
            // all zero: no section 7 is written back
            var zeros = ClothBlobs.ReadDrape(With(Tags(1, (0, 0), (0, 0))));
            t.Check(!zeros.Tear.HasTags && !Sections(ClothBlobs.WriteDrape(zeros)).Any(s => s.id == 7) && Same(ClothBlobs.WriteDrape(zeros), ClothBlobs.WriteDrape(d)),
                "QS5: a section 7 of no group and no flag: the drape writes the 73f-shaped bytes");
            // another version: kept and written back, every operation its own group
            var v2 = With(new byte[] { 2, 0, 9, 9, 9 });
            var kept = ClothBlobs.ReadDrape(v2);
            t.Check(kept.TagsKept != null && !kept.Tear.HasTags && kept.Tear.GroupCount == ops && Same(v2, ClothBlobs.WriteDrape(kept)), "QS5: a section 7 of version 2 is kept and written back; every operation its own group");
            var w = ClothTearLog.ReplayOf(kept, DocTests_Tear73.Grid(), out _, out _);
            var op = new ClothTearOp { Kind = ClothTearOp.KindHole, Seed = 5, Group = 2, Path = new[] { 0f, 0f, 0f } };
            op.Triangles.Add(ClothTriangleChange.RemoveOf(Enumerable.Range(0, w.TriangleTotal).First(w.IsAlive)));
            t.Check(ClothEdits.AppendTear(kept, op, w, out _) == ops && kept.TagsKept == null && Sections(ClothBlobs.WriteDrape(kept)).Count(s => s.id == 7) == 1,
                "QS5: an operation with a group appended: this version's section 7 replaces the kept one");
            // a section 7 without a log (a 73f «Mend all» keeps it as an unknown section): read, dropped, the drape offsets only again
            var bare = Blob(d.Vertices, new[] { ((ushort)1, plain.First(s => s.id == 1).payload), ((ushort)7, Tags(1, (3, 8))) });
            var bd = ClothBlobs.ReadDrape(bare);
            t.Check(!bd.HasTear && bd.OffsetsOnly && InfraFixtures.U16(ClothBlobs.WriteDrape(bd), 4) == 1, "QS5: section 7 without a log reads, its entries are extra and dropped: version 1 again");
            // beside a kept log of another version: kept as it is
            var p5 = plain.First(s => s.id == 5).payload.ToArray();
            p5[0] = 9;
            var newer = Blob(d.Vertices, new[] { ((ushort)1, plain.First(s => s.id == 1).payload), ((ushort)5, p5), ((ushort)6, plain.First(s => s.id == 6).payload), ((ushort)7, Tags(1, (3, 8))) });
            var nd = ClothBlobs.ReadDrape(newer);
            t.Check(nd.Tear == null && nd.TearKept.Count == 2 && nd.TagsKept != null && Same(newer, ClothBlobs.WriteDrape(nd)), "QS5: beside a section 5 of another version, section 7 is kept with it and written back");
            foreach (var (what, s7) in new[] { ("a count past its bytes", Tags(1, (1, 0)).Take(9).ToArray()), ("a byte after its entries", Tags(1, (1, 0)).Concat(new byte[] { 0 }).ToArray()), ("no version", new byte[] { 1 }) })
                t.Check(!ClothBlobs.TryReadDrape(With(s7), out _, out string err), "QS5: section 7 of " + what + " does not read (" + err + ")");

            // the 73f files: f3b's log (2 operations) and f3c's (3), one log growing in the 73f player; a 7.3a section 7 grafted on each
            var pair = Present73f(t, "QS5", "t73a_t0_f3b_cut_line_hole.hs2nscene", "t73a_t0_f3c_cut_line_hole_tear.hs2nscene");
            if (pair.Count < 2) return;
            var f3b = Drape73f(pair[0]);
            var f3c = Drape73f(pair[1]);
            if (f3b == null || f3c == null) { t.Check(false, "QS5 73f: f3b and f3c hold a drape"); return; }
            var cs = Sections(f3c);
            var bs = Sections(f3b);
            var onC = ClothBlobs.ReadDrape(Blob((int)InfraFixtures.U32(f3c, 8), cs.Concat(new[] { ((ushort)7, Tags(1, (6, 8), (6, 8))) }).OrderBy(s => s.Item1)));
            var onB = ClothBlobs.ReadDrape(Blob((int)InfraFixtures.U32(f3b, 8), bs.Concat(new[] { ((ushort)7, Tags(1, (6, 8), (6, 8), (7, 0))) }).OrderBy(s => s.Item1)));
            t.Info("QS5 73f: present: f3b " + onB.Tear.Operations.Count + " ops (kinds " + string.Join(",", onB.Tear.Operations.Select(o => o.Kind)) + "), f3c " + onC.Tear.Operations.Count + " ops");
            t.Check(onC.Tear.Operations.Select(o => o.Group).SequenceEqual(new uint[] { 6, 6, 0 }) && onC.Tear.LastGroup().SequenceEqual(new[] { 2 }) && onC.Tear.GroupOf(0).SequenceEqual(new[] { 0, 1 }),
                "QS5 73f: f3b's 2-entry section 7 on f3c's log (a 73f tear added after): the new operation is its own group, «Mend the last tear» takes it alone");
            t.Check(onB.Tear.Operations.Select(o => o.Group).SequenceEqual(new uint[] { 6, 6 }) && InfraFixtures.U32(Sections(ClothBlobs.WriteDrape(onB)).First(s => s.id == 7).payload, 2) == 2,
                "QS5 73f: f3c's 3-entry section 7 on f3b's log (a 73f mend after): the extra entry dropped, 2 written back");
            t.Check(Same(Sections(ClothBlobs.WriteDrape(onC)).First(s => s.id == 5).payload, cs.First(s => s.id == 5).payload), "QS5 73f: section 5 of f3c unchanged beside the grafted section 7");
        }

        static byte[] Drape73f(string path) =>
            ContainerReader.Read(File.ReadAllBytes(path)).Entries.FirstOrDefault(x => x.Name.StartsWith("res/", StringComparison.Ordinal) && ClothBlobs.IsDrape(x.Data))?.Data;

        // ---------------- QS6: the limits ----------------

        static void QS6(TestRunner t)
        {
            // 65 entries: read, the 65th kept and inactive (cloth.limit), written back
            var b = new CharaCloth();
            for (int i = 0; i < 64; i++) ClothLooks.AddHole(ClothLooks.Ensure(b, new ClothGarmentKey("clothes:top", "r" + i.ToString("00"), "a.b#1", 240, 10), out _), ClothSmallHole.Of(i, 0, 0, 0.05f, i, "tool"), out _);
            t.Check(ClothLooks.Ensure(b, new ClothGarmentKey("clothes:top", "r64", "a.b#1", 240, 10), out string why) == null && why.StartsWith(ClothFindings.Limit, StringComparison.Ordinal) && b.Looks.Count == 64,
                "QS6: a 65th entry refused (" + why + ")");
            var jo = b.ToJObject();
            var extra = (JObject)jo["looks"][0].DeepClone();
            extra["renderer"] = "r99";
            ((JArray)jo["looks"]).Add(extra);
            var f = new FindingList();
            var big = CharaCloth.Parse(jo.ToString(), f);
            t.Check(big.Looks.Count == 65 && big.AppliedLooks().Count() == 64 && f.Count == 1 && f[0].Code == ClothFindings.Limit && big.ToJson().Contains("\"r99\""),
                "QS6: a file's 65th entry is kept, written back and not applied (cloth.limit)");
            t.Check(big.Problem(big) == null && big.Problem(null) != null, "QS6: an edit may keep a file's excess, not make it");
            // a second entry for one garment
            var dup = (JObject)jo.DeepClone();
            ((JArray)dup["looks"]).Add(jo["looks"][3].DeepClone());
            var f2 = new FindingList();
            var two = CharaCloth.Parse(dup.ToString(), f2);
            t.Check(two.AppliedLooks().Count() == 63 && f2.Any(x => x.Code == ClothFindings.Limit) && two.Problem(new CharaCloth()) != null, "QS6: a second entry for one garment is kept and not applied (the reader sorts it beside the first, inside the first 64: 63 act)");
            // 65 holes in a file: kept, the first 64 act
            var e = new ClothLookEntry(TopKey);
            for (int i = 0; i < 65; i++) e.Holes.Add(ClothSmallHole.Of(i, 0, 0, 0.01f, i, "shot"));
            var hb = new CharaCloth();
            hb.Looks.Add(e);
            var f3 = new FindingList();
            var hr = CharaCloth.Parse(hb.ToJson(), f3);
            t.Check(hr.Looks[0].Holes.Count == 65 && hr.Looks[0].AppliedHoles().Count() == 64 && f3.Count == 1 && f3[0].Code == ClothFindings.Limit && hr.Problem(hr) == null && hr.Problem(new CharaCloth()) != null,
                "QS6: a file's 65th hole is kept and not applied (cloth.limit)");
            // the 65th hole made by an edit merges the nearest pair first
            var me = new ClothLookEntry(TopKey);
            for (int i = 0; i < 64; i++) ClothLooks.AddHole(me, ClothSmallHole.Of(i, 0, 0, 0.01f, i, "shot"), out _);
            int at = ClothLooks.AddHole(me, ClothSmallHole.Of(100, 0, 0, 0.01f, 64, "shot"), out bool merged);
            t.Check(merged && me.Holes.Count == 64 && at == 63 && me.Holes[63].Seed == 64 && me.Holes[0].R == 0.51f && me.Holes[0].At.X == 0.5f && me.Holes[1].At.X == 2f,
                "QS6: the 65th hole: the two nearest (the first two, the lowest pair of a tie) merged into their bounding sphere, the new one made (" + me.Holes[0].R + ")");
            int before = me.Holes.Count;
            ClothLooks.AddHole(me, ClothSmallHole.Of(200, 0, 0, 0.01f, 65, "shot"), out bool merged2);
            t.Check(merged2 && me.Holes.Count == before, "QS6: each hole past 64 merges again; the count stays 64");
        }

        // ---------------- the look values ----------------

        static uint Fnv(string s)
        {
            uint h = 2166136261u;
            foreach (byte b in Encoding.UTF8.GetBytes(s)) { h ^= b; h = unchecked(h * 16777619u); }
            return h;
        }

        static void LookValues(TestRunner t)
        {
            var v = ClothValues.Look(null, "clothes:top", "o_top_h2main_2_t_a");
            t.Check(v.Look && v.FrayWidth == 0.10f && v.Threads == 0.55f && v.ThreadPitch == 0.02f && v.ThreadLength == 0.7f && v.Ragged == 0.10f && v.RaggedSize == 0.25f && v.EdgeTint == 0.25f &&
                    v.EdgeBand == 0f && !v.FrayHems, "LV: the defaults are «Bold» (7.4; edge band 0 since the trial fix F3)");
            int seed = (int)(Fnv("clothes:top/o_top_h2main_2_t_a") & 0xFFFFFF);
            t.Check(v.Seed == seed && seed >= 1 && ClothValues.LookSeedOf("clothes:0", "o_top_h2main_2_t_a") == seed, "LV: the seed by default: the low 24 bits of FNV-1a of <part>/<renderer> (" + seed + "), the part in its canonical form");
            double rB = 3.0 * 0.10f + 2.0 * 0.10f + 0f;
            t.Check(v.Reach == (float)rB && v.DMax == (float)(rB + 0.05) && v.DMax == 0.55f && Math.Abs(v.Reach - 0.5) < 1e-6,
                "LV: R = 3 fray + 2 ragged + band = 0.5, DMax = R + 0.05 = 0.55 at «Bold» (ragged 10 mm, band 0; " + F(v.Reach) + ", " + F(v.DMax) + ")");
            var wide = ClothValues.Look(ClothValueSet.From(JObject.Parse("{\"frayWidth\": 0.3, \"ragged\": 0.15, \"edgeBand\": 0.05}")), "clothes:top", "x");
            t.Check(Math.Abs(wide.DMax - 1.3) < 1e-6, "LV: DMax at the widest limits 1.30 (" + F(wide.DMax) + ")");
            var u = v.Uniforms(7);
            t.Check(u.Length == 12 && u[0] == v.FrayWidth && u[1] == v.ThreadPitch && u[2] == v.Threads && u[3] == v.ThreadLength && u[4] == v.Ragged && u[5] == v.RaggedSize && u[6] == v.EdgeTint && u[7] == v.EdgeBand &&
                    u[8] == (float)(seed * 0.000731) && u[9] == 7f && u[10] == 0f && u[11] == 0f, "LV: the uniforms (_HS2TearFray, _HS2TearRag, _HS2TearMisc) in order");
            var fine = ClothValues.LookPreset(ClothValues.PresetFine);
            var fset = new ClothValueSet();
            t.Check(ClothValues.SetMany(fset, fine, "clothes:top", "x", ClothValueScope.Look, out bool ch) == null && ch && fset.Members.Count == 7 && !fset.Has(ClothValues.EdgeBand),
                "LV: «Fine» sets its eight values; seven are stored (its edge band 0 is the default since the trial fix F3 and leaves the file)");
            var fv = ClothValues.Look(fset, "clothes:top", "x");
            t.Check(fv.FrayWidth == 0.03f && fv.Threads == 0.6f && fv.ThreadPitch == 0.006f && fv.ThreadLength == 0.6f && fv.Ragged == 0.02f && fv.RaggedSize == 0.06f && fv.EdgeTint == 0.15f && fv.EdgeBand == 0f,
                "LV: «Fine»'s values (7.4)");
            t.Check(ClothValues.SetMany(fset, ClothValues.LookPreset(ClothValues.PresetBold), "clothes:top", "x", ClothValueScope.Look, out bool ch2) == null && ch2 && fset.IsEmpty,
                "LV: «Bold» takes every member out (the defaults)");
            t.Check(ClothValues.LookPreset("other") == null, "LV: no other preset");
            // the scopes keep apart: a cloth entry refuses a look value, a look entry a part value
            var pe = new ClothPartEntry { Part = "clothes:top", Renderer = "x", Ref = "a.b#1", Category = 240, Vertices = 3 };
            t.Check(ClothEdits.SetValues(pe, JObject.Parse("{\"frayWidth\": 0.2}"), out _) == "frayWidth is a value of a garment's tear look", "LV: cloth.set refuses a look value");
            var le = new ClothLookEntry(TopKey);
            t.Check(ClothLooks.SetValues(le, JObject.Parse("{\"tearRuns\": false}"), out _) == "tearRuns is a value of a cloth part" && ClothLooks.SetValues(le, JObject.Parse("{\"frayWidth\": 0.31}"), out _).StartsWith(ClothFindings.Limit),
                "LV: a look entry refuses a part value and a value past its limit");
            t.Check(ClothEdits.SetValues(pe, JObject.Parse("{\"tearRuns\": true, \"damage\": 0.85}"), out bool ch3) == null && ch3 && pe.Values.ToJObject().ToString(Newtonsoft.Json.Formatting.None) == "{\"tearRuns\":true,\"damage\":0.85}",
                "LV: tearRuns and damage are a cloth entry's values");
            var pv = ClothValues.Part(pe.Values, null, null, pe.Part);
            t.Check(pv.TearRuns && pv.Damage == 0.85f, "LV: they act");
            // a file's value out of its limits acts clamped and is reported
            var fl = new FindingList();
            var cl = ClothValues.Look(ClothValueSet.From(JObject.Parse("{\"frayWidth\": 2, \"seed\": 0, \"look\": 1}")), "clothes:top", "x", fl, "looks.top");
            t.Check(cl.FrayWidth == 0.3f && cl.Seed == 1 && cl.Look && fl.Count == 3 && fl.All(x => x.Code == ClothFindings.Range), "LV: a file's values outside their limits act clamped, another form as the default (cloth.range)");
            // «Same look for all garments»: the nine values copied, each garment's own look switch and seed kept
            var blk = new CharaCloth();
            ClothLooks.SetValues(blk, TopKey, JObject.Parse("{\"frayWidth\": 0.2, \"edgeTint\": -0.5, \"frayHems\": true, \"seed\": 99, \"look\": false}"), out _);
            ClothLooks.SetValues(blk, SkirtKey, JObject.Parse("{\"seed\": 7}"), out _);
            var shoes = new ClothGarmentKey("clothes:shoes", "o_shoe", "test.mod#207", 247, 50);
            t.Check(ClothLooks.CopyValues(blk, TopKey, new[] { TopKey, SkirtKey, shoes }, out bool cc) == null && cc, "LV: «Same look for all garments» copies");
            var sk = ClothValues.Look(blk.FindLook(SkirtKey).Values, SkirtKey.Part, SkirtKey.Renderer);
            var sh = ClothValues.Look(blk.FindLook(shoes)?.Values, shoes.Part, shoes.Renderer);
            t.Check(sk.FrayWidth == 0.2f && sk.EdgeTint == -0.5f && sk.FrayHems && sk.Look && sk.Seed == 7 && sh.FrayWidth == 0.2f && sh.Seed == ClothValues.LookSeedOf(shoes.Part, shoes.Renderer),
                "LV: the skirt and the shoes take the nine values, each keeps its own look switch and seed");
            var copy = blk.Clone();
            t.Check(ClothLooks.CopyValues(blk, TopKey, new[] { SkirtKey }, out bool cc2) == null && !cc2 && blk.ToJson() == copy.ToJson(), "LV: a second copy changes nothing");
        }

        // ---------------- holes ----------------

        static void Holes(TestRunner t)
        {
            ClothSmallHole H(float x, float r, long seed, string from) => ClothSmallHole.Of(x, 0, 0, r, seed, from);
            var g = ClothLooks.Bound(H(0, 0.1f, 1, "shot"), H(0.5f, 0.2f, 2, "tool"));
            double ra = 0.1f, rb = 0.2f, dd = 0.5f, rr = (dd + ra + rb) / 2;
            t.Check(g.R == (float)rr && g.At.X == (float)(dd * ((rr - ra) / dd)) && Math.Abs(g.R - 0.4) < 1e-6 && Math.Abs(g.At.X - 0.3) < 1e-6 && g.Seed == 1 && g.From == "shot",
                "HO: the bounding sphere: radius (d + r1 + r2) / 2, centre on the segment, the older's seed and source (" + g.R + ", " + g.At.X + ")");
            var c1 = ClothLooks.Bound(H(0, 0.5f, 1, "shot"), H(0.1f, 0.2f, 2, "tool"));
            t.Check(c1.R == 0.5f && c1.At.X == 0f && c1.Seed == 1, "HO: the newer inside the older: the older");
            var c2 = ClothLooks.Bound(H(0, 0.1f, 1, "shot"), H(0.1f, 0.5f, 2, "tool"));
            t.Check(c2.R == 0.5f && c2.At.X == 0.1f && c2.Seed == 1 && c2.From == "shot", "HO: the older inside the newer: the newer's sphere, the older's seed and source");
            var l = new List<ClothSmallHole> { H(0, 0.01f, 1, "shot"), H(1, 0.01f, 2, "shot"), H(1.2f, 0.01f, 3, "shot"), H(3, 0.01f, 4, "shot") };
            t.Check(ClothLooks.MergeNearest(l) == 1 && l.Count == 3 && l[1].Seed == 2 && l[2].Seed == 4 && Math.Abs(l[1].At.X - 1.1f) < 1e-6, "HO: the nearest pair merged at the older's index");
            var e = new ClothLookEntry(TopKey);
            foreach (var h in new[] { H(0, 0.01f, 1, "shot"), H(0.2f, 0.01f, 2, "tool"), H(0.5f, 0.01f, 3, "damage") }) ClothLooks.AddHole(e, h, out _);
            t.Check(ClothLooks.RemoveHolesWithin(e, new[] { 0.15f, 0f, 0f, 9f, 9f, 9f }, 0.05f) == 1 && e.Holes.Count == 2 && e.Holes[1].Seed == 3, "HO: the «Mend» brush removes the hole within its reach");
            t.Check(ClothLooks.RemoveHoles(e, new[] { 0, 7 }) == 1 && e.Holes[0].Seed == 3 && ClothLooks.ClearHoles(e) == 1 && e.IsEmpty, "HO: holes removed by index, then all");
        }

        // ---------------- weak spots ----------------

        static void WeakSpots(TestRunner t)
        {
            t.Check(ClothWeakSpots.TriangleWeight(null, 0, 1, 2) == 1.0, "WS: no section: weight 1");
            var s = new byte[] { 0, 255, 128, 64 };
            t.Check(ClothWeakSpots.TriangleWeight(s, 1, 1, 1) == 2.0 && ClothWeakSpots.TriangleWeight(s, 0, 0, 0) == 0.0 && Math.Abs(ClothWeakSpots.TriangleWeight(s, 0, 1, 2) - 2.0 * 383 / 765) < 1e-15,
                "WS: a triangle's weight is 2 x the mean of its corners / 255");
            var w = ClothWeakSpots.TriangleWeights(s, new[] { 1, 1, 1, 0, 0, 0 });
            t.Check(w.Length == 2 && w[0] == 2.0 && w[1] == 0.0, "WS: per triangle of a list");
            var def = new ClothDefinition(new ClothGarmentKey("clothes:top", "r", "a.b#1", 240, 6));
            t.Check(ClothWeakSpots.Paint(def, new[] { 1, 2, 9 }, new[] { 0.5f, 1f, 1f }, false) == 2 && def.WeakSpots.SequenceEqual(new byte[] { 128, 0, 0, 128, 128, 128 }), "WS: a first stroke starts at 128 and lowers (held at 0)");
            t.Check(ClothWeakSpots.Paint(def, new[] { 1 }, new[] { 0.1f }, true) == 1 && def.WeakSpots[1] == 26, "WS: raised by round(amount x 255)");
            t.Check(!ClothWeakSpots.TakesNoDamage(def.WeakSpots) && ClothWeakSpots.TakesNoDamage(new byte[6]) && !ClothWeakSpots.TakesNoDamage(null), "WS: all 0 takes no damage; unpainted does");
            t.Check(!def.IsDefault && ClothWeakSpots.Clear(def) && def.IsDefault && def.WeakSpots == null, "WS: a painted definition is not at its defaults; cleared it is");
            t.Check(ClothWeakSpots.Paint(def, new int[0], new float[0], true) == 0 && def.WeakSpots.All(b => b == ClothWeakSpots.Neutral), "WS: a stroke that touches nothing still leaves the garment painted at 128");
        }

        // ---------------- groups ----------------

        static void Groups(TestRunner t)
        {
            var src = Plane(8, 8, 0.1);
            int Vg(int i, int j) => j * 9 + i;
            var d = new ClothDrape(src.VertexCount);
            var wk = new ClothTornMesh(src);
            void Slit(int i, uint seed, uint group)
            {
                var b = new Ob(wk, ClothTearOp.KindBrush);
                foreach (int j in new[] { 2, 3 }) b.Split(Vg(i, j), c => c[0] > i * 0.1);
                Add(t, d, wk, b, seed, group, group == 0 ? (byte)0 : ClothTearOp.FlagDamage, "GR: slit " + i);
            }
            Slit(1, 1, 0);
            Slit(3, 2, 4);
            Slit(5, 3, 4);
            Slit(7, 4, 4);
            t.Check(d.Tear.NextGroup() == 5 && d.Tear.GroupOf(0).SequenceEqual(new[] { 0 }) && d.Tear.GroupOf(2).SequenceEqual(new[] { 1, 2, 3 }) && d.Tear.LastGroup().SequenceEqual(new[] { 1, 2, 3 }) &&
                    d.Tear.GroupCount == 2 && d.Tear.GroupsOf(new[] { 0, 3 }).SequenceEqual(new[] { 0, 1, 2, 3 }), "GR: groups: next 5, one click's three operations one group, two user operations");
            var before = d.Clone();
            t.Check(ClothEdits.Untear(d, true, src, out var w1, out string why) == 1 && d.Tear.Operations.Count == 1 && d.Tear.Operations[0].Seed == 1 && w1.VertexCount == src.VertexCount + 2,
                "GR: «Mend the last tear» takes the whole click (three operations) back (" + why + ")");
            var e = before.Clone();
            t.Check(ClothEdits.Untear(e, false, src, out _, out _) == 0 && !e.HasTear, "GR: «Mend all tears»: none left");
            // a log of 73f's shape (no groups): «Mend the last tear» takes one operation, as 73f did
            var plain = DocTests_Tear73.TornDrape(false);
            int n0 = plain.Tear.Operations.Count;
            var p0 = plain.Clone();
            t.Check(ClothEdits.Untear(plain, true, DocTests_Tear73.Grid(), out _, out _) == n0 - 1, "GR: a log without groups: the last operation alone");
            // the same as 7.3's mend: the first n0 - 1 operations, their section 6 values, the digest of their replay
            var by73 = p0.Clone();
            by73.Tear.Operations.RemoveAt(n0 - 1);
            var rm = new ClothTornMesh(DocTests_Tear73.Grid());
            foreach (var o in by73.Tear.Operations) rm.Apply(o);
            t.Check(plain.Tear.Digest.SequenceEqual(rm.ComputeDigest()) && BitsAll(plain.TearOffsets, p0.TearOffsets.Take(plain.TearOffsets.Length).ToArray()) &&
                    plain.TearOffsets.Length == p0.TearOffsets.Length - 3 * p0.Tear.Operations[n0 - 1].Vertices.Count, "GR: equal to 7.3's «Mend the last tear» (digest, section 6)");
        }

        // ---------------- a small hole's group (the R-C contract, the lead's ruling) ----------------

        static void HoleGroups(TestRunner t)
        {
            // the member: written only when not 0, after from; read back; absent reads 0
            var b = new CharaCloth();
            var e = ClothLooks.Ensure(b, TopKey, out _);
            ClothLooks.AddHole(e, ClothSmallHole.Of(0.1f, 0.2f, 0.3f, 0.02f, 501, ClothSmallHole.FromDamage, 7), out _);
            ClothLooks.AddHole(e, ClothSmallHole.Of(0.4f, 0.2f, 0.3f, 0.05f, 9, ClothSmallHole.FromShot), out _);
            var holes = (JArray)b.ToJObject()["looks"][0]["holes"];
            t.Equal("at,r,seed,from,group|at,r,seed,from", string.Join(",", ((JObject)holes[0]).Properties().Select(p => p.Name)) + "|" + string.Join(",", ((JObject)holes[1]).Properties().Select(p => p.Name)),
                "HG: group written after from, only when not 0");
            var back = CharaCloth.Parse(b.ToJson());
            t.Check(back.ToJson() == b.ToJson() && back.Looks[0].Holes[0].Group == 7 && back.Looks[0].Holes[1].Group == 0, "HG: write -> read -> write equal; absent reads 0");
            t.Check(CharaCloth.Parse("{\"looks\": [{\"part\": \"clothes:top\", \"renderer\": \"r\", \"ref\": \"a.b#1\", \"category\": 240, \"vertices\": 3, \"holes\": [{\"at\": [0, 0, 0], \"r\": 0.1, \"seed\": 1, \"from\": \"damage\", \"group\": 4294967295}]}]}")
                    .Looks[0].Holes[0].Group == uint.MaxValue, "HG: a group up to 2^32 - 1 reads");
            // a merge keeps the older's group
            var g1 = ClothLooks.Bound(ClothSmallHole.Of(0, 0, 0, 0.1f, 1, "damage", 3), ClothSmallHole.Of(0.5f, 0, 0, 0.2f, 2, "shot"));
            var g2 = ClothLooks.Bound(ClothSmallHole.Of(0, 0, 0, 0.1f, 1, "shot"), ClothSmallHole.Of(0.05f, 0, 0, 0.5f, 2, "damage", 8));
            t.Check(g1.Group == 3 && g2.Group == 0 && g2.R == 0.5f, "HG: a merge keeps the older hole's group (also when the newer contains it)");
            // NextGroup counts the log's groups and the holes'
            var src = Plane(8, 8, 0.1);
            var dd = new ClothDrape(src.VertexCount);
            var wk = new ClothTornMesh(src);
            int Vg(int i, int j) => j * 9 + i;
            uint g = ClothLooks.NextGroup(dd.Tear, null);
            t.Check(g == 1 && ClothLooks.NextGroup(null, e) == 8, "HG: the next group: 1 with nothing, 1 + the holes' largest (7) with holes only");
            foreach (int i in new[] { 2, 4 })
            {
                var ob = new Ob(wk, ClothTearOp.KindBrush);
                ob.Split(Vg(i, 3), c => c[0] > i * 0.1);
                Add(t, dd, wk, ob, (uint)(700 + i), g, ClothTearOp.FlagDamage, "HG: the click's tear " + i);
            }
            var look = new CharaCloth();
            var le = ClothLooks.Ensure(look, TopKey, out _);
            ClothLooks.AddHole(le, ClothSmallHole.Of(0.6f, 0.6f, 0, 0.02f, 801, ClothSmallHole.FromDamage, g), out _);
            ClothLooks.AddHole(le, ClothSmallHole.Of(0.7f, 0.6f, 0, 0.03f, 802, ClothSmallHole.FromDamage, g), out _);
            ClothLooks.AddHole(le, ClothSmallHole.Of(0.2f, 0.7f, 0, 0.05f, 803, ClothSmallHole.FromShot), out _);
            t.Check(dd.Tear.LastGroupId() == g && ClothLooks.NextGroup(dd.Tear, le) == g + 1 && DocTests_Tear73.TornDrape(false).Tear.LastGroupId() == 0, "HG: LastGroupId the click's; 0 for a 7.3 log");
            // «Mend the last tear»: the click's operations and its small holes; the shot's hole stays
            uint last = dd.Tear.LastGroupId();
            t.Check(ClothEdits.Untear(dd, true, src, out _, out _) == 0 && !dd.HasTear, "HG: «Mend the last tear» takes the click's two operations");
            t.Check(ClothLooks.RemoveHolesOfGroup(look, TopKey, last) == 2 && look.FindLook(TopKey).Holes.Count == 1 && look.FindLook(TopKey).Holes[0].Seed == 803,
                "HG: and the click's two small holes; the shot's hole stays");
            t.Check(ClothLooks.RemoveHolesOfGroup(look, TopKey, 0) == 0 && look.FindLook(TopKey).Holes.Count == 1 && ClothLooks.RemoveHolesOfGroup(look, SkirtKey, last) == 0,
                "HG: group 0 is never removed by group; a garment without an entry: nothing");
            var only = new CharaCloth();
            ClothLooks.AddHole(ClothLooks.Ensure(only, TopKey, out _), ClothSmallHole.Of(0, 0, 0, 0.02f, 1, ClothSmallHole.FromDamage, 5), out _);
            t.Check(ClothLooks.RemoveHolesOfGroup(only, TopKey, 5) == 1 && only.IsEmpty, "HG: the entry emptied by it leaves the block");
        }
    }
}
