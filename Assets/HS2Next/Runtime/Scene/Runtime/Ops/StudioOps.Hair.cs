// StudioOps, hair physics (Phase 7.4; 7.1's hair.use and hair.set moved here): what the hair.* commands and the hair physics panel do
// to a character's chain entries and to the scene's wind, so all of them work with the bridge off. What lasts is an edit of the character's cloth block (one
// ClothEditCommand, labels «Hair physics», «Paint hair stiffness», «Paint movable angle», «Hair neighbours») or of the scene's (ClothWorldEditCommand, «Wind»),
// made with the rules of ClothEdits and ClothValues; the runtime follows the block (ChainInstance), so a result read after ApplyNow sees the edit. Not edits: the
// A/B switch (ClothPart.Compare), the reads, a wind ramp's frames. The part's entry is the chain entry of the ref the character wears; an entry of another ref is
// inactive (missing: kept and written back unchanged, spec 15.3) and is not edited. Refusals as StudioOps.Cloth's header (not_found, wrong_kind, bad_args with
// cloth.limit, unavailable, busy).
// The wind's ramp (hair.wind with over, spec 9): a runtime part ticks on the scene clock and writes the scene's wind without an entry each frame, linear per value
// from the values at the call to the target (the yaw by the shorter way; the seed and the map at once), the exact target at its end; a recorded call makes its one
// «Wind» entry at the call (the block before -> the target), a timed call none; any other change of the scene's cloth block, a load or a clear stops it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Motion.DynamicBones;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>One chain entry of a character's block as cloth.status reads it (7.1's row).</summary>
    public sealed class ClothChainStatusRow
    {
        public string Key, Part;
        public int Chains, Particles;
        public bool Active;
    }

    /// <summary>A part of a hair.use: its canonical key and its instance after the edit (null when off or not built).</summary>
    public sealed class HairUseRow
    {
        public string Part;
        public ChainInstance Instance;
    }

    /// <summary>A chain entry as hair.status reads it: the worn ref's entry with its instance, or an inactive entry (missing).</summary>
    public sealed class HairStatusRow
    {
        public string Key, Part, Ref;
        public ClothChainEntry Entry;
        /// <summary>The instance built now; null when missing or not built.</summary>
        public ChainInstance Instance;
        public bool Missing;
        /// <summary>field, fitted, pending or off.</summary>
        public string Body = StudioOps.HairBodyOff;
        public int Garments;
        /// <summary>The entry's values as they act.</summary>
        public ClothChainValues Values;
        public readonly List<string> Findings = new List<string>();
    }

    /// <summary>A part's neighbours: the rule (ring, bundle, definition, none), the strand pairs and the rings as strand names.</summary>
    public sealed class HairNeighboursRow
    {
        public string Rule;
        public List<string[]> Pairs = new List<string[]>();
        public List<string[]> Rings = new List<string[]>();
    }

    /// <summary>A chain instance as hair.state reads it.</summary>
    public sealed class HairStateRow
    {
        public Vector3[] Positions;
        public bool Asleep;
        public string Body;
        public int Garments;
        public List<int> InsideGarment;
    }

    /// <summary>A renderer weighted to bones a cloth part's chains hold still (EN7, spec 13).</summary>
    public sealed class SharedChainBonesRow
    {
        public string Key, Part, Renderer;
        public List<string> Bones = new List<string>();
    }

    public sealed partial class StudioOps
    {
        /// <summary>The body a part's chains collide with (hair.status body).</summary>
        public const string HairBodyField = "field", HairBodyFitted = "fitted", HairBodyPending = "pending", HairBodyOff = "off";
        /// <summary>The operations of hair.paint and hair.neighbors; the channels and the views of hair.compare.</summary>
        public const string HairPaintAdd = "add", HairPaintSet = "set", HairPaintErase = "erase";
        public const string HairNeighboursList = "list", HairNeighboursAdd = "add", HairNeighboursRemove = "remove", HairNeighboursReset = "reset";
        public const string HairShowGame = "game", HairShowPhysics = "physics";
        /// <summary>hair.paint's brush radius (units) and its steps; the longest wind ramp (s).</summary>
        public const float HairBrushMin = 0.05f, HairBrushMax = 2f, HairWindOverMax = 60f;

        // ------------------------------------------------------------ the part's entry

        /// <summary>The worn part of a built character (null when the part is not worn); fail = unavailable when not built.</summary>
        ClothWornPart HairWornPart(ClothPart part, string nodeId, string canonical, out OpResult fail)
        {
            var worn = ClothWorn(part, nodeId, out fail);
            return worn?.FirstOrDefault(p => ClothPartKeys.Same(p.Part, canonical));
        }

        /// <summary>
        /// The chain entry of the worn ref of a part in <paramref name="block"/>: not_found when the part has none (not under hair physics) or only inactive ones
        /// (another ref: its settings are kept until it is worn again); unavailable when the character is not built.
        /// </summary>
        ClothChainEntry HairEntry(ClothPart part, CharaCloth block, string nodeId, string canonical, out OpResult fail)
        {
            if (block.ChainsOf(canonical).Count == 0)
            {
                fail = OpResult.NotFound("the chains of " + canonical + " are not under hair physics: hair.use first", "part");
                return null;
            }
            var wp = HairWornPart(part, nodeId, canonical, out fail);
            if (fail != null) return null;
            var e = wp != null ? block.FindChain(canonical, wp.Ref) : null;
            if (e == null) fail = OpResult.NotFound("the chains of " + canonical + " are not worn: their settings are kept until the part is worn again", "part");
            return e;
        }

        /// <summary>The instance of a part's chains, or not_found (the part is not under hair physics, or not built).</summary>
        ChainInstance HairInstance(string nodeId, string partKey, out string canonical, out OpResult fail)
        {
            canonical = null;
            var part = ClothChara(nodeId, out _, out fail);
            if (part == null) return null;
            canonical = ClothPartKeys.Canonical(partKey);
            if (canonical == null) { fail = ClothBadPart(partKey); return null; }
            if (ClothWorn(part, nodeId, out fail) == null) return null;
            var ch = part.ChainInstanceOf(nodeId, canonical);
            if (ch == null) fail = OpResult.NotFound("the chains of " + canonical + " are not under hair physics: hair.use first", "part");
            return ch;
        }

        // ------------------------------------------------------------ reads

        /// <summary>The chain rows of a character's block (of one part when given) as cloth.status lists them (7.1's rows); null for a node that is no character.</summary>
        public List<ClothChainStatusRow> ClothChainStatus(string nodeId, string partKey = null)
        {
            var block = ClothBlock(nodeId);
            if (block == null) return null;
            var part = ClothPart;
            rt.ApplyNow();
            var rows = new List<ClothChainStatusRow>();
            foreach (var c in block.AppliedChains())
            {
                if (partKey != null && !ClothPartKeys.Same(c.Part, partKey)) continue;
                var ch = part?.Chain(nodeId, c.Part);
                rows.Add(new ClothChainStatusRow { Key = nodeId, Part = c.Part, Chains = ch?.Chains ?? 0, Particles = ch?.Particles ?? 0, Active = ch != null && ch.Active });
            }
            return rows;
        }

        /// <summary>The body an instance's chains collide with (R's ChainInstance.BodyState): field (the skinned field), fitted (7.1's fitted shapes until the first
        /// bake ends), off (collideBody false or no body).</summary>
        public static string HairBody(ChainInstance ch) => ch?.BodyState ?? HairBodyOff;

        /// <summary>The garments an instance's chains meet this frame (R's ChainInstance.Garments).</summary>
        public static int HairGarments(ChainInstance ch) => ch?.Garments ?? 0;

        /// <summary>
        /// The findings of an instance as texts "id" or "id: detail" (the ids of ChainFindings, spec 5.3; the detail is the count or the names a sentence of 18.3
        /// takes): the instance's own (noNeighbours, degenerate, tree, updateMode, sharedBones, paintMismatch, riding) and its character's (fieldPending,
        /// surfaceSkipped, shaderHoles).
        /// </summary>
        public static List<string> HairFindings(ChainInstance ch)
        {
            var l = new List<string>();
            if (ch == null) return l;
            foreach (var id in ch.Findings)
            {
                if (id == ChainFindings.Degenerate) l.Add(id + ": " + ch.Degenerate.ToString(CultureInfo.InvariantCulture));
                else if (id == ChainFindings.Tree) l.Add(id + ": " + ch.Branching.ToString(CultureInfo.InvariantCulture));
                else if (id == ChainFindings.UpdateMode) l.Add(id + ": " + ch.UpdateModeChains.ToString(CultureInfo.InvariantCulture));
                else if (id == ChainFindings.PaintMismatch) l.Add(id + ": " + string.Join(", ", ch.PaintMismatch));
                else if (id == ChainFindings.Riding) l.Add(id + ": " + ch.Riding.ToString(CultureInfo.InvariantCulture));
                else l.Add(id);
            }
            var owner = ch.Owner;
            if (owner != null)
            {
                if (ch.Values.CollideBody && owner.ChainBody != HairBodyField && owner.ChainFieldBaking) l.Add(ChainFindings.FieldPending);
                var s = ch.Values.CollideClothes ? owner.Surfaces : null;
                if (s != null && s.Skipped.Count > 0) l.Add(ChainFindings.SurfaceSkipped + ": " + string.Join(", ", s.Skipped));
                if (s != null && s.ShaderHoles.Count > 0) l.Add(ChainFindings.ShaderHoles + ": " + string.Join(", ", s.ShaderHoles));
            }
            return l;
        }

        /// <summary>
        /// The chain entries of a character (of one part when given) as hair.status reads them: per applied entry (part order) the worn ref's entry with its
        /// instance, or an inactive entry (missing). Null for a node that is no character.
        /// </summary>
        public List<HairStatusRow> HairStatus(string nodeId, string partKey = null)
        {
            var block = ClothBlock(nodeId);
            if (block == null) return null;
            var part = ClothPart;
            rt.ApplyNow();
            var chara = part?.CharaState(nodeId);
            var missing = chara != null ? new HashSet<ClothChainEntry>(chara.MissingChains) : new HashSet<ClothChainEntry>();
            var rows = new List<HairStatusRow>();
            foreach (var e in block.AppliedChains())
            {
                if (partKey != null && !ClothPartKeys.Same(e.Part, partKey)) continue;
                var row = new HairStatusRow { Key = nodeId, Part = e.Part, Ref = e.Ref, Entry = e, Values = ClothValues.Chain(e.Values) };
                bool isMissing = false;
                foreach (var m in missing) isMissing |= ReferenceEquals(m, e) || (ClothPartKeys.Same(m.Part, e.Part) && string.Equals(m.Ref, e.Ref, StringComparison.Ordinal));
                if (isMissing)
                {
                    row.Missing = true;
                    row.Findings.Add(ChainFindings.Missing);
                }
                else
                {
                    var ch = part?.ChainInstanceOf(nodeId, e.Part);
                    if (ch != null && ch.Entry != null && !string.Equals(ch.Entry.Ref, e.Ref, StringComparison.Ordinal)) ch = null;
                    row.Instance = ch;
                    if (ch != null)
                    {
                        row.Body = HairBody(ch);
                        row.Garments = HairGarments(ch);
                        row.Values = ch.Values;
                        row.Findings.AddRange(HairFindings(ch));
                    }
                }
                rows.Add(row);
            }
            return rows;
        }

        /// <summary>The rule's name of a neighbour set: ring, bundle, definition or none.</summary>
        public static string HairRuleName(ChainNeighbourRule r) =>
            r == ChainNeighbourRule.Ring ? "ring" : r == ChainNeighbourRule.Bundle ? "bundle" : r == ChainNeighbourRule.Definition ? "definition" : "none";

        /// <summary>An instance's neighbours as hair.use, hair.status and hair.neighbors answer them; null without an instance.</summary>
        public static HairNeighboursRow HairNeighboursOf(ChainInstance ch)
        {
            var set = ch?.Neighbours;
            if (set == null) return null;
            var row = new HairNeighboursRow { Rule = HairRuleName(set.Rule), Pairs = ChainNeighbours.PairNames(set, ch.Strands) };
            if (set.Rule == ChainNeighbourRule.Ring && set.Ring.Count > 0) row.Rings.Add(set.Ring.Select(i => ch.Strands[i].Name).ToArray());
            else if (set.Rule == ChainNeighbourRule.Definition && ch.Entry?.Neighbours?.Rings != null)
                foreach (var r in ch.Entry.Neighbours.Rings) if (r != null) row.Rings.Add((string[])r.Clone());
            return row;
        }

        /// <summary>The renderers weighted to bones the chains of a character's cloth parts hold still (EN7; of one cloth part when given); null for a node that is no character.</summary>
        public List<SharedChainBonesRow> ClothSharedChainBones(string nodeId, string partKey = null)
        {
            var block = ClothBlock(nodeId);
            if (block == null) return null;
            var rows = new List<SharedChainBonesRow>();
            var part = ClothPart;
            if (part == null) return rows;
            rt.ApplyNow();
            var r = rt.FindChara(nodeId);
            var chara = part.CharaState(nodeId);
            var db = r != null && r.Motion ? r.Motion.Get<DynamicBoneStage>() : null;
            if (r == null || !r.Root || db == null || chara == null) return rows;
            var own = new HashSet<SkinnedMeshRenderer>();
            foreach (var i in chara.Instances) if (i.Smr) own.Add(i.Smr);
            var parts = new List<string>();
            foreach (var e in block.AppliedParts())
            {
                if (partKey != null && !ClothPartKeys.Same(e.Part, partKey)) continue;
                if (part.Instance(nodeId, e.Key) == null) continue;
                string c = ClothPartKeys.Canonical(e.Part) ?? e.Part;
                if (!parts.Contains(c)) parts.Add(c);
            }
            parts.Sort(StringComparer.Ordinal);
            var smrs = r.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s && !own.Contains(s)).OrderBy(s => s.name, StringComparer.Ordinal).ToList();
            foreach (var p in parts)
            {
                var bones = new HashSet<Transform>();
                foreach (var ch in part.ChainsOf(r, db, p))
                    for (int i = 0; i < ch.ParticleCount; i++) { var t = ch.ParticleTransform(i); if (t) bones.Add(t); }
                if (bones.Count == 0) continue;
                foreach (var s in smrs)
                {
                    var names = new SortedSet<string>(StringComparer.Ordinal);
                    foreach (var b in s.bones) if (b && bones.Contains(b)) names.Add(b.name);
                    if (names.Count > 0) rows.Add(new SharedChainBonesRow { Key = nodeId, Part = p, Renderer = s.name, Bones = names.ToList() });
                }
            }
            return rows;
        }

        // ------------------------------------------------------------ use, values

        /// <summary>
        /// Puts parts' DynamicBone chains under hair physics, or gives them back (label «Hair physics»), in one entry for every part named, all or nothing. On: each
        /// part worn with chains and not cloth; a new entry takes the newest part-level definition of the garment store (its section 7, the neighbours) when the store
        /// has one; the A/B switch of every part named is cleared. Off: every chain entry of each part goes (inactive ones too). Value = the
        /// <see cref="HairUseRow"/>s in the order given. <paramref name="arg"/> names the argument a refusal names (part or parts).
        /// </summary>
        public OpResult HairUse(string nodeId, IReadOnlyList<string> partKeys, bool on = true, ExecuteOptions o = default, string arg = "part")
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (partKeys == null || partKeys.Count == 0) return OpResult.BadArgs(arg, "part keys", "no part given");
            var canon = new List<string>();
            foreach (var p in partKeys)
            {
                string c = ClothPartKeys.Canonical(p);
                if (c == null) return ClothBadPart(p, arg);
                if (!canon.Contains(c)) canon.Add(c);
            }
            var block = st.Cloth.Clone();
            OpResult r;
            if (!on)
            {
                int gone = 0;
                foreach (var c in canon) gone += ClothEdits.UnuseChain(block, c);
                r = gone == 0 ? OpResult.NothingToDo() : ClothCommit(nodeId, block, Labels.HairPhysics, o);
                if (r.Ok) r.Value = canon.Select(c => new HairUseRow { Part = c }).ToList();
                return r;
            }
            var worn = ClothWorn(part, nodeId, out fail);
            if (worn == null) return fail;
            var wornKeys = ClothWornKeys(nodeId) ?? new HashSet<ClothGarmentKey>();
            GarmentStore store = null;
            var findings = new FindingList();
            bool any = false;
            foreach (var c in canon)
            {
                var wp = worn.FirstOrDefault(p => ClothPartKeys.Same(p.Part, c));
                if (wp == null || wp.Chains == 0)
                    return OpResult.NotFound("character " + nodeId + " has no dynamic-bone chains on " + c, arg, worn.Where(p => p.Chains > 0).Select(p => p.Part).ToList());
                if (block.PartsOf(c).Any(e => wornKeys.Contains(e.Key))) return OpResult.BadArgs(arg, null, c + " is cloth: take it back with cloth.use on false first");
                if (block.FindChain(c, wp.Ref) != null) continue;
                var e0 = ClothEdits.UseChain(block, c, wp.Ref, out string why);
                if (e0 == null) return ClothRefused(arg, why);
                if (store == null && !string.IsNullOrEmpty(Services?.UserData)) store = GarmentStore.ForUserData(Services.UserData, findings);
                var row = store?.Newest(ClothDefKey.PartLevelKey(c, wp.Ref, wp.Category));
                if (row != null)
                {
                    var d = store.ReadDefinition(row.No, out _, findings);
                    if (d?.Neighbours != null) ClothEdits.SetNeighbours(e0, d.Neighbours, out _);
                }
                any = true;
            }
            r = any ? ClothCommit(nodeId, block, Labels.HairPhysics, o) : OpResult.NothingToDo();
            if (!r.Ok) return r;
            foreach (var f in findings) r.Warnings.Add(f.Code + ": " + f.Message);
            foreach (var c in canon) part.Compare(nodeId, c, false);
            r.Value = canon.Select(c => new HairUseRow { Part = c, Instance = part.ChainInstanceOf(nodeId, c) }).ToList();
            return r;
        }

        /// <summary>7.1's form: one part. Value = the <see cref="HairUseRow"/>s (one).</summary>
        public OpResult HairUse(string nodeId, string partKey, bool on = true, ExecuteOptions o = default) => HairUse(nodeId, new[] { partKey }, on, o);

        /// <summary>
        /// Sets a part's chain values in one entry (label «Hair physics»; the table of spec 11.3; null = the default; all or nothing; cloth.limit); a MergeKey in
        /// <paramref name="o"/> merges a dragged value. Changed = the names that changed something.
        /// </summary>
        public OpResult HairSet(string nodeId, string partKey, JObject values, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            string canonical = ClothPartKeys.Canonical(partKey);
            if (canonical == null) return ClothBadPart(partKey);
            if (values == null || values.Count == 0) return OpResult.BadArgs("values", "name: value", "nothing to set: give values");
            var block = st.Cloth.Clone();
            var c = HairEntry(part, block, nodeId, canonical, out fail);
            if (c == null) return fail;
            var old = c.Values.ToJObject();
            string why = ClothEdits.SetChainValues(c, values, out bool changed);
            if (why != null) return ClothRefused("values", why);
            var r = changed ? ClothCommit(nodeId, block, Labels.HairPhysics, o) : OpResult.NothingToDo();
            if (!r.Ok) return r;
            var now = c.Values.ToJObject();
            foreach (var p in values.Properties())
                if (!JToken.DeepEquals(old[p.Name], now[p.Name])) r.Changed.Add(p.Name);
            return r;
        }

        /// <summary>«Reset values» (label «Hair physics»): the part's chain values back to their defaults (7.1's and other unknown members stay).</summary>
        public OpResult HairReset(string nodeId, string partKey, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            string canonical = ClothPartKeys.Canonical(partKey);
            if (canonical == null) return ClothBadPart(partKey);
            var block = st.Cloth.Clone();
            var c = HairEntry(part, block, nodeId, canonical, out fail);
            if (c == null) return fail;
            ClothEdits.ResetChainValues(c, out bool changed);
            return changed ? ClothCommit(nodeId, block, Labels.HairPhysics, o) : OpResult.NothingToDo();
        }

        // ------------------------------------------------------------ paint

        /// <summary>
        /// Paints a part's chain particles within <paramref name="radius"/> of <paramref name="at"/> (world; the radius only, roots never) on one channel (label
        /// «Paint hair stiffness» for shape, «Paint movable angle» for angle). add: the value plus <paramref name="value"/> (from 100 % or the mapped movable
        /// angle when unpainted), set: <paramref name="value"/>, erase: unpainted; clamped to 0-400 % or 0-180 degrees. Value = the particles within the radius;
        /// none within: painted 0, no entry, a warning.
        /// </summary>
        public OpResult HairPaint(string nodeId, string partKey, Vector3 at, float radius, string channel, string op, float value, ExecuteOptions o = default)
        {
            if (!(radius >= HairBrushMin && radius <= HairBrushMax))
                return OpResult.BadArgs("radius", "0.05-2", ClothFindings.Limit + ": radius is from 0.05 to 2");
            return HairPaintCore(nodeId, partKey, ch => ch.ParticlesNear(at, radius), channel, op, value, o,
                canonical => "nothing painted: no point of " + canonical + " lies within " + radius.ToString("0.###", CultureInfo.InvariantCulture) + " of the point");
        }

        /// <summary>
        /// (The paint tool, the lead's 14:5x ruling) Paints the given particles of a part, each named by its chain's root and its index in that chain's build order
        /// (root first, tips included: ChainInstance.PaintTarget's Root and Index), in ONE edit with the rules of the radius form (label by channel). A root or an
        /// index the part's chains do not have, or a chain's root itself, is refused (bad_args) with nothing changed; a particle named twice counts once. An
        /// empty list: ok, painted 0, no entry. Value = the particles painted (the distinct ones given).
        /// </summary>
        public OpResult HairPaint(string nodeId, string partKey, IReadOnlyList<ChainInstance.PaintTarget> targets, string channel, string op, float value, ExecuteOptions o = default)
        {
            return HairPaintCore(nodeId, partKey, ch =>
            {
                var l = new List<ChainInstance.PaintTarget>();
                var seen = new HashSet<(string, int)>();
                foreach (var t in targets ?? Array.Empty<ChainInstance.PaintTarget>())
                {
                    int k = HairParticleOf(ch, t.Root, t.Index);
                    if (k < 0) return null;
                    if (!seen.Add((t.Root, t.Index))) continue;
                    l.Add(new ChainInstance.PaintTarget { Root = t.Root, Chain = ch.ChainOf(k), Index = t.Index, Particle = k, Distance = 0f });
                }
                return l;
            }, channel, op, value, o, canonical => "nothing painted: no point of " + canonical + " was named");
        }

        /// <summary>The instance's particle of chain <paramref name="root"/>'s particle <paramref name="index"/>; -1 when the part has no such particle or it is a root.</summary>
        static int HairParticleOf(ChainInstance ch, string root, int index)
        {
            if (root == null || index < 0) return -1;
            for (int k = 0; k < ch.BoneCount; k++)
                if (ch.LocalIndex(k) == index && ch.Chains[ch.ChainOf(k)].RootName == root) return ch.IsRoot(k) ? -1 : k;
            return -1;
        }

        OpResult HairPaintCore(string nodeId, string partKey, Func<ChainInstance, List<ChainInstance.PaintTarget>> pick, string channel, string op, float value, ExecuteOptions o,
                               Func<string, string> nothing)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            string canonical = ClothPartKeys.Canonical(partKey);
            if (canonical == null) return ClothBadPart(partKey);
            bool angle = channel == ClothPaintedChain.AngleName;
            if (!angle && channel != ClothPaintedChain.ShapeName) return OpResult.BadArgs("shape", null, "give shape or angle");
            if (op != HairPaintAdd && op != HairPaintSet && op != HairPaintErase) return OpResult.BadArgs("op", HairPaintAdd + ", " + HairPaintSet + " or " + HairPaintErase);
            if (op != HairPaintErase)
            {
                float lo = op == HairPaintAdd ? (angle ? -ClothPaintedChain.MaxAngle : -ClothPaintedChain.MaxShape) : (angle ? ClothPaintedChain.MinAngle : ClothPaintedChain.MinShape);
                float hi = angle ? ClothPaintedChain.MaxAngle : ClothPaintedChain.MaxShape;
                if (float.IsNaN(value) || float.IsInfinity(value) || value < lo || value > hi)
                    return OpResult.BadArgs(channel, lo.ToString(CultureInfo.InvariantCulture) + "-" + hi.ToString(CultureInfo.InvariantCulture),
                        ClothFindings.Limit + ": " + channel + " " + (op == HairPaintAdd ? "adds" : "is") + " from " + lo.ToString(CultureInfo.InvariantCulture) + " to " + hi.ToString(CultureInfo.InvariantCulture));
            }
            var block = st.Cloth.Clone();
            var e = HairEntry(part, block, nodeId, canonical, out fail);
            if (e == null) return fail;
            var ch = part.ChainInstanceOf(nodeId, canonical);
            if (ch == null) return OpResult.Unavailable("the chains of " + canonical + " are not built", "part", "NotBuilt");
            var targets = pick(ch);
            if (targets == null) return OpResult.BadArgs("targets", "particles of the part's chains", "a particle named is not one of " + canonical + "'s chains (or is a chain's root)");
            if (targets.Count == 0)
            {
                var none = OpResult.NothingToDo();
                none.Warnings.Add(nothing(canonical));
                none.Value = 0;
                return none;
            }
            int unpainted = ClothPaintedChain.UnpaintedOf(channel);
            bool any = false;
            foreach (var g in targets.GroupBy(t => t.Root))
            {
                int n = ch.ParticleCountOf(g.Key);
                var held = e.PaintOf(g.Key)?.Get(channel);
                if (held != null && held.Length != n) held = null;
                var set = new List<KeyValuePair<int, int>>();
                foreach (var t in g)
                {
                    int v;
                    if (op == HairPaintErase) v = unpainted;
                    else if (op == HairPaintSet) v = Round(value);
                    else
                    {
                        float cur = held != null && held[t.Index] != unpainted ? held[t.Index] : angle ? ch.MappedAngle(t.Particle) : ClothPaintedChain.UnpaintedShape;
                        v = Round(cur + value);
                    }
                    if (op != HairPaintErase)
                        v = angle ? Math.Max(ClothPaintedChain.MinAngle, Math.Min(ClothPaintedChain.MaxAngle, v)) : Math.Max(ClothPaintedChain.MinShape, Math.Min(ClothPaintedChain.MaxShape, v));
                    set.Add(new KeyValuePair<int, int>(t.Index, v));
                }
                string why = ClothEdits.SetPaint(e, g.Key, n, channel, set, out _, out bool changed);
                if (why != null) return ClothRefused(channel, why);
                any |= changed;
            }
            var r = any ? ClothCommit(nodeId, block, angle ? Labels.HairPaintAngle : Labels.HairPaintShape, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = targets.Count;
            return r;
        }

        static int Round(float f) => (int)Math.Round(f, MidpointRounding.AwayFromZero);

        // ------------------------------------------------------------ neighbours

        /// <summary>
        /// A part's neighbours: list (a read), add or remove the pair of strands <paramref name="a"/> and <paramref name="b"/> (names as ChainStrand.Name gives them),
        /// reset to the rule (label «Hair neighbours»; nothing to do when the set does not change). Value = the <see cref="HairNeighboursRow"/> after it.
        /// </summary>
        public OpResult HairNeighbours(string nodeId, string partKey, string op, string a = null, string b = null, ExecuteOptions o = default)
        {
            if (op != HairNeighboursList && op != HairNeighboursAdd && op != HairNeighboursRemove && op != HairNeighboursReset)
                return OpResult.BadArgs("op", "list, add, remove or reset");
            var ch = HairInstance(nodeId, partKey, out string canonical, out var fail);
            if (ch == null) return fail;
            OpResult r;
            if (op == HairNeighboursList) r = OpResult.Success();
            else
            {
                var part = ClothPart;
                var st = (CharaNodeState)Model.Find(nodeId).State;
                var block = st.Cloth.Clone();
                var e = HairEntry(part, block, nodeId, canonical, out fail);
                if (e == null) return fail;
                ClothChainNeighbours def;
                if (op == HairNeighboursReset) def = null;
                else
                {
                    if (string.IsNullOrEmpty(a)) return OpResult.BadArgs("a", "a strand", "give the strands a and b");
                    if (string.IsNullOrEmpty(b)) return OpResult.BadArgs("b", "a strand", "give the strands a and b");
                    var names = ch.Strands.Select(s => s.Name).ToList();
                    if (!names.Contains(a)) return OpResult.NotFound("no strand \"" + a + "\" on " + canonical, "a", names);
                    if (!names.Contains(b)) return OpResult.NotFound("no strand \"" + b + "\" on " + canonical, "b", names);
                    if (a == b) return OpResult.BadArgs("b", null, "a pair is two different strands");
                    def = ch.EditedNeighbours(a, b, op == HairNeighboursAdd);
                }
                string why = ClothEdits.SetNeighbours(e, def, out bool changed);
                if (why != null) return ClothRefused("b", why);
                r = changed ? ClothCommit(nodeId, block, Labels.HairNeighbours, o) : OpResult.NothingToDo();
                if (!r.Ok) return r;
                ch = ClothPart.ChainInstanceOf(nodeId, canonical) ?? ch;
            }
            r.Value = HairNeighboursOf(ch) ?? new HairNeighboursRow { Rule = "none" };
            return r;
        }

        /// <summary>
        /// cloth.def.save of a part whose chains are under hair physics (no cloth entry): the instance's neighbours as a part-level definition (section 7: its strand
        /// pairs, or none) in the garment store, as a new row named <paramref name="name"/> (the part key when null). No history. Value = the row's number.
        /// </summary>
        public OpResult HairDefSave(string nodeId, string partKey, string name = null)
        {
            var ch = HairInstance(nodeId, partKey, out string canonical, out var fail);
            if (ch == null) return fail;
            var wp = HairWornPart(ClothPart, nodeId, canonical, out fail);
            if (wp == null) return fail ?? OpResult.NotFound("character " + nodeId + " does not wear " + canonical, "part");
            var pairs = ch.Neighbours != null ? ChainNeighbours.PairNames(ch.Neighbours, ch.Strands) : new List<string[]>();
            var nb = new ClothChainNeighbours { Pairs = pairs, Rings = new List<string[]>(), None = pairs.Count == 0 };
            var d = ClothDefinition.PartLevel(wp.Category, wp.Ref, nb);
            var findings = new FindingList();
            var store = ClothStore(findings, out fail);
            if (store == null) return fail;
            GarmentStoreRow row;
            try { row = store.Save(d, string.IsNullOrEmpty(name) ? canonical : name, DateTime.UtcNow); }
            catch (GarmentStoreException x) { return OpResult.Unavailable(x.Code + ": " + x.Message, null, "StoreWrite"); }
            var r = OpResult.Success();
            ClothWarn(r, findings);
            r.Value = row.No;
            return r;
        }

        /// <summary>True when cloth.def.save of the part saves its chains' neighbours: the block has a chain entry of the part and no cloth entry.</summary>
        public bool HairDefSaveApplies(string nodeId, string partKey)
        {
            var block = ClothBlock(nodeId);
            string c = ClothPartKeys.Canonical(partKey);
            return block != null && c != null && block.PartsOf(c).Count == 0 && block.ChainsOf(c).Count > 0;
        }

        // ------------------------------------------------------------ compare, state

        /// <summary>The A/B switch (hair.compare): <paramref name="game"/> runs the part's HS2 chains while its entry stays; not saved, no entry. Value = game.</summary>
        public OpResult HairCompare(string nodeId, string partKey, bool game)
        {
            var ch = HairInstance(nodeId, partKey, out string canonical, out var fail);
            if (ch == null) return fail;
            if (!ClothPart.Compare(nodeId, canonical, game)) return OpResult.NotFound("the chains of " + canonical + " are not under hair physics: hair.use first", "part");
            var r = OpResult.Success();
            r.Value = game;
            return r;
        }

        /// <summary>An instance's particles as last solved (world), whether it sleeps, its body, the garments met and the particles left inside a garment.</summary>
        public OpResult HairState(string nodeId, string partKey)
        {
            var ch = HairInstance(nodeId, partKey, out _, out var fail);
            if (ch == null) return fail;
            var p = new Vector3[ch.Particles];
            int n = ch.ReadPositions(p);
            if (n < p.Length) Array.Resize(ref p, Math.Max(0, n));
            var r = OpResult.Success();
            r.Value = new HairStateRow { Positions = p, Asleep = ch.Asleep, Body = HairBody(ch), Garments = HairGarments(ch), InsideGarment = ch.InsideGarmentParticles() };
            return r;
        }

        // ------------------------------------------------------------ the wind

        HairWindRamp windRamp;

        /// <summary>The ramp of the scene's wind running now, or null.</summary>
        public HairWindRamp WindRamp => windRamp != null && windRamp.Running ? windRamp : null;

        /// <summary>
        /// Sets the scene's wind (label «Wind»; spec 9's values, null = the default, all or nothing, cloth.limit). <paramref name="over"/> 0: at once; above 0 (to
        /// 60 s): a ramp on the scene clock from the values now (3.4 of C's contract). A timed call (no history) makes no entry. Value = the wind's values the call
        /// sets (WindObject of the target). <paramref name="arg"/> receives the name a refusal of a value names.
        /// </summary>
        public OpResult HairWind(JObject values, float over = 0f, ExecuteOptions o = default)
        {
            if (ClothPart == null) return OpResult.Unsupported("this runtime has no cloth");
            if (values == null || values.Count == 0) return OpResult.BadArgs("speed", "a wind value", "nothing to set: give a wind value");
            if (float.IsNaN(over) || !(over >= 0f && over <= HairWindOverMax))
                return OpResult.BadArgs("over", "0-60", ClothFindings.Limit + ": over is from 0 to 60 seconds");
            var before = Model.Cloth;
            var world = before?.Clone() ?? new SceneClothWorld();
            string why = ClothValues.SetWind(world, values, out bool changed);
            if (why != null)
            {
                string arg = values.Properties().First().Name;
                foreach (var p in values.Properties())
                    if (ClothValues.SetWind((before?.Clone() ?? new SceneClothWorld()), new JObject { [p.Name] = p.Value?.DeepClone() }, out _) != null) { arg = p.Name; break; }
                return ClothRefused(arg, why);
            }
            windRamp?.Cancel();
            OpResult r;
            if (!changed) r = OpResult.NothingToDo();
            else if (over <= 0f) r = HairWorldCommit(world, o);
            else
            {
                var start = (before?.Wind ?? new SceneClothWind()).Clone();
                var target = (world.Wind ?? new SceneClothWind()).Clone();
                bool recorded = o.Record != HistoryMode.None || Session.Commands.ActiveTransaction != null;
                r = recorded ? HairWorldCommit(world, o) : OpResult.Success();
                if (!r.Ok) return r;
                if (windRamp == null)
                {
                    windRamp = new HairWindRamp(this);
                    rt.AddPart(windRamp);
                }
                windRamp.Begin(start, target, rt.Clock.Time, over);
            }
            if (r.Ok) r.Value = ClothValues.WindObject(world);
            return r;
        }

        OpResult HairWorldCommit(SceneClothWorld world, ExecuteOptions o)
        {
            var r = OpResult.From(Session.Commands.Execute(new ClothWorldEditCommand(world != null && world.IsEmpty ? null : world, Labels.HairWind), Labelled(o, Labels.HairWind)));
            if (r.Ok) rt.ApplyNow();
            return r;
        }

        /// <summary>Writes the scene's wind without an entry (a ramp's frame); false when the bus refused it.</summary>
        internal bool HairWindWrite(SceneClothWind wind)
        {
            var world = Model.Cloth?.Clone() ?? new SceneClothWorld();
            world.Wind = wind.Clone();
            var r = Session.Commands.Execute(new ClothWorldEditCommand(world.IsEmpty ? null : world, Labels.HairWind), new ExecuteOptions { Record = HistoryMode.None, Label = Labels.HairWind });
            return OpResult.From(r).Ok;
        }
    }

    /// <summary>
    /// The ramp of the scene's wind (hair.wind with over; spec 9): ticks on the scene clock (a pause holds it, scene.step and a recording step it) and writes the
    /// scene's wind without an entry, linear per value from the values at the call to the target, the yaw by the shorter way, the seed and the map at once; the
    /// exact target at its end. Any change of the scene's cloth block that is not its own, a clear or a load stops it where it is.
    /// </summary>
    public sealed class HairWindRamp : ISceneRuntimePart, ISceneTickPart
    {
        readonly StudioOps ops;
        SceneRuntime rt;
        SceneClothWind start, target;
        double t0, over;
        bool writing;

        public HairWindRamp(StudioOps ops) { this.ops = ops; }

        /// <summary>A ramp runs.</summary>
        public bool Running { get; private set; }
        /// <summary>The scene time the ramp began and its length (s).</summary>
        public double Start => t0;
        public double Over => over;
        /// <summary>Ramps that ended at their target, and ramps stopped by another change (tests).</summary>
        public int Ended { get; private set; }
        public int Cancelled { get; private set; }

        public void Attach(SceneRuntime r) => rt = r;

        public void Begin(SceneClothWind from, SceneClothWind to, double time, double seconds)
        {
            start = from.Clone();
            target = to.Clone();
            t0 = time;
            over = seconds;
            Running = true;
            Write(0.0);
        }

        public void Cancel()
        {
            if (!Running) return;
            Running = false;
            Cancelled++;
        }

        public void OnChanged(SceneChangeBatch b)
        {
            if (Running && !writing && b.Touches(null, ClothWorldEditCommand.ChangePath)) Cancel();
        }

        public void Tick(float dt)
        {
            if (!Running || rt == null) return;
            double u = over > 0 ? (rt.Clock.Time - t0) / over : 1.0;
            if (u < 0) u = 0;
            Write(u);
        }

        void Write(double u)
        {
            SceneClothWind w;
            bool end = u >= 1.0;
            if (end) w = target.Clone();
            else
            {
                w = target.Clone();
                w.Speed = Lerp(start.Speed, target.Speed, u);
                w.Pitch = Lerp(start.Pitch, target.Pitch, u);
                w.Gust = Lerp(start.Gust, target.Gust, u);
                w.GustPeriod = Lerp(start.GustPeriod, target.GustPeriod, u);
                w.Turbulence = Lerp(start.Turbulence, target.Turbulence, u);
                w.Scale = Lerp(start.Scale, target.Scale, u);
                double d = target.Yaw - start.Yaw;
                d = d - 360.0 * Math.Floor((d + 180.0) / 360.0);   // the shorter way, [-180, 180)
                double y = start.Yaw + d * u;
                if (y > ClothValues.MaxWindYaw) y -= 360.0;
                if (y < ClothValues.MinWindYaw) y += 360.0;
                w.Yaw = (float)y;
            }
            writing = true;
            bool ok;
            try { ok = ops.HairWindWrite(w); }
            finally { writing = false; }
            if (!ok) { Cancel(); return; }
            if (end)
            {
                Running = false;
                Ended++;
            }
        }

        static float Lerp(float a, float b, double u) => (float)(a + (b - (double)a) * u);

        public void Apply() { }
        public void LateApply() { }
        public void Clear() => Cancel();
        public void OnLoadedRealized() => Cancel();
    }
}
