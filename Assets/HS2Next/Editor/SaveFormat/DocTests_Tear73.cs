// Tearing's additions to the drape blob and the values (format revision 6 widened, no new revision): the tear log (HNCS section 5), the added
// vertices' offsets (section 6), the values tearable, tearLimit and tearOpen, and the replay of a log on plain arrays. OS1 every file, blob and value without them keeps its bytes (the
// committed fixtures of 7.1 and 7.2, the drapes as 7.2's own writer writes them); OS2 sections 5 and 6 and the values write, read and write again byte for byte, and the committed
// fixture of this phase is what this writer writes; OS3 a torn drape read back replays to the same vertices, triangles and offsets bit for bit, a different source answers
// cloth.tearMismatch and leaves the n offsets; OS4 the layout byte by byte, the versions, an unknown kind, what does not read, the limits (cloth.limit); OS6 7.2's reader (its code kept
// here as it was at 6cd0c5b7) keeps sections 5 and 6 as unknown ones and writes them back, and a 7.2 drag's rewrite keeps the tear, whose added vertices follow their parents; OS7 a
// drape with a tear, frozen vertices, re-painted weights and added bones in a definition with removed triangles and double-sided; OM5 each operation kind replays to its digest, the
// added attributes are the (a, b, t) interpolation computed here in double, the numbering n, n + 1, ..., and the full replay equals the operations applied one by one. Synthetic
// meshes, ids and values only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;

namespace HS2Next.Save.Tests
{
    public static class DocTests_Tear73
    {
        static string Id(int n) => DocTests_Cloth.Id(n);

        public static readonly string CharaA = Id(0xf1), CharaB = Id(0xf2), ItemA = Id(0xf3);
        public const int GridW = 6, GridH = 6;
        public const int GridVertices = (GridW + 1) * (GridH + 1), GridTriangles = 2 * GridW * GridH;
        public static readonly ClothGarmentKey TornKey = new ClothGarmentKey("clothes:top", "o_top_tear", "test.mod#205", 240, GridVertices);

        static bool Same(byte[] a, byte[] b) => a != null && b != null && a.SequenceEqual(b);
        static int BitsOf(float f) => BitConverter.ToInt32(BitConverter.GetBytes(f), 0);
        static bool Bits(float a, float b) => BitsOf(a) == BitsOf(b);
        static bool BitsAll(float[] a, float[] b) => a != null && b != null && a.Length == b.Length && Enumerable.Range(0, a.Length).All(i => Bits(a[i], b[i]));
        static string Text(byte[] b) => new UTF8Encoding(false).GetString(b);
        static byte[] EntryBytes(byte[] file, string name) => ContainerReader.Read(file).Get(name)?.Data;
        static CharaNodeState CharaOf(SceneContainer c, string id) => (CharaNodeState)c.Scene.Find(id).State;

        // ---------------- the source mesh: a 6 x 6 grid in two submeshes ----------------

        /// <summary>A grid of (GridW + 1) x (GridH + 1) vertices, 0.1 apart in x and y, two triangles a cell; rows below the middle in submesh 0, the others in submesh 1. Normals
        /// that are not quite unit, tangents with w ±1, two UV channels (2 and 4 floats), colours and one to four bone weights a vertex.</summary>
        public static ClothMeshArrays Grid()
        {
            int n = GridVertices;
            var m = new ClothMeshArrays { VertexCount = n, Positions = new float[3 * n], Normals = new float[3 * n], Tangents = new float[4 * n], Colors = new byte[4 * n], BonesPerVertex = new byte[n] };
            m.UvDims[0] = 2; m.Uvs[0] = new float[2 * n];
            m.UvDims[2] = 4; m.Uvs[2] = new float[4 * n];
            var bi = new List<int>();
            var bw = new List<float>();
            for (int j = 0; j <= GridH; j++)
                for (int i = 0; i <= GridW; i++)
                {
                    int v = j * (GridW + 1) + i;
                    m.Positions[3 * v] = i * 0.1f;
                    m.Positions[3 * v + 1] = j * 0.1f;
                    m.Positions[3 * v + 2] = 0.01f * ((i * j) % 3);
                    m.Normals[3 * v] = 0.1f * (i % 3);
                    m.Normals[3 * v + 1] = -0.05f * (j % 2);
                    m.Normals[3 * v + 2] = 0.99f;
                    m.Tangents[4 * v] = 0.98f;
                    m.Tangents[4 * v + 1] = 0.03f * (j % 4);
                    m.Tangents[4 * v + 2] = -0.1f;
                    m.Tangents[4 * v + 3] = (i + j) % 2 == 0 ? 1f : -1f;
                    m.Uvs[0][2 * v] = i / (float)GridW;
                    m.Uvs[0][2 * v + 1] = j == 0 ? -0f : j / (float)GridH;
                    for (int k = 0; k < 4; k++) m.Uvs[2][4 * v + k] = 0.25f * k + 0.01f * v;
                    for (int k = 0; k < 4; k++) m.Colors[4 * v + k] = (byte)((37 * v + 61 * k) % 256);
                    int cnt = 1 + (v % 4);
                    m.BonesPerVertex[v] = (byte)cnt;
                    float left = 1f;
                    for (int k = 0; k < cnt; k++)
                    {
                        float w = k == cnt - 1 ? left : left * 0.6f;
                        left -= w;
                        bi.Add((v + 3 * k) % 9);
                        bw.Add(w);
                    }
                }
            m.BoneIndices = bi.ToArray();
            m.BoneWeights = bw.ToArray();
            var s0 = new List<int>();
            var s1 = new List<int>();
            for (int j = 0; j < GridH; j++)
                for (int i = 0; i < GridW; i++)
                {
                    int a = j * (GridW + 1) + i, b = a + 1, c = a + GridW + 1, d = c + 1;
                    var l = j < GridH / 2 ? s0 : s1;
                    l.AddRange(new[] { a, b, d, a, d, c });
                }
            m.SubMeshes.Add(s0.ToArray());
            m.SubMeshes.Add(s1.ToArray());
            return m;
        }

        static int GridVertex(int i, int j) => j * (GridW + 1) + i;

        // ---------------- resolving operations (what the runtime's split and clip do; here by hand on the grid) ----------------

        /// <summary>Builds one resolved operation against a torn mesh without changing it: new vertices, re-points, removals and appended triangles by stable id.</summary>
        sealed class Builder
        {
            readonly ClothTornMesh w;
            public readonly ClothTearOp Op;
            readonly List<double[]> newPos = new List<double[]>();
            readonly Dictionary<int, int[]> tri = new Dictionary<int, int[]>();
            readonly Dictionary<int, int> sub = new Dictionary<int, int>();
            readonly HashSet<int> dead = new HashSet<int>();
            int total;

            public Builder(ClothTornMesh w, byte kind)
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
                var c = Corners(id);
                var p = c.Select(Pos).ToArray();
                return new[] { (p[0][0] + p[1][0] + p[2][0]) / 3, (p[0][1] + p[1][1] + p[2][1]) / 3, (p[0][2] + p[1][2] + p[2][2]) / 3 };
            }

            public void Repoint(int id, int[] c)
            {
                Op.Triangles.Add(ClothTriangleChange.RepointOf(id, c[0], c[1], c[2]));
                tri[id] = c;
            }

            public void Remove(int id)
            {
                Op.Triangles.Add(ClothTriangleChange.RemoveOf(id));
                dead.Add(id);
            }

            public int Append(int from, int[] c)
            {
                int s = Sub(from);
                Op.Triangles.Add(ClothTriangleChange.AppendOf(from, c[0], c[1], c[2], s));
                sub[total] = s;
                tri[total] = c;
                return total++;
            }

            /// <summary>Splits vertex v by the plane through it of normal nx, ny, nz: the triangles round it whose centroid lies on the positive side take a copy. False when the
            /// plane leaves the fan on one side (nothing made).</summary>
            public bool Split(int v, double nx, double ny, double nz)
            {
                var p = Pos(v);
                var pos = Live().Where(id => Corners(id).Contains(v)).Where(id => { var c = Centroid(id); return (c[0] - p[0]) * nx + (c[1] - p[1]) * ny + (c[2] - p[2]) * nz > 0; }).ToList();
                int fan = Live().Count(id => Corners(id).Contains(v));
                if (pos.Count == 0 || pos.Count == fan) return false;
                int dup = AddVertex(v, v, 0f);
                foreach (int id in pos) Repoint(id, Corners(id).Select(x => x == v ? dup : x).ToArray());
                return true;
            }

            /// <summary>The cut's clip by a value function: a new vertex on each crossing edge, shared by the edge (the lower index first); a crossing triangle's first piece
            /// re-points it, the others are appended from it; with <paramref name="dropBack"/> the parts where f ≤ 0 go (a hole). Returns the vertices made.</summary>
            public List<int> Clip(Func<double[], double> f, bool dropBack)
            {
                var made = new List<int>();
                var edges = new Dictionary<long, int>();
                int Cross(int a, int b)
                {
                    int lo = Math.Min(a, b), hi = Math.Max(a, b);
                    long key = (long)lo << 32 | (uint)hi;
                    if (edges.TryGetValue(key, out int x)) return x;
                    double flo = f(Pos(lo)), fhi = f(Pos(hi));
                    x = AddVertex(lo, hi, (float)(flo / (flo - fhi)));
                    edges[key] = x;
                    made.Add(x);
                    return x;
                }
                foreach (int id in Live())
                {
                    var c = Corners(id);
                    var fs = c.Select(v => f(Pos(v))).ToArray();
                    if (fs.All(x => x >= 0) && fs.Any(x => x > 0)) continue;
                    if (fs.All(x => x <= 0)) { if (dropBack) Remove(id); continue; }
                    var pp = new List<int>();
                    var np = new List<int>();
                    for (int e = 0; e < 3; e++)
                    {
                        int va = c[e], vb = c[(e + 1) % 3];
                        double fa = fs[e], fb = fs[(e + 1) % 3];
                        if (fa >= 0) pp.Add(va);
                        if (fa <= 0) np.Add(va);
                        if ((fa < 0 && fb > 0) || (fa > 0 && fb < 0)) { int x = Cross(va, vb); pp.Add(x); np.Add(x); }
                    }
                    var pieces = new List<int[]>();
                    for (int i = 1; i + 1 < pp.Count; i++) pieces.Add(new[] { pp[0], pp[i], pp[i + 1] });
                    if (!dropBack) for (int i = 1; i + 1 < np.Count; i++) pieces.Add(new[] { np[0], np[i], np[i + 1] });
                    Repoint(id, pieces[0]);
                    for (int i = 1; i < pieces.Count; i++) Append(id, pieces[i]);
                }
                return made;
            }
        }

        static void SetPath(ClothTearOp op, params double[][] points)
        {
            op.Path = points.SelectMany(p => p.Select(x => (float)x)).ToArray();
        }

        /// <summary>The five operations of the test tear, made one after another on <paramref name="source"/> and appended to <paramref name="d"/> by ClothEdits.AppendTear: a
        /// stretch split, a brush of three splits, a cut across the grid (its sheet vertices then split), a hole and the removal of the piece the cut separated.</summary>
        public static List<ClothTearOp> MakeTear(ClothDrape d, ClothMeshArrays source, out ClothTornMesh working, out List<string> problems)
        {
            var wk = new ClothTornMesh(source);
            var probs = new List<string>();
            working = wk;
            problems = probs;
            var ops = new List<ClothTearOp>();
            void Add(Builder b)
            {
                int i = ClothEdits.AppendTear(d, b.Op, wk, out string why);
                if (i < 0) probs.Add(b.Op.Kind + ": " + why);
                else ops.Add(d.Tear.Operations[i]);
            }

            // 1 stretch: the vertex at (3, 3) split by the plane of normal x
            var b1 = new Builder(wk, ClothTearOp.KindStretch);
            b1.Split(GridVertex(3, 3), 1, 0, 0);
            b1.Op.Pull = new[] { 1f, 0f, 0f };
            SetPath(b1.Op, b1.Pos(GridVertex(3, 3)));
            Add(b1);
            // 2 brush: (1, 1), (1, 2), (1, 3) split by the plane of normal x
            var b2 = new Builder(wk, ClothTearOp.KindBrush);
            foreach (int j in new[] { 1, 2, 3 }) b2.Split(GridVertex(1, j), 1, 0, 0);
            SetPath(b2.Op, b2.Pos(GridVertex(1, 1)), b2.Pos(GridVertex(1, 3)));
            Add(b2);
            // 3 cut: the line y = 0.45 across the grid, then each sheet vertex split (the upper side takes the copy)
            var b3 = new Builder(wk, ClothTearOp.KindCut);
            var sheet = b3.Clip(p => p[1] - 0.45, false);
            foreach (int x in sheet) b3.Split(x, 0, 1, 0);
            SetPath(b3.Op, new[] { -0.05, 0.45, 0.0 }, new[] { 0.65, 0.45, 0.0 });
            Add(b3);
            // 4 hole: radius 0.13 round (0.3, 0.2), the inside removed
            var b4 = new Builder(wk, ClothTearOp.KindHole);
            b4.Clip(p => Math.Sqrt((p[0] - 0.3) * (p[0] - 0.3) + (p[1] - 0.2) * (p[1] - 0.2)) - 0.13, true);
            SetPath(b4.Op, new[] { 0.3, 0.2, 0.0 });
            b4.Op.Radius = 0.13f;
            b4.Op.Seed = 77;
            Add(b4);
            // 5 remove: the piece above the cut taken off
            var b5 = new Builder(wk, ClothTearOp.KindRemove);
            foreach (int id in b5.Live()) if (b5.Centroid(id)[1] > 0.45) b5.Remove(id);
            Add(b5);
            return ops;
        }

        /// <summary>The torn offsets the test commits: section 1's pattern for the n source vertices, and for each added vertex its parents' lerp moved a little (z unmoved).</summary>
        public static float[] CommitOffsets(ClothDrape d)
        {
            int n = d.Vertices;
            var table = d.Tear.AddedTable();
            var o = new float[3 * (n + table.Count)];
            for (int i = 0; i < 3 * n; i++) o[i] = i % 7 == 0 ? -0f : 0.001f * (i % 13) - 0.004f;
            for (int k = 0; k < table.Count; k++)
            {
                var v = table[k];
                for (int c = 0; c < 3; c++)
                {
                    float parent = ClothTearLog.Lerp(o[3 * v.A + c], o[3 * v.B + c], v.T, v.IsSplit);
                    o[3 * (n + k) + c] = c == 2 ? parent : parent + (c == 0 ? 0.02f : -0.0005f * k);
                }
            }
            return o;
        }

        /// <summary>A drape of the grid (offsets, frozen 1, 5, 8, 48, weights, an added bone, an unknown section 9) torn by <see cref="MakeTear"/> and committed.</summary>
        public static ClothDrape TornDrape(bool extras = true)
        {
            var d = new ClothDrape(GridVertices);
            if (extras)
            {
                ClothEdits.SetFrozen(d, new[] { 1, 5, 8, GridVertices - 1 }, true);
                d.BoneIndices = new ushort[4 * GridVertices];
                d.BoneWeights = new float[4 * GridVertices];
                for (int v = 0; v < GridVertices; v++)
                {
                    for (int j = 0; j < 4; j++) d.BoneIndices[4 * v + j] = (ushort)((v + j * 5) % 11);
                    d.BoneWeights[4 * v] = 0.55f;
                    d.BoneWeights[4 * v + 1] = 0.25f;
                    d.BoneWeights[4 * v + 2] = 0.15f + v * 1e-4f;
                    d.BoneWeights[4 * v + 3] = 0.05f - v * 1e-4f;
                }
                d.AddedBones.Add(new ClothAddedBone { Path = "cf_J_Spine01/cf_J_Spine02", BindPose = Enumerable.Range(0, 16).Select(i => i % 5 == 0 ? 1f : i * 0.125f).ToArray() });
                d.Unknown.Add(new ClothSection { Id = 9, Payload = new byte[] { 9, 7, 3 } });
            }
            MakeTear(d, Grid(), out _, out var problems);
            if (problems.Count > 0) throw new InvalidOperationException("the test tear: " + string.Join("; ", problems));
            ClothEdits.SetTornOffsets(d, CommitOffsets(d));
            return d;
        }

        /// <summary>A definition of the torn garment: triangles 2, 40 and 41 removed (section 5), double-sided and tearable (section 4).</summary>
        public static ClothDefinition TornDefinition()
        {
            var def = new ClothDefinition(TornKey);
            var removed = new bool[GridTriangles];
            removed[2] = removed[40] = removed[41] = true;
            ClothEdits.SetRemoved(def, removed);
            ClothValues.SetMany(def.Values, JObject.Parse("{\"doubleSided\": true, \"tearable\": true}"), TornKey.Part, ClothValueScope.Part, out _);
            return def;
        }

        // ---------------- the fixture ----------------

        public const string FixtureFile = "scene_r6_tear.hs2nscene";
        public const string FixtureTitle = "Tear fixture scene";

        public static string FixturePath(string fixturesRoot) => Path.Combine(fixturesRoot ?? "", "fixtures", "cloth", FixtureFile);

        /// <summary>The torn garment's block: the definition and the torn drape, tearLimit 8 and tearOpen 0.03 on the entry, a grab at the character's right hand and one at a point.</summary>
        public static CharaCloth Block(ResStore res)
        {
            var b = new CharaCloth();
            var e = ClothEdits.Use(b, TornKey, null, null, out _);
            ClothEdits.StoreDefinition(e, TornDefinition(), res);
            ClothEdits.StoreDrape(e, TornDrape(), res);
            ClothEdits.SetValues(e, JObject.Parse("{\"tearLimit\": 8, \"tearOpen\": 0.03}"), out _);
            ClothEdits.Grab(e, 12, 0.05f, ClothPoint.Of(CharaA, "cf_J_Hand_R", new Vec3(0, 0, 0.1f)), 1.6e-6f, out _);
            ClothEdits.Grab(e, 30, 0.1f, ClothPoint.World(new Vec3(0.5f, 9.25f, 1.5f)), 1e-7f, out _);
            return b;
        }

        /// <summary>Two synthetic characters (no card data): the first with <see cref="Block"/>, the second with none; an item.</summary>
        public static SceneContainer FixtureScene()
        {
            var s = new SceneContainer { Title = FixtureTitle };
            s.Scene.Nodes.Add(new SceneNode(CharaA, new CharaNodeState { Cloth = Block(s.Res) }) { Order = 0 });
            s.PlaceCharacter(CharaA, InfraFixtures.SmallChara(1));
            s.Scene.Nodes.Add(new SceneNode(CharaB, new CharaNodeState()) { Order = 1 });
            s.PlaceCharacter(CharaB, InfraFixtures.SmallChara(0));
            s.Scene.Nodes.Add(new SceneNode(ItemA, new ItemNodeState { Ref = "test.mod#1" }) { Order = 2 });
            return s;
        }

        /// <summary>Writes the fixture once (refuses an existing file); returns its size.</summary>
        public static long WriteFixture(string fixturesRoot)
        {
            string path = FixturePath(fixturesRoot);
            if (File.Exists(path)) throw new InvalidOperationException("the fixture is never regenerated: " + path + " exists");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var r = FixtureScene().Save(path, DocTests_Cloth.FixtureOptions());
            if (!r.Ok) throw new InvalidOperationException(r.Error.Message);
            return new FileInfo(path).Length;
        }

        public static void Run(TestRunner t)
        {
            OM5(t);
            OS1(t);
            OS2(t);
            OS3(t);
            OS4(t);
            OS6(t);
            OS7(t);
        }

        // ---------------- helpers on blobs ----------------

        internal static List<(ushort id, byte[] payload)> Sections(byte[] b)
        {
            var l = new List<(ushort, byte[])>();
            if (InfraFixtures.U16(b, 4) != 2) return l;
            int p = 12;
            for (int i = 0; i < InfraFixtures.U16(b, 6); i++)
            {
                ushort id = InfraFixtures.U16(b, p);
                int len = (int)InfraFixtures.U32(b, p + 2);
                l.Add((id, b.Skip(p + 6).Take(len).ToArray()));
                p += 6 + len;
            }
            return l;
        }

        static bool BitsOrNull(float[] a, float[] b) => a == null ? b == null : BitsAll(a, b);
        static bool SeqOrNull<T>(T[] a, T[] b) => a == null ? b == null : b != null && a.SequenceEqual(b);

        /// <summary>Every array of the two meshes bit for bit; an absent (null) channel equals only an absent one.</summary>
        internal static bool SameArrays(ClothMeshArrays a, ClothMeshArrays b)
        {
            if (a.VertexCount != b.VertexCount || !BitsAll(a.Positions, b.Positions) || !BitsOrNull(a.Normals, b.Normals) || !BitsOrNull(a.Tangents, b.Tangents)) return false;
            for (int c = 0; c < ClothMeshArrays.UvChannels; c++)
                if (a.UvDims[c] != b.UvDims[c] || (a.Uvs[c] == null) != (b.Uvs[c] == null) || (a.Uvs[c] != null && !BitsAll(a.Uvs[c], b.Uvs[c]))) return false;
            if (!SeqOrNull(a.Colors, b.Colors) || !SeqOrNull(a.BonesPerVertex, b.BonesPerVertex) || !SeqOrNull(a.BoneIndices, b.BoneIndices) || !BitsOrNull(a.BoneWeights, b.BoneWeights)) return false;
            return a.SubMeshes.Count == b.SubMeshes.Count && Enumerable.Range(0, a.SubMeshes.Count).All(s => a.SubMeshes[s].SequenceEqual(b.SubMeshes[s]));
        }

        /// <summary>The digest as the lead's ruling lays out its bytes, computed here from the torn arrays and the table.</summary>
        static byte[] DigestByHand(ClothMeshArrays m, List<ClothTearVertex> table)
        {
            var bytes = new List<byte>();
            bytes.AddRange(BitConverter.GetBytes((uint)m.SubMeshes.Count));
            foreach (var s in m.SubMeshes)
            {
                bytes.AddRange(BitConverter.GetBytes((uint)s.Length));
                foreach (int i in s) bytes.AddRange(BitConverter.GetBytes((uint)i));
            }
            bytes.AddRange(BitConverter.GetBytes((uint)table.Count));
            foreach (var v in table)
            {
                bytes.AddRange(BitConverter.GetBytes((uint)v.A));
                bytes.AddRange(BitConverter.GetBytes((uint)v.B));
                bytes.AddRange(BitConverter.GetBytes(v.T));
            }
            using (var sha = SHA256.Create()) return sha.ComputeHash(bytes.ToArray());
        }

        static float FloatOfBits(int i) => BitConverter.ToSingle(BitConverter.GetBytes(i), 0);

        /// <summary>The distance of two finite floats in units in the last place (0 for equal bits; -0 and +0 are 1 apart by their bits' order, counted as 0 here).</summary>
        static int Ulps(float a, float b)
        {
            if (a == b) return 0;
            long ia = BitsOf(a), ib = BitsOf(b);
            if (ia < 0) ia = int.MinValue - ia;
            if (ib < 0) ib = int.MinValue - ib;
            return (int)Math.Min(int.MaxValue, Math.Abs(ia - ib));
        }

        /// <summary>A section 6 float whose value and decoded offset share their binade, so 2 ulps of it are 2 ulps of the offset (the control of OS3 (c)); -1 when none.</summary>
        static int ControlIndex(ClothDrape d, float[] decoded)
        {
            int n = d.Vertices;
            for (int i = 0; i < d.TearOffsets.Length; i++)
            {
                float r = d.TearOffsets[i], v = decoded[3 * n + i];
                if (r != 0 && v != 0 && ((BitsOf(r) >> 23) & 0xff) == ((BitsOf(v) >> 23) & 0xff)) return i;
            }
            return -1;
        }

        static bool Near(double expected, float got, double rel = 1e-6) => Math.Abs(got - expected) <= rel * Math.Max(1.0, Math.Abs(expected));

        /// <summary>The cut's weight merge computed here in double (both ends scaled, summed per bone, weight descending then bone ascending, the four largest renormalised).</summary>
        static List<(int bone, double w)> MergeHere(IEnumerable<(int bone, float w)> a, IEnumerable<(int bone, float w)> b, double t)
        {
            var sum = new Dictionary<int, double>();
            var order = new List<int>();
            foreach (var (src, s) in new[] { (a, 1 - t), (b, t) })
                foreach (var (bone, w) in src)
                {
                    if (!(w > 0) || !(w * s > 0)) continue;
                    if (!sum.ContainsKey(bone)) { sum[bone] = 0; order.Add(bone); }
                    sum[bone] += w * s;
                }
            var top = order.Select(x => (bone: x, w: sum[x])).OrderByDescending(x => x.w).ThenBy(x => x.bone).Take(4).ToList();
            double tot = top.Sum(x => x.w);
            return top.Select(x => (x.bone, x.w / tot)).ToList();
        }

        // ---------------- OM5: the log replays ----------------

        static void OM5(TestRunner t)
        {
            var src = Grid();
            t.Check(src.Problem() == null && src.TriangleCount == GridTriangles, "OM5: the grid fixture: " + GridVertices + " vertices, " + GridTriangles + " triangles in two submeshes (" + src.Problem() + ")");
            var d = new ClothDrape(GridVertices);
            var ops = MakeTear(d, src, out var working, out var problems);
            t.Check(problems.Count == 0, "OM5: the five operations append (" + string.Join("; ", problems) + ")");
            var kinds = d.Tear.Operations.Select(o => o.Kind).ToList();
            t.Equal("1,2,3,4,5", string.Join(",", kinds), "OM5: each kind present: stretch, brush, cut, hole, remove");
            t.Equal("1,2,3,77,5", string.Join(",", d.Tear.Operations.Select(o => o.Seed)), "OM5: seeds 1 + the operation's index unless given (the hole's 77)");
            int added = d.Tear.AddedVertices;
            t.Info("OM5: present: " + d.Tear.Operations.Count + " operations of kinds " + string.Join(",", kinds) + "; added vertices " + string.Join("+", d.Tear.Operations.Select(o => o.Vertices.Count)) + " = " + added +
                   "; triangle changes " + string.Join("+", d.Tear.Operations.Select(o => o.Triangles.Count)) + "; live triangles " + working.LiveTriangles + " of " + working.TriangleTotal + " ids");
            t.Check(d.Tear.Operations.All(o => o.Vertices.Count > 0 || o.Kind == ClothTearOp.KindRemove) && d.Tear.Operations[4].Triangles.Count > 0, "OM5: present: every operation changed the mesh");
            t.Check(d.Tear.Operations[2].Vertices.Any(v => !v.IsSplit) && d.Tear.Operations[2].Vertices.Any(v => v.IsSplit) && d.Tear.Operations[2].Triangles.Any(c => c.Action == ClothTriangleChange.Append),
                "OM5: the cut made edge vertices, split them and appended pieces");
            t.Check(d.Tear.Operations[3].Triangles.Any(c => c.Action == ClothTriangleChange.Remove) && d.Tear.Operations[3].Vertices.All(v => !v.IsSplit), "OM5: the hole made edge vertices and removed the inside");

            // The full replay, the operations applied one by one, and the session's working mesh are the same arrays and digest.
            var full = ClothTearLog.Replay(d.Tear, src, out string code, out string why);
            t.Check(full != null && code == null, "OM5: the log replays on its source (" + code + " " + why + ")");
            if (full == null) return;
            var step = new ClothTornMesh(src);
            var digests = new List<string>();
            foreach (var op in d.Tear.Operations) { t.Check(step.Apply(op) == null, "OM5: applied one by one: kind " + op.Kind); digests.Add(Convert.ToBase64String(step.ComputeDigest()).Substring(0, 8)); }
            var a1 = full.ToArrays();
            t.Check(SameArrays(a1, step.ToArrays()) && SameArrays(a1, working.ToArrays()), "OM5: the full replay equals the operations applied one by one and the session's working mesh, bit for bit");
            t.Check(full.ComputeDigest().SequenceEqual(d.Tear.Digest) && step.ComputeDigest().SequenceEqual(d.Tear.Digest), "OM5: its digest is the stored one");
            t.Check(digests.Distinct().Count() == 5, "OM5: each operation changed the digest (" + string.Join(" ", digests) + ")");
            var table = d.Tear.AddedTable();
            t.Check(DigestByHand(a1, table).SequenceEqual(d.Tear.Digest), "OM5: the digest's bytes as ruled: u32 submesh count, per submesh u32 count + indices, u32 V + (a, b, t)");
            t.Equal(GridVertices + added, a1.VertexCount, "OM5: the torn mesh has n + added vertices");

            // Numbering n, n + 1, ... in the order made; parents made before.
            bool order = true;
            for (int k = 0; k < table.Count; k++)
            {
                var p = full.ParentsOf(GridVertices + k);
                order &= p.A == table[k].A && p.B == table[k].B && Bits(p.T, table[k].T) && table[k].A < GridVertices + k && table[k].B < GridVertices + k;
            }
            t.Check(order, "OM5: added vertex n + k is entry k of the table, its parents made before it");
            t.Check(full.RootOf(GridVertices) == GridVertex(3, 3) && full.RootOf(GridVertex(2, 2)) == GridVertex(2, 2), "OM5: RootOf follows the first parents to a source vertex");

            // Added attributes: a split copies its parent bit for bit; an edge vertex is the interpolation computed here in double (normals and tangents renormalised).
            int splits = 0, edgesV = 0;
            bool splitBits = true, edgeNear = true, weightsOk = true, colourOk = true;
            int[] start = new int[a1.VertexCount];
            for (int i = 1; i < a1.VertexCount; i++) start[i] = start[i - 1] + a1.BonesPerVertex[i - 1];
            IEnumerable<(int, float)> Inf(int v) => Enumerable.Range(0, a1.BonesPerVertex[v]).Select(k => (a1.BoneIndices[start[v] + k], a1.BoneWeights[start[v] + k]));
            for (int k = 0; k < table.Count; k++)
            {
                int v = GridVertices + k, a = table[k].A, b = table[k].B;
                double tt = table[k].T;
                if (table[k].IsSplit)
                {
                    splits++;
                    for (int c = 0; c < 3; c++) splitBits &= Bits(a1.Positions[3 * v + c], a1.Positions[3 * a + c]) && Bits(a1.Normals[3 * v + c], a1.Normals[3 * a + c]);
                    for (int c = 0; c < 4; c++) splitBits &= Bits(a1.Tangents[4 * v + c], a1.Tangents[4 * a + c]) && Bits(a1.Uvs[2][4 * v + c], a1.Uvs[2][4 * a + c]) && a1.Colors[4 * v + c] == a1.Colors[4 * a + c];
                    for (int c = 0; c < 2; c++) splitBits &= Bits(a1.Uvs[0][2 * v + c], a1.Uvs[0][2 * a + c]);
                    splitBits &= Inf(v).SequenceEqual(Inf(a));
                    continue;
                }
                edgesV++;
                for (int c = 0; c < 3; c++) edgeNear &= Near(a1.Positions[3 * a + c] + (a1.Positions[3 * b + c] - (double)a1.Positions[3 * a + c]) * tt, a1.Positions[3 * v + c]);
                for (int c = 0; c < 2; c++) edgeNear &= Near(a1.Uvs[0][2 * a + c] + (a1.Uvs[0][2 * b + c] - (double)a1.Uvs[0][2 * a + c]) * tt, a1.Uvs[0][2 * v + c]);
                for (int c = 0; c < 4; c++) edgeNear &= Near(a1.Uvs[2][4 * a + c] + (a1.Uvs[2][4 * b + c] - (double)a1.Uvs[2][4 * a + c]) * tt, a1.Uvs[2][4 * v + c]);
                var nn = Enumerable.Range(0, 3).Select(c => a1.Normals[3 * a + c] + (a1.Normals[3 * b + c] - (double)a1.Normals[3 * a + c]) * tt).ToArray();
                double nl = Math.Sqrt(nn.Sum(x => x * x));
                for (int c = 0; c < 3; c++) edgeNear &= Near(nn[c] / nl, a1.Normals[3 * v + c]);
                var tg = Enumerable.Range(0, 3).Select(c => a1.Tangents[4 * a + c] + (a1.Tangents[4 * b + c] - (double)a1.Tangents[4 * a + c]) * tt).ToArray();
                double tl = Math.Sqrt(tg.Sum(x => x * x));
                for (int c = 0; c < 3; c++) edgeNear &= Near(tg[c] / tl, a1.Tangents[4 * v + c]);
                edgeNear &= Bits(a1.Tangents[4 * v + 3], a1.Tangents[4 * a + 3]);
                for (int c = 0; c < 4; c++) colourOk &= a1.Colors[4 * v + c] == (byte)Math.Round(a1.Colors[4 * a + c] + (a1.Colors[4 * b + c] - (double)a1.Colors[4 * a + c]) * tt, MidpointRounding.AwayFromZero);
                var want = MergeHere(Inf(a), Inf(b), tt);
                var got = Inf(v).ToList();
                weightsOk &= want.Count == got.Count && Enumerable.Range(0, got.Count).All(i => want[i].bone == got[i].Item1 && Near(want[i].w, got[i].Item2));
            }
            t.Info("OM5: present: " + splits + " split vertices, " + edgesV + " edge vertices");
            t.Check(splits >= 5 && edgesV >= 5, "OM5: present: splits and edge vertices (" + splits + ", " + edgesV + ")");
            t.Check(splitBits, "OM5: a split vertex has its parent's position, normal, tangent, UVs, colour and weights bit for bit");
            t.Check(edgeNear, "OM5: an edge vertex's position, UVs, normal and tangent are the (a, b, t) interpolation computed in double (<= 1e-6 relative; normal and tangent renormalised, the tangent's w of a)");
            t.Check(colourOk, "OM5: an edge vertex's colour is the rounded interpolation");
            t.Check(weightsOk, "OM5: an edge vertex's weights are its parents' merged, the four largest renormalised (<= 1e-6)");

            // Triangles: stable ids; a removed one stays dead; an appended one takes its origin's source parent; a submesh draws its live ones in id order.
            int dead = Enumerable.Range(0, full.TriangleTotal).Count(i => !full.IsAlive(i));
            int appended = full.TriangleTotal - GridTriangles;
            bool parents = true;
            foreach (var op in d.Tear.Operations)
                foreach (var c in op.Triangles)
                    if (c.Action == ClothTriangleChange.Append) parents &= full.ParentOf(c.Triangle) < GridTriangles;
            for (int i = GridTriangles; i < full.TriangleTotal; i++) parents &= full.ParentOf(i) >= 0 && full.ParentOf(i) < GridTriangles;
            t.Check(dead > 0 && appended > 0 && full.LiveTriangles == full.TriangleTotal - dead, "OM5: " + appended + " triangles appended after the source's " + GridTriangles + ", " + dead + " dead, " + full.LiveTriangles + " drawn");
            t.Check(parents, "OM5: every appended triangle has a source triangle as its parent");
            bool idOrder = true;
            for (int s = 0; s < 2; s++)
            {
                var ids = full.TriangleIds(s);
                idOrder &= ids.SequenceEqual(ids.OrderBy(x => x)) && ids.All(full.IsAlive) && ids.All(i => full.SubMeshOf(i) == s);
                var ix = full.SubMeshIndices(s);
                idOrder &= ix.Length == 3 * ids.Length && Enumerable.Range(0, ids.Length).All(q => ix[3 * q] == full.Corner(ids[q], 0) && ix[3 * q + 2] == full.Corner(ids[q], 2));
            }
            t.Check(idOrder, "OM5: each submesh draws its live triangles in id order");
            // the definition's removed triangles drop every piece of a removed parent.
            var cutPieces = d.Tear.Operations[2].Triangles.Where(c => c.Action == ClothTriangleChange.Append).Select(c => full.ParentOf(c.Triangle)).Distinct().ToList();
            var removed = new bool[GridTriangles];
            foreach (int p in cutPieces) removed[p] = true;
            int pieces = Enumerable.Range(0, full.TriangleTotal).Count(i => full.IsAlive(i) && removed[full.ParentOf(i)]);
            var kept = full.ToArrays(removed);
            t.Check(pieces > cutPieces.Count && kept.TriangleCount == full.LiveTriangles - pieces, "OM5: a removed source triangle drops all " + pieces + " of its live pieces (" + cutPieces.Count + " parents)");

            // What Apply and AppendTear refuse leaves the mesh and the drape unchanged.
            var dBefore = ClothBlobs.WriteDrape(d);
            var bad = new ClothTearOp { Kind = ClothTearOp.KindBrush };
            bad.Vertices.Add(ClothTearVertex.Split(GridVertex(0, 0)));
            bad.Triangles.Add(ClothTriangleChange.RemoveOf(full.TriangleTotal + 5));
            var w2 = full.Clone();
            t.Check(ClothEdits.AppendTear(d, bad, w2, out string bw) < 0 && bw != null && Same(dBefore, ClothBlobs.WriteDrape(d)) && SameArrays(w2.ToArrays(), a1), "OM5: an operation naming a triangle not made is refused, nothing changed (" + bw + ")");
            var deadOne = Enumerable.Range(0, full.TriangleTotal).First(i => !full.IsAlive(i));
            foreach (var (op, what) in new[]
            {
                (new ClothTearOp { Kind = 2, Triangles = { ClothTriangleChange.RemoveOf(deadOne) } }, "a dead triangle removed again"),
                (new ClothTearOp { Kind = 2, Triangles = { ClothTriangleChange.RepointOf(deadOne, 0, 1, 2) } }, "a dead triangle re-pointed"),
                (new ClothTearOp { Kind = 2, Vertices = { new ClothTearVertex(0, 1, 1.5f) } }, "t 1.5"),
                (new ClothTearOp { Kind = 2, Vertices = { new ClothTearVertex(0, 0, 0.5f) } }, "a split at t 0.5"),
                (new ClothTearOp { Kind = 2, Vertices = { new ClothTearVertex(0, a1.VertexCount, 0.5f) } }, "a parent not made"),
                (new ClothTearOp { Kind = 2, Triangles = { ClothTriangleChange.AppendOf(0, 0, 1, 2, 2) } }, "submesh 2 of 2"),
                (new ClothTearOp { Kind = 2, Triangles = { ClothTriangleChange.AppendOf(0, 0, 1, a1.VertexCount, 0) } }, "a corner not made"),
                (new ClothTearOp { Kind = 9 }, "kind 9"),
            })
                t.Check(w2.Apply(op) != null && SameArrays(w2.ToArrays(), a1), "OM5: Apply refuses " + what + " and changes nothing");
        }

        // ---------------- OS1: what holds no new section or value keeps its bytes ----------------

        static void OS1(TestRunner t)
        {
            int files = 0, drapes = 0;
            foreach (var path in new[] { DocTests_Cloth.FixturePath(t.FixturesDir), DocTests_Drape72.FixturePath(t.FixturesDir) })
            {
                if (!File.Exists(path)) { t.Check(false, "OS1: fixture " + path + " present"); continue; }
                files++;
                var file = File.ReadAllBytes(path);
                var l = SceneContainer.Load(file, InfraFixtures.LOpts());
                t.Check(l.Ok && l.Findings.Count == 0, "OS1: " + Path.GetFileName(path) + " loads with no finding (" + l + ")");
                if (!l.Ok) continue;
                var again = l.Value.ToBytes(DocTests_Cloth.FixtureOptions());
                t.Check(Same(file, again), "OS1: " + Path.GetFileName(path) + " written again byte for byte (the whole file)\n    " + DocIo.FirstDiff(file, again));
                foreach (var e in ContainerReader.Read(file).Entries.Where(x => x.Name.StartsWith("res/", StringComparison.Ordinal) && ClothBlobs.IsDrape(x.Data)))
                {
                    drapes++;
                    var d = ClothBlobs.ReadDrape(e.Data);
                    t.Check(!d.HasTear && d.TearOffsets == null && Same(e.Data, ClothBlobs.WriteDrape(d)) && Same(e.Data, V72.Write(V72.Read(e.Data))),
                        "OS1: drape " + e.Name.Substring(4, 8) + " of " + Path.GetFileName(path) + ": no tear, written to the same bytes by this writer and by 7.2's");
                }
                string sj = Text(EntryBytes(file, "scene.json"));
                t.Check(!sj.Contains("\"tearable\"") && !sj.Contains("\"tearLimit\"") && !sj.Contains("\"tearOpen\""), "OS1: " + Path.GetFileName(path) + " holds no new value");
            }
            // The drapes of the earlier tests, as this writer and 7.2's write them.
            var cases = new List<(string, ClothDrape)>
            {
                ("7.1's top drape", DocTests_Cloth.Drape()),
                ("7.1's drape of 3 vertices", DocTests_Cloth.Drape(3, 2)),
                ("7.2's drape of every section", DocTests_Drape72.Drape()),
                ("7.2's drape of 13 vertices", DocTests_Drape72.Drape(13)),
                ("7.2's drape of 3 vertices", DocTests_Drape72.Drape(3)),
                ("an empty drape", new ClothDrape(0)),
            };
            foreach (var (what, d) in cases)
            {
                var mine = ClothBlobs.WriteDrape(d);
                t.Check(Same(mine, V72.Write(V72.From(d))), "OS1: " + what + ": this writer's bytes are 7.2's writer's");
            }
            t.Info("OS1: present: " + files + " committed fixtures, " + drapes + " drape blobs in them, " + cases.Count + " drapes of the earlier tests; the real files run on both save layers (scratch, the method of 7.2's DS1)");
            t.Check(files == 2 && drapes >= 2, "OS1: present: both fixtures and their drapes (" + files + ", " + drapes + ")");

            // The values at their defaults leave no member and no byte.
            var def = DocTests_Drape72.Definition();
            var b0 = ClothBlobs.WriteDefinition(def);
            t.Check(ClothValues.SetMany(def.Values, JObject.Parse("{\"tearable\": false, \"tearLimit\": 3, \"tearOpen\": 0.1}"), "clothes:top", ClothValueScope.Part, out bool ch) == null && !ch && Same(b0, ClothBlobs.WriteDefinition(def)),
                "OS1: tearable false, tearLimit 3, tearOpen 0.1 are the defaults: the definition keeps its bytes");
            var block = DocTests_Drape72.Block();
            string j0 = block.ToJson();
            ClothEdits.SetValues(block.Parts[1], JObject.Parse("{\"tearable\": false, \"tearLimit\": 3.0, \"tearOpen\": 0.1}"), out bool ch2);
            t.Check(!ch2 && block.ToJson() == j0, "OS1: the entry given the defaults keeps its text");
            var pv = ClothValues.Part(null, null, null, "clothes:top");
            t.Check(!pv.Tearable && pv.TearLimit == 3f && pv.TearOpen == 0.1f, "OS1: the defaults as they act: not tearable, limit 3, opening 0.1");
            var d72 = ClothValues.Part(null, DocTests_Drape72.Definition().Values, null, "clothes:top");
            t.Check(d72.DoubleSided && d72.Shrink == 0.06f && !d72.Tearable, "OS1: 7.2's values act as before beside them");
        }

        // ---------------- OS2: round trip ----------------

        static void OS2(TestRunner t)
        {
            var d = TornDrape();
            var bytes = ClothBlobs.WriteDrape(d);
            var back = ClothBlobs.ReadDrape(bytes);
            t.Check(Same(bytes, ClothBlobs.WriteDrape(back)) && Same(bytes, ClothBlobs.WriteDrape(back.Clone())), "OS2: the torn drape: write -> read -> write byte-stable (and from a Clone)");
            t.Equal("1,2,3,4,5,6,9", string.Join(",", Sections(bytes).Select(s => s.id)), "OS2: sections 1-6 and the unknown 9 by ascending id");
            t.Check(back.Tear != null && back.Tear.Operations.Count == 5 && back.TearOffsets.Length == 3 * back.AddedVertices && back.Unknown.Count == 1, "OS2: the log and the added offsets read back");
            t.Check(ClothBlobs.WriteDrape(new ClothDrape(GridVertices)).Length == 12 + 12 * GridVertices && back.HasTear && !back.OffsetsOnly, "OS2: a torn drape is never version 1");
            var plain = TornDrape(false);
            var pb = ClothBlobs.WriteDrape(plain);
            t.Check(InfraFixtures.U16(pb, 4) == 2 && string.Join(",", Sections(pb).Select(s => s.id)) == "1,5,6", "OS2: a tear on an offsets-only drape: version 2 with sections 1, 5 and 6");

            // The values.
            var set = new ClothValueSet();
            t.Check(ClothValues.SetMany(set, JObject.Parse("{\"tearable\": true, \"tearLimit\": 12.5, \"tearOpen\": 0.05}"), "clothes:top", ClothValueScope.Part, out _) == null, "OS2: the three values set");
            var e = new ClothPartEntry { Part = "clothes:top", Renderer = "o_t", Ref = "a.b#1", Category = 240, Vertices = 3, Values = set };
            var blk = new CharaCloth();
            blk.Parts.Add(e);
            var f = new FindingList();
            var blk2 = CharaCloth.Parse(blk.ToJson(), f);
            t.Check(blk.ToJson() == blk2.ToJson() && f.Count == 0, "OS2: the entry with the three values: write -> read -> write equal, no finding");
            t.Equal("tearable,tearLimit,tearOpen", string.Join(",", ((JObject)blk2.ToJObject()["parts"][0]["values"]).Properties().Select(p => p.Name)), "OS2: in the table's order");
            var pv = ClothValues.Part(blk2.Parts[0].Values, null, null, "clothes:top");
            t.Check(pv.Tearable && pv.TearLimit == 12.5f && pv.TearOpen == 0.05f, "OS2: they act as read");
            var def = TornDefinition();
            var db = ClothBlobs.WriteDefinition(def);
            var dback = ClothBlobs.ReadDefinition(db);
            var pd = ClothValues.Part(new ClothValueSet(), dback.Values, dback.Layer, "clothes:top");
            t.Check(Same(db, ClothBlobs.WriteDefinition(dback)) && pd.Tearable && pd.DoubleSided, "OS2: tearable in a definition's section 4: byte-stable, acts");

            // The committed fixture of this phase.
            var sc = FixtureScene();
            var f1 = sc.ToBytes(DocTests_Cloth.FixtureOptions());
            var l = SceneContainer.Load(f1, InfraFixtures.LOpts());
            t.Check(l.Ok && l.Findings.Count == 0, "OS2: the tear scene loads with no finding (" + l + ")");
            if (!l.Ok) return;
            t.Check(Same(f1, l.Value.ToBytes(DocTests_Cloth.FixtureOptions())), "OS2: save -> load -> save byte-identical");
            var e2 = CharaOf(l.Value, CharaA).Cloth.Parts[0];
            var dl = ClothBlobs.ReadDrape(l.Value.Res.Get(e2.Drape));
            t.Check(dl.Tear != null && dl.Tear.Digest.SequenceEqual(TornDrape().Tear.Digest) && e2.Grabs.Count == 2, "OS2: its drape carries the tear, its entry the two grabs");
            var pe = ClothValues.Part(e2.Values, ClothBlobs.ReadDefinition(l.Value.Res.Get(e2.Def)).Values, null, e2.Part);
            t.Check(pe.Tearable && pe.TearLimit == 8f && pe.TearOpen == 0.03f && pe.DoubleSided, "OS2: tearable from the definition, the limit and the opening from the entry");
            int present = new[] { dl.Tear != null, dl.TearOffsets != null, pe.Tearable, e2.Values.Has("tearLimit"), e2.Values.Has("tearOpen") }.Count(x => x);
            t.Info("OS2: present: " + present + " of 5 (section 5, section 6, tearable, tearLimit, tearOpen); the fixture " + f1.Length + " bytes");
            t.Equal(5, present, "OS2: each present");
            string path = FixturePath(t.FixturesDir);
            if (!File.Exists(path)) { t.Check(false, "OS2: fixture " + path + " present"); return; }
            var fixture = File.ReadAllBytes(path);
            t.Check(Same(fixture, f1), "OS2: the committed fixture " + FixtureFile + " is what this writer writes for FixtureScene()\n    " + DocIo.FirstDiff(fixture, f1));
        }

        // ---------------- OS3: a torn drape loads to the same mesh ----------------

        static void OS3(TestRunner t)
        {
            var src = Grid();
            var d = TornDrape();
            var before = ClothTearLog.ReplayOf(d, src, out _, out _);
            var torn = CommitOffsets(d);
            var back = ClothBlobs.ReadDrape(ClothBlobs.WriteDrape(d));
            var after = ClothTearLog.ReplayOf(back, src, out string code, out string why);
            t.Check(after != null && code == null && SameArrays(before.ToArrays(), after.ToArrays()) && after.ComputeDigest().SequenceEqual(back.Tear.Digest),
                "OS3: read back, the log replays to the same vertices and triangles bit for bit, its digest equal (" + code + " " + why + ")");
            // The lead's terms (2026-11-11 02:53): an added vertex's offset IS the decoded value. (a) read back == before writing, bit for bit; (b) each decoded float within 1 ulp
            // of the committed one, the count of moved floats printed; (c) a control: a section-6 float moved by 2 ulps fails (b); (d) SetTornOffsets is a fixed point.
            var decoded = ClothTearLog.TornOffsets(d);
            t.Check(BitsAll(ClothTearLog.TornOffsets(back), decoded), "OS3 (a): the offsets over the torn mesh read back equal the drape's before writing, bit for bit (n + added)");
            int n = GridVertices, movedFloats = 0, worst = 0;
            for (int i = 0; i < torn.Length; i++)
            {
                int u = Ulps(decoded[i], torn[i]);
                if (u > 0) movedFloats++;
                worst = Math.Max(worst, u);
            }
            t.Info("OS3 (b): " + movedFloats + " of " + 3 * d.AddedVertices + " added floats decode 1 ulp from the committed ones (the largest " + worst + " ulp); the n source offsets " +
                   (BitsAll(decoded.Take(3 * n).ToArray(), torn.Take(3 * n).ToArray()) ? "exact" : "MOVED"));
            t.Check(worst <= 1 && BitsAll(decoded.Take(3 * n).ToArray(), torn.Take(3 * n).ToArray()), "OS3 (b): each decoded float within 1 ulp of the committed one, the source's exact");
            var ctl = d.Clone();
            int ci = ControlIndex(ctl, decoded);
            if (ci < 0) t.Check(false, "OS3 (c): control: no section 6 float shares a binade with its decoded offset");
            else
            {
                ctl.TearOffsets[ci] = FloatOfBits(BitsOf(ctl.TearOffsets[ci]) + 2);
                var cdec = ClothTearLog.TornOffsets(ctl);
                int cworst = Enumerable.Range(0, torn.Length).Max(i => Ulps(cdec[i], torn[i]));
                t.Check(cworst > 1, "OS3 (c): control: section 6 float " + ci + " moved by 2 ulps makes (b) fail (the largest " + cworst + " ulp)");
            }
            var again = d.Clone();
            var b1 = ClothBlobs.WriteDrape(again);
            int second = ClothEdits.SetTornOffsets(again, decoded);
            t.Check(second == 0 && Same(b1, ClothBlobs.WriteDrape(again)) && BitsAll(ClothTearLog.TornOffsets(again), decoded), "OS3 (d): SetTornOffsets on its own result moves 0 floats and writes the same bytes (" + second + ")");
            t.Info("OS3: present: a tear of " + d.Tear.Operations.Count + " operations, " + d.AddedVertices + " added vertices, " + after.LiveTriangles + " triangles drawn");

            // Another mesh: the tear is dropped with cloth.tearMismatch; the drape's n offsets stay.
            void Mismatch(ClothMeshArrays other, string what)
            {
                var r = ClothTearLog.ReplayOf(back, other, out string c, out string w);
                t.Check(r == null && c == ClothFindings.TearMismatch && back.Offsets.Length == 3 * GridVertices, "OS3: " + what + ": cloth.tearMismatch, the n offsets kept (" + w + ")");
            }
            var more = Grid();
            more.VertexCount++;
            more.Positions = more.Positions.Concat(new[] { 0f, 0f, 0f }).ToArray();
            more.Normals = more.Normals.Concat(new[] { 0f, 0f, 1f }).ToArray();
            more.Tangents = more.Tangents.Concat(new[] { 1f, 0f, 0f, 1f }).ToArray();
            more.Uvs[0] = more.Uvs[0].Concat(new[] { 0f, 0f }).ToArray();
            more.Uvs[2] = more.Uvs[2].Concat(new[] { 0f, 0f, 0f, 0f }).ToArray();
            more.Colors = more.Colors.Concat(new byte[4]).ToArray();
            more.BonesPerVertex = more.BonesPerVertex.Concat(new byte[] { 1 }).ToArray();
            more.BoneIndices = more.BoneIndices.Concat(new[] { 0 }).ToArray();
            more.BoneWeights = more.BoneWeights.Concat(new[] { 1f }).ToArray();
            Mismatch(more, "a mesh of one more vertex");
            var turned = Grid();
            var s1 = turned.SubMeshes[1];
            (s1[0], s1[1], s1[2]) = (s1[1], s1[2], s1[0]);
            Mismatch(turned, "the same counts, one triangle's corners turned (the digest)");
            var one = Grid();
            one.SubMeshes = new List<int[]> { one.SubMeshes[0].Concat(one.SubMeshes[1]).ToArray() };
            Mismatch(one, "the same triangles in one submesh");
            var kind = back.Clone();
            kind.Tear.Operations[1].Kind = 6;
            var kr = ClothTearLog.ReplayOf(kind, src, out string kc, out string kw);
            t.Check(kr == null && kc == ClothFindings.TearMismatch, "OS3: an operation of kind 6: cloth.tearMismatch (" + kw + ")");
            var untorn = ClothTearLog.ReplayOf(new ClothDrape(GridVertices), src, out string uc, out _);
            t.Check(untorn != null && uc == null && untorn.AddedVertices == 0 && untorn.LiveTriangles == GridTriangles, "OS3: a drape without a tear gives the source");
        }

        // ---------------- OS4: layout, versions, what does not read, limits ----------------

        static void OS4(TestRunner t)
        {
            var d = TornDrape(false);
            var bytes = ClothBlobs.WriteDrape(d);
            var secs = Sections(bytes);
            var p5 = secs.First(s => s.id == 5).payload;
            var p6 = secs.First(s => s.id == 6).payload;
            var log = d.Tear;
            t.Check(InfraFixtures.U16(p5, 0) == 1 && InfraFixtures.U32(p5, 2) == GridVertices && InfraFixtures.U32(p5, 6) == GridTriangles && InfraFixtures.U32(p5, 10) == 5,
                "OS4: section 5's head: u16 version 1, u32 n, u32 T, u32 operation count");
            var op0 = log.Operations[0];
            int p = 14;
            bool head = p5[p] == 1 && InfraFixtures.U32(p5, p + 1) == 1 && BitConverter.ToSingle(p5, p + 5) == 1f && InfraFixtures.U32(p5, p + 17) == 1;
            p += 21;
            head &= BitConverter.ToSingle(p5, p) == op0.Path[0] && BitConverter.ToSingle(p5, p + 4) == op0.Path[1];
            p += 12;
            head &= BitConverter.ToSingle(p5, p) == 0f && InfraFixtures.U32(p5, p + 4) == op0.Vertices.Count;
            p += 8;
            head &= InfraFixtures.U32(p5, p) == op0.Vertices[0].A && InfraFixtures.U32(p5, p + 4) == op0.Vertices[0].B && BitConverter.ToSingle(p5, p + 8) == 0f;
            p += 12 * op0.Vertices.Count;
            head &= InfraFixtures.U32(p5, p) == op0.Triangles.Count && InfraFixtures.U32(p5, p + 4) == op0.Triangles[0].Triangle && p5[p + 8] == 0 && InfraFixtures.U32(p5, p + 9) == op0.Triangles[0].C0;
            t.Check(head, "OS4: the first operation: u8 kind, u32 seed, f32 x 3 pull, u32 P + points, f32 radius, u32 V + (a, b, t), u32 C + (u32 tri, u8 action, u32 x 3 corners)");
            t.Check(p5.Skip(p5.Length - 32).SequenceEqual(log.Digest), "OS4: the digest is the last 32 bytes");
            var app = log.Operations[2].Triangles.First(c => c.Action == ClothTriangleChange.Append);
            int expected = 2 + 4 + 4 + 4 + 32 + log.Operations.Sum(o => 1 + 4 + 12 + 4 + 12 * o.PathPoints + 4 + 4 + 12 * o.Vertices.Count + 4 +
                o.Triangles.Sum(c => 5 + (c.Action == ClothTriangleChange.Remove ? 0 : 12) + (c.Action == ClothTriangleChange.Append ? 2 : 0)));
            t.Equal(expected, p5.Length, "OS4: section 5's length: head, operations (a re-point 17 bytes, a removal 5, an append 19), digest");
            t.Check(InfraFixtures.U32(p6, 0) == d.AddedVertices && p6.Length == 4 + 12 * d.AddedVertices && BitConverter.ToSingle(p6, 4) == d.TearOffsets[0], "OS4: section 6: u32 V, then f32 x 3 per added vertex");
            t.Info("OS4: present: section 5 of " + p5.Length + " bytes (" + log.Operations.Sum(o => o.Triangles.Count) + " changes, an append to submesh " + app.SubMesh + "), section 6 of " + p6.Length);

            // Another version of section 5: kept with section 6 as they are, written back; the replay answers cloth.tearMismatch.
            byte[] WithSection(byte[] b, ushort id, byte[] payload) => Rebuild(b, Sections(b).Select(s => s.id == id ? (s.id, payload) : s).ToList());
            var v2 = (byte[])p5.Clone();
            v2[0] = 2;
            var vb = WithSection(bytes, 5, v2);
            var vd = ClothBlobs.ReadDrape(vb);
            t.Check(vd.Tear == null && vd.TearKept.Count == 2 && vd.HasTear && Same(vb, ClothBlobs.WriteDrape(vd)), "OS4: a section 5 of version 2: kept with section 6, written back byte for byte");
            ClothEdits.SetFrozen(vd, new[] { 3 }, true);
            var vb2 = ClothBlobs.WriteDrape(vd);
            t.Check(Sections(vb2).First(s => s.id == 5).payload.SequenceEqual(v2) && Sections(vb2).First(s => s.id == 6).payload.SequenceEqual(p6), "OS4: and kept through an edit of the drape");
            t.Check(ClothTearLog.ReplayOf(vd, Grid(), out string vc, out string vw) == null && vc == ClothFindings.TearMismatch, "OS4: its replay answers cloth.tearMismatch (" + vw + ")");
            t.Check(ClothEdits.AppendTear(vd, new ClothTearOp { Kind = 2 }, new ClothTornMesh(Grid()), out string vw2) < 0 && vw2 != null, "OS4: a tear is not appended to it (" + vw2 + ")");
            t.Check(ClothEdits.Untear(vd.Clone(), true, Grid(), out _, out string vw3) < 0 && ClothEdits.Untear(vd, false, Grid(), out _, out _) == 0 && !vd.HasTear, "OS4: mended whole only (" + vw3 + ")");
            // An unknown kind inside version 1 reads and is written back.
            var k6 = (byte[])p5.Clone();
            k6[14] = 6;
            var kb = WithSection(bytes, 5, k6);
            var kd = ClothBlobs.ReadDrape(kb);
            t.Check(kd.Tear != null && kd.Tear.Operations[0].Kind == 6 && Same(kb, ClothBlobs.WriteDrape(kd)), "OS4: an operation of kind 6 reads, is kept and written back");

            // What does not read.
            int refused = 0;
            void Corrupt(byte[] c, string what)
            {
                var e = t.Throws<ClothBlobException>(() => ClothBlobs.ReadDrape(c), "OS4: " + what + " does not read");
                if (e != null) { refused++; t.Check(e.Code == ClothFindings.BlobCorrupt, "OS4: " + what + ": cloth.blobCorrupt"); }
            }
            byte[] P5(Action<byte[]> a) { var c = (byte[])p5.Clone(); a(c); return WithSection(bytes, 5, c); }
            int v0 = 14 + 21 + 12 + 8;   // the first operation's first new vertex
            int c0 = v0 + 12 * op0.Vertices.Count;
            Corrupt(P5(c => c[2] = (byte)(GridVertices + 1)), "a log of another n than the drape's");
            Corrupt(P5(c => Array.Copy(BitConverter.GetBytes((uint)500), 0, c, v0, 4)), "a new vertex whose parent is not made");
            Corrupt(P5(c => Array.Copy(BitConverter.GetBytes(0.5f), 0, c, v0 + 8, 4)), "a split at t 0.5");
            Corrupt(P5(c => Array.Copy(BitConverter.GetBytes(float.NaN), 0, c, v0 + 8, 4)), "a t that is NaN");
            Corrupt(P5(c => Array.Copy(BitConverter.GetBytes((uint)9999), 0, c, c0 + 4, 4)), "a change of a triangle not made");
            Corrupt(P5(c => c[c0 + 8] = 7), "a change of action 7");
            Corrupt(P5(c => Array.Copy(BitConverter.GetBytes((uint)9999), 0, c, c0 + 9, 4)), "a corner not made");
            Corrupt(P5(c => Array.Copy(BitConverter.GetBytes(float.PositiveInfinity), 0, c, 14 + 21, 4)), "an infinite path point");
            Corrupt(P5(c => Array.Copy(BitConverter.GetBytes(-1f), 0, c, 14 + 21 + 12, 4)), "a radius below 0");
            Corrupt(WithSection(bytes, 5, p5.Take(p5.Length - 1).ToArray()), "a digest a byte short");
            Corrupt(WithSection(bytes, 5, p5.Concat(new byte[] { 0 }).ToArray()), "a byte after the digest");
            Corrupt(WithSection(bytes, 6, BitConverter.GetBytes((uint)(d.AddedVertices - 1)).Concat(p6.Skip(4).Take(p6.Length - 16)).ToArray()), "section 6 of another count than the log's");
            Corrupt(WithSection(bytes, 6, p6.Take(p6.Length - 4).ToArray()), "section 6 four bytes short");
            Corrupt(Rebuild(bytes, secs.Where(s => s.id != 6).ToList()), "section 5 without section 6");
            Corrupt(Rebuild(bytes, secs.Where(s => s.id != 5).ToList()), "section 6 without section 5");
            var removeTwice = log.Clone();
            var deadId = removeTwice.Operations[4].Triangles.First(c => c.Action == ClothTriangleChange.Remove).Triangle;
            removeTwice.Operations[4].Triangles.Add(ClothTriangleChange.RemoveOf(deadId));
            var rd = d.Clone();
            rd.Tear = removeTwice;
            Corrupt(ClothBlobs.WriteDrape(rd), "a triangle removed twice");
            t.Info("OS4: present: " + refused + " tear sections that do not read");
            t.Check(refused == 16, "OS4: every one refused (" + refused + ")");

            // What the writer refuses.
            var w1 = d.Clone(); w1.Tear.Digest = new byte[31];
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w1), "OS4: a digest of 31 bytes is not written");
            var w2 = d.Clone(); w2.TearOffsets = new float[3];
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w2), "OS4: nor section 6 of another count");
            var w3 = d.Clone(); w3.TearKept.Add(new ClothSection { Id = 5, Payload = v2 });
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w3), "OS4: nor a log beside a kept one");
            var w4 = d.Clone(); w4.Unknown.Add(new ClothSection { Id = 6, Payload = new byte[0] });
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w4), "OS4: nor an unknown section of the known id 6");
            var w5 = d.Clone(); w5.Tear.Operations[0].Pull = new float[2];
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w5), "OS4: nor a pull of 2 floats");
            var w6 = d.Clone(); w6.Tear.Vertices = GridVertices + 1;
            t.Throws<ArgumentException>(() => ClothBlobs.WriteDrape(w6), "OS4: nor a log of another n");

            // The limits: a file's excess reads and is not applied (cloth.limit); an edit is refused.
            var big = new ClothDrape(GridVertices);
            var src = Grid();
            var wk = new ClothTornMesh(src);
            for (int i = 0; i < ClothTearLog.MaxOperations; i++) ClothEdits.AppendTear(big, new ClothTearOp { Kind = ClothTearOp.KindBrush }, wk, out _);
            t.Equal(ClothTearLog.MaxOperations, big.Tear.Operations.Count, "OS4: 1,024 operations appended");
            t.Check(ClothEdits.AppendTear(big, new ClothTearOp { Kind = ClothTearOp.KindBrush }, wk, out string lw) < 0 && lw.StartsWith(ClothFindings.Limit + ": "), "OS4: the 1,025th is refused with cloth.limit (" + lw + ")");
            var over = big.Clone();
            over.Tear.Operations.Add(new ClothTearOp { Kind = ClothTearOp.KindBrush });
            var ob = ClothBlobs.WriteDrape(over);
            var od = ClothBlobs.ReadDrape(ob);
            t.Check(od.Tear.Operations.Count == 1025 && Same(ob, ClothBlobs.WriteDrape(od)), "OS4: a file of 1,025 operations reads and is written back");
            t.Check(ClothTearLog.ReplayOf(od, src, out string oc, out string ow) == null && oc == ClothFindings.Limit, "OS4: its replay answers cloth.limit, the tear not applied (" + ow + ")");
            var many = new ClothTearOp { Kind = ClothTearOp.KindBrush };
            for (int i = 0; i <= GridVertices; i++) many.Vertices.Add(ClothTearVertex.Split(i % GridVertices));
            t.Check(ClothEdits.AppendTear(new ClothDrape(GridVertices), many, new ClothTornMesh(src), out string mw) < 0 && mw.StartsWith(ClothFindings.Limit), "OS4: more added vertices than n refused (" + mw + ")");
            var longPath = new ClothTearOp { Kind = ClothTearOp.KindBrush, Path = new float[3 * (ClothTearLog.MaxPathPoints + 1)] };
            t.Check(ClothEdits.AppendTear(new ClothDrape(GridVertices), longPath, new ClothTornMesh(src), out string pw) < 0 && pw.StartsWith(ClothFindings.Limit), "OS4: a path of 1,025 points refused (" + pw + ")");
            var exact = new ClothTearOp { Kind = ClothTearOp.KindBrush, Path = new float[3 * ClothTearLog.MaxPathPoints] };
            for (int i = 0; i < GridVertices; i++) exact.Vertices.Add(ClothTearVertex.Split(i));
            t.Check(ClothEdits.AppendTear(new ClothDrape(GridVertices), exact, new ClothTornMesh(src), out string ew) == 0, "OS4: n added vertices and a path of 1,024 points accepted (" + ew + ")");

            // Mending: the last operation, then all.
            var m = TornDrape(false);
            var full = ClothTearLog.ReplayOf(m, src, out _, out _);
            int left = ClothEdits.Untear(m, true, src, out var wm, out string uw);
            var four = new ClothTornMesh(src);
            for (int i = 0; i < 4; i++) four.Apply(TornDrape(false).Tear.Operations[i]);
            t.Check(left == 4 && uw == null && m.Tear.Operations.Count == 4 && m.TearOffsets.Length == 3 * m.AddedVertices && m.Tear.Digest.SequenceEqual(four.ComputeDigest()) && SameArrays(wm.ToArrays(), four.ToArrays()),
                "OS4: «Mend the last tear»: four operations left, the digest and the offsets follow (" + uw + ")");
            t.Check(Same(ClothBlobs.WriteDrape(ClothBlobs.ReadDrape(ClothBlobs.WriteDrape(m))), ClothBlobs.WriteDrape(m)), "OS4: and it writes and reads");
            t.Check(ClothEdits.Untear(m, false, src, out var w0, out _) == 0 && !m.HasTear && m.OffsetsOnly && w0.AddedVertices == 0 && InfraFixtures.U16(ClothBlobs.WriteDrape(m), 4) == 1, "OS4: «Mend all tears»: no tear, version 1 again");
        }

        static byte[] Rebuild(byte[] drape, List<(ushort id, byte[] payload)> secs)
        {
            var b = new List<byte>();
            b.AddRange(drape.Take(4));
            b.AddRange(BitConverter.GetBytes((ushort)2));
            b.AddRange(BitConverter.GetBytes((ushort)secs.Count));
            b.AddRange(drape.Skip(8).Take(4));
            foreach (var (id, payload) in secs)
            {
                b.AddRange(BitConverter.GetBytes(id));
                b.AddRange(BitConverter.GetBytes((uint)payload.Length));
                b.AddRange(payload);
            }
            return b.ToArray();
        }

        // ---------------- OS6: 7.2's reader and both orders ----------------

        static void OS6(TestRunner t)
        {
            var src = Grid();
            var d = TornDrape();
            var bytes = ClothBlobs.WriteDrape(d);
            var r72 = V72.Read(bytes);
            t.Check(string.Join(",", r72.Unknown.Select(u => u.id)) == "5,6,9" && Same(bytes, V72.Write(r72)), "OS6: 7.2's reader keeps sections 5, 6 (and 9) as unknown ones and writes the drape back byte for byte");
            t.Info("OS6: present: sections " + string.Join(",", Sections(bytes).Select(s => s.id)) + " read by 7.2's code (" + bytes.Length + " bytes)");
            // A 7.2 drag: section 1 rewritten, every other section kept.
            for (int i = 0; i < r72.Offsets.Length; i++) r72.Offsets[i] += 0.0625f * ((i % 5) - 2);
            var dragged = V72.Write(r72);
            var back = ClothBlobs.ReadDrape(dragged);
            t.Check(back.Tear != null && Same(Sections(dragged).First(s => s.id == 5).payload, Sections(bytes).First(s => s.id == 5).payload) && BitsAll(back.TearOffsets, d.TearOffsets),
                "OS6: back in this reader, the tear and the added vertices' section 6 are as before");
            var torn = ClothTearLog.TornOffsets(back);
            var table = back.Tear.AddedTable();
            bool follow = true, moved = false;
            for (int k = 0; k < table.Count; k++)
                for (int c = 0; c < 3; c++)
                {
                    var v = table[k];
                    float parent = ClothTearLog.Lerp(torn[3 * v.A + c], torn[3 * v.B + c], v.T, v.IsSplit);
                    follow &= Bits(torn[3 * (GridVertices + k) + c], ClothTearLog.FromRelative(parent, back.TearOffsets[3 * k + c]));
                    moved |= !Bits(torn[3 * (GridVertices + k) + c], CommitOffsets(d)[3 * (GridVertices + k) + c]);
                }
            t.Check(follow && moved, "OS6: the added vertices follow their parents' new offsets (their section 6 values kept)");
            var rep = ClothTearLog.ReplayOf(back, src, out string code, out string why);
            t.Check(rep != null && code == null, "OS6: the log still replays (its digest is of the topology) (" + code + " " + why + ")");
            t.Check(BitsAll(back.Offsets, r72.Offsets), "OS6: and section 1 is the 7.2 drag's");
        }

        // ---------------- OS7: everything together ----------------

        static void OS7(TestRunner t)
        {
            var d = TornDrape();
            var def = TornDefinition();
            var res = new ResStore();
            var key = TornKey;
            var e = new ClothPartEntry { Part = key.Part, Renderer = key.Renderer, Ref = key.Ref, Category = key.Category, Vertices = key.Vertices };
            ClothEdits.StoreDefinition(e, def, res);
            ClothEdits.StoreDrape(e, d, res);
            var db = res.Get(e.Drape);
            var fb = res.Get(e.Def);
            var d2 = ClothBlobs.ReadDrape(db);
            var f2 = ClothBlobs.ReadDefinition(fb);
            t.Check(Same(db, ClothBlobs.WriteDrape(d2)) && Same(fb, ClothBlobs.WriteDefinition(f2)), "OS7: the drape (tear, frozen, weights, added bones, section 9) and the definition (removed triangles, double-sided, tearable): write, read, write equal");
            int present = new[] { d2.Tear != null, d2.FrozenCount > 0, d2.HasWeights, d2.AddedBones.Count > 0, d2.Unknown.Count > 0, f2.RemovedCount > 0, ClothValues.Part(null, f2.Values, null, key.Part).DoubleSided }.Count(x => x);
            t.Info("OS7: present: " + present + " of 7 (tear, frozen, weights, added bones, unknown section, removed triangles, double-sided)");
            t.Equal(7, present, "OS7: each present");

            // Derived over the torn mesh: frozen bits from parent a, weights split-copied or merged.
            var fz = ClothTearLog.TornFrozen(d2);
            var table = d2.Tear.AddedTable();
            int n = GridVertices;
            bool frozenOk = fz.Length == n + table.Count && Enumerable.Range(0, n).All(i => fz[i] == d2.IsFrozen(i)) && Enumerable.Range(0, table.Count).All(k => fz[n + k] == fz[table[k].A]);
            int frozenAdded = Enumerable.Range(0, table.Count).Count(k => fz[n + k]);
            t.Check(frozenOk, "OS7: an added vertex's frozen bit is its parent a's (" + frozenAdded + " added vertices frozen)");
            t.Check(ClothTearLog.TornWeights(d2, out var bones, out var weights) && bones.Length == 4 * (n + table.Count), "OS7: the re-painted weights over the torn mesh");
            bool wOk = true;
            for (int k = 0; k < table.Count; k++)
            {
                var v = table[k];
                int at = 4 * (n + k);
                if (v.IsSplit)
                {
                    for (int j = 0; j < 4; j++) wOk &= bones[at + j] == bones[4 * v.A + j] && Bits(weights[at + j], weights[4 * v.A + j]);
                    continue;
                }
                var want = MergeHere(Enumerable.Range(0, 4).Select(j => ((int)bones[4 * v.A + j], weights[4 * v.A + j])), Enumerable.Range(0, 4).Select(j => ((int)bones[4 * v.B + j], weights[4 * v.B + j])), v.T);
                for (int j = 0; j < 4; j++)
                {
                    if (j < want.Count) wOk &= bones[at + j] == want[j].bone && Near(want[j].w, weights[at + j]);
                    else wOk &= bones[at + j] == 0 && weights[at + j] == 0f;
                }
                double sum = 0;
                for (int j = 0; j < 4; j++) sum += weights[at + j];
                wOk &= Math.Abs(sum - 1) <= 1e-6;
            }
            t.Check(wOk, "OS7: a split vertex's weights are its parent's bit for bit; an edge vertex's are its parents' merged and renormalised to four (<= 1e-6)");
            // A scene holding it: save, load, save.
            var s = InfraFixtures.SmallScene(1, 0);
            var c = new CharaCloth();
            c.Parts.Add(e);
            foreach (var name in c.ResNames()) ClothBlobs.AddTo(s.Res, res.Get(name));
            ((CharaNodeState)s.Scene.Nodes[0].State).Cloth = c;
            var file = s.ToBytes(InfraFixtures.Opts());
            var l = SceneContainer.Load(file, InfraFixtures.LOpts());
            t.Check(l.Ok && Same(file, l.Value.ToBytes(InfraFixtures.Opts())) && Same(l.Value.Res.Get(e.Drape), db), "OS7: a scene holding them: save -> load -> save byte-identical, the drape blob the same");
        }

        // ---------------- 7.2's drape reader and writer, as they were at 6cd0c5b7 (ClothBlobs.ReadDrape / WriteDrape), kept for OS1 and OS6 ----------------

        sealed class D72
        {
            public int Vertices;
            public float[] Offsets;
            public bool[] Frozen;
            public ushort[] Bi;
            public float[] Bw;
            public List<(string path, float[] pose)> Bones = new List<(string, float[])>();
            public List<(ushort id, byte[] payload)> Unknown = new List<(ushort, byte[])>();
        }

        static class V72
        {
            static readonly UTF8Encoding Strict = new UTF8Encoding(false, true);

            public static D72 From(ClothDrape d) => new D72
            {
                Vertices = d.Vertices,
                Offsets = (float[])d.Offsets.Clone(),
                Frozen = (bool[])d.Frozen?.Clone(),
                Bi = (ushort[])d.BoneIndices?.Clone(),
                Bw = (float[])d.BoneWeights?.Clone(),
                Bones = d.AddedBones.Select(b => (b.Path, (float[])b.BindPose.Clone())).ToList(),
                Unknown = d.Unknown.Select(u => (u.Id, (byte[])u.Payload.Clone())).ToList(),
            };

            static bool FrozenDefault(D72 d) => d.Frozen == null || Array.IndexOf(d.Frozen, true) < 0;

            public static byte[] Write(D72 d)
            {
                var o = new MemoryStream();
                var w = new BinaryWriter(o);
                bool offsetsOnly = FrozenDefault(d) && d.Bi == null && d.Bw == null && d.Bones.Count == 0 && d.Unknown.Count == 0;
                if (offsetsOnly)
                {
                    w.Write(Encoding.ASCII.GetBytes("HNCS"));
                    w.Write((ushort)1);
                    w.Write((ushort)0);
                    w.Write((uint)d.Vertices);
                    foreach (var f in d.Offsets) w.Write(f);
                    w.Flush();
                    return o.ToArray();
                }
                var secs = new List<(ushort id, byte[] payload)>();
                var s1 = new MemoryStream();
                var w1 = new BinaryWriter(s1);
                foreach (var f in d.Offsets) w1.Write(f);
                w1.Flush();
                secs.Add((1, s1.ToArray()));
                if (!FrozenDefault(d))
                {
                    var bits = new byte[(d.Frozen.Length + 7) / 8];
                    for (int i = 0; i < d.Frozen.Length; i++) if (d.Frozen[i]) bits[i >> 3] |= (byte)(1 << (i & 7));
                    secs.Add((2, bits));
                }
                if (d.Bi != null || d.Bw != null)
                {
                    var s3 = new MemoryStream();
                    var w3 = new BinaryWriter(s3);
                    for (int v = 0; v < d.Vertices; v++)
                    {
                        for (int j = 0; j < 4; j++) w3.Write(d.Bi[4 * v + j]);
                        for (int j = 0; j < 4; j++) w3.Write(d.Bw[4 * v + j]);
                    }
                    w3.Flush();
                    secs.Add((3, s3.ToArray()));
                }
                if (d.Bones.Count > 0)
                {
                    var s4 = new MemoryStream();
                    var w4 = new BinaryWriter(s4);
                    w4.Write((uint)d.Bones.Count);
                    foreach (var (path, pose) in d.Bones)
                    {
                        var pb = Strict.GetBytes(path);
                        w4.Write((uint)pb.Length);
                        w4.Write(pb);
                        foreach (var f in pose) w4.Write(f);
                    }
                    w4.Flush();
                    secs.Add((4, s4.ToArray()));
                }
                foreach (var u in d.Unknown)
                {
                    if (u.id >= 1 && u.id <= 4) throw new ArgumentException("an unknown section of a known id " + u.id);
                    secs.Add(u);
                }
                secs = secs.OrderBy(s => s.id).ToList();
                w.Write(Encoding.ASCII.GetBytes("HNCS"));
                w.Write((ushort)2);
                w.Write((ushort)secs.Count);
                w.Write((uint)d.Vertices);
                foreach (var (id, payload) in secs)
                {
                    w.Write(id);
                    w.Write((uint)payload.Length);
                    w.Write(payload);
                }
                w.Flush();
                return o.ToArray();
            }

            public static D72 Read(byte[] b)
            {
                if (b.Length < 12 || b[0] != 'H' || b[1] != 'N' || b[2] != 'C' || b[3] != 'S') throw new ClothBlobException("not a drape");
                int version = InfraFixtures.U16(b, 4);
                int n = (int)InfraFixtures.U32(b, 8);
                var d = new D72 { Vertices = n };
                if (version == 1)
                {
                    if (InfraFixtures.U16(b, 6) != 0 || b.Length != 12 + 12L * n) throw new ClothBlobException("a version 1 of another length");
                    d.Offsets = Enumerable.Range(0, 3 * n).Select(i => BitConverter.ToSingle(b, 12 + 4 * i)).ToArray();
                    return d;
                }
                if (version != 2) throw new ClothBlobException("drape version " + version);
                int count = InfraFixtures.U16(b, 6), p = 12, last = -1;
                for (int i = 0; i < count; i++)
                {
                    ushort id = InfraFixtures.U16(b, p);
                    int len = (int)InfraFixtures.U32(b, p + 2);
                    if (id <= last || p + 6 + len > b.Length) throw new ClothBlobException("a section out of order or past the end");
                    last = id;
                    var pl = b.Skip(p + 6).Take(len).ToArray();
                    p += 6 + len;
                    switch (id)
                    {
                        case 1:
                            if (pl.Length != 12 * n) throw new ClothBlobException("offsets of another count");
                            d.Offsets = Enumerable.Range(0, 3 * n).Select(k => BitConverter.ToSingle(pl, 4 * k)).ToArray();
                            break;
                        case 2:
                            if (pl.Length != (n + 7) / 8) throw new ClothBlobException("frozen of another count");
                            d.Frozen = Enumerable.Range(0, n).Select(k => (pl[k >> 3] & (1 << (k & 7))) != 0).ToArray();
                            break;
                        case 3:
                            if (pl.Length != 24 * n) throw new ClothBlobException("weights of another count");
                            d.Bi = new ushort[4 * n];
                            d.Bw = new float[4 * n];
                            for (int v = 0; v < n; v++)
                            {
                                for (int j = 0; j < 4; j++) d.Bi[4 * v + j] = InfraFixtures.U16(pl, 24 * v + 2 * j);
                                for (int j = 0; j < 4; j++) d.Bw[4 * v + j] = BitConverter.ToSingle(pl, 24 * v + 8 + 4 * j);
                            }
                            break;
                        case 4:
                        {
                            int nb = (int)InfraFixtures.U32(pl, 0), q = 4;
                            for (int k = 0; k < nb; k++)
                            {
                                int pl2 = (int)InfraFixtures.U32(pl, q);
                                string path = Strict.GetString(pl, q + 4, pl2);
                                q += 4 + pl2;
                                d.Bones.Add((path, Enumerable.Range(0, 16).Select(z => BitConverter.ToSingle(pl, q + 4 * z)).ToArray()));
                                q += 64;
                            }
                            if (q != pl.Length) throw new ClothBlobException("bytes after the last added bone");
                            break;
                        }
                        default:
                            d.Unknown.Add((id, pl));
                            break;
                    }
                }
                if (p != b.Length) throw new ClothBlobException("bytes after the last section");
                if (d.Offsets == null) throw new ClothBlobException("a version 2 without offsets");
                return d;
            }
        }
    }
}
