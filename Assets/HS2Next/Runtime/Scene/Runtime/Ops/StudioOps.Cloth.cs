// StudioOps, cloth and hair physics: what the commands (and later the tools) do to a character's cloth, so all of them work with the bridge off. What lasts is an
// edit of a cloth block, one history entry each: the operation changes a copy of the character's block (or of the scene's) by the rules of ClothEdits and
// ClothValues, puts a changed garment definition into the scene's resources first, and hands the copy to one ClothEditCommand (labels «Cloth», «Hair physics») or
// ClothWorldEditCommand. The cloth part follows its blocks: after the edit and ApplyNow its instances match the block, so a result reads them at once. A settle
// is no edit while it runs: its end is one entry «Drape», made by the part with the options given here. A field bake, a store write and a read change no block
// and make no entry. A request is checked first; a refusal stores nothing and answers:
//   not_found    a node, a part the character does not wear, a renderer, a grab, a seam, a store row, nothing to act on
//   wrong_kind   a node that is no character (an item for an obstacle)
//   bad_args     a part key that names no part, a value or a mode that is not one, a live instance asked to settle, a limit (the word cloth.limit in the message)
//   unsupported  a mesh that cannot be read (cloth.meshUnreadable)
//   unavailable  a character that is not built, an instance that is not built, a store that cannot be written (cloth.storeWrite), no UserData
//   busy         as every edit, a settle of a character that has one running, and any edit of a character's block while a drape session of it runs (its press,
//                its points or its relax: cloth.busyTool; cloth.cancel or an undo stops the session; a settle is still cancelled by an edit)
// Options: a MergeKey chains the edits of a dragged value into one entry; Record None applies without an entry and keeps the history; an open transaction (a
// UI drag, a bridge batch) takes the edit as a step. Never hold a block across an edit, an undo or a rebuild: read it again.
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>One worn renderer of a part as cloth.parts lists it.</summary>
    public sealed class ClothPartListRow
    {
        public string Part, Renderer, Ref;
        public int Category, Vertices, Chains;
        public bool Readable;
        /// <summary>The instance built now, or null.</summary>
        public ClothInstanceRow Instance;
    }

    /// <summary>One instance cloth.use made or kept.</summary>
    public sealed class ClothUsedRow
    {
        public string Part, Renderer;
        public ClothGarmentKey Key;
        /// <summary>The instance built after the edit; null when the part did not build one (its findings say why).</summary>
        public ClothInstanceRow Instance;
        /// <summary>Where the definition came from: store, scene or default.</summary>
        public string Def;
    }

    /// <summary>One entry of a character's cloth block as cloth.status reads it.</summary>
    public sealed class ClothStatusRow
    {
        public string Key, Part, Renderer, Mode;
        /// <summary>The instance built now, or null (missing, not built, refused).</summary>
        public ClothInstanceRow Instance;
        /// <summary>Seams broken now (the block's list while no instance is built); grabs of the entry.</summary>
        public int Broken, Grabs;
        /// <summary>The garment's key no longer matches what the character wears: the entry rests and is written back unchanged.</summary>
        public bool Missing;
        public ClothFieldInfo Field;
        public readonly List<string> Findings = new List<string>();
    }

    /// <summary>A row of the garment store as cloth.def.list reads it.</summary>
    public sealed class ClothStoreRow
    {
        public int No;
        public ClothDefKey Key;
        public string Name;
        public DateTime Created;
    }

    public sealed partial class StudioOps
    {
        /// <summary>Where a garment's definition came from in cloth.use.</summary>
        public const string ClothDefStore = "store", ClothDefScene = "scene", ClothDefDefault = "default";
        /// <summary>The scopes of cloth.set.</summary>
        public const string ClothScopePart = "part", ClothScopeScene = "scene";
        /// <summary>The operations of cloth.seam.</summary>
        public const string ClothSeamAdd = "add", ClothSeamRemove = "remove", ClothSeamMend = "mend";
        /// <summary>The kinds of cloth.seam.</summary>
        public const string ClothSeamKindSeam = "seam", ClothSeamKindButton = "button";
        /// <summary>The radius of an unpin at a point when none is given.</summary>
        public const float ClothUnpinRadius = 0.05f;

        /// <summary>The part that runs the cloth and chain instances; null on a runtime without the standard parts.</summary>
        public ClothPart ClothPart => rt.GetPart<ClothPart>();

        // ------------------------------------------------------------ reads

        /// <summary>A character's cloth block as it stands in the document, not to be changed; null for anything else. An edit replaces the object.</summary>
        public CharaCloth ClothBlock(string nodeId) => (Model.Find(nodeId)?.State as CharaNodeState)?.Cloth;

        /// <summary>The scene's cloth block as it stands; null when the scene has none.</summary>
        public SceneClothWorld ClothWorldBlock => Model.Cloth;

        /// <summary>The garment keys a built character wears; null when it is not built.</summary>
        HashSet<ClothGarmentKey> ClothWornKeys(string nodeId)
        {
            var worn = ClothPart?.Worn(nodeId);
            if (worn == null) return null;
            var keys = new HashSet<ClothGarmentKey>();
            foreach (var p in worn)
                foreach (var w in p.Renderers) keys.Add(w.Key);
            return keys;
        }

        /// <summary>The worn renderers of a built character, one row per renderer (a part with chains and no skinned renderer: one row without a renderer).</summary>
        public OpResult ClothParts(string nodeId)
        {
            var part = ClothChara(nodeId, out _, out var fail);
            if (part == null) return fail;
            var worn = ClothWorn(part, nodeId, out fail);
            if (worn == null) return fail;
            var rows = new List<ClothPartListRow>();
            foreach (var p in worn)
            {
                if (p.Renderers.Count == 0)
                {
                    rows.Add(new ClothPartListRow { Part = p.Part, Ref = p.Ref, Category = p.Category, Chains = p.Chains });
                    continue;
                }
                foreach (var w in p.Renderers)
                    rows.Add(new ClothPartListRow
                    {
                        Part = p.Part, Renderer = w.Renderer, Ref = p.Ref, Category = p.Category, Vertices = w.Vertices, Readable = w.Readable, Chains = p.Chains,
                        Instance = part.Instance(nodeId, w.Key),
                    });
            }
            var r = OpResult.Success();
            r.Value = rows;
            return r;
        }

        /// <summary>The rows of a character's cloth block (of one part when <paramref name="partKey"/> is given); null for a node that is no character.</summary>
        public List<ClothStatusRow> ClothStatus(string nodeId, string partKey = null)
        {
            var block = ClothBlock(nodeId);
            if (block == null) return null;
            var part = ClothPart;
            rt.ApplyNow();
            var worn = ClothWornKeys(nodeId);
            var field = part?.Field(nodeId) ?? new ClothFieldInfo();
            var rows = new List<ClothStatusRow>();
            foreach (var e in block.AppliedParts())
            {
                if (partKey != null && !ClothPartKeys.Same(e.Part, partKey)) continue;
                var inst = part?.Instance(nodeId, e.Key);
                var row = new ClothStatusRow
                {
                    Key = nodeId, Part = e.Part, Renderer = e.Renderer, Mode = e.AppliedMode, Instance = inst, Grabs = e.Grabs.Count,
                    Broken = inst != null ? inst.Broken : e.Broken.Count, Missing = worn != null && !worn.Contains(e.Key), Field = field,
                };
                if (inst != null) row.Findings.AddRange(inst.Findings);
                if (row.Missing) row.Findings.Add(ClothFindings.Missing + ": the character does not wear " + e.Key);
                rows.Add(row);
            }
            return rows;
        }

        // ------------------------------------------------------------ what every operation starts with

        ClothPart ClothChara(string nodeId, out CharaNodeState state, out OpResult fail)
        {
            state = null;
            var n = Find(nodeId, "key", out fail);
            if (n == null) return null;
            state = n.State as CharaNodeState;
            if (state == null)
            {
                fail = OpResult.WrongKind("node " + n.Id + " is a " + KindName(n) + ", not a character", "key", "chara");
                return null;
            }
            var part = ClothPart;
            if (part == null) fail = OpResult.Unsupported("this runtime has no cloth");
            return part;
        }

        // the worn parts of a built character, or unavailable
        IReadOnlyList<ClothWornPart> ClothWorn(ClothPart part, string nodeId, out OpResult fail)
        {
            fail = null;
            rt.ApplyNow();
            var worn = part.Worn(nodeId);
            if (worn == null)
            {
                var r = rt.FindChara(nodeId);
                fail = OpResult.Unavailable("character " + nodeId + " is not built (" + (r?.State.ToString() ?? "NotRealized") + ")", "key", r?.State.ToString() ?? "NotRealized");
            }
            return worn;
        }

        static OpResult ClothBadPart(string part, string arg = "part") =>
            OpResult.BadArgs(arg, "a part key", "no part \"" + part + "\": a part is " + ClothPartKeys.List());

        // bad_args for a text of ClothEdits / ClothValues (a limit carries the word cloth.limit in it)
        static OpResult ClothRefused(string arg, string why) => OpResult.BadArgs(arg, null, why);

        // the entries of a part (every part when null), of one renderer when given; only the ones the character wears when it is built
        List<ClothPartEntry> ClothEntries(CharaCloth block, string nodeId, string partKey, string renderer, bool activeOnly)
        {
            var worn = activeOnly ? ClothWornKeys(nodeId) : null;
            var list = new List<ClothPartEntry>();
            foreach (var e in block.Parts)
            {
                if (partKey != null && !ClothPartKeys.Same(e.Part, partKey)) continue;
                if (renderer != null && !string.Equals(e.Renderer, renderer, StringComparison.Ordinal)) continue;
                if (worn != null && !worn.Contains(e.Key)) continue;
                list.Add(e);
            }
            return list;
        }

        // not_found for a part (and renderer) with no entry
        static OpResult ClothNoEntry(string nodeId, string partKey, string renderer) =>
            renderer != null
                ? OpResult.NotFound("character " + nodeId + " has no cloth on " + partKey + " renderer \"" + renderer + "\"", "renderer")
                : OpResult.NotFound("character " + nodeId + " has no cloth on " + (partKey ?? "any part"), "part");

        OpResult ClothCommit(string nodeId, CharaCloth block, string label, ExecuteOptions o)
        {
            var busy = ClothSessionBusy(nodeId);
            if (busy != null) return busy;
            var r = OpResult.From(Session.Commands.Execute(new ClothEditCommand(nodeId, block, label), Labelled(o, label)));
            if (r.Ok) rt.ApplyNow();
            return r;
        }

        OpResult ClothWorldCommit(SceneClothWorld world, ExecuteOptions o)
        {
            var r = OpResult.From(Session.Commands.Execute(new ClothWorldEditCommand(world != null && world.IsEmpty ? null : world, Labels.Cloth), Labelled(o, Labels.Cloth)));
            if (r.Ok) rt.ApplyNow();
            return r;
        }

        ResStore ClothRes => Model.File?.Res;

        // the definition of an entry, or a refusal (cloth.blobMissing, cloth.blobCorrupt)
        ClothDefinition ClothDefinitionOf(ClothPartEntry e, out OpResult fail)
        {
            fail = null;
            var d = ClothEdits.DefinitionOf(e, ClothRes, out string why);
            if (d == null) fail = OpResult.Fail(CommandCodes.Internal, why);
            return d;
        }

        // ------------------------------------------------------------ use

        /// <summary>
        /// Makes a worn part cloth or takes it back (label «Cloth»). <paramref name="renderer"/> null: every worn renderer of the part; an unreadable one is
        /// skipped with a warning (refused when it is the only one, or the one named). A new entry takes the store's newest definition of its garment when the
        /// store has one (copied into the scene), else the defaults; an entry there keeps its definition and takes <paramref name="mode"/>. With
        /// <paramref name="on"/> false every entry of the part goes, inactive ones too, and the part's chains run as DynamicBone chains again. With
        /// <paramref name="settle"/> a settle of the new still instances starts and the result does not wait for it. Value = the <see cref="ClothUsedRow"/>s.
        /// </summary>
        public OpResult ClothUse(string nodeId, string partKey, string renderer = null, bool on = true, string mode = null, bool settle = false, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            string canonical = ClothPartKeys.Canonical(partKey);
            if (canonical == null) return ClothBadPart(partKey);
            var block = st.Cloth.Clone();
            if (!on)
            {
                int gone = ClothEdits.Unuse(block, canonical, renderer);
                var off = gone == 0 ? OpResult.NothingToDo() : ClothCommit(nodeId, block, Labels.Cloth, o);
                if (off.Ok) off.Value = new List<ClothUsedRow>();
                return off;
            }
            mode = mode ?? ClothPartEntry.ModeStill;
            if (!ClothPartEntry.Modes.Contains(mode)) return OpResult.BadArgs("mode", string.Join(", ", ClothPartEntry.Modes));
            if (settle && mode == ClothPartEntry.ModeLive) return OpResult.BadArgs("settle", null, "a live instance is not settled; set mode still first");
            if (block.FindChain(canonical) != null) return OpResult.BadArgs("part", null, "the chains of " + canonical + " are under hair physics: take them back with hair.use on false first");
            var worn = ClothWorn(part, nodeId, out fail);
            if (worn == null) return fail;
            var wp = worn.FirstOrDefault(p => ClothPartKeys.Same(p.Part, canonical));
            if (wp == null || wp.Renderers.Count == 0)
                return OpResult.NotFound("character " + nodeId + " wears no skinned renderer on " + canonical, "part", worn.Where(p => p.Renderers.Count > 0).Select(p => p.Part).ToList());
            var pick = new List<ClothWornRenderer>();
            var warnings = new List<string>();
            if (renderer != null)
            {
                var w = wp.Renderers.FirstOrDefault(x => string.Equals(x.Renderer, renderer, StringComparison.Ordinal));
                if (w == null) return OpResult.NotFound(canonical + " has no worn renderer \"" + renderer + "\"", "renderer", wp.Renderers.Select(x => x.Renderer).ToList());
                if (!w.Readable) return OpResult.Unsupported(ClothInstance.UnreadableText(w.Renderer, canonical, wp.Ref));
                pick.Add(w);
            }
            else
            {
                foreach (var w in wp.Renderers)
                {
                    if (w.Readable) pick.Add(w);
                    else warnings.Add(ClothInstance.UnreadableText(w.Renderer, canonical, wp.Ref));
                }
                if (pick.Count == 0) return OpResult.Unsupported(string.Join("; ", warnings));
            }

            GarmentStore store = null;
            var findings = new FindingList();
            var used = new List<ClothUsedRow>();
            foreach (var w in pick)
            {
                string def = null, source = ClothDefDefault;
                var e = block.Find(w.Key);
                if (e != null) source = e.Def != null ? ClothDefScene : ClothDefDefault;
                else
                {
                    if (store == null && Services?.UserData != null) store = GarmentStore.ForUserData(Services.UserData, findings);
                    var row = store?.Newest(w.Key);
                    if (row != null)
                    {
                        var d = store.ReadDefinition(row.No, out byte[] bytes, findings);
                        if (d != null && bytes != null && ClothRes != null)
                        {
                            def = d.IsDefault ? null : ClothBlobs.AddTo(ClothRes, bytes);
                            source = ClothDefStore;
                        }
                    }
                }
                e = ClothEdits.Use(block, w.Key, mode, def, out string why);
                if (e == null) return ClothRefused("part", why);
                used.Add(new ClothUsedRow { Part = e.Part, Renderer = e.Renderer, Key = e.Key, Def = source });
            }
            foreach (var f in findings) warnings.Add(f.Code + ": " + f.Message);
            var r = ClothCommit(nodeId, block, Labels.Cloth, o);
            if (!r.Ok) return r;
            foreach (var u in used) u.Instance = part.Instance(nodeId, u.Key);
            r.Warnings.AddRange(warnings);
            r.Value = used;
            if (settle)
            {
                var keys = used.Where(u => u.Instance != null).Select(u => u.Instance.Key).ToList();
                if (keys.Count > 0)
                {
                    var run = part.Settle(nodeId, keys, null, new ExecuteOptions { Record = o.Record, Source = o.Source, Label = Labels.ClothDrape });
                    if (run.Done && run.ErrorCode != null) r.Warnings.Add("the settle did not start: " + run.Error);
                }
            }
            return r;
        }

        // ------------------------------------------------------------ values

        /// <summary>
        /// Sets values in one entry (label «Cloth»): with <paramref name="scope"/> part those of every entry of the character's part (every part when
        /// <paramref name="partKey"/> is null; one renderer when given), with scene the scene's. A value at its default leaves the file; all or nothing. Changed = the
        /// names that changed something.
        /// </summary>
        public OpResult ClothSet(string nodeId, string partKey, string renderer, JObject values, string scope = ClothScopePart, ExecuteOptions o = default)
        {
            if (values == null || values.Count == 0) return OpResult.BadArgs("values", "name: value", "nothing to set: give values");
            if (scope == ClothScopeScene)
            {
                var part0 = ClothPart;
                if (part0 == null) return OpResult.Unsupported("this runtime has no cloth");
                var before = Model.Cloth;
                var world = before?.Clone() ?? new SceneClothWorld();
                string why = ClothValues.SetMany(world, values, out bool changed);
                if (why != null) return ClothRefused("values", why);
                var r0 = changed ? ClothWorldCommit(world, o) : OpResult.NothingToDo();
                if (!r0.Ok) return r0;
                var was = before ?? new SceneClothWorld();
                foreach (var p in values.Properties())
                    if (!JToken.DeepEquals(ClothValues.Get(was, p.Name), ClothValues.Get(world, p.Name))) r0.Changed.Add(p.Name);
                return r0;
            }
            if (scope != ClothScopePart) return OpResult.BadArgs("scope", ClothScopePart + " or " + ClothScopeScene);
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (partKey != null && ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            var block = st.Cloth.Clone();
            var entries = ClothEntries(block, nodeId, partKey, renderer, false);
            if (entries.Count == 0) return ClothNoEntry(nodeId, partKey, renderer);
            var names = new HashSet<string>(StringComparer.Ordinal);
            bool any = false;
            foreach (var e in entries)
            {
                var old = e.Values.ToJObject();
                string why = ClothEdits.SetValues(e, values, out bool changed);
                if (why != null) return ClothRefused("values", why);
                any |= changed;
                var now = e.Values.ToJObject();
                foreach (var p in values.Properties())
                    if (!JToken.DeepEquals(old[p.Name], now[p.Name])) names.Add(p.Name);
            }
            var r = any ? ClothCommit(nodeId, block, Labels.Cloth, o) : OpResult.NothingToDo();
            if (!r.Ok) return r;
            foreach (var p in values.Properties())
                if (names.Contains(p.Name)) r.Changed.Add(p.Name);
            return r;
        }

        // ------------------------------------------------------------ settle, reset, bake

        /// <summary>
        /// Starts a settle of the character's still instances (of the parts named; every one when null). <paramref name="steps"/> null: each instance's
        /// settleSteps. Its end is one entry «Drape» with these options. Value = the <see cref="ClothRun"/>; read Done and Results, or WhenDone.
        /// </summary>
        public OpResult ClothSettle(string nodeId, IList<string> parts = null, int? steps = null, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (steps != null && (steps.Value < 1 || steps.Value > ClothValues.MaxSettleSteps))
                return OpResult.BadArgs("steps", "1-" + ClothValues.MaxSettleSteps, ClothFindings.Limit + ": steps is from 1 to " + ClothValues.MaxSettleSteps);
            var canon = new List<string>();
            if (parts != null)
                foreach (var p in parts)
                {
                    string c = ClothPartKeys.Canonical(p);
                    if (c == null) return ClothBadPart(p, "parts");
                    if (!canon.Contains(c)) canon.Add(c);
                }
            var worn = ClothWorn(part, nodeId, out fail);
            if (worn == null) return fail;
            foreach (var c in canon)
                if (!st.Cloth.Parts.Any(e => ClothPartKeys.Same(e.Part, c))) return ClothNoEntry(nodeId, c, null);
            var keys = new List<ClothGarmentKey>();
            foreach (var e in ClothEntries(st.Cloth, nodeId, null, null, true))
            {
                if (parts != null && !canon.Any(c => ClothPartKeys.Same(c, e.Part))) continue;
                if (e.IsLive)
                {
                    if (parts != null) return OpResult.BadArgs("parts", null, "a live instance is not settled; set mode still first (" + e.Part + " " + e.Renderer + ")");
                    continue;
                }
                if (part.Instance(nodeId, e.Key) != null) keys.Add(e.Key);
            }
            if (keys.Count == 0) return OpResult.NotFound("character " + nodeId + " has no still cloth instance to settle", parts != null ? "parts" : "key");
            var run = part.Settle(nodeId, keys, steps, new ExecuteOptions { Record = o.Record, Source = o.Source, Label = Labels.ClothDrape });
            if (run == null) return OpResult.Fail(CommandCodes.Internal, "the settle did not start");
            if (run.Done && run.ErrorCode != null) return OpResult.Fail(run.ErrorCode, run.Error, "key");
            var r = OpResult.Success();
            r.Value = run;
            return r;
        }

        /// <summary>
        /// Drops the drape of a part's entries (of one renderer when given) and cancels their settle; (7.3a, the owner's trial, the lead's ruling R3 of 2026-11-13)
        /// each entry's small holes and «Fray the hems» go with the drape (ClothLooks.ClearTearLook, as «Mend all tears»), so the garment keeps no tear look. One
        /// entry «Cloth» when anything changed; Value = how many entries were reset.
        /// </summary>
        public OpResult ClothReset(string nodeId, string partKey, string renderer = null, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            var block = st.Cloth.Clone();
            var entries = ClothEntries(block, nodeId, partKey, renderer, false);
            if (entries.Count == 0) return ClothNoEntry(nodeId, partKey, renderer);
            int reset = 0;
            bool drop = false;
            foreach (var e in entries)
            {
                bool settling = part.Instance(nodeId, e.Key)?.Settling ?? false;
                bool had = ClothEdits.Reset(e);
                bool look = ClothLooks.ClearTearLook(block, e.Key, out _, out _);
                drop |= had || look;
                if (had || look || settling) reset++;
            }
            part.CancelSettle(nodeId, entries.Select(e => e.Key).ToList());
            var r = drop ? ClothCommit(nodeId, block, Labels.Cloth, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = reset;
            return r;
        }

        /// <summary>Bakes the character's body field at <paramref name="voxel"/> (null: the scene's), or finds it cached. No history. Value = the <see cref="ClothRun"/>.</summary>
        public OpResult ClothBake(string nodeId, float? voxel = null)
        {
            var part = ClothChara(nodeId, out _, out var fail);
            if (part == null) return fail;
            float v = voxel ?? ClothValues.Scene(Model.Cloth).Voxel;
            if (v != SceneClothWorld.DefaultVoxel && v != ClothValues.VoxelFine)
                return OpResult.BadArgs("voxel", "0.035 or 0.05", ClothFindings.Limit + ": voxel is 0.035 or 0.05");
            if (ClothWorn(part, nodeId, out fail) == null) return fail;
            var run = part.Bake(nodeId, v);
            if (run == null) return OpResult.Fail(CommandCodes.Internal, "the bake did not start");
            if (run.Done && run.ErrorCode != null) return OpResult.Fail(run.ErrorCode, run.Error, "key");
            var r = OpResult.Success();
            r.Value = run;
            return r;
        }

        // ------------------------------------------------------------ pins, grabs

        // the instances a point acts on: the renderer named, else every instance whose particle nearest to the point lies within the radius, else the one
        // nearest to it; each with its nearest particle
        List<(ClothPartEntry entry, int particle)> ClothAt(ClothPart part, string nodeId, List<ClothPartEntry> entries, Vector3 at, float radius, bool single, out OpResult fail)
        {
            fail = null;
            var hits = new List<(ClothPartEntry, int, float)>();
            foreach (var e in entries)
            {
                int p = part.NearestParticle(nodeId, e.Key, at, out float d);
                if (p >= 0) hits.Add((e, p, d));
            }
            if (hits.Count == 0)
            {
                fail = OpResult.Unavailable("no cloth instance of these entries is built", "key", "NotBuilt");
                return null;
            }
            var near = single || entries.Count == 1 ? new List<(ClothPartEntry, int, float)>() : hits.Where(h => h.Item3 <= radius).ToList();
            if (near.Count == 0) near.Add(hits.OrderBy(h => h.Item3).First());
            return near.Select(h => (h.Item1, h.Item2)).ToList();
        }

        // render vertices of a set of particles, by the instance's map
        static List<int> ClothVerticesOf(int[] map, ICollection<int> particles)
        {
            var set = particles as HashSet<int> ?? new HashSet<int>(particles);
            var v = new List<int>();
            if (map == null) return v;
            for (int i = 0; i < map.Length; i++) if (set.Contains(map[i])) v.Add(i);
            return v;
        }

        static int ClothParticlesOf(int[] map, IEnumerable<int> vertices)
        {
            var set = new HashSet<int>();
            if (map == null) return 0;
            foreach (int v in vertices) if (v >= 0 && v < map.Length) set.Add(map[v]);
            return set.Count;
        }

        /// <summary>
        /// Pins the particles within <paramref name="radius"/> of the particle nearest to <paramref name="at"/> (world) on the part's instances (label «Cloth»):
        /// their render vertices' max-distance multipliers go to 0 in the garment's definition. Value = how many particles are pinned there.
        /// </summary>
        public OpResult ClothPin(string nodeId, string partKey, Vector3 at, float radius, string renderer = null, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            if (!(radius >= ClothEdits.MinRadius && radius <= ClothEdits.MaxRadius))
                return OpResult.BadArgs("radius", "0.005-1", ClothFindings.Limit + ": radius is from 0.005 to 1");
            if (ClothWorn(part, nodeId, out fail) == null) return fail;
            var block = st.Cloth.Clone();
            var entries = ClothEntries(block, nodeId, partKey, renderer, true);
            if (entries.Count == 0) return ClothNoEntry(nodeId, partKey, renderer);
            var targets = ClothAt(part, nodeId, entries, at, radius, false, out fail);
            if (targets == null) return fail;
            int pinned = 0, changed = 0;
            foreach (var (e, p) in targets)
            {
                var d = ClothDefinitionOf(e, out fail);
                if (d == null) return fail;
                var near = part.ParticlesNear(nodeId, e.Key, p, radius);
                var map = part.ParticleOfVertex(nodeId, e.Key);
                changed += ClothEdits.Pin(d, ClothVerticesOf(map, near));
                pinned += near.Count;
                ClothEdits.StoreDefinition(e, d, ClothRes);
            }
            var r = changed > 0 ? ClothCommit(nodeId, block, Labels.Cloth, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = pinned;
            return r;
        }

        /// <summary>
        /// Takes pins off (label «Cloth»): with <paramref name="at"/> those of the particles within <paramref name="radius"/> of the particle nearest to it, without
        /// every pin of the part's entries. Value = how many particles were unpinned.
        /// </summary>
        public OpResult ClothUnpin(string nodeId, string partKey, Vector3? at = null, float? radius = null, string renderer = null, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            float rad = radius ?? ClothUnpinRadius;
            if (!(rad >= ClothEdits.MinRadius && rad <= ClothEdits.MaxRadius))
                return OpResult.BadArgs("radius", "0.005-1", ClothFindings.Limit + ": radius is from 0.005 to 1");
            if (ClothWorn(part, nodeId, out fail) == null) return fail;
            var block = st.Cloth.Clone();
            var entries = ClothEntries(block, nodeId, partKey, renderer, true);
            if (entries.Count == 0) return ClothNoEntry(nodeId, partKey, renderer);
            List<(ClothPartEntry entry, int particle)> targets;
            if (at != null)
            {
                targets = ClothAt(part, nodeId, entries, at.Value, rad, false, out fail);
                if (targets == null) return fail;
            }
            else targets = entries.Select(e => (e, -1)).ToList();
            int unpinned = 0, changed = 0;
            foreach (var (e, p) in targets)
            {
                var d = ClothDefinitionOf(e, out fail);
                if (d == null) return fail;
                var map = part.ParticleOfVertex(nodeId, e.Key);
                var before = d.MultipliersOrDefault();
                changed += p >= 0 ? ClothEdits.Unpin(d, ClothVerticesOf(map, part.ParticlesNear(nodeId, e.Key, p, rad))) : ClothEdits.Unpin(d, null);
                var after = d.MultipliersOrDefault();
                var freed = new List<int>();
                for (int i = 0; i < before.Length && i < after.Length; i++) if (before[i] == 0 && after[i] != 0) freed.Add(i);
                unpinned += map != null ? ClothParticlesOf(map, freed) : freed.Count;
                ClothEdits.StoreDefinition(e, d, ClothRes);
            }
            var r = changed > 0 ? ClothCommit(nodeId, block, Labels.Cloth, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = unpinned;
            return r;
        }

        /// <summary>
        /// A grab (label «Cloth»): the particle nearest to <paramref name="at"/> on the part's instances (the renderer named, else the nearest instance) with the
        /// particles within <paramref name="radius"/> follow <paramref name="to"/>. <paramref name="compliance"/> null: the part's grabCompliance. Value = the grab's id.
        /// </summary>
        public OpResult ClothAddGrab(string nodeId, string partKey, Vector3 at, ClothPoint to, float? radius = null, float? compliance = null, string renderer = null, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            if (to == null) return OpResult.BadArgs("to", "a point");
            if (!to.IsWorld)
            {
                var target = Find(to.Key, "to.key", out fail);
                if (target == null) return fail;
            }
            if (ClothWorn(part, nodeId, out fail) == null) return fail;
            var block = st.Cloth.Clone();
            var entries = ClothEntries(block, nodeId, partKey, renderer, true);
            if (entries.Count == 0) return ClothNoEntry(nodeId, partKey, renderer);
            float rad = radius ?? ClothGrab.DefaultRadius;
            var targets = ClothAt(part, nodeId, entries, at, rad, true, out fail);
            if (targets == null) return fail;
            var (e, p) = targets[0];
            var map = part.ParticleOfVertex(nodeId, e.Key);
            int vertex = map == null ? -1 : Array.IndexOf(map, p);
            if (vertex < 0) return OpResult.Unavailable("the instance of " + e.Renderer + " has no render vertex of particle " + p, "at", "NoVertex");
            float comp;
            if (compliance != null) comp = compliance.Value;
            else
            {
                var d = ClothDefinitionOf(e, out fail);
                if (d == null) return fail;
                comp = ClothValues.Part(e.Values, d.Values, d.Layer, e.Part).GrabCompliance;
            }
            var g = ClothEdits.Grab(e, vertex, rad, to, comp, out string why);
            if (g == null) return ClothRefused(why != null && why.Contains("compliance") ? "compliance" : why != null && why.Contains("radius") ? "radius" : "at", why);
            var r = ClothCommit(nodeId, block, Labels.Cloth, o);
            if (r.Ok) r.Value = g.Id;
            return r;
        }

        /// <summary>
        /// Releases grabs (label «Cloth»): <paramref name="grab"/> by id, else every grab of the part's entries (every part's when null). Value = how many. An
        /// automatic follow of the character running (7.3) is committed first as it stands (its own entry «Grab follows»), so the release is a second entry.
        /// </summary>
        public OpResult ClothRelease(string nodeId, string partKey = null, string grab = null, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (partKey != null && ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            var follow = part.SessionOf(nodeId);
            if (follow != null && follow.Mode == DrapeModes.Follow && follow.Automatic && part.CommitFollow(nodeId)) st = (CharaNodeState)Model.Find(nodeId).State;   // the block after the follow's entry
            var block = st.Cloth.Clone();
            var entries = ClothEntries(block, nodeId, partKey, null, false);
            if (entries.Count == 0) return ClothNoEntry(nodeId, partKey, null);
            int released = 0;
            foreach (var e in entries) released += ClothEdits.Release(e, grab);
            if (grab != null && released == 0) return OpResult.NotFound("no grab \"" + grab + "\" on " + (partKey ?? "the character's cloth"), "grab");
            var r = released > 0 ? ClothCommit(nodeId, block, Labels.Cloth, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = released;
            return r;
        }

        // ------------------------------------------------------------ seams

        /// <summary>
        /// Adds, removes or mends a seam or a button between render vertices <paramref name="a"/> and <paramref name="b"/> of the part's entries (label «Cloth»).
        /// Value = (seams, broken): the seams of the definitions and the broken ones after it, summed over the entries.
        /// </summary>
        public OpResult ClothEditSeam(string nodeId, string partKey, int a, int b, string op, float brk = ClothSeam.DefaultBreak, string kind = ClothSeamKindSeam, string renderer = null, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            if (op != ClothSeamAdd && op != ClothSeamRemove && op != ClothSeamMend) return OpResult.BadArgs("op", "add, remove or mend");
            if (kind != ClothSeamKindSeam && kind != ClothSeamKindButton) return OpResult.BadArgs("kind", "seam or button");
            rt.ApplyNow();
            var block = st.Cloth.Clone();
            var entries = ClothEntries(block, nodeId, partKey, renderer, part.Worn(nodeId) != null);
            if (entries.Count == 0) return ClothNoEntry(nodeId, partKey, renderer);
            bool changed = false;
            int seams = 0, broken = 0;
            foreach (var e in entries)
            {
                var d = ClothDefinitionOf(e, out fail);
                if (d == null) return fail;
                int i = ClothEdits.FindSeam(d, a, b);
                if (op == ClothSeamAdd)
                {
                    if (i < 0)
                    {
                        i = ClothEdits.AddSeam(d, a, b, brk, kind == ClothSeamKindButton ? ClothSeam.KindButton : ClothSeam.KindSeam, out string why);
                        if (i < 0) return ClothRefused(why != null && why.StartsWith("break", StringComparison.Ordinal) ? "break" : why != null && why.Contains(ClothFindings.Limit) ? "a" : "b", why);
                        changed = true;
                    }
                }
                else
                {
                    if (i < 0) return OpResult.NotFound("no seam between " + a + " and " + b + " on " + e.Part + " " + e.Renderer, "a");
                    if (op == ClothSeamRemove)
                    {
                        string why = ClothEdits.RemoveSeam(d, e, i);
                        if (why != null) return ClothRefused("a", why);
                        changed = true;
                    }
                    else changed |= ClothEdits.SetBroken(e, i, false);
                }
                ClothEdits.StoreDefinition(e, d, ClothRes);
                seams += d.Seams.Count;
                broken += e.Broken.Count;
            }
            var r = changed ? ClothCommit(nodeId, block, Labels.Cloth, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = (seams, broken);
            return r;
        }

        // ------------------------------------------------------------ the scene

        /// <summary>Makes an item an obstacle of every cloth instance (shape box or mesh) or takes it out (label «Cloth»); Value = the obstacles there are.</summary>
        public OpResult ClothSetObstacle(string itemId, bool on = true, string shape = null, ExecuteOptions o = default)
        {
            var n = Find(itemId, "key", out var fail);
            if (n == null) return fail;
            if (n.Kind != NodeKind.Item) return OpResult.WrongKind("node " + n.Id + " is a " + KindName(n) + ", not an item", "key", "item");
            if (ClothPart == null) return OpResult.Unsupported("this runtime has no cloth");
            var world = Model.Cloth?.Clone() ?? new SceneClothWorld();
            string why = ClothEdits.SetObstacle(world, n.Id, on, shape, out bool changed);
            if (why != null) return ClothRefused(why.Contains("shape") ? "shape" : "key", why);
            var r = changed ? ClothWorldCommit(world, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = (Model.Cloth?.Obstacles.Count ?? 0);
            return r;
        }

        // ------------------------------------------------------------ the garment store

        // the store of this runtime's UserData (nothing is created until the first save)
        GarmentStore ClothStore(FindingList findings, out OpResult fail)
        {
            fail = null;
            string ud = Services?.UserData;
            if (string.IsNullOrEmpty(ud))
            {
                fail = OpResult.Unavailable("the app has no UserData folder for the garment store", null, "NoUserData");
                return null;
            }
            return GarmentStore.ForUserData(ud, findings);
        }

        static void ClothWarn(OpResult r, FindingList findings)
        {
            foreach (var f in findings) r.Warnings.Add(f.Code + ": " + f.Message);
        }

        /// <summary>Saves the definition of a part's entry (one renderer: name it when the part has several) as a new store row. No history. Value = the row's number.</summary>
        public OpResult ClothDefSave(string nodeId, string partKey, string renderer = null, string name = null)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            rt.ApplyNow();
            var entries = ClothEntries(st.Cloth, nodeId, partKey, renderer, part.Worn(nodeId) != null);
            if (entries.Count == 0) return ClothNoEntry(nodeId, partKey, renderer);
            if (entries.Count > 1)
                return OpResult.Fail(CommandCodes.BadArgs, partKey + " has " + entries.Count + " cloth renderers: name one", "renderer", null, entries.Select(e => e.Renderer).ToList());
            var e0 = entries[0];
            var d = ClothDefinitionOf(e0, out fail);
            if (d == null) return fail;
            var findings = new FindingList();
            var store = ClothStore(findings, out fail);
            if (store == null) return fail;
            GarmentStoreRow row;
            try { row = store.Save(d, string.IsNullOrEmpty(name) ? e0.Renderer : name, DateTime.UtcNow); }
            catch (GarmentStoreException x) { return OpResult.Unavailable(x.Code + ": " + x.Message, null, "StoreWrite"); }
            var r = OpResult.Success();
            ClothWarn(r, findings);
            r.Value = row.No;
            return r;
        }

        /// <summary>The store's rows (of one item's ref when given), in number order. Value = the <see cref="ClothStoreRow"/>s.</summary>
        public OpResult ClothDefList(string itemRef = null)
        {
            var findings = new FindingList();
            var store = ClothStore(findings, out var fail);
            if (store == null) return fail;
            var rows = store.List(itemRef).Select(x => new ClothStoreRow { No = x.No, Key = x.Key, Name = x.Name, Created = x.Created }).ToList();
            var r = OpResult.Success();
            ClothWarn(r, findings);
            r.Value = rows;
            return r;
        }

        /// <summary>Deletes a store row; its blob goes when no row lists it (a blob that cannot be removed stays, with a cloth.storeWrite warning). No history. Value = true.</summary>
        public OpResult ClothDefDelete(int no)
        {
            var findings = new FindingList();
            var store = ClothStore(findings, out var fail);
            if (store == null) return fail;
            bool gone;
            try { gone = store.Delete(no, findings); }
            catch (GarmentStoreException x) { return OpResult.Unavailable(x.Code + ": " + x.Message, "no", "StoreWrite"); }
            if (!gone) return OpResult.NotFound("no garment " + no + " in the store", "no");
            var r = OpResult.Success();
            ClothWarn(r, findings);
            r.Value = true;
            return r;
        }
    }
}
