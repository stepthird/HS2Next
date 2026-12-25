// What the cloth operations write into the two cloth blocks and into a garment definition, Unity-free. The caller edits copies of the blocks (CharaCloth.Clone,
// SceneClothWorld.Clone) and hands them to one edit command each; a changed definition or drape is written as a blob into the scene's resources first (StoreDefinition, StoreDrape),
// and the entry names it. Where a particle is (a pin's sphere, a grab's nearest vertex) is the runtime's business: these take render vertex indices.
//   cloth.use        Use (adds the entry of a garment, or sets the mode of the one there), Unuse (on: false: takes every entry of the part, an inactive one too)
//   cloth.set        SetValues / SetChainValues (ClothValues: a value back at its default leaves the file), the scene's values through ClothValues.SetMany
//   cloth.pin/unpin  Pin / Unpin on the definition's multipliers (0 = pinned, 100 = 1.0), then StoreDefinition
//   cloth.grab       Grab (ids g1, g2, ...; at most 16 an entry), Release
//   cloth.seam       AddSeam / RemoveSeam (the broken list follows the indices) on the definition, SetBroken (mend: false), then StoreDefinition
//   cloth.reset      Reset (the drape goes)        a settle's end: StoreDrape
//   cloth.obstacle   SetObstacle                   hair.use: UseChain / UnuseChain
// The drape tools (7.2) write the same way:
//   cloth.masks      SetMasks (the character's body-mask switches; a block may hold them without any cloth)
//   cloth.freeze     SetFrozen / ThawAll on the drape (a freeze stroke likewise), then StoreDrape: a drape with frozen vertices, weights or added bones is written as HNCS version 2
//   cloth.flaps      SetRemoved on the definition (null restores every face), then StoreDefinition
//   cloth.def.apply  ApplyStoreRow (a store row whose key is the garment's; cloth.defMismatch otherwise); the broken seams follow by vertex pair
//   cloth.set        the new values through SetValues; resettleAuto through ClothValues.SetMany on the scene's block
//   import, duplicate RemapGrabs (the grabs whose target node came along take its new id)
// Undressing, tearing and grabbing (7.3) write the same way:
//   tear, cut, hole  AppendTear on the drape (one resolved operation applied to the working torn mesh and appended to the log; the digest follows), then StoreDrape
//   a commit         SetTornOffsets (the drape's offsets over the torn mesh: section 1 and the added vertices' section 6), then StoreDrape
//   cloth.untear     Untear (the last operation, or all: ClearTears), then StoreDrape
//   cloth.grab.move  MoveGrab (a grab's target re-targeted)
//   cloth.set        tearable, tearLimit, tearOpen through SetValues
// The tear look (7.3a) writes the same way:
//   a damage set     AppendTear of each operation with the click's group and flags (ClothTearOp.Group / Flags: HNCS section 7), then StoreDrape
//   mend             Untear (last: the last operation's group), MendOps (the «Mend» brush: the touched groups with their dependents, renumbered), then StoreDrape
//   cloth.set        tearRuns, damage through SetValues; the look's values, holes and weak spots: ClothLooks (ClothLookState.cs), ClothWeakSpots
// Hair, skirt and accessory chains (7.4, 16) write the same way:
//   hair.use         UseChain (one entry per part and ref: a part worn with another ref gets its own entry, the other stays inactive), UnuseChain (on: false: every
//                    entry of the part, inactive ones too)
//   hair.set         SetChainValues (ClothValues, scope Chain); «Reset values»: ResetChainValues (the chain table's members leave, others stay)
//   hair.paint       SetPaint (per chain root and particle: shape percent 0-400, angle degrees 0-180; the unpainted value erases), ClearPaint
//   hair.neighbors   SetNeighbours (null: the rule's); cloth.def.save {part}: ClothDefinition.PartLevel with the neighbours as HNCG section 7
//   hair.wind        ClothValues.SetWind on the scene's block
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2Next.Save;
using Newtonsoft.Json.Linq;

namespace HS2Next.Scenes.Cloth
{
    public static class ClothEdits
    {
        /// <summary>A pin's and a grab's radius, units.</summary>
        public const float MinRadius = 0.005f, MaxRadius = 1f;

        static string F(float f) => f.ToString("R", CultureInfo.InvariantCulture);

        // ---------- entries ----------

        /// <summary>
        /// The entry of garment <paramref name="key"/> in <paramref name="block"/>: a new one (definition <paramref name="def"/>, a `res/&lt;sha256&gt;.bin` name or null for the
        /// defaults) or the one there, whose mode is set (its definition stays). Null with <paramref name="why"/> when the part key names no part, the mode is unknown or the block
        /// has no room (cloth.limit).
        /// </summary>
        public static ClothPartEntry Use(CharaCloth block, ClothGarmentKey key, string mode, string def, out string why)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            why = null;
            string part = ClothPartKeys.Canonical(key.Part);
            if (part == null) { why = "no part \"" + key.Part + "\": a part is " + ClothPartKeys.List(); return null; }
            if (string.IsNullOrEmpty(key.Renderer)) { why = "a garment needs its renderer"; return null; }
            if (!JsonText.IsRef(key.Ref)) { why = "a garment needs its item's ref"; return null; }
            mode = mode ?? ClothPartEntry.ModeStill;
            if (!ClothPartEntry.Modes.Contains(mode)) { why = "mode is one of " + string.Join(", ", ClothPartEntry.Modes); return null; }
            if (def != null && !JsonText.IsResName(def)) { why = "not a res name: " + def; return null; }
            var e = block.Find(key);
            if (e != null)
            {
                e.Mode = mode;
                return e;
            }
            if (block.Parts.Count >= ClothLimits.MaxParts) { why = ClothFindings.Limit + ": more than " + ClothLimits.MaxParts + " cloth parts"; return null; }
            e = new ClothPartEntry { Part = part, Renderer = key.Renderer, Ref = key.Ref, Category = key.Category, Vertices = key.Vertices, Mode = mode, Def = def };
            block.Parts.Add(e);
            return e;
        }

        /// <summary>Takes out every entry of part <paramref name="part"/> (of renderer <paramref name="renderer"/> when given), inactive ones too; returns how many.</summary>
        public static int Unuse(CharaCloth block, string part, string renderer = null)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            return block.Parts.RemoveAll(e => ClothPartKeys.Same(e.Part, part) && (renderer == null || string.Equals(e.Renderer, renderer, StringComparison.Ordinal)));
        }

        /// <summary>Sets the mode; what stops it, or null.</summary>
        public static string SetMode(ClothPartEntry e, string mode, out bool changed)
        {
            changed = false;
            if (!ClothPartEntry.Modes.Contains(mode)) return "mode is one of " + string.Join(", ", ClothPartEntry.Modes);
            changed = !string.Equals(e.Mode, mode, StringComparison.Ordinal);
            e.Mode = mode;
            return null;
        }

        /// <summary>Sets a part's values (ClothValues, all or nothing).</summary>
        public static string SetValues(ClothPartEntry e, JObject values, out bool changed) => ClothValues.SetMany(e.Values, values, e.Part, ClothValueScope.Part, out changed);

        /// <summary>Sets a chain part's values (ClothValues, all or nothing).</summary>
        public static string SetChainValues(ClothChainEntry c, JObject values, out bool changed) => ClothValues.SetMany(c.Values, values, c.Part, ClothValueScope.Chain, out changed);

        // ---------- grabs ----------

        /// <summary>Adds a grab of render vertex <paramref name="vertex"/>; null with <paramref name="why"/> when the entry holds <see cref="ClothLimits.MaxGrabs"/> (cloth.limit),
        /// the vertex is not one of the garment's, the radius or the compliance is outside its limits.</summary>
        public static ClothGrab Grab(ClothPartEntry e, int vertex, float radius, ClothPoint to, float compliance, out string why)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            why = null;
            if (to == null) { why = "a grab needs a target"; return null; }
            if (vertex < 0 || vertex >= e.Vertices) { why = "vertex " + vertex + " is not one of the garment's " + e.Vertices; return null; }
            if (!(radius >= MinRadius && radius <= MaxRadius)) { why = ClothFindings.Limit + ": radius is from " + F(MinRadius) + " to " + F(MaxRadius); return null; }
            if (!(compliance >= 0f && compliance <= 1f)) { why = ClothFindings.Limit + ": compliance is from 0 to 1"; return null; }
            if (e.Grabs.Count >= ClothLimits.MaxGrabs) { why = ClothFindings.Limit + ": more than " + ClothLimits.MaxGrabs + " grabs on " + e.Part; return null; }
            var g = new ClothGrab { Id = e.NextGrabId(), Vertex = vertex, Radius = radius, To = to, Compliance = compliance };
            e.Grabs.Add(g);
            return g;
        }

        /// <summary>Releases grab <paramref name="grabId"/> (null: every grab of the entry); returns how many.</summary>
        public static int Release(ClothPartEntry e, string grabId = null) =>
            e.Grabs.RemoveAll(g => grabId == null || string.Equals(g.Id, grabId, StringComparison.Ordinal));

        // ---------- drape, seams ----------

        /// <summary>Drops the drape (cloth.reset); true when there was one.</summary>
        public static bool Reset(ClothPartEntry e)
        {
            bool had = e.Drape != null;
            e.Drape = null;
            return had;
        }

        /// <summary>Marks seam <paramref name="seam"/> broken or mended; true when that changed.</summary>
        public static bool SetBroken(ClothPartEntry e, int seam, bool broken)
        {
            bool has = e.Broken.Contains(seam);
            if (broken == has) return false;
            if (broken)
            {
                e.Broken.Add(seam);
                e.Broken.Sort();
            }
            else e.Broken.RemoveAll(x => x == seam);
            return true;
        }

        /// <summary>The entry's definition: read from its blob in <paramref name="res"/>, or a new one at the defaults of the entry's key when it names none. Null with
        /// <paramref name="why"/> when the blob is missing or does not read.</summary>
        public static ClothDefinition DefinitionOf(ClothPartEntry e, ResStore res, out string why)
        {
            why = null;
            if (e.Def == null) return new ClothDefinition(e.Key);
            var b = res?.Get(e.Def);
            if (b == null) { why = ClothFindings.BlobMissing + ": " + e.Def + " is not in the scene"; return null; }
            if (!ClothBlobs.TryReadDefinition(b, out var d, out string err)) { why = ClothFindings.BlobCorrupt + ": " + err; return null; }
            return d;
        }

        /// <summary>Writes <paramref name="d"/> into <paramref name="res"/> and names it in the entry; a definition at its defaults is not written and the entry names none.</summary>
        public static void StoreDefinition(ClothPartEntry e, ClothDefinition d, ResStore res)
        {
            if (d == null || d.IsDefault) { e.Def = null; return; }
            e.Def = ClothBlobs.AddTo(res, ClothBlobs.WriteDefinition(d));
        }

        /// <summary>Writes <paramref name="d"/> into <paramref name="res"/> and names it as the entry's drape (null: none). The drape is of the entry's vertex count.</summary>
        public static void StoreDrape(ClothPartEntry e, ClothDrape d, ResStore res)
        {
            if (d == null) { e.Drape = null; return; }
            if (d.Vertices != e.Vertices) throw new ArgumentException("a drape of " + d.Vertices + " vertices for a garment of " + e.Vertices);
            e.Drape = ClothBlobs.AddTo(res, ClothBlobs.WriteDrape(d));
        }

        /// <summary>Pins render vertices (multiplier 0); returns how many changed. Vertices outside the garment are left alone.</summary>
        public static int Pin(ClothDefinition d, IEnumerable<int> vertices)
        {
            var m = d.MultipliersOrDefault();
            int n = 0;
            foreach (int v in vertices ?? Enumerable.Empty<int>())
                if (v >= 0 && v < m.Length && m[v] != 0) { m[v] = 0; n++; }
            d.Multipliers = m;
            return n;
        }

        /// <summary>Unpins render vertices (multiplier 0 back to 100); null: every pinned vertex. Returns how many changed.</summary>
        public static int Unpin(ClothDefinition d, IEnumerable<int> vertices = null)
        {
            var m = d.MultipliersOrDefault();
            int n = 0;
            if (vertices == null)
            {
                for (int v = 0; v < m.Length; v++) if (m[v] == 0) { m[v] = ClothBlobs.DefaultMultiplier; n++; }
            }
            else
                foreach (int v in vertices)
                    if (v >= 0 && v < m.Length && m[v] == 0) { m[v] = ClothBlobs.DefaultMultiplier; n++; }
            d.Multipliers = m;
            return n;
        }

        /// <summary>Adds a seam or a button between render vertices <paramref name="a"/> and <paramref name="b"/>; its index, or -1 with <paramref name="why"/>.</summary>
        public static int AddSeam(ClothDefinition d, int a, int b, float brk, byte kind, out string why)
        {
            why = null;
            int n = d.Key.Vertices;
            if (a < 0 || a >= n || b < 0 || b >= n || a == b) { why = "a seam joins two different vertices of the garment's " + n; return -1; }
            if (!(brk > 1f) || float.IsInfinity(brk)) { why = "break is a stretch ratio above 1"; return -1; }
            if (kind != ClothSeam.KindSeam && kind != ClothSeam.KindButton && kind != ClothSeam.KindFastened) { why = "kind is seam or button"; return -1; }
            if (d.Seams.Count >= ClothLimits.MaxSeams) { why = ClothFindings.Limit + ": more than " + ClothLimits.MaxSeams + " seams"; return -1; }
            d.Seams.Add(new ClothSeam { A = a, B = b, Break = brk, Kind = kind });
            return d.Seams.Count - 1;
        }

        /// <summary>Removes seam <paramref name="index"/> from the definition; the entry's broken list follows (that seam leaves it, later ones move down). What stops it, or null.</summary>
        public static string RemoveSeam(ClothDefinition d, ClothPartEntry e, int index)
        {
            if (index < 0 || index >= d.Seams.Count) return "no seam " + index;
            d.Seams.RemoveAt(index);
            if (e != null)
            {
                var b = new List<int>();
                foreach (int x in e.Broken) if (x != index) b.Add(x > index ? x - 1 : x);
                b.Sort();
                e.Broken = b;
            }
            return null;
        }

        /// <summary>The index of the seam between <paramref name="a"/> and <paramref name="b"/> (either way round), or -1.</summary>
        public static int FindSeam(ClothDefinition d, int a, int b) => d.Seams.FindIndex(s => (s.A == a && s.B == b) || (s.A == b && s.B == a));

        /// <summary>
        /// The broken list of an entry whose definition goes from <paramref name="old"/> to <paramref name="now"/>: a broken seam whose vertex pair (either way round) is a seam of
        /// <paramref name="now"/> stays broken at its index there, the others are mended (ascending). Two lists that join the same pairs in the same order keep the list as it is;
        /// an unreadable <paramref name="old"/> (null) mends every seam.
        /// </summary>
        static List<int> CarryBroken(ClothDefinition old, ClothDefinition now, List<int> broken)
        {
            if (old == null) return new List<int>();
            if (old.Seams.Count == now.Seams.Count)
            {
                bool same = true;
                for (int i = 0; i < old.Seams.Count && same; i++)
                {
                    ClothSeam a = old.Seams[i], b = now.Seams[i];
                    same = (a.A == b.A && a.B == b.B) || (a.A == b.B && a.B == b.A);
                }
                if (same) return broken;
            }
            var carried = new List<int>();
            foreach (int i in broken)
            {
                if (i < 0 || i >= old.Seams.Count) continue;
                int j = FindSeam(now, old.Seams[i].A, old.Seams[i].B);
                if (j >= 0 && !carried.Contains(j)) carried.Add(j);
            }
            carried.Sort();
            return carried;
        }

        // ---------- the scene ----------

        /// <summary>Makes item <paramref name="node"/> an obstacle (shape box or mesh) or takes it out; what stops it, or null.</summary>
        public static string SetObstacle(SceneClothWorld w, string node, bool on, string shape, out bool changed)
        {
            changed = false;
            if (!JsonText.IsId(node)) return "not a node id: " + node;
            if (!on)
            {
                changed = w.Obstacles.RemoveAll(o => string.Equals(o.Node, node, StringComparison.Ordinal)) > 0;
                return null;
            }
            shape = shape ?? ClothObstacle.ShapeBox;
            if (!ClothObstacle.Shapes.Contains(shape)) return "shape is one of " + string.Join(", ", ClothObstacle.Shapes);
            var o = w.FindObstacle(node);
            if (o != null)
            {
                changed = !string.Equals(o.Shape, shape, StringComparison.Ordinal);
                o.Shape = shape;
                return null;
            }
            if (w.Obstacles.Count >= ClothLimits.MaxObstacles) return ClothFindings.Limit + ": more than " + ClothLimits.MaxObstacles + " obstacles";
            w.Obstacles.Add(new ClothObstacle { Node = node, Shape = shape });
            changed = true;
            return null;
        }

        // ---------- chains ----------

        /// <summary>
        /// The chain entry of part <paramref name="part"/> and item ref <paramref name="itemRef"/>: the one there, or a new one. (7.4) An entry of the part with another ref
        /// (a part changed since) stays as it is, inactive, beside the new one (before 7.4 its ref was overwritten). Null with
        /// <paramref name="why"/> when the part key names no part, the ref is no ref or the block holds <see cref="ClothLimits.MaxChains"/> (cloth.limit).
        /// </summary>
        public static ClothChainEntry UseChain(CharaCloth block, string part, string itemRef, out string why)
        {
            why = null;
            string p = ClothPartKeys.Canonical(part);
            if (p == null) { why = "no part \"" + part + "\": a part is " + ClothPartKeys.List(); return null; }
            if (!JsonText.IsRef(itemRef)) { why = "a chain part needs its item's ref"; return null; }
            var c = block.FindChain(p, itemRef);
            if (c != null) return c;
            if (block.Chains.Count >= ClothLimits.MaxChains) { why = ClothFindings.Limit + ": more than " + ClothLimits.MaxChains + " chain parts"; return null; }
            c = new ClothChainEntry { Part = p, Ref = itemRef };
            block.Chains.Add(c);
            return c;
        }

        /// <summary>Takes out the chain entries of part <paramref name="part"/> (of every ref: inactive ones too); returns how many.</summary>
        public static int UnuseChain(CharaCloth block, string part) => block.Chains.RemoveAll(c => ClothPartKeys.Same(c.Part, part));

        /// <summary>(7.4) «Reset values»: the chain table's members of the entry's values leave (7.1's chainBend, chainReach, chainRadius and other unknown members stay).</summary>
        public static void ResetChainValues(ClothChainEntry c, out bool changed)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            ClothValues.ResetChain(c.Values, out changed);
        }

        // ---------- (7.4) paint ----------

        /// <summary>
        /// (7.4) Paints chain <paramref name="root"/> of the entry (hair.paint, a stroke of the paint tool): <paramref name="channel"/> is
        /// <see cref="ClothPaintedChain.ShapeName"/> (percent 0-400, 100 unpainted) or <see cref="ClothPaintedChain.AngleName"/> (degrees 0-180, -1 unpainted);
        /// <paramref name="values"/> are (particle index, value) in the chain's build order (root first, tips included), the unpainted value erasing. The chain has
        /// <paramref name="particles"/> particles: an array held for another count (kept and not applied until now, hair.paintMismatch) is replaced by a fresh one of that
        /// count. An array left with no painted value goes, and a chain left with neither array and no unknown member leaves the entry. All or nothing: what stops it (an
        /// unknown channel, an empty root, a count below 1, an index outside the chain, a value outside its range: cloth.limit), or null; <paramref name="painted"/> counts the
        /// particles whose value changed, <paramref name="changed"/> whether the entry changed.
        /// </summary>
        public static string SetPaint(ClothChainEntry c, string root, int particles, string channel, IEnumerable<KeyValuePair<int, int>> values, out int painted, out bool changed)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            painted = 0;
            changed = false;
            bool angle = string.Equals(channel, ClothPaintedChain.AngleName, StringComparison.Ordinal);
            if (!angle && !string.Equals(channel, ClothPaintedChain.ShapeName, StringComparison.Ordinal)) return "a paint channel is " + ClothPaintedChain.ShapeName + " or " + ClothPaintedChain.AngleName;
            if (string.IsNullOrEmpty(root)) return "a chain is named by its root bone";
            if (particles < 1) return "a chain has at least one particle";
            var list = (values ?? Enumerable.Empty<KeyValuePair<int, int>>()).ToList();
            foreach (var kv in list)
            {
                if (kv.Key < 0 || kv.Key >= particles) return "particle " + kv.Key.ToString(CultureInfo.InvariantCulture) + " is not one of the chain's " + particles.ToString(CultureInfo.InvariantCulture);
                if (angle ? !ClothPaintedChain.IsAngle(kv.Value) : !ClothPaintedChain.IsShape(kv.Value))
                    return ClothFindings.Limit + ": " + (angle ? "an angle is -1 (unpainted) or 0 to 180 degrees" : "a shape is 0 to 400 percent (100 unpainted)");
            }
            if (c.Paint == null) c.Paint = new SortedDictionary<string, ClothPaintedChain>(StringComparer.Ordinal);
            var before = c.Paint.TryGetValue(root, out var held) ? held : null;
            var chain = before?.Clone() ?? new ClothPaintedChain();
            int unpainted = ClothPaintedChain.UnpaintedOf(channel);
            var a = chain.Get(channel);
            if (a == null || a.Length != particles)
            {
                a = new int[particles];
                for (int i = 0; i < particles; i++) a[i] = unpainted;
            }
            else a = (int[])a.Clone();
            foreach (var kv in list)
            {
                if (a[kv.Key] == kv.Value) continue;
                a[kv.Key] = kv.Value;
                painted++;
            }
            bool keep = angle ? ClothPaintedChain.AnglePainted(a) : ClothPaintedChain.ShapePainted(a);
            if (angle) chain.Angle = keep ? a : null;
            else chain.Shape = keep ? a : null;
            bool empty = chain.Shape == null && chain.Angle == null && (chain.Unknown == null || chain.Unknown.IsEmpty);
            string was = before == null ? null : PaintText(before);
            if (empty) c.Paint.Remove(root);
            else c.Paint[root] = chain;
            changed = was != (empty ? null : PaintText(chain));
            return null;
        }

        static string PaintText(ClothPaintedChain p) => System.Text.Encoding.UTF8.GetString(CanonicalJsonWriter.ToBytes("paint", p.WriteTo));

        /// <summary>(7.4) Erases the entry's paint: of chain <paramref name="root"/> (null: every chain), of <paramref name="channel"/> (null: both). Unknown members of a
        /// chain stay. Returns how many arrays went.</summary>
        public static int ClearPaint(ClothChainEntry c, string root = null, string channel = null)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            if (c.Paint == null) return 0;
            int n = 0;
            foreach (var key in c.Paint.Keys.ToList())
            {
                if (root != null && !string.Equals(key, root, StringComparison.Ordinal)) continue;
                var p = c.Paint[key]?.Clone() ?? new ClothPaintedChain();
                if ((channel == null || channel == ClothPaintedChain.ShapeName) && p.Shape != null) { p.Shape = null; n++; }
                if ((channel == null || channel == ClothPaintedChain.AngleName) && p.Angle != null) { p.Angle = null; n++; }
                if (p.Shape == null && p.Angle == null && (p.Unknown == null || p.Unknown.IsEmpty)) c.Paint.Remove(key);
                else c.Paint[key] = p;
            }
            return n;
        }

        // ---------- (7.4) neighbours ----------

        /// <summary>(7.4) Sets the entry's neighbours (hair.neighbors add / remove / reset; a copy is held; null: the rule's, as `reset`). What stops it (a pair that is not
        /// two different strands, a ring of fewer than two different strands), or null; nothing changes then. <paramref name="changed"/> says whether the entry changed.</summary>
        public static string SetNeighbours(ClothChainEntry c, ClothChainNeighbours neighbours, out bool changed)
        {
            if (c == null) throw new ArgumentNullException(nameof(c));
            changed = false;
            string why = neighbours?.Problem();
            if (why != null) return why;
            string was = c.Neighbours?.ToJson();
            string now = neighbours?.ToJson();
            c.Neighbours = neighbours?.Clone();
            changed = was != now;
            return null;
        }

        // ---------- body masks ----------

        /// <summary>
        /// Sets the character's body-mask switches (upper, lower, bra; null leaves a switch as it is) to game, off or coverage, all or nothing. What stops it (cloth.range: a state that
        /// is not one of the three), or null; <paramref name="changed"/> says whether the block changed.
        /// </summary>
        public static string SetMasks(CharaCloth block, string upper, string lower, string bra, out bool changed)
        {
            if (block == null) throw new ArgumentNullException(nameof(block));
            changed = false;
            var given = new[] { (ClothMaskSet.UpperName, upper), (ClothMaskSet.LowerName, lower), (ClothMaskSet.BraName, bra) };
            foreach (var (name, state) in given)
                if (state != null && !ClothMaskSet.IsState(state)) return ClothFindings.Range + ": " + name + " is " + string.Join(", ", ClothMaskSet.States) + ", not \"" + state + "\"";
            if (block.Masks == null) block.Masks = new ClothMaskSet();
            foreach (var (name, state) in given)
            {
                if (state == null || string.Equals(block.Masks.Get(name), state, StringComparison.Ordinal)) continue;
                block.Masks.Set(name, state);
                changed = true;
            }
            return null;
        }

        /// <summary>As <see cref="SetMasks(CharaCloth, string, string, string, out bool)"/> from an object {upper?, lower?, bra?} (JSON null leaves a switch); another member or a
        /// value that is not a string is refused (cloth.range).</summary>
        public static string SetMasks(CharaCloth block, JObject masks, out bool changed)
        {
            changed = false;
            if (masks == null) return "masks is an object {upper, lower, bra}";
            var given = new ClothMaskSet { Upper = null, Lower = null, Bra = null };
            foreach (var p in masks.Properties())
            {
                if (!ClothMaskSet.IsName(p.Name)) return ClothFindings.Range + ": the masks are " + string.Join(", ", ClothMaskSet.Names) + ", not \"" + p.Name + "\"";
                if (p.Value == null || p.Value.Type == JTokenType.Null) continue;
                if (p.Value.Type != JTokenType.String) return ClothFindings.Range + ": " + p.Name + " is " + string.Join(", ", ClothMaskSet.States);
                given.Set(p.Name, p.Value.Value<string>());
            }
            return SetMasks(block, given.Upper, given.Lower, given.Bra, out changed);
        }

        // ---------- frozen vertices, removed triangles ----------

        /// <summary>Freezes (true) or thaws (false) render vertices of a drape; returns how many changed. Vertices outside the drape are left alone; a drape left with none frozen
        /// holds no flags.</summary>
        public static int SetFrozen(ClothDrape d, IEnumerable<int> vertices, bool frozen)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            var f = d.Frozen != null && d.Frozen.Length == d.Vertices ? d.Frozen : new bool[d.Vertices];
            int n = 0;
            foreach (int v in vertices ?? Enumerable.Empty<int>())
                if (v >= 0 && v < f.Length && f[v] != frozen) { f[v] = frozen; n++; }
            d.Frozen = Array.IndexOf(f, true) >= 0 ? f : null;
            return n;
        }

        /// <summary>Thaws every vertex of a drape; returns how many were frozen.</summary>
        public static int ThawAll(ClothDrape d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            int n = d.FrozenCount;
            d.Frozen = null;
            return n;
        }

        /// <summary>
        /// Puts the removed triangles (section 5) on a definition: one flag per triangle over all submeshes, in submesh order (a copy is held); null or none set restores every face.
        /// Returns how many are removed.
        /// </summary>
        public static int SetRemoved(ClothDefinition d, bool[] removed)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            d.Removed = removed != null && Array.IndexOf(removed, true) >= 0 ? (bool[])removed.Clone() : null;
            return d.RemovedCount;
        }

        // ---------- the store ----------

        /// <summary>
        /// cloth.def.apply: puts the definition of store row <paramref name="no"/> on entry <paramref name="e"/> when the definition's key is the entry's garment: the store's bytes are
        /// copied into <paramref name="res"/> and named (a definition at its defaults names none). Returns the definition; null with <paramref name="why"/> when there is no such row
        /// ("no store row ..."), its blob is missing (cloth.blobMissing) or does not read (cloth.storeCorrupt, cloth.blobCorrupt, as the store reports them to
        /// <paramref name="findings"/>) or its key is another garment's (cloth.defMismatch); the entry is unchanged then. The entry's broken seams follow the definition: a broken seam
        /// whose vertex pair (either way round) is a seam of the applied definition stays broken at its index there; the others are mended (all when the entry's current definition
        /// cannot be read).
        /// </summary>
        public static ClothDefinition ApplyStoreRow(ClothPartEntry e, GarmentStore store, int no, ResStore res, out string why, FindingList findings = null)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            if (store == null) throw new ArgumentNullException(nameof(store));
            why = null;
            var row = store.Find(no);
            if (row == null) { why = "no store row " + no.ToString(CultureInfo.InvariantCulture); return null; }
            var f = findings ?? new FindingList();
            int had = f.Count;
            var d = store.ReadDefinition(no, out var bytes, f);
            if (d == null)
            {
                why = f.Count > had ? f[f.Count - 1].Code + ": " + f[f.Count - 1].Message : ClothFindings.BlobMissing + ": the blob of store row " + no.ToString(CultureInfo.InvariantCulture) + " is not in the store";
                return null;
            }
            if (!d.KeyMatches(e.Key)) { why = ClothFindings.DefMismatch + ": store row " + no.ToString(CultureInfo.InvariantCulture) + " is of " + d.Key + ", not of " + e.Key; return null; }
            if (e.Broken != null && e.Broken.Count > 0) e.Broken = CarryBroken(DefinitionOf(e, res, out _), d, e.Broken);
            e.Def = d.IsDefault ? null : ClothBlobs.AddTo(res, bytes);
            return d;
        }

        // ---------- grabs of copied and imported characters ----------

        /// <summary>
        /// The grabs of a copied or imported character whose target is a point of a node: a node <paramref name="map"/> holds (old id to new; the character itself among them) takes its
        /// new id; any other node stays (<paramref name="dropOthers"/> false: a duplicate, whose other nodes are in the same scene) or the grab is dropped (true: an import, whose other
        /// targets did not come along). World points stay. Every entry's grabs, inactive ones too. Returns how many took a new id; <paramref name="dropped"/> how many were dropped.
        /// </summary>
        public static int RemapGrabs(CharaCloth block, IReadOnlyDictionary<string, string> map, bool dropOthers, out int dropped)
        {
            dropped = 0;
            if (block == null) return 0;
            int moved = 0;
            foreach (var e in block.Parts)
            {
                if (e?.Grabs == null) continue;
                for (int i = e.Grabs.Count - 1; i >= 0; i--)
                {
                    var to = e.Grabs[i]?.To;
                    if (to == null || to.IsWorld || to.Key == null) continue;
                    if (map != null && map.TryGetValue(to.Key, out var id)) { to.Key = id; moved++; }
                    else if (dropOthers) { e.Grabs.RemoveAt(i); dropped++; }
                }
            }
            return moved;
        }

        /// <summary>The grabs of a duplicated character (<see cref="RemapGrabs(CharaCloth, IReadOnlyDictionary{string, string}, bool, out int)"/> keeping other targets); returns how many
        /// took a new id.</summary>
        public static int RemapGrabs(CharaCloth block, IReadOnlyDictionary<string, string> map) => RemapGrabs(block, map, false, out _);

        // ---------- (7.3) grabs re-targeted ----------

        /// <summary>Re-targets grab <paramref name="grabId"/> of the entry (cloth.grab.move); what stops it (no such grab, no target), or null; <paramref name="changed"/> says
        /// whether the target changed.</summary>
        public static string MoveGrab(ClothPartEntry e, string grabId, ClothPoint to, out bool changed)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));
            changed = false;
            if (to == null) return "a grab needs a target";
            var g = e.Grabs.Find(x => string.Equals(x.Id, grabId, StringComparison.Ordinal));
            if (g == null) return "no grab " + grabId + " on " + e.Part;
            changed = !SamePoint(g.To, to);
            g.To = to;
            return null;
        }

        static bool SamePoint(ClothPoint a, ClothPoint b) =>
            a != null && b != null && a.IsWorld == b.IsWorld &&
            (a.IsWorld ? a.At.Value.Equals(b.At.Value) : string.Equals(a.Key, b.Key, StringComparison.Ordinal) && string.Equals(a.Bone ?? "", b.Bone ?? "", StringComparison.Ordinal) && a.Offset.Equals(b.Offset));

        // ---------- (7.3) tears ----------

        /// <summary>
        /// Appends one resolved tear operation to the drape: applied to <paramref name="working"/> (the torn mesh of the drape's log on its source — ClothTearLog.Replay's, or the
        /// session's own — which it changes) and to the log, whose digest follows; the added vertices take section 6 values of -0 (the offset their parents give) until a commit sets
        /// them (<see cref="SetTornOffsets"/>); a seed of 0 becomes 1 + the operation's index. Returns the operation's index; -1 with <paramref name="why"/> when the operation does
        /// not apply (ClothTornMesh.Check), would pass a limit (cloth.limit), the drape holds a log of another version, or <paramref name="working"/> is not the drape's log
        /// on its source. Nothing changes then.
        /// </summary>
        public static int AppendTear(ClothDrape d, ClothTearOp op, ClothTornMesh working, out string why)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (working == null) throw new ArgumentNullException(nameof(working));
            if (op == null) throw new ArgumentNullException(nameof(op));
            why = null;
            if (d.TearKept.Count > 0) { why = "the drape holds a tear of a newer version: mend all its tears first"; return -1; }
            if (working.SourceVertices != d.Vertices) { why = "the working mesh has " + working.SourceVertices + " source vertices, the drape " + d.Vertices; return -1; }
            int ops = d.Tear?.Operations.Count ?? 0;
            if (working.Operations != ops || (d.Tear != null && d.Tear.Triangles != working.SourceTriangles)) { why = "the working mesh is not the drape's tear on its source"; return -1; }
            if (ops + 1 > ClothTearLog.MaxOperations) { why = ClothFindings.Limit + ": more than " + ClothTearLog.MaxOperations + " tear operations"; return -1; }
            if (op.Vertices != null && working.AddedVertices + op.Vertices.Count > d.Vertices) { why = ClothFindings.Limit + ": the tears would add more than the garment's " + d.Vertices + " vertices"; return -1; }
            if (op.PathPoints > ClothTearLog.MaxPathPoints) { why = ClothFindings.Limit + ": a path of more than " + ClothTearLog.MaxPathPoints + " points"; return -1; }
            var copy = op.Clone();
            if (copy.Seed == 0) copy.Seed = (uint)(ops + 1);
            why = working.Apply(copy);
            if (why != null) return -1;
            var log = d.Tear ?? new ClothTearLog { Vertices = d.Vertices, Triangles = working.SourceTriangles };
            log.Operations.Add(copy);
            log.Digest = working.ComputeDigest();
            d.Tear = log;
            // (7.3a) an operation with a group or a flag writes this version's section 7: a kept one of another version goes
            if (copy.HasTags) d.TagsKept = null;
            int had = d.TearOffsets?.Length ?? 0;
            var off = new float[had + 3 * copy.Vertices.Count];
            if (had > 0) Array.Copy(d.TearOffsets, off, had);
            for (int i = had; i < off.Length; i++) off[i] = -0f;
            d.TearOffsets = off;
            return ops;
        }

        /// <summary>Drops every tear of the drape (its log, the added vertices' offsets, a kept log of another version); returns how many operations it held (a kept log counts 1).</summary>
        public static int ClearTears(ClothDrape d)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            int n = d.Tear?.Operations.Count ?? (d.TearKept.Count > 0 ? 1 : 0);
            d.Tear = null;
            d.TearOffsets = null;
            d.TearKept.Clear();
            d.TagsKept = null;
            return n;
        }

        /// <summary>
        /// cloth.untear: drops the last user operation (<paramref name="last"/>; (7.3a) the last operation's group, 9.6: a whole «Quick tear» click, or the last operation alone
        /// when its group is 0, as every operation of a 7.3 / 73f log) or all of them. The remaining log is replayed on <paramref name="source"/> (its digest follows) and
        /// <paramref name="working"/> is its torn mesh (the untorn source after «Mend all»). Returns how many operations are left; -1 with <paramref name="why"/> when the log does not
        /// replay on the source (cloth.tearMismatch) or a kept log of another version is mended one by one; nothing changes then.
        /// </summary>
        public static int Untear(ClothDrape d, bool last, ClothMeshArrays source, out ClothTornMesh working, out string why)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (source == null) throw new ArgumentNullException(nameof(source));
            why = null;
            working = null;
            if (!last || d.Tear == null || d.Tear.Operations.Count <= 1)
            {
                if (last && d.Tear == null && d.TearKept.Count > 0) { why = "a tear of a newer version is mended whole: mend all"; return -1; }
                ClearTears(d);
                working = new ClothTornMesh(source);
                return 0;
            }
            return MendOps(d, d.Tear.LastGroup(), source, out working, out _, out _, out why);
        }

        /// <summary>
        /// (7.3a) Takes operations out of the drape's log (the «Mend» brush, «Mend the last tear»): <paramref name="ops"/> and every later operation that
        /// depends on them (ClothTearLog.Closure) go, the others stay with their resolved results, groups and flags, renumbered (ClothTearLog.RemoveOps); section 6 keeps the
        /// staying added vertices' values bit for bit; the digest follows. With nothing left the tear is cleared (as «Mend all»). <paramref name="working"/> is the torn mesh
        /// left (the untorn source when none), <paramref name="removed"/> the operations taken out (ascending), <paramref name="dependents"/> how many went only by dependence.
        /// Returns how many operations are left; -1 with <paramref name="why"/> when the drape holds no log this version replays (a kept log of another version: mend all) or
        /// the log does not replay on the source (cloth.tearMismatch); nothing changes then. An empty <paramref name="ops"/> changes nothing and returns the operations held.
        /// </summary>
        public static int MendOps(ClothDrape d, IEnumerable<int> ops, ClothMeshArrays source, out ClothTornMesh working, out int[] removed, out int dependents, out string why)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            if (source == null) throw new ArgumentNullException(nameof(source));
            why = null;
            working = null;
            removed = Array.Empty<int>();
            dependents = 0;
            if (d.Tear == null)
            {
                if (d.TearKept.Count > 0) { why = "a tear of a newer version is mended whole: mend all"; return -1; }
                working = new ClothTornMesh(source);
                return 0;
            }
            var log = d.Tear.RemoveOps(ops, source, out var m, out var gone, out int dep, out var keptVertices, out string code, out string w);
            if (log == null) { why = code + ": " + w; return -1; }
            removed = gone;
            dependents = dep;
            if (gone.Length == 0) { working = m; return log.Operations.Count; }
            if (log.Operations.Count == 0)
            {
                ClearTears(d);
                working = new ClothTornMesh(source);
                return 0;
            }
            var old = d.TearOffsets ?? Array.Empty<float>();
            var off = new List<float>(old.Length);
            for (int k = 0; k < keptVertices.Length; k++)
                if (keptVertices[k]) for (int c = 0; c < 3; c++) off.Add(3 * k + c < old.Length ? old[3 * k + c] : -0f);
            d.Tear = log;
            d.TearOffsets = off.ToArray();
            working = m;
            return log.Operations.Count;
        }

        /// <summary>
        /// Puts the offsets over the torn mesh on the drape (a commit): the first n into section 1, the added vertices' as section 6 values relative to the offset their parents give
        /// (ClothTearLog.ToRelative). The drape's offset of an added vertex IS the decoded value (ClothTearLog.TornOffsets): f32 relative values cannot reach every float (a parent
        /// whose sum falls half-way rounds to even), so a few decoded floats lie 1 unit in the last place from <paramref name="torn"/>; the instance takes TornOffsets after a
        /// commit. Returns how many floats of the added vertices moved (0 when every one comes back bit for bit). A value already held that gives the requested float is kept, so a
        /// second call on the decoded offsets moves nothing and writes the same bytes.
        /// </summary>
        public static int SetTornOffsets(ClothDrape d, float[] torn)
        {
            if (d == null) throw new ArgumentNullException(nameof(d));
            int n = d.Vertices, added = d.AddedVertices;
            if (torn == null || torn.Length != 3 * (n + added)) throw new ArgumentException("the offsets are " + (torn?.Length ?? 0) + " floats for " + (n + added) + " vertices");
            Array.Copy(torn, d.Offsets, 3 * n);
            if (d.Tear == null) return 0;
            var table = d.Tear.AddedTable();
            var old = d.TearOffsets;
            var rel = new float[3 * added];
            var done = new float[torn.Length];
            Array.Copy(torn, done, 3 * n);
            int moved = 0;
            for (int k = 0; k < added; k++)
            {
                var v = table[k];
                for (int c = 0; c < 3; c++)
                {
                    // the parents' decoded offsets, so the value stored is relative to what a load gives the parents
                    float parent = ClothTearLog.Lerp(done[3 * v.A + c], done[3 * v.B + c], v.T, v.IsSplit);
                    float want = torn[3 * (n + k) + c];
                    float r;
                    bool exact;
                    if (old != null && 3 * k + c < old.Length && ClothTearLog.SameBits(ClothTearLog.FromRelative(parent, old[3 * k + c]), want)) { r = old[3 * k + c]; exact = true; }
                    else r = ClothTearLog.ToRelative(parent, want, out exact);
                    rel[3 * k + c] = r;
                    done[3 * (n + k) + c] = ClothTearLog.FromRelative(parent, r);
                    if (!exact) moved++;
                }
            }
            d.TearOffsets = rel;
            return moved;
        }
    }
}
