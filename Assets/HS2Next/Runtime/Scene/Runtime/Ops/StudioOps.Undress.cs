// StudioOps, undressing, tearing and grabbing (Phase 7.3): what the undress commands, the drape tool's new modes and the Drape panel's section «Undress, tear,
// grab» do to a character's cloth, so all of them work with the bridge off. The split with the cloth part is 7.2's: a slide, a tear, a cut, a hole, a follow, a
// grab moved and a grab released are sessions of the part that keep the inputs of the frame they are asked in, solve over frames and end in one entry the part
// makes with the options given here («Slide», «Tear», «Cut», «Hole», «Grab follows», «Grab», «Release grab», 73f's «Quick tear»); a cancel ends them without an entry. A take-off
// runs its stages A to C in the part (slide off, lift off, fall) and hands its stage D to this file: one transaction «Take off» holds the bake of the fallen
// garment into an item (6.8's bake, a graphics device needed), the part's clothing state set off with HS2's couplings (6.3's) and, for a loose piece, the
// garment's drape with the piece removed; undo takes them back in one step. Mending the tears is a block edit («Mend tears»); «Put back on» is 6.3's state on
// («Clothes»). The openings, the tears and the grabs are read without an entry.
// A request is checked first; a refusal stores nothing and answers:
//   not_found    a node, a part the character does not wear as cloth, a renderer, an opening (cloth.noOpening), a piece, a grab
//   wrong_kind   a node that is no character
//   bad_args     a part key, a kind or an opening name that is not one; a renderer to name; a live garment; a front opening; a limit (cloth.limit);
//                a garment whose clothes state is off (take-off); by and to together or neither
//   unavailable  a character or a cloth instance that is not built; a run that was cancelled ("cancelled: ..."); a tear log that does not replay
//                (cloth.tearMismatch)
//   busy         a drape session (a follow included: "follows"), a settle or a re-settle of the character running (cloth.busyTool); the character plays
//                (cloth.followPlays: the part decides when it begins)
// Options: Record None applies without an entry; an open transaction takes the edit as a step; a session's options go to its commit. Never hold a block across
// an edit, an undo or a rebuild: read it again.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>What a take-off's stage D made (cloth.takeoff's item, unavailable and states).</summary>
    public sealed class TakeOffMade
    {
        /// <summary>The item node the fallen garment was baked into; null with no item (item false, no graphics device, a bake that failed).</summary>
        public string Item;
        /// <summary>Why no item was made when one was wanted (no graphics device, 6.8's reason); null otherwise.</summary>
        public string Unavailable;
        /// <summary>The item's name.</summary>
        public string Name;
        /// <summary>Every clothes kind the state change set (the coupling's included), by kind name, with its new state.</summary>
        public readonly List<KeyValuePair<string, int>> States = new List<KeyValuePair<string, int>>();
        /// <summary>An accessory part's accessory id, hidden by the take-off (shown false); null for a clothes part or a piece.</summary>
        public string Accessory;
    }

    /// <summary>One garment as cloth.tears reads it.</summary>
    public sealed class UndressTearRow
    {
        /// <summary>The character node, the part and the renderer.</summary>
        public string Key, Part, Renderer;
        /// <summary>The tear log's operations and the render vertices they added (the drape blob's).</summary>
        public int Operations, Added;
        /// <summary>The loose pieces now (the instance's; empty when not built).</summary>
        public readonly List<DrapePiece> Pieces = new List<DrapePiece>();
        public bool Tearable;
        public float TearLimit;
    }

    /// <summary>(7.3a) One garment's tear look as cloth.look and the Drape panel's «Tear look» section read it.</summary>
    public sealed class UndressLookRow
    {
        /// <summary>The character node, the part and the renderer; the garment's key.</summary>
        public string Key, Part, Renderer;
        public ClothGarmentKey Garment;
        /// <summary>A cloth instance of the garment is built now.</summary>
        public bool Cloth;
        /// <summary>The garment's mesh can be read (else no small holes and no frayed hems).</summary>
        public bool Readable;
        /// <summary>The look values as they act (absent ones at their defaults, the seed the renderer's own unless set).</summary>
        public ClothLookValues Values;
        /// <summary>The small holes the garment holds (copies, as saved: rest space).</summary>
        public readonly List<ClothSmallHole> Holes = new List<ClothSmallHole>();
        /// <summary>The garment's tear log holds an operation (a mesh tear, cut, hole or removed piece); its operations and its user operations (groups).</summary>
        public bool Torn;
        public int Operations, Groups;
        /// <summary>on (the frayed look is drawn), off (no tear, hole or frayed hem; the look switched off; hidden), or the weak point's finding:
        /// cloth.look.shader, cloth.look.substitute, cloth.look.unreadable.</summary>
        public string Mark = UndressMarkOff;
        /// <summary>A material of the garment draws no back faces (the inside does not show through a tear).</summary>
        public bool BackCulled;
        /// <summary>The reach its edge distances were computed for (units); 0 when none.</summary>
        public float Reach;

        /// <summary>The mark's words besides the weak points' finding codes.</summary>
        public const string UndressMarkOn = "on", UndressMarkOff = "off";
    }

    /// <summary>(7.3a) A small hole asked by cloth.holes or the tool's small «Cut» click: a world point on the garment, its radius and its seed.</summary>
    public sealed class UndressHoleAdd
    {
        /// <summary>World; moved onto the garment's surface within 0.1 units.</summary>
        public Vector3 At;
        /// <summary>Units (0.005-0.3); null: 0.05.</summary>
        public float? Radius;
        /// <summary>1-2147483647; null: 1 + the hole's index.</summary>
        public long? Seed;
    }

    /// <summary>(7.3a) What cloth.holes left: the garment's holes after the request and what it did.</summary>
    public sealed class UndressHolesResult
    {
        public string Renderer;
        /// <summary>The garment's small holes after the request (copies, rest space), as held.</summary>
        public readonly List<ClothSmallHole> Holes = new List<ClothSmallHole>();
        public int Added, Removed;
        /// <summary>The garment held 64 holes: the two nearest merged before a new one was added (cloth.holes.merged).</summary>
        public bool Merged;
    }

    /// <summary>(7.3a) What the «Mend» brush (cloth.mend) mended.</summary>
    public sealed class UndressMendResult
    {
        /// <summary>The user operations the brush touched (groups of the tear log), the operations taken out with them, the later ones that went only because they
        /// depended on them, the small holes removed, the operations left.</summary>
        public int Mended, Operations, Dependents, Holes, Left;
    }

    public sealed partial class StudioOps
    {
        // ------------------------------------------------------------ names and limits

        /// <summary>cloth.cut's kinds.</summary>
        public const string UndressCutLine = "line", UndressCutHole = "hole";
        public static readonly string[] UndressCutKinds = { UndressCutLine, UndressCutHole };
        /// <summary>The names an opening is chosen by (cloth.slide's opening).</summary>
        public static readonly string[] UndressOpeningNames =
        {
            ClothOpeningNames.Waist, ClothOpeningNames.Hem, ClothOpeningNames.Neck, ClothOpeningNames.SleeveL, ClothOpeningNames.SleeveR, ClothOpeningNames.LegL,
            ClothOpeningNames.LegR,
        };

        /// <summary>The panel's «Off 5 cm» / «On 5 cm»: units along the opening's axis.</summary>
        public const float UndressSlideStep = 0.5f;
        /// <summary>cloth.slide's by (units), stage (units, default 0.05).</summary>
        public const float UndressSlideByMax = 20f, UndressStage = 0.05f, UndressStageMin = 0.005f, UndressStageMax = 0.1f;
        /// <summary>cloth.cut's hole radius (units).</summary>
        public const float UndressHoleRadius = 0.2f, UndressHoleRadiusMin = 0.005f, UndressHoleRadiusMax = 1f;
        /// <summary>A stroke's and a line's points.</summary>
        public const int UndressPointsMin = 2, UndressPointsMax = 1024;
        /// <summary>A follow's and a grab move's fixed steps.</summary>
        public const int UndressStepsMax = 4800;

        // ------------------------------------------------------------ what every operation starts with

        /// <summary>busy for the new operations (7.2's DrapeBusy: a session, a settle or a re-settle; a follow names its target, spec 9.4); null when the character is free.</summary>
        OpResult UndressBusy(ClothPart part, string nodeId) => DrapeBusy(part, nodeId);

        /// <summary>
        /// The busy guard of cloth.follow and cloth.grab.move: an AUTOMATIC follow of the character is no refusal, the runtime's Follow takes it over (ends it without
        /// an entry, its shape back to its start, then runs the command; the lead's ruling 09:19 (5)); every other session, a settle or a re-settle answers busy.
        /// </summary>
        OpResult UndressFollowBusy(ClothPart part, string nodeId)
        {
            var s = part?.SessionOf(nodeId);
            return s != null && s.Mode == DrapeModes.Follow && s.Automatic ? null : UndressBusy(part, nodeId);
        }

        string UndressCharaName(string nodeId)
        {
            var n = Model.Find(nodeId);
            return n == null ? "character " + nodeId : string.IsNullOrEmpty(n.Label) ? "character " + nodeId : n.Label;
        }

        /// <summary>A grab's target in words (the busy text, cloth.grabs' target): «BR-Chan's right hand», «BR-Chan: cf_J_Spine03», «Box (item)», «a point in space», «missing».</summary>
        public string UndressTargetText(DrapeGrabTarget t)
        {
            if (t == null) return "its target";
            switch (t.Kind)
            {
                case "missing": return "missing";
                case "point": return "a point in space";
                case "item": return UndressNodeName(t.NodeId) + " (item)";
                case "handL": return UndressNodeName(t.NodeId) + "'s left hand";
                case "handR": return UndressNodeName(t.NodeId) + "'s right hand";
                default: return UndressNodeName(t.NodeId) + ": " + t.Bone;
            }
        }

        string UndressNodeName(string id)
        {
            var n = id == null ? null : Model.Find(id);
            return n == null ? id ?? "?" : string.IsNullOrEmpty(n.Label) ? n.Id : n.Label;
        }

        /// <summary>A session entry of the part, refused or begun: Value = the run.</summary>
        OpResult UndressBegin(ClothPart part, string nodeId, ClothPartEntry e, DrapeBegin b, string label, ExecuteOptions o) =>
            DrapeStarted(part.BeginSession(nodeId, e.Key, b, Labelled(o, label)), "the " + b.Mode);

        static OpResult UndressPointsCheck(IList<Vector3> points, string arg)
        {
            if (points == null || points.Count < UndressPointsMin)
                return OpResult.BadArgs(arg, UndressPointsMin + " to " + UndressPointsMax + " points", "a line needs at least " + UndressPointsMin + " points");
            if (points.Count > UndressPointsMax) return DrapeLimit(arg, UndressPointsMin + "-" + UndressPointsMax, "at most " + UndressPointsMax + " points, not " + points.Count);
            return null;
        }

        /// <summary>(7.3a) A brush's points: <paramref name="min"/> to 1024.</summary>
        static OpResult UndressPointsCheck(IReadOnlyList<Vector3> points, int min, string arg)
        {
            if (points == null || points.Count < min) return OpResult.BadArgs(arg, min + " to " + UndressPointsMax + " points", "a stroke needs at least " + min + (min == 1 ? " point" : " points"));
            if (points.Count > UndressPointsMax) return DrapeLimit(arg, min + "-" + UndressPointsMax, "at most " + UndressPointsMax + " points, not " + points.Count);
            return null;
        }

        static OpResult UndressOpenCheck(float? open)
        {
            if (open == null || (open.Value >= 0f && open.Value <= ClothValues.MaxTearOpen)) return null;
            string max = ClothValues.MaxTearOpen.ToString("0.###", CultureInfo.InvariantCulture);
            return DrapeLimit("open", "0-" + max, "open is from 0 to " + max + " units");
        }

        static OpResult UndressStepsCheck(int? steps) =>
            steps == null || (steps.Value >= 1 && steps.Value <= UndressStepsMax) ? null : DrapeLimit("steps", "1-" + UndressStepsMax, "steps is from 1 to " + UndressStepsMax);

        // the history label of a tool press's mode
        static string UndressLabel(string mode)
        {
            switch (mode)
            {
                case DrapeModes.Slide: return Labels.ClothSlide;
                case DrapeModes.TakeOff: return Labels.ClothTakeOff;
                case DrapeModes.Tear: return Labels.ClothTear;
                case DrapeModes.Cut: return Labels.ClothCut;
                case DrapeModes.Hole: return Labels.ClothHole;
                case DrapeModes.Grab: return Labels.ClothGrab;
                case DrapeModes.Follow: return Labels.ClothFollow;
                default: return DrapeLabel(mode);
            }
        }

        // a session's end that tore a tearable garment names its limit (spec 5.2's cloth.tearLimit)
        static void UndressTore(OpResult r, DrapeSessionResult s)
        {
            if (r == null || s == null || s.Splits <= 0 || s.TearLimit <= 0f) return;
            r.Warnings.Add(ClothFindings.TearLimit + ": " + s.Key.Renderer + " tore where it stretched past " + s.TearLimit.ToString("0.##", CultureInfo.InvariantCulture) + "x (" + s.Splits + " splits)");
        }

        /// <summary>The warning a session's end carries (cloth.tearLimit when it tore an armed garment); the commands add it to their replies.</summary>
        public static List<string> UndressWarnings(DrapeSessionResult s)
        {
            var r = OpResult.Success();
            UndressTore(r, s);
            return r.Warnings;
        }

        // ------------------------------------------------------------ reads

        /// <summary>cloth.openings: the garment's openings (spec 7.1) where it is now, in index order. Value = a list of <see cref="ClothOpeningRow"/>.</summary>
        public OpResult UndressOpenings(string nodeId, string partKey, string renderer = null)
        {
            var e = DrapeEntry(nodeId, partKey, renderer, true, out var part, out var fail);
            if (e == null) return fail;
            var rows = part.Openings(nodeId, e.Key) ?? new List<ClothOpeningRow>();
            var r = OpResult.Success();
            r.Value = rows.Where(x => x.Index >= 0).OrderBy(x => x.Index).ToList();
            return r;
        }

        // the opening named by its index or name; -1 with no opening named and none main (cloth.noOpening)
        int UndressOpening(ClothPart part, string nodeId, ClothPartEntry e, string opening, out OpResult fail)
        {
            fail = null;
            var rows = (part.Openings(nodeId, e.Key) ?? new List<ClothOpeningRow>()).Where(x => x.Index >= 0).OrderBy(x => x.Index).ToList();
            ClothOpeningRow row;
            if (opening == null)
            {
                row = rows.FirstOrDefault(x => x.Main);
                if (row == null) fail = OpResult.NotFound(ClothFindings.NoOpening + ": " + e.Renderer + " has no main opening to slide (" + rows.Count + " openings); name one", "opening");
            }
            else if (int.TryParse(opening, NumberStyles.None, CultureInfo.InvariantCulture, out int i))
            {
                row = rows.FirstOrDefault(x => x.Index == i);
                if (row == null) fail = OpResult.NotFound(ClothFindings.NoOpening + ": " + e.Renderer + " has no opening " + i + " (it has " + rows.Count + ")", "opening");
            }
            else
            {
                if (Array.IndexOf(UndressOpeningNames, opening) < 0) { fail = OpResult.BadArgs("opening", "an index or " + string.Join(", ", UndressOpeningNames)); return -1; }
                row = rows.FirstOrDefault(x => x.Name == opening);
                if (row == null) fail = OpResult.NotFound(ClothFindings.NoOpening + ": " + e.Renderer + " has no " + opening + " opening", "opening");
            }
            return row == null ? -1 : row.Index;
        }

        /// <summary>cloth.tears: per garment of the character's cloth (one part when given) its tear log's operations, added vertices and loose pieces. Value = a list of <see cref="UndressTearRow"/>.</summary>
        public OpResult UndressTears(string nodeId, string partKey = null, string renderer = null)
        {
            if (partKey != null && ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            var part = ClothPart;
            if (part == null) return OpResult.Unsupported("this runtime has no cloth");
            rt.ApplyNow();
            var rows = new List<UndressTearRow>();
            if (nodeId != null)
            {
                if (ClothChara(nodeId, out var st, out var fail) == null) return fail;
                UndressTearRows(part, nodeId, st.Cloth, partKey, renderer, rows);
            }
            else
                foreach (var n in Model.PreOrder())
                    if (n.State is CharaNodeState cs && cs.Cloth != null && cs.Cloth.Parts.Count > 0) UndressTearRows(part, n.Id, cs.Cloth, partKey, renderer, rows);
            var r = OpResult.Success();
            r.Value = rows;
            return r;
        }

        void UndressTearRows(ClothPart part, string nodeId, CharaCloth block, string partKey, string renderer, List<UndressTearRow> into)
        {
            foreach (var e in block.AppliedParts())
            {
                if (partKey != null && !ClothPartKeys.Same(e.Part, partKey)) continue;
                if (renderer != null && !string.Equals(e.Renderer, renderer, StringComparison.Ordinal)) continue;
                var row = new UndressTearRow { Key = nodeId, Part = e.Part, Renderer = e.Renderer };
                var drape = e.Drape == null ? null : DrapeOf(e, out _);
                if (drape?.Tear != null)
                {
                    row.Operations = drape.Tear.Operations.Count;
                    row.Added = drape.AddedVertices;
                }
                var d = ClothEdits.DefinitionOf(e, ClothRes, out _);
                var v = ClothValues.Part(e.Values, d?.Values, d?.Layer, e.Part);
                row.Tearable = v.Tearable;
                row.TearLimit = v.TearLimit;
                var pieces = part.Pieces(nodeId, e.Key);
                if (pieces != null) row.Pieces.AddRange(pieces);
                into.Add(row);
            }
        }

        /// <summary>cloth.grabs: every grab of the character's cloth (every character's with cloth when null), with its target resolved now. Value = a list of <see cref="DrapeGrabRow"/>.</summary>
        public OpResult UndressGrabs(string nodeId = null)
        {
            var part = ClothPart;
            if (part == null) return OpResult.Unsupported("this runtime has no cloth");
            rt.ApplyNow();
            var rows = new List<DrapeGrabRow>();
            if (nodeId != null)
            {
                if (ClothChara(nodeId, out _, out var fail) == null) return fail;
                rows.AddRange(part.Grabs(nodeId) ?? new List<DrapeGrabRow>());
            }
            else
                foreach (var n in Model.PreOrder())
                    if (n.State is CharaNodeState cs && cs.Cloth != null && cs.Cloth.Parts.Count > 0) rows.AddRange(part.Grabs(n.Id) ?? new List<DrapeGrabRow>());
            var r = OpResult.Success();
            r.Value = rows;
            return r;
        }

        // ------------------------------------------------------------ slide

        /// <summary>
        /// cloth.slide and the panel's two buttons of an opening (5 cm up or down the body, to the shoulder or the hand): the opening (its index or name; null: the main
        /// opening) moved along the body by <paramref name="by"/> units along its axis (positive out of the body) or its ring's centre to <paramref name="to"/>, in stages
        /// of <paramref name="stage"/> held <paramref name="stepsPer"/> steps; <paramref name="whole"/> null: by the opening (a main opening holds the whole garment,
        /// an opening of an island without a main its island, any other moves the ring alone); then the relax; one entry «Slide». <paramref name="action"/>: the
        /// panel's (16 ms a frame). Value = the <see cref="DrapeRun"/>; its Session holds the reply's numbers when done.
        /// </summary>
        public OpResult UndressSlide(string nodeId, string partKey, string renderer, string opening, float? by, Vector3? to, bool? whole = null, float stage = UndressStage,
            int stepsPer = DrapeStepsPer, bool relax = true, bool action = false, ExecuteOptions o = default)
        {
            if (by == null && to == null) return OpResult.BadArgs("by", "by (units along the opening's axis) or to (a point)", "a slide needs by or to");
            if (by != null && to != null) return OpResult.BadArgs("to", null, "a slide takes by or to, not both");
            if (by != null && !(by.Value >= -UndressSlideByMax && by.Value <= UndressSlideByMax))
                return DrapeLimit("by", "-20-20", "by is from -20 to 20 units");
            if (!(stage >= UndressStageMin && stage <= UndressStageMax)) return DrapeLimit("stage", "0.005-0.1", "stage is from 0.005 to 0.1 units");
            if (stepsPer < 1 || stepsPer > DrapeStepsPerMax) return DrapeLimit("stepsPer", "1-" + DrapeStepsPerMax, "stepsPer is from 1 to " + DrapeStepsPerMax);
            var e = DrapeEntry(nodeId, partKey, renderer, true, out var part, out var fail);
            if (e == null) return fail;
            fail = UndressBusy(part, nodeId);
            if (fail != null) return fail;
            int index = UndressOpening(part, nodeId, e, opening, out fail);
            if (index < 0) return fail;
            var b = new DrapeBegin
            {
                Mode = DrapeModes.Slide, Opening = index, By = by ?? float.NaN, To = to, Whole = whole, Stage = stage, StepsPer = stepsPer, Relax = relax, Action = action,
                Strength = DrapeDragStrength,
            };
            return UndressBegin(part, nodeId, e, b, Labels.ClothSlide, o);
        }

        // ------------------------------------------------------------ tear, cut, hole, mend

        /// <summary>
        /// cloth.tear: a slit along <paramref name="points"/>: the stroke is moved onto the garment's surface near it and cut along its own line through every layer
        /// down to the skin (the lead's rulings 06:45 and 07:36), the sides moved <paramref name="open"/> apart (the gap between them; null: the garment's tearOpen),
        /// then the relax; one entry «Tear»; a stroke that touches nothing makes nothing. Value = the <see cref="DrapeRun"/>.
        /// </summary>
        public OpResult UndressTear(string nodeId, string partKey, string renderer, IList<Vector3> points, float? open = null, ExecuteOptions o = default)
        {
            var fail = UndressPointsCheck(points, "points") ?? UndressOpenCheck(open);
            if (fail != null) return fail;
            var e = DrapeEntry(nodeId, partKey, renderer, true, out var part, out fail);
            if (e == null) return fail;
            fail = UndressBusy(part, nodeId);
            if (fail != null) return fail;
            var b = new DrapeBegin { Mode = DrapeModes.Tear, Points = points.ToList(), Open = open ?? -1f };
            return UndressBegin(part, nodeId, e, b, Labels.ClothTear, o);
        }

        /// <summary>
        /// cloth.cut and the tool's «Cut»: a line (<paramref name="points"/>; the sheet through each segment and <paramref name="normal"/>, else the surface normal at the
        /// first point) clipped by 6.8's rule and opened, one entry «Cut»; or a hole at <paramref name="at"/> of <paramref name="radius"/> (the triangles inside
        /// removed), one entry «Hole». <paramref name="seed"/> 0: 1 + the operation's index. Value = the <see cref="DrapeRun"/>.
        /// </summary>
        public OpResult UndressCut(string nodeId, string partKey, string renderer, string kind, IList<Vector3> points = null, Vector3? at = null, float? radius = null,
            Vector3? normal = null, float? open = null, uint seed = 0, ExecuteOptions o = default)
        {
            if (kind == null || Array.IndexOf(UndressCutKinds, kind) < 0) return OpResult.BadArgs("kind", string.Join(", ", UndressCutKinds));
            var fail = UndressOpenCheck(open);
            if (fail != null) return fail;
            bool hole = kind == UndressCutHole;
            float rad = radius ?? UndressHoleRadius;
            if (hole)
            {
                if (at == null) return OpResult.BadArgs("at", "a point", "a hole needs its centre at");
                if (!(rad >= UndressHoleRadiusMin && rad <= UndressHoleRadiusMax)) return DrapeLimit("radius", "0.005-1", "a hole's radius is from 0.005 to 1 units");
            }
            else
            {
                fail = UndressPointsCheck(points, "points");
                if (fail != null) return fail;
                if (normal != null && !(normal.Value.sqrMagnitude > 1e-12f)) return OpResult.BadArgs("normal", "a direction that is not zero");
            }
            var e = DrapeEntry(nodeId, partKey, renderer, true, out var part, out fail);
            if (e == null) return fail;
            fail = UndressBusy(part, nodeId);
            if (fail != null) return fail;
            var b = hole
                ? new DrapeBegin { Mode = DrapeModes.Hole, At = at.Value, Points = new List<Vector3> { at.Value }, Radius = rad, Open = open ?? -1f, Seed = seed }
                : new DrapeBegin { Mode = DrapeModes.Cut, Points = points.ToList(), Normal = normal?.normalized, Open = open ?? -1f, Seed = seed };
            return UndressBegin(part, nodeId, e, b, hole ? Labels.ClothHole : Labels.ClothCut, o);
        }

        /// <summary>
        /// (73f; 7.3a) «Quick tear»: the panel's button - one damage set at the garment's «Damage» amount (its `damage` value, 50 % unless set; spec 9.1), see
        /// <see cref="UndressDamage"/>. <paramref name="seed"/> 0: one is drawn now (the button; tests pass theirs). <paramref name="action"/>: the panel's (16 ms a
        /// frame). One entry «Quick tear»; a garment where nothing can be placed makes nothing (no entry). Value = the <see cref="DrapeRun"/>; its Session's Quick
        /// holds what the click made.
        /// </summary>
        public OpResult UndressQuickTear(string nodeId, string partKey, string renderer, uint seed = 0, bool action = false, ExecuteOptions o = default) =>
            UndressDamage(nodeId, partKey, renderer, null, seed, action, o);

        /// <summary>A click's seed when none is given: from a new Guid, never 0, with room for the click's operations (seed + k).</summary>
        static uint UndressQuickSeed()
        {
            var g = Guid.NewGuid().ToByteArray();
            uint s = BitConverter.ToUInt32(g, 0) ^ BitConverter.ToUInt32(g, 4) ^ BitConverter.ToUInt32(g, 8) ^ BitConverter.ToUInt32(g, 12);
            return s % 0xFFFFFF00u + 1u;
        }

        /// <summary>
        /// cloth.untear, «Mend the last tear» (<paramref name="last"/>) and «Mend all tears»: the garment's tear log loses its last user operation ((7.3a) the last
        /// operation's group: a whole «Quick tear» click with its small holes; the last operation alone in a 7.3 / 73f log) or all of them ((7.3a) and every small
        /// hole of the garment and «Fray the hems», so no tear look is left (the owner's trial, the lead's ruling R2 of 2026-11-13); its other look values stay), and
        /// the instance is rebuilt from its source and the rest; one entry «Mend tears». «Mend all tears» on a garment that holds only small holes or «Fray the hems»
        /// (its drape gone after «Reset garment» in an older build) clears them; nothing of the three: NothingToDo. Value = the operations left.
        /// </summary>
        public OpResult UndressUntear(string nodeId, string partKey, string renderer, bool last = false, ExecuteOptions o = default)
        {
            var e0 = DrapeEntry(nodeId, partKey, renderer, true, out var part, out var fail);
            if (e0 == null) return fail;
            fail = UndressBusy(part, nodeId);
            if (fail != null) return fail;
            var block = ClothBlock(nodeId).Clone();
            var e = block.Find(e0.Key);
            var d = DrapeOf(e, out fail);
            if (d == null) return fail;
            bool torn = d.Tear != null || d.TearKept.Count > 0;
            // (7.3a) the small holes: the last click's (its group, read before the log changes) or all of them; (R2) «Mend all tears» also turns «Fray the hems»
            // off («Mend the last tear» and the «Mend» brush do not touch it)
            long group = last ? (long)(d.Tear?.LastGroupId() ?? 0u) : 0;
            int holes = 0;
            bool hems = false;
            if (!last) ClothLooks.ClearTearLook(block, e0.Key, out holes, out hems);
            else if (group != 0) holes = ClothLooks.RemoveHolesOfGroup(block, e0.Key, group);
            OpResult r;
            int left = 0;
            if (!torn && holes == 0 && !hems) r = OpResult.NothingToDo();
            else
            {
                if (torn)
                {
                    var source = part.SourceMesh(nodeId, e0.Key);
                    if (source == null) return OpResult.Unavailable("the cloth instance of " + e0.Part + " " + e0.Renderer + " is not built", "part", "NotBuilt");
                    left = ClothEdits.Untear(d, last, source, out _, out string why);
                    if (left < 0) return OpResult.Unavailable(why, "part", "TearMismatch");
                    part.StoreDrape(e, d, ClothRes);
                }
                r = ClothCommit(nodeId, block, Labels.ClothMend, o);
            }
            if (r.Ok) r.Value = left;
            return r;
        }

        // ------------------------------------------------------------ grabs

        /// <summary>
        /// cloth.grab.move: grab <paramref name="grab"/> of the garment re-targeted to <paramref name="to"/> (null: it keeps its target) and a follow of
        /// <paramref name="steps"/> (null: as many as the stages need) so the cloth reaches it; the re-target and the drape in one entry «Grab». Value = the <see cref="DrapeRun"/>.
        /// </summary>
        public OpResult UndressGrabMove(string nodeId, string partKey, string renderer, string grab, ClothPoint to = null, int? steps = null, ExecuteOptions o = default)
        {
            if (string.IsNullOrEmpty(grab)) return OpResult.BadArgs("grab", "a grab's id (cloth.grabs)");
            var fail = UndressStepsCheck(steps);
            if (fail != null) return fail;
            if (to != null && !to.IsWorld && Find(to.Key, "to.key", out fail) == null) return fail;
            var e = DrapeEntry(nodeId, partKey, renderer, true, out var part, out fail);
            if (e == null) return fail;
            if (!e.Grabs.Any(g => string.Equals(g.Id, grab, StringComparison.Ordinal)))
                return OpResult.NotFound("no grab \"" + grab + "\" on " + e.Part + " " + e.Renderer, "grab", e.Grabs.Select(g => g.Id).ToList());
            fail = UndressFollowBusy(part, nodeId);
            if (fail != null) return fail;
            return DrapeStarted(part.Follow(nodeId, e.Key, grab, to, steps ?? -1, Labelled(o, Labels.ClothGrab)), "the grab's move");
        }

        /// <summary>cloth.follow: every grab of the character's still garments follows its target to where it is now (<paramref name="steps"/> fixed, or as the stages need); one entry «Grab follows». Value = the <see cref="DrapeRun"/>.</summary>
        public OpResult UndressFollow(string nodeId, int? steps = null, ExecuteOptions o = default)
        {
            var fail = UndressStepsCheck(steps);
            if (fail != null) return fail;
            var part = ClothChara(nodeId, out var st, out fail);
            if (part == null) return fail;
            if (ClothWorn(part, nodeId, out fail) == null) return fail;
            if (!st.Cloth.Parts.Any(e => e.Grabs.Count > 0)) return OpResult.NotFound("character " + nodeId + " has no grab to follow (cloth.grab makes one)", "key");
            fail = UndressFollowBusy(part, nodeId);
            if (fail != null) return fail;
            return DrapeStarted(part.Follow(nodeId, null, null, null, steps ?? -1, Labelled(o, Labels.ClothFollow)), "the follow");
        }

        /// <summary>The panel's «Release» (and the tool's right press on a handle): the grab leaves the garment and the cloth rests where it is; one entry «Release grab». Value = the <see cref="DrapeRun"/>.</summary>
        public OpResult UndressGrabRelease(string nodeId, string partKey, string renderer, string grab, ExecuteOptions o = default)
        {
            var e = DrapeEntry(nodeId, partKey, renderer, true, out var part, out var fail);
            if (e == null) return fail;
            if (!e.Grabs.Any(g => string.Equals(g.Id, grab, StringComparison.Ordinal)))
                return OpResult.NotFound("no grab \"" + grab + "\" on " + e.Part + " " + e.Renderer, "grab", e.Grabs.Select(g => g.Id).ToList());
            fail = UndressFollowBusy(part, nodeId);
            if (fail != null) return fail;
            return DrapeStarted(part.ReleaseGrab(nodeId, e.Key, grab, Labelled(o, Labels.ClothRelease)), "the release");
        }

        /// <summary>
        /// The drape tool's press in Slide, Tear or Grab mode: an interactive session (<see cref="DrapeBegin.Points"/> null) on a still cloth instance with a ready
        /// field; its commit after the release is one entry «Slide», «Tear» or «Grab». Value = the <see cref="DrapeRun"/>.
        /// </summary>
        public OpResult UndressPress(string nodeId, ClothGarmentKey key, DrapeBegin b, ExecuteOptions o = default)
        {
            if (b == null || (b.Mode != DrapeModes.Slide && b.Mode != DrapeModes.Tear && b.Mode != DrapeModes.Grab))
                return OpResult.BadArgs("mode", DrapeModes.Slide + ", " + DrapeModes.Tear + " or " + DrapeModes.Grab);
            if (b.Points != null) return OpResult.BadArgs("points", null, "the tool's session takes its points as the pointer moves");
            var fail = DrapeRadiusCheck(b.Radius);
            if (fail != null) return fail;
            var part = ClothChara(nodeId, out _, out fail);
            if (part == null) return fail;
            var inst = part.Instance(nodeId, key);
            if (inst == null) return OpResult.Unavailable("the cloth instance of " + key.Part + " " + key.Renderer + " is not built", "key", "NotBuilt");
            if (inst.Mode == ClothPartEntry.ModeLive) return OpResult.BadArgs("key", null, "a live garment is not draped by hand");
            var busy = part.Busy(nodeId);
            if (busy != ClothBusy.None && busy != ClothBusy.Relax) return UndressBusy(part, nodeId);
            return DrapeStarted(part.BeginSession(nodeId, key, b, Labelled(o, UndressLabel(b.Mode))), "the " + b.Mode);
        }

        /// <summary>The tool's release in Grab mode: the garment held at <paramref name="to"/> (ClothPart.GrabTargetOf), the relax, one entry «Grab». False when no grab press runs.</summary>
        public bool UndressReleaseGrab(string nodeId, ClothPoint to, bool relax = true) => to != null && (ClothPart?.SessionReleaseGrab(nodeId, to, relax) ?? false);

        // ------------------------------------------------------------ take off, put back on

        /// <summary>The bake part key of a cloth part (clothes&lt;k&gt; or acc&lt;slot&gt;); null when the character has no such slot.</summary>
        string UndressBakePart(string nodeId, string part)
        {
            int k = ClothPartKeys.ClothesIndex(part);
            if (k >= 0) return "clothes" + k.ToString(CultureInfo.InvariantCulture);
            if (ClothPartKeys.KindOf(part) != ClothPartKeys.Kind.Accessory) return null;
            string id = part.Substring(ClothPartKeys.AccessoryPrefix.Length);
            int slot = AccessorySlotOf(Model.Find(nodeId), id);
            var slots = rt.FindChara(nodeId)?.Context?.Input?.Slots;
            if (slot < 0 && slots != null && slots.SlotById.TryGetValue(id, out int built)) slot = built;
            return slot < 0 ? null : "acc" + slot.ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>The part's clothes state now (0 on, 1 half, 2 off); -1 for an accessory or a character without states.</summary>
        int UndressClothesState(string nodeId, string part)
        {
            int k = ClothPartKeys.ClothesIndex(part);
            var cur = (Model.Find(nodeId)?.State as CharaNodeState)?.State.Clothes;
            return k < 0 || cur == null || k >= cur.Length ? -1 : cur[k];
        }

        /// <summary>
        /// cloth.takeoff and the panel's «Take off»: the part's worn still garments slide off the body, what still holds is lifted off, they fall to the floor
        /// (<paramref name="at"/>: dropped there instead of in front of her) and stage D makes one entry «Take off»: the fallen garments baked into an item
        /// (<paramref name="item"/>; needs the graphics device), the part's clothes state off with HS2's couplings (an accessory hidden), the drapes as before the
        /// take-off. A take-off never tears, whatever the garment's tearable says. <paramref name="piece"/> &gt;= 0 (with <paramref name="renderer"/> when the part has several): that loose piece alone falls, becomes its own item
        /// and leaves the garment; no state changes. <paramref name="action"/>: the panel's (16 ms a frame). <paramref name="itemName"/> null: "&lt;garment&gt; (taken
        /// off)". Value = the <see cref="TakeOffRun"/>; its Result.StageD's Value is the <see cref="TakeOffMade"/>.
        /// </summary>
        public OpResult UndressTakeOff(string nodeId, string partKey, string renderer = null, bool item = true, Vector3? at = null, int piece = -1, bool action = false,
            string itemName = null, ExecuteOptions o = default)
        {
            if (renderer != null && piece < 0) return OpResult.BadArgs("renderer", null, "a take-off acts on the part as a whole: renderer only names a piece's garment (with piece)");
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            string canonical = ClothPartKeys.Canonical(partKey);
            if (canonical == null) return ClothBadPart(partKey);
            if (ClothPartKeys.KindOf(canonical) == ClothPartKeys.Kind.Hair) return OpResult.BadArgs("part", "clothes:<kind> or acc:<id>", "hair is not taken off");
            if (ClothWorn(part, nodeId, out fail) == null) return fail;
            var entries = ClothEntries(st.Cloth, nodeId, canonical, piece >= 0 ? renderer : null, true);
            if (entries.Count == 0) return ClothNoEntry(nodeId, canonical, renderer);
            if (UndressClothesState(nodeId, canonical) == 2)
                return OpResult.BadArgs("part", null, entries[0].Renderer + " is not worn now (its clothes state is off)");
            var still = entries.Where(e => !e.IsLive && part.Instance(nodeId, e.Key) != null).ToList();
            if (still.Count == 0)
            {
                var live = entries.FirstOrDefault(e => e.IsLive);
                if (live != null) return OpResult.BadArgs("part", null, "a live garment is not taken off: set mode still first (" + live.Part + " " + live.Renderer + ")");
                return OpResult.Unavailable("no cloth instance of " + canonical + " is built (cloth.status says why)", "part", "NotBuilt");
            }
            if (still.All(e => part.IsHidden(nodeId, e.Key)))
                return OpResult.BadArgs("part", null, still[0].Renderer + " is hidden by its clothes state");
            if (piece >= 0)
            {
                if (still.Count > 1 && renderer == null)
                    return OpResult.Fail(CommandCodes.BadArgs, canonical + " has " + still.Count + " cloth renderers: name the piece's", "renderer", null, still.Select(e => e.Renderer).ToList());
                var pieces = part.Pieces(nodeId, still[0].Key) ?? new List<DrapePiece>();
                if (!pieces.Any(p => p.Index == piece))
                    return OpResult.NotFound(still[0].Renderer + " has no loose piece " + piece + " (it has " + pieces.Count + ")", "piece");
            }
            string bakePart = UndressBakePart(nodeId, canonical);
            fail = UndressBusy(part, nodeId);
            if (fail != null) return fail;
            var b = new TakeOffBegin
            {
                Part = canonical, Piece = piece, Renderer = piece >= 0 ? (renderer ?? still[0].Renderer) : null, At = at, Action = action,
                StageD = f => UndressStageD(f, item, bakePart, itemName, o),
            };
            var run = part.TakeOff(nodeId, b);
            if (run == null) return OpResult.Fail(CommandCodes.Internal, "the take-off did not start");
            if (run.Done && run.ErrorCode != null) return OpResult.Fail(run.ErrorCode, run.Error, "key");
            var r = OpResult.Success();
            r.Value = run;
            return r;
        }

        /// <summary>Stage D (spec 7.5): one transaction «Take off» with the item, the state and a piece's drape; the part calls it once with the fallen shapes drawn.</summary>
        OpResult UndressStageD(TakeOffFallen f, bool item, string bakePart, string itemName, ExecuteOptions o)
        {
            var made = new TakeOffMade();
            o = Labelled(o, Labels.ClothTakeOff);
            var tx = Open(o.Label, o, out var fail);
            if (tx == null) return fail;
            OpResult r;
            using (tx)
            {
                var step = new ExecuteOptions { Record = HistoryMode.Record, Source = o.Source, Label = o.Label };
                // the item: 6.8's bake of the part as drawn now (only the renderers that fell are active)
                if (item)
                {
                    made.Name = itemName ?? UndressItemName(f);
                    if (!BakeHasDevice) made.Unavailable = "the item needs the graphics device";
                    else if (bakePart == null) made.Unavailable = "the part has no slot to bake";
                    else
                    {
                        var bake = BakeMake(new[] { f.NodeId }, new BakeMakeOptions { Parts = new[] { bakePart }, Centre = true, Hide = false, Store = false, Name = made.Name }, step);
                        if (bake.Ok && bake.NewIds.Count > 0) made.Item = bake.NewIds[0];
                        else made.Unavailable = bake.Ok ? "the bake made no item" : bake.Message;
                    }
                }
                // the state: the part's slot off (HS2's couplings), an accessory hidden; a piece changes no state
                if (f.Piece < 0)
                {
                    int k = ClothPartKeys.ClothesIndex(f.Part);
                    if (k >= 0)
                    {
                        var before = (int[])((Model.Find(f.NodeId)?.State as CharaNodeState)?.State.Clothes ?? new int[ClothesStateSet.KindCount]).Clone();
                        var s = SetClothesStates(new[] { f.NodeId }, new[] { (k, 2) }, true, step);
                        if (!s.Ok) return s;
                        var after = (Model.Find(f.NodeId)?.State as CharaNodeState)?.State.Clothes ?? before;
                        for (int i = 0; i < ClothesStateSet.KindCount && i < after.Length && i < before.Length; i++)
                            if (after[i] != before[i]) made.States.Add(new KeyValuePair<string, int>(ClothesStateSet.KindNames[i], after[i]));
                    }
                    else if (ClothPartKeys.KindOf(f.Part) == ClothPartKeys.Kind.Accessory)
                    {
                        made.Accessory = f.Part.Substring(ClothPartKeys.AccessoryPrefix.Length);
                        var s = SetAccessory(new[] { f.NodeId }, made.Accessory, false, step);
                        if (!s.Ok) return s;
                    }
                }
                // a piece: the garment's drape with the piece's triangles removed (the part made the operation)
                if (f.Drapes.Count > 0)
                {
                    var block = ClothBlock(f.NodeId)?.Clone();
                    if (block == null) return OpResult.NotFound("character " + f.NodeId + " has no cloth any more", "key");
                    foreach (var kv in f.Drapes)
                    {
                        var e = block.Find(kv.Key);
                        if (e == null) return OpResult.NotFound("character " + f.NodeId + " has no cloth on " + kv.Key.Part + " renderer \"" + kv.Key.Renderer + "\" any more", "part");
                        ClothPart.StoreDrape(e, kv.Value, ClothRes);
                    }
                    var c = OpResult.From(Session.Commands.Execute(new ClothEditCommand(f.NodeId, block, o.Label), step));
                    if (!c.Ok) return c;
                }
                r = Commit(tx, OpResult.Success());
            }
            if (r.Ok) r.Value = made;
            return r;
        }

        // "<garment> (taken off)": the renderer that fell, or the part's name when several fell
        static string UndressItemName(TakeOffFallen f)
        {
            string garment = f.Renderers.Count == 1 ? f.Renderers[0] : f.Part;
            return garment + " (taken off)";
        }

        /// <summary>«Put back on» (the Drape panel and the State tab): the part's clothes state on (an accessory shown), one entry «Clothes»; the item on the floor stays.</summary>
        public OpResult UndressPutBackOn(string nodeId, string partKey, ExecuteOptions o = default)
        {
            string canonical = ClothPartKeys.Canonical(partKey);
            if (canonical == null) return ClothBadPart(partKey);
            int k = ClothPartKeys.ClothesIndex(canonical);
            if (k >= 0) return SetClothesStates(new[] { nodeId }, new[] { (k, 0) }, true, o);
            if (ClothPartKeys.KindOf(canonical) == ClothPartKeys.Kind.Accessory)
                return SetAccessory(new[] { nodeId }, canonical.Substring(ClothPartKeys.AccessoryPrefix.Length), true, o);
            return OpResult.BadArgs("part", "clothes:<kind> or acc:<id>", "hair has no clothes state");
        }

        // ============================================================ (7.3a) the look of torn clothes

        // ------------------------------------------------------------ names and limits

        /// <summary>(7.3a) cloth.damage's levels and their amounts: «Light» 25 %, «Medium» 50 %, «Heavy» 85 %.</summary>
        public static readonly string[] UndressDamageLevelNames = { "light", "medium", "heavy" };
        public const float UndressDamageLight = ClothDamage.Light, UndressDamageMedium = ClothDamage.Medium, UndressDamageHeavy = ClothDamage.Heavy;
        /// <summary>(7.3a) A small hole's radius (units): default 0.05 (5 mm), 0.005 to 0.3; the units cloth.holes snaps a point to the garment within.</summary>
        public const float UndressSmallHoleRadius = 0.05f, UndressSmallHoleRadiusMin = 0.005f, UndressSmallHoleRadiusMax = 0.3f, UndressHoleSnap = 0.1f;
        /// <summary>(7.3a) The holes one request may add.</summary>
        public const int UndressHolesAddMax = 64;
        /// <summary>(7.3a) The «Mend» brush's radius (units).</summary>
        public const float UndressMendRadiusMin = 0.01f, UndressMendRadiusMax = 2f;
        /// <summary>(7.3a) The tool's «Cut» click makes a mesh hole when its radius is at least this many mean edges of the garment, else a small hole (spec 16.2).</summary>
        public const float UndressMeshHoleEdges = 1.5f;
        /// <summary>(7.3a) The seeds a command takes.</summary>
        public const long UndressSeedMax = int.MaxValue;

        /// <summary>(7.3a) The amount of a level name (light, medium, heavy); null for another name.</summary>
        public static float? UndressDamageLevel(string level)
        {
            switch (level)
            {
                case "light": return UndressDamageLight;
                case "medium": return UndressDamageMedium;
                case "heavy": return UndressDamageHeavy;
                default: return null;
            }
        }

        // ------------------------------------------------------------ the garment of a look (any worn skinned renderer, cloth or not)

        /// <summary>
        /// (7.3a) The worn renderer a look operation acts on: the renderer named, else the part's only worn skinned renderer (bad_args listing them when there are
        /// several). Cloth or not; a hair part is refused; a character that is not built is unavailable.
        /// </summary>
        ClothWornRenderer UndressLookGarment(string nodeId, string partKey, string renderer, out ClothPart part, out OpResult fail)
        {
            part = ClothChara(nodeId, out _, out fail);
            if (part == null) return null;
            string canonical = ClothPartKeys.Canonical(partKey);
            if (canonical == null) { fail = ClothBadPart(partKey); return null; }
            if (ClothPartKeys.KindOf(canonical) == ClothPartKeys.Kind.Hair) { fail = OpResult.BadArgs("part", "clothes:<kind> or acc:<id>", "hair has no tear look"); return null; }
            var worn = ClothWorn(part, nodeId, out fail);
            if (worn == null) return null;
            var wp = worn.FirstOrDefault(p => ClothPartKeys.Same(p.Part, canonical));
            if (wp == null || wp.Renderers.Count == 0)
            {
                fail = OpResult.NotFound("character " + nodeId + " wears no skinned renderer on " + canonical, "part", worn.Where(p => p.Renderers.Count > 0).Select(p => p.Part).ToList());
                return null;
            }
            if (renderer != null)
            {
                var w = wp.Renderers.FirstOrDefault(r => string.Equals(r.Renderer, renderer, StringComparison.Ordinal));
                if (w == null) fail = OpResult.NotFound("character " + nodeId + " wears no renderer \"" + renderer + "\" on " + canonical, "renderer", wp.Renderers.Select(r => r.Renderer).ToList());
                return w;
            }
            if (wp.Renderers.Count > 1)
            {
                fail = OpResult.Fail(CommandCodes.BadArgs, canonical + " has " + wp.Renderers.Count + " renderers: name one", "renderer", null, wp.Renderers.Select(r => r.Renderer).ToList());
                return null;
            }
            return wp.Renderers[0];
        }

        /// <summary>(7.3a) The refusal of a small hole or frayed hems on a mesh that cannot be read (EN1; spec 6.6, QG7).</summary>
        static OpResult UndressUnreadable(ClothWornRenderer w) =>
            OpResult.Unsupported(ClothFindings.LookUnreadable + ": " + w.Renderer + ": its mesh cannot be read; no small holes or frayed hems");

        /// <summary>(7.3a) The tear look of a worn garment now (after the runtime followed the block): its values, holes, tears and mark.</summary>
        UndressLookRow UndressLookRowOf(string nodeId, ClothWornRenderer w, ClothPart part)
        {
            var block = ClothBlock(nodeId);
            var e = ClothLooks.Find(block, w.Key);
            var row = new UndressLookRow
            {
                Key = nodeId, Part = w.Key.Part, Renderer = w.Renderer, Garment = w.Key, Readable = w.Readable, Cloth = part.Instance(nodeId, w.Key) != null,
                Values = ClothValues.Look(e?.Values, w.Key.Part, w.Renderer),
            };
            if (e != null) foreach (var h in e.Holes) row.Holes.Add(h.Clone());
            var ce = block?.Find(w.Key);
            var d = ce?.Drape == null ? null : DrapeOf(ce, out _);
            if (d?.Tear != null)
            {
                row.Operations = d.Tear.Operations.Count;
                row.Groups = d.Tear.GroupCount;
            }
            row.Torn = row.Operations > 0 || (d != null && d.TearKept.Count > 0);
            var look = part.LookNow(nodeId)?.RowOf(w.Key);
            if (look != null)
            {
                row.Mark = look.Mark ?? UndressLookRow.UndressMarkOff;
                row.BackCulled = look.BackCulled;
                row.Reach = look.Reach;
            }
            return row;
        }

        /// <summary>
        /// (7.3a) The weak points of a garment's look in words (spec 7.8; the commands' warnings; the panel shows its own strings): a shader that cannot draw it, the
        /// substitute shader, an unreadable mesh, back faces culled while it is torn or holed.
        /// </summary>
        public static List<string> UndressLookWarnings(UndressLookRow r)
        {
            var l = new List<string>();
            if (r == null) return l;
            if (r.Mark == ClothFindings.LookShader) l.Add(ClothFindings.LookShader + ": " + r.Renderer + ": this shader cannot draw the frayed look; tears show as plain cuts and small holes are not drawn");
            else if (r.Mark == ClothFindings.LookSubstitute) l.Add(ClothFindings.LookSubstitute + ": " + r.Renderer + ": drawn by the substitute shader (URP/Lit); tears show as plain cuts, no fray");
            else if (r.Mark == ClothFindings.LookUnreadable) l.Add(ClothFindings.LookUnreadable + ": " + r.Renderer + ": its mesh cannot be read; no small holes or frayed hems");
            if (r.BackCulled && (r.Torn || r.Holes.Count > 0)) l.Add(r.Renderer + " hides its inside: turn on «Double-sided» to see the inside through tears");
            return l;
        }

        OpResult UndressLookAnswer(OpResult r, string nodeId, ClothWornRenderer w, ClothPart part)
        {
            if (!r.Ok) return r;
            var row = UndressLookRowOf(nodeId, w, part);
            r.Value = row;
            r.Warnings.AddRange(UndressLookWarnings(row));
            return r;
        }

        // ------------------------------------------------------------ the look's values

        /// <summary>(7.3a) The «Tear look» section's read and cloth.look without a value: the garment's tear look now. Value = the <see cref="UndressLookRow"/>; no entry.</summary>
        public OpResult UndressLookRead(string nodeId, string partKey, string renderer = null)
        {
            var w = UndressLookGarment(nodeId, partKey, renderer, out var part, out var fail);
            if (w == null) return fail;
            return UndressLookAnswer(OpResult.Success(), nodeId, w, part);
        }

        /// <summary>
        /// (7.3a) cloth.look and the «Tear look» section's sliders and switches: sets the garment's look values (<paramref name="values"/> by the names of
        /// ClothValues' look rows; <paramref name="on"/> is «Show the frayed look», the value `look`), all or nothing; a value at its default leaves the file; one
        /// entry «Tear look» (a MergeKey in <paramref name="o"/> merges a slider's drag into one). Any worn garment, cloth or not. Nothing given: the read; nothing
        /// changed: NoOp. Value = the <see cref="UndressLookRow"/> after it.
        /// </summary>
        public OpResult UndressLook(string nodeId, string partKey, string renderer, JObject values = null, bool? on = null, ExecuteOptions o = default)
        {
            var w = UndressLookGarment(nodeId, partKey, renderer, out var part, out var fail);
            if (w == null) return fail;
            if (on != null && values?[ClothValues.LookOn] != null) return OpResult.BadArgs("on", null, "on is the value look: give on or values.look, not both");
            var set = values == null ? new JObject() : (JObject)values.DeepClone();
            if (on != null) set[ClothValues.LookOn] = on.Value;
            if (set.Count == 0) return UndressLookAnswer(OpResult.Success(), nodeId, w, part);
            if (!w.Readable && set[ClothValues.FrayHems] is JValue fh && fh.Type == JTokenType.Boolean && (bool)fh) return UndressUnreadable(w);
            var block = ClothBlock(nodeId)?.Clone();
            if (block == null) return OpResult.NotFound("character " + nodeId + " has no cloth block", "key");
            string why = ClothLooks.SetValues(block, w.Key, set, out bool changed);
            if (why != null) return ClothRefused("values", why);
            var r = changed ? ClothCommit(nodeId, block, Labels.ClothLook, o) : OpResult.NothingToDo();
            return UndressLookAnswer(r, nodeId, w, part);
        }

        /// <summary>(7.3a) The «Tear look» section's «Bold» and «Fine»: the preset's eight values (ClothValues.PresetBold, PresetFine) in one entry «Tear look». Value = the <see cref="UndressLookRow"/>.</summary>
        public OpResult UndressLookPreset(string nodeId, string partKey, string renderer, string preset, ExecuteOptions o = default)
        {
            var w = UndressLookGarment(nodeId, partKey, renderer, out var part, out var fail);
            if (w == null) return fail;
            if (ClothValues.LookPreset(preset) == null) return OpResult.BadArgs("preset", ClothValues.PresetBold + " or " + ClothValues.PresetFine);
            var block = ClothBlock(nodeId)?.Clone();
            if (block == null) return OpResult.NotFound("character " + nodeId + " has no cloth block", "key");
            string why = ClothLooks.SetPreset(block, w.Key, preset, out bool changed);
            if (why != null) return ClothRefused("preset", why);
            var r = changed ? ClothCommit(nodeId, block, Labels.ClothLook, o) : OpResult.NothingToDo();
            return UndressLookAnswer(r, nodeId, w, part);
        }

        /// <summary>
        /// (7.3a) «Same look for all garments of {0}»: the selected garment's nine look values as they act (ClothLooks.Copied; each target keeps its own switch and
        /// seed) set on every other worn garment of the character, cloth or not, in one entry «Tear look». Value = the garments whose values changed (int).
        /// </summary>
        public OpResult UndressLookCopy(string nodeId, string partKey, string renderer, ExecuteOptions o = default)
        {
            var w = UndressLookGarment(nodeId, partKey, renderer, out var part, out var fail);
            if (w == null) return fail;
            var worn = ClothWorn(part, nodeId, out fail);
            if (worn == null) return fail;
            var targets = worn.SelectMany(p => p.Renderers).Select(r => r.Key).Where(k => !k.Equals(w.Key)).ToList();
            var before = ClothBlock(nodeId);
            var block = before?.Clone();
            if (block == null) return OpResult.NotFound("character " + nodeId + " has no cloth block", "key");
            string why = ClothLooks.CopyValues(block, w.Key, targets, out bool changed);
            if (why != null) return ClothRefused("part", why);
            int n = targets.Count(k => UndressCopiedText(before, k) != UndressCopiedText(block, k));
            var r = changed ? ClothCommit(nodeId, block, Labels.ClothLook, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = changed ? n : 0;
            return r;
        }

        // the nine copied values of a garment as they act, in one text (what «Same look for all» changed)
        static string UndressCopiedText(CharaCloth block, ClothGarmentKey k)
        {
            var v = ClothValues.Look(ClothLooks.Find(block, k)?.Values, k.Part, k.Renderer);
            return string.Join(",", new object[] { v.FrayWidth, v.Threads, v.ThreadPitch, v.ThreadLength, v.Ragged, v.RaggedSize, v.EdgeTint, v.EdgeBand, v.FrayHems }
                .Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)));
        }

        // ------------------------------------------------------------ small holes

        /// <summary>
        /// (7.3a) cloth.holes and the «Tear look» section's «Remove small holes»: small holes drawn on any worn garment (cloth or not, still or playing; spec 10.3).
        /// Exactly one of: <paramref name="add"/> (each point moved onto the garment's surface within 0.1 units and kept in the garment's rest space; when the
        /// garment holds 64 the two nearest merge first; one entry «Hole»), <paramref name="remove"/> (indices of the holes as held) or <paramref name="clear"/>
        /// (one entry «Mend tears»); none: the read. All or nothing. Value = the <see cref="UndressHolesResult"/>.
        /// </summary>
        public OpResult UndressHoles(string nodeId, string partKey, string renderer, IReadOnlyList<UndressHoleAdd> add = null, IReadOnlyList<int> remove = null, bool clear = false,
            ExecuteOptions o = default)
        {
            if ((add != null ? 1 : 0) + (remove != null ? 1 : 0) + (clear ? 1 : 0) > 1) return OpResult.BadArgs("add", "add, remove or clear", "give one of add, remove and clear");
            if (add != null)
            {
                if (add.Count == 0 || add.Count > UndressHolesAddMax) return DrapeLimit("add", "1-" + UndressHolesAddMax, "add holds 1 to " + UndressHolesAddMax + " holes");
                for (int i = 0; i < add.Count; i++)
                {
                    var a = add[i];
                    if (a == null) return OpResult.BadArgs("add[" + i + "]", "{at, radius?, seed?}");
                    if (a.Radius != null && !(a.Radius.Value >= UndressSmallHoleRadiusMin && a.Radius.Value <= UndressSmallHoleRadiusMax))
                        return DrapeLimit("add[" + i + "].radius", "0.005-0.3", "a small hole's radius is from 0.005 to 0.3 units");
                    if (a.Seed != null && (a.Seed.Value < 1 || a.Seed.Value > UndressSeedMax)) return DrapeLimit("add[" + i + "].seed", "1-" + UndressSeedMax, "a seed is from 1 to " + UndressSeedMax);
                }
            }
            var w = UndressLookGarment(nodeId, partKey, renderer, out var part, out var fail);
            if (w == null) return fail;
            if (add == null && remove == null && !clear) return UndressHolesAnswer(OpResult.Success(), nodeId, w, part, 0, 0, false);
            var block = ClothBlock(nodeId)?.Clone();
            if (block == null) return OpResult.NotFound("character " + nodeId + " has no cloth block", "key");
            int added = 0, removed = 0;
            bool merged = false;
            string label;
            if (add != null)
            {
                if (!w.Readable) return UndressUnreadable(w);
                // the first small hole of a character whose cloth block is empty: her state is made here (the lead's ruling of 2026-11-13)
                var chara = part.EnsureCharaState(nodeId);
                if (chara == null) return OpResult.Unavailable("character " + nodeId + " is not built", "key", "NotRealized");
                var rest = new List<Unity.Mathematics.float3>(add.Count);
                for (int i = 0; i < add.Count; i++)
                {
                    if (!ClothLook.RestAt(chara, w.Key, add[i].At, UndressHoleSnap, out var x, out string whyAt))
                        return OpResult.BadArgs("add[" + i + "].at", "a point on " + w.Renderer, "add[" + i + "].at: no surface of " + w.Renderer + " within "
                            + UndressHoleSnap.ToString("0.###", CultureInfo.InvariantCulture) + " units" + (string.IsNullOrEmpty(whyAt) ? "" : " (" + whyAt + ")"));
                    rest.Add(x);
                }
                var e = ClothLooks.Ensure(block, w.Key, out string why);
                if (e == null) return ClothRefused("part", why);
                for (int i = 0; i < add.Count; i++)
                {
                    long seed = add[i].Seed ?? 1 + Math.Min(e.Holes.Count, ClothLimits.MaxHoles - 1);
                    ClothLooks.AddHole(e, ClothSmallHole.Of(rest[i].x, rest[i].y, rest[i].z, add[i].Radius ?? UndressSmallHoleRadius, seed, ClothSmallHole.FromTool), out bool m);
                    merged |= m;
                    added++;
                }
                label = Labels.ClothHole;
            }
            else
            {
                var e = ClothLooks.Find(block, w.Key);
                int held = e?.Holes.Count ?? 0;
                if (remove != null)
                {
                    foreach (int i in remove)
                        if (i < 0 || i >= held) return OpResult.NotFound(w.Renderer + " has no small hole " + i + " (it has " + held + ")", "remove");
                    removed = e == null ? 0 : ClothLooks.RemoveHoles(e, remove);
                }
                else removed = e == null ? 0 : ClothLooks.ClearHoles(e);
                if (e != null) ClothLooks.Prune(block, e);
                label = Labels.ClothMend;
            }
            var r = added + removed == 0 ? OpResult.NothingToDo() : ClothCommit(nodeId, block, label, o);
            return UndressHolesAnswer(r, nodeId, w, part, added, removed, merged);
        }

        OpResult UndressHolesAnswer(OpResult r, string nodeId, ClothWornRenderer w, ClothPart part, int added, int removed, bool merged)
        {
            if (!r.Ok) return r;
            var row = UndressLookRowOf(nodeId, w, part);
            var res = new UndressHolesResult { Renderer = w.Renderer, Added = added, Removed = removed, Merged = merged };
            res.Holes.AddRange(row.Holes);
            if (merged) r.Warnings.Add(ClothFindings.HolesMerged + ": " + w.Renderer + ": " + ClothLimits.MaxHoles + " small holes; new ones merge with the nearest");
            r.Warnings.AddRange(UndressLookWarnings(row));
            r.Value = res;
            return r;
        }

        /// <summary>
        /// (7.3a) The tool's «Cut» click (spec 16.2): on a still cloth garment a mesh hole of <paramref name="radius"/> when that is at least 1.5 mean edges of the
        /// garment (7.3's UndressCut, «Hole»; Value the <see cref="DrapeRun"/>), else a small hole of that radius at <paramref name="at"/> («Hole»; Value the
        /// <see cref="UndressHolesResult"/>; a radius above 0.3 is taken as 0.3 with a warning). Any worn garment takes a small hole.
        /// </summary>
        public OpResult UndressCutClick(string nodeId, ClothGarmentKey key, Vector3 at, float radius, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out _, out var fail);
            if (part == null) return fail;
            var inst = part.Instance(nodeId, key);
            if (inst != null && inst.Mode != ClothPartEntry.ModeLive)
            {
                float m = UndressMeanEdge(part.SourceMesh(nodeId, key));
                if (m > 0f && radius >= UndressMeshHoleEdges * m && radius <= UndressHoleRadiusMax)
                    return UndressCut(nodeId, key.Part, key.Renderer, UndressCutHole, null, at, radius, null, null, 0, o);
            }
            bool clamped = radius > UndressSmallHoleRadiusMax;
            var r = UndressHoles(nodeId, key.Part, key.Renderer, new[] { new UndressHoleAdd { At = at, Radius = Math.Max(UndressSmallHoleRadiusMin, Math.Min(radius, UndressSmallHoleRadiusMax)) } },
                null, false, o);
            if (r.Ok && clamped) r.Warnings.Add("a small hole's radius is at most " + UndressSmallHoleRadiusMax.ToString("0.###", CultureInfo.InvariantCulture) + " units: the hole was made at that size");
            return r;
        }

        /// <summary>(7.3a) The mean length of a garment's source edges (rest space, each edge once); 0 for no mesh.</summary>
        public static float UndressMeanEdge(ClothMeshArrays m)
        {
            if (m?.Positions == null || m.SubMeshes == null) return 0f;
            var seen = new HashSet<long>();
            double sum = 0;
            int n = 0;
            var p = m.Positions;
            void Edge(int a, int b)
            {
                if (a == b || a < 0 || b < 0 || 3 * Math.Max(a, b) + 2 >= p.Length) return;
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (!seen.Add(k)) return;
                double dx = p[3 * a] - p[3 * b], dy = p[3 * a + 1] - p[3 * b + 1], dz = p[3 * a + 2] - p[3 * b + 2];
                sum += Math.Sqrt(dx * dx + dy * dy + dz * dz);
                n++;
            }
            foreach (var t in m.SubMeshes)
                for (int i = 0; i + 2 < t.Length; i += 3)
                {
                    Edge(t[i], t[i + 1]);
                    Edge(t[i + 1], t[i + 2]);
                    Edge(t[i + 2], t[i]);
                }
            return n == 0 ? 0f : (float)(sum / n);
        }

        // ------------------------------------------------------------ damage

        /// <summary>
        /// (7.3a) cloth.damage and «Quick tear» with the «Damage» amount (spec 9.1): one click on a still cloth garment makes one damage set at
        /// <paramref name="amount"/> (0 &lt; a &lt;= 1; null: the garment's `damage` value) - rips from its openings, tears and holes at weighted places with ragged
        /// paths and flaps, small holes, torn-away pieces from 70 % - placed from <paramref name="seed"/> (0: one is drawn now), one tear operation a frame, then
        /// the relax; ONE entry «Quick tear» holding the click's group of the tear log and its small holes. The click changes no look value («Fray the hems» is its
        /// switch's alone, the lead's ruling R1 of 2026-11-13). Nothing placed: no entry. <paramref name="action"/>: the panel's (16 ms a frame). A garment that is not cloth is refused as cloth.tear refuses it. Value = the
        /// <see cref="DrapeRun"/>; its Session's Quick holds what the click made.
        /// </summary>
        public OpResult UndressDamage(string nodeId, string partKey, string renderer, float? amount = null, uint seed = 0, bool action = false, ExecuteOptions o = default)
        {
            if (amount != null && !(amount.Value > 0f && amount.Value <= 1f)) return DrapeLimit("amount", "above 0, at most 1", "amount is above 0 and at most 1");
            rt.ApplyNow();   // a garment «Make cloth» has just changed is built as its block says
            var e = DrapeEntry(nodeId, partKey, renderer, true, out var part, out var fail);
            if (e == null) return fail;
            fail = UndressBusy(part, nodeId);
            if (fail != null) return fail;
            var q = new DrapeQuickTear { Seed = seed != 0 ? seed : UndressQuickSeed(), Amount = amount ?? float.NaN };
            var b = new DrapeBegin { Mode = DrapeModes.Tear, Quick = q, Open = -1f, Action = action };
            return UndressBegin(part, nodeId, e, b, Labels.ClothQuickTear, o);
        }

        // ------------------------------------------------------------ mend

        /// <summary>
        /// (7.3a) cloth.mend and the tool's «Mend» brush (spec 9.5): every user operation (group) of the garment's tear log that has an operation within
        /// <paramref name="radius"/> of a point of the stroke (world; the drape as it stands) is mended with every later operation that depends on it, and the small
        /// holes within the brush are removed; one entry «Mend tears». Nothing within: no entry, a warning. Value = the <see cref="UndressMendResult"/>.
        /// </summary>
        public OpResult UndressMend(string nodeId, string partKey, string renderer, IReadOnlyList<Vector3> points, float radius, ExecuteOptions o = default)
        {
            var fail = UndressPointsCheck(points, 1, "points");
            if (fail != null) return fail;
            if (!(radius >= UndressMendRadiusMin && radius <= UndressMendRadiusMax)) return DrapeLimit("radius", "0.01-2", "the brush's radius is from 0.01 to 2 units");
            var e0 = DrapeEntry(nodeId, partKey, renderer, true, out var part, out fail);
            if (e0 == null) return fail;
            fail = UndressBusy(part, nodeId);
            if (fail != null) return fail;
            var look = part.LookNow(nodeId);
            var lr = look?.RowOf(e0.Key);
            var touched = lr == null ? new List<int>() : look.TouchedOps(lr, points, radius) ?? new List<int>();
            var chara = part.CharaState(nodeId);
            var block = ClothBlock(nodeId).Clone();
            // The stroke is mapped to rest space only for a garment with a look entry: the small holes are removed from that entry alone.
            var le = ClothLooks.Find(block, e0.Key);
            var rest = new List<float>();
            if (chara != null && le != null)
                foreach (var p in points)
                    if (ClothLook.RestAt(chara, e0.Key, p, radius, out var x, out _)) { rest.Add(x.x); rest.Add(x.y); rest.Add(x.z); }
            var e = block.Find(e0.Key);
            var d = DrapeOf(e, out fail);
            if (d == null) return fail;
            var res = new UndressMendResult { Left = d.Tear?.Operations.Count ?? 0 };
            if (touched.Count > 0 && d.Tear != null)
            {
                var groups = new HashSet<long>();
                foreach (int op in touched)
                    if (op >= 0 && op < d.Tear.Operations.Count) groups.Add(d.Tear.Operations[op].Group == 0 ? -1 - op : d.Tear.Operations[op].Group);
                var ops = d.Tear.GroupsOf(touched.Where(op => op >= 0 && op < d.Tear.Operations.Count));
                var source = part.SourceMesh(nodeId, e0.Key);
                if (source == null) return OpResult.Unavailable("the cloth instance of " + e0.Part + " " + e0.Renderer + " is not built", "part", "NotBuilt");
                int left = ClothEdits.MendOps(d, ops, source, out _, out var removed, out int dependents, out string why);
                if (left < 0) return OpResult.Unavailable(why, "part", "TearMismatch");
                res.Mended = groups.Count;
                res.Operations = removed.Length;
                res.Dependents = dependents;
                res.Left = left;
                if (removed.Length > 0) part.StoreDrape(e, d, ClothRes);
            }
            if (le != null && rest.Count > 0)
            {
                res.Holes = ClothLooks.RemoveHolesWithin(le, rest, radius);
                ClothLooks.Prune(block, le);
            }
            OpResult r;
            if (res.Operations == 0 && res.Holes == 0)
            {
                r = OpResult.NothingToDo();
                res.Mended = 0;
                r.Warnings.Add(UndressNothingMended + "no tear or small hole of " + e0.Renderer + " lies within the brush; nothing was mended and no history entry was made");
            }
            else r = ClothCommit(nodeId, block, Labels.ClothMend, o);
            if (r.Ok) r.Value = res;
            return r;
        }

        /// <summary>(7.3a) The warning's words when the «Mend» brush touched nothing.</summary>
        public const string UndressNothingMended = "nothing touched: ";

        // ------------------------------------------------------------ weak spots

        /// <summary>(7.3a) The «Weak spots» brush's strength (0-1].</summary>
        public const float UndressWeakSpotsStrengthMin = 0f, UndressWeakSpotsStrengthMax = 1f;

        /// <summary>
        /// (7.3a) The tool's «Weak spots» stroke (spec 9.4): the garment definition's weak-spot paint raised (<paramref name="raise"/>) or lowered under the stroke,
        /// each source render vertex by the drape tools' brush falloff over <paramref name="radius"/> (its position as drawn now) times
        /// <paramref name="strength"/>; one entry «Weak spots» a stroke. A cloth garment only (the paint lives in its definition). Nothing under the stroke: no
        /// entry. Value = the vertices painted (int).
        /// </summary>
        public OpResult UndressWeakSpots(string nodeId, string partKey, string renderer, IReadOnlyList<Vector3> points, float radius, float strength, bool raise,
            ExecuteOptions o = default)
        {
            var fail = UndressPointsCheck(points, 1, "points") ?? DrapeRadiusCheck(radius);
            if (fail != null) return fail;
            if (!(strength > UndressWeakSpotsStrengthMin && strength <= UndressWeakSpotsStrengthMax)) return DrapeLimit("strength", "above 0, at most 1", "strength is above 0 and at most 1");
            var e0 = DrapeEntry(nodeId, partKey, renderer, true, out var part, out fail);
            if (e0 == null) return fail;
            fail = UndressBusy(part, nodeId);
            if (fail != null) return fail;
            var inst = part.Instance(nodeId, e0.Key);
            var p2v = part.ParticleOfVertex(nodeId, e0.Key);
            if (inst == null || p2v == null) return OpResult.Unavailable("the cloth instance of " + e0.Part + " " + e0.Renderer + " is not built", "part", "NotBuilt");
            var x = new Vector3[inst.Particles];
            int got = part.WorldNow(nodeId, e0.Key, x);
            var verts = new List<int>();
            var amounts = new List<float>();
            int n = Math.Min(e0.Vertices, p2v.Length);
            for (int v = 0; v < n; v++)
            {
                int pi = p2v[v];
                if (pi < 0 || pi >= got) continue;
                float wmax = 0f;
                foreach (var pt in points) wmax = Math.Max(wmax, HS2Next.ClothKernel.ClothBrush.Falloff(Vector3.Distance(x[pi], pt), radius));
                if (wmax <= 0f) continue;
                verts.Add(v);
                amounts.Add(wmax * strength);
            }
            if (verts.Count == 0)
            {
                var none = OpResult.NothingToDo();
                none.Value = 0;
                return none;
            }
            var block = ClothBlock(nodeId).Clone();
            var e = block.Find(e0.Key);
            var d = ClothDefinitionOf(e, out fail);
            if (d == null) return fail;
            int painted = ClothWeakSpots.Paint(d, verts, amounts, raise);
            if (painted == 0)
            {
                var same = OpResult.NothingToDo();
                same.Value = 0;
                return same;
            }
            ClothEdits.StoreDefinition(e, d, ClothRes);
            var r = ClothCommit(nodeId, block, Labels.ClothWeakSpots, o);
            if (r.Ok) r.Value = painted;
            return r;
        }
    }
}
