// The cloth part's rows: what it answers about a built character (its worn parts, its instances, its field, its chains), a settle or a bake in progress,
// and a plugin's collider as the part takes it. The operations read these right after an edit and ApplyNow; nothing here changes a block.
using System;
using System.Collections.Generic;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>A part of a built character that can be cloth (its skinned renderers) or chains.</summary>
    public sealed class ClothWornPart
    {
        /// <summary>Canonical part key (ClothPartKeys.Canonical): clothes:top, hair:back, acc:&lt;id&gt;.</summary>
        public string Part;
        /// <summary>The item's ref ("illusion.hs2#205") and category, as the garment key takes them.</summary>
        public string Ref;
        public int Category;
        /// <summary>The part's DynamicBone chains (the chains the part owns).</summary>
        public int Chains;
        /// <summary>The worn skinned renderers of the part, ordinal by name (may be empty for a part that has chains only).</summary>
        public List<ClothWornRenderer> Renderers = new List<ClothWornRenderer>();
    }

    /// <summary>One worn skinned renderer of a part.</summary>
    public sealed class ClothWornRenderer
    {
        public string Renderer;
        /// <summary>The source mesh's vertex count.</summary>
        public int Vertices;
        /// <summary>The source mesh is readable (else cloth.meshUnreadable).</summary>
        public bool Readable;
        /// <summary>(part, renderer, ref, category, vertices).</summary>
        public ClothGarmentKey Key;
        /// <summary>The worn renderer itself (runtime only; not part of any reply).</summary>
        internal SkinnedMeshRenderer Smr;
    }

    /// <summary>A cloth instance as built now (cloth.status, cloth.use's reply, the Api's Instances).</summary>
    public sealed class ClothInstanceRow
    {
        public ClothGarmentKey Key;
        /// <summary>still or live.</summary>
        public string Mode;
        public int Particles;
        /// <summary>Constraint counts.</summary>
        public int Stretch, Bend, LongRange, Seams, Islands;
        /// <summary>Seams broken now; grabs acting now.</summary>
        public int Broken, Grabs;
        /// <summary>The layer as applied.</summary>
        public int Layer;
        /// <summary>The last settle reached its criterion (false before any).</summary>
        public bool Settled;
        public bool Settling;
        /// <summary>Null before the first settle.</summary>
        public ClothSettleResult LastSettle;
        /// <summary>"code: text" of this instance (cloth.meshUnreadable, cloth.drapeMismatch, cloth.meshChanged, ...).</summary>
        public List<string> Findings = new List<string>();
        // ---- 7.3 contract (C -> R): R fills these; no 7.1 / 7.2 reply prints them (CK0 0 changed)
        /// <summary>(7.3) The copy's render vertices now: n + added, twice that when double-sided (spec 8.11 step 4).</summary>
        public int Vertices;
        /// <summary>(7.3) Render vertices the tear log added (m - n); the tear log's operations; the pieces (spec 8.6) now.</summary>
        public int Added, TearOperations, Pieces;
    }

    /// <summary>The end of one instance's settle.</summary>
    public sealed class ClothSettleResult
    {
        public ClothGarmentKey Key;
        public int Steps;
        public bool Settled;
        public double Ms;
        public float MaxMove;
    }

    /// <summary>The character's body field (cloth.status's field, cloth.bake's reply).</summary>
    public sealed class ClothFieldInfo
    {
        /// <summary>none, baking or ready.</summary>
        public string State = "none";
        public float Voxel;
        public double Ms;
        /// <summary>Grid nodes and bytes.</summary>
        public long Nodes, Bytes;
    }

    /// <summary>A part's chains under the foundation (hair.status, hair.use's reply).</summary>
    public sealed class ClothChainRow
    {
        public string Part;
        public int Chains, Particles;
        /// <summary>False while an FK group (Hair, Skirt) switches it off.</summary>
        public bool Active;
    }

    /// <summary>A settle or a bake in progress.</summary>
    public sealed class ClothRun
    {
        List<Action<ClothRun>> waiting;

        public bool Done;
        /// <summary>Set when it was refused or cancelled (a CommandCodes code: busy, unavailable, ...); null when it ended.</summary>
        public string ErrorCode, Error;
        /// <summary>Settle: per instance, at its end.</summary>
        public List<ClothSettleResult> Results = new List<ClothSettleResult>();
        /// <summary>Bake: the field and whether it was cached already.</summary>
        public ClothFieldInfo Field;
        public bool Cached;

        /// <summary>Runs <paramref name="then"/> once when done (at once when already done), on the main thread.</summary>
        public void WhenDone(Action<ClothRun> then)
        {
            if (then == null) return;
            if (Done) { Call(then); return; }
            (waiting ??= new List<Action<ClothRun>>()).Add(then);
        }

        internal static ClothRun Failed(string code, string error) => new ClothRun { Done = true, ErrorCode = code, Error = error };

        /// <summary>Marks the run done and calls the waiting callbacks once.</summary>
        internal void Finish(string code = null, string error = null)
        {
            if (Done) return;
            ErrorCode = code;
            Error = error;
            Done = true;
            var w = waiting;
            waiting = null;
            if (w == null) return;
            foreach (var a in w) Call(a);
        }

        void Call(Action<ClothRun> a)
        {
            try { a(this); }
            catch (Exception e) { Debug.LogWarning("cloth: a run's callback threw: " + e); }
        }
    }

    /// <summary>A plugin's collider as the part takes it (the Api's ClothCollider maps onto it). One way: the cloth never moves it.</summary>
    public sealed class ClothExtraCollider
    {
        /// <summary>0 sphere, 1 capsule, 2 box.</summary>
        public int Shape;
        /// <summary>Null: Center, Axis and the box's axes are world; else in Follow's space, read at every solve.</summary>
        public Transform Follow;
        public Vector3 Center, Axis = Vector3.up, Size;
        /// <summary>Capsule: Length = distance between its two sphere centres, along Axis, centred on Center.</summary>
        public float Radius, Length;
        public float StaticFriction = 0.7f, KineticFriction = 0.6f;
    }

    // ------------------------------------------------------------ the drape tools (7.2): the rows the ops, the commands and the tool read

    /// <summary>The session modes (cloth.stroke's tools and the tool's modes; the opposite of a stroke is its own mode). Button: the Button mode's
    /// fastening (two points pulled together, then a button between them; begun by StudioOps.DrapeButtonAdd, never by a press or cloth.stroke).</summary>
    public static class DrapeModes
    {
        public const string Drag = "drag", Freeze = "freeze", Thaw = "thaw", Pin = "pin", Unpin = "unpin", Push = "push", Pull = "pull", Smooth = "smooth", Restore = "restore";
        public const string Button = "button";
        // ---- 7.3 contract (spec 6.1): the new session modes. Takeoff runs only through ClothPart.TakeOff (several instances, stage D); the others through
        // BeginSession. The tool presses Slide, Tear and Grab (StudioOps.DrapePress); Cut and Hole run as a scripted session at the tool's release.
        public const string Slide = "slide", TakeOff = "takeoff", Tear = "tear", Cut = "cut", Hole = "hole", Grab = "grab", Follow = "follow";
        /// <summary>cloth.stroke's tools, in its argument's order.</summary>
        public static readonly string[] Strokes = { Freeze, Thaw, Pin, Unpin, Push, Pull, Smooth, Restore };
        /// <summary>Every mode a session runs (7.3: + slide, takeoff, tear, cut, hole, grab, follow).</summary>
        public static readonly string[] All = { Drag, Freeze, Thaw, Pin, Unpin, Push, Pull, Smooth, Restore, Button, Slide, TakeOff, Tear, Cut, Hole, Grab, Follow };
        /// <summary>(7.3) The modes of spec 6.1, in its table's order.</summary>
        public static readonly string[] Undress = { Slide, TakeOff, Tear, Cut, Hole, Grab, Follow };

        /// <summary>True for a known mode.</summary>
        public static bool IsMode(string m) => m != null && Array.IndexOf(All, m) >= 0;
    }

    /// <summary>The finding words of 7.2, used in refusals, warnings and the runtime's findings.</summary>
    public static class DrapeFindings
    {
        /// <summary>A session, a settle or a re-settle of the character runs (busy).</summary>
        public const string BusyTool = "cloth.busyTool";
        /// <summary>The flap removal would take more than 75 % of the triangles (bad_args, with the share).</summary>
        public const string FlapsTooMany = "cloth.flapsTooMany";
        /// <summary>Coverage cannot make its texture (no graphics device): the switch acts as game (once per character).</summary>
        public const string CoverageUnavailable = "cloth.coverageUnavailable";
        /// <summary>A reference garment's catalogue row cannot be found (not_found).</summary>
        public const string ReferenceMissing = "cloth.referenceMissing";
        /// <summary>A re-paint dropped influences whose bone is not on the character (a warning with the count).</summary>
        public const string WeightsDropped = "cloth.weightsDropped";
    }

    /// <summary>What runs on a character now that makes its cloth busy.</summary>
    public enum ClothBusy
    {
        None = 0,
        /// <summary>A session whose press is held (UI) or whose scripted points still run (cloth.drag, cloth.stroke).</summary>
        Session = 1,
        /// <summary>A session in its relax after the release.</summary>
        Relax = 2,
        /// <summary>A settle («Let it fall», cloth.settle).</summary>
        Settle = 3,
        /// <summary>A re-settle (cloth.resettle, the button, the automatic one).</summary>
        Resettle = 4,
    }

    /// <summary>How a session begins (BeginSession). Points are world positions ({key, bone, offset} points resolved by the caller at the request).</summary>
    public sealed class DrapeBegin
    {
        /// <summary>One of <see cref="DrapeModes.All"/>.</summary>
        public string Mode;
        /// <summary>Units: the grab's radius (drag) or the brush's (strokes), 0.01-0.8.</summary>
        public float Radius = 0.4f;
        /// <summary>Drag 0-1 (compliance 10^(-7 + 6 (1 - s))); strokes 0.05-1.</summary>
        public float Strength;
        /// <summary>Freeze, thaw, pin, unpin: front only from this eye (the camera at the stroke's start); null = front only off.</summary>
        public Vector3? Eye;
        /// <summary>Drag: the grab's centre particle; -1: the free particle nearest to <see cref="At"/> where the garment is now.</summary>
        public int Centre = -1;
        /// <summary>Drag: the point the grab starts from (the hit point of a press, cloth.drag's at).</summary>
        public Vector3 At;
        /// <summary>Scripted: the drag's targets one after another, or the stroke's brush points. Null: an interactive session.</summary>
        public List<Vector3> Points;
        /// <summary>Scripted: the steps after each point (drag, smooth, restore; 1-120).</summary>
        public int StepsPer = 4;
        /// <summary>Scripted push / pull: units per point (times the falloff weight and the strength).</summary>
        public float Amount = 0.001f;
        /// <summary>Scripted: the relax after the last point (drag, smooth, restore); false commits at once with 0 relax steps.</summary>
        public bool Relax = true;
        /// <summary>Button: the two render vertices to fasten (the press's and the release's).</summary>
        public int VertexA = -1, VertexB = -1;
        /// <summary>A tool press (7.2 trial 2): the field ready within the pose tolerance of the press is taken as it is (ClothChara.Near); otherwise, as for every
        /// command, only the field of the press's pose digest, else a bake of it.</summary>
        public bool NearField;

        // ---- 7.3 contract (C -> R). Unset members keep 7.2's meaning for 7.2's modes (CK0: 7.2's sessions to the bit, OI2).

        /// <summary>(7.3) Slide: the opening's index in ClothPart.Openings; -1: a command's main opening (the first main opening in index order), a press's
        /// opening whose ring passes within 3 x <see cref="Radius"/> of <see cref="At"/>, else the main opening (spec 16.3). C resolves names and indices.
        /// Scripted when <see cref="By"/> or <see cref="To"/> is given, interactive (the tool) otherwise.</summary>
        public int Opening = -1;
        /// <summary>(7.3) Slide (scripted): units along the opening's axis, positive out of the body (spec 7.2 item 2); NaN when <see cref="To"/> is given.</summary>
        public float By = float.NaN;
        /// <summary>(7.3) Slide (scripted): a world point for the ring's centre (instead of <see cref="By"/>).</summary>
        public Vector3? To;
        /// <summary>(7.3) Slide: what is weakly held besides the ring (compliance 1e-3, spec 7.2 item 1). true: the whole garment (a main opening) or the opening's
        /// island with the islands attached to it (an opening of an island without a main); false: the ring alone; null: by the opening (the lead's rule 03:21
        /// item 7: main -> true, an island without a main -> true, any other -> false). The tool's Shift passes false.</summary>
        public bool? Whole;
        /// <summary>(7.3) Slide, follow: the stage length (spec 6.3), units (a command's 0.005-0.1).</summary>
        public float Stage = 0.05f;
        /// <summary>(7.3) A panel action (spec 7.2: «Off 5 cm» / «On 5 cm»): the session solves under ClothChara.ActionFrameMs (16 ms) a frame instead of
        /// cloth.toolFrameMs; the steps are the same.</summary>
        public bool Action;
        /// <summary>(7.3) Tear, cut, hole: the gap the two sides are moved apart by (units, 0-0.5); &lt; 0: the garment's tearOpen.</summary>
        public float Open = -1f;
        /// <summary>(7.3) Cut (line): a direction the cut sheet contains besides each segment (the tool: the view direction at the press; a command's normal);
        /// null: the surface normal at the first point (spec 8.4 item 1).</summary>
        public Vector3? Normal;
        /// <summary>(7.3) Tear, cut, hole: the operation's seed for 7.3a (spec 8.8); 0: 1 + the operation's index.</summary>
        public uint Seed;
        /// <summary>(7.3) Follow (cloth.grab.move): the grab's id; null: every grab of the character (cloth.follow).</summary>
        public string Grab;
        /// <summary>(7.3) Follow, grab.move: fixed steps (1-4800, a command's; repeatable); -1: spec 6.3's count (stages, then the hold).</summary>
        public int Steps = -1;
        /// <summary>(73f) Tear: «Quick tear» - the session places its own tears and holes from this record's seed (DrapeQuickTear.cs) and fills the record with
        /// what it made; scripted. Null for every other session.</summary>
        public DrapeQuickTear Quick;
    }

    /// <summary>
    /// (73f) A «Quick tear» click (StudioOps.UndressQuickTear): <see cref="Tears"/> open lines 0.5-1.2 units long and 1 or 2 holes of radius 0.12-0.25 units, placed at
    /// random from <see cref="Seed"/> on the garment's largest islands, on its outer surface, at least one mean edge from every boundary of the mesh as it stands; each
    /// is one operation of the tear log with the seed <see cref="Seed"/> + its index in the click; one entry «Quick tear» for all of them.
    /// </summary>
    public sealed partial class DrapeQuickTear
    {
        /// <summary>The click's seed (the button draws one; a test passes its own); operation k of the click carries Seed + k.</summary>
        public uint Seed;
        /// <summary>The tears and holes the click asks for (holes: 1 or 2, drawn from the seed when the session starts).</summary>
        public int TearsWanted = 3, HolesWanted;
        /// <summary>The tears and holes made; the ones for which no place passed (skipped, not replaced).</summary>
        public int Tears, Holes, Skipped;
        /// <summary>One row per tear or hole asked, in the click's order.</summary>
        public readonly List<DrapeQuickOp> Ops = new List<DrapeQuickOp>();
    }

    /// <summary>(73f) One tear or hole of a «Quick tear» click: what was asked, the tries and the place it took.</summary>
    public sealed partial class DrapeQuickOp
    {
        /// <summary>"tear" (kind brush in the log) or "hole".</summary>
        public string Kind;
        /// <summary>Its operation's seed (the click's + its index).</summary>
        public uint Seed;
        /// <summary>True when it was made (one operation of the log).</summary>
        public bool Made;
        /// <summary>Places drawn, and the ones walked or clipped (at most 8; the others failed the place's own terms).</summary>
        public int Places, Tries;
        /// <summary>A tear: its asked length and its line's length on the cloth; a hole: its radius (units).</summary>
        public float Length, OnCloth, Radius;
        /// <summary>The place (world, at the session's start shape): a tear's middle, a hole's centre.</summary>
        public Vector3 At;
        /// <summary>The line's points as given to the walk (a tear; world).</summary>
        public readonly List<Vector3> Points = new List<Vector3>();
        /// <summary>The made one's walk (a tear): stops for want of a value on its main touched island (0) and its main touched island.</summary>
        public int Lateral, MainIsland = -1;
        /// <summary>The made one's largest share of an island's particles cut off from the rest (at most 0.01) and the parts cut off (slivers).</summary>
        public float CutOff;
        public int CutOffParts;
        /// <summary>Why each walked try was drawn again, in order ("lateral 2", "cut off 3.10 %", "touched nothing", "refused: ...").</summary>
        public readonly List<string> Redrawn = new List<string>();
    }

    /// <summary>The end of a session (DrapeRun.Session, SessionEnded).</summary>
    public sealed class DrapeSessionResult
    {
        public ClothGarmentKey Key;
        public string Mode;
        /// <summary>Drag: the render vertex of the grab's centre (the particle's lowest render vertex); -1 for strokes.</summary>
        public int Centre = -1;
        /// <summary>Solve steps of the gesture (a drag's; 0 for every stroke, spec 7.4a), and of its relax.</summary>
        public int Steps, RelaxSteps;
        /// <summary>The release's contacts-only passes (spec 7.4a, DN6): free particles inside their contact distance before them, the passes run, and
        /// still inside after them (all 0 when the gesture moved nothing).</summary>
        public int ContactsBefore, ContactPasses, ContactsAfter;
        /// <summary>The release's contact references re-taken (P2c: particles still inside their contact distance after the passes keep their depth).</summary>
        public int ContactsRetaken;
        /// <summary>The particles the release's contacts-only passes moved (ascending; report only).</summary>
        public int[] PassesMoved = Array.Empty<int>();
        /// <summary>Push: the particles a push point left inside the contact distance after its projections' bound (summed over the points; spec 8.3).</summary>
        public int PushShort;
        /// <summary>Push: the particles in a crease of the body field (DN7: the field's gradient turned by more than 90 degrees between two of the
        /// brush's projections), ascending.</summary>
        public int[] PushCrease = Array.Empty<int>();
        /// <summary>The relax ended by 7.1's criterion (false at its cap, or with no relax).</summary>
        public bool Settled;
        /// <summary>Drag: the centre particle's distance from its start at the release (before the contacts-only passes), units.</summary>
        public float MovedAtRelease;
        /// <summary>Drag: the centre particle's distance from its start at the commit, units.</summary>
        public float Moved;
        /// <summary>Strokes: the distinct particles the brush touched (weight &gt; 0).</summary>
        public int Touched;
        /// <summary>True when the commit made the block's change (an entry unless Record None); false: cancelled, or nothing changed.</summary>
        public bool Committed;
        /// <summary>True when it ended by a cancel (no entry, the shape back).</summary>
        public bool Cancelled;
        /// <summary>Button: the two ends' distance at the start, at the release and at the commit (units), the gap they must come within (2 x the
        /// garment's thickness), and true when they came within it (else the session cancelled: no entry, no button).</summary>
        public float ButtonStart, ButtonAtRelease, ButtonEnd, ButtonGap;
        public bool ButtonClosed;

        // ---- 7.3 contract (R fills; C replies with them, spec 15.1)
        /// <summary>(7.3) Slide: the opening slid (its index); -1 otherwise.</summary>
        public int Opening = -1;
        /// <summary>(7.3) Slide: the ring stopped (spec 7.2 item 4) and the body part named at the ring's centre (a ragdoll part's name), else false and null.</summary>
        public bool Stuck;
        public string StuckAt;
        /// <summary>(7.3, the lead's 03:51 (3)) Slide: a waist's `by` was clamped at its path's end, the feet (cloth.slide's reply atEnd).</summary>
        public bool AtEnd;
        /// <summary>(7.3, the lead's 04:03 (3), ON9) Slide: the body parts the ring passed through (ragdoll part names nearest ring particles deeper than 0.15 for at
        /// least 3 consecutive steps), in the order first crossed, no duplicates, empty when none.</summary>
        public List<string> Crossed = new List<string>();
        /// <summary>(7.3) Slide: the steps after the release that finished the stages (the catch-up, spec 7.2 item 6; 0 for a command).</summary>
        public int CatchUpSteps;
        /// <summary>(7.3) Vertex splits made (a stretch tear inside drag, slide, follow, grab; the brush's splits), splits skipped (spec 8.2: neither end divides its fan).</summary>
        public int Splits, Skipped;
        /// <summary>(7.3) Tear, cut, hole: render vertices added, triangles clipped, triangles removed by this session.</summary>
        public int Added, Clipped, Removed;
        /// <summary>(7.3) Pieces of the garment after the session (spec 8.6).</summary>
        public int Pieces;
        /// <summary>(7.3) Follow, grab.move: the grabs moved; the largest distance of a grab's centre to its target at the end (units); the grab's id (grab.move)
        /// or the new grab's id (the tool's grab).</summary>
        public int Grabs;
        public float Reach;
        public string Grab;
        /// <summary>(7.3) The garment's tearLimit when it tore (Splits &gt; 0 on a tearable garment: drag, slide, follow, grab), else 0: C's warning cloth.tearLimit.</summary>
        public float TearLimit;
        /// <summary>(73f) «Quick tear»: the begin's record, filled with what the click made; null for every other session.</summary>
        public DrapeQuickTear Quick;
    }

    /// <summary>The flap classification of one instance, over the source mesh's triangles of all submeshes in submesh order.</summary>
    public sealed class DrapeFlaps
    {
        public ClothGarmentKey Key;
        /// <summary>One flag per triangle (true = removed); null when <see cref="TooMany"/>.</summary>
        public bool[] Removed;
        public int RemovedCount, Triangles;
        /// <summary>More than 75 % would go: nothing is removed; <see cref="Share"/> is that share (0-1).</summary>
        public bool TooMany;
        public float Share;
    }

    /// <summary>A flap classification or a session in progress.</summary>
    public sealed class DrapeRun
    {
        List<Action<DrapeRun>> waiting;

        public bool Done;
        /// <summary>Set when it was refused, cancelled or failed (busy, unavailable with "cancelled: ...", bad_args, internal); null when it ended.</summary>
        public string ErrorCode, Error;
        /// <summary>A session's end (also when cancelled: Cancelled true and ErrorCode unavailable).</summary>
        public DrapeSessionResult Session;
        /// <summary>Flaps' result.</summary>
        public DrapeFlaps Flaps;

        /// <summary>Runs <paramref name="then"/> once when done (at once when already done), on the main thread.</summary>
        public void WhenDone(Action<DrapeRun> then)
        {
            if (then == null) return;
            if (Done) { Call(then); return; }
            (waiting ??= new List<Action<DrapeRun>>()).Add(then);
        }

        internal static DrapeRun Failed(string code, string error) => new DrapeRun { Done = true, ErrorCode = code, Error = error };

        internal void Finish(string code = null, string error = null)
        {
            if (Done) return;
            ErrorCode = code;
            Error = error;
            Done = true;
            var w = waiting;
            waiting = null;
            if (w == null) return;
            foreach (var a in w) Call(a);
        }

        void Call(Action<DrapeRun> a)
        {
            try { a(this); }
            catch (Exception e) { Debug.LogWarning("cloth: a drape run's callback threw: " + e); }
        }
    }

    /// <summary>The session running on a character (SessionOf()); null when none.</summary>
    public sealed class DrapeSessionInfo
    {
        public ClothGarmentKey Key;
        public string Mode;
        /// <summary>Steps solved so far (gesture and relax).</summary>
        public int Steps;
        public bool Relaxing;
        /// <summary>True for a command's session (its points), false for the tool's.</summary>
        public bool Scripted;
        // ---- 7.3 contract (R fills; C's busy text and U's status line read them)
        /// <summary>(7.3) Take-off: the stage now (slide, lift, fall, item) and the steps done over the plan's bound (0-1, spec 7.5's «Taking off… {0} %»).</summary>
        public string Stage;
        public float Progress;
        /// <summary>(7.3) Slide: the stages run to the release point after the release (spec 7.2 item 6).</summary>
        public bool CatchingUp;
        /// <summary>(7.3) Follow: started by the watch (not by a command); its target keeps moving and has not stood still for cloth.followQuietMs since the
        /// follow started (spec 9.4: endless).</summary>
        public bool Automatic, Endless;
        /// <summary>(7.3) Follow: the target followed (the first grab's when several); C's busy text («&lt;character&gt; follows &lt;target&gt;») and U's status line name it.</summary>
        public DrapeGrabTarget Following;
    }

    /// <summary>The character's body field as the tools read it. 7.1's Field() keeps its states (none, baking, ready).</summary>
    public sealed class DrapeFieldInfo
    {
        /// <summary>none, baking, ready, cancelled, stale (ready for another pose; only with the pose check).</summary>
        public string State = "none";
        /// <summary>0-1: blocks whose distances are filled over all blocks (x 0.9), then 1 when the signs are done; 1 when ready, 0 when none.</summary>
        public float Progress;
        public float Voxel;
        public double Ms;
        public long Nodes, Bytes;
    }

    /// <summary>One mask switch's coverage.</summary>
    public sealed class DrapeCoverageRow
    {
        /// <summary>game, off, coverage (a texture made), unavailable (coverage asked without a graphics device: acts as game).</summary>
        public string State = "game";
        /// <summary>The masked mesh's vertices (the body for upper and lower, the bra for bra); 0 when not computed.</summary>
        public int Vertices;
        /// <summary>Vertices revealed (not covered, grown by one ring); texels revealed in the texture (0 without one).</summary>
        public int Revealed, Texels;
    }

    /// <summary>The coverage of a character's three switches as it stands after the last ApplyNow.</summary>
    public sealed class DrapeCoverage
    {
        public DrapeCoverageRow Upper = new DrapeCoverageRow(), Lower = new DrapeCoverageRow(), Bra = new DrapeCoverageRow();
    }

    /// <summary>A re-paint's result (RepaintWeights): the new drape to store, and the numbers of the reply.</summary>
    public sealed class DrapeWeights
    {
        public ClothGarmentKey Key;
        /// <summary>The instance's drape with the new weights, added bones and the bind positions recomputed so the shape at the request's pose is kept; its frozen set kept.</summary>
        public ClothDrape Drape;
        /// <summary>Render vertices whose weights changed (their set of bones with weight > 0 differs, or a weight differs by more than 1e-4); bones
        /// appended; influences dropped (no such bone on the character); particles filled by diffusion.</summary>
        public int Changed, AddedBones, Dropped, Filled;
        /// <summary>Render vertices whose 4 bone indices or 4 weights differ in any bit (the transfer's float noise included).</summary>
        public int ChangedBits;
        /// <summary>Closest-point distances of the accepted particles, units.</summary>
        public float MeanDistance, MaxDistance;
        /// <summary>The source as done: original, body, top, bottom.</summary>
        public string Source;
        /// <summary>top / bottom: the catalogue row's item ref used; null otherwise.</summary>
        public string Reference;
    }

    /// <summary>A pick on a renderer mapped to a cloth instance (HitOf).</summary>
    public struct DrapeHit
    {
        public string NodeId;
        public ClothGarmentKey Key;
        /// <summary>still or live.</summary>
        public string Mode;
        /// <summary>The source's triangle (a double-sided copy's back triangle mapped to its front), its nearest render vertex and that vertex's particle.</summary>
        public int Triangle, Vertex, Particle;
    }

    /// <summary>The last re-settle of a character.</summary>
    public sealed class DrapeResettleInfo
    {
        /// <summary>The most steps of any instance; true when every instance came to rest; the whole re-settle's time with the field, ms.</summary>
        public int Steps;
        public bool Settled;
        public double Ms;
    }
}
