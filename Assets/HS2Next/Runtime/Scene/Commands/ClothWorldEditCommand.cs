// The one scene command that changes the scene's cloth block (SceneModel.Cloth): it replaces the whole block, and an empty one leaves the scene with none. It holds the before and the
// after as canonical JSON, so nothing is shared with the model or with the caller; a block in the model is never changed in place, so a new object means a change. One change record
// SceneChanged("cloth") per apply and revert. The bus treats it as a property set: it merges with the next such edit when both carry one merge key (a value dragged) and with
// `undo: false` it applies without touching the history. History size: twice the JSON length of before and after.
using System;
using System.Collections.Generic;
using HS2Next.Save;

namespace HS2Next.Scenes
{
    public sealed class ClothWorldEditCommand : ISceneCommand
    {
        /// <summary>The path of the change record (a scene-wide change).</summary>
        public const string ChangePath = SceneClothWorld.MemberName;

        // History labels.
        public const string LabelCloth = ClothEditCommand.LabelCloth;

        /// <summary>The size of an entry without its values.</summary>
        public const long BaseBytes = 256;

        readonly string refused;
        string afterJson, beforeJson;

        /// <summary>
        /// Replaces the scene's block with a copy of <paramref name="after"/> as it stands now (null or an empty block: the scene has none); the caller may go on using its object.
        /// Refused (bad_args) when the block cannot be written or when it breaks a limit of <see cref="SceneClothWorld.Problem"/> the block before it did not (the text names cloth.limit).
        /// </summary>
        public ClothWorldEditCommand(SceneClothWorld after, string label = LabelCloth)
        {
            Label = label ?? LabelCloth;
            try
            {
                if (after != null && !after.IsEmpty) afterJson = after.ToJson();
            }
            catch (SaveFormatException e) { refused = e.Message; }
        }

        public string Label { get; }
        /// <summary>A new copy of the block this edit puts in place; null when it leaves the scene with none.</summary>
        public SceneClothWorld After => Read(afterJson);

        static SceneClothWorld Read(string json) => json == null ? null : SceneClothWorld.Parse(json);

        public void Validate(SceneModel m)
        {
            if (refused != null) throw new CommandException(CommandCodes.BadArgs, "cloth block: " + refused);
            string p = Read(afterJson)?.Problem(m.Cloth);
            if (p != null) throw new CommandException(CommandCodes.BadArgs, "cloth block: " + p);
        }

        public void Apply(SceneModel m, ChangeSink s)
        {
            beforeJson = m.Cloth?.ToJson();
            if (beforeJson == afterJson) return;
            m.Cloth = Read(afterJson);
            s.SceneChanged(ChangePath);
        }

        public void Revert(SceneModel m, ChangeSink s)
        {
            m.Cloth = Read(beforeJson);
            s.SceneChanged(ChangePath);
        }

        /// <summary>Merges the next edit: this entry keeps its before and takes the next one's after.</summary>
        public bool TryMerge(ISceneCommand next)
        {
            if (!(next is ClothWorldEditCommand n)) return false;
            afterJson = n.afterJson;
            return true;
        }

        public long EstimatedBytes => BaseBytes + 2L * ((beforeJson?.Length ?? 0) + (afterJson?.Length ?? 0));

        public IEnumerable<TreeNode> HeldNodes => Array.Empty<TreeNode>();

        public override string ToString() => "cloth world edit \"" + Label + "\"";
    }
}
