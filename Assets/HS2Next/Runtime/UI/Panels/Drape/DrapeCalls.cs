// What the drape tool, the Drape panel and the section call: StudioOps' drape operations and the cloth part's reads, in one place. Every edit goes through StudioOps with
// the options of a user's operation, so the tools work with the bridge off; a read changes nothing. (7.3a) The tear look: its values, presets and copy, the
// small holes, the Cut mode's click, the «Mend» brush, the «Weak spots» paint.
using System.Collections.Generic;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.UI.Panels
{
    internal static class DrapeCalls
    {
        // ------------------------------------------------------------ names

        public const string StateNotCloth = StudioOps.DrapeStateNotCloth, StateCloth = StudioOps.DrapeStateCloth, StateLive = StudioOps.DrapeStateLive,
            StateHidden = StudioOps.DrapeStateHidden, StateUnreadable = StudioOps.DrapeStateUnreadable;
        public const string CancelField = StudioOps.DrapeCancelField, CancelSession = StudioOps.DrapeCancelSession;
        public const string FlapsRemove = StudioOps.DrapeFlapsRemove, FlapsRestore = StudioOps.DrapeFlapsRestore;
        public static IReadOnlyList<string> WeightSources => StudioOps.DrapeWeightSources;
        public const float RadiusMin = StudioOps.DrapeRadiusMin, RadiusMax = StudioOps.DrapeRadiusMax, Radius = StudioOps.DrapeRadius;
        public const float DragStrength = StudioOps.DrapeDragStrength, StrokeStrength = StudioOps.DrapeStrokeStrength, StrokeStrengthMin = StudioOps.DrapeStrokeStrengthMin;

        /// <summary>The weight source a part takes when none is chosen.</summary>
        public static string DefaultWeightSource(string partKey) => StudioOps.DrapeDefaultWeightSource(partKey);

        // ------------------------------------------------------------ reads

        public static ClothPart Part(UiContext ctx) => ctx?.Ops?.ClothPart;

        /// <summary>The worn skinned renderers of clothes and accessories of a built character; empty when it is not built.</summary>
        public static List<DrapeGarmentRow> Garments(UiContext ctx, string node)
        {
            var l = new List<DrapeGarmentRow>();
            var r = ctx.Ops.DrapeGarments(node);
            if (!r.Ok || !(r.Value is List<DrapeGarmentRow> rows)) return l;
            foreach (var row in rows)
            {
                var kind = ClothPartKeys.KindOf(row.Part);
                if (kind == ClothPartKeys.Kind.Clothes || kind == ClothPartKeys.Kind.Accessory) l.Add(row);
            }
            return l;
        }

        /// <summary>The character's cloth block as it stands (not to be changed); null for anything else.</summary>
        public static CharaCloth Block(UiContext ctx, string node) => ctx.Ops.ClothBlock(node);

        // ------------------------------------------------------------ the tool

        public static OpResult Press(UiContext ctx, string node, ClothGarmentKey key, DrapeBegin b) => ctx.Ops.DrapePress(node, key, b, UiContext.User());
        public static bool Move(UiContext ctx, string node, Vector3 target) => ctx.Ops.DrapeMove(node, target);
        public static bool Point(UiContext ctx, string node, Vector3 point, float dt) => ctx.Ops.DrapePoint(node, point, dt);
        public static bool Release(UiContext ctx, string node, bool relax) => ctx.Ops.DrapeRelease(node, relax);
        public static OpResult Cancel(UiContext ctx, string node, string what) => ctx.Ops.DrapeCancel(node, what);

        /// <summary>The Button mode's release: a button that fastens (pulls the two points together, then joins them), or with <paramref name="seam"/> a seam
        /// that keeps their distance.</summary>
        public static OpResult ButtonAdd(UiContext ctx, string node, ClothGarmentKey key, int a, int b, bool seam) =>
            ctx.Ops.DrapeButtonAdd(node, key.Part, key.Renderer, a, b, seam, UiContext.User(OpLabels.ClothButton), !seam);

        public static OpResult ButtonRemove(UiContext ctx, string node, ClothGarmentKey key, int a, int b) =>
            ctx.Ops.DrapeButtonRemove(node, key.Part, key.Renderer, a, b, UiContext.User(OpLabels.ClothButton));

        // ------------------------------------------------------------ the panel

        /// <summary>(73f) «Quick tear» on a cloth garment: the panel's action (16 ms a frame), a seed drawn now, one entry «Quick tear». Value = the DrapeRun.</summary>
        public static OpResult QuickTear(UiContext ctx, string node, ClothGarmentKey key) =>
            ctx.Ops.UndressQuickTear(node, key.Part, key.Renderer, 0, true, UiContext.User(OpLabels.ClothQuickTear));

        public static OpResult MakeCloth(UiContext ctx, string node, ClothGarmentKey key, bool removeFlaps, bool avoidOthers) =>
            ctx.Ops.DrapeMakeCloth(node, key.Part, key.Renderer, removeFlaps, avoidOthers, UiContext.User(OpLabels.Cloth));

        public static OpResult TakeBack(UiContext ctx, string node, ClothGarmentKey key) => ctx.Ops.ClothUse(node, key.Part, key.Renderer, false, null, false, UiContext.User(OpLabels.Cloth));
        public static OpResult Reset(UiContext ctx, string node, ClothGarmentKey key) => ctx.Ops.ClothReset(node, key.Part, key.Renderer, UiContext.User(OpLabels.Cloth));
        public static OpResult Bake(UiContext ctx, string node) => ctx.Ops.ClothBake(node);
        public static OpResult FreezeAll(UiContext ctx, string node, ClothGarmentKey key, bool all) => ctx.Ops.DrapeFreeze(node, key.Part, key.Renderer, all, UiContext.User(OpLabels.ClothFreeze));
        public static OpResult MendAll(UiContext ctx, string node, ClothGarmentKey key) => ctx.Ops.DrapeMendAll(node, key.Part, key.Renderer, UiContext.User(OpLabels.Cloth));
        public static OpResult Flaps(UiContext ctx, string node, ClothGarmentKey key, string op) => ctx.Ops.DrapeFlaps(node, key.Part, key.Renderer, op, UiContext.User(OpLabels.ClothFlaps));
        public static OpResult DoubleSided(UiContext ctx, string node, ClothGarmentKey key, bool on) => ctx.Ops.DrapeDoubleSided(node, key.Part, key.Renderer, on, UiContext.User(OpLabels.ClothDoubleSided));
        public static OpResult Weights(UiContext ctx, string node, ClothGarmentKey key, string source) => ctx.Ops.DrapeWeights(node, key.Part, key.Renderer, source, UiContext.User(OpLabels.ClothWeights));
        public static OpResult Masks(UiContext ctx, string node, string upper, string lower, string bra) => ctx.Ops.DrapeMasks(node, upper, lower, bra, UiContext.User(OpLabels.ClothMasks));
        public static OpResult Resettle(UiContext ctx, string node) => ctx.Ops.DrapeResettle(node, null, null, UiContext.User(OpLabels.ClothDrape));
        public static OpResult LetFall(UiContext ctx, string node, ClothGarmentKey key) => ctx.Ops.ClothSettle(node, new[] { key.Part }, null, UiContext.User(OpLabels.ClothDrape));
        public static OpResult Layers(UiContext ctx, string node, IList<ClothGarmentKey> innerFirst) => ctx.Ops.DrapeLayers(node, innerFirst, UiContext.User(OpLabels.Cloth));

        /// <summary>A part value of the garment (one entry «Cloth»; a merge key chains a dragged value's steps).</summary>
        public static OpResult SetValue(UiContext ctx, string node, ClothGarmentKey key, string name, JToken value, string mergeKey = null) =>
            ctx.Ops.ClothSet(node, key.Part, key.Renderer, new JObject { [name] = value }, StudioOps.ClothScopePart, UiContext.User(OpLabels.Cloth, mergeKey));

        /// <summary>A scene value (the voxel, «Re-settle after pose changes»; one entry «Cloth»).</summary>
        public static OpResult SetScene(UiContext ctx, string name, JToken value) =>
            ctx.Ops.ClothSet(null, null, null, new JObject { [name] = value }, StudioOps.ClothScopeScene, UiContext.User(OpLabels.Cloth));

        public static OpResult DefSave(UiContext ctx, string node, ClothGarmentKey key, string name) => ctx.Ops.ClothDefSave(node, key.Part, key.Renderer, name);
        public static OpResult DefApply(UiContext ctx, string node, ClothGarmentKey key, int no) => ctx.Ops.DrapeDefApply(node, key.Part, key.Renderer, no, UiContext.User(OpLabels.Cloth));
        public static OpResult DefDelete(UiContext ctx, int no) => ctx.Ops.ClothDefDelete(no);

        /// <summary>The store's rows of this garment, newest first; empty when the store cannot be read.</summary>
        public static List<ClothStoreRow> DefRows(UiContext ctx, ClothGarmentKey key)
        {
            var l = new List<ClothStoreRow>();
            var r = ctx.Ops.ClothDefList(key.Ref);
            if (!r.Ok || !(r.Value is List<ClothStoreRow> rows)) return l;
            foreach (var row in rows) if (row.Key != null && row.Key.Matches(key)) l.Add(row);
            l.Sort((a, b) => b.No.CompareTo(a.No));
            return l;
        }

        // ------------------------------------------------------------ undressing, tearing, grabbing (7.3)

        /// <summary>A button of an opening's row moves its ring this far along the body (units; 5 cm).</summary>
        public const float SlideStep = StudioOps.UndressSlideStep;

        /// <summary>The tool's press in Slide, Tear or Grab mode: an interactive session whose commit is «Slide», «Tear» or «Grab».</summary>
        public static OpResult UndressPress(UiContext ctx, string node, ClothGarmentKey key, DrapeBegin b) => ctx.Ops.UndressPress(node, key, b, UiContext.User());

        /// <summary>The Grab mode's release: the garment held at <paramref name="to"/>, the rest, one entry «Grab». False when no grab press runs.</summary>
        public static bool ReleaseGrab(UiContext ctx, string node, ClothPoint to, bool relax) => ctx.Ops.UndressReleaseGrab(node, to, relax);

        /// <summary>An opening's ring moved along the body by <paramref name="by"/> units (positive out of the body), the panel's action (16 ms a frame); one entry «Slide».</summary>
        public static OpResult Slide(UiContext ctx, string node, ClothGarmentKey key, int opening, float by) =>
            ctx.Ops.UndressSlide(node, key.Part, key.Renderer, opening.ToString(System.Globalization.CultureInfo.InvariantCulture), by, null, action: true,
                o: UiContext.User(OpLabels.ClothSlide));

        /// <summary>The Cut mode's line: the sheet through each segment and the view's direction at the press; one entry «Cut cloth».</summary>
        public static OpResult CutLine(UiContext ctx, string node, ClothGarmentKey key, IList<Vector3> points, Vector3 view) =>
            ctx.Ops.UndressCut(node, key.Part, key.Renderer, StudioOps.UndressCutLine, points, normal: view, o: UiContext.User(OpLabels.ClothCut));

        /// <summary>«Mend the last tear» (<paramref name="last"/>) and «Mend all tears»: one entry «Mend tears».</summary>
        public static OpResult Mend(UiContext ctx, string node, ClothGarmentKey key, bool last) =>
            ctx.Ops.UndressUntear(node, key.Part, key.Renderer, last, UiContext.User(OpLabels.ClothMend));

        /// <summary>«Take off» of the part (the panel's action, 16 ms a frame): the stages, the item named <paramref name="itemName"/>, the slot off; one entry «Take off».</summary>
        public static OpResult TakeOff(UiContext ctx, string node, string part, string itemName) =>
            ctx.Ops.UndressTakeOff(node, part, null, true, null, -1, true, itemName, UiContext.User(OpLabels.ClothTakeOff));

        /// <summary>«Take off piece»: the loose piece falls, becomes its own item and leaves the garment; one entry «Take off».</summary>
        public static OpResult TakeOffPiece(UiContext ctx, string node, ClothGarmentKey key, int piece, string itemName) =>
            ctx.Ops.UndressTakeOff(node, key.Part, key.Renderer, true, null, piece, true, itemName, UiContext.User(OpLabels.ClothTakeOff));

        /// <summary>«Put back on»: the part's clothes state on (6.3's op, one entry «Clothes»).</summary>
        public static OpResult PutBackOn(UiContext ctx, string node, string part) => ctx.Ops.UndressPutBackOn(node, part, UiContext.User(OpLabels.Clothes));

        /// <summary>The grab list's «Release» and a right press on a grab's handle: the grab leaves, the rest; one entry «Release grab».</summary>
        public static OpResult ReleaseGrabRow(UiContext ctx, string node, ClothGarmentKey key, string grab) =>
            ctx.Ops.UndressGrabRelease(node, key.Part, key.Renderer, grab, UiContext.User(OpLabels.ClothRelease));

        /// <summary>The garment's openings where it is now, in index order (the main ones first in the panel); empty when none or not built.</summary>
        public static List<ClothOpeningRow> Openings(UiContext ctx, string node, ClothGarmentKey key)
        {
            var r = ctx.Ops.UndressOpenings(node, key.Part, key.Renderer);
            return r.Ok && r.Value is List<ClothOpeningRow> l ? l : new List<ClothOpeningRow>();
        }

        /// <summary>Every grab of the character's garments with its target resolved now; empty when none.</summary>
        public static List<DrapeGrabRow> Grabs(UiContext ctx, string node)
        {
            var r = ctx.Ops.UndressGrabs(node);
            return r.Ok && r.Value is List<DrapeGrabRow> l ? l : new List<DrapeGrabRow>();
        }

        /// <summary>The garment's loose pieces now; empty when none or not built.</summary>
        public static List<DrapePiece> Pieces(UiContext ctx, string node, ClothGarmentKey key) => Part(ctx)?.Pieces(node, key) ?? new List<DrapePiece>();

        // ------------------------------------------------------------ the look of torn clothes (7.3a)

        /// <summary>The «Damage» levels of the section's buttons «Light», «Medium», «Heavy» (0-1).</summary>
        public static readonly float[] DamageLevels = { StudioOps.UndressDamageLight, StudioOps.UndressDamageMedium, StudioOps.UndressDamageHeavy };

        /// <summary>The tear look of a worn garment (cloth or not) as it acts now: its values, small holes, mark and weak points; null when it cannot be read.</summary>
        public static UndressLookRow LookRow(UiContext ctx, string node, ClothGarmentKey key)
        {
            var r = ctx.Ops.UndressLookRead(node, key.Part, key.Renderer);
            return r != null && r.Ok ? r.Value as UndressLookRow : null;
        }

        /// <summary>Look values of the garment (one entry «Tear look»; a merge key chains a dragged slider's steps into one entry).</summary>
        public static OpResult Look(UiContext ctx, string node, ClothGarmentKey key, JObject values, string mergeKey = null) =>
            ctx.Ops.UndressLook(node, key.Part, key.Renderer, values, null, UiContext.User(OpLabels.ClothLook, mergeKey));

        /// <summary>«Show the frayed look» on or off (one entry «Tear look»).</summary>
        public static OpResult LookOn(UiContext ctx, string node, ClothGarmentKey key, bool on) =>
            ctx.Ops.UndressLook(node, key.Part, key.Renderer, null, on, UiContext.User(OpLabels.ClothLook));

        /// <summary>«Bold» or «Fine»: the eight look values of the preset in one entry «Tear look».</summary>
        public static OpResult LookPreset(UiContext ctx, string node, ClothGarmentKey key, string preset) =>
            ctx.Ops.UndressLookPreset(node, key.Part, key.Renderer, preset, UiContext.User(OpLabels.ClothLook));

        /// <summary>«Same look for all garments of {0}»: the garment's look values copied to every other worn garment of the character (one entry «Tear look»).</summary>
        public static OpResult LookCopy(UiContext ctx, string node, ClothGarmentKey key) =>
            ctx.Ops.UndressLookCopy(node, key.Part, key.Renderer, UiContext.User(OpLabels.ClothLook));

        /// <summary>«Remove small holes»: every small hole of the garment (one entry «Mend tears»).</summary>
        public static OpResult ClearHoles(UiContext ctx, string node, ClothGarmentKey key) =>
            ctx.Ops.UndressHoles(node, key.Part, key.Renderer, null, null, true, UiContext.User(OpLabels.ClothMend));

        /// <summary>The Cut mode's click: a mesh hole of <paramref name="radius"/> when the garment is cloth and the radius reaches 1.5 of its mean edges, else a small
        /// drawn hole of that radius; one entry «Hole» either way. Value: the hole's DrapeRun, or an UndressHolesResult for a small hole.</summary>
        public static OpResult CutClick(UiContext ctx, string node, ClothGarmentKey key, Vector3 at, float radius) =>
            ctx.Ops.UndressCutClick(node, key, at, radius, UiContext.User(OpLabels.ClothHole));

        /// <summary>The «Mend» brush along a stroke (world points, the tool's size as the radius): the tears it touches with every tear that grew from them, and the small
        /// holes under it; one entry «Mend tears» (none when nothing is touched). Value: UndressMendResult.</summary>
        public static OpResult MendBrush(UiContext ctx, string node, ClothGarmentKey key, IReadOnlyList<Vector3> points, float radius) =>
            ctx.Ops.UndressMend(node, key.Part, key.Renderer, points, radius, UiContext.User(OpLabels.ClothMend));

        /// <summary>A «Weak spots» stroke (world points): raised, or with <paramref name="raise"/> false lowered, by the strength; one entry «Weak spots». Value: the
        /// vertices painted.</summary>
        public static OpResult WeakSpots(UiContext ctx, string node, ClothGarmentKey key, IReadOnlyList<Vector3> points, float radius, float strength, bool raise) =>
            ctx.Ops.UndressWeakSpots(node, key.Part, key.Renderer, points, radius, strength, raise, UiContext.User(OpLabels.ClothWeakSpots));
    }
}
