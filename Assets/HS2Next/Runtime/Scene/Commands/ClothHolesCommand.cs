// Shot holes into a character's cloth block without the whole block's JSON (Phase 7.3a; the lead's light-path ruling): the
// frame's holes of one character, in hit order, appended to the garments' `looks` entries by S's ClothLooks.Ensure and AddHole (the merge at 64 included).
// The block is replaced by a new object as every cloth edit replaces it (7.1: a block in the model is never changed in place): a shallow copy that shares
// every member of the block before but a new `looks` list in which only the touched entries are cloned. No JSON is written or read. One change record
// NodeChanged(id, "chara.cloth.looks"): the cloth part follows a holes-only change narrowly. Made NotRecorded by ClothShotHoles (no history entry, as the
// shot's stain); the bus treats it as a property set (CommandBus.IsPropertyOnly), so it leaves the history as it is. Revert puts the block before back.
using System;
using System.Collections.Generic;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;

namespace HS2Next.Scenes
{
    public sealed class ClothHolesCommand : ISceneCommand
    {
        /// <summary>The path of the change record: a holes-only change of the block's `looks`.</summary>
        public const string ChangePath = ClothEditCommand.ChangePath + ".looks";
        public const string LabelShotHoles = "Shot holes";

        readonly string nodeId;
        readonly List<(ClothGarmentKey key, ClothSmallHole hole)> holes;
        CharaCloth before;

        /// <summary>The holes of character <paramref name="nodeId"/>, in order; each hole is copied in.</summary>
        public ClothHolesCommand(string nodeId, IReadOnlyList<(ClothGarmentKey key, ClothSmallHole hole)> holes)
        {
            this.nodeId = nodeId;
            this.holes = new List<(ClothGarmentKey, ClothSmallHole)>(holes?.Count ?? 0);
            if (holes != null) foreach (var (k, h) in holes) this.holes.Add((k, h.Clone()));
        }

        public string Label => LabelShotHoles;
        public string NodeId => nodeId;
        /// <summary>After Apply: the garments whose entry merged its two nearest holes to make room (64 held).</summary>
        public readonly List<ClothGarmentKey> Merged = new List<ClothGarmentKey>();
        /// <summary>After Apply: the holes put in.</summary>
        public int Added { get; private set; }

        static CharaNodeState StateOf(SceneModel m, string id)
        {
            var n = m.Find(id) ?? throw new CommandException(CommandCodes.NotFound, "node " + id + " is not in the scene");
            return n.State as CharaNodeState ?? throw new CommandException(CommandCodes.WrongKind, "node " + id + " is not a character");
        }

        public void Validate(SceneModel m)
        {
            var st = StateOf(m, nodeId);
            var block = st.Cloth ?? new CharaCloth();
            int fresh = 0;
            var seen = new List<ClothGarmentKey>();
            foreach (var (k, _) in holes)
            {
                if (ClothPartKeys.Canonical(k.Part) == null || string.IsNullOrEmpty(k.Renderer) || !JsonText.IsRef(k.Ref))
                    throw new CommandException(CommandCodes.BadArgs, "cloth block: a shot's hole names no garment (" + k.Part + " " + k.Renderer + ")");
                if (block.FindLook(k) == null && !seen.Exists(x => x.Equals(k))) { seen.Add(k); fresh++; }
            }
            if (block.Looks.Count + fresh > ClothLimits.MaxLooks)
                throw new CommandException(CommandCodes.BadArgs, "cloth block: " + ClothFindings.Limit + ": more than " + ClothLimits.MaxLooks + " look entries");
        }

        public void Apply(SceneModel m, ChangeSink s)
        {
            var st = StateOf(m, nodeId);
            before = st.Cloth ?? new CharaCloth();
            var next = ShallowOf(before);
            var cloned = new List<ClothLookEntry>();
            Merged.Clear();
            Added = 0;
            foreach (var (k, h) in holes)
            {
                var e = next.FindLook(k);
                if (e != null && !cloned.Contains(e))
                {
                    int i = next.Looks.IndexOf(e);
                    e = e.Clone();
                    next.Looks[i] = e;
                    cloned.Add(e);
                }
                if (e == null)
                {
                    e = ClothLooks.Ensure(next, k, out string why) ?? throw new CommandException(CommandCodes.BadArgs, "cloth block: " + why);
                    cloned.Add(e);
                }
                ClothLooks.AddHole(e, h.Clone(), out bool merged);
                if (merged && !Merged.Exists(x => x.Equals(e.Key))) Merged.Add(e.Key);
                Added++;
            }
            if (Added == 0) return;
            st.Cloth = next;
            s.NodeChanged(nodeId, ChangePath);
        }

        public void Revert(SceneModel m, ChangeSink s)
        {
            if (before == null) return;
            StateOf(m, nodeId).Cloth = before;
            s.NodeChanged(nodeId, ChangePath);
        }

        /// <summary>The block with a new `looks` list (its entries shared until touched); every other member shared as is: S's CharaCloth.ShallowCopy (tests: its JSON is the block's).</summary>
        public static CharaCloth ShallowOf(CharaCloth b) => b.ShallowCopy();   // S's: every member shared, a new `looks` list

        public bool TryMerge(ISceneCommand next) => false;
        public long EstimatedBytes => 256 + 64L * holes.Count;
        public IEnumerable<TreeNode> HeldNodes => Array.Empty<TreeNode>();
        public override string ToString() => "shot holes (" + holes.Count + ") of " + nodeId;
    }
}
