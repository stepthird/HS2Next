// The tear look's state and the pure parts of its derivation, Unity-free (6, 10.3, 14.1). A worn garment renderer has a tear look when its drape
// holds a tear, or when the character's cloth block holds a look entry for it (`looks`: its look values and its small holes, CharaCloth.Looks). From that state the runtime
// derives, never per frame and never saved: the look stream (mesh channel 6 of the renderer's copy: the rest position and the distance to the nearest tear edge, 6.1-6.3),
// the mark and its uniforms (7), the reveal of the body's masks (11). What is here is the arithmetic on arrays that the runtime runs:
//   ClothLooks        the look entries' edits: find or make an entry, set its values (ClothValues, scope Look) or a preset, copy them to other garments, add a small hole with
//                     the 64-hole cap (when full the two holes whose centres lie nearest each other merge first into the smallest sphere that bounds both: centre on the
//                     segment between them, radius (|c1 - c2| + r1 + r2) / 2, or the larger hole when one contains the other; the older one's seed, source and group kept, at the
//                     older one's index), remove holes (by index, within the «Mend» brush, of the last group), clear an entry's tear look (every hole and «Fray
//                     the hems»: «Mend all tears», «Reset garment»), and take an entry out once it holds nothing
//   ClothLookDerive   the tear edges (6.2) and the edge distance (6.3) of a torn garment on plain arrays, the look stream, and the weld by position of a garment that is not
//                     cloth (its look copy, 6.6), and the torn weld (WeldOf, which ClothTopology.WeldOf uses)
// Tear edges: on the torn arrays (the source and the tear log's replay, ClothTornMesh) the kept triangles (live, their source parent not removed by the definition) are taken
// in particle space by the caller's weld (the instance's: ClothTopology.WeldOf; source vertices keep the untorn graph's particles, an added vertex is a particle of its own),
// a triangle with two corners on one particle dropped and a repeat of a particle triple (either winding) dropped, as the kernel's graph does. An edge used by exactly one
// kept triangle is a boundary edge; it is a tear edge unless both ends are particles of source vertices only and it is also a boundary edge of the untorn drawn mesh (the
// source's triangles by the same weld, minus the definition's removed ones): such a hem, cuff, opening or flap boundary is a tear edge only with «Fray the hems» on and on an
// island of the untorn drawn mesh holding at least a quarter of the largest island's particles. The distance d(v) of a render vertex is the least point-to-segment distance
// (rest positions, double; a particle's position is its lowest render vertex's) from v to a tear edge one of whose ends lies within graph distance 1.5 x DMax of v's particle
// (Dijkstra over the kept triangles' particle edges, lengths in rest space); rounded once to f32; the far value 4.0 when no tear edge is reached (above every reach the
// look values allow; the lead's ruling). Pure: the same arrays give the same bits.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using Newtonsoft.Json.Linq;

namespace HS2Next.Scenes.Cloth
{
    /// <summary>(7.3a) The edits of the look entries (`looks`) of a character's cloth block. The caller edits a copy of the block and hands it to one edit command.</summary>
    public static class ClothLooks
    {
        /// <summary>The look values «Same look for all garments» copies (the nine of the «Tear look» section; not `look` or `seed`).</summary>
        public static readonly IReadOnlyList<string> Copied = new[]
        {
            ClothValues.FrayWidth, ClothValues.Threads, ClothValues.ThreadPitch, ClothValues.ThreadLength, ClothValues.Ragged, ClothValues.RaggedSize, ClothValues.EdgeTint,
            ClothValues.EdgeBand, ClothValues.FrayHems,
        };

        /// <summary>The look entry of garment <paramref name="key"/>, or null.</summary>
        public static ClothLookEntry Find(CharaCloth block, ClothGarmentKey key) => block?.FindLook(key);

        /// <summary>The look entry of garment <paramref name="key"/>: the one there, or a new empty one appended. Null with <paramref name="why"/> when the part key names no
        /// part, the garment has no renderer or ref, or the block holds <see cref="ClothLimits.MaxLooks"/> entries (cloth.limit).</summary>
        public static ClothLookEntry Ensure(CharaCloth block, ClothGarmentKey key, out string why)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            why = null;
            var e = block.FindLook(key);
            if (e != null) return e;
            string part = ClothPartKeys.Canonical(key.Part);
            if (part == null) { why = "no part \"" + key.Part + "\": a part is " + ClothPartKeys.List(); return null; }
            if (string.IsNullOrEmpty(key.Renderer)) { why = "a garment needs its renderer"; return null; }
            if (!JsonText.IsRef(key.Ref)) { why = "a garment needs its item's ref"; return null; }
            if (block.Looks.Count >= ClothLimits.MaxLooks) { why = ClothFindings.Limit + ": more than " + ClothLimits.MaxLooks + " look entries"; return null; }
            e = new ClothLookEntry(new ClothGarmentKey(part, key.Renderer, key.Ref, key.Category, key.Vertices));
            block.Looks.Add(e);
            return e;
        }

        /// <summary>Takes <paramref name="e"/> out of the block when it holds nothing (no value, no hole, no unknown member); true when it went.</summary>
        public static bool Prune(CharaCloth block, ClothLookEntry e)
        {
            if (block == null || e == null || !e.IsEmpty) return false;
            return block.Looks.Remove(e);
        }

        /// <summary>Takes every entry that holds nothing out of the block; returns how many.</summary>
        public static int PruneAll(CharaCloth block) => block == null ? 0 : block.Looks.RemoveAll(e => e != null && e.IsEmpty);

        /// <summary>Sets the look values of entry <paramref name="e"/> (scope Look, all or nothing; a value equal to its default, the seed equal to the renderer's own, or JSON
        /// null leaves the file). What stops it (a text naming cloth.limit when a limit does), or null.</summary>
        public static string SetValues(ClothLookEntry e, JObject values, out bool changed)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            return ClothValues.SetMany(e.Values, values, e.Part, e.Renderer, ClothValueScope.Look, out changed);
        }

        /// <summary>Sets the look values of garment <paramref name="key"/> in <paramref name="block"/>: its entry made when needed, taken out when it ends empty.</summary>
        public static string SetValues(CharaCloth block, ClothGarmentKey key, JObject values, out bool changed)
        {
            changed = false;
            var had = block?.FindLook(key);
            string why0 = null;
            var e = had ?? Ensure(block, key, out why0);
            if (e == null) return why0;
            string why = SetValues(e, values, out changed);
            if (had == null || changed) Prune(block, e);
            return why;
        }

        /// <summary>Sets the eight values of preset <paramref name="preset"/> (ClothValues.PresetBold, the defaults, or PresetFine) on garment <paramref name="key"/>.</summary>
        public static string SetPreset(CharaCloth block, ClothGarmentKey key, string preset, out bool changed)
        {
            changed = false;
            var p = ClothValues.LookPreset(preset);
            if (p == null) return "preset is " + ClothValues.PresetBold + " or " + ClothValues.PresetFine;
            return SetValues(block, key, p, out changed);
        }

        /// <summary>
        /// «Same look for all garments»: the <see cref="Copied"/> values of garment <paramref name="from"/> as they act (absent ones at their defaults) set on every garment of
        /// <paramref name="to"/> (each keeps its own `look` and `seed`; <paramref name="from"/> itself is skipped). All or nothing; returns what stops it, or null.
        /// </summary>
        public static string CopyValues(CharaCloth block, ClothGarmentKey from, IEnumerable<ClothGarmentKey> to, out bool changed)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            changed = false;
            var lv = ClothValues.Look(block.FindLook(from)?.Values, from.Part, from.Renderer);
            var vals = new JObject
            {
                [ClothValues.FrayWidth] = lv.FrayWidth, [ClothValues.Threads] = lv.Threads, [ClothValues.ThreadPitch] = lv.ThreadPitch, [ClothValues.ThreadLength] = lv.ThreadLength,
                [ClothValues.Ragged] = lv.Ragged, [ClothValues.RaggedSize] = lv.RaggedSize, [ClothValues.EdgeTint] = lv.EdgeTint, [ClothValues.EdgeBand] = lv.EdgeBand,
                [ClothValues.FrayHems] = lv.FrayHems,
            };
            var work = block.Clone();
            bool any = false;
            foreach (var k in to ?? Enumerable.Empty<ClothGarmentKey>())
            {
                if (k.Equals(from)) continue;
                string why = SetValues(work, k, vals, out bool ch);
                if (why != null) return why;
                any |= ch;
            }
            if (!any) return null;
            block.Looks = work.Looks;
            changed = true;
            return null;
        }

        // ---------- small holes ----------

        /// <summary>
        /// Appends <paramref name="hole"/> (a copy) to the entry's holes. When the entry holds <see cref="ClothLimits.MaxHoles"/> or more, the two holes whose centres lie nearest
        /// each other merge first (<see cref="MergeNearest"/>, as often as needed), so a new hole is always made; <paramref name="merged"/> says whether that happened
        /// (cloth.holes.merged). Returns the new hole's index.
        /// </summary>
        public static int AddHole(ClothLookEntry e, ClothSmallHole hole, out bool merged)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            if (hole == null) throw new ArgumentNullException(nameof(hole));
            merged = false;
            while (e.Holes.Count >= ClothLimits.MaxHoles)
            {
                MergeNearest(e.Holes);
                merged = true;
            }
            e.Holes.Add(hole.Clone());
            return e.Holes.Count - 1;
        }

        /// <summary>
        /// Merges the two holes whose centres lie nearest each other (the least distance in double; ties: the lowest pair of indices, the first index first) into
        /// <see cref="Bound"/> of them at the older one's (lower) index; the newer goes. Returns the index kept, -1 with fewer than two holes.
        /// </summary>
        public static int MergeNearest(List<ClothSmallHole> holes)
        {
            if (holes == null || holes.Count < 2) return -1;
            int bi = -1, bj = -1;
            double best = double.PositiveInfinity;
            for (int i = 0; i < holes.Count; i++)
                for (int j = i + 1; j < holes.Count; j++)
                {
                    double dx = (double)holes[j].At.X - holes[i].At.X, dy = (double)holes[j].At.Y - holes[i].At.Y, dz = (double)holes[j].At.Z - holes[i].At.Z;
                    double d2 = dx * dx + dy * dy + dz * dz;
                    if (d2 < best) { best = d2; bi = i; bj = j; }
                }
            holes[bi] = Bound(holes[bi], holes[bj]);
            holes.RemoveAt(bj);
            return bi;
        }

        /// <summary>
        /// The smallest sphere that bounds holes <paramref name="older"/> and <paramref name="newer"/>, in double, rounded once: the larger one's sphere when it contains the
        /// other (d + r_small ≤ r_large); else radius R = (d + r1 + r2) / 2 with its centre on the segment between the centres, c1 + (c2 - c1) · (R - r1) / d. It takes the
        /// older one's seed, source, group and unknown members.
        /// </summary>
        public static ClothSmallHole Bound(ClothSmallHole older, ClothSmallHole newer)
        {
            double ax = older.At.X, ay = older.At.Y, az = older.At.Z, bx = newer.At.X, by = newer.At.Y, bz = newer.At.Z;
            double ra = older.R, rb = newer.R;
            double dx = bx - ax, dy = by - ay, dz = bz - az;
            double d = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            var h = older.Clone();
            if (d + rb <= ra) return h;
            if (d + ra <= rb) { h.At = newer.At; h.R = newer.R; return h; }
            double r = (d + ra + rb) / 2;
            double s = (r - ra) / d;
            h.At = new Vec3((float)(ax + dx * s), (float)(ay + dy * s), (float)(az + dz * s));
            h.R = (float)r;
            return h;
        }

        /// <summary>Removes the holes at <paramref name="indices"/> (indices outside are ignored); returns how many went.</summary>
        public static int RemoveHoles(ClothLookEntry e, IEnumerable<int> indices)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            var set = new HashSet<int>(indices ?? Enumerable.Empty<int>());
            int before = e.Holes.Count;
            var kept = new List<ClothSmallHole>(before);
            for (int i = 0; i < before; i++) if (!set.Contains(i)) kept.Add(e.Holes[i]);
            e.Holes = kept;
            return before - kept.Count;
        }

        /// <summary>Removes every hole; returns how many went.</summary>
        public static int ClearHoles(ClothLookEntry e)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            int n = e.Holes.Count;
            e.Holes = new List<ClothSmallHole>();
            return n;
        }

        /// <summary>(The owner's trial, the lead's rulings R2 / R3 of 2026-11-13) The entry draws a tear look of its own: it holds a small hole or «Fray the hems».</summary>
        public static bool HasTearLook(ClothLookEntry e) =>
            e != null && (e.Holes.Count > 0 || ClothValues.Look(e.Values, e.Part, e.Renderer).FrayHems);

        /// <summary>
        /// (The owner's trial, the lead's rulings R2 / R3 of 2026-11-13) «Mend all tears» and «Reset garment» on the look entry of garment <paramref name="key"/>:
        /// every small hole removed and «Fray the hems» off (the other look values stay), the entry taken out when it ends empty, so the garment keeps no tear look of
        /// its own. <paramref name="holes"/>: how many holes went; <paramref name="hems"/>: «Fray the hems» was on. True when something changed.
        /// </summary>
        public static bool ClearTearLook(CharaCloth block, ClothGarmentKey key, out int holes, out bool hems)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            holes = 0;
            hems = false;
            var e = block.FindLook(key);
            if (e == null) return false;
            holes = ClearHoles(e);
            if (ClothValues.Look(e.Values, e.Part, e.Renderer).FrayHems)
            {
                string why = SetValues(e, new JObject { [ClothValues.FrayHems] = JValue.CreateNull() }, out bool changed);
                hems = why == null && changed;
            }
            Prune(block, e);
            return holes > 0 || hems;
        }

        /// <summary>
        /// «Mend the last tear» on small holes (9.6, QD4): removes from the look entry of garment <paramref name="key"/> every hole of group <paramref name="group"/> (the
        /// last operation's, ClothTearLog.LastGroupId, read before ClothEdits.Untear) and takes the entry out when it ends empty. Group 0 (a shot's, the tool's, a command's
        /// hole) is never removed this way: returns 0 and changes nothing. Returns how many went.
        /// </summary>
        public static int RemoveHolesOfGroup(CharaCloth block, ClothGarmentKey key, long group)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            var e = block.FindLook(key);
            if (e == null || group == 0) return 0;
            int before = e.Holes.Count;
            e.Holes = e.Holes.Where(h => h.Group != group).ToList();
            int n = before - e.Holes.Count;
            if (n > 0) Prune(block, e);
            return n;
        }

        /// <summary>The group id a new user operation of the garment takes (a damage click's, for its operations and its small holes): 1 + the largest group the drape's
        /// log (<paramref name="log"/>, null for none) or the entry's holes (<paramref name="e"/>, null for none) hold.</summary>
        public static uint NextGroup(ClothTearLog log, ClothLookEntry e)
        {
            long g = log == null ? 0 : (long)log.NextGroup() - 1;
            if (e != null) foreach (var h in e.Holes) if (h.Group > g && h.Group <= uint.MaxValue) g = h.Group;
            return (uint)(g + 1);
        }

        /// <summary>The «Mend» brush on small holes (9.5): removes the holes whose centre lies within <paramref name="radius"/> of one of <paramref name="points"/> (rest space,
        /// 3 floats a point; |c - p| ≤ radius in double); returns how many went.</summary>
        public static int RemoveHolesWithin(ClothLookEntry e, IReadOnlyList<float> points, float radius)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            if (points == null || points.Count < 3) return 0;
            double r2 = (double)radius * radius;
            var gone = new List<int>();
            for (int i = 0; i < e.Holes.Count; i++)
            {
                var c = e.Holes[i].At;
                for (int k = 0; k + 2 < points.Count; k += 3)
                {
                    double dx = (double)c.X - points[k], dy = (double)c.Y - points[k + 1], dz = (double)c.Z - points[k + 2];
                    if (dx * dx + dy * dy + dz * dz <= r2) { gone.Add(i); break; }
                }
            }
            return RemoveHoles(e, gone);
        }
    }

    /// <summary>(7.3a) The tear edges of a torn garment and the particle graph they were found on.</summary>
    public sealed class ClothLookEdges
    {
        /// <summary>The tear edges as particle pairs (<see cref="A"/> &lt; <see cref="B"/>), ascending by (A, B).</summary>
        public int[] A = Array.Empty<int>(), B = Array.Empty<int>();
        /// <summary>The torn mesh's boundary edges (used by one kept triangle).</summary>
        public int Boundary;
        /// <summary>Of those, the edges between source particles that are boundary edges of the untorn drawn mesh (hems, cuffs, openings, removed flaps' rims).</summary>
        public int Hems;
        /// <summary>Of <see cref="Hems"/>, those «Fray the hems» made tear edges (on a main island).</summary>
        public int HemsFrayed;
        /// <summary>The islands of the untorn drawn mesh and the particles of the largest.</summary>
        public int Islands, LargestIsland;
        /// <summary>Per particle its position (its lowest render vertex's, rest space; x, y, z at 3 p; 0, 0, 0 for a particle with no render vertex).</summary>
        internal double[] Px;
        internal int Particles;
        /// <summary>The kept triangles' particle edges (CSR: per particle its neighbours and the edge lengths).</summary>
        internal int[] AdjStart, Adj;
        internal double[] AdjLen;
        /// <summary>Per particle its render vertices (CSR).</summary>
        internal int[] VertStart, Verts;

        public int Count => A.Length;
    }

    /// <summary>(7.3a) The pure parts of the look's derivation: the tear edges, the edge distance, the look stream.</summary>
    public static class ClothLookDerive
    {
        /// <summary>A look stream's w for a vertex no tear edge reaches ("far"): 4.0, above the reach R and DMax of every look value within its limits (at most 1.25 and
        /// 1.30), so such a vertex is never inside the look's reach (the lead's ruling of 2026-11-12). Channel 6 is derived at run time and
        /// never saved.</summary>
        public const float Far = 4f;
        /// <summary>The graph reach of a tear edge's ends: 1.5 x DMax.</summary>
        public const double ReachFactor = 1.5;

        static long Key(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

        /// <summary>
        /// The weld by equal positions (the bits of x, y, z, with -0 as 0): one particle per distinct position, dense ids numbered by the lowest render vertex. For the look
        /// copy of a garment that is not cloth (6.6), which has no instance's weld.
        /// </summary>
        public static int[] WeldByPosition(ClothMeshArrays mesh)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));
            int n = mesh.VertexCount;
            var w = new int[n];
            var ids = new Dictionary<(int, int, int), int>();
            int Bits(float f) => f == 0f ? 0 : ClothTearLog.BitsOf(f);
            for (int v = 0; v < n; v++)
            {
                var k = (Bits(mesh.Positions[3 * v]), Bits(mesh.Positions[3 * v + 1]), Bits(mesh.Positions[3 * v + 2]));
                if (!ids.TryGetValue(k, out int id)) { id = ids.Count; ids[k] = id; }
                w[v] = id;
            }
            return w;
        }

        /// <summary>The torn weld (the lead's ruling 04:51): a source vertex keeps its particle of <paramref name="sourceWeld"/>; an added vertex of operation k is one
        /// new particle per (k, parent particle) for a split and per (k, the parents' particles) for an edge vertex, the new ids from <paramref name="firstNew"/> in the
        /// order of their first vertex. Unity-free: ClothTopology.WeldOf uses it with the untorn graph's particles; the Mono tests with <see cref="WeldByPosition"/>
        /// (firstNew = its count).</summary>
        public static int[] WeldOf(int[] sourceWeld, ClothTearLog log, ClothTornMesh torn, int firstNew)
        {
            if (sourceWeld == null) throw new ArgumentNullException(nameof(sourceWeld));
            if (torn == null) throw new ArgumentNullException(nameof(torn));
            int n = torn.SourceVertices, m = torn.VertexCount;
            if (sourceWeld.Length != n) throw new ArgumentException("a weld of " + sourceWeld.Length + " for " + n + " source vertices");
            var w = new int[m];
            Array.Copy(sourceWeld, w, n);
            int max = -1;
            for (int i = 0; i < n; i++) if (sourceWeld[i] > max) max = sourceWeld[i];
            if (firstNew <= max) throw new ArgumentException("new particles from " + firstNew + " would reuse a source particle (up to " + max + ")");
            int next = firstNew;
            int v = n;
            var keys = new Dictionary<(int op, int kind, int a, int b), int>();
            for (int k = 0; log != null && k < log.Operations.Count; k++)
                foreach (var tv in log.Operations[k].Vertices)
                {
                    var key = tv.IsSplit ? (k, 0, w[tv.A], -1) : (k, 1, Math.Min(w[tv.A], w[tv.B]), Math.Max(w[tv.A], w[tv.B]));
                    if (!keys.TryGetValue(key, out int id)) { id = next++; keys[key] = id; }
                    w[v++] = id;
                }
            if (v != m) throw new ArgumentException("the tear log adds " + (v - n) + " vertices, the torn mesh " + (m - n));
            return w;
        }

        /// <summary>The most particles a weld may name here: a bound that rejects a corrupt weld before the per-particle arrays are allocated (garment meshes are far
        /// below it).</summary>
        public const int MaxParticles = (1 << 21) - 1;

        // A triangle list in particle space (3 ints a triangle) over np particles: degenerate ones (two corners on one particle) and repeats of a particle triple (either
        // winding) dropped; the edges (A < B packed as A << 32 | B) ascending with their triangle counts. Per lowest particle a short linked list (no hashing, no sort of the whole).
        static void EdgeCounts(List<int> corners, int np, out long[] keys, out int[] counts)
        {
            int nt = corners.Count / 3;
            var tHead = new int[np];
            var eHead = new int[np];
            for (int i = 0; i < np; i++) tHead[i] = eHead[i] = -1;
            var tMid = new int[nt];
            var tHi = new int[nt];
            var tNext = new int[nt];
            var eB = new int[3 * nt];
            var eN = new int[3 * nt];
            var eNext = new int[3 * nt];
            int tn = 0, en = 0;
            void AddEdge(int a, int b)
            {
                if (a > b) { int x = a; a = b; b = x; }
                for (int x = eHead[a]; x >= 0; x = eNext[x]) if (eB[x] == b) { eN[x]++; return; }
                eB[en] = b; eN[en] = 1; eNext[en] = eHead[a]; eHead[a] = en++;
            }
            for (int t = 0; t < nt; t++)
            {
                int a = corners[3 * t], b = corners[3 * t + 1], c = corners[3 * t + 2];
                if (a == b || b == c || a == c) continue;
                int lo = Math.Min(a, Math.Min(b, c)), hi = Math.Max(a, Math.Max(b, c)), mid = a + b + c - lo - hi;
                bool seen = false;
                for (int x = tHead[lo]; x >= 0 && !seen; x = tNext[x]) seen = tMid[x] == mid && tHi[x] == hi;
                if (seen) continue;
                tMid[tn] = mid; tHi[tn] = hi; tNext[tn] = tHead[lo]; tHead[lo] = tn++;
                AddEdge(lo, mid);
                AddEdge(mid, hi);
                AddEdge(lo, hi);
            }
            keys = new long[en];
            counts = new int[en];
            int k = 0;
            var bs = new List<int>();
            var byB = Comparer<int>.Create((x, y) => eB[x].CompareTo(eB[y]));
            for (int a = 0; a < np; a++)
            {
                if (eHead[a] < 0) continue;
                bs.Clear();
                for (int x = eHead[a]; x >= 0; x = eNext[x]) bs.Add(x);
                bs.Sort(byB);
                foreach (int x in bs) { keys[k] = Key(a, eB[x]); counts[k++] = eN[x]; }
            }
        }

        /// <summary>
        /// The tear edges of <paramref name="torn"/> (the replay of the drape's log on <paramref name="source"/>) by the class rule of 6.2 (this file's head), with the
        /// definition's removed triangles <paramref name="removedSource"/> (one flag per source triangle; null: none) and «Fray the hems» <paramref name="frayHems"/>.
        /// <paramref name="weld"/> gives each render vertex of the torn mesh its particle (its first n entries the source's). Also holds the graph <see cref="Distances"/> walks.
        /// </summary>
        public static ClothLookEdges TearEdges(ClothMeshArrays source, ClothTornMesh torn, int[] weld, bool[] removedSource, bool frayHems)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (torn == null) throw new ArgumentNullException(nameof(torn));
            if (weld == null) throw new ArgumentNullException(nameof(weld));
            int n = torn.SourceVertices, m = torn.VertexCount;
            if (source.VertexCount != n) throw new ArgumentException("the source has " + source.VertexCount + " vertices, the torn mesh " + n);
            if (weld.Length != m) throw new ArgumentException("a weld of " + weld.Length + " for " + m + " vertices");
            int np = 0;
            foreach (int p in weld)
            {
                if (p < 0) throw new ArgumentException("a weld with a particle below 0");
                if (p + 1 > np) np = p + 1;
            }
            if (np > MaxParticles) throw new ArgumentException("a weld of " + np + " particles, more than " + MaxParticles);
            var res = new ClothLookEdges { Particles = np };
            // particles: their lowest render vertex's position, whether only source vertices weld into them, their render vertices
            var rep = new int[np];
            for (int i = 0; i < np; i++) rep[i] = -1;
            var sourceOnly = new bool[np];
            var count = new int[np + 1];
            for (int v = 0; v < m; v++)
            {
                int p = weld[v];
                if (rep[p] < 0) { rep[p] = v; sourceOnly[p] = true; }
                if (v >= n) sourceOnly[p] = false;
                count[p + 1]++;
            }
            res.Px = new double[3 * np];
            for (int p = 0; p < np; p++)
                if (rep[p] >= 0)
                    for (int c = 0; c < 3; c++) res.Px[3 * p + c] = torn.Position(rep[p], c);
            res.VertStart = new int[np + 1];
            for (int p = 0; p < np; p++) res.VertStart[p + 1] = res.VertStart[p] + count[p + 1];
            res.Verts = new int[m];
            var fill = (int[])res.VertStart.Clone();
            for (int v = 0; v < m; v++) res.Verts[fill[weld[v]]++] = v;

            // the torn mesh's kept triangles
            var tris = new List<int>();
            for (int s = 0; s < torn.SubMeshCount; s++)
                foreach (int v in torn.SubMeshIndices(s, removedSource)) tris.Add(weld[v]);
            EdgeCounts(tris, np, out var tornKeys, out var tornCounts);

            // the untorn drawn mesh: the source's triangles minus the removed ones, by the same weld; its islands
            var utris = new List<int>();
            int t = 0;
            foreach (var ix in source.SubMeshes)
                for (int j = 0; j + 2 < ix.Length; j += 3, t++)
                {
                    if (removedSource != null && t < removedSource.Length && removedSource[t]) continue;
                    utris.Add(weld[ix[j]]); utris.Add(weld[ix[j + 1]]); utris.Add(weld[ix[j + 2]]);
                }
            EdgeCounts(utris, np, out var untornKeys, out var untornCounts);
            var parent = new int[np];
            for (int i = 0; i < np; i++) parent[i] = i;
            int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            var inMesh = new bool[np];
            foreach (long k in untornKeys)
            {
                int a = (int)(k >> 32), b = (int)(k & 0xffffffff);
                inMesh[a] = inMesh[b] = true;
                int ra = Find(a), rb = Find(b);
                if (ra != rb) { if (ra < rb) parent[rb] = ra; else parent[ra] = rb; }
            }
            var size = new Dictionary<int, int>();
            for (int p = 0; p < np; p++) if (inMesh[p]) { int r = Find(p); size[r] = size.TryGetValue(r, out int x) ? x + 1 : 1; }
            res.Islands = size.Count;
            res.LargestIsland = size.Count == 0 ? 0 : size.Values.Max();

            var ends = new List<long>();
            for (int i = 0; i < tornKeys.Length; i++)
            {
                if (tornCounts[i] != 1) continue;
                res.Boundary++;
                long key = tornKeys[i];
                int a = (int)(key >> 32), b = (int)(key & 0xffffffff);
                int u = sourceOnly[a] && sourceOnly[b] ? Array.BinarySearch(untornKeys, key) : -1;
                if (u >= 0 && untornCounts[u] == 1)
                {
                    res.Hems++;
                    bool main = inMesh[a] && 4L * size[Find(a)] >= res.LargestIsland;
                    if (!frayHems || !main) continue;
                    res.HemsFrayed++;
                }
                ends.Add(key);
            }
            res.A = new int[ends.Count];
            res.B = new int[ends.Count];
            for (int i = 0; i < ends.Count; i++) { res.A[i] = (int)(ends[i] >> 32); res.B[i] = (int)(ends[i] & 0xffffffff); }

            // the graph Distances walks: the kept triangles' particle edges, lengths between the particles' positions (double)
            var deg = new int[np + 1];
            foreach (long k in tornKeys) { deg[(int)(k >> 32) + 1]++; deg[(int)(k & 0xffffffff) + 1]++; }
            res.AdjStart = new int[np + 1];
            for (int p = 0; p < np; p++) res.AdjStart[p + 1] = res.AdjStart[p] + deg[p + 1];
            res.Adj = new int[res.AdjStart[np]];
            res.AdjLen = new double[res.AdjStart[np]];
            var at = (int[])res.AdjStart.Clone();
            foreach (long k in tornKeys)
            {
                int a = (int)(k >> 32), b = (int)(k & 0xffffffff);
                double l = Dist(res.Px, a, b);
                res.Adj[at[a]] = b; res.AdjLen[at[a]++] = l;
                res.Adj[at[b]] = a; res.AdjLen[at[b]++] = l;
            }
            return res;
        }

        static double Dist(double[] px, int a, int b)
        {
            double dx = px[3 * b] - px[3 * a], dy = px[3 * b + 1] - px[3 * a + 1], dz = px[3 * b + 2] - px[3 * a + 2];
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>The distance in double from point (x, y, z) to the segment between particles a and b (their positions); a segment of no length: the distance to its end.</summary>
        public static double SegmentDistance(double x, double y, double z, double ax, double ay, double az, double bx, double by, double bz)
        {
            double ux = bx - ax, uy = by - ay, uz = bz - az;
            double l2 = ux * ux + uy * uy + uz * uz;
            double s = 0;
            if (l2 > 0)
            {
                s = ((x - ax) * ux + (y - ay) * uy + (z - az) * uz) / l2;
                if (s < 0) s = 0; else if (s > 1) s = 1;
            }
            double dx = x - (ax + ux * s), dy = y - (ay + uy * s), dz = z - (az + uz * s);
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        /// <summary>
        /// The edge distance d(v) of every render vertex of <paramref name="torn"/> (6.3): the least distance from v's rest position to a tear edge of
        /// <paramref name="edges"/> one of whose ends lies within graph distance 1.5 x <paramref name="dmax"/> of v's particle, in double, rounded once; <see cref="Far"/> when
        /// none is reached. <paramref name="reached"/> counts the vertices with a distance.
        /// </summary>
        public static float[] Distances(ClothTornMesh torn, ClothLookEdges edges, float dmax, out int reached)
        {
            if (torn == null) throw new ArgumentNullException(nameof(torn));
            if (edges == null) throw new ArgumentNullException(nameof(edges));
            int m = torn.VertexCount, np = edges.Particles;
            if (edges.Verts == null || edges.Verts.Length != m) throw new ArgumentException("the edges were found on another mesh");
            var best = new double[m];
            var vp = new double[3 * m];
            for (int v = 0; v < m; v++)
            {
                best[v] = double.PositiveInfinity;
                for (int c = 0; c < 3; c++) vp[3 * v + c] = torn.Position(v, c);
            }
            // per end particle its segments (CSR, particles ascending), and each segment's ends' positions
            int ns = edges.Count;
            var sStart = new int[np + 1];
            for (int s = 0; s < ns; s++) { sStart[edges.A[s] + 1]++; sStart[edges.B[s] + 1]++; }
            for (int p = 0; p < np; p++) sStart[p + 1] += sStart[p];
            var sOf = new int[2 * ns];
            var sFill = (int[])sStart.Clone();
            for (int s = 0; s < ns; s++) { sOf[sFill[edges.A[s]]++] = s; sOf[sFill[edges.B[s]]++] = s; }
            var px = edges.Px;
            var seg = new double[6 * ns];
            for (int s = 0; s < ns; s++)
                for (int c = 0; c < 3; c++) { seg[6 * s + c] = px[3 * edges.A[s] + c]; seg[6 * s + 3 + c] = px[3 * edges.B[s] + c]; }
            double reach = ReachFactor * dmax;
            var dist = new double[np];
            for (int i = 0; i < np; i++) dist[i] = double.PositiveInfinity;
            var touched = new List<int>();
            var heap = new MinHeap();
            for (int e = 0; e < np; e++)
            {
                if (sStart[e] == sStart[e + 1]) continue;
                // the particles within reach of e (Dijkstra, bounded), each tested against e's segments
                foreach (int i in touched) dist[i] = double.PositiveInfinity;
                touched.Clear();
                dist[e] = 0;
                touched.Add(e);
                heap.Clear();
                heap.Push(0, e);
                while (heap.Count > 0)
                {
                    heap.Pop(out double dp, out int p);
                    if (dp > dist[p]) continue;
                    for (int j = edges.VertStart[p]; j < edges.VertStart[p + 1]; j++)
                    {
                        int v = edges.Verts[j];
                        double x = vp[3 * v], y = vp[3 * v + 1], z = vp[3 * v + 2];
                        for (int q = sStart[e]; q < sStart[e + 1]; q++)
                        {
                            int so = 6 * sOf[q];
                            double d = SegmentDistance(x, y, z, seg[so], seg[so + 1], seg[so + 2], seg[so + 3], seg[so + 4], seg[so + 5]);
                            if (d < best[v]) best[v] = d;
                        }
                    }
                    for (int k = edges.AdjStart[p]; k < edges.AdjStart[p + 1]; k++)
                    {
                        int q = edges.Adj[k];
                        double dq = dp + edges.AdjLen[k];
                        if (dq > reach || dq >= dist[q]) continue;
                        if (double.IsPositiveInfinity(dist[q])) touched.Add(q);
                        dist[q] = dq;
                        heap.Push(dq, q);
                    }
                }
            }
            var o = new float[m];
            reached = 0;
            for (int v = 0; v < m; v++)
            {
                if (double.IsPositiveInfinity(best[v])) o[v] = Far;
                else { o[v] = (float)best[v]; reached++; }
            }
            return o;
        }

        /// <summary>
        /// The look stream (6.1): per render vertex of <paramref name="torn"/> 4 floats, its rest position (the torn arrays' position, bit for bit) and its edge distance
        /// (<paramref name="distances"/>; null: <see cref="Far"/> everywhere, a garment with small holes or no tear edge).
        /// </summary>
        public static float[] LookStream(ClothTornMesh torn, float[] distances)
        {
            if (torn == null) throw new ArgumentNullException(nameof(torn));
            int m = torn.VertexCount;
            if (distances != null && distances.Length != m) throw new ArgumentException("distances of " + distances.Length + " for " + m + " vertices");
            var o = new float[4 * m];
            for (int v = 0; v < m; v++)
            {
                o[4 * v] = torn.Position(v, 0);
                o[4 * v + 1] = torn.Position(v, 1);
                o[4 * v + 2] = torn.Position(v, 2);
                o[4 * v + 3] = distances == null ? Far : distances[v];
            }
            return o;
        }

        /// <summary>
        /// The whole derivation of a renderer's look stream: <see cref="TearEdges"/> then <see cref="Distances"/> at <paramref name="dmax"/> (ClothLookValues.DMax) then
        /// <see cref="LookStream"/>. <paramref name="edges"/> is what was found.
        /// </summary>
        public static float[] Derive(ClothMeshArrays source, ClothTornMesh torn, int[] weld, bool[] removedSource, bool frayHems, float dmax, out ClothLookEdges edges, out int reached)
        {
            edges = TearEdges(source, torn, weld, removedSource, frayHems);
            var d = Distances(torn, edges, dmax, out reached);
            return LookStream(torn, d);
        }

        // A binary min-heap of (key, particle), ties by the particle (the order does not change a result: the minima are exact).
        sealed class MinHeap
        {
            double[] key = new double[64];
            int[] val = new int[64];
            int count;

            public int Count => count;

            public void Clear() => count = 0;

            bool Less(int i, int j) => key[i] < key[j] || (key[i] == key[j] && val[i] < val[j]);

            void Swap(int i, int j)
            {
                double k = key[i]; key[i] = key[j]; key[j] = k;
                int v = val[i]; val[i] = val[j]; val[j] = v;
            }

            public void Push(double k, int p)
            {
                if (count == key.Length) { Array.Resize(ref key, 2 * count); Array.Resize(ref val, 2 * count); }
                key[count] = k;
                val[count] = p;
                int i = count++;
                while (i > 0)
                {
                    int up = (i - 1) / 2;
                    if (!Less(i, up)) break;
                    Swap(i, up);
                    i = up;
                }
            }

            public void Pop(out double k, out int p)
            {
                k = key[0];
                p = val[0];
                count--;
                key[0] = key[count];
                val[0] = val[count];
                int i = 0;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, s = i;
                    if (l < count && Less(l, s)) s = l;
                    if (r < count && Less(r, s)) s = r;
                    if (s == i) break;
                    Swap(i, s);
                    i = s;
                }
            }
        }
    }
}
