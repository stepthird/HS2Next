// What the hair physics panel, the State tab's section «Hair physics», the wind rows and the paint tool call: StudioOps' hair operations and the cloth part's reads, in
// one place. Every edit goes through StudioOps with the options of a user's operation, so the UI works with the bridge off; a read changes nothing. The texts the rows
// show (a part's name, its status line, its findings as sentences) are built here from the strings of the hair physics block.
using System.Collections.Generic;
using System.Text;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.UI.Panels
{
    /// <summary>One part of a character the hair physics UI lists: a worn part with chains, or a part whose entry is kept for another item (missing).</summary>
    public sealed class ChainsPartRow
    {
        /// <summary>The canonical part key (hair:back, clothes:top, acc:&lt;id&gt;).</summary>
        public string Part;
        /// <summary>The worn item's ref ("" when the part is not worn).</summary>
        public string Ref;
        /// <summary>The worn part's chains (0 when it has none now).</summary>
        public int Chains;
        /// <summary>The part has an entry of the worn item: «New physics».</summary>
        public bool On;
        /// <summary>The part has an entry of another item, kept until that item is worn again.</summary>
        public bool Missing;
    }

    public static class ChainsCalls
    {
        // ------------------------------------------------------------ names

        /// <summary>The paint tool's modes and brushes.</summary>
        public const string ModeShape = "paintShape", ModeAngle = "paintAngle";
        public static readonly string[] Modes = { ModeShape, ModeAngle };
        public const string BrushHarder = "harder", BrushSofter = "softer", BrushSet = "set", BrushErase = "erase";
        public static readonly string[] Brushes = { BrushHarder, BrushSofter, BrushSet, BrushErase };
        /// <summary>The brush's radius (units): its limits and the default (1 unit = 10 cm: a back hair's points lie 0.5-0.6 apart, so a stroke at the default reaches
        /// several of them).</summary>
        public const float RadiusMin = 0.05f, RadiusMax = 2f, Radius = 1f;
        /// <summary>A stroke's strength: per cent of the shape, degrees of the movable angle.</summary>
        public const float ShapeStep = 10f, AngleStep = 10f;
        /// <summary>«Set»'s default values: the unpainted shape, an angle.</summary>
        public const float SetShape = ClothPaintedChain.UnpaintedShape, SetAngle = 30f;
        /// <summary>The paint ops of C's HairPaint.</summary>
        public const string OpAdd = "add", OpSet = "set", OpErase = "erase";

        /// <summary>The live values of a part (spec 11.3), in the panel's order; the two switches last.</summary>
        public static readonly string[] Values =
        {
            ClothValues.Shape, ClothValues.Angle, ClothValues.Damping, ClothValues.Inertia, ClothValues.Gravity, ClothValues.Sag, ClothValues.Radius, ClothValues.Lateral,
            ClothValues.LateralBand, ClothValues.LateralReach, ClothValues.WindResponse, ClothValues.MaxSpeed,
        };
        public static readonly string[] Switches = { ClothValues.CollideBody, ClothValues.CollideClothes };

        /// <summary>The finding ids of spec 18.3 in the order the panel lists them.</summary>
        public static readonly string[] FindingIds =
        {
            ChainFindings.Missing, ChainFindings.FieldPending, ChainFindings.NoNeighbours, ChainFindings.Degenerate, ChainFindings.Tree, ChainFindings.UpdateMode,
            ChainFindings.SharedBones, ChainFindings.SurfaceSkipped, ChainFindings.ShaderHoles, ChainFindings.PaintMismatch, Riding,
        };
        /// <summary>A particle too close to the one before it to collide (it follows it), reported by the runtime with its count.</summary>
        public const string Riding = "hair.riding";

        /// <summary>A part key as an element name's tag: every character outside [A-Za-z0-9_] becomes '-' (hair:back -> hair-back).</summary>
        public static string Tag(string part)
        {
            if (part == null) return "";
            var sb = new StringBuilder(part.Length);
            foreach (char ch in part) sb.Append((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_' ? ch : '-');
            return sb.ToString();
        }

        /// <summary>A finding id without its "hair." prefix (the strings' key: chains.finding.&lt;id&gt;; the element name chains-finding-&lt;id&gt;).</summary>
        public static string FindingTag(string id) => id != null && id.StartsWith("hair.", System.StringComparison.Ordinal) ? id.Substring(5) : id;

        // ------------------------------------------------------------ reads

        public static ClothPart Part(UiContext ctx) => ctx?.Ops?.ClothPart;

        /// <summary>The character's cloth block as it stands (not to be changed); null for anything else.</summary>
        public static CharaCloth Block(UiContext ctx, string node) => node == null ? null : ctx.Ops.ClothBlock(node);

        /// <summary>A part's chain instance, or null.</summary>
        public static ChainInstance Instance(UiContext ctx, string node, string part) => node == null || part == null ? null : Part(ctx)?.ChainInstanceOf(node, part);

        /// <summary>
        /// The parts of a built character the UI lists, in part-key order: every worn part with chains, and every part whose entry is kept for another item and
        /// that has no chains now; empty when the character is not built.
        /// </summary>
        public static List<ChainsPartRow> Parts(UiContext ctx, string node)
        {
            var l = new List<ChainsPartRow>();
            var cp = Part(ctx);
            var worn = node != null ? cp?.Worn(node) : null;
            if (worn == null) return l;
            var block = Block(ctx, node);
            var seen = new HashSet<string>(System.StringComparer.Ordinal);
            foreach (var p in worn)
            {
                if (p.Chains <= 0 || p.Part == null || !seen.Add(p.Part)) continue;
                var row = new ChainsPartRow { Part = p.Part, Ref = p.Ref ?? "", Chains = p.Chains };
                if (block != null)
                    foreach (var e in block.ChainsOf(p.Part))
                    {
                        if (e.ActsOn(row.Ref)) row.On = true;
                        else row.Missing = true;
                    }
                l.Add(row);
            }
            if (block != null)
                foreach (var e in block.AppliedChains())
                {
                    string k = ClothPartKeys.Canonical(e.Part) ?? e.Part;
                    if (k == null || !seen.Add(k)) continue;
                    l.Add(new ChainsPartRow { Part = k, Ref = "", Chains = 0, Missing = true });
                }
            l.Sort((a, b) => string.CompareOrdinal(a.Part, b.Part));
            return l;
        }

        /// <summary>The part's name as the Edit tab names it (hair and clothes); an accessory by its key.</summary>
        public static string PartName(UiContext ctx, string part)
        {
            var c = ClothPartKeys.Canonical(part) ?? part ?? "";
            if (c.StartsWith(ClothPartKeys.HairPrefix, System.StringComparison.Ordinal)) return ctx.L10n.Get("inspector.charaEdit.hair.part." + c.Substring(ClothPartKeys.HairPrefix.Length));
            if (c.StartsWith(ClothPartKeys.ClothesPrefix, System.StringComparison.Ordinal)) return ctx.L10n.Get("inspector.charaEdit.clothes.kind." + c.Substring(ClothPartKeys.ClothesPrefix.Length));
            return c;
        }

        /// <summary>A row's tooltip: the part key and the item.</summary>
        public static string PartTip(ChainsPartRow r) => r.Ref.Length > 0 ? r.Part + "  " + r.Ref : r.Part;

        /// <summary>
        /// The status line of a part: «New physics · N chains · M points · neighbours: …» while its new physics runs, «Showing the game's swing» while the A/B shows
        /// the game's, the hair.missing sentence for a part whose entry is kept for another item, null otherwise (no line).
        /// </summary>
        public static string StatusText(UiContext ctx, ChainsPartRow row, ChainInstance ch)
        {
            if (row != null && !row.On) return row.Missing ? ctx.L10n.Get("chains.finding.missing") : null;
            if (ch == null) return null;
            if (ch.ShowGame) return ctx.L10n.Get("chains.compare.on");
            return ctx.L10n.Format("chains.status", ch.Chains.Count, ch.Particles, RuleText(ctx, ch.Neighbours));
        }

        /// <summary>«ring of K», «K pairs», «from the saved definition», «none».</summary>
        public static string RuleText(UiContext ctx, ChainNeighbourSet n)
        {
            if (n == null) return ctx.L10n.Get("chains.rule.none");
            switch (n.Rule)
            {
                case ChainNeighbourRule.Ring: return ctx.L10n.Format("chains.rule.ring", n.RingSize);
                case ChainNeighbourRule.Bundle: return ctx.L10n.Format("chains.rule.bundle", n.Pairs.Count);
                case ChainNeighbourRule.Definition: return ctx.L10n.Get("chains.rule.definition");
                default: return ctx.L10n.Get("chains.rule.none");
            }
        }

        /// <summary>
        /// The part's findings as (id, sentence), in <see cref="FindingIds"/>' order (others the runtime adds after them, when a sentence exists): the texts of the
        /// operations (hair.status's "id" or "id: detail": the instance's own and the character's that reach it), and hair.missing for a part whose entry is kept
        /// for another item.
        /// </summary>
        public static List<(string id, string text)> Findings(UiContext ctx, ChainsPartRow row, ChainInstance ch)
        {
            var detail = new Dictionary<string, string>(System.StringComparer.Ordinal);
            if (row != null && row.Missing && !row.On) detail[ChainFindings.Missing] = "";
            if (ch != null)
                foreach (var f in StudioOps.HairFindings(ch))
                {
                    if (string.IsNullOrEmpty(f)) continue;
                    int k = f.IndexOf(": ", System.StringComparison.Ordinal);
                    string id = k < 0 ? f : f.Substring(0, k);
                    if (!detail.ContainsKey(id)) detail[id] = k < 0 ? "" : f.Substring(k + 2);
                }
            var l = new List<(string, string)>();
            var order = new List<string>(FindingIds);
            foreach (var id in detail.Keys) if (!order.Contains(id)) order.Add(id);
            foreach (var id in order)
            {
                if (!detail.TryGetValue(id, out var d)) continue;
                string key = "chains.finding." + FindingTag(id);
                if (!ctx.L10n.TryGet(key, out _)) continue;   // a finding without a sentence is not shown
                l.Add((id, ctx.L10n.Format(key, d)));
            }
            return l;
        }

        /// <summary>
        /// (spec 13) The Drape panel's and the «Cloth» section's line under a still cloth garment: «These pieces stop swinging while this garment is cloth: …» with the
        /// renderers of other parts weighted to the bones the part's chains hold still that the user can see (active in the hierarchy; names joined, ordinal order);
        /// null when there is none.
        /// </summary>
        public static string SharedBonesText(UiContext ctx, string node, string part)
        {
            var names = SharedBonesNames(ctx, node, part, null);
            return names.Count == 0 ? null : ctx.L10n.Format("drape.sharedBones", string.Join(", ", names));
        }

        /// <summary>
        /// The renderers the line names (ordinal order): those of the character's rows (cloth.status's sharedChainBones of the part) that are active in the hierarchy;
        /// the others (a hidden half, a taken-off piece) go to <paramref name="hidden"/> when given.
        /// </summary>
        public static List<string> SharedBonesNames(UiContext ctx, string node, string part, List<string> hidden)
        {
            var l = new List<string>();
            var rows = node == null || part == null ? null : ctx.Ops.ClothSharedChainBones(node, part);
            if (rows == null || rows.Count == 0) return l;
            var root = ctx.Runtime?.FindChara(node)?.Root;
            var active = new HashSet<string>(System.StringComparer.Ordinal);
            if (root)
                foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr && smr.gameObject.activeInHierarchy) active.Add(smr.name);
            var names = new SortedSet<string>(System.StringComparer.Ordinal);
            foreach (var r in rows) if (!string.IsNullOrEmpty(r.Renderer)) names.Add(r.Renderer);
            foreach (var n in names)
            {
                if (active.Contains(n)) l.Add(n);
                else hidden?.Add(n);
            }
            return l;
        }

        /// <summary>The scene's wind as it acts (the scene block's values, clamped).</summary>
        public static ClothWindValues Wind(UiContext ctx) => ClothValues.Wind(ctx.Ops.ClothWorldBlock);

        /// <summary>A part's painted value of a channel at a particle (index in its chain's build order): the shape in per cent (100 unpainted) or the angle in degrees
        /// (-1 unpainted); <paramref name="painted"/> false when the entry paints nothing there.</summary>
        public static int PaintedValue(ClothChainEntry e, string root, int index, string channel, out bool painted)
        {
            painted = false;
            int un = channel == ClothPaintedChain.AngleName ? ClothPaintedChain.UnpaintedAngle : ClothPaintedChain.UnpaintedShape;
            var pc = e?.PaintOf(root);
            var a = pc?.Get(channel);
            if (a == null || index < 0 || index >= a.Length) return un;
            painted = a[index] != un;
            return a[index];
        }

        /// <summary>The entry of the worn item of a part (the one that acts), or null.</summary>
        public static ClothChainEntry ActiveEntry(UiContext ctx, string node, ChainInstance ch)
        {
            if (ch == null) return null;
            var block = Block(ctx, node);
            var e = block?.FindChain(ch.Part, ch.Entry?.Ref ?? "");
            return e ?? ch.Entry;
        }

        // ------------------------------------------------------------ edits

        /// <summary>«New physics» (on) or «Game» (off): one entry «Hair physics».</summary>
        public static OpResult Use(UiContext ctx, string node, string part, bool on) => ctx.Ops.HairUse(node, new[] { part }, on, UiContext.User(OpLabels.HairPhysics));

        /// <summary>A live value of the part (one entry «Hair physics»; a merge key chains a dragged value's steps); null = the default.</summary>
        public static OpResult Set(UiContext ctx, string node, string part, string name, JToken value, string mergeKey = null) =>
            ctx.Ops.HairSet(node, part, new JObject { [name] = value ?? JValue.CreateNull() }, UiContext.User(OpLabels.HairPhysics, mergeKey));

        /// <summary>«Reset values»: every live value of the part back to its default (one entry «Hair physics»).</summary>
        public static OpResult Reset(UiContext ctx, string node, string part) => ctx.Ops.HairReset(node, part, UiContext.User(OpLabels.HairPhysics));

        /// <summary>«Compare with the game's swing»: the part's game chains (true) or its new physics (false); not saved, no entry.</summary>
        public static OpResult Compare(UiContext ctx, string node, string part, bool game) => ctx.Ops.HairCompare(node, part, game);

        /// <summary>A wind value of the scene (one entry «Wind»; a merge key chains a dragged value's steps); null = the default.</summary>
        public static OpResult SetWind(UiContext ctx, string name, JToken value, string mergeKey = null) =>
            ctx.Ops.HairWind(new JObject { [name] = value ?? JValue.CreateNull() }, 0f, UiContext.User(OpLabels.HairWind, mergeKey));

        /// <summary>The tool's paint of the given particles (inside the stroke's edit): add, set or erase on one channel.</summary>
        public static OpResult Paint(UiContext ctx, string node, string part, IReadOnlyList<ChainInstance.PaintTarget> targets, string channel, string op, float value) =>
            ctx.Ops.HairPaint(node, part, targets, channel, op, value, UiContext.User(channel == ClothPaintedChain.AngleName ? OpLabels.HairPaintAngle : OpLabels.HairPaintShape));

        /// <summary>The paint channel of a tool mode.</summary>
        public static string ChannelOf(string mode) => mode == ModeAngle ? ClothPaintedChain.AngleName : ClothPaintedChain.ShapeName;

        /// <summary>The history label of a tool mode's stroke.</summary>
        public static string LabelOf(string mode) => mode == ModeAngle ? OpLabels.HairPaintAngle : OpLabels.HairPaintShape;

        /// <summary>The overlay's colour of a painted value: white unpainted; warm = stiffer or narrower, cool = softer or wider, stronger the farther from neutral.</summary>
        public static Color PaintColour(string channel, bool painted, float value, float mapped)
        {
            if (!painted) return new Color(0.92f, 0.92f, 0.92f, 1f);
            float t = channel == ClothPaintedChain.AngleName ? (mapped - value) / 30f : (value - ClothPaintedChain.UnpaintedShape) / 100f;
            t = Mathf.Clamp(t, -1f, 1f);
            var warm = new Color(1f, 0.35f, 0.15f, 1f);
            var cool = new Color(0.25f, 0.6f, 1f, 1f);
            var neutral = new Color(0.92f, 0.92f, 0.92f, 1f);
            float k = 0.35f + 0.65f * Mathf.Abs(t);
            return t >= 0f ? Color.Lerp(neutral, warm, k) : Color.Lerp(neutral, cool, k);
        }
    }
}
