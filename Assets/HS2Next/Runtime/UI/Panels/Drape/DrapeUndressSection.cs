// The Drape panel's section «Undress, tear, grab» (Phase 7.3), right after the tools and open by default, for the panel's
// character (the primary one) and its chosen garment:
//   damage           (7.3a; first, where it is seen) «Damage» 0-100 % (the garment's value `damage`: one entry «Cloth», a drag merged)
//                    with the buttons «Light» 25 %, «Medium» 50 %, «Heavy» 85 %; on a garment that is not cloth yet a line says that «Make cloth» comes first and
//                    what a click uses now; then «Quick tear» (one click: tears, holes, small holes and from 70 % pieces torn away, one entry «Quick tear»;
//                    disabled at 0 %; it never changes «Fray the hems»), «Mend the last tear» (the whole last click) and «Mend all tears» (every tear, every small
//                    hole and «Fray the hems» off: no tear look left; enabled while the garment holds any of the three; the lead's rulings R1 / R2 of 2026-11-13)
//   the openings     the main one first (a band at the garment's trunk end), marked as the main one, then the other openings (sleeves, legs, a hem, a neck); each
//                    row names the opening and holds two buttons that move its ring 5 cm along the body, worded by the direction on the body: «Up 5 cm» /
//                    «Down 5 cm», for a sleeve «To the shoulder 5 cm» / «To the hand 5 cm» (one entry «Slide» each, run as the panel's action: 16 ms a
//                    frame); «No opening found» when the garment has none; a hint that sliding back is not an undo (ON10)
//   take off         «Take off» with its hint (the stages, the item on the floor, the slot off: one entry «Take off»); «Cancel» while a take-off, a slide or an
//                    automatic follow of the character runs (the shape back, no entry; a follow's grabs wait until their targets moved and stood still); «Put back on» on
//                    a garment its clothes state hides
//   loosen           «Loosen (cm)»: the garment's max distance; the release of a changed value lets the garment fall at once (its own entry «Drape»)
//   tears            «Tears when pulled», «Tears at ×», «Tear opening (mm)» (one entry «Cloth», merged while dragged); «Quick tear» (73f: 3 tears and 1 or 2
//                    holes at random places in one click, one entry «Quick tear»; on a garment that is not cloth yet «Make cloth» runs first with its own entries
//                    and the tear follows when its field and flaps are done; the status line says what was made); «Mend the last tear», «Mend all
//                    tears» («Mend tears»); «Loose pieces: n» with «Take off piece» per piece (the drape tool marks the listed pieces' points)
//   grabs            a list of the character's grabs, «garment → target» with «Release» («Release grab»); a target that is gone reads «(target gone)»; while
//                    the list is open the drape tool shows the grabs' handles
//   the status line  (at the section's top) what runs or just ended: «Taking off… n %», «Finishing the slide to where you let go», «Following …», «Held by …», a slide that stuck, a
//                    take-off that went through the body or made no item, a refusal's words; else whether the motion must stop for a grab to follow, a
//                    garment that is not worn now, an armed garment's tear limit. Written only when it differs.
// Everything edits through StudioOps (the panel works with the bridge off). The section reads only from the panel's reads (four times a second while the panel is
// shown); the openings are read again only when the garment, its topology or the body field changes. Element names: drape-undress, drape-damage (a value row),
// drape-damage-levels (drape-damage-light, -medium, -heavy), drape-damage-hint, drape-openings-list,
// drape-opening-<i> (-name, -main, -out (positive: out of the body along its path), -in), drape-openings-none, drape-slide-hint, drape-takeoff, drape-takeoff-hint, drape-takeoff-cancel,
// drape-putbackon, drape-loosen, drape-tearable, drape-tearlimit, drape-tearopen, drape-quick-tear, drape-mend-last, drape-mend-tears, drape-pieces, drape-piece-<i> (-name,
// -takeoff), drape-grabs (a fold), drape-grab-<i> (-name, -release), drape-undress-status.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;
using HS2Next.UI.Widgets;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace HS2Next.UI.Panels
{
    /// <summary>
    /// (7.3) What the Drape panel's section, the State tab's section «Cloth» and the drape tool share about undressing: the take-offs running (begun from either
    /// section), the grabs being released (out of the list and the overlay at once), the last note of a character's session, and the words of an opening, a
    /// target and a status line.
    /// </summary>
    public static class DrapeUndress
    {
        /// <summary>A note stays this long in the status line (seconds of real time).</summary>
        public const float NoteSeconds = 6f;
        /// <summary>The status lines' keys.</summary>
        public const string StatusStuck = "drape.status.stuck", StatusGrabbed = "drape.status.grabbed", StatusFollowing = "drape.status.following",
            StatusFollowPlays = "drape.status.followPlays", StatusForced = "drape.status.forced", StatusNoItem = "drape.status.noItem", StatusNotWorn = "drape.status.notWorn",
            StatusTakingOff = "drape.status.takingOff", StatusCatchUp = "drape.status.slideCatchUp", StatusFollowEndless = "drape.status.followEndless",
            StatusFlapsTorn = "drape.status.flapsTorn", StatusTearArmed = "drape.status.tearArmed", StatusCrossed = "drape.status.crossed", StatusAtEnd = "drape.status.atEnd",
            StatusNothingStroke = "drape.status.nothingTouched.stroke", StatusNothingLine = "drape.status.nothingTouched.line", StatusNothingHole = "drape.status.nothingTouched.hole",
            StatusQuickNothing = "drape.status.quickTearNothing";
        /// <summary>(7.3a) A «Quick tear» click at its amount, a garment whose weak spots are all 0, the «Mend» brush, the Cut mode's small hole.</summary>
        public const string StatusQuickLevel = "drape.status.quickTearLevel", StatusNoWeakSpots = "drape.status.noWeakSpots", StatusMended = "drape.status.mended",
            StatusSmallHole = "drape.status.smallHole";
        /// <summary>(7.3a, after R3's aa571e33) A «Quick tear» click whose record names no place on the garment for a hole with flaps
        /// (DrapeQuickTear.NoFlapPlace): a sentence added after the click's own line.</summary>
        public const string StatusNoFlapPlace = "drape.status.noFlapPlace";
        /// <summary>The kinds of a grab's target (DrapeGrabTarget.Kind).</summary>
        public const string TargetHandL = "handL", TargetHandR = "handR", TargetItem = "item", TargetPoint = "point", TargetMissing = "missing";
        /// <summary>Where a positive slide moves an opening's ring on the body (ClothOpeningRow's sense): toward the head, toward the feet, toward the hand.</summary>
        public const string SenseUp = ClothOpeningSenses.Up, SenseDown = ClothOpeningSenses.Down, SenseHand = ClothOpeningSenses.Hand;

        sealed class Running
        {
            public TakeOffRun Run;
        }

        sealed class NoteNow
        {
            public string Key, Text;
            public object[] Args;
            public float Until;
            /// <summary>A sentence's key added after the note (its own words, no arguments), or null.</summary>
            public string Then;
        }

        static readonly Dictionary<string, Running> takeOffs = new Dictionary<string, Running>(StringComparer.Ordinal);
        static readonly HashSet<string> releasing = new HashSet<string>(StringComparer.Ordinal);
        static readonly Dictionary<string, NoteNow> notes = new Dictionary<string, NoteNow>(StringComparer.Ordinal);
        // (7.3a) the amount the panel's «Quick tear» click used, by character, for its status line (a click passes no amount: the garment's own)
        static readonly Dictionary<string, float> quickAmounts = new Dictionary<string, float>(StringComparer.Ordinal);
        static float grabsShownUntil, piecesShownUntil;
        static string piecesNode;
        static ClothGarmentKey piecesKey;
        static int piecesCount;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            takeOffs.Clear();
            releasing.Clear();
            notes.Clear();
            quickAmounts.Clear();
            grabsShownUntil = 0f;
            piecesShownUntil = 0f;
            piecesNode = null;
            piecesKey = default;
            piecesCount = 0;
            LastTakeOff = null;
        }

        /// <summary>The panel's «Grabs» list is open on a shown panel (the drape tool then shows the grabs' handles); kept alive by the panel's reads.</summary>
        public static bool GrabsShown => Time.realtimeSinceStartup < grabsShownUntil;

        internal static void GrabsListShown() => grabsShownUntil = Time.realtimeSinceStartup + 2f * DrapePanel.RefreshSeconds;

        /// <summary>The panel lists loose pieces of a garment on a shown panel (the drape tool then outlines them); kept alive by the panel's reads.</summary>
        public static bool PiecesShown(out string node, out ClothGarmentKey key, out int count)
        {
            bool on = Time.realtimeSinceStartup < piecesShownUntil && piecesCount > 0;
            node = on ? piecesNode : null;
            key = on ? piecesKey : default;
            count = on ? piecesCount : 0;
            return on;
        }

        internal static void PiecesListed(string node, ClothGarmentKey key, int count)
        {
            piecesNode = node;
            piecesKey = key;
            piecesCount = count;
            piecesShownUntil = Time.realtimeSinceStartup + 2f * DrapePanel.RefreshSeconds;
        }

        // ------------------------------------------------------------ take-offs

        /// <summary>The numbers of the last take-off that ended (tests and the status line read them), or null.</summary>
        public static TakeOffResult LastTakeOff { get; private set; }

        /// <summary>A take-off of the character runs (begun by the panel or the State tab, not ended yet).</summary>
        public static bool TakingOff(string node) => node != null && takeOffs.TryGetValue(node, out var r) && !r.Run.Done;

        /// <summary>
        /// «Take off» of the part of <paramref name="key"/> (the panel's action, 16 ms a frame): the stages, the item named «{garment} (taken off)», the slot off; one
        /// entry «Take off». At its end the status line says when it went through the body or made no item. Null while one runs on the character already.
        /// </summary>
        public static OpResult TakeOff(UiContext ctx, string node, ClothGarmentKey key)
        {
            if (node == null || TakingOff(node)) return null;
            var r = DrapeCalls.TakeOff(ctx, node, key.Part, ctx.L10n.Format("drape.item.name", key.Renderer));
            if (!r.Ok)
            {
                ctx.ShowResult(r);
                Note(node, null, r.Message ?? r.Code);
                return r;
            }
            if (r.Value is TakeOffRun run)
            {
                takeOffs[node] = new Running { Run = run };
                run.WhenDone(x => Ended(ctx, node, x));
            }
            return r;
        }

        /// <summary>«Take off piece»: the loose piece falls into its own item and leaves the garment; one entry «Take off».</summary>
        public static OpResult TakeOffPiece(UiContext ctx, string node, ClothGarmentKey key, int piece)
        {
            if (node == null || TakingOff(node)) return null;
            var r = DrapeCalls.TakeOffPiece(ctx, node, key, piece, ctx.L10n.Format("drape.item.name", key.Renderer));
            if (!r.Ok)
            {
                ctx.ShowResult(r);
                Note(node, null, r.Message ?? r.Code);
                return r;
            }
            if (r.Value is TakeOffRun run)
            {
                takeOffs[node] = new Running { Run = run };
                run.WhenDone(x => Ended(ctx, node, x));
            }
            return r;
        }

        static void Ended(UiContext ctx, string node, TakeOffRun run)
        {
            if (takeOffs.TryGetValue(node, out var r) && r.Run == run) takeOffs.Remove(node);
            var res = run.Result;
            LastTakeOff = res;
            if (run.ErrorCode != null)
            {
                if (res != null && res.Cancelled) return;   // a cancel leaves nothing to say
                ctx.ShowResult(OpResult.Fail(run.ErrorCode, run.Error));
                Note(node, null, run.Error ?? run.ErrorCode);
                return;
            }
            if (res == null) return;
            if (res.StageD != null) ctx.ShowResult(res.StageD);
            var made = res.StageD?.Value as TakeOffMade;
            // what the user is told: through the body (forced), the parts the garment passed through, no item
            var say = new List<string>();
            if (res.Forced > 0) say.Add(ctx.L10n.Format(StatusForced, res.OpeningsForced.Count > 0 ? string.Join(", ", res.OpeningsForced) : string.Join(", ", res.Renderers)));
            var crossed = CrossedOf(res.Crossed);
            if (crossed.Count > 0) say.Add(ctx.L10n.Format(StatusCrossed, PartsText(ctx, crossed)));
            if (made != null && made.Item == null && made.Unavailable != null) say.Add(ctx.L10n.Format(StatusNoItem, made.Unavailable));
            if (say.Count > 0) Note(node, null, string.Join(" · ", say));
        }

        /// <summary>The body parts a slide's or a take-off's ring passed through (the cloth part's `Crossed`: the lead's ruling of 04:03, named finding ON9); empty when none.</summary>
        static List<string> CrossedOf(List<string> crossed) => crossed?.Where(s => !string.IsNullOrEmpty(s)).Distinct().ToList() ?? new List<string>();

        /// <summary>Body parts in words, joined.</summary>
        public static string PartsText(UiContext ctx, IEnumerable<string> parts) => string.Join(", ", parts.Select(p => PartText(ctx, p)));

        // ------------------------------------------------------------ grabs

        static string GrabId(string node, ClothGarmentKey key, string grab) => node + "\n" + key.Part + "\n" + key.Renderer + "\n" + grab;

        /// <summary>The grab is being released: it is out of the list and the overlay already.</summary>
        public static bool IsReleasing(string node, ClothGarmentKey key, string grab) => releasing.Contains(GrabId(node, key, grab));

        /// <summary>«Release» of a grab (the list's and the Grab mode's right press): out of the list and the overlay at once; the rest, one entry «Release grab».</summary>
        public static OpResult Release(UiContext ctx, string node, ClothGarmentKey key, string grab)
        {
            string id = GrabId(node, key, grab);
            var r = DrapeCalls.ReleaseGrabRow(ctx, node, key, grab);
            if (!r.Ok)
            {
                ctx.ShowResult(r);
                Note(node, null, r.Message ?? r.Code);
                return r;
            }
            if (r.Value is DrapeRun run && !run.Done)
            {
                releasing.Add(id);
                run.WhenDone(_ => releasing.Remove(id));
            }
            ctx.ShowResult(r);
            return r;
        }

        // ------------------------------------------------------------ notes

        /// <summary>A note of the character's status line for <see cref="NoteSeconds"/>: a localisation key with its arguments, or with a null key a text as it is
        /// (a refusal's own words).</summary>
        public static void Note(string node, string key, params object[] args)
        {
            if (node == null) return;
            var n = new NoteNow { Key = key, Args = args, Until = Time.realtimeSinceStartup + NoteSeconds };
            if (key == null) n.Text = args != null && args.Length > 0 ? args[0]?.ToString() : null;
            notes[node] = n;
        }

        /// <summary>A session's end, as the tool and the panel see it: a slide that stuck names where, one that passed through a part of the body names it, one that
        /// ended at the feet says so.</summary>
        public static void SessionEnded(UiContext ctx, string node, DrapeSessionResult r)
        {
            if (r == null || node == null || r.Cancelled) return;
            // (73f, 7.3a) «Quick tear»: at its amount, what it made (tears = rips from the openings + tears in the cloth; holes = mesh holes); or that the garment's
            // weak spots are all 0; or that no place on the garment could take a tear (no entry)
            if (r.Quick != null)
            {
                var q = r.Quick;
                bool noted = true;
                if (r.Committed) Note(node, StatusQuickLevel, Percent(QuickAmount(node, q)), q.Rips + q.Tears, q.Holes, q.SmallHoles, q.Pieces);
                else if (q.NoWeakSpots) Note(node, StatusNoWeakSpots, r.Key.Renderer ?? "?");
                else if (q.Rips + q.Tears + q.Holes + q.Pieces + q.SmallHoles == 0) Note(node, StatusQuickNothing, r.Key.Renderer ?? "?");
                else noted = false;
                // (after R3's aa571e33) the record names no place for a hole with flaps: the sentence is added after the click's line, which it replaces nothing of
                if (q.NoFlapPlace)
                {
                    if (noted && notes.TryGetValue(node, out var n)) n.Then = StatusNoFlapPlace;
                    else Note(node, StatusNoFlapPlace);
                }
                return;
            }
            // a stroke, a line or a hole that touched nothing made nothing (no operation, no entry): the status line says so (C's warning in the app's words)
            if ((r.Mode == DrapeModes.Tear || r.Mode == DrapeModes.Cut || r.Mode == DrapeModes.Hole) && !r.Committed && r.Splits == 0 && r.Added == 0 && r.Clipped == 0 && r.Removed == 0)
            {
                Note(node, r.Mode == DrapeModes.Tear ? StatusNothingStroke : r.Mode == DrapeModes.Cut ? StatusNothingLine : StatusNothingHole, r.Key.Renderer ?? "?");
                return;
            }
            if (r.Mode != DrapeModes.Slide) return;
            var say = new List<string>();
            if (r.Stuck) say.Add(ctx.L10n.Format(StatusStuck, PartText(ctx, r.StuckAt)));
            var crossed = CrossedOf(r.Crossed);
            if (crossed.Count > 0) say.Add(ctx.L10n.Format(StatusCrossed, PartsText(ctx, crossed)));
            if (r.AtEnd) say.Add(ctx.L10n.Get(StatusAtEnd));
            if (say.Count > 0) Note(node, null, string.Join(" · ", say));
        }

        /// <summary>(7.3a) The amount a panel's «Quick tear» click on the character uses (0-1), for its status line.</summary>
        internal static void QuickClicked(string node, float amount)
        {
            if (node != null) quickAmounts[node] = amount;
        }

        // the click's amount: as the session reports it, else the panel's click's, else the default
        static float QuickAmount(string node, DrapeQuickTear q)
        {
            if (!float.IsNaN(q.Amount)) return q.Amount;
            return node != null && quickAmounts.TryGetValue(node, out float a) ? a : ClothValues.DefaultDamage;
        }

        /// <summary>(7.3a) An amount (0-1) as a whole per cent.</summary>
        public static string Percent(float amount) => Mathf.RoundToInt(Mathf.Clamp01(amount) * 100f).ToString(CultureInfo.InvariantCulture);

        /// <summary>A body part's name (the ragdoll's parts, 6.7's words); the name itself when it has none.</summary>
        public static string PartText(UiContext ctx, string part)
        {
            if (string.IsNullOrEmpty(part)) return "?";
            string k = "ragdoll.part." + part;
            string s = ctx.L10n.Get(k);
            return s == k ? part : s;
        }

        /// <summary>
        /// The status line of a character now, or null: a running take-off («Taking off… n %»), a slide finishing to where the pointer let go, a follow (and one
        /// whose target does not stand still), a note of the last <see cref="NoteSeconds"/>.
        /// </summary>
        public static string Line(UiContext ctx, string node)
        {
            if (node == null) return null;
            var cp = DrapeCalls.Part(ctx);
            var s = cp?.SessionOf(node);
            if ((s != null && s.Mode == DrapeModes.TakeOff) || TakingOff(node))
                return ctx.L10n.Format(StatusTakingOff, Mathf.FloorToInt(Mathf.Clamp01(s != null && s.Mode == DrapeModes.TakeOff ? s.Progress : 0f) * 100f));
            if (s != null && s.Mode == DrapeModes.Slide && s.CatchingUp) return ctx.L10n.Get(StatusCatchUp);
            if (s != null && s.Mode == DrapeModes.Follow)
                return s.Endless ? ctx.L10n.Format(StatusFollowEndless, TargetText(ctx, s.Following)) : ctx.L10n.Get(StatusFollowing);
            if (notes.TryGetValue(node, out var n))
            {
                if (Time.realtimeSinceStartup >= n.Until)
                {
                    notes.Remove(node);
                    return null;
                }
                string said = n.Key == null ? n.Text : n.Args != null && n.Args.Length > 0 ? ctx.L10n.Format(n.Key, n.Args) : ctx.L10n.Get(n.Key);
                return n.Then == null ? said : string.IsNullOrEmpty(said) ? ctx.L10n.Get(n.Then) : said + " · " + ctx.L10n.Get(n.Then);
            }
            return null;
        }

        // ------------------------------------------------------------ words

        /// <summary>A node's name as the scene shows it (its label), else its id.</summary>
        public static string NodeName(UiContext ctx, string id)
        {
            var n = id == null ? null : ctx.Model.Find(id);
            return n == null ? id ?? "?" : string.IsNullOrEmpty(n.Label) ? n.Id : n.Label;
        }

        /// <summary>What holds a grab in words: «BR-Chan's right hand», «BR-Chan: cf_J_Spine03», «Box (item)», «a point in space», «(target gone)».</summary>
        public static string TargetText(UiContext ctx, DrapeGrabTarget t)
        {
            if (t == null) return ctx.L10n.Get("drape.grab.missing");
            switch (t.Kind)
            {
                case TargetHandL: return ctx.L10n.Format("drape.target.handL", NodeName(ctx, t.NodeId));
                case TargetHandR: return ctx.L10n.Format("drape.target.handR", NodeName(ctx, t.NodeId));
                case TargetItem: return ctx.L10n.Format("drape.target.item", NodeName(ctx, t.NodeId));
                case TargetPoint: return ctx.L10n.Get("drape.target.point");
                case TargetMissing: return ctx.L10n.Get("drape.grab.missing");
                default: return ctx.L10n.Format("drape.target.bone", NodeName(ctx, t.NodeId), t.Bone ?? "?");
            }
        }

        /// <summary>An opening's name: «Waist», «Hem», «Neck», «Left sleeve», …; «Opening n» for a name without words.</summary>
        public static string OpeningText(UiContext ctx, ClothOpeningRow r)
        {
            string k = "drape.opening." + r.Name;
            string s = r.Name == null ? k : ctx.L10n.Get(k);
            return s == k ? ctx.L10n.Format("drape.opening.other", (r.Index + 1).ToString(CultureInfo.InvariantCulture)) : s;
        }

        /// <summary>
        /// Where a positive slide moves the opening's ring on the body: the row's own sense (the path's: up, down, hand); a row without one (none today) by its
        /// geometry: <see cref="SenseHand"/> for a sleeve, else <see cref="SenseUp"/> when the path at the ring leads toward the head's top, <see cref="SenseDown"/> otherwise.
        /// </summary>
        public static string SenseOf(UiContext ctx, string node, ClothOpeningRow r)
        {
            if (r.Sense == ClothOpeningSenses.Up || r.Sense == ClothOpeningSenses.Down || r.Sense == ClothOpeningSenses.Hand) return r.Sense;
            if (r.Name == ClothOpeningNames.SleeveL || r.Name == ClothOpeningNames.SleeveR) return SenseHand;
            var bones = ctx.Runtime?.FindChara(node)?.Context?.BodyBones;
            Vector3 top = r.Centre + Vector3.up * 10f;
            if (bones != null && bones.TryGetValue("cf_J_Head", out var head) && head)
                top = bones.TryGetValue("cf_J_Neck", out var neck) && neck ? head.position + (head.position - neck.position) * 2f : head.position + Vector3.up;
            return Vector3.Dot(r.Axis, top - r.Centre) > 0f ? SenseUp : SenseDown;
        }
    }

    /// <summary>(7.3) The Drape panel's section «Undress, tear, grab». Element name: drape-undress.</summary>
    public sealed class DrapeUndressSection : VisualElement
    {
        // the «Grabs» fold stays open or closed across rebuilds of the panel
        static bool grabsOpen = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => grabsOpen = true;

        readonly UiContext ctx;
        readonly DrapePanel panel;
        /// <summary>(7.3a) The «Damage» level buttons: their keys and element names, in the order of DrapeCalls.DamageLevels.</summary>
        public static readonly string[] LevelKeys = { "drape.damage.light", "drape.damage.medium", "drape.damage.heavy" };
        public static readonly string[] LevelNames = { "drape-damage-light", "drape-damage-medium", "drape-damage-heavy" };

        readonly VisualElement openingsList, piecesList, grabsList, takeOffBar, tearBar, levelsBar;
        readonly Label openingsNone, pieces, status, takeOffHint, slideHint, damageHint;
        readonly Button takeOff, cancel, putBackOn, quickTear, mendLast, mendTears;
        readonly Button[] levels = new Button[3];
        readonly DrapeNumberRow damage;
        string damageHintShown;
        readonly Foldout grabsFold;
        readonly List<DrapeRow> rows = new List<DrapeRow>();
        string openingsListed, piecesListed, grabsListed, statusShown;
        // (73f) the chosen garment's state at the last read; a «Quick tear» of a garment that was not cloth: «Make cloth» runs, the tear waits for its field and flaps
        string garmentState;
        DrapeMakeResult quickMake;
        string quickNode;
        ClothGarmentKey quickKey;
        readonly List<ClothOpeningRow> openings = new List<ClothOpeningRow>();

        /// <summary>The openings listed, in the panel's order (the main one first; tests).</summary>
        public IReadOnlyList<ClothOpeningRow> Openings => openings;
        /// <summary>The grabs listed (tests).</summary>
        public IReadOnlyList<DrapeGrabRow> Grabs => grabRows;
        readonly List<DrapeGrabRow> grabRows = new List<DrapeGrabRow>();
        /// <summary>The value rows of the section (the panel shows and enables them with its own).</summary>
        public IReadOnlyList<DrapeRow> Rows => rows;
        /// <summary>Changes of the status line's text (tests: none while nothing changes).</summary>
        public int StatusChanges { get; private set; }
        /// <summary>The status line's text now ("" when hidden).</summary>
        public string StatusText => statusShown ?? "";
        /// <summary>The openings read so far (tests: they are read only when the garment, its topology or the field changes).</summary>
        public int OpeningReads { get; private set; }
        /// <summary>(7.3a) The «Damage» row, and the line shown under it for a garment that is not cloth ("" when hidden).</summary>
        public DrapeNumberRow Damage => damage;
        public string DamageHintText => damageHintShown ?? "";

        public DrapeUndressSection(UiContext ctx, DrapePanel panel)
        {
            this.ctx = ctx;
            this.panel = panel;
            name = "drape-undress-body";

            // the status line first, where it is seen
            status = new Label { name = "drape-undress-status" };
            status.AddToClassList("hs-drape__status");
            status.style.display = DisplayStyle.None;
            Add(status);

            // (7.3a) «Damage» and «Quick tear» first, where they are seen: the amount (a value of the garment), its three levels, a line for a garment that is not cloth
            damage = new DrapeNumberRow(ctx, panel, ClothValues.Damage, "drape.damage", v => v.Damage, 100, null, "0") { name = "drape-damage" };
            Row(damage);
            levelsBar = Bar("drape-damage-levels");
            for (int i = 0; i < LevelKeys.Length; i++)
            {
                float level = DrapeCalls.DamageLevels[i];
                string pct = DrapeUndress.Percent(level);
                var b = new Button(() => SetDamage(level)) { name = LevelNames[i] };
                Loc.Bind(b, LevelKeys[i], (e, s) => ((Button)e).text = s + " " + pct + " %");
                levelsBar.Add(b);
                levels[i] = b;
            }
            Add(levelsBar);
            damageHint = new Label { name = "drape-damage-hint" };
            damageHint.AddToClassList("hs-drape__status");
            damageHint.style.display = DisplayStyle.None;
            Add(damageHint);
            tearBar = Bar("drape-tear-bar");
            quickTear = Btn(tearBar, "drape-quick-tear", "drape.quickTear", QuickTearNow);
            mendLast = Btn(tearBar, "drape-mend-last", "drape.mendLast", () => OnGarment(k => DrapeCalls.Mend(ctx, panel.Node, k, true)));
            mendTears = Btn(tearBar, "drape-mend-tears", "drape.mendTears", () => OnGarment(k => DrapeCalls.Mend(ctx, panel.Node, k, false)));
            Add(tearBar);

            // the openings
            openingsList = new VisualElement { name = "drape-openings-list" };
            Add(openingsList);
            openingsNone = InspectorUi.Note("drape.noOpening");
            openingsNone.name = "drape-openings-none";
            Add(openingsNone);
            // a slide and its way back are not an undo (named finding ON10): say how the exact shape comes back
            slideHint = Loc.Label("drape.slide.hint");
            slideHint.name = "drape-slide-hint";
            slideHint.AddToClassList("hs-drape__status");
            Add(slideHint);

            // take off, put back on
            takeOffBar = Bar("drape-takeoff-bar");
            takeOff = Btn(takeOffBar, "drape-takeoff", "drape.takeoff", TakeOffNow);
            cancel = Btn(takeOffBar, "drape-takeoff-cancel", "drape.field.cancel", () => Apply(panel.Node == null ? null : DrapeCalls.Cancel(ctx, panel.Node, DrapeCalls.CancelSession)));
            putBackOn = Btn(takeOffBar, "drape-putbackon", "drape.putBackOn", PutBackOnNow);
            Add(takeOffBar);
            takeOffHint = Loc.Label("drape.takeoff.hint");
            takeOffHint.name = "drape-takeoff-hint";
            takeOffHint.AddToClassList("hs-drape__status");
            Add(takeOffHint);
            cancel.style.display = DisplayStyle.None;
            putBackOn.style.display = DisplayStyle.None;

            // loosen: the release of a changed value lets the garment fall
            var loosen = new DrapeNumberRow(ctx, panel, ClothValues.MaxDistance, "drape.loosen", v => v.MaxDistance, 10, 50, "0.#", null, LetFall) { name = "drape-loosen" };
            Row(loosen);

            // tears
            Row(new DrapeSwitchRow(ctx, panel, ClothValues.Tearable, "drape.tearable", v => v.Tearable) { name = "drape-tearable" });
            Row(new DrapeNumberRow(ctx, panel, ClothValues.TearLimit, "drape.tearLimit", v => v.TearLimit, 1, 20, "0.##") { name = "drape-tearlimit" });
            Row(new DrapeNumberRow(ctx, panel, ClothValues.TearOpen, "drape.tearOpen", v => v.TearOpen, 100, null, "0.#") { name = "drape-tearopen" });
            pieces = new Label { name = "drape-pieces" };
            pieces.AddToClassList("hs-drape__status");
            Add(pieces);
            piecesList = new VisualElement { name = "drape-pieces-list" };
            Add(piecesList);

            // grabs
            grabsFold = InspectorUi.Section("drape.grabs", grabsOpen, "drape-grabs");
            grabsFold.RegisterValueChangedCallback(e => { if (e.target == grabsFold) grabsOpen = e.newValue; });
            grabsList = new VisualElement { name = "drape-grabs-list" };
            grabsFold.Add(grabsList);
            Add(grabsFold);
        }

        // ------------------------------------------------------------ pieces

        static VisualElement Bar(string id)
        {
            var b = new VisualElement { name = id };
            b.AddToClassList("hs-drape__bar");
            return b;
        }

        static Button Btn(VisualElement parent, string id, string key, Action click)
        {
            var b = Loc.Button(key, click);
            b.name = id;
            parent.Add(b);
            return b;
        }

        void Row(DrapeRow r)
        {
            Add(r);
            rows.Add(r);
        }

        void Apply(OpResult r)
        {
            if (r == null) return;
            ctx.ShowResult(r);
            if (!r.Ok && panel.Node != null) DrapeUndress.Note(panel.Node, null, r.Message ?? r.Code);
            panel.MarkDirty();
        }

        void OnGarment(Func<ClothGarmentKey, OpResult> op)
        {
            if (panel.Node == null || !panel.Garment.HasValue) return;
            Apply(op(panel.Garment.Value));
        }

        static void SetShown(VisualElement e, bool on)
        {
            var d = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d) e.style.display = d;
        }

        static void SetText(TextElement e, string t)
        {
            if (e.text != t) e.text = t;
        }

        // ------------------------------------------------------------ operations

        void TakeOffNow()
        {
            if (panel.Node == null || !panel.Garment.HasValue) return;
            DrapeUndress.TakeOff(ctx, panel.Node, panel.Garment.Value);
            panel.MarkDirty();
        }

        void PutBackOnNow()
        {
            if (panel.Node == null || !panel.Garment.HasValue) return;
            Apply(DrapeCalls.PutBackOn(ctx, panel.Node, panel.Garment.Value.Part));
        }

        void LetFall()
        {
            if (panel.Node == null || !panel.Garment.HasValue) return;
            Apply(DrapeCalls.LetFall(ctx, panel.Node, panel.Garment.Value));
        }

        // (7.3a) a level button: the garment's «Damage» (one entry «Cloth»)
        void SetDamage(float level)
        {
            if (panel.Node == null || !panel.Garment.HasValue) return;
            Apply(DrapeCalls.SetValue(ctx, panel.Node, panel.Garment.Value, ClothValues.Damage, new JValue(level)));
        }

        void Slide(int opening, float by)
        {
            if (panel.Node == null || !panel.Garment.HasValue) return;
            Apply(DrapeCalls.Slide(ctx, panel.Node, panel.Garment.Value, opening, by));
        }

        /// <summary>(73f) «Quick tear» of the chosen garment: at once on a cloth garment; on one that is not cloth yet «Make cloth» first (the panel's options, its own
        /// entries), the tear at the next frame after its field and its inner flaps are done (the instance is rebuilt by then).</summary>
        void QuickTearNow()
        {
            string node = panel.Node;
            var key = panel.Garment;
            if (node == null || !key.HasValue || quickMake != null) return;
            // (7.3a) the click uses the garment's «Damage»; a garment that is not cloth yet has the default (its entry is made by «Make cloth»)
            DrapeUndress.QuickClicked(node, garmentState != DrapeCalls.StateNotCloth ? panel.GarmentValues?.Damage ?? ClothValues.DefaultDamage : ClothValues.DefaultDamage);
            if (garmentState != DrapeCalls.StateNotCloth)
            {
                QuickTear(node, key.Value);
                return;
            }
            var r = DrapeCalls.MakeCloth(ctx, node, key.Value, DrapePanel.RemoveFlaps, DrapePanel.AvoidOthers);
            Apply(r);
            if (!r.Ok || !(r.Value is DrapeMakeResult made)) return;
            quickMake = made;
            quickNode = node;
            quickKey = key.Value;
            int left = 1;
            void One() { if (--left == 0) schedule.Execute(QuickAfterMake); }
            if (made.Field != null) { left++; made.Field.WhenDone(_ => One()); }
            foreach (var f in made.Flaps)
            {
                left++;
                f.WhenDone(x => { if (x.Result != null) Apply(x.Result); One(); });   // the inner flaps go when the field is ready: their own entry
            }
            One();
            panel.MarkDirty();
        }

        void QuickAfterMake()
        {
            string node = quickNode;
            var key = quickKey;
            quickMake = null;
            quickNode = null;
            if (node != null && ctx.Model.Find(node) != null) QuickTear(node, key);
            panel.MarkDirty();
        }

        // the tear on a cloth garment; a refusal, or a failure at its end (not a cancel), says so in the status line
        void QuickTear(string node, ClothGarmentKey key)
        {
            var r = DrapeCalls.QuickTear(ctx, node, key);
            ctx.ShowResult(r);
            if (!r.Ok) DrapeUndress.Note(node, null, r.Message ?? r.Code);
            else if (r.Value is DrapeRun run)
                run.WhenDone(x =>
                {
                    if (x.ErrorCode != null && !(x.Error ?? "").StartsWith("cancelled", StringComparison.Ordinal)) DrapeUndress.Note(node, null, x.Error ?? x.ErrorCode);
                    panel.MarkDirty();
                });
            panel.MarkDirty();
        }

        // ------------------------------------------------------------ reading

        /// <summary>The panel's read of the blocks (a change, a new character or garment): the openings when their garment, topology or field changed.</summary>
        public void ReadValues(DrapeGarmentRow row) => ReadOpenings(row);

        /// <summary>The panel's read four times a second while it is shown: the take-off's buttons, the mending, the pieces, the grabs, the status line.</summary>
        public void ReadState(DrapeGarmentRow row)
        {
            string node = panel.Node;
            var key = panel.Garment;
            var cp = DrapeCalls.Part(ctx);
            bool cloth = row != null && row.State == DrapeCalls.StateCloth;
            bool hidden = row != null && row.State == DrapeCalls.StateHidden;
            bool notCloth = row != null && row.State == DrapeCalls.StateNotCloth;
            garmentState = row?.State;
            bool running = DrapeUndress.TakingOff(node);
            var s = node != null ? cp?.SessionOf(node) : null;
            // «Cancel» while a take-off, a slide or an automatic follow of the character runs (the shape back, no entry; a follow's grabs wait until their targets
            // moved again and stood still)
            bool cancellable = running || (s != null && (s.Mode == DrapeModes.TakeOff || s.Mode == DrapeModes.Slide || (s.Mode == DrapeModes.Follow && s.Automatic)));
            ReadOpenings(row);
            takeOff.SetEnabled(cloth && !running);
            SetShown(cancel, cancellable);
            SetShown(putBackOn, hidden && !running);
            var inst = cloth && key.HasValue ? cp?.Instance(node, key.Value) : null;
            int ops = inst?.TearOperations ?? 0;
            // (7.3a) the amount: the garment's «Damage» (its cloth entry), else the default a click on a garment that is not cloth uses; at 0 % «Quick tear» is off
            var values = panel.GarmentValues;
            float amount = values != null ? values.Damage : ClothValues.DefaultDamage;
            foreach (var b in levels) b.SetEnabled(cloth && values != null && !running);
            string dh = notCloth ? ctx.L10n.Format("drape.damage.notCloth", DrapeUndress.Percent(ClothValues.DefaultDamage)) : "";
            if (dh != damageHintShown)
            {
                damageHintShown = dh;
                SetText(damageHint, dh);
                SetShown(damageHint, dh.Length > 0);
            }
            quickTear.SetEnabled(node != null && key.HasValue && (cloth || notCloth) && !running && quickMake == null && amount > 0f);
            mendLast.SetEnabled(ops > 0);
            // (R2) «Mend all tears» also takes the small holes and «Fray the hems» away: enabled while the cloth garment holds any of the three (a drape dropped by
            // «Reset garment» in an older build may have left holes or frayed hems)
            mendTears.SetEnabled(inst != null && (ops > 0 || ClothLooks.HasTearLook(ClothLooks.Find(ctx.Ops.ClothBlock(node), key.Value))));
            ReadPieces(node, key, cloth);
            ReadGrabs(node);
            if (grabsFold.value) DrapeUndress.GrabsListShown();
            ReadStatus(node, cloth, hidden);
        }

        // the openings of the chosen garment: the main ones first, then the others in index order; read again only when something they depend on changed
        void ReadOpenings(DrapeGarmentRow row)
        {
            string node = panel.Node;
            var key = panel.Garment;
            var cp = DrapeCalls.Part(ctx);
            bool cloth = row != null && row.State == DrapeCalls.StateCloth && key.HasValue;
            var inst = cloth ? cp?.Instance(node, key.Value) : null;
            var field = cloth ? cp?.CharaState(node)?.Field : null;
            string sig = !cloth || inst == null ? "-" : node + "|" + key.Value.Part + "|" + key.Value.Renderer + "|" + inst.Particles + "|" + inst.Vertices + "|" + inst.TearOperations + "|"
                + (field == null ? 0 : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(field));
            if (sig == openingsListed) return;
            openingsListed = sig;
            openings.Clear();
            openingsList.Clear();
            if (sig != "-")
            {
                OpeningReads++;
                var all = DrapeCalls.Openings(ctx, node, key.Value);
                openings.AddRange(all.Where(o => o.Main));
                openings.AddRange(all.Where(o => !o.Main));
            }
            SetShown(openingsNone, sig != "-" && openings.Count == 0);
            SetShown(openingsList, openings.Count > 0);
            SetShown(slideHint, openings.Count > 0);
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < openings.Count; i++) openingsList.Add(OpeningRow(i, openings[i], seen));
        }

        VisualElement OpeningRow(int i, ClothOpeningRow o, Dictionary<string, int> seen)
        {
            string id = "drape-opening-" + i;
            var line = new VisualElement { name = id };
            line.AddToClassList("hs-drape__line");
            string text = DrapeUndress.OpeningText(ctx, o);
            seen[text] = seen.TryGetValue(text, out int n) ? n + 1 : 1;
            if (seen[text] > 1) text += " " + seen[text].ToString(CultureInfo.InvariantCulture);
            var t = new Label(text) { name = id + "-name" };
            t.AddToClassList("hs-drape__text");
            line.Add(t);
            if (o.Main)
            {
                var m = Loc.Label("drape.opening.main");
                m.name = id + "-main";
                m.AddToClassList("hs-drape__note");
                line.Add(m);
            }
            string sense = DrapeUndress.SenseOf(ctx, panel.Node, o);
            int index = o.Index;
            // the buttons in the body's order (up before down, the shoulder before the hand), each moving the ring by the sign its direction takes
            string firstKey = sense == DrapeUndress.SenseHand ? "drape.slide.shoulder" : "drape.slide.up";
            string secondKey = sense == DrapeUndress.SenseHand ? "drape.slide.hand" : "drape.slide.down";
            bool firstIsOut = sense == DrapeUndress.SenseUp;   // «Up» moves out of the body on a path toward the head; «To the shoulder» never does
            Btn(line, id + (firstIsOut ? "-out" : "-in"), firstKey, () => Slide(index, firstIsOut ? DrapeCalls.SlideStep : -DrapeCalls.SlideStep));
            Btn(line, id + (firstIsOut ? "-in" : "-out"), secondKey, () => Slide(index, firstIsOut ? -DrapeCalls.SlideStep : DrapeCalls.SlideStep));
            return line;
        }

        // the loose pieces of the chosen garment, each with «Take off piece»
        void ReadPieces(string node, ClothGarmentKey? key, bool cloth)
        {
            var list = cloth && key.HasValue ? DrapeCalls.Pieces(ctx, node, key.Value) : new List<DrapePiece>();
            var sb = new StringBuilder();
            foreach (var p in list) sb.Append(p.Index).Append('/').Append(p.Particles).Append(';');
            string sig = (key.HasValue ? key.Value.Renderer : "-") + "|" + sb;
            SetText(pieces, ctx.L10n.Format("drape.pieces", list.Count.ToString(CultureInfo.InvariantCulture)));
            SetShown(pieces, cloth);
            if (cloth && key.HasValue && list.Count > 0) DrapeUndress.PiecesListed(node, key.Value, list.Count);   // the tool outlines them
            if (sig == piecesListed) return;
            piecesListed = sig;
            piecesList.Clear();
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                int index = p.Index;
                var line = new VisualElement { name = "drape-piece-" + i };
                line.AddToClassList("hs-drape__line");
                var t = new Label(ctx.L10n.Format("drape.piece", (index + 1).ToString(CultureInfo.InvariantCulture)))
                    { name = "drape-piece-" + i + "-name" };
                t.AddToClassList("hs-drape__text");
                line.Add(t);
                Btn(line, "drape-piece-" + i + "-takeoff", "drape.piece.takeoff", () =>
                {
                    if (panel.Node == null || !panel.Garment.HasValue) return;
                    DrapeUndress.TakeOffPiece(ctx, panel.Node, panel.Garment.Value, index);
                    panel.MarkDirty();
                });
                piecesList.Add(line);
            }
        }

        // the character's grabs, «garment → target» with «Release»; one being released is out of the list at once
        void ReadGrabs(string node)
        {
            grabRows.Clear();
            if (node != null && grabsFold.value)
                foreach (var g in DrapeCalls.Grabs(ctx, node))
                    if (!DrapeUndress.IsReleasing(g.NodeId, g.Key, g.Grab)) grabRows.Add(g);
            var sb = new StringBuilder();
            foreach (var g in grabRows) sb.Append(g.Part).Append('/').Append(g.Renderer).Append('/').Append(g.Grab).Append('/').Append(DrapeUndress.TargetText(ctx, g.Target)).Append(';');
            string sig = (node ?? "-") + "|" + grabsFold.value + "|" + sb;
            if (sig == grabsListed) return;
            grabsListed = sig;
            grabsList.Clear();
            for (int i = 0; i < grabRows.Count; i++)
            {
                var g = grabRows[i];
                var line = new VisualElement { name = "drape-grab-" + i };
                line.AddToClassList("hs-drape__line");
                var t = new Label(g.Renderer + " → " + DrapeUndress.TargetText(ctx, g.Target)) { name = "drape-grab-" + i + "-name" };
                t.AddToClassList("hs-drape__text");
                line.Add(t);
                string nodeId = g.NodeId, grab = g.Grab;
                var key = g.Key;
                Btn(line, "drape-grab-" + i + "-release", "drape.grab.release", () =>
                {
                    DrapeUndress.Release(ctx, nodeId, key, grab);
                    grabsListed = null;
                    panel.MarkDirty();
                });
                grabsList.Add(line);
            }
        }

        /// <summary>The grabs list is read again at the panel's next read (a release from elsewhere).</summary>
        public void GrabsChanged() => grabsListed = null;

        // what runs or just ended; else a standing condition of the character or the garment; written only when it differs
        void ReadStatus(string node, bool cloth, bool hidden)
        {
            string t = DrapeUndress.Line(ctx, node);
            var cp = DrapeCalls.Part(ctx);
            if (t == null && node != null && cp != null && cp.Plays(node) && grabRows.Count > 0)
            {
                // the pause key as 7.2's line names it; no key, no parentheses
                string keys = ctx.Keys?.ChordText(ActionIds.TimePause) ?? "";
                t = ctx.L10n.Format(DrapeUndress.StatusFollowPlays, keys);
                if (keys.Length == 0) t = t.Replace(" ()", "").Replace("（）", "").Replace("()", "");
            }
            if (t == null && hidden) t = ctx.L10n.Get(DrapeUndress.StatusNotWorn);
            if (t == null && cloth && panel.Garment.HasValue)
            {
                var v = panel.GarmentValues;
                if (v != null && v.Tearable) t = ctx.L10n.Format(DrapeUndress.StatusTearArmed, NumberText.Of(v.TearLimit, "0.##"));
            }
            t ??= "";
            if (t == statusShown) return;
            statusShown = t;
            StatusChanges++;
            SetText(status, t);
            SetShown(status, t.Length > 0);
        }
    }
}
