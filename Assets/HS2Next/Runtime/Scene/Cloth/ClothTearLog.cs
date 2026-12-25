// The tear log of a drape and its replay on plain arrays, Unity-free. A tear is stored as the operations that
// made it, each resolved: the render vertices it added, each as (a, b, t) on an edge of earlier vertices (a split: b = a, t = 0), and the changes it made to the triangle list
// (re-point, remove, append). Replaying the operations on the source mesh's arrays gives the torn arrays bit for bit, so a load shows the mesh the user tore; the replay searches nothing.
//   Vertices: the source's n, then the added ones in the order made (n, n + 1, ...). A split vertex copies every attribute of a bit for bit; an edge vertex takes the rule of the cut
//  : position and UVs lerped in double from the stored float t, normal lerped and normalised, tangent xyz lerped and normalised with the w of a,
//   colours lerped and rounded, weights merged (both ends' influences scaled by 1 - t and t, summed per bone, the four largest renormalised; ties: the lower bone).
//   Triangles: stable ids. The source's T triangles over all submeshes in submesh order, then the appended ones in the order made; a removed triangle keeps its id and is dead,
//   nothing shifts; a submesh draws its live triangles in id order. Each triangle has a source parent: its own id for a source triangle, the parent of the triangle it came from
//   for an appended one (action 2's `tri`), so the definition's removed triangles (HNCG section 5) still apply to every piece of a removed triangle.
//   Digest: SHA-256 of u32 submesh count, then per submesh u32 index count and its indices (u32), then u32 V and the (a, b, t) table (u32 a, u32 b, f32 t); a log whose digest is
//   not that of its replay on a mesh is a tear made on another mesh (cloth.tearMismatch).
// One arithmetic: the runtime builds the torn mesh after every operation by applying that operation with ClothTornMesh.Apply, the code a load's replay runs, so the session and the
// load give the same bits by construction. The drape's offsets of the added vertices (section 6) are relative to the offset their parents give, so they follow their parents when
// another writer rewrites section 1; an added vertex's frozen bit is its parent a's, its re-painted weights the merge of its parents'.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using HS2Next.Save;

namespace HS2Next.Scenes.Cloth
{
    /// <summary>A render vertex an operation added: the bind-space interpolation (1 - t) · a + t · b of vertices made before it (a split: b = a, t = 0).</summary>
    public struct ClothTearVertex
    {
        public int A, B;
        public float T;

        public ClothTearVertex(int a, int b, float t)
        {
            A = a;
            B = b;
            T = t;
        }

        /// <summary>A copy of vertex <paramref name="a"/> (a split).</summary>
        public static ClothTearVertex Split(int a) => new ClothTearVertex(a, a, 0f);

        public bool IsSplit => A == B;
    }

    /// <summary>One change of the triangle list: re-point a triangle's corners, remove it, or append one (whose `Triangle` names the triangle it came from).</summary>
    public sealed class ClothTriangleChange
    {
        public const byte Repoint = 0, Remove = 1, Append = 2;

        /// <summary>A stable triangle id (the source's T, then the appended ones in the order made). For <see cref="Append"/>: the triangle the new one came from.</summary>
        public int Triangle;
        public byte Action;
        /// <summary>The corners (<see cref="Repoint"/>, <see cref="Append"/>).</summary>
        public int C0, C1, C2;
        /// <summary>The submesh of an appended triangle.</summary>
        public int SubMesh;

        public static ClothTriangleChange RepointOf(int triangle, int c0, int c1, int c2) => new ClothTriangleChange { Triangle = triangle, Action = Repoint, C0 = c0, C1 = c1, C2 = c2 };
        public static ClothTriangleChange RemoveOf(int triangle) => new ClothTriangleChange { Triangle = triangle, Action = Remove };
        public static ClothTriangleChange AppendOf(int from, int c0, int c1, int c2, int subMesh) =>
            new ClothTriangleChange { Triangle = from, Action = Append, C0 = c0, C1 = c1, C2 = c2, SubMesh = subMesh };

        public ClothTriangleChange Clone() => (ClothTriangleChange)MemberwiseClone();
    }

    /// <summary>One resolved tear operation: its kind, seed, pull, path and radius (what 7.3a's look reads), the vertices it added and its triangle changes.</summary>
    public sealed class ClothTearOp
    {
        public const byte KindStretch = 1, KindBrush = 2, KindCut = 3, KindHole = 4, KindRemove = 5;

        /// <summary>A kind this version replays (1-5); another kind is kept and stops a replay (cloth.tearMismatch).</summary>
        public static bool IsKnownKind(byte kind) => kind >= KindStretch && kind <= KindRemove;

        public byte Kind;
        /// <summary>1 + the operation's index unless the caller gave one (0 here: <see cref="ClothEdits.AppendTear"/> sets it).</summary>
        public uint Seed;
        /// <summary>The pull direction at the split, bind space (3 floats; zero for cuts, holes and removals).</summary>
        public float[] Pull = new float[3];
        /// <summary>The path, bind space, 3 floats a point: a stroke's points, a hole's centre, a stretch tear's split positions.</summary>
        public float[] Path = Array.Empty<float>();
        /// <summary>A hole's radius; 0 otherwise.</summary>
        public float Radius;
        public List<ClothTearVertex> Vertices = new List<ClothTearVertex>();
        public List<ClothTriangleChange> Triangles = new List<ClothTriangleChange>();
        /// <summary>(7.3a, `HNCS` section 7) The operation's group: 0 = a group of its own (one user operation); the operations of one «Quick tear» click share one id.
        /// Never read by the replay.</summary>
        public uint Group;
        /// <summary>(7.3a, section 7) <see cref="FlagRagged"/>, <see cref="FlagFlaps"/>, <see cref="FlagRunning"/>, <see cref="FlagDamage"/>, <see cref="FlagPiece"/>; other
        /// bits are kept as read. Never read by the replay.</summary>
        public byte Flags;

        /// <summary>(7.3a) Section 7's flag bits: the ragged term (8.1), flaps (8.4), the running key (8.3), from a damage set, a torn-away piece's removal (9.7).</summary>
        public const byte FlagRagged = 1, FlagFlaps = 2, FlagRunning = 4, FlagDamage = 8, FlagPiece = 16;

        public int PathPoints => Path == null ? 0 : Path.Length / 3;

        /// <summary>(7.3a) True when the operation carries a group or a flag (section 7 is written for its log).</summary>
        public bool HasTags => Group != 0 || Flags != 0;

        public ClothTearOp Clone() => new ClothTearOp
        {
            Kind = Kind,
            Seed = Seed,
            Pull = (float[])Pull?.Clone(),
            Path = (float[])Path?.Clone(),
            Radius = Radius,
            Vertices = new List<ClothTearVertex>(Vertices),
            Triangles = Triangles.ConvertAll(c => c.Clone()),
            Group = Group,
            Flags = Flags,
        };
    }

    /// <summary>A drape's tear log (`HNCS` section 5, version 1).</summary>
    public sealed class ClothTearLog
    {
        /// <summary>The section's version this reader replays; another is kept and written back (ClothDrape.TearKept) and stops a replay (cloth.tearMismatch).</summary>
        public const ushort Version = 1;
        /// <summary>Tear operations of one drape; path points of one operation. Added vertices: at most the source's n.</summary>
        public const int MaxOperations = 1024, MaxPathPoints = 1024;
        public const int DigestBytes = 32;

        /// <summary>The source mesh's render vertices (the drape's n) and triangles over all submeshes in submesh order.</summary>
        public int Vertices, Triangles;
        public List<ClothTearOp> Operations = new List<ClothTearOp>();
        /// <summary>SHA-256 of the topology the log gives (32 bytes).</summary>
        public byte[] Digest = new byte[DigestBytes];

        /// <summary>The render vertices the operations added, together.</summary>
        public int AddedVertices
        {
            get
            {
                int v = 0;
                foreach (var o in Operations) v += o.Vertices.Count;
                return v;
            }
        }

        /// <summary>The added vertices' parents and parameters, in the order made (vertex n + k is entry k).</summary>
        public List<ClothTearVertex> AddedTable()
        {
            var l = new List<ClothTearVertex>(AddedVertices);
            foreach (var o in Operations) l.AddRange(o.Vertices);
            return l;
        }

        /// <summary>The limit the log breaks (a text naming cloth.limit), or null.</summary>
        public string LimitProblem()
        {
            if (Operations.Count > MaxOperations) return ClothFindings.Limit + ": more than " + MaxOperations + " tear operations";
            if (AddedVertices > Vertices) return ClothFindings.Limit + ": the tears added " + AddedVertices + " vertices to a garment of " + Vertices + " (at most doubled)";
            foreach (var o in Operations) if (o.PathPoints > MaxPathPoints) return ClothFindings.Limit + ": an operation's path holds more than " + MaxPathPoints + " points";
            return null;
        }

        public ClothTearLog Clone() => new ClothTearLog
        {
            Vertices = Vertices,
            Triangles = Triangles,
            Operations = Operations.ConvertAll(o => o.Clone()),
            Digest = (byte[])Digest?.Clone(),
        };

        // ---------- (7.3a) groups (section 7) ----------

        /// <summary>(7.3a) The version of `HNCS` section 7 (groups and flags) this reader reads; another is kept and written back.</summary>
        public const ushort TagsVersion = 1;

        /// <summary>(7.3a) True when an operation carries a group or a flag: the drape then writes section 7.</summary>
        public bool HasTags => Operations.Exists(o => o.HasTags);

        /// <summary>(7.3a) A group id no operation holds yet: 1 + the largest held (1 for none).</summary>
        public uint NextGroup()
        {
            uint g = 0;
            foreach (var o in Operations) if (o.Group > g) g = o.Group;
            return g + 1;
        }

        /// <summary>(7.3a) The operations of the group of operation <paramref name="op"/>, ascending: itself alone when its group is 0 (an operation of a 7.3 / 73f log, or a
        /// gesture's own), else every operation holding the same group id.</summary>
        public List<int> GroupOf(int op)
        {
            if (op < 0 || op >= Operations.Count) throw new ArgumentOutOfRangeException(nameof(op));
            uint g = Operations[op].Group;
            if (g == 0) return new List<int> { op };
            var l = new List<int>();
            for (int i = 0; i < Operations.Count; i++) if (Operations[i].Group == g) l.Add(i);
            return l;
        }

        /// <summary>(7.3a) The operations of the last operation's group («Mend the last tear», 9.6); empty for an empty log.</summary>
        public List<int> LastGroup() => Operations.Count == 0 ? new List<int>() : GroupOf(Operations.Count - 1);

        /// <summary>(7.3a) The last operation's group id (0: an operation of its own, or an empty log): the small holes of that group go with «Mend the last tear»
        /// (ClothLooks.RemoveHolesOfGroup). Read it before ClothEdits.Untear.</summary>
        public uint LastGroupId() => Operations.Count == 0 ? 0u : Operations[Operations.Count - 1].Group;

        /// <summary>(7.3a) Every operation of the groups of <paramref name="ops"/> (each once, ascending).</summary>
        public List<int> GroupsOf(IEnumerable<int> ops)
        {
            var set = new SortedSet<int>();
            foreach (int op in ops ?? Enumerable.Empty<int>()) foreach (int k in GroupOf(op)) set.Add(k);
            return set.ToList();
        }

        /// <summary>(7.3a) The user operations the log holds: its distinct groups, an operation of group 0 counting as one.</summary>
        public int GroupCount
        {
            get
            {
                var seen = new HashSet<uint>();
                int n = 0;
                foreach (var o in Operations) if (o.Group == 0 || seen.Add(o.Group)) n++;
                return n;
            }
        }

        // ---------- (7.3a) taking operations out: the closure and the renumbering ----------

        /// <summary>
        /// (7.3a) Which operations go when <paramref name="ops"/> go (9.5's closure, in log order): an operation goes when it is asked for, or when it depends on one that goes.
        /// Operation j depends on an earlier operation i when one of j's new vertices has a parent (a or b) that i added, one of j's triangle changes names a triangle (re-point,
        /// remove, or the one an appended triangle came from) that i appended, re-pointed or removed, or one of j's corners (re-point, append) is a vertex i added. The last
        /// clause is S's addition to 9.5's two: a kept operation may name only what is still made, so the result is always a log that replays. Per operation true when it
        /// goes; <paramref name="dependents"/> counts those that go only by dependence. An index outside the log throws.
        /// </summary>
        public bool[] Closure(IEnumerable<int> ops, out int dependents)
        {
            int m = Operations.Count, n = Vertices;
            var gone = new bool[m];
            foreach (int i in ops ?? Enumerable.Empty<int>())
            {
                if (i < 0 || i >= m) throw new ArgumentOutOfRangeException(nameof(ops), "operation " + i + " of " + m);
                gone[i] = true;
            }
            dependents = 0;
            var vertexOp = new List<int>();
            var triOps = new Dictionary<int, List<int>>();
            int total = Triangles;
            for (int j = 0; j < m; j++)
            {
                var op = Operations[j];
                int baseV = n + vertexOp.Count, baseT = total;
                bool VertexGone(int v) => v >= n && v < baseV && gone[vertexOp[v - n]];
                bool TriangleGone(int t)
                {
                    if (t >= baseT || !triOps.TryGetValue(t, out var l)) return false;
                    foreach (int i in l) if (gone[i]) return true;
                    return false;
                }
                if (!gone[j])
                {
                    bool dep = false;
                    foreach (var v in op.Vertices) if (VertexGone(v.A) || VertexGone(v.B)) { dep = true; break; }
                    if (!dep)
                        foreach (var c in op.Triangles)
                        {
                            if (TriangleGone(c.Triangle)) { dep = true; break; }
                            if (c.Action != ClothTriangleChange.Remove && (VertexGone(c.C0) || VertexGone(c.C1) || VertexGone(c.C2))) { dep = true; break; }
                        }
                    if (dep) { gone[j] = true; dependents++; }
                }
                foreach (var _ in op.Vertices) vertexOp.Add(j);
                foreach (var c in op.Triangles)
                {
                    int t = c.Action == ClothTriangleChange.Append ? total++ : c.Triangle;
                    if (!triOps.TryGetValue(t, out var l)) triOps[t] = l = new List<int>();
                    if (l.Count == 0 || l[l.Count - 1] != j) l.Add(j);
                }
            }
            return gone;
        }

        /// <summary>
        /// (7.3a) The log without <paramref name="ops"/> and the operations that depend on them (<see cref="Closure"/>): the kept operations in their order with their resolved
        /// results, seeds, groups and flags kept and their indices renumbered (an added vertex n + k and an appended triangle T + k count on over the kept ones only), replayed on
        /// <paramref name="source"/> for the digest; <paramref name="working"/> is that replay. <paramref name="removed"/> lists the operations taken out (ascending),
        /// <paramref name="dependents"/> how many of them went only by dependence, <paramref name="keptVertices"/> per added vertex of this log whether it stays (for section 6).
        /// Null with <paramref name="code"/> cloth.tearMismatch and <paramref name="why"/> when the source is not the mesh the log was made on. With every operation removed the
        /// log holds none (the caller clears the tear). This log is not changed.
        /// </summary>
        public ClothTearLog RemoveOps(IEnumerable<int> ops, ClothMeshArrays source, out ClothTornMesh working, out int[] removed, out int dependents, out bool[] keptVertices,
            out string code, out string why)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            working = null;
            code = why = null;
            var gone = Closure(ops, out dependents);
            var rl = new List<int>();
            for (int i = 0; i < gone.Length; i++) if (gone[i]) rl.Add(i);
            removed = rl.ToArray();
            keptVertices = new bool[AddedVertices];
            if (Vertices != source.VertexCount || Triangles != source.TriangleCount)
            {
                code = ClothFindings.TearMismatch;
                why = "the garment's mesh is not the one torn (" + source.VertexCount + " vertices and " + source.TriangleCount + " triangles, the tear was made on " + Vertices + " and " + Triangles + ")";
                return null;
            }
            int n = Vertices;
            var vmap = new List<int>();
            var tmap = new Dictionary<int, int>();
            int nextV = n, nextT = Triangles, total = Triangles, k = 0;
            var log = new ClothTearLog { Vertices = Vertices, Triangles = Triangles };
            int V(int v) => v < n ? v : vmap[v - n];
            int T(int t) => t < Triangles ? t : tmap[t];
            for (int j = 0; j < Operations.Count; j++)
            {
                var op = Operations[j];
                if (gone[j])
                {
                    foreach (var _ in op.Vertices) { vmap.Add(-1); k++; }
                    foreach (var c in op.Triangles) if (c.Action == ClothTriangleChange.Append) total++;
                    continue;
                }
                var o = op.Clone();
                o.Vertices = new List<ClothTearVertex>(op.Vertices.Count);
                foreach (var v in op.Vertices)
                {
                    o.Vertices.Add(new ClothTearVertex(V(v.A), V(v.B), v.T));
                    vmap.Add(nextV++);
                    keptVertices[k++] = true;
                }
                o.Triangles = new List<ClothTriangleChange>(op.Triangles.Count);
                foreach (var c in op.Triangles)
                {
                    var d = c.Clone();
                    d.Triangle = T(c.Triangle);
                    if (c.Action != ClothTriangleChange.Remove) { d.C0 = V(c.C0); d.C1 = V(c.C1); d.C2 = V(c.C2); }
                    if (c.Action == ClothTriangleChange.Append) tmap[total++] = nextT++;
                    o.Triangles.Add(d);
                }
                log.Operations.Add(o);
            }
            var m = new ClothTornMesh(source);
            for (int i = 0; i < log.Operations.Count; i++)
            {
                string w = m.Apply(log.Operations[i]);
                if (w != null) { code = ClothFindings.TearMismatch; why = "operation " + i + " after the removal: " + w; return null; }
            }
            log.Digest = m.ComputeDigest();
            working = m;
            return log;
        }

        /// <summary>
        /// The torn mesh of the log on <paramref name="source"/>: the operations applied one by one (ClothTornMesh.Apply) and the digest compared. Null with
        /// <paramref name="code"/> and <paramref name="why"/> when it does not replay: cloth.limit (a log over the limits, kept and not applied), cloth.tearMismatch (the
        /// source is not the mesh the log was made on: n, T, a submesh, the digest; or an operation of a kind this version does not know). A null log gives the untorn mesh.
        /// </summary>
        public static ClothTornMesh Replay(ClothTearLog log, ClothMeshArrays source, out string code, out string why)
        {
            code = why = null;
            var m = new ClothTornMesh(source);
            if (log == null) return m;
            string lim = log.LimitProblem();
            if (lim != null) { code = ClothFindings.Limit; why = lim.Substring(ClothFindings.Limit.Length + 2) + "; the tear is not applied"; return null; }
            if (log.Vertices != source.VertexCount || log.Triangles != source.TriangleCount)
            {
                code = ClothFindings.TearMismatch;
                why = "the garment's mesh is not the one torn (" + source.VertexCount + " vertices and " + source.TriangleCount + " triangles, the tear was made on " + log.Vertices + " and " + log.Triangles + ")";
                return null;
            }
            for (int i = 0; i < log.Operations.Count; i++)
            {
                string w = m.Apply(log.Operations[i]);
                if (w != null) { code = ClothFindings.TearMismatch; why = "operation " + i + ": " + w; return null; }
            }
            var d = m.ComputeDigest();
            if (log.Digest == null || !d.SequenceEqual(log.Digest)) { code = ClothFindings.TearMismatch; why = "the garment's mesh is not the one torn (the topology's digest differs)"; return null; }
            return m;
        }

        /// <summary>
        /// The torn mesh of a drape on <paramref name="source"/> (what the load and a rebuild use): the untorn source for a drape without a tear (or none), <see cref="Replay"/> of its
        /// log, and null with cloth.tearMismatch for a kept log of another version. On null the garment shows untorn and the drape's n offsets act.
        /// </summary>
        public static ClothTornMesh ReplayOf(ClothDrape d, ClothMeshArrays source, out string code, out string why)
        {
            code = why = null;
            if (d == null || !d.HasTear) return new ClothTornMesh(source);
            if (d.Tear == null)
            {
                code = ClothFindings.TearMismatch;
                why = "the tear was made by a newer version (its log's version " + KeptVersion(d) + "); the garment shows untorn and the tear is kept";
                return null;
            }
            return Replay(d.Tear, source, out code, out why);
        }

        static string KeptVersion(ClothDrape d)
        {
            foreach (var k in d.TearKept)
                if (k.Id == ClothDrape.IdTearLog && k.Payload != null && k.Payload.Length >= 2) return (k.Payload[0] | k.Payload[1] << 8).ToString(CultureInfo.InvariantCulture);
            return "?";
        }

        // ---------- the drape's added vertices: offsets, frozen bits, weights ----------

        [StructLayout(LayoutKind.Explicit)]
        struct F32Union
        {
            [FieldOffset(0)] public float F;
            [FieldOffset(0)] public int I;
        }

        internal static int BitsOf(float f) => new F32Union { F = f }.I;
        static float FloatOf(int i) => new F32Union { I = i }.F;

        /// <summary>True when the two floats have the same bits (-0 is not 0).</summary>
        public static bool SameBits(float a, float b) => BitsOf(a) == BitsOf(b);

        /// <summary>An edge's value at t: (float)(a + (b - a) · t) in double; a split (a = b, t = 0) is a itself.</summary>
        public static float Lerp(float a, float b, float t, bool split) => split ? a : (float)(a + (b - (double)a) * t);

        /// <summary>The offset an added vertex has: the offset its parents give (<paramref name="parent"/>) plus its section 6 value, in double.</summary>
        public static float FromRelative(float parent, float relative) => (float)(parent + (double)relative);

        /// <summary>
        /// The section 6 value that gives <paramref name="value"/> from <paramref name="parent"/>: -0 for the parent's own bits; else r0 = value - parent rounded to a float, or the
        /// first of its neighbours (+1, -1, +2, -2 units in the last place) that <see cref="FromRelative"/> turns into <paramref name="value"/> bit for bit. When none does (the
        /// sum falls half-way and rounds to even), the candidate whose decoded float is nearest to <paramref name="value"/> (r0 first on a tie) and <paramref name="exact"/> false.
        /// </summary>
        public static float ToRelative(float parent, float value, out bool exact)
        {
            exact = true;
            int want = BitsOf(value);
            if (BitsOf(parent) == want) return -0f;
            float r0 = (float)(value - (double)parent);
            if (BitsOf(FromRelative(parent, r0)) == want) return r0;
            int b0 = BitsOf(r0);
            float best = r0;
            double bestErr = Math.Abs(FromRelative(parent, r0) - (double)value);
            foreach (int k in new[] { 1, -1, 2, -2 })
            {
                // neighbours of r0 in the order of the bits (for a negative r0 the magnitude grows with the bits)
                float r = FloatOf(b0 + k);
                if (float.IsNaN(r) || float.IsInfinity(r)) continue;
                float got = FromRelative(parent, r);
                if (BitsOf(got) == want) return r;
                double err = Math.Abs(got - (double)value);
                if (err < bestErr) { best = r; bestErr = err; }
            }
            exact = false;
            return best;
        }

        /// <summary>The drape's offsets over the torn mesh: section 1's n, then each added vertex's (its parents' lerp, then its section 6 value). 3 x (n + added) floats. An added
        /// vertex's offset IS this decoded value: the instance takes it after every commit.</summary>
        public static float[] TornOffsets(ClothDrape d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (d.Tear == null) return (float[])d.Offsets.Clone();
            var table = d.Tear.AddedTable();
            int n = d.Vertices;
            var o = new float[3 * (n + table.Count)];
            Array.Copy(d.Offsets, o, 3 * n);
            for (int k = 0; k < table.Count; k++)
            {
                var v = table[k];
                for (int c = 0; c < 3; c++)
                {
                    float parent = Lerp(o[3 * v.A + c], o[3 * v.B + c], v.T, v.IsSplit);
                    float rel = d.TearOffsets != null && 3 * k + c < d.TearOffsets.Length ? d.TearOffsets[3 * k + c] : -0f;
                    o[3 * (n + k) + c] = FromRelative(parent, rel);
                }
            }
            return o;
        }

        /// <summary>The frozen flags over the torn mesh: section 2's n, then each added vertex's parent a's. Null when none is frozen.</summary>
        public static bool[] TornFrozen(ClothDrape d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (d.FrozenAreDefault) return null;
            if (d.Tear == null) return (bool[])d.Frozen.Clone();
            var table = d.Tear.AddedTable();
            int n = d.Vertices;
            var f = new bool[n + table.Count];
            Array.Copy(d.Frozen, f, Math.Min(n, d.Frozen.Length));
            for (int k = 0; k < table.Count; k++) f[n + k] = f[table[k].A];
            return f;
        }

        /// <summary>The re-painted weights over the torn mesh: section 3's n, then each added vertex's — a split copies its parent's, an edge vertex merges its parents'
        /// and renormalises to four. False (both null) when the drape holds no re-painted weights.</summary>
        public static bool TornWeights(ClothDrape d, out ushort[] bones, out float[] weights)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            bones = null;
            weights = null;
            if (!d.HasWeights) return false;
            const int k4 = ClothDrape.Influences;
            int n = d.Vertices;
            var table = d.Tear?.AddedTable() ?? new List<ClothTearVertex>();
            bones = new ushort[k4 * (n + table.Count)];
            weights = new float[k4 * (n + table.Count)];
            Array.Copy(d.BoneIndices, bones, k4 * n);
            Array.Copy(d.BoneWeights, weights, k4 * n);
            var mb = new int[8];
            var mw = new double[8];
            for (int k = 0; k < table.Count; k++)
            {
                var v = table[k];
                int at = k4 * (n + k);
                if (v.IsSplit)
                {
                    Array.Copy(bones, k4 * v.A, bones, at, k4);
                    Array.Copy(weights, k4 * v.A, weights, at, k4);
                    continue;
                }
                int count = Merge(bones, weights, k4 * v.A, k4, bones, weights, k4 * v.B, k4, v.T, mb, mw);
                double sum = 0;
                for (int i = 0; i < count; i++) sum += mw[i];
                for (int i = 0; i < k4; i++)
                {
                    if (i < count && sum > 0) { bones[at + i] = (ushort)mb[i]; weights[at + i] = (float)(mw[i] / sum); }
                    else { bones[at + i] = 0; weights[at + i] = 0; }
                }
            }
            return true;
        }

        /// <summary>
        /// The merge of two vertices' influences (the cut's rule): a's scaled by 1 - t and b's by t, summed per bone, sorted by weight descending then bone ascending; the four
        /// largest are left in <paramref name="outBone"/> / <paramref name="outW"/> (doubles, not yet renormalised); returns how many (at most 4).
        /// </summary>
        internal static int Merge<TB>(TB[] boneA, float[] wA, int atA, int countA, TB[] boneB, float[] wB, int atB, int countB, float t, int[] outBone, double[] outW)
            where TB : IConvertible
        {
            var mb = new int[countA + countB];
            var mw = new double[countA + countB];
            int n = 0;
            double td = t;
            for (int e = 0; e < 2; e++)
            {
                var bi = e == 0 ? boneA : boneB;
                var bw = e == 0 ? wA : wB;
                int at = e == 0 ? atA : atB, cnt = e == 0 ? countA : countB;
                double s = e == 0 ? 1 - td : td;
                for (int k = 0; k < cnt; k++)
                {
                    float w = bw[at + k];
                    if (!(w > 0)) continue;
                    double ws = w * s;
                    if (!(ws > 0)) continue;
                    int bone = bi[at + k].ToInt32(CultureInfo.InvariantCulture);
                    int j = 0;
                    while (j < n && mb[j] != bone) j++;
                    if (j < n) mw[j] += ws;
                    else { mb[n] = bone; mw[n] = ws; n++; }
                }
            }
            for (int i = 1; i < n; i++)
            {
                int bb = mb[i]; double ww = mw[i]; int j = i - 1;
                while (j >= 0 && (mw[j] < ww || (mw[j] == ww && mb[j] > bb))) { mb[j + 1] = mb[j]; mw[j + 1] = mw[j]; j--; }
                mb[j + 1] = bb; mw[j + 1] = ww;
            }
            int m = Math.Min(4, n);
            for (int i = 0; i < m; i++) { outBone[i] = mb[i]; outW[i] = mw[i]; }
            return m;
        }
    }

    /// <summary>A mesh as plain arrays in bind space (null: the channel is absent), as the copy of a garment holds it. Bone weights in Unity's form: a count per vertex, then the
    /// influences of every vertex one after another (heaviest first).</summary>
    public sealed class ClothMeshArrays
    {
        public const int UvChannels = 8;
        public int VertexCount;
        /// <summary>3n.</summary>
        public float[] Positions;
        /// <summary>3n or null.</summary>
        public float[] Normals;
        /// <summary>4n or null.</summary>
        public float[] Tangents;
        /// <summary>Per channel its dimension (2-4; 0 absent) and UvDims[c] x n floats.</summary>
        public readonly int[] UvDims = new int[UvChannels];
        public readonly float[][] Uvs = new float[UvChannels][];
        /// <summary>4n (r, g, b, a) or null.</summary>
        public byte[] Colors;
        /// <summary>n counts or null (no weights); <see cref="BoneIndices"/> and <see cref="BoneWeights"/> hold their sum.</summary>
        public byte[] BonesPerVertex;
        public int[] BoneIndices;
        public float[] BoneWeights;
        /// <summary>Per submesh its triangles' corners (3 a triangle), in submesh order.</summary>
        public List<int[]> SubMeshes = new List<int[]>();

        public int TriangleCount
        {
            get
            {
                int t = 0;
                foreach (var s in SubMeshes) t += s.Length / 3;
                return t;
            }
        }

        /// <summary>What makes the arrays inconsistent (a length, a corner outside the vertices), or null.</summary>
        public string Problem()
        {
            int n = VertexCount;
            if (n < 0) return "a negative vertex count";
            if (Positions == null || Positions.Length != 3 * n) return "the positions are not 3 x " + n;
            if (Normals != null && Normals.Length != 3 * n) return "the normals are not 3 x " + n;
            if (Tangents != null && Tangents.Length != 4 * n) return "the tangents are not 4 x " + n;
            for (int c = 0; c < UvChannels; c++)
            {
                if (Uvs[c] == null) continue;
                if (UvDims[c] < 1 || UvDims[c] > 4 || Uvs[c].Length != UvDims[c] * n) return "UV channel " + c + " is not " + UvDims[c] + " x " + n;
            }
            if (Colors != null && Colors.Length != 4 * n) return "the colours are not 4 x " + n;
            if (BonesPerVertex != null)
            {
                if (BonesPerVertex.Length != n) return "the bones per vertex are not " + n;
                long sum = 0;
                foreach (var b in BonesPerVertex) sum += b;
                if (BoneIndices == null || BoneWeights == null || BoneIndices.Length != sum || BoneWeights.Length != sum) return "the bone weights are not " + sum;
            }
            else if (BoneIndices != null || BoneWeights != null) return "bone weights without their counts";
            if (SubMeshes == null) return "no submesh list";
            for (int s = 0; s < SubMeshes.Count; s++)
            {
                var ix = SubMeshes[s];
                if (ix == null || ix.Length % 3 != 0) return "submesh " + s + " is not a triangle list";
                foreach (int i in ix) if (i < 0 || i >= n) return "submesh " + s + " names vertex " + i + " of " + n;
            }
            return null;
        }
    }

    /// <summary>
    /// A source mesh with tear operations applied: the vertices (source, then added) with every attribute, and the triangles by stable id. The runtime's working topology: the
    /// session applies each new operation with <see cref="Apply"/>, the load's replay applies the stored ones the same way.
    /// </summary>
    public sealed class ClothTornMesh
    {
        public readonly int SourceVertices, SourceTriangles, SubMeshCount;
        readonly List<float> pos, nrm, tan, bw;
        readonly List<float>[] uv = new List<float>[ClothMeshArrays.UvChannels];
        readonly int[] uvDims = new int[ClothMeshArrays.UvChannels];
        readonly List<byte> col, bpv;
        readonly List<int> bStart, bi;
        readonly List<int> addA = new List<int>(), addB = new List<int>();
        readonly List<float> addT = new List<float>();
        readonly List<int> corners = new List<int>(), triSub = new List<int>(), triParent = new List<int>();
        readonly List<bool> alive = new List<bool>();
        int live;

        /// <summary>The operations applied so far.</summary>
        public int Operations { get; private set; }

        public ClothTornMesh(ClothMeshArrays source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            string p = source.Problem();
            if (p != null) throw new ArgumentException("the source arrays: " + p);
            int n = source.VertexCount;
            SourceVertices = n;
            SubMeshCount = source.SubMeshes.Count;
            pos = new List<float>(source.Positions);
            nrm = source.Normals != null ? new List<float>(source.Normals) : null;
            tan = source.Tangents != null ? new List<float>(source.Tangents) : null;
            for (int c = 0; c < ClothMeshArrays.UvChannels; c++)
            {
                if (source.Uvs[c] == null) continue;
                uvDims[c] = source.UvDims[c];
                uv[c] = new List<float>(source.Uvs[c]);
            }
            col = source.Colors != null ? new List<byte>(source.Colors) : null;
            if (source.BonesPerVertex != null)
            {
                bpv = new List<byte>(source.BonesPerVertex);
                bi = new List<int>(source.BoneIndices);
                bw = new List<float>(source.BoneWeights);
                bStart = new List<int>(n);
                int at = 0;
                for (int i = 0; i < n; i++) { bStart.Add(at); at += source.BonesPerVertex[i]; }
            }
            for (int s = 0; s < source.SubMeshes.Count; s++)
            {
                var ix = source.SubMeshes[s];
                for (int j = 0; j + 2 < ix.Length; j += 3)
                {
                    corners.Add(ix[j]); corners.Add(ix[j + 1]); corners.Add(ix[j + 2]);
                    triSub.Add(s);
                    triParent.Add(triParent.Count);
                    alive.Add(true);
                }
            }
            SourceTriangles = alive.Count;
            live = alive.Count;
        }

        ClothTornMesh(ClothTornMesh o)
        {
            SourceVertices = o.SourceVertices;
            SourceTriangles = o.SourceTriangles;
            SubMeshCount = o.SubMeshCount;
            Operations = o.Operations;
            pos = new List<float>(o.pos);
            nrm = o.nrm != null ? new List<float>(o.nrm) : null;
            tan = o.tan != null ? new List<float>(o.tan) : null;
            for (int c = 0; c < ClothMeshArrays.UvChannels; c++) { uvDims[c] = o.uvDims[c]; if (o.uv[c] != null) uv[c] = new List<float>(o.uv[c]); }
            col = o.col != null ? new List<byte>(o.col) : null;
            if (o.bpv != null)
            {
                bpv = new List<byte>(o.bpv);
                bStart = new List<int>(o.bStart);
                bi = new List<int>(o.bi);
                bw = new List<float>(o.bw);
            }
            addA = new List<int>(o.addA);
            addB = new List<int>(o.addB);
            addT = new List<float>(o.addT);
            corners = new List<int>(o.corners);
            triSub = new List<int>(o.triSub);
            triParent = new List<int>(o.triParent);
            alive = new List<bool>(o.alive);
            live = o.live;
        }

        /// <summary>A deep copy (a session's state before an operation).</summary>
        public ClothTornMesh Clone() => new ClothTornMesh(this);

        /// <summary>The render vertices now (source + added).</summary>
        public int VertexCount => pos.Count / 3;
        /// <summary>The vertices the operations added.</summary>
        public int AddedVertices => VertexCount - SourceVertices;
        /// <summary>Every triangle id made (source + appended; dead ones included).</summary>
        public int TriangleTotal => alive.Count;
        /// <summary>The triangles drawn now.</summary>
        public int LiveTriangles => live;

        public bool IsAlive(int triangle) => triangle >= 0 && triangle < alive.Count && alive[triangle];
        public int SubMeshOf(int triangle) => triSub[triangle];
        /// <summary>The source triangle a triangle comes from (over all submeshes, in submesh order).</summary>
        public int ParentOf(int triangle) => triParent[triangle];
        public int Corner(int triangle, int k) => corners[3 * triangle + k];

        /// <summary>An added vertex's parents and parameter (<paramref name="vertex"/> ≥ n); for a source vertex itself, itself, 0.</summary>
        public ClothTearVertex ParentsOf(int vertex) =>
            vertex < SourceVertices ? new ClothTearVertex(vertex, vertex, 0f) : new ClothTearVertex(addA[vertex - SourceVertices], addB[vertex - SourceVertices], addT[vertex - SourceVertices]);

        /// <summary>The source vertex an added vertex descends from by its first parents (a source vertex: itself).</summary>
        public int RootOf(int vertex)
        {
            while (vertex >= SourceVertices) vertex = addA[vertex - SourceVertices];
            return vertex;
        }

        public float Position(int vertex, int axis) => pos[3 * vertex + axis];

        /// <summary>
        /// What stops <paramref name="op"/> on this mesh, or null: an unknown kind (cloth.tearMismatch when replayed), a vertex whose parents are not made yet, a t outside 0-1 or not
        /// finite, a split whose t is not 0, a change naming a triangle that does not exist or is dead (re-point, remove), a corner that does not exist, a submesh the mesh has not.
        /// </summary>
        public string Check(ClothTearOp op)
        {
            if (op == null) return "no operation";
            if (!ClothTearOp.IsKnownKind(op.Kind)) return "an operation of kind " + op.Kind + ", which this version does not replay";
            if (op.Vertices == null || op.Triangles == null) return "an operation without its lists";
            int vc = VertexCount;
            foreach (var v in op.Vertices)
            {
                if (v.A < 0 || v.B < 0 || v.A >= vc || v.B >= vc) return "a new vertex of parents " + v.A + ", " + v.B + " of " + vc;
                if (float.IsNaN(v.T) || v.T < 0f || v.T > 1f) return "a new vertex at t " + v.T.ToString("R", CultureInfo.InvariantCulture);
                if (v.A == v.B && v.T != 0f) return "a split vertex (a = b) at t " + v.T.ToString("R", CultureInfo.InvariantCulture) + ", not 0";
                vc++;
            }
            int total = alive.Count;
            HashSet<int> dead = null;
            bool Alive(int tri) => tri >= 0 && tri < total && !(dead != null && dead.Contains(tri)) && (tri >= alive.Count ? true : alive[tri]);
            foreach (var c in op.Triangles)
            {
                if (c == null) return "no change";
                switch (c.Action)
                {
                    case ClothTriangleChange.Repoint:
                    case ClothTriangleChange.Remove:
                        if (!Alive(c.Triangle)) return "a change of triangle " + c.Triangle + ", which is not drawn (of " + total + ")";
                        if (c.Action == ClothTriangleChange.Remove) (dead ?? (dead = new HashSet<int>())).Add(c.Triangle);
                        break;
                    case ClothTriangleChange.Append:
                        if (c.Triangle < 0 || c.Triangle >= total) return "a triangle appended from triangle " + c.Triangle + " of " + total;
                        if (c.SubMesh < 0 || c.SubMesh >= SubMeshCount || c.SubMesh > ushort.MaxValue) return "a triangle appended to submesh " + c.SubMesh + " of " + SubMeshCount;
                        total++;
                        break;
                    default:
                        return "a change of action " + c.Action;
                }
                if (c.Action != ClothTriangleChange.Remove)
                    foreach (int k in new[] { c.C0, c.C1, c.C2 })
                        if (k < 0 || k >= vc) return "a corner " + k + " of " + vc + " vertices";
            }
            if (op.Pull == null || op.Pull.Length != 3) return "a pull of " + (op.Pull?.Length ?? 0) + " floats";
            if (op.Path == null || op.Path.Length % 3 != 0) return "a path of " + (op.Path?.Length ?? 0) + " floats";
            return null;
        }

        /// <summary>
        /// Applies one operation (the incremental step of the replay: the same code a load runs): its vertices, then its triangle changes in order. What stops it
        /// (<see cref="Check"/>), or null; the mesh is unchanged when it is stopped.
        /// </summary>
        public string Apply(ClothTearOp op)
        {
            string why = Check(op);
            if (why != null) return why;
            foreach (var v in op.Vertices) AddVertex(v);
            foreach (var c in op.Triangles)
            {
                switch (c.Action)
                {
                    case ClothTriangleChange.Repoint:
                        corners[3 * c.Triangle] = c.C0; corners[3 * c.Triangle + 1] = c.C1; corners[3 * c.Triangle + 2] = c.C2;
                        break;
                    case ClothTriangleChange.Remove:
                        alive[c.Triangle] = false;
                        live--;
                        break;
                    default:
                        corners.Add(c.C0); corners.Add(c.C1); corners.Add(c.C2);
                        triSub.Add(c.SubMesh);
                        triParent.Add(triParent[c.Triangle]);
                        alive.Add(true);
                        live++;
                        break;
                }
            }
            Operations++;
            return null;
        }

        void AddVertex(ClothTearVertex v)
        {
            int a = v.A, b = v.B;
            bool split = v.IsSplit;
            double t = v.T;
            for (int c = 0; c < 3; c++) pos.Add(ClothTearLog.Lerp(pos[3 * a + c], pos[3 * b + c], v.T, split));
            if (nrm != null)
            {
                if (split) { nrm.Add(nrm[3 * a]); nrm.Add(nrm[3 * a + 1]); nrm.Add(nrm[3 * a + 2]); }
                else
                {
                    double x = nrm[3 * a] + (nrm[3 * b] - (double)nrm[3 * a]) * t;
                    double y = nrm[3 * a + 1] + (nrm[3 * b + 1] - (double)nrm[3 * a + 1]) * t;
                    double z = nrm[3 * a + 2] + (nrm[3 * b + 2] - (double)nrm[3 * a + 2]) * t;
                    double l = Math.Sqrt(x * x + y * y + z * z);
                    if (l > 0) { double r = 1 / l; nrm.Add((float)(x * r)); nrm.Add((float)(y * r)); nrm.Add((float)(z * r)); }
                    else { nrm.Add(nrm[3 * a]); nrm.Add(nrm[3 * a + 1]); nrm.Add(nrm[3 * a + 2]); }
                }
            }
            if (tan != null)
            {
                if (split) { for (int c = 0; c < 4; c++) tan.Add(tan[4 * a + c]); }
                else
                {
                    double x = tan[4 * a] + (tan[4 * b] - (double)tan[4 * a]) * t;
                    double y = tan[4 * a + 1] + (tan[4 * b + 1] - (double)tan[4 * a + 1]) * t;
                    double z = tan[4 * a + 2] + (tan[4 * b + 2] - (double)tan[4 * a + 2]) * t;
                    double l = Math.Sqrt(x * x + y * y + z * z);
                    if (l > 0) { double r = 1 / l; tan.Add((float)(x * r)); tan.Add((float)(y * r)); tan.Add((float)(z * r)); }
                    else { tan.Add(tan[4 * a]); tan.Add(tan[4 * a + 1]); tan.Add(tan[4 * a + 2]); }
                    tan.Add(tan[4 * a + 3]);
                }
            }
            for (int ch = 0; ch < ClothMeshArrays.UvChannels; ch++)
            {
                int d = uvDims[ch];
                if (d == 0) continue;
                var l = uv[ch];
                for (int k = 0; k < d; k++) l.Add(ClothTearLog.Lerp(l[d * a + k], l[d * b + k], v.T, split));
            }
            if (col != null)
                for (int k = 0; k < 4; k++)
                {
                    if (split) { col.Add(col[4 * a + k]); continue; }
                    double c = col[4 * a + k] + (col[4 * b + k] - (double)col[4 * a + k]) * t;
                    col.Add((byte)Math.Max(0, Math.Min(255, Math.Round(c, MidpointRounding.AwayFromZero))));
                }
            if (bpv != null)
            {
                int at = bi.Count;
                bStart.Add(at);
                if (split)
                {
                    int s0 = bStart[a], cnt = bpv[a];
                    for (int k = 0; k < cnt; k++) { bi.Add(bi[s0 + k]); bw.Add(bw[s0 + k]); }
                    bpv.Add((byte)cnt);
                }
                else
                {
                    var ia = bi.GetRange(bStart[a], bpv[a]).ToArray();
                    var wa = bw.GetRange(bStart[a], bpv[a]).ToArray();
                    var ib = bi.GetRange(bStart[b], bpv[b]).ToArray();
                    var wb = bw.GetRange(bStart[b], bpv[b]).ToArray();
                    var mb = new int[4];
                    var mw = new double[4];
                    int m = ClothTearLog.Merge(ia, wa, 0, ia.Length, ib, wb, 0, ib.Length, v.T, mb, mw);
                    double sum = 0;
                    for (int i = 0; i < m; i++) sum += mw[i];
                    if (m == 0 || !(sum > 0))
                    {
                        // no weight on either end: the first end's influences as they are
                        for (int k = 0; k < ia.Length; k++) { bi.Add(ia[k]); bw.Add(wa[k]); }
                        bpv.Add((byte)ia.Length);
                    }
                    else
                    {
                        for (int i = 0; i < m; i++) { bi.Add(mb[i]); bw.Add((float)(mw[i] / sum)); }
                        bpv.Add((byte)m);
                    }
                }
            }
            addA.Add(a);
            addB.Add(b);
            addT.Add(v.T);
        }

        /// <summary>Submesh <paramref name="s"/>'s live triangles' ids, in id order.</summary>
        public int[] TriangleIds(int s)
        {
            var l = new List<int>();
            for (int i = 0; i < alive.Count; i++) if (alive[i] && triSub[i] == s) l.Add(i);
            return l.ToArray();
        }

        /// <summary>Submesh <paramref name="s"/>'s index list: its live triangles in id order (and, with <paramref name="removedSource"/>, without those whose source parent is
        /// removed: step 3).</summary>
        public int[] SubMeshIndices(int s, bool[] removedSource = null)
        {
            var l = new List<int>();
            for (int i = 0; i < alive.Count; i++)
            {
                if (!alive[i] || triSub[i] != s) continue;
                int p = triParent[i];
                if (removedSource != null && p < removedSource.Length && removedSource[p]) continue;
                l.Add(corners[3 * i]); l.Add(corners[3 * i + 1]); l.Add(corners[3 * i + 2]);
            }
            return l.ToArray();
        }

        /// <summary>The SHA-256 of the topology (u32 submesh count; per submesh u32 index count and its indices as u32; u32 V and the (a, b, t) table).</summary>
        public byte[] ComputeDigest()
        {
            var ms = new MemoryStream();
            using (var w = new BinaryWriter(ms))
            {
                w.Write((uint)SubMeshCount);
                for (int s = 0; s < SubMeshCount; s++)
                {
                    var ix = SubMeshIndices(s);
                    w.Write((uint)ix.Length);
                    foreach (int i in ix) w.Write((uint)i);
                }
                w.Write((uint)addA.Count);
                for (int k = 0; k < addA.Count; k++)
                {
                    w.Write((uint)addA[k]);
                    w.Write((uint)addB[k]);
                    w.Write(addT[k]);
                }
            }
            using (var sha = SHA256.Create()) return sha.ComputeHash(ms.ToArray());
        }

        /// <summary>The torn arrays (every vertex; each submesh's live triangles in id order, without those whose source parent <paramref name="removedSource"/> removes).</summary>
        public ClothMeshArrays ToArrays(bool[] removedSource = null)
        {
            var m = new ClothMeshArrays { VertexCount = VertexCount, Positions = pos.ToArray() };
            if (nrm != null) m.Normals = nrm.ToArray();
            if (tan != null) m.Tangents = tan.ToArray();
            for (int c = 0; c < ClothMeshArrays.UvChannels; c++) if (uv[c] != null) { m.UvDims[c] = uvDims[c]; m.Uvs[c] = uv[c].ToArray(); }
            if (col != null) m.Colors = col.ToArray();
            if (bpv != null) { m.BonesPerVertex = bpv.ToArray(); m.BoneIndices = bi.ToArray(); m.BoneWeights = bw.ToArray(); }
            for (int s = 0; s < SubMeshCount; s++) m.SubMeshes.Add(SubMeshIndices(s, removedSource));
            return m;
        }
    }
}
