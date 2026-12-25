// StudioOps, the drape tools: what the drape commands, the drape tool and the Drape panel do to a character's cloth, so all of them work with the bridge off.
// The split with the cloth part is 7.1's: what lasts is an edit of a cloth block, one history entry each. Operations that are block edits only (freeze all and
// thaw all, the flaps restored, the body masks, a store row applied, a button or seam added or removed, double-sided, the layers, mend all, «Make cloth») change a
// copy of the character's block with the rules of ClothEdits and ClothValues, put changed blobs into the scene's resources first and hand the copy to one
// ClothEditCommand. What needs the built character the part computes and the operation stores: the inner flaps (the part classifies the triangles from the field
// of the request's pose, the operation writes them as the definition's removed triangles, «Inner flaps») and the re-painted weights (the part makes the new
// drape, the operation stores it, «Weights»). A drape session (a drag, a stroke) and a re-settle are runs of the part: they keep the inputs of the frame they are
// asked in, solve over frames and end in one entry the part makes with the options given here (the session's label is its mode's: «Drag», «Freeze», «Pin»,
// «Push», «Smooth», «Restore»; a re-settle's «Drape»); a cancel ends them without an entry. A field bake, a cancel, a store read and an inspection make none.
// A request is checked first; a refusal stores nothing and answers:
//   not_found    a node, a part the character does not wear, a renderer, a store row, a seam, nothing to act on, a reference garment (cloth.referenceMissing)
//   wrong_kind   a node that is no character
//   bad_args     a part key, a mode, a tool, a source or a state that is not one; a renderer to name; a live garment; a limit (cloth.limit); too many flaps
//                (cloth.flapsTooMany); a store row of another garment (cloth.defMismatch)
//   unavailable  a character or a cloth instance that is not built; a store that cannot be read or written; a run that was cancelled ("cancelled: ...")
//   busy         a drape session, a settle or a re-settle of the character running (cloth.busyTool; cloth.cancel or an undo stops it), as every edit
// Options: Record None applies without an entry; an open transaction takes the edit as a step; a session's options go to its commit. Never hold a block
// across an edit, an undo or a rebuild: read it again.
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
    /// <summary>One worn skinned renderer as the Drape panel lists it.</summary>
    public sealed class DrapeGarmentRow
    {
        public string Part, Renderer, Ref;
        public int Category, Vertices;
        public ClothGarmentKey Key;
        /// <summary><see cref="StudioOps.DrapeStateNotCloth"/>, cloth, live, hidden or unreadable.</summary>
        public string State;
        /// <summary>For a mesh that cannot be read, the refusal's sentence (the row's tooltip); else null.</summary>
        public string Why;
        /// <summary>The instance built now, or null.</summary>
        public ClothInstanceRow Instance;
    }

    /// <summary>One garment as cloth.inspect reads it.</summary>
    public sealed class DrapeInspectRow
    {
        /// <summary>The character node, the part key and the renderer.</summary>
        public string Key, Part, Renderer;
        /// <summary>Particles frozen and pinned (as the solve sees them now); null while the instance is not built.</summary>
        public int? Frozen, Pinned;
        /// <summary>The definition's removed triangles; its seams and its buttons; the seams broken now.</summary>
        public int RemovedTriangles, Seams, Buttons, Broken;
        public bool DoubleSided, AvoidOthers;
        /// <summary>Null when the drape holds no re-painted weights.</summary>
        public DrapeWeightsRow Weights;
    }

    /// <summary>The re-painted weights of a drape: the source they came from (null when not known in this run of the app: a loaded drape; later edits of the
    /// garment that keep the weights keep the source) and the bones added.</summary>
    public sealed class DrapeWeightsRow
    {
        public string Source;
        public int AddedBones;
    }

    /// <summary>What cloth.inspect reads of one character (or, with no character named, the rows of every character with cloth and nothing else).</summary>
    public sealed class DrapeInspect
    {
        public DrapeSessionInfo Session;
        public DrapeFieldInfo Field;
        public readonly List<DrapeInspectRow> Rows = new List<DrapeInspectRow>();
        /// <summary>The block's switches (a copy); null with no character named.</summary>
        public ClothMaskSet Masks;
        public DrapeCoverage Coverage;
        /// <summary>The scene's resettleAuto.</summary>
        public bool ResettleAuto;
        public DrapeResettleInfo Last;
    }

    /// <summary>cloth.flaps' result: the triangles removed now and the garment's triangles.</summary>
    public sealed class DrapeFlapsResult
    {
        public ClothGarmentKey Key;
        public int Removed, Triangles;
    }

    /// <summary>cloth.def.apply's result: whether the entry changed, and the definition's resource name it holds now (null: the defaults).</summary>
    public sealed class DrapeApplyResult
    {
        public bool Applied;
        public string Def;
    }

    /// <summary>«Make cloth»: the instances made or kept, the field requested for the pose now, the flap removals started.</summary>
    public sealed class DrapeMakeResult
    {
        public List<ClothUsedRow> Used = new List<ClothUsedRow>();
        public ClothRun Field;
        public readonly List<DrapePending> Flaps = new List<DrapePending>();
    }

    /// <summary>An operation that ends in a later frame (the flaps wait for the field) or at once; its final result when done.</summary>
    public sealed class DrapePending
    {
        List<Action<DrapePending>> waiting;

        public bool Done { get; private set; }
        /// <summary>The operation's result: an error, or Ok with its Value.</summary>
        public OpResult Result { get; private set; }

        /// <summary>Runs <paramref name="then"/> once when done (at once when already done), on the main thread.</summary>
        public void WhenDone(Action<DrapePending> then)
        {
            if (then == null) return;
            if (Done) { Call(then); return; }
            (waiting ??= new List<Action<DrapePending>>()).Add(then);
        }

        internal static DrapePending Of(OpResult r)
        {
            var p = new DrapePending();
            p.Finish(r);
            return p;
        }

        internal void Finish(OpResult r)
        {
            if (Done) return;
            Result = r;
            Done = true;
            var w = waiting;
            waiting = null;
            if (w == null) return;
            foreach (var a in w) Call(a);
        }

        void Call(Action<DrapePending> a)
        {
            try { a(this); }
            catch (Exception e) { Debug.LogWarning("cloth: a drape operation's callback threw: " + e); }
        }
    }

    public sealed partial class StudioOps
    {
        // ------------------------------------------------------------ names and limits

        /// <summary>The garment states of the panel's rows.</summary>
        public const string DrapeStateNotCloth = "notCloth", DrapeStateCloth = "cloth", DrapeStateLive = "live", DrapeStateHidden = "hidden", DrapeStateUnreadable = "unreadable";
        /// <summary>What cloth.cancel stops.</summary>
        public const string DrapeCancelField = "field", DrapeCancelSession = "session", DrapeCancelSettle = "settle";
        /// <summary>cloth.flaps' operations.</summary>
        public const string DrapeFlapsRemove = "remove", DrapeFlapsRestore = "restore";
        /// <summary>cloth.weights' sources.</summary>
        public const string DrapeWeightsOriginal = "original", DrapeWeightsBody = "body", DrapeWeightsTop = "top", DrapeWeightsBottom = "bottom";
        public static readonly string[] DrapeWeightSources = { DrapeWeightsOriginal, DrapeWeightsBody, DrapeWeightsTop, DrapeWeightsBottom };
        public static readonly string[] DrapeCancelWhat = { DrapeCancelField, DrapeCancelSession, DrapeCancelSettle };

        /// <summary>The radius of a grab or a brush, units.</summary>
        public const float DrapeRadius = 0.4f, DrapeRadiusMin = 0.01f, DrapeRadiusMax = 0.8f;
        /// <summary>A drag's strength (0-1) and a stroke's (0.05-1).</summary>
        public const float DrapeDragStrength = 0.8f, DrapeStrokeStrength = 0.35f, DrapeStrokeStrengthMin = 0.05f;
        /// <summary>A command's steps after each point (1-120).</summary>
        public const int DrapeStepsPer = 4, DrapeStepsPerMax = 120;
        /// <summary>A push or pull of a command: units per point (times the weight and the strength), above 0 and at most 0.1. The default is the tool's
        /// rate over 1/60 s (0.3 units a second since the 7.2 trial), so a command point and a tool frame agree.</summary>
        public const float DrapeAmount = HS2Next.ClothKernel.ClothBrush.PushAmount, DrapeAmountMax = 0.1f;
        /// <summary>The points of a drag's path and of a stroke.</summary>
        public const int DrapePathMax = 256, DrapePointsMax = 1024;
        /// <summary>A flap removal over this share of the garment's triangles warns (it is not refused).</summary>
        public const double DrapeFlapsWarnShare = 1.0 / 3.0;

        /// <summary>The history label of a session's mode (drag «Drag»; freeze and thaw «Freeze»; pin and unpin «Pin»; push and pull «Push»; smooth; restore).</summary>
        public static string DrapeLabel(string mode)
        {
            switch (mode)
            {
                case DrapeModes.Drag: return Labels.ClothDrag;
                case DrapeModes.Freeze:
                case DrapeModes.Thaw: return Labels.ClothFreeze;
                case DrapeModes.Pin:
                case DrapeModes.Unpin: return Labels.ClothPin;
                case DrapeModes.Push:
                case DrapeModes.Pull: return Labels.ClothPush;
                case DrapeModes.Smooth: return Labels.ClothSmooth;
                case DrapeModes.Restore: return Labels.ClothRestore;
                case DrapeModes.Button: return Labels.ClothButton;
                default: return Labels.Cloth;
            }
        }

        /// <summary>The weight source a part takes when none is named: bottom for the bottom, the inner bottom, pantyhose, socks and shoes, top otherwise.</summary>
        public static string DrapeDefaultWeightSource(string partKey)
        {
            string c = ClothPartKeys.Canonical(partKey);
            switch (c)
            {
                case ClothPartKeys.ClothesPrefix + "bottom":
                case ClothPartKeys.ClothesPrefix + "innerBottom":
                case ClothPartKeys.ClothesPrefix + "pantyhose":
                case ClothPartKeys.ClothesPrefix + "socks":
                case ClothPartKeys.ClothesPrefix + "shoes":
                    return DrapeWeightsBottom;
                default: return DrapeWeightsTop;
            }
        }

        // ------------------------------------------------------------ busy

        static string DrapeBusyWhat(ClothBusy b)
        {
            switch (b)
            {
                case ClothBusy.Session: return "a drape";
                case ClothBusy.Relax: return "the rest after a drape";
                case ClothBusy.Settle: return "a settle";
                case ClothBusy.Resettle: return "a re-settle";
                default: return "nothing";
            }
        }

        /// <summary>
        /// busy (cloth.busyTool) while a drape session of the character runs, and with <paramref name="settles"/> a settle or a re-settle too; null when free. A follow
        /// (7.3) names what it follows: "cloth.busyTool: &lt;character&gt; follows &lt;target&gt;".
        /// </summary>
        OpResult DrapeBusy(ClothPart part, string nodeId, bool settles = true)
        {
            var b = part?.Busy(nodeId) ?? ClothBusy.None;
            if (b == ClothBusy.None) return null;
            if (!settles && (b == ClothBusy.Settle || b == ClothBusy.Resettle)) return null;
            var info = b == ClothBusy.Session || b == ClothBusy.Relax ? part.SessionOf(nodeId) : null;
            if (info != null && info.Mode == DrapeModes.Follow)
                return OpResult.Fail(CommandCodes.Busy, DrapeFindings.BusyTool + ": " + UndressCharaName(nodeId) + " follows " + UndressTargetText(info.Following)
                    + "; cloth.cancel or an undo stops it", "key");
            return OpResult.Fail(CommandCodes.Busy, DrapeFindings.BusyTool + ": " + DrapeBusyWhat(b) + " of character " + nodeId + " is running; cloth.cancel or an undo stops it", "key");
        }

        /// <summary>The guard of every edit of a character's cloth block while a drape session of it runs (its press, its points, its relax); a settle keeps 7.1's rule.</summary>
        OpResult ClothSessionBusy(string nodeId) => DrapeBusy(ClothPart, nodeId, false);

        // ------------------------------------------------------------ what every operation starts with

        /// <summary>
        /// The entry a drape operation acts on: the renderer named, else the part's only still cloth instance (bad_args listing the renderers when there are
        /// several). A live entry is refused; with <paramref name="needInstance"/> an entry whose instance is not built is unavailable.
        /// </summary>
        ClothPartEntry DrapeEntry(string nodeId, string partKey, string renderer, bool needInstance, out ClothPart part, out OpResult fail)
        {
            part = ClothChara(nodeId, out var st, out fail);
            if (part == null) return null;
            string canonical = ClothPartKeys.Canonical(partKey);
            if (canonical == null) { fail = ClothBadPart(partKey); return null; }
            if (ClothWorn(part, nodeId, out fail) == null) return null;
            var entries = ClothEntries(st.Cloth, nodeId, canonical, renderer, true);
            if (entries.Count == 0) { fail = ClothNoEntry(nodeId, canonical, renderer); return null; }
            var p = part;
            if (renderer == null && entries.Count > 1)
            {
                var still = entries.Where(e => !e.IsLive && p.Instance(nodeId, e.Key) != null).ToList();
                if (still.Count != 1)
                {
                    var names = (still.Count > 1 ? still : entries).Select(e => e.Renderer).ToList();
                    fail = OpResult.Fail(CommandCodes.BadArgs, canonical + " has " + names.Count + " cloth renderers: name one", "renderer", null, names);
                    return null;
                }
                entries = still;
            }
            var e0 = entries[0];
            if (e0.IsLive)
            {
                fail = OpResult.BadArgs("part", null, "a live garment is not draped by hand: set mode still first (" + e0.Part + " " + e0.Renderer + ")");
                return null;
            }
            if (needInstance && part.Instance(nodeId, e0.Key) == null)
            {
                fail = OpResult.Unavailable("the cloth instance of " + e0.Part + " " + e0.Renderer + " is not built (cloth.status says why)", "part", "NotBuilt");
                return null;
            }
            return e0;
        }

        // the entry's drape: read from its blob, or a new one of no offsets when it names none; null with a refusal when the blob is missing or does not read
        ClothDrape DrapeOf(ClothPartEntry e, out OpResult fail)
        {
            fail = null;
            if (e.Drape == null) return new ClothDrape(e.Vertices);
            var b = ClothRes?.Get(e.Drape);
            if (b == null) { fail = OpResult.Fail(CommandCodes.Internal, ClothFindings.BlobMissing + ": " + e.Drape + " is not in the scene"); return null; }
            if (!ClothBlobs.TryReadDrape(b, out var d, out string err)) { fail = OpResult.Fail(CommandCodes.Internal, ClothFindings.BlobCorrupt + ": " + err); return null; }
            return d;
        }

        static OpResult DrapeLimit(string arg, string range, string what) => OpResult.BadArgs(arg, range, ClothFindings.Limit + ": " + what);

        static OpResult DrapeRadiusCheck(float radius) =>
            radius >= DrapeRadiusMin && radius <= DrapeRadiusMax ? null : DrapeLimit("radius", "0.01-0.8", "radius is from 0.01 to 0.8 units");

        // a run that ended at once with an error, or Ok with the run as its value
        static OpResult DrapeStarted(DrapeRun run, string what)
        {
            if (run == null) return OpResult.Fail(CommandCodes.Internal, what + " did not start");
            if (run.Done && run.ErrorCode != null) return OpResult.Fail(run.ErrorCode, run.Error, "key");
            var r = OpResult.Success();
            r.Value = run;
            return r;
        }

        // ------------------------------------------------------------ reads

        /// <summary>The worn skinned renderers of a built character as the Drape panel lists them (Value = the <see cref="DrapeGarmentRow"/>s).</summary>
        public OpResult DrapeGarments(string nodeId)
        {
            var part = ClothChara(nodeId, out _, out var fail);
            if (part == null) return fail;
            var worn = ClothWorn(part, nodeId, out fail);
            if (worn == null) return fail;
            var rows = new List<DrapeGarmentRow>();
            foreach (var p in worn)
                foreach (var w in p.Renderers)
                {
                    var inst = part.Instance(nodeId, w.Key);
                    var row = new DrapeGarmentRow { Part = p.Part, Renderer = w.Renderer, Ref = p.Ref, Category = p.Category, Vertices = w.Vertices, Key = w.Key, Instance = inst };
                    if (!w.Readable) { row.State = DrapeStateUnreadable; row.Why = ClothInstance.UnreadableText(w.Renderer, p.Part, p.Ref); }
                    else if (part.IsHidden(nodeId, w)) row.State = DrapeStateHidden;
                    else if (inst == null) row.State = DrapeStateNotCloth;
                    else row.State = inst.Mode == ClothPartEntry.ModeLive ? DrapeStateLive : DrapeStateCloth;
                    rows.Add(row);
                }
            var r = OpResult.Success();
            r.Value = rows;
            return r;
        }

        /// <summary>
        /// cloth.inspect: the character's session, field, garments (of one part when given), masks, coverage and last re-settle; with no character, the garment rows of
        /// every character with cloth. Value = a <see cref="DrapeInspect"/>.
        /// </summary>
        public OpResult DrapeInspect(string nodeId = null, string partKey = null)
        {
            if (partKey != null && ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            var part = ClothPart;
            if (part == null) return OpResult.Unsupported("this runtime has no cloth");
            var x = new DrapeInspect { ResettleAuto = ClothValues.Scene(Model.Cloth).ResettleAuto };
            rt.ApplyNow();
            if (nodeId != null)
            {
                if (ClothChara(nodeId, out var st, out var fail) == null) return fail;
                x.Session = part.SessionOf(nodeId);
                x.Field = part.DrapeField(nodeId, true);
                x.Masks = (st.Cloth.Masks ?? new ClothMaskSet()).Clone();
                x.Coverage = part.Coverage(nodeId) ?? new DrapeCoverage();
                x.Last = part.LastResettle(nodeId);
                DrapeRows(part, nodeId, st.Cloth, partKey, x.Rows);
            }
            else
            {
                foreach (var n in Model.PreOrder())
                    if (n.State is CharaNodeState cs && cs.Cloth != null && cs.Cloth.Parts.Count > 0) DrapeRows(part, n.Id, cs.Cloth, partKey, x.Rows);
            }
            var r = OpResult.Success();
            r.Value = x;
            return r;
        }

        void DrapeRows(ClothPart part, string nodeId, CharaCloth block, string partKey, List<DrapeInspectRow> into)
        {
            foreach (var e in block.AppliedParts())
            {
                if (partKey != null && !ClothPartKeys.Same(e.Part, partKey)) continue;
                var row = new DrapeInspectRow { Key = nodeId, Part = e.Part, Renderer = e.Renderer, Broken = e.Broken.Count };
                var d = ClothEdits.DefinitionOf(e, ClothRes, out _);
                if (d != null)
                {
                    row.RemovedTriangles = d.RemovedCount;
                    foreach (var s in d.AppliedSeams()) { if (s.Kind == ClothSeam.KindButton || s.Kind == ClothSeam.KindFastened) row.Buttons++; else row.Seams++; }
                }
                var v = ClothValues.Part(e.Values, d?.Values, d?.Layer, e.Part);
                row.DoubleSided = v.DoubleSided;
                row.AvoidOthers = v.AvoidOthers;
                var drape = e.Drape == null ? null : DrapeOf(e, out _);
                if (drape != null && drape.HasWeights)
                {
                    row.Weights = new DrapeWeightsRow { Source = part.WeightSourceOf(e.Drape), AddedBones = drape.AddedBones.Count };
                }
                var inst = part.Instance(nodeId, e.Key);
                if (inst != null)
                {
                    var frozen = new bool[inst.Particles];
                    var mult = new byte[inst.Particles];
                    int n = part.ReadParticles(nodeId, e.Key, null, frozen, mult);
                    int f = 0, p = 0;
                    for (int i = 0; i < n && i < frozen.Length; i++)
                    {
                        if (frozen[i]) f++;
                        if (mult[i] == 0) p++;
                    }
                    row.Frozen = f;
                    row.Pinned = p;
                    row.Broken = part.BrokenNow(nodeId, e.Key).Count;
                }
                into.Add(row);
            }
        }

        // ------------------------------------------------------------ the session (cloth.drag, cloth.stroke; the tool)

        /// <summary>
        /// cloth.drag: a session on the garment that grabs the particle nearest to <paramref name="at"/> (with the particles within <paramref name="radius"/>, less and
        /// less) and moves the grab's target along <paramref name="path"/>, <paramref name="stepsPer"/> steps after each point, without gravity; then the relax (when
        /// <paramref name="relax"/>), then the commit: one entry «Drag». Value = the <see cref="DrapeRun"/>; its Session holds the reply's numbers when it is done.
        /// </summary>
        public OpResult DrapeDrag(string nodeId, string partKey, string renderer, Vector3 at, IList<Vector3> path, float radius = DrapeRadius, float strength = DrapeDragStrength,
            int stepsPer = DrapeStepsPer, bool relax = true, ExecuteOptions o = default)
        {
            if (path == null || path.Count == 0) return OpResult.BadArgs("path", "1 to " + DrapePathMax + " points", "path needs at least one point");
            if (path.Count > DrapePathMax) return DrapeLimit("path", "1-" + DrapePathMax, "a path has at most " + DrapePathMax + " points, not " + path.Count);
            var fail = DrapeRadiusCheck(radius);
            if (fail != null) return fail;
            if (!(strength >= 0f && strength <= 1f)) return DrapeLimit("strength", "0-1", "a drag's strength is from 0 to 1");
            if (stepsPer < 1 || stepsPer > DrapeStepsPerMax) return DrapeLimit("stepsPer", "1-" + DrapeStepsPerMax, "stepsPer is from 1 to " + DrapeStepsPerMax);
            var e = DrapeEntry(nodeId, partKey, renderer, true, out var part, out fail);
            if (e == null) return fail;
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            var b = new DrapeBegin { Mode = DrapeModes.Drag, Radius = radius, Strength = strength, At = at, Points = path.ToList(), StepsPer = stepsPer, Relax = relax };
            return DrapeStarted(part.BeginSession(nodeId, e.Key, b, Labelled(o, Labels.ClothDrag)), "the drag");
        }

        /// <summary>
        /// cloth.stroke: a session that runs the brush <paramref name="tool"/> (freeze, thaw, pin, unpin, push, pull, smooth, restore) at each of
        /// <paramref name="points"/> (a brush centre at its nearest particle). <paramref name="from"/>: the eye of "front only" (freeze, thaw, pin, unpin); null: off.
        /// <paramref name="amount"/> (push, pull): units per point; <paramref name="relax"/> (push, pull, smooth, restore): the rest after the stroke. A stroke solves no step
        /// (the brush moves the particles); its end runs the contact passes, the re-take and the relax. One entry with the tool's label. Value = the <see cref="DrapeRun"/>.
        /// </summary>
        public OpResult DrapeStroke(string nodeId, string partKey, string renderer, string tool, IList<Vector3> points, float radius = DrapeRadius, float strength = DrapeStrokeStrength,
            Vector3? from = null, float amount = DrapeAmount, bool relax = true, ExecuteOptions o = default)
        {
            if (tool == null || Array.IndexOf(DrapeModes.Strokes, tool) < 0) return OpResult.BadArgs("tool", string.Join(", ", DrapeModes.Strokes));
            if (points == null || points.Count == 0) return OpResult.BadArgs("points", "1 to " + DrapePointsMax + " points", "a stroke needs at least one point");
            if (points.Count > DrapePointsMax) return DrapeLimit("points", "1-" + DrapePointsMax, "a stroke has at most " + DrapePointsMax + " points, not " + points.Count);
            var fail = DrapeRadiusCheck(radius);
            if (fail != null) return fail;
            if (!(strength >= DrapeStrokeStrengthMin && strength <= 1f)) return DrapeLimit("strength", "0.05-1", "a stroke's strength is from 0.05 to 1");
            if (!(amount > 0f && amount <= DrapeAmountMax)) return DrapeLimit("amount", "above 0, at most " + DrapeAmountMax.ToString(CultureInfo.InvariantCulture), "amount is above 0 and at most 0.1 units");
            var e = DrapeEntry(nodeId, partKey, renderer, true, out var part, out fail);
            if (e == null) return fail;
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            var b = new DrapeBegin
            {
                Mode = tool, Radius = radius, Strength = strength, Points = points.ToList(), Amount = amount, Relax = relax,
                Eye = tool == DrapeModes.Freeze || tool == DrapeModes.Thaw || tool == DrapeModes.Pin || tool == DrapeModes.Unpin ? from : null,
            };
            return DrapeStarted(part.BeginSession(nodeId, e.Key, b, Labelled(o, DrapeLabel(tool))), "the stroke");
        }

        /// <summary>
        /// The drape tool's press: an interactive session (<see cref="DrapeBegin.Points"/> null) on a still cloth instance with a ready field. A relax of the
        /// character still running is committed first (its own entry). Its commit after <see cref="DrapeRelease"/> is one entry with the mode's label. Value = the
        /// <see cref="DrapeRun"/>.
        /// </summary>
        public OpResult DrapePress(string nodeId, ClothGarmentKey key, DrapeBegin b, ExecuteOptions o = default)
        {
            if (b == null || b.Mode == null || Array.IndexOf(DrapeModes.All, b.Mode) < 0) return OpResult.BadArgs("mode", string.Join(", ", DrapeModes.All));
            if (b.Mode == DrapeModes.Button) return OpResult.BadArgs("mode", null, "a button is made by DrapeButtonAdd, not by a press");
            if (b.Points != null) return OpResult.BadArgs("points", null, "the tool's session takes its points as the pointer moves");
            var fail = DrapeRadiusCheck(b.Radius);
            if (fail != null) return fail;
            float min = b.Mode == DrapeModes.Drag ? 0f : DrapeStrokeStrengthMin;
            if (!(b.Strength >= min && b.Strength <= 1f)) return DrapeLimit("strength", min.ToString(CultureInfo.InvariantCulture) + "-1", "the strength is from " + min.ToString(CultureInfo.InvariantCulture) + " to 1");
            var part = ClothChara(nodeId, out _, out fail);
            if (part == null) return fail;
            var inst = part.Instance(nodeId, key);
            if (inst == null) return OpResult.Unavailable("the cloth instance of " + key.Part + " " + key.Renderer + " is not built", "key", "NotBuilt");
            if (inst.Mode == ClothPartEntry.ModeLive) return OpResult.BadArgs("key", null, "a live garment is not draped by hand");
            var busy = part.Busy(nodeId);
            if (busy != ClothBusy.None && busy != ClothBusy.Relax) return DrapeBusy(part, nodeId);
            return DrapeStarted(part.BeginSession(nodeId, key, b, Labelled(o, DrapeLabel(b.Mode))), "the drape");
        }

        /// <summary>The tool's drag target now (world); false when no interactive drag runs.</summary>
        public bool DrapeMove(string nodeId, Vector3 target) => ClothPart?.SessionMove(nodeId, target) ?? false;

        /// <summary>The tool's brush point now (the pick on the target, world) with the frame's real time; false when no interactive stroke runs.</summary>
        public bool DrapePoint(string nodeId, Vector3 point, float dt) => ClothPart?.SessionPoint(nodeId, point, dt) ?? false;

        /// <summary>The tool's release: with <paramref name="relax"/> the relax runs and the commit follows; without, the commit is now. False when none runs.</summary>
        public bool DrapeRelease(string nodeId, bool relax) => ClothPart?.SessionRelease(nodeId, relax) ?? false;

        /// <summary>
        /// cloth.cancel: stops the character's field bake, drape session or settle (a re-settle included) without an entry. Value = how many ran (0 when none). An
        /// automatic follow (7.3) cancelled this way waits until its targets have moved again and then stood still (the warning cloth.followSuspended says so).
        /// </summary>
        public OpResult DrapeCancel(string nodeId, string what)
        {
            if (what == null || Array.IndexOf(DrapeCancelWhat, what) < 0) return OpResult.BadArgs("what", string.Join(", ", DrapeCancelWhat));
            var part = ClothChara(nodeId, out _, out var fail);
            if (part == null) return fail;
            var info = what == DrapeCancelSession ? part.SessionOf(nodeId) : null;
            int n = what == DrapeCancelField ? part.CancelField(nodeId) : what == DrapeCancelSession ? part.CancelSession(nodeId) : part.CancelSettle(nodeId, null);
            var r = OpResult.Success();
            if (n > 0 && info != null && info.Mode == DrapeModes.Follow && info.Automatic)
                r.Warnings.Add(ClothFindings.FollowSuspended + ": the cloth of " + UndressCharaName(nodeId) + " follows " + UndressTargetText(info.Following)
                    + " again once it has moved and stood still");
            r.Value = n;
            return r;
        }

        // ------------------------------------------------------------ freeze all, flaps, weights

        /// <summary>
        /// cloth.freeze (the panel's «Freeze all» / «Thaw all», one entry «Freeze»): with <paramref name="all"/> every free particle (not pinned) is frozen where it
        /// is; without, every frozen one thaws. Value = the particles frozen after it.
        /// </summary>
        public OpResult DrapeFreeze(string nodeId, string partKey, string renderer, bool all, ExecuteOptions o = default)
        {
            var e0 = DrapeEntry(nodeId, partKey, renderer, true, out var part, out var fail);
            if (e0 == null) return fail;
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            var inst = part.Instance(nodeId, e0.Key);
            var map = part.ParticleOfVertex(nodeId, e0.Key);
            var mult = new byte[inst.Particles];
            part.ReadParticles(nodeId, e0.Key, null, null, mult);
            var block = ClothBlock(nodeId).Clone();
            var e = block.Find(e0.Key);
            var d = DrapeOf(e, out fail);
            if (d == null) return fail;
            int changed;
            if (all)
            {
                var free = new List<int>();
                for (int v = 0; map != null && v < map.Length; v++)
                {
                    int p = map[v];
                    if (p >= 0 && p < mult.Length && mult[p] != 0) free.Add(v);
                }
                changed = ClothEdits.SetFrozen(d, free, true);
            }
            else changed = ClothEdits.ThawAll(d);
            OpResult r;
            if (changed == 0) r = OpResult.NothingToDo();
            else
            {
                part.StoreDrape(e, d, ClothRes);
                r = ClothCommit(nodeId, block, Labels.ClothFreeze, o);
            }
            if (r.Ok) r.Value = DrapeFrozenParticles(map, d);
            return r;
        }

        static int DrapeFrozenParticles(int[] map, ClothDrape d)
        {
            if (map == null || d.Frozen == null) return 0;
            var set = new HashSet<int>();
            for (int v = 0; v < map.Length && v < d.Frozen.Length; v++) if (d.Frozen[v]) set.Add(map[v]);
            return set.Count;
        }

        /// <summary>
        /// cloth.flaps: «Remove inner flaps» (the part classifies them from the field of the request's pose, then one entry «Inner flaps» writes them as the
        /// definition's removed triangles) or «Restore all faces» (the removed triangles cleared, «Inner flaps»). Value = a <see cref="DrapePending"/> whose result's
        /// Value is a <see cref="DrapeFlapsResult"/>; a removal ends when the field is ready.
        /// </summary>
        public OpResult DrapeFlaps(string nodeId, string partKey, string renderer, string op, ExecuteOptions o = default)
        {
            if (op != DrapeFlapsRemove && op != DrapeFlapsRestore) return OpResult.BadArgs("op", DrapeFlapsRemove + " or " + DrapeFlapsRestore);
            var e0 = DrapeEntry(nodeId, partKey, renderer, op == DrapeFlapsRemove, out var part, out var fail);
            if (e0 == null) return fail;
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            o = Labelled(o, Labels.ClothFlaps);
            var r = OpResult.Success();
            if (op == DrapeFlapsRestore)
            {
                var done = DrapeFlapsCommit(nodeId, e0.Key, null, 0, o);
                if (!done.Ok) return done;
                r.Value = DrapePending.Of(done);
                return r;
            }
            var run = part.Flaps(nodeId, e0.Key);
            var started = DrapeStarted(run, "the flap removal");
            if (!started.Ok) return started;
            var pending = new DrapePending();
            var key = e0.Key;
            run.WhenDone(x =>
            {
                OpResult end;
                try
                {
                    if (x.ErrorCode != null) end = OpResult.Fail(x.ErrorCode, x.Error, "key");
                    else if (x.Flaps == null) end = OpResult.Fail(CommandCodes.Internal, "the flap removal gave no result");
                    else if (x.Flaps.TooMany)
                        end = OpResult.BadArgs("op", null, DrapeFindings.FlapsTooMany + ": " + Math.Round(x.Flaps.Share * 100.0).ToString(CultureInfo.InvariantCulture) + " % of the "
                            + x.Flaps.Triangles + " triangles of " + key.Renderer + " would go (more than 75 %); nothing is removed");
                    else end = DrapeFlapsCommit(nodeId, key, x.Flaps.Removed, x.Flaps.Triangles, o);
                }
                catch (Exception ex)
                {
                    // the pending must finish on every path, else its waiters (the deferred reply, the panels) never hear back
                    Debug.LogWarning("cloth: the flap removal's commit threw: " + ex);
                    end = OpResult.Fail(CommandCodes.Internal, ex.GetType().Name + ": " + ex.Message);
                }
                pending.Finish(end);
            });
            r.Value = pending;
            return r;
        }

        // writes the removed triangles (null: none) into the entry's definition, one entry «Inner flaps»
        OpResult DrapeFlapsCommit(string nodeId, ClothGarmentKey key, bool[] removed, int triangles, ExecuteOptions o)
        {
            var block = ClothBlock(nodeId)?.Clone();
            var e = block?.Find(key);
            if (e == null) return OpResult.NotFound("character " + nodeId + " has no cloth on " + key.Part + " renderer \"" + key.Renderer + "\" any more", "part");
            var d = ClothDefinitionOf(e, out var fail);
            if (d == null) return fail;
            if (removed == null && d.Removed != null) triangles = d.Removed.Length;
            bool same = removed == null ? d.RemovedAreDefault : d.Removed != null && d.Removed.SequenceEqual(removed);
            int count = ClothEdits.SetRemoved(d, removed);
            OpResult r;
            if (same) r = OpResult.NothingToDo();
            else
            {
                ClothEdits.StoreDefinition(e, d, ClothRes);
                r = ClothCommit(nodeId, block, Labels.ClothFlaps, o);
            }
            if (!r.Ok) return r;
            if (triangles > 0 && count > triangles * DrapeFlapsWarnShare) r.Warnings.Add("removed " + count + " of " + triangles + " triangles of " + key.Renderer);
            r.Value = new DrapeFlapsResult { Key = key, Removed = count, Triangles = triangles };
            return r;
        }

        /// <summary>
        /// cloth.weights: re-paints the garment's weights from <paramref name="source"/> (original, body, top, bottom; null: the part's default) keeping its shape at
        /// the pose now; one entry «Weights» with the new drape. Value = the <see cref="DrapeWeights"/>.
        /// </summary>
        public OpResult DrapeWeights(string nodeId, string partKey, string renderer, string source = null, ExecuteOptions o = default)
        {
            if (source != null && Array.IndexOf(DrapeWeightSources, source) < 0) return OpResult.BadArgs("source", string.Join(", ", DrapeWeightSources));
            var e0 = DrapeEntry(nodeId, partKey, renderer, true, out var part, out var fail);
            if (e0 == null) return fail;
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            source = source ?? DrapeDefaultWeightSource(e0.Part);
            var w = part.RepaintWeights(nodeId, e0.Key, source, out string code, out string error);
            if (w == null) return OpResult.Fail(code ?? CommandCodes.Internal, error ?? "the re-paint gave no result", code == CommandCodes.BadArgs || code == CommandCodes.NotFound ? "source" : "key");
            if (w.Drape == null || w.Drape.Vertices != e0.Vertices) return OpResult.Fail(CommandCodes.Internal, "the re-paint gave a drape of another vertex count");
            var block = ClothBlock(nodeId).Clone();
            var e = block.Find(e0.Key);
            ClothEdits.StoreDrape(e, w.Drape, ClothRes);
            var r = e.Drape == e0.Drape ? OpResult.NothingToDo() : ClothCommit(nodeId, block, Labels.ClothWeights, o);
            if (!r.Ok) return r;
            if (e.Drape != null) part.NoteWeightSource(e.Drape, w.Source ?? source);
            if (w.Dropped > 0) r.Warnings.Add(DrapeFindings.WeightsDropped + ": " + w.Dropped + " influences of the source name bones the character does not have; they were dropped");
            r.Value = w;
            return r;
        }

        // ------------------------------------------------------------ masks, re-settle, store row

        /// <summary>
        /// cloth.masks: sets the character's body-mask switches (null leaves one; game, off, coverage) in one entry «Body masks». Value = the
        /// <see cref="DrapeCoverage"/> as it acts after the edit.
        /// </summary>
        public OpResult DrapeMasks(string nodeId, string upper, string lower, string bra, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            foreach (var (name, state) in new[] { (ClothMaskSet.UpperName, upper), (ClothMaskSet.LowerName, lower), (ClothMaskSet.BraName, bra) })
                if (state != null && !ClothMaskSet.IsState(state))
                    return OpResult.BadArgs(name, string.Join(", ", ClothMaskSet.States), ClothFindings.Range + ": " + name + " is " + string.Join(", ", ClothMaskSet.States) + ", not \"" + state + "\"");
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            var block = st.Cloth.Clone();
            string why = ClothEdits.SetMasks(block, upper, lower, bra, out bool changed);
            if (why != null) return ClothRefused("masks", why);
            var r = changed ? ClothCommit(nodeId, block, Labels.ClothMasks, o) : OpResult.NothingToDo();
            if (!r.Ok) return r;
            rt.ApplyNow();
            var cov = part.Coverage(nodeId) ?? new DrapeCoverage();
            if (cov.Upper.State == "unavailable" || cov.Lower.State == "unavailable" || cov.Bra.State == "unavailable")
                r.Warnings.Add(DrapeFindings.CoverageUnavailable + ": coverage needs the graphics device; the game's mask is used");
            r.Value = cov;
            return r;
        }

        /// <summary>
        /// cloth.resettle (the panel's «Re-settle»): the character's still instances (of the parts named; every one when null) settle again from their drapes at
        /// the pose now, without gravity, keeping pins, frozen particles, seams and buttons. <paramref name="steps"/> null: each instance's settleSteps. Its end is
        /// one entry «Drape». Value = the <see cref="ClothRun"/>.
        /// </summary>
        public OpResult DrapeResettle(string nodeId, IList<string> parts = null, int? steps = null, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (steps != null && (steps.Value < 1 || steps.Value > ClothValues.MaxSettleSteps))
                return DrapeLimit("steps", "1-" + ClothValues.MaxSettleSteps, "steps is from 1 to " + ClothValues.MaxSettleSteps);
            var canon = new List<string>();
            if (parts != null)
                foreach (var p in parts)
                {
                    string c = ClothPartKeys.Canonical(p);
                    if (c == null) return ClothBadPart(p, "parts");
                    if (!canon.Contains(c)) canon.Add(c);
                }
            if (ClothWorn(part, nodeId, out fail) == null) return fail;
            foreach (var c in canon)
                if (!st.Cloth.Parts.Any(e => ClothPartKeys.Same(e.Part, c))) return ClothNoEntry(nodeId, c, null);
            var keys = new List<ClothGarmentKey>();
            foreach (var e in ClothEntries(st.Cloth, nodeId, null, null, true))
            {
                if (parts != null && !canon.Any(c => ClothPartKeys.Same(c, e.Part))) continue;
                if (e.IsLive)
                {
                    if (parts != null) return OpResult.BadArgs("parts", null, "a live instance is not re-settled; set mode still first (" + e.Part + " " + e.Renderer + ")");
                    continue;
                }
                if (part.Instance(nodeId, e.Key) != null) keys.Add(e.Key);
            }
            if (keys.Count == 0) return OpResult.NotFound("character " + nodeId + " has no still cloth instance to re-settle", parts != null ? "parts" : "key");
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            var run = part.Resettle(nodeId, keys, steps, new ExecuteOptions { Record = o.Record, Source = o.Source, Label = Labels.ClothDrape, MergeKey = null });
            if (run == null) return OpResult.Fail(CommandCodes.Internal, "the re-settle did not start");
            if (run.Done && run.ErrorCode != null) return OpResult.Fail(run.ErrorCode, run.Error, "key");
            var r = OpResult.Success();
            r.Value = run;
            return r;
        }

        /// <summary>
        /// cloth.def.apply: puts store row <paramref name="no"/> on the garment when the row's key is the garment's (else bad_args cloth.defMismatch); one entry
        /// «Cloth». Value = a <see cref="DrapeApplyResult"/>.
        /// </summary>
        public OpResult DrapeDefApply(string nodeId, string partKey, string renderer, int no, ExecuteOptions o = default)
        {
            var e0 = DrapeEntry(nodeId, partKey, renderer, false, out var part, out var fail);
            if (e0 == null) return fail;
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            var findings = new FindingList();
            var store = ClothStore(findings, out fail);
            if (store == null) return fail;
            var block = ClothBlock(nodeId).Clone();
            var e = block.Find(e0.Key);
            var d = ClothEdits.ApplyStoreRow(e, store, no, ClothRes, out string why, findings);
            if (d == null)
            {
                if (why != null && why.StartsWith("no store row", StringComparison.Ordinal)) return OpResult.NotFound("no garment " + no + " in the store", "no");
                if (why != null && why.StartsWith(ClothFindings.DefMismatch, StringComparison.Ordinal)) return OpResult.BadArgs("no", null, why);
                return OpResult.Unavailable(why ?? "the store row cannot be read", "no", "StoreUnreadable");
            }
            bool applied = !string.Equals(e.Def, e0.Def, StringComparison.Ordinal);
            var r = applied ? ClothCommit(nodeId, block, Labels.Cloth, o) : OpResult.NothingToDo();
            if (!r.Ok) return r;
            ClothWarn(r, findings);
            r.Value = new DrapeApplyResult { Applied = applied, Def = e.Def };
            return r;
        }

        // ------------------------------------------------------------ the panel's other operations

        /// <summary>
        /// The panel's «Make cloth»: 7.1's use of the part (every readable worn renderer, or the one named) and, in the same entry «Cloth», the three body masks
        /// set to coverage when the character has none and avoidOthers on (when <paramref name="avoidOthers"/>). Then the field for the pose now is requested and,
        /// with <paramref name="removeFlaps"/>, every new instance whose definition removes no triangle gets its inner flaps removed when the field is ready (its own
        /// entry «Inner flaps»). Value = a <see cref="DrapeMakeResult"/>.
        /// </summary>
        public OpResult DrapeMakeCloth(string nodeId, string partKey, string renderer = null, bool removeFlaps = true, bool avoidOthers = true, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out _, out var fail);
            if (part == null) return fail;
            o = Labelled(o, Labels.Cloth);
            Transaction tx = null;
            if (o.Record == HistoryMode.Record)
            {
                tx = Session.Commands.BeginOrJoin(Labels.Cloth, o);
                if (!tx.IsOpen) return OpResult.From(tx.Failure ?? CommandResult.Error(CommandCodes.Busy, "the bus is busy"));
            }
            OpResult r;
            var made = new DrapeMakeResult();
            try
            {
                r = ClothUse(nodeId, partKey, renderer, true, ClothPartEntry.ModeStill, false, o);
                if (!r.Ok) return r;
                made.Used = (List<ClothUsedRow>)r.Value ?? new List<ClothUsedRow>();
                var block = ClothBlock(nodeId).Clone();
                bool changed = false;
                if (block.Masks == null || block.Masks.IsEmpty)
                {
                    ClothEdits.SetMasks(block, ClothMaskSet.Coverage, ClothMaskSet.Coverage, ClothMaskSet.Coverage, out bool mc);
                    changed |= mc;
                }
                if (avoidOthers)
                    foreach (var u in made.Used)
                    {
                        var e = block.Find(u.Key);
                        if (e == null) continue;
                        string why = ClothEdits.SetValues(e, new JObject { [ClothValues.AvoidOthers] = true }, out bool vc);
                        if (why != null) return ClothRefused("part", why);
                        changed |= vc;
                    }
                if (changed)
                {
                    var r2 = ClothCommit(nodeId, block, Labels.Cloth, o);
                    if (!r2.Ok) return r2;
                }
                if (tx != null)
                {
                    var c = tx.Commit();
                    tx = null;
                    if (c.Status == CommandStatus.Error) return OpResult.From(c);
                }
            }
            finally { tx?.Dispose(); }
            rt.ApplyNow();
            foreach (var u in made.Used) u.Instance = part.Instance(nodeId, u.Key);
            var field = ClothBake(nodeId);
            if (field.Ok) made.Field = field.Value as ClothRun;
            else r.Warnings.Add("the body field was not requested: " + field.Message);
            if (removeFlaps)
                foreach (var u in made.Used)
                {
                    if (u.Instance == null) continue;
                    var e = ClothBlock(nodeId)?.Find(u.Key);
                    var d = e == null ? null : ClothEdits.DefinitionOf(e, ClothRes, out _);
                    if (d == null || !d.RemovedAreDefault) continue;
                    var f = DrapeFlaps(nodeId, u.Part, u.Renderer, DrapeFlapsRemove, new ExecuteOptions { Record = o.Record, Source = o.Source });
                    if (f.Ok) made.Flaps.Add((DrapePending)f.Value);
                    else r.Warnings.Add("the inner flaps of " + u.Renderer + " were not removed: " + f.Message);
                }
            r.Value = made;
            return r;
        }

        /// <summary>
        /// The Button mode: adds a button (or with <paramref name="seam"/> a seam) between render vertices <paramref name="a"/> and <paramref name="b"/> of the
        /// garment, one entry «Button». Without <paramref name="fasten"/> its rest length is the distance in the reference shape (the drape's), so nothing
        /// moves; Value = (seams, broken) of the garment after it. With <paramref name="fasten"/> (a button, not a seam; the tool's plain Button press since
        /// the 7.2 trial) a session pulls the two points together within 2 x the garment's thickness (two grabs, the edit solve of spec 7.4a, the release's
        /// passes, the plastic re-take and the relax), then the button joins them at that distance (it breaks at its rest + 0.05 units): the drape and the
        /// button in one entry «Button»; when they cannot be brought together the session cancels (no entry, no button). Value = the
        /// <see cref="DrapeRun"/> (its Session holds the ends' distances); nothing to do when a seam or button joins them already.
        /// </summary>
        public OpResult DrapeButtonAdd(string nodeId, string partKey, string renderer, int a, int b, bool seam = false, ExecuteOptions o = default, bool fasten = false)
        {
            var e0 = DrapeEntry(nodeId, partKey, renderer, fasten, out var part, out var fail);
            if (e0 == null) return fail;
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            if (!fasten || seam)
                return ClothEditSeam(nodeId, e0.Part, a, b, ClothSeamAdd, ClothSeam.DefaultBreak, seam ? ClothSeamKindSeam : ClothSeamKindButton, e0.Renderer, Labelled(o, Labels.ClothButton));
            var d = ClothDefinitionOf(e0, out fail);
            if (d == null) return fail;
            int n = d.Key.Vertices;
            if (a < 0 || a >= n || b < 0 || b >= n || a == b) return OpResult.BadArgs(a < 0 || a >= n || a == b ? "a" : "b", "0-" + (n - 1), "a button joins two different vertices of the garment's " + n);
            if (ClothEdits.FindSeam(d, a, b) >= 0) return OpResult.NothingToDo();
            if (d.Seams.Count >= ClothLimits.MaxSeams) return DrapeLimit("a", null, "more than " + ClothLimits.MaxSeams + " seams");
            var begin = new DrapeBegin { Mode = DrapeModes.Button, Radius = DrapeRadius, Strength = 1f, VertexA = a, VertexB = b, StepsPer = DrapeStepsPer, Relax = true };
            return DrapeStarted(part.BeginSession(nodeId, e0.Key, begin, Labelled(o, Labels.ClothButton)), "the button");
        }

        /// <summary>The Button mode's right press: removes the seam or button between <paramref name="a"/> and <paramref name="b"/>, one entry «Button».</summary>
        public OpResult DrapeButtonRemove(string nodeId, string partKey, string renderer, int a, int b, ExecuteOptions o = default)
        {
            var e0 = DrapeEntry(nodeId, partKey, renderer, false, out var part, out var fail);
            if (e0 == null) return fail;
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            return ClothEditSeam(nodeId, e0.Part, a, b, ClothSeamRemove, ClothSeam.DefaultBreak, ClothSeamKindSeam, e0.Renderer, Labelled(o, Labels.ClothButton));
        }

        /// <summary>«Mend all»: every broken seam and button of the part's garments (every part's when null) holds again, one entry «Cloth». Value = how many were mended.</summary>
        public OpResult DrapeMendAll(string nodeId, string partKey = null, string renderer = null, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (partKey != null && ClothPartKeys.Canonical(partKey) == null) return ClothBadPart(partKey);
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            var block = st.Cloth.Clone();
            var entries = ClothEntries(block, nodeId, partKey, renderer, false);
            if (entries.Count == 0) return ClothNoEntry(nodeId, partKey, renderer);
            int mended = 0;
            foreach (var e in entries)
            {
                mended += e.Broken.Count;
                e.Broken.Clear();
            }
            var r = mended > 0 ? ClothCommit(nodeId, block, Labels.Cloth, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = mended;
            return r;
        }

        /// <summary>«Double-sided» on or off for the part's garments (one renderer when named), one entry «Double-sided».</summary>
        public OpResult DrapeDoubleSided(string nodeId, string partKey, string renderer, bool on, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out _, out var fail);
            if (part == null) return fail;
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            return ClothSet(nodeId, partKey, renderer, new JObject { [ClothValues.DoubleSided] = on }, ClothScopePart, Labelled(o, Labels.ClothDoubleSided));
        }

        /// <summary>
        /// The panel's Layers list: the character's cloth garments in the order given, inner first, take the layers 0, 1, 2, 3 (the fourth and later 3), one
        /// entry «Cloth». Value = how many garments' layer changed.
        /// </summary>
        public OpResult DrapeLayers(string nodeId, IList<ClothGarmentKey> innerFirst, ExecuteOptions o = default)
        {
            var part = ClothChara(nodeId, out var st, out var fail);
            if (part == null) return fail;
            if (innerFirst == null || innerFirst.Count == 0) return OpResult.BadArgs("garments", "the garments, inner first");
            fail = DrapeBusy(part, nodeId);
            if (fail != null) return fail;
            var block = st.Cloth.Clone();
            int changed = 0;
            for (int i = 0; i < innerFirst.Count; i++)
            {
                var e = block.Find(innerFirst[i]);
                if (e == null) return OpResult.NotFound("character " + nodeId + " has no cloth on " + innerFirst[i].Part + " renderer \"" + innerFirst[i].Renderer + "\"", "garments");
                string why = ClothEdits.SetValues(e, new JObject { [ClothValues.Layer] = Math.Min(i, 3) }, out bool c);
                if (why != null) return ClothRefused("garments", why);
                if (c) changed++;
            }
            var r = changed > 0 ? ClothCommit(nodeId, block, Labels.Cloth, o) : OpResult.NothingToDo();
            if (r.Ok) r.Value = changed;
            return r;
        }
    }
}
