// The tear look at run time (Phase 7.3a, 11): one object per character whose worn renderers have tear state
// (a torn cloth instance, small holes, or «Fray the hems»); a character without such a renderer has none and runs 7.3's code.
//   the block   the truth: the character's cloth block (`looks` entries and the drapes). Holes are added and removed by block edits only (the
//               ops, a damage set, a shot's unrecorded edit); this object follows the block in the part's Apply, as the instances do.
//   the stream  channel 6 (TEXCOORD6) of the renderer's own copy: rest position xyz and the edge distance (S's ClothLookDerive), written after
//               every change of the copy (a commit, a load, a mend, an undo, «Double-sided», a rebuild) in the frame of the change, never per frame
//   the copy    a cloth instance's copy; for a garment that is not cloth a look copy (6.6), owned here, released when its state empties
//   the mark    _HS2_TEAR and the look's hidden properties on every material of the renderer whose shader declares the keyword (the 21 garment
//               shaders, form 2 of 7.2); set again after the game's writers replace or edit the material copies (the hook Reapply)
//   the reveal  the coverage is flagged when what the look can cut changes; shot holes wait for a pause of RefreshMs or 4 x RefreshMs (the lead's 20:0x rule)
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HS2Next.Scenes.Runtime
{
    public sealed class ClothLook : IDisposable
    {
        /// <summary>A row's mark: drawn, or the look switched off (the weak points use their finding codes).</summary>
        public const string MarkOn = "on", MarkOff = "off";
        /// <summary>The mark: a local dynamic-branch keyword of the 21 garment shaders and the wet film (form B, 7.1); the prefix of its hidden properties (form 2 of 7.2).</summary>
        public const string KeywordName = TearLookNames.Keyword, PropertyPrefix = TearLookNames.PropertyPrefix;
        /// <summary>True for a property of the look: the bake, the snapshots and the material listings leave them out (QL9).</summary>
        public static bool IsLookProperty(string name) => name != null && name.StartsWith(PropertyPrefix, StringComparison.Ordinal);
        public static bool IsLookKeyword(string name) => name == KeywordName;
        /// <summary>The shader the URP/Lit substitute maps to (7.8's second class).</summary>
        public const string SubstituteShader = "Universal Render Pipeline/Lit";

        /// <summary>cloth.lookRefreshMs (50-2,000, default 250): the shortest time between two reveals refreshed for shot holes; the app sets it.</summary>
        public static int RefreshMs = 250;

        /// <summary>Channel-6 writes, material marks written, look copies made (since the process started); look copies and hole textures held now.</summary>
        public static long StreamWrites { get; private set; }
        public static long MarkWrites { get; private set; }
        public static long CopiesMade { get; private set; }
        public static int LookCopiesNow { get; private set; }
        public static int HoleTexturesNow { get; private set; }

        static readonly int FrayId = Shader.PropertyToID(PropertyPrefix + "Fray");
        static readonly int RagId = Shader.PropertyToID(PropertyPrefix + "Rag");
        static readonly int MiscId = Shader.PropertyToID(PropertyPrefix + "Misc");
        static readonly int HoleTexId = Shader.PropertyToID(PropertyPrefix + "HoleTex");
        static readonly int CullModeId = Shader.PropertyToID("_CullMode");
        static readonly string[] BackCullShaders =
        {
            "HS2Next/AIT Clothes Alpha True BackCull", "HS2Next/Compatible/hooh/ClotheReplicaAlpha", "HS2Next/Compatible/hooh/Clothing/RMA/Opqaue",
        };

        static readonly ConditionalWeakTable<GameObject, ClothLook> byRoot = new ConditionalWeakTable<GameObject, ClothLook>();

        // ------------------------------------------------------------ rows

        /// <summary>One worn renderer with tear state.</summary>
        public sealed class Row
        {
            public ClothGarmentKey Key { get; internal set; }
            public SkinnedMeshRenderer Smr { get; internal set; }
            /// <summary>The cloth instance on the renderer; null: not cloth (the row holds a look copy).</summary>
            public ClothInstance Instance { get; internal set; }
            /// <summary>The look copy of a garment that is not cloth (6.6); null otherwise.</summary>
            public Mesh LookCopy { get; internal set; }
            /// <summary>The block's entry (null: a torn instance at the default values).</summary>
            public ClothLookEntry Entry { get; internal set; }
            public ClothLookValues Values { get; internal set; } = new ClothLookValues();
            /// <summary>The applied small holes (the entry's first 64), as copies.</summary>
            public readonly List<ClothSmallHole> Holes = new List<ClothSmallHole>();
            /// <summary>The DMax channel 6 was computed for (0: none written).</summary>
            public float Reach { get; internal set; }
            /// <summary>on, off, cloth.look.shader, cloth.look.substitute or cloth.look.unreadable (7.8).</summary>
            public string Mark { get; internal set; } = MarkOff;
            /// <summary>A marked material culls back faces (7.8's third line).</summary>
            public bool BackCulled { get; internal set; }
            /// <summary>The tear edges of the last derivation (null: none searched: no tear and no frayed hems).</summary>
            public ClothLookEdges Edges { get; internal set; }
            public int Reached { get; internal set; }
            public double DeriveMs { get; internal set; }
            public int Derivations { get; internal set; }
            /// <summary>(Counters only; R2b, the lead's ruling of 23:2x) The last derivation split, ms: the source arrays computed (a look copy's ArraysOf), the torn
            /// mesh made, the weld (an instance's particle map copied or WeldByPosition), the stream (LookStream or ClothLookDerive.Derive), the upload (the list and
            /// SetUVs 6), the copy's triangles read; and the collections (GC.CollectionCount(0)) during it.</summary>
            public double DeriveArraysMs { get; internal set; }
            public double DeriveTornMs { get; internal set; }
            public double DeriveWeldMs { get; internal set; }
            public double DeriveStreamMs { get; internal set; }
            public double DeriveUploadMs { get; internal set; }
            public double DeriveTrianglesMs { get; internal set; }
            public int DeriveCollections { get; internal set; }
            /// <summary>Channel 6 as written: 4 floats per front vertex (rest xyz, edge distance).</summary>
            public float[] Stream { get; internal set; }
            /// <summary>The materials that carry the mark now.</summary>
            public int MarkedMaterials => marked.Count;
            public bool IsCloth => Instance != null;
            public Mesh CopyNow => Instance != null ? Instance.Copy : LookCopy;

            internal Mesh Source;               // the renderer's source mesh (look copy rows)
            internal ClothMeshArrays SourceArrays;
            internal Mesh Written;              // the mesh channel 6 was written to
            internal int WrittenVersion = -1;   // the instance's copy version then
            internal bool WrittenHems;
            internal int[] Triangles;           // the written copy's triangles (every submesh in order; front and back)
            internal Texture2D HoleTex;
            internal string ValueSig = "", HoleSig = "";
            internal bool Suspended, Unreadable;
            internal readonly List<Material> marked = new List<Material>();
            internal readonly HashSet<string> reported = new HashSet<string>(StringComparer.Ordinal);
        }

        readonly ClothChara c;
        readonly List<Row> rows = new List<Row>();
        GameObject root;
        bool revealPending;
        double lastReveal = double.NegativeInfinity, revealDue;
        bool shotPending;
        double shotFirst, shotLast;

        ClothLook(ClothChara c) { this.c = c; }

        public IReadOnlyList<Row> Rows => rows;
        public Row RowOf(ClothGarmentKey key) => rows.Find(r => r.Key.Equals(key));
        public Row RowOf(Renderer renderer) => renderer ? rows.Find(r => r.Smr == renderer) : null;

        /// <summary>Reveals the look asked for since the character's look began (tests: QG8).</summary>
        public int Reveals { get; private set; }

        static double Now() => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

        // ------------------------------------------------------------ following the block

        /// <summary>A renderer has tear state: its instance is torn, or its entry holds small holes or «Fray the hems».</summary>
        internal static bool HasTearState(ClothInstance i, ClothLookEntry e, ClothLookValues v) =>
            (i != null && i.TearOperations > 0) || (e != null && e.Holes != null && e.Holes.Count > 0) || (v != null && v.FrayHems);

        struct Want
        {
            public ClothGarmentKey Key;
            public SkinnedMeshRenderer Smr;
            public ClothInstance Inst;
            public ClothLookEntry Entry;
            public ClothLookValues Values;
        }

        /// <summary>
        /// The look of the character as the block and its instances stand: rows made, dropped or followed, each changed row derived and marked; null (and
        /// <paramref name="l"/> disposed) when nothing has tear state.
        /// </summary>
        internal static ClothLook Sync(ClothChara c, ClothLook l, CharaCloth block)
        {
            var want = Wanted(c, block);
            if (want.Count == 0 || c.R?.Root == null)
            {
                l?.Dispose();
                return null;
            }
            if (l != null && l.root != c.R.Root) { l.Dispose(); l = null; }
            l ??= new ClothLook(c);
            l.Bind();
            l.Follow(want);
            return l;
        }

        static List<Want> Wanted(ClothChara c, CharaCloth block)
        {
            var l = new List<Want>();
            var r = c.R;
            if (r == null || r.State != RealizationState.Built || r.Context == null) return l;
            var smrByKey = new Dictionary<ClothGarmentKey, SkinnedMeshRenderer>();
            foreach (var p in c.Part.WornOf(r))
                foreach (var w in p.Renderers)
                    if (!smrByKey.ContainsKey(w.Key) && c.Part.RendererOf(w) is SkinnedMeshRenderer s && s) smrByKey[w.Key] = s;
            var keys = new List<ClothGarmentKey>();
            var entries = new Dictionary<ClothGarmentKey, ClothLookEntry>();
            if (block != null)
                foreach (var e in block.AppliedLooks())
                {
                    if (!smrByKey.ContainsKey(e.Key))
                    {
                        // an entry of a worn renderer whose mesh has another vertex count: kept, not drawn, reported once per character
                        foreach (var w in smrByKey.Keys)
                        {
                            if (!ClothPartKeys.Same(w.Part, e.Key.Part) || !string.Equals(w.Renderer, e.Key.Renderer, StringComparison.Ordinal) ||
                                !string.Equals(w.Ref, e.Key.Ref, StringComparison.Ordinal) || w.Category != e.Key.Category || w.Vertices == e.Key.Vertices) continue;
                            c.Part.Runtime?.ReportOnce(FindingSeverity.Warning, ClothFindings.LookMismatch, c.NodeId,
                                "the look entry of " + e.Part + " " + e.Renderer + " holds " + e.Key.Vertices + " vertices, the worn mesh " + w.Vertices + "; kept, not drawn");
                            break;
                        }
                        continue;
                    }
                    if (entries.ContainsKey(e.Key)) continue;
                    entries[e.Key] = e;
                    keys.Add(e.Key);
                }
            foreach (var i in c.Instances) if (i.Smr && !keys.Contains(i.Key) && i.TearOperations > 0) keys.Add(i.Key);
            keys.Sort(Order);
            foreach (var k in keys)
            {
                entries.TryGetValue(k, out var e);
                var inst = c.Instances.Find(x => x.Key.Equals(k) && x.Smr);
                var v = ClothValues.Look(e?.Values, k.Part, k.Renderer);
                if (!HasTearState(inst, e, v)) continue;
                var smr = inst != null ? inst.Smr : smrByKey.TryGetValue(k, out var s2) ? s2 : null;
                if (!smr) continue;
                l.Add(new Want { Key = k, Smr = smr, Inst = inst, Entry = e, Values = v });
            }
            return l;
        }

        static int Order(ClothGarmentKey a, ClothGarmentKey b)
        {
            int x = string.CompareOrdinal(ClothPartKeys.Canonical(a.Part) ?? a.Part, ClothPartKeys.Canonical(b.Part) ?? b.Part);
            if (x != 0) return x;
            x = string.CompareOrdinal(a.Renderer, b.Renderer);
            return x != 0 ? x : a.Vertices.CompareTo(b.Vertices);
        }

        void Bind()
        {
            var r = c.R?.Root;
            if (root == r) return;
            if (root) byRoot.Remove(root);
            root = r;
            if (root) { byRoot.Remove(root); byRoot.Add(root, this); }
        }

        void Follow(List<Want> want)
        {
            bool reveal = false, shotOnly = true;
            // rows that went (or whose renderer changed)
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                var row = rows[i];
                int k = want.FindIndex(w => w.Key.Equals(row.Key));
                if (k >= 0 && want[k].Smr == row.Smr && row.Smr) continue;
                Release(row, true);
                rows.RemoveAt(i);
                reveal = true;
                shotOnly = false;
            }
            foreach (var w in want)
            {
                var row = RowOf(w.Key);
                bool fresh = row == null, byShot = false;
                if (fresh)
                {
                    row = new Row { Key = w.Key, Smr = w.Smr };
                    rows.Add(row);
                    reveal = true;
                    // the lead's 20:1x rule: a row made by a shot (only shot holes, no tear, no frayed hems) reveals as shot holes do, not at once
                    byShot = AddedOnlyShots(row.Holes, w.Entry) && (w.Inst == null || w.Inst.TearOperations == 0) && !w.Values.FrayHems;
                    if (!byShot) shotOnly = false;
                }
                row.Entry = w.Entry;
                // the instance came or went: a look copy goes or comes (6.6; QU5)
                if (row.Instance != w.Inst)
                {
                    row.Instance = w.Inst;
                    if (w.Inst != null) ReleaseLookCopy(row);
                    row.Written = null;
                    if (!byShot) shotOnly = false;
                }
                if (row.Instance == null && row.LookCopy == null && !row.Unreadable) LookCopyFor(row, out _);
                // values
                string vs = ValueSigOf(w.Values);
                bool valuesChanged = vs != row.ValueSig;
                bool reachUp = NeedsRewrite(row, w.Values);
                bool hemsChanged = row.Written != null && w.Values.FrayHems != row.WrittenHems;
                if (valuesChanged)
                {
                    if (!fresh && (row.Values.Look != w.Values.Look || row.Values.Reach != w.Values.Reach)) { reveal = true; shotOnly = false; }
                    row.Values = w.Values;
                    row.ValueSig = vs;
                }
                // holes
                string hs = HoleSigOf(w.Entry);
                if (hs != row.HoleSig)
                {
                    bool onlyShots = AddedOnlyShots(row.Holes, w.Entry);
                    row.Holes.Clear();
                    if (w.Entry != null) foreach (var h in w.Entry.AppliedHoles()) row.Holes.Add(h.Clone());
                    row.HoleSig = hs;
                    reveal = true;
                    shotOnly &= onlyShots;
                }
                // the stream
                if (NeedsDerive(row) || reachUp || hemsChanged)
                {
                    Derive(row);
                    reveal = true;
                    if (!byShot) shotOnly = false;
                }
                Mark(row);
            }
            // a session's tears coalesce by RefreshMs as before (its commit's own coverage line asks for the last one); shot holes by the lead's 20:0x rule
            if (reveal) RevealDirty(shotOnly, c.Session != null);
        }

        /// <summary>
        /// The entry's holes changed by shots alone: shot holes appended to the holes before, or (the lead's ruling of 23:0x, R2b: a merge made by a shot is a
        /// shot's change) an entry at <see cref="ClothLimits.MaxHoles"/> whose holes differ from those before only in shot holes (S's ClothLooks.AddHole merges the
        /// two nearest and appends the shot's hole; the merged one keeps the older one's source), the count not fallen. A merge that changes a hole of another
        /// source (a tool's, a damage set's) is not taken as a shot's change (it reveals at once).
        /// </summary>
        static bool AddedOnlyShots(List<ClothSmallHole> before, ClothLookEntry e)
        {
            if (e == null) return false;
            var now = new List<ClothSmallHole>(e.AppliedHoles());
            if (now.Count < before.Count) return false;
            bool kept = true;
            for (int i = 0; i < before.Count; i++) if (!SameHole(before[i], now[i])) { kept = false; break; }
            if (kept)
            {
                for (int i = before.Count; i < now.Count; i++) if (now[i].From != ClothSmallHole.FromShot) return false;
                return now.Count > before.Count;
            }
            return now.Count == ClothLimits.MaxHoles && MergedByShots(before, now);
        }

        /// <summary>The holes before and now differ only in shot holes (as multisets of centre, radius, seed and source), and they do differ.</summary>
        static bool MergedByShots(List<ClothSmallHole> before, List<ClothSmallHole> now)
        {
            var count = new Dictionary<(int, int, int, int, long, string), int>();
            foreach (var h in before)
            {
                var k = HoleKey(h);
                count[k] = count.TryGetValue(k, out int n) ? n + 1 : 1;
            }
            bool any = false;
            foreach (var h in now)
            {
                var k = HoleKey(h);
                if (count.TryGetValue(k, out int n) && n > 0) { count[k] = n - 1; continue; }
                if (h.From != ClothSmallHole.FromShot) return false;   // a hole of another source made or changed
                any = true;
            }
            foreach (var kv in count)
                if (kv.Value > 0)
                {
                    if (kv.Key.Item6 != ClothSmallHole.FromShot) return false;   // a hole of another source gone
                    any = true;
                }
            return any;
        }

        static (int, int, int, int, long, string) HoleKey(ClothSmallHole h) =>
            (BitConverter.SingleToInt32Bits(h.At.X), BitConverter.SingleToInt32Bits(h.At.Y), BitConverter.SingleToInt32Bits(h.At.Z), BitConverter.SingleToInt32Bits(h.R), h.Seed, h.From);

        static bool SameHole(ClothSmallHole a, ClothSmallHole b) => a.At.Equals(b.At) && a.R == b.R && a.Seed == b.Seed && a.From == b.From;

        static string ValueSigOf(ClothLookValues v)
        {
            var sb = new System.Text.StringBuilder(96);
            sb.Append(v.Look ? '1' : '0').Append(v.FrayHems ? '1' : '0');
            foreach (float f in new[] { v.FrayWidth, v.Threads, v.ThreadPitch, v.ThreadLength, v.Ragged, v.RaggedSize, v.EdgeTint, v.EdgeBand })
                sb.Append('|').Append(BitConverter.SingleToInt32Bits(f));
            sb.Append('|').Append(v.Seed);
            return sb.ToString();
        }

        static string HoleSigOf(ClothLookEntry e)
        {
            if (e == null) return "";
            var sb = new System.Text.StringBuilder(64);
            foreach (var h in e.AppliedHoles())
                sb.Append(BitConverter.SingleToInt32Bits(h.At.X)).Append(',').Append(BitConverter.SingleToInt32Bits(h.At.Y)).Append(',')
                  .Append(BitConverter.SingleToInt32Bits(h.At.Z)).Append(',').Append(BitConverter.SingleToInt32Bits(h.R)).Append(',').Append(h.Seed).Append(';');
            return sb.ToString();
        }

        /// <summary>The copy changed since channel 6 was written (a commit, a load, a mend, «Double-sided», a rebuild, a look copy made).</summary>
        static bool NeedsDerive(Row r)
        {
            var copy = r.CopyNow;
            if (!copy) return false;
            if (copy != r.Written) return true;
            return r.Instance != null && r.Instance.CopyVersion != r.WrittenVersion;
        }

        /// <summary>QM8: raising a value raises the reach above the one channel 6 was computed for (lowering never rewrites).</summary>
        internal static bool NeedsRewrite(Row r, ClothLookValues v) => r.Reach > 0f && v.DMax > r.Reach;

        /// <summary>Once a frame from the part's LateApply while this character has a look: a reveal held back (shots, a session's tears) is asked for when its time came.</summary>
        internal void Tick(double now)
        {
            if (revealPending && now >= revealDue) { RevealNow(now); return; }
            double rf = RefreshMs / 1000.0;
            if (shotPending && (now - shotLast >= rf || now - shotFirst >= 4.0 * rf)) RevealNow(now);
        }

        /// <summary>A reveal is held back for its time (tests).</summary>
        public bool RevealPending => revealPending || shotPending;

        /// <summary>A reveal held back by the shot rule (the masks leave the look's own change to it).</summary>
        internal bool ShotRevealPending => shotPending;

        // ------------------------------------------------------------ the light path for shot holes (R2's design 2, approved 20:44)

        /// <summary>Holes-only changes followed narrowly, and those that went to the character's Sync instead (tests).</summary>
        public static long HoleFollows, HoleFollowFallbacks;

        /// <summary>
        /// The block changed only in its small holes (the record "chara.cloth.looks" of a shot's edit): the rows whose entry's holes changed take the holes, refill
        /// their hole texture and write their own mark; a renderer's first hole makes its row as <see cref="Follow"/> does. Nothing else runs: no instance, no other
        /// row, no masks (the masks follow at the reveal), no reveal inside (shot holes reveal by the shot rule). False, with nothing changed, when the change is not
        /// of that kind (a row would lose its tear state, a value or an instance changed, a row's renderer went): the caller syncs the character.
        /// </summary>
        internal bool FollowHoles(CharaCloth block)
        {
            if (block == null || c.R?.Root == null || c.R.Root != root) { HoleFollowFallbacks++; return false; }
            var entries = new Dictionary<ClothGarmentKey, ClothLookEntry>();
            foreach (var e in block.AppliedLooks()) if (!entries.ContainsKey(e.Key)) entries[e.Key] = e;
            // what Follow would do differently: a row that goes or changes its renderer, instance or values
            foreach (var row in rows)
            {
                entries.TryGetValue(row.Key, out var e);
                var inst = c.Instances.Find(x => x.Key.Equals(row.Key) && x.Smr);
                var v = ClothValues.Look(e?.Values, row.Key.Part, row.Key.Renderer);
                if (!row.Smr || inst != row.Instance || (inst != null && inst.Smr != row.Smr) || ValueSigOf(v) != row.ValueSig || !HasTearState(inst, e, v))
                {
                    HoleFollowFallbacks++;
                    return false;
                }
            }
            var fresh = new List<Want>();
            foreach (var kv in entries)
            {
                if (RowOf(kv.Key) != null) continue;
                var e = kv.Value;
                var inst = c.Instances.Find(x => x.Key.Equals(kv.Key) && x.Smr);
                var v = ClothValues.Look(e.Values, kv.Key.Part, kv.Key.Renderer);
                if (!HasTearState(inst, e, v)) continue;
                var smr = inst != null ? inst.Smr : WornSmr(kv.Key);
                if (!smr) continue;   // not worn: Wanted leaves it out too
                fresh.Add(new Want { Key = kv.Key, Smr = smr, Inst = inst, Entry = e, Values = v });
            }
            HoleFollows++;
            bool any = false, shotOnly = true;
            foreach (var row in rows)
            {
                entries.TryGetValue(row.Key, out var e);
                row.Entry = e;
                string hs = HoleSigOf(e);
                if (hs == row.HoleSig) continue;
                bool onlyShots = AddedOnlyShots(row.Holes, e);
                row.Holes.Clear();
                if (e != null) foreach (var h in e.AppliedHoles()) row.Holes.Add(h.Clone());
                row.HoleSig = hs;
                if (NeedsDerive(row)) Derive(row);
                Mark(row);
                any = true;
                shotOnly &= onlyShots;
            }
            fresh.Sort((a, b) => Order(a.Key, b.Key));
            foreach (var w in fresh)
            {
                // as Follow makes a row (a row made by a shot reveals as shot holes do)
                var row = new Row { Key = w.Key, Smr = w.Smr };
                rows.Add(row);
                bool byShot = AddedOnlyShots(row.Holes, w.Entry) && (w.Inst == null || w.Inst.TearOperations == 0) && !w.Values.FrayHems;
                row.Entry = w.Entry;
                row.Instance = w.Inst;
                if (row.Instance == null && row.LookCopy == null && !row.Unreadable) LookCopyFor(row, out _);
                row.Values = w.Values;
                row.ValueSig = ValueSigOf(w.Values);
                foreach (var h in w.Entry.AppliedHoles()) row.Holes.Add(h.Clone());
                row.HoleSig = HoleSigOf(w.Entry);
                if (NeedsDerive(row)) Derive(row);
                Mark(row);
                any = true;
                shotOnly &= byShot;
                c.MasksStale = true;   // the masks' object follows a new row at the reveal (ClothChara.RefreshCoverage)
            }
            if (any) RevealDirty(shotOnly, c.Session != null);
            return true;
        }

        /// <summary>The worn renderer of a garment key (the first, as <see cref="Wanted"/> takes it); null when not worn.</summary>
        SkinnedMeshRenderer WornSmr(ClothGarmentKey k)
        {
            var r = c.R;
            if (r == null || r.State != RealizationState.Built || r.Context == null) return null;
            foreach (var p in c.Part.WornOf(r))
                foreach (var w in p.Renderers)
                    if (w.Key.Equals(k)) return c.Part.RendererOf(w) as SkinnedMeshRenderer;
            return null;
        }

        // ------------------------------------------------------------ the stream (6)

        /// <summary>
        /// Channel 6 of the row's copy: rest position xyz and the edge distance at the reach of the values in use (S's ClothLookDerive on the instance's torn or
        /// untorn arrays with its graph's weld, or on the look copy's source welded by position), both halves of a double-sided copy.
        /// </summary>
        internal void Derive(Row r)
        {
            var copy = r.CopyNow;
            if (!copy || !ClothMeshes.MayWrite(copy)) return;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int gc0 = System.GC.CollectionCount(0);
            double lap = 0, tArrays = 0, tTorn = 0, tWeld = 0, tStream = 0, tUpload = 0, tTris = 0;
            double Lap() { double now = sw.Elapsed.TotalMilliseconds, d = now - lap; lap = now; return d; }
            ClothMeshArrays source;
            ClothTornMesh torn;
            int[] weld;
            bool[] removed;
            bool tornNow;
            var inst = r.Instance;
            if (inst != null)
            {
                if (inst.Sim == null) return;
                source = inst.SourceArrays;
                tornNow = inst.IsTorn;
                Lap();
                torn = tornNow ? inst.Torn : new ClothTornMesh(source);
                removed = tornNow ? inst.RemovedSource : inst.Removed;
                tTorn = Lap();
                weld = inst.Sim.Graph.RenderToParticle.ToArray();
                tWeld = Lap();
            }
            else
            {
                Lap();
                if (r.SourceArrays == null) r.SourceArrays = ClothTopology.ArraysOf(r.Source);
                tArrays = Lap();
                source = r.SourceArrays;
                tornNow = false;
                torn = new ClothTornMesh(source);
                tTorn = Lap();
                removed = null;
                weld = null;
            }
            int m = torn.VertexCount;
            int total = copy.vertexCount;
            if (total != m && total != 2 * m) return;
            float dmax = r.Values.DMax;
            float[] stream;
            if (!tornNow && !r.Values.FrayHems)
            {
                // nothing to measure from: every vertex far (a garment with small holes only)
                Lap();
                stream = ClothLookDerive.LookStream(torn, null);
                tStream = Lap();
                r.Edges = null;
                r.Reached = 0;
            }
            else
            {
                Lap();
                weld ??= ClothLookDerive.WeldByPosition(source);
                tWeld += Lap();
                if (weld.Length != m) return;
                stream = ClothLookDerive.Derive(source, torn, weld, removed, r.Values.FrayHems, dmax, out var edges, out int reached);
                tStream = Lap();
                r.Edges = edges;
                r.Reached = reached;
            }
            Lap();
            var l = new List<Vector4>(total);
            for (int v = 0; v < m; v++) l.Add(new Vector4(stream[4 * v], stream[4 * v + 1], stream[4 * v + 2], stream[4 * v + 3]));
            if (total == 2 * m) for (int v = 0; v < m; v++) l.Add(l[v]);
            copy.SetUVs(6, l);
            tUpload = Lap();
            StreamWrites++;
            r.Stream = stream;
            r.Written = copy;
            r.WrittenVersion = inst != null ? inst.CopyVersion : 0;
            r.WrittenHems = r.Values.FrayHems;
            r.Reach = dmax;
            Lap();
            r.Triangles = copy.triangles;
            tTris = Lap();
            r.Derivations++;
            r.DeriveMs = sw.Elapsed.TotalMilliseconds;
            r.DeriveArraysMs = tArrays; r.DeriveTornMs = tTorn; r.DeriveWeldMs = tWeld; r.DeriveStreamMs = tStream; r.DeriveUploadMs = tUpload; r.DeriveTrianglesMs = tTris;
            r.DeriveCollections = System.GC.CollectionCount(0) - gc0;
        }

        /// <summary>Channel 6 off a copy the row no longer marks (an instance's copy whose tear state ended; QI3).</summary>
        static void ClearStream(Row r)
        {
            var copy = r.Instance != null ? r.Instance.Copy : null;
            if (copy && copy == r.Written && ClothMeshes.MayWrite(copy) && copy.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord6))
                copy.SetUVs(6, new List<Vector4>());   // an empty list removes the channel
            r.Written = null;
            r.Stream = null;
            r.Reach = 0f;
        }

        // ------------------------------------------------------------ the look copy (6.6)

        /// <summary>A copy of the renderer's source mesh, owned, on the renderer (its source noted for the instance a «Make cloth» builds later).</summary>
        internal bool LookCopyFor(Row r, out string why)
        {
            why = null;
            var smr = r.Smr;
            if (!smr) { why = "the renderer is gone"; return false; }
            var now = smr.sharedMesh;
            var src = c.Part.SourceOf(smr) ?? now;
            if (ClothMeshes.IsOwned(src)) src = null;
            if (!src) { why = ClothFindings.MeshChanged + ": " + r.Key.Renderer + " has no mesh"; return false; }
            if (!src.isReadable)
            {
                r.Unreadable = true;
                why = ClothFindings.LookUnreadable + ": " + r.Key.Renderer + " of " + r.Key.Part + ": its mesh cannot be read; no small holes or frayed hems";
                Report(r, ClothFindings.LookUnreadable, why, FindingSeverity.Warning);
                return false;
            }
            var copy = ClothMeshes.Copy(src, false);
            r.Source = src;
            r.SourceArrays = null;
            r.LookCopy = copy;
            smr.sharedMesh = copy;
            c.Part.NoteSource(smr, src);
            CopiesMade++;
            LookCopiesNow++;
            return true;
        }

        /// <summary>The look copy off the renderer (its source back unless an instance holds the renderer now) and destroyed.</summary>
        internal void ReleaseLookCopy(Row r)
        {
            var copy = r.LookCopy;
            if (!copy) { r.LookCopy = null; return; }
            var smr = r.Smr;
            if (smr && smr.sharedMesh == copy)
            {
                smr.sharedMesh = r.Source;
                c.Part.ForgetSource(smr);
            }
            else if (!smr) c.Part.ForgetSource(smr);   // a destroyed renderer's entry goes
            ClothMeshes.Destroy(copy);
            r.LookCopy = null;
            if (r.Written == copy) { r.Written = null; r.Stream = null; r.Reach = 0f; }
            LookCopiesNow--;
        }

        void Release(Row r, bool clearStream)
        {
            Unmark(r);
            if (r.LookCopy) ReleaseLookCopy(r);
            else if (clearStream) ClearStream(r);
            if (r.HoleTex) { DestroyTex(r.HoleTex); r.HoleTex = null; HoleTexturesNow--; }
        }

        static void DestroyTex(Texture t)
        {
            if (!t) return;
            if (Application.isPlaying) Object.Destroy(t); else Object.DestroyImmediate(t);
        }

        // ------------------------------------------------------------ the mark (7)

        /// <summary>The keyword of the look on a material's shader (invalid: the shader cannot draw the look).</summary>
        public static UnityEngine.Rendering.LocalKeyword KeywordOf(Material m)
        {
            var sh = m ? m.shader : null;
            return sh ? sh.keywordSpace.FindKeyword(KeywordName) : default;
        }

        /// <summary>
        /// The mark on every material of the row's renderer whose shader declares it: the keyword, the three vectors (S's Uniforms) and the row's hole texture;
        /// the look switched off, a suspended instance or an unreadable mesh: no mark. Classifies the row (7.8) and refreshes the renderer's wet film.
        /// </summary>
        internal void Mark(Row r)
        {
            var smr = r.Smr;
            if (!smr) return;
            bool drawable = !r.Unreadable && !r.Suspended && r.Written != null && r.Written == r.CopyNow;
            bool on = drawable && r.Values.Look;
            var mats = smr.sharedMaterials;
            bool any21 = false, substitute = false, back = false;
            var now = new List<Material>();
            // the row's hole texture, filled once for all the materials it marks (only when one is marked)
            Texture2D holeTex = null;
            bool holeTexDone = false;
            foreach (var m in mats)
            {
                if (!m || !m.shader) continue;
                var kw = KeywordOf(m);
                if (!kw.isValid)
                {
                    substitute |= m.shader.name == SubstituteShader;
                    continue;
                }
                any21 = true;
                back |= m.HasProperty(CullModeId) ? m.GetFloat(CullModeId) == 2f : Array.IndexOf(BackCullShaders, m.shader.name) >= 0;
                if (!on || now.Contains(m)) continue;
                now.Add(m);
                if (!holeTexDone) { holeTex = HoleTexture(r); holeTexDone = true; }
                Put(m, kw, r, holeTex);
            }
            // materials this row marked before and that it does not mark now (the look off, a slot moved off the 21): back to plain
            foreach (var m in r.marked) if (m && !now.Contains(m)) Plain(m);
            r.marked.Clear();
            r.marked.AddRange(now);
            r.BackCulled = back;
            if (r.Unreadable) r.Mark = ClothFindings.LookUnreadable;
            else if (!any21)
            {
                r.Mark = substitute ? ClothFindings.LookSubstitute : ClothFindings.LookShader;
                Report(r, r.Mark, substitute
                    ? r.Key.Renderer + ": drawn by the substitute shader (URP/Lit); tears show as plain cuts, no fray"
                    : r.Key.Renderer + ": this shader cannot draw the frayed look; tears show as plain cuts and small holes are not drawn", FindingSeverity.Info);
            }
            else r.Mark = on ? MarkOn : MarkOff;
            WetFilm.RefreshOf(smr);
        }

        void Put(Material m, UnityEngine.Rendering.LocalKeyword kw, Row r, Texture2D holes)
        {
            var u = r.Values.Uniforms(r.Holes.Count);
            m.SetVector(FrayId, new Vector4(u[0], u[1], u[2], u[3]));
            m.SetVector(RagId, new Vector4(u[4], u[5], u[6], u[7]));
            m.SetVector(MiscId, new Vector4(u[8], u[9], u[10], u[11]));
            m.SetTexture(HoleTexId, holes);
            if (!m.IsKeywordEnabled(kw)) m.SetKeyword(kw, true);
            MarkWrites++;
        }

        /// <summary>A material back to plain: the keyword off, the three vectors at the shader's defaults, no hole texture.</summary>
        static void Plain(Material m)
        {
            var kw = KeywordOf(m);
            if (kw.isValid && m.IsKeywordEnabled(kw)) m.SetKeyword(kw, false);
            var sh = m.shader;
            foreach (int id in new[] { FrayId, RagId, MiscId })
            {
                int i = sh ? sh.FindPropertyIndex(NameOf(id)) : -1;
                if (i >= 0) m.SetVector(id, sh.GetPropertyDefaultVectorValue(i));
            }
            if (m.HasProperty(HoleTexId)) m.SetTexture(HoleTexId, null);
            MarkWrites++;
        }

        static string NameOf(int id) => id == FrayId ? PropertyPrefix + "Fray" : id == RagId ? PropertyPrefix + "Rag" : PropertyPrefix + "Misc";

        void Unmark(Row r)
        {
            foreach (var m in r.marked) if (m) Plain(m);
            r.marked.Clear();
            if (r.Smr) WetFilm.RefreshOf(r.Smr);
        }

        /// <summary>The row's 64 x 1 RGBAFloat hole texture (rest centre xyz, radius), point and clamp; null without holes.</summary>
        Texture2D HoleTexture(Row r)
        {
            if (r.Holes.Count == 0)
            {
                if (r.HoleTex) { DestroyTex(r.HoleTex); r.HoleTex = null; HoleTexturesNow--; }
                return null;
            }
            if (!r.HoleTex)
            {
                r.HoleTex = NewHoleTexture("cloth.look holes " + r.Key.Renderer);
                HoleTexturesNow++;
            }
            var l = new List<Vector4>(r.Holes.Count);
            foreach (var h in r.Holes) l.Add(new Vector4(h.At.X, h.At.Y, h.At.Z, h.R));
            FillHoles(r.HoleTex, l);
            return r.HoleTex;
        }

        void Report(Row r, string code, string message, FindingSeverity s)
        {
            if (!r.reported.Add(code)) return;
            c.Part.Runtime?.Report(s, code, c.NodeId, message);
        }

        /// <summary>Every row's mark again (the game's writers replaced or edited the material copies: a build, a part reload, a 6.4 edit, a clothes state).</summary>
        internal void ReapplyMarks()
        {
            foreach (var r in rows)
            {
                // a replaced material is not this row's any more: forget it without touching it (it may be gone or belong to the game again)
                var cur = r.Smr ? r.Smr.sharedMaterials : Array.Empty<Material>();
                r.marked.RemoveAll(m => !m || Array.IndexOf(cur, m) < 0);
                Mark(r);
            }
        }

        /// <summary>The hook (with ClothMasks.Reapply, where the game's mask and material writers end): a character with a look marks its materials again.</summary>
        public static void Reapply(GameObject charaRoot)
        {
            if (!charaRoot || !byRoot.TryGetValue(charaRoot, out var l)) return;
            l.ReapplyMarks();
        }

        /// <summary>The character is drawn for a thumbnail or the default pose: its instances show their source meshes (no channel 6), so their rows are unmarked.</summary>
        internal void Suspend()
        {
            foreach (var r in rows)
            {
                if (r.Instance == null) continue;
                r.Suspended = true;
                Mark(r);
            }
        }

        internal void Resume()
        {
            foreach (var r in rows)
            {
                if (!r.Suspended) continue;
                r.Suspended = false;
                Mark(r);
            }
        }

        // ------------------------------------------------------------ points between world and rest space

        /// <summary>The rest position at a point of a drawn triangle of the row's copy (channel 6 xyz interpolated; before any stream, the source positions).</summary>
        internal bool RestOf(Row r, int copyTriangle, Vector3 bary, out float3 rest)
        {
            rest = default;
            var tris = r.Triangles;
            if (tris == null || copyTriangle < 0 || 3 * copyTriangle + 2 >= tris.Length || r.Stream == null) return false;
            int m = r.Stream.Length / 4;
            double x = 0, y = 0, z = 0;
            for (int k = 0; k < 3; k++)
            {
                int v = tris[3 * copyTriangle + k];
                if (v >= m) v -= m;
                if (v < 0 || v >= m) return false;
                double b = bary[k];
                x += b * r.Stream[4 * v]; y += b * r.Stream[4 * v + 1]; z += b * r.Stream[4 * v + 2];
            }
            rest = new float3((float)x, (float)y, (float)z);
            return true;
        }

        /// <summary>
        /// (The lead's 19:53 ruling "small holes stay small") A small hole's scale sigma under the row's look values: S's pure function, min(1, r / (2 ragged +
        /// frayWidth)), 1 when that sum is 0. The reveal compares a hole by (|p - c| - r) / sigma, as the shader does.
        /// </summary>
        public static float HoleScaleOf(ClothLookValues v, float r) => v == null ? 1f : (float)v.HoleScale(r);

        /// <summary>
        /// A world point snapped to garment <paramref name="key"/> as drawn now (within <paramref name="snap"/>) and mapped to rest space: the instance's drape
        /// skinned now (EN11's WorldNow), else the renderer's mesh skinned on the CPU. For cloth.holes {add} and the mend brush's points.
        /// </summary>
        internal static bool RestAt(ClothChara c, ClothGarmentKey key, Vector3 world, float snap, out float3 rest, out string why)
        {
            rest = default;
            why = null;
            var inst = c.Instances.Find(x => x.Key.Equals(key));
            Vector3[] pos;
            int[] idx;
            float[] restPos;   // 3 per vertex
            if (inst != null && inst.Sim != null)
            {
                int np = inst.Sim.Graph.ParticleCount;
                var x = new NativeArray<float3>(np, Allocator.TempJob);
                try
                {
                    inst.WorldNow(x);
                    var rp = inst.Sim.Graph.RenderToParticle;
                    pos = new Vector3[rp.Length];
                    for (int v = 0; v < rp.Length; v++) pos[v] = x[rp[v]];
                }
                finally { x.Dispose(); }
                // the drawn triangles only: the definition's removed triangles (untorn instances) are not drawn
                var si = inst.SourceIndices;
                var rem = inst.Removed;
                var il = new List<int>(si.Length);
                for (int t = 0; t < si.Length / 3; t++)
                {
                    if (rem != null && t < rem.Length && rem[t]) continue;
                    il.Add(si[3 * t]); il.Add(si[3 * t + 1]); il.Add(si[3 * t + 2]);
                }
                idx = il.ToArray();
                var sp = inst.SourcePositions;
                restPos = new float[3 * sp.Length];
                for (int v = 0; v < sp.Length; v++) { restPos[3 * v] = sp[v].x; restPos[3 * v + 1] = sp[v].y; restPos[3 * v + 2] = sp[v].z; }
            }
            else
            {
                var row = c.Look?.RowOf(key);
                SkinnedMeshRenderer smr = row?.Smr;
                if (!smr)
                    foreach (var p in c.Part.WornOf(c.R))
                        foreach (var w in p.Renderers)
                            if (!smr && w.Key.Equals(key)) smr = c.Part.RendererOf(w);   // the first, as Wanted takes it
                if (!smr) { why = "the garment is not worn"; return false; }
                var mesh = smr.sharedMesh;
                var src = c.Part.SourceOf(smr) ?? mesh;
                if (!mesh || !mesh.isReadable || !src || !src.isReadable) { why = ClothFindings.LookUnreadable + ": " + key.Renderer + ": its mesh cannot be read"; return false; }
                var sk = ClothReference.Skinned(smr, mesh);
                pos = sk.Positions;
                idx = sk.Indices;
                var sv = src.vertices;
                restPos = new float[3 * sv.Length];
                for (int v = 0; v < sv.Length; v++) { restPos[3 * v] = sv[v].x; restPos[3 * v + 1] = sv[v].y; restPos[3 * v + 2] = sv[v].z; }
            }
            float best = snap * snap;
            int bt = -1;
            float3 bb = default;
            float3 p0 = world;
            for (int t = 0; t + 2 < idx.Length; t += 3)
            {
                float3 q = ClothKernel.ClothMath.ClosestOnTriangle(p0, pos[idx[t]], pos[idx[t + 1]], pos[idx[t + 2]], out var bary);
                float d2 = math.distancesq(p0, q);
                if (d2 <= best) { best = d2; bt = t; bb = bary; }
            }
            if (bt < 0) { why = "no point of " + key.Renderer + " lies within " + snap.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + " of the point"; return false; }
            int nv = restPos.Length / 3;
            double rx = 0, ry = 0, rz = 0;
            for (int k = 0; k < 3; k++)
            {
                int v = idx[bt + k];
                if (v >= nv) v -= nv;
                rx += bb[k] * restPos[3 * v]; ry += bb[k] * restPos[3 * v + 1]; rz += bb[k] * restPos[3 * v + 2];
            }
            rest = new float3((float)rx, (float)ry, (float)rz);
            return true;
        }

        /// <summary>
        /// (Stage 4, the «Mend» brush, 9.5) The operations of the row's tear log touched by the brush: an operation one of whose added vertices (its particle as
        /// drawn now) or path points (bind space: each at the drawn position of the source vertex nearest it in rest space, moved by its rest offset) lies within
        /// <paramref name="radius"/> of one of <paramref name="worldPoints"/>. Ascending log indices; empty when the row's garment is not torn or not simulated.
        /// The caller takes the touched operations' groups and their dependents (S's GroupsOf and MendOps).
        /// </summary>
        public List<int> TouchedOps(Row r, IReadOnlyList<Vector3> worldPoints, float radius)
        {
            var hit = new List<int>();
            var inst = r?.Instance;
            if (inst == null || !inst.IsTorn || inst.Sim == null || worldPoints == null || worldPoints.Count == 0 || !(radius >= 0f)) return hit;
            var log = inst.TornLog;
            var torn = inst.Torn;
            int n = torn.SourceVertices, m = torn.VertexCount;
            var rp = inst.Sim.Graph.RenderToParticle;
            var x = new NativeArray<float3>(inst.Sim.Graph.ParticleCount, Allocator.TempJob);
            var pos = new Vector3[rp.Length];
            try { inst.WorldNow(x); for (int v = 0; v < rp.Length; v++) pos[v] = x[rp[v]]; }
            finally { x.Dispose(); }
            float r2 = radius * radius;
            bool Near(Vector3 p)
            {
                for (int i = 0; i < worldPoints.Count; i++) if ((p - worldPoints[i]).sqrMagnitude <= r2) return true;
                return false;
            }
            var rest = inst.SourcePositions;
            int restCount = Math.Min(rest.Length, Math.Min(n, pos.Length));
            int first = n;
            for (int k = 0; k < log.Operations.Count; k++)
            {
                var op = log.Operations[k];
                int cnt = op.Vertices.Count;
                bool touched = false;
                for (int v = first; v < first + cnt && v < m && v < pos.Length && !touched; v++) touched = Near(pos[v]);
                for (int i = 0; i < op.PathPoints && !touched; i++)
                {
                    var p = new float3(op.Path[3 * i], op.Path[3 * i + 1], op.Path[3 * i + 2]);
                    int best = -1;
                    float bd = float.PositiveInfinity;
                    for (int v = 0; v < restCount; v++) { float d = math.distancesq(rest[v], p); if (d < bd) { bd = d; best = v; } }
                    if (best >= 0) touched = Near(pos[best] + (Vector3)(p - rest[best]));
                }
                if (touched) hit.Add(k);
                first += cnt;
            }
            return hit;
        }

        // ------------------------------------------------------------ the reveal (11)

        /// <summary>
        /// What the look can cut changed. Holes made by shots (<paramref name="shot"/>; the lead's 20:0x ruling, a deviation from 10.4 item 3): the reveal waits
        /// until no new shot hole has come for <see cref="RefreshMs"/>, or until the oldest shot hole without a reveal is 4 x RefreshMs old, never sooner (so a
        /// burst pays one reveal a second and one within RefreshMs of its last hit; QG8). A session's tears (<paramref name="session"/>): at most once per
        /// RefreshMs, the last within RefreshMs (as before). Everything else: now (a user's own edit takes a held-back shot reveal with it).
        /// </summary>
        internal void RevealDirty(bool shot, bool session = false)
        {
            double now = Now();
            if (shot)
            {
                if (!shotPending) { shotPending = true; shotFirst = now; }
                shotLast = now;
                return;
            }
            if (!session || now - lastReveal >= RefreshMs / 1000.0) { RevealNow(now); return; }
            if (!revealPending) { revealPending = true; revealDue = lastReveal + RefreshMs / 1000.0; }
        }

        void RevealNow(double now)
        {
            revealPending = false;
            shotPending = false;
            lastReveal = now;
            Reveals++;
            c.CoverageDirty = true;
        }

        /// <summary>A row whose look can cut its garment now (drawn by one of the 21, the look on, a stream written): the reveal's clause applies to it.</summary>
        internal static bool Cuts(Row r) => r != null && r.Mark == MarkOn && r.Stream != null;

        /// <summary>A source garment of clothes kind <paramref name="kind"/> (0 top, 1 bottom) has a row whose look cuts it.</summary>
        internal bool CutsKind(int kind)
        {
            string part = ClothPartKeys.Canonical("clothes:" + kind);
            foreach (var r in rows) if (Cuts(r) && ClothPartKeys.Same(r.Key.Part, part)) return true;
            return false;
        }

        // ------------------------------------------------------------ the bake's record (15.4)

        /// <summary>
        /// The tear look a renderer draws now, as the bake stores it: the 12 values of its mark and its small holes (rest centre xyz, radius); false when the
        /// renderer carries no mark (no row, the look off, a shader outside the 21).
        /// </summary>
        public static bool RecordOf(Renderer renderer, out float[] values, out List<Vector4> holes)
        {
            values = null;
            holes = null;
            if (!renderer) return false;
            for (var t = renderer.transform; t; t = t.parent)
            {
                if (!byRoot.TryGetValue(t.gameObject, out var l)) continue;
                var r = l.RowOf(renderer);
                if (r == null || r.Mark != MarkOn || r.marked.Count == 0) return false;
                values = r.Values.Uniforms(r.Holes.Count);
                holes = new List<Vector4>(r.Holes.Count);
                foreach (var h in r.Holes) holes.Add(new Vector4(h.At.X, h.At.Y, h.At.Z, h.R));
                return true;
            }
            return false;
        }

        /// <summary>
        /// A rebuilt item's materials take a baked renderer's look (15.4): the keyword, the three vectors from <paramref name="values"/> and a hole texture made
        /// from <paramref name="holes"/> (added to <paramref name="owned"/>), on every material whose shader declares the mark.
        /// </summary>
        public static int ApplyRecord(Material[] materials, float[] values, IReadOnlyList<Vector4> holes, List<Object> owned)
        {
            if (materials == null || values == null || values.Length < 12) return 0;
            Texture2D tex = null;
            int n = 0;
            foreach (var m in materials)
            {
                var kw = KeywordOf(m);
                if (!kw.isValid) continue;
                if (holes != null && holes.Count > 0 && !tex)
                {
                    tex = NewHoleTexture("cloth.look holes (item)");
                    FillHoles(tex, holes);
                    owned?.Add(tex);
                }
                m.SetVector(FrayId, new Vector4(values[0], values[1], values[2], values[3]));
                m.SetVector(RagId, new Vector4(values[4], values[5], values[6], values[7]));
                m.SetVector(MiscId, new Vector4(values[8], values[9], values[10], values[11]));
                m.SetTexture(HoleTexId, tex);
                m.SetKeyword(kw, true);
                n++;
            }
            return n;
        }

        static Texture2D NewHoleTexture(string name) =>
            new Texture2D(ClothLimits.MaxHoles, 1, TextureFormat.RGBAFloat, false, true) { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };

        static void FillHoles(Texture2D tex, IReadOnlyList<Vector4> holes)
        {
            var px = new float[4 * ClothLimits.MaxHoles];
            for (int k = 0; k < holes.Count && k < ClothLimits.MaxHoles; k++) { px[4 * k] = holes[k].x; px[4 * k + 1] = holes[k].y; px[4 * k + 2] = holes[k].z; px[4 * k + 3] = holes[k].w; }
            tex.SetPixelData(px, 0);
            tex.Apply(false, false);
        }

        // ------------------------------------------------------------ off

        /// <summary>Every row released: marks off, look copies off the renderers and destroyed, hole textures destroyed, channel 6 off the instances' copies.</summary>
        public void Dispose()
        {
            foreach (var r in rows) Release(r, true);
            rows.Clear();
            if (root) byRoot.Remove(root);
            root = null;
        }
    }

    public sealed partial class ClothChara
    {
        /// <summary>(7.3a) The tear look of the character; null when no worn renderer has tear state.</summary>
        public ClothLook Look { get; private set; }
        /// <summary>(7.3a) A copy changed (an instance's) since the look last followed: the part's LateApply runs <see cref="RefreshLook"/>.</summary>
        internal bool LookPending;

        /// <summary>(7.3a) The look as the block and the instances stand (the end of Sync, before the masks).</summary>
        internal void SyncLook(CharaCloth block)
        {
            LookPending = false;
            Look = ClothLook.Sync(this, Look, block);
        }

        // RefreshLook (ClothMasks.cs): SyncLook and the masks' game column again after an instance's copy changed outside Sync

        internal void DropLook()
        {
            LookPending = false;
            Look?.Dispose();
            Look = null;
        }
    }
}
