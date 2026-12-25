// The one scene command that changes a character's cloth block (CharaNodeState.Cloth): it replaces the whole block of a node. It holds the before and the after as canonical JSON, so
// nothing is shared with the model or with the caller, applies by reading the after into a new block and reverts by reading the before; a block in the model is never changed in place by
// an edit, so a new object means a change. One change record NodeChanged(id, "chara.cloth") per apply and revert. The bus treats it as a property set: it merges with the next edit of the
// same node when both carry one merge key (a value dragged) and with `undo: false` it applies without touching the history. The blobs a block names (definitions, drapes) go into the
// scene's resources before the edit is made: an edit that names a blob the scene does not hold, and the block before it did not name, is refused. Every operation of a user or a command
// on the block is one of these, and a settle when it ends; what a live solve does is not. History size: twice the JSON length of before and after, and the bytes of the blobs that only
// one side names (what the entry keeps alive).
using System;
using System.Collections.Generic;
using HS2Next.Save;

namespace HS2Next.Scenes
{
    public sealed class ClothEditCommand : ISceneCommand
    {
        /// <summary>The path of the change record.</summary>
        public const string ChangePath = "chara." + CharaCloth.MemberName;

        // History labels.
        public const string LabelCloth = "Cloth";
        public const string LabelDrape = "Drape";
        public const string LabelHair = "Hair physics";

        /// <summary>The size of an entry without its values.</summary>
        public const long BaseBytes = 256;

        readonly string nodeId;
        readonly string refused;
        string afterJson, beforeJson;
        ResStore res;
        long blobBytes;

        /// <summary>
        /// Replaces the block of character <paramref name="nodeId"/> with a copy of <paramref name="after"/> as it stands now (null: an empty block); the caller may go on using its
        /// object. Refused when the node is missing (not_found) or is not a character (wrong_kind), and (bad_args) when the block cannot be written, when its grab ids break
        /// <see cref="CharaCloth.IdProblem"/>, when it breaks a limit of <see cref="CharaCloth.Problem"/> the block before it did not (the text names cloth.limit), or when it names a
        /// blob the scene's resources do not hold and the block before did not name.
        /// </summary>
        public ClothEditCommand(string nodeId, CharaCloth after, string label = LabelCloth)
        {
            this.nodeId = nodeId;
            Label = label ?? LabelCloth;
            try
            {
                var block = after ?? new CharaCloth();
                refused = block.IdProblem();
                afterJson = block.ToJson();
            }
            catch (SaveFormatException e) { refused = e.Message; }
        }

        public string Label { get; }
        /// <summary>The character node.</summary>
        public string NodeId => nodeId;
        /// <summary>A new copy of the block this edit puts in place; null when it cannot be written.</summary>
        public CharaCloth After => afterJson == null ? null : CharaCloth.Parse(afterJson);

        static CharaNodeState StateOf(SceneModel m, string id)
        {
            var n = m.Find(id) ?? throw new CommandException(CommandCodes.NotFound, "node " + id + " is not in the scene");
            return n.State as CharaNodeState ?? throw new CommandException(CommandCodes.WrongKind, "node " + id + " is not a character");
        }

        public void Validate(SceneModel m)
        {
            var st = StateOf(m, nodeId);
            if (refused != null) throw new CommandException(CommandCodes.BadArgs, "cloth block: " + refused);
            var after = CharaCloth.Parse(afterJson);
            string p = after.Problem(st.Cloth) ?? MissingBlob(m, st.Cloth, after);
            if (p != null) throw new CommandException(CommandCodes.BadArgs, "cloth block: " + p);
        }

        // A blob the after names that the before did not, and that the scene's resources do not hold.
        static string MissingBlob(SceneModel m, CharaCloth before, CharaCloth after)
        {
            var had = new HashSet<string>(before.ResNames(), StringComparer.Ordinal);
            foreach (var n in after.ResNames())
                if (!had.Contains(n) && !(m.File?.Res?.Contains(n) ?? false)) return ClothFindings.BlobMissing + ": " + n + " is not in the scene's resources";
            return null;
        }

        public void Apply(SceneModel m, ChangeSink s)
        {
            var st = StateOf(m, nodeId);
            res = m.File?.Res;
            beforeJson = st.Cloth.ToJson();
            blobBytes = ClothHistory.OwnBlobBytes(res, beforeJson, afterJson);
            if (beforeJson == afterJson) return;
            st.Cloth = CharaCloth.Parse(afterJson);
            s.NodeChanged(nodeId, ChangePath);
        }

        public void Revert(SceneModel m, ChangeSink s)
        {
            StateOf(m, nodeId).Cloth = CharaCloth.Parse(beforeJson);
            s.NodeChanged(nodeId, ChangePath);
        }

        /// <summary>Merges the next edit of the same node: this entry keeps its before and takes the next one's after.</summary>
        public bool TryMerge(ISceneCommand next)
        {
            if (!(next is ClothEditCommand n) || !string.Equals(n.nodeId, nodeId, StringComparison.Ordinal)) return false;
            afterJson = n.afterJson;
            blobBytes = ClothHistory.OwnBlobBytes(res ?? n.res, beforeJson, afterJson);
            return true;
        }

        /// <summary>The bytes of the blobs only one side of the entry names.</summary>
        public long BlobBytes => blobBytes;

        public long EstimatedBytes => BaseBytes + 2L * ((beforeJson?.Length ?? 0) + (afterJson?.Length ?? 0)) + blobBytes;

        public IEnumerable<TreeNode> HeldNodes => Array.Empty<TreeNode>();

        public override string ToString() => "cloth edit \"" + Label + "\" of " + nodeId;
    }

    static class ClothHistory
    {
        /// <summary>The bytes, in <paramref name="res"/>, of the blobs named by one of the two blocks and not by the other.</summary>
        public static long OwnBlobBytes(ResStore res, string beforeJson, string afterJson)
        {
            if (res == null || beforeJson == null || afterJson == null) return 0;
            var a = new HashSet<string>(CharaCloth.Parse(beforeJson).ResNames(), StringComparer.Ordinal);
            var b = new HashSet<string>(CharaCloth.Parse(afterJson).ResNames(), StringComparer.Ordinal);
            long n = 0;
            foreach (var x in a) if (!b.Contains(x)) n += res.Get(x)?.LongLength ?? 0;
            foreach (var x in b) if (!a.Contains(x)) n += res.Get(x)?.LongLength ?? 0;
            return n;
        }
    }
}
