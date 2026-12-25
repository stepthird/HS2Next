// The drape tool, begun by the Drape panel's mode choice («Off» ends it). It lets through what it does not claim, so the camera, a click and the shortcuts go on as without
// it. Any character in the view can be worked on, with no selection. A press is claimed only on a still cloth garment that has a ready body field for the pose now (within
// the pose tolerance), of a character standing still (nothing of its pose moved beyond the tolerance in the last 0.5 s of real time, 7.2 trial 2; a character in a pose
// that does not move with the clock running is still); otherwise the status line says why, and a press on a garment whose field is missing or of another pose asks for the
// field's bake. While the tool runs every character with cloth is watched for its stillness, and one that has stood still for 0.5 s with no field for its pose
// gets one bake by itself (once per still period, as the panel's; also with the panel hidden). The tool never makes cloth by itself.
//   drag      a grab at the hit's particle; the pointer moves its target on the plane through the hit point facing the camera, the wheel moves that plane along the
//             camera's forward axis (0.02 units a notch, Shift ten times that); the release lets the garment rest, then one entry «Drag»
//   freeze, pin, push   a stroke: every frame a brush at the pointer's point on the garment of the press (another garment in front, or a miss, skips the frame); the
//             right button does the opposite (thaw, unpin, push in); one entry at the release
//   smooth, restore     likewise, with a solve step a frame and the rest after the release
//   button    a press on a garment and its release on it (the view's pick at the release: the same garment, not what lies in front of it): a button that pulls the
//             two points together and joins them (Shift at the press: a seam that keeps their distance); a release elsewhere or on the press's vertex makes nothing
//             and the status line says so, as it does when the two points cannot be brought together; a right press within the size of a seam's or button's end
//             removes it
//   slide     (7.3) the opening whose ring passes within 3 x the size of the press point (else the main one) moves along the body with the pointer (the pointer's
//             point on the drag plane, which the cloth part projects on the path at the ring), the garment held by the opening's default (Shift at the press: the
//             ring alone); after the release the stages run on to where the pointer let go, then the rest; one entry «Slide»
//   tear      (7.3) a stroke on the garment of the press: the cloth splits along it and its sides open; one entry «Tear»
//   cut       (7.3) a line drawn on the garment of the press, cut at the release along the line and the view's direction («Cut cloth»); a click (the pointer moved
//             less than ClickPixels) cuts a hole of half the size there («Hole»): (7.3a) a mesh hole when half the size reaches 1.5 of the garment's mean
//             edges, else a small hole drawn on the garment (its mesh is not cut; the status line says so)
//   mend      (7.3a) a stroke on the garment of the press, taken at the release with the size as its radius: every tear it touches goes, with every tear that grew
//             from it, and the small holes under it; one entry «Mend tears» (none when it touched nothing); the status line says what was mended
//   weak spots (7.3a) a stroke on the garment of the press paints where it tears easily (Shift or the right button paints it back), by the strength; one entry
//             «Weak spots» a stroke at the release; the painted vertices show as crosses while the mode runs
// The mend and weak-spot strokes need a still cloth garment of a character standing still, not a ready body field (they change no shape).
//   grab      (7.3) a drag as Drag's; the release names what holds the garment by the view's pick at the release, the dragged garment itself left out: a hand of
//             a character near the pick, a bone of a character, an item, or a point in space on the drag plane; one entry «Grab». A right press within the size
//             of a grab's handle releases that grab («Release grab»)
// A press the runtime refuses shows the refusal's text in the status line and does nothing else.
// Esc with no press held ends the tool and also stops a follow whose target does not stand still (the follow's line says "Esc stops it").
// During a press: Esc, or the right button pressed meanwhile, cancels it and the shape is back with no entry; the middle button pressed meanwhile, or Alt held at the
// release, keeps the shape at once without the rest (drag, push, smooth, restore, slide, tear, grab). [ and ] scale the size, Shift + [ ] the strength, with no press held; no letter key is taken and
// Ctrl+Z / Ctrl+Y stay the app's (an undo cancels a running drape first). The pointer's hover asks the view at most every 50 ms. What Draw shows never reaches a capture;
// the reason a press is not taken goes to the status line (the tool writes it there, and again each frame of the view).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.Api.Unity;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using HS2Next.Scenes.Runtime;
using HS2Next.UI.Core;
using HS2Next.UI.Widgets;
using UnityEngine;

namespace HS2Next.UI.Panels
{
    /// <summary>The values the panel keeps for the tool while the app runs: not saved, not settings.</summary>
    public static class DrapeToolValues
    {
        /// <summary>The brush's or grab's radius (units), a drag's strength (0-1), a stroke's (0.05-1); front only for freeze and pin.</summary>
        public static float Radius = DrapeCalls.Radius, DragStrength = DrapeCalls.DragStrength, StrokeStrength = DrapeCalls.StrokeStrength;
        public static bool FrontOnly = true;
        /// <summary>Raised on every change (the panel shows them again).</summary>
        public static int Version { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Radius = DrapeCalls.Radius;
            DragStrength = DrapeCalls.DragStrength;
            StrokeStrength = DrapeCalls.StrokeStrength;
            FrontOnly = true;
            Version++;
        }

        public static void SetRadius(float r)
        {
            Radius = Mathf.Clamp(r, DrapeCalls.RadiusMin, DrapeCalls.RadiusMax);
            Version++;
        }

        public static void SetDragStrength(float s)
        {
            DragStrength = Mathf.Clamp01(s);
            Version++;
        }

        public static void SetStrokeStrength(float s)
        {
            StrokeStrength = Mathf.Clamp(s, DrapeCalls.StrokeStrengthMin, 1f);
            Version++;
        }

        public static void SetFrontOnly(bool on)
        {
            FrontOnly = on;
            Version++;
        }
    }

    public sealed class DrapeTool : ViewportTool
    {
        /// <summary>The tool's modes, in the panel's order («Off» ends the tool).</summary>
        public const string ModeOff = "off", ModeDrag = "drag", ModeFreeze = "freeze", ModePin = "pin", ModePush = "push", ModeSmooth = "smooth", ModeRestore = "restore",
            ModeButton = "button";
        /// <summary>(7.3) Undressing, tearing, cutting and grabbing.</summary>
        public const string ModeSlide = "slide", ModeTear = "tear", ModeCut = "cut", ModeGrab = "grab";
        /// <summary>(7.3a) Mending tears with a brush; painting where a garment tears easily.</summary>
        public const string ModeMend = "mend", ModeWeakSpots = "weakSpots";
        public static readonly string[] Modes = { ModeOff, ModeDrag, ModeSlide, ModeFreeze, ModePin, ModePush, ModeSmooth, ModeRestore, ModeButton, ModeTear, ModeCut, ModeGrab,
            ModeMend, ModeWeakSpots };
        /// <summary>(7.3a) The Cut mode's second hint: a small click draws a small hole.</summary>
        public const string HintCutSmall = "drape.tool.hint.cutSmall";
        /// <summary>(7.3a) A mend or weak-spot stroke takes a point when the pointer's point on the garment moved this share of the size from the last.</summary>
        public const float BrushSpacing = 0.25f;
        /// <summary>(7.3) A Cut press whose pointer moved less than this (panel units) is a click: a hole.</summary>
        public const float ClickPixels = 4f;
        /// <summary>(7.3) A tear's radius is this share of the size (the cloth part splits at least twice the mean edge).</summary>
        public const float TearShare = 0.25f;
        /// <summary>(7.3) A grab's radius and a hole's radius are this share of the size.</summary>
        public const float GrabShare = 0.5f, HoleShare = 0.5f;
        /// <summary>(7.3) A cut line takes a point when the pointer's point on the garment moved this far from the last (units); at most this many points.</summary>
        public const float CutSpacing = 0.01f;
        public const int CutPointsMax = 1024;
        /// <summary>(7.3) How often the grabs the overlay shows are read again (seconds of real time).</summary>
        public const float GrabsSeconds = 0.25f;
        /// <summary>The key of a mode's hint in the status line: drape.tool.hint.&lt;mode&gt;.</summary>
        public const string HintPrefix = "drape.tool.hint.";
        /// <summary>The status lines of a press that is not claimed.</summary>
        public const string StatusNotCloth = "drape.status.notCloth", StatusBaking = "drape.status.baking", StatusLive = "drape.status.live", StatusBakeFirst = "drape.status.bakeFirst",
            StatusPause = "drape.status.pause";
        /// <summary>The notes of the Button mode (shown for <see cref="NoteSeconds"/> of real time unless a press's reason is shown): a release that makes nothing,
        /// and two points that could not be brought together (7.2 trial).</summary>
        public const string StatusButtonOff = "drape.status.buttonOff", StatusButtonApart = "drape.status.buttonApart";
        public const float NoteSeconds = 4f;
        /// <summary>A wheel notch moves the drag's plane this far (units); Shift ten times.</summary>
        public const float WheelStep = 0.02f, WheelShift = 10f;
        /// <summary>The hover asks the view at most this often (seconds of real time).</summary>
        public const float HoverSeconds = 0.05f;
        /// <summary>A stroke frame's time at most (seconds).</summary>
        public const float MaxStrokeDt = 1f / 30f;
        /// <summary>[ and ]: the size times these; Shift + [ ]: the strength by this.</summary>
        public const float SizeDown = 0.8f, SizeUp = 1.25f, StrengthStep = 0.05f;

        readonly UiContext ctx;
        readonly Action<DrapeTool> ended;
        readonly Action tick, idle;
        ClothPart part;
        bool ticking;

        // the pointer's hover
        float nextHover;
        bool hoverOn;
        string hoverNode;
        ClothGarmentKey hoverKey;
        Vector3 hoverPoint;
        string statusKey;
        object[] statusArgs;
        string noteKey;
        float noteUntil;

        // the press
        Press press;
        // the particles of one read, reused
        Vector3[] pos = new Vector3[0];
        bool[] frozen = new bool[0];
        byte[] mult = new byte[0];
        // the press's stroke for the overlay (its first pr.Line.Count points), reused
        Vector3[] strokeBuf = new Vector3[0];
        // the garment definition last read, by its resource name
        string defName;
        ClothGarmentKey defKey;
        ClothDefinition def;

        sealed class Press
        {
            public string Node;
            public ClothGarmentKey Key;
            public int Button;
            /// <summary>The session's mode (drag, freeze, thaw, ...); null for a button press.</summary>
            public string Session;
            public Renderer Renderer;
            public int[] Map, Tris;
            public Vector3 Start, PlanePoint, Forward, Target, Point;
            public float Depth;
            public Ray Ray;
            public int Centre = -1, A = -1, Frame;
            public bool Seam, Dead;
            public int Points, Misses;
            // (7.3) a Cut press (no session until the release); the stroke's points (Tear, Cut) for the overlay; the pointer's travel on the panel; the topology the
            // press's map and triangles were read for (a tear changes it)
            public bool Cut;
            // (7.3a) a mend or weak-spot stroke (no session: its points go to one operation at the release); a weak-spot stroke raises or lowers
            public bool Brush, Raise;
            public readonly List<Vector3> Line = new List<Vector3>();
            public Vector2 PressAt;
            public float MovedPx;
            public long Topology;
        }

        public DrapeTool(UiContext ctx, string mode, Action<DrapeTool> ended = null)
        {
            this.ctx = ctx;
            Mode = Array.IndexOf(Modes, mode) > 0 ? mode : ModeDrag;
            this.ended = ended;
            tick = Tick;
            idle = Idle;
        }

        /// <summary>The mode the tool runs in (never «Off»).</summary>
        public string Mode { get; }
        /// <summary>The hint key of the mode (the status line while the tool runs).</summary>
        public string HintKey => HintPrefix + Mode;

        // ------------------------------------------------------------ what tests and the panel read

        /// <summary>A press of the tool runs (claimed, not cancelled).</summary>
        public bool Pressing => press != null && !press.Dead;
        /// <summary>The drag's target now, and the plane's shift by the wheel (units).</summary>
        public Vector3 Target => press?.Target ?? default;
        public float Depth => press?.Depth ?? 0f;
        /// <summary>The camera's forward axis at the press.</summary>
        public Vector3 Forward => press?.Forward ?? default;
        /// <summary>Brush points handed to the session, and stroke frames skipped (the pointer off the garment).</summary>
        public int StrokePoints => press?.Points ?? lastPoints;
        public int StrokeMisses => press?.Misses ?? lastMisses;
        int lastPoints, lastMisses;
        /// <summary>Picks the hover made (at most one every 50 ms).</summary>
        public int HoverPicks { get; private set; }
        /// <summary>Presses claimed and refused since the tool began.</summary>
        public int Claimed { get; private set; }
        public int Refused { get; private set; }
        /// <summary>The status line's reason (a localisation key) or null, and its text.</summary>
        public string StatusKey => statusKey;
        public string StatusText => statusKey == null ? null : statusArgs != null && statusArgs.Length > 0 ? ctx.L10n.Format(statusKey, statusArgs) : ctx.L10n.Get(statusKey);
        /// <summary>The Button mode's note now (a localisation key) or null.</summary>
        public string NoteKey => noteKey != null && Time.realtimeSinceStartup < noteUntil ? noteKey : null;
        /// <summary>(7.3) The text of the last press the runtime refused (its own words), shown for <see cref="NoteSeconds"/>; null otherwise.</summary>
        public string RefusalText => refusal != null && Time.realtimeSinceStartup < refusalUntil ? refusal : null;
        string refusal;
        float refusalUntil;
        /// <summary>(7.3) What the last Draw issued for the new modes: ring lines of the openings, stroke lines, grab handles (a cross and a line each).</summary>
        public int DrawnOpenings { get; private set; }
        public int DrawnStroke { get; private set; }
        public int DrawnGrabs { get; private set; }
        /// <summary>(7.3) The last Cut press: a hole (true) or a line (false); the points of the line handed over.</summary>
        public bool LastCutHole { get; private set; }
        public int LastCutPoints { get; private set; }
        /// <summary>(7.3) What the last Grab release named (its words), or null.</summary>
        public string LastGrabTarget { get; private set; }
        /// <summary>(7.3a) The last Cut click drew a small hole (its mesh not cut).</summary>
        public bool LastCutSmall { get; private set; }
        /// <summary>(7.3a) The last «Mend» stroke's result (null before one), and the vertices the last «Weak spots» stroke painted (-1 before one).</summary>
        public UndressMendResult LastMend { get; private set; }
        public int LastPainted { get; private set; } = -1;
        /// <summary>(7.3a) The weak-spot crosses the last Draw issued.</summary>
        public int DrawnWeakSpots { get; private set; }
        /// <summary>The last session's end the tool saw (its character's), or null.</summary>
        public DrapeSessionResult LastResult { get; private set; }
        /// <summary>What the last Draw issued: ring lines, crosses, other lines.</summary>
        public int DrawnRing { get; private set; }
        public int DrawnCrosses { get; private set; }
        public int DrawnLines { get; private set; }

        Camera Cam => ctx.Viewport != null ? ctx.Viewport.ViewCamera : null;

        /// <summary>(7.3a) The modes whose stroke becomes one block edit at the release (no session).</summary>
        static bool IsBrushEdit(string mode) => mode == ModeMend || mode == ModeWeakSpots;

        // the sessions whose pointer moves a target on the drag plane (a drag, a slide, a grab)
        static bool Drags(string session) => session == DrapeModes.Drag || session == DrapeModes.Slide || session == DrapeModes.Grab;

        // ------------------------------------------------------------ life

        public override void Started()
        {
            part = DrapeCalls.Part(ctx);
            if (part != null) part.SessionEnded += OnSessionEnded;
            PanelTicker.Add(idle);   // every frame while the tool runs, drawn or not
            ctx.Shell?.StatusBar?.Refresh();
        }

        public override void Ended(ToolEnd reason)
        {
            if (reason == ToolEnd.Cancelled)
            {
                CancelCatchUp();   // (7.3) Esc while a slide runs on to where the pointer let go: the whole slide is cancelled
                CancelEndless();   // (7.3) Esc stops a follow whose target does not stand still (its line says so)
            }
            var pr = press;
            press = null;
            StopTick();
            PanelTicker.Remove(idle);
            if (pr != null && !pr.Dead && pr.Session != null) DrapeCalls.Cancel(ctx, pr.Node, DrapeCalls.CancelSession);   // a press held when the tool ends: the shape is back
            if (part != null) part.SessionEnded -= OnSessionEnded;
            part = null;
            hoverOn = false;
            statusKey = null;
            ctx.Shell?.StatusBar?.Refresh();   // the cancels above may have written the tool's line again (OnSessionEnded): the bar shows no tool's hint now
            ended?.Invoke(this);
        }

        // an undo, a scene change or a rebuild may end the session under the press: the press then does nothing more
        void OnSessionEnded(string node, DrapeSessionResult r)
        {
            var pr = press;
            if (pr != null && pr.Node == node && r != null && r.Cancelled && !pr.Dead)
            {
                pr.Dead = true;
                StopTick();
            }
            if (r != null && (pr == null || pr.Node == node)) LastResult = r;
            // a button whose two points could not be brought together: cancelled with no entry, the status line says so
            if (r != null && r.Mode == DrapeModes.Button && r.Cancelled && !r.ButtonClosed && r.ButtonAtRelease > 0f) Note(StatusButtonApart);
            // (7.3) a grab made by the release: the status line names what holds it; a slide that stuck names where (the panel's line too)
            if (r != null && r.Mode == DrapeModes.Grab && r.Committed && heldNode == node && heldText != null) DrapeUndress.Note(node, DrapeUndress.StatusGrabbed, heldText);
            if (r != null && r.Mode == DrapeModes.Grab && heldNode == node) heldNode = heldText = null;
            DrapeUndress.SessionEnded(ctx, node, r);
            grabsAt = 0f;   // the grabs the overlay shows are read again
            StatusLine();
        }

        // the Grab release's target in words, until its session ends; the character of the last press claimed (its notes stay in the status line)
        string heldNode, heldText, lastNode;

        void Note(string key)
        {
            noteKey = key;
            noteUntil = Time.realtimeSinceStartup + NoteSeconds;
            StatusLine();
        }

        // (7.3) a press the runtime refused: its own words in the status line (and the toast), nothing else happens
        void Refuse(OpResult r)
        {
            ctx.ShowResult(r);
            Refused++;
            refusal = string.IsNullOrEmpty(r?.Message) ? r?.Code : r.Message;
            if (refusal != null && refusal.StartsWith(ClothFindings.NoOpening, StringComparison.Ordinal)) refusal = ctx.L10n.Get("drape.noOpening");   // the garment has no opening
            refusalUntil = Time.realtimeSinceStartup + NoteSeconds;
            StatusLine();
        }

        // ------------------------------------------------------------ what a pick meets

        /// <summary>True when the hit is on a still cloth garment the tool may work on now; else the status says why (null: nothing to say).</summary>
        bool Usable(ToolPick hit, out DrapeHit h, bool bake)
        {
            h = default;
            var cp = DrapeCalls.Part(ctx);
            if (cp == null || hit == null || !hit.Hit || hit.Renderer == null || hit.NodeId == null)
            {
                Status(null);
                return false;
            }
            if (!cp.HitOf(hit.Renderer, hit.Triangle, hit.Point, out h))
            {
                Status(IsGarment(hit) ? StatusNotCloth : null);
                return false;
            }
            if (h.Mode == ClothPartEntry.ModeLive)
            {
                Status(StatusLive);
                return false;
            }
            if (cp.IsHidden(h.NodeId, h.Key))
            {
                Status(StatusNotCloth);
                return false;
            }
            if (Plays(h.NodeId))
            {
                Status(StatusPause);
                return false;
            }
            var f = cp.DrapeField(h.NodeId, true);
            if (f.State == "baking")
            {
                Status(StatusBaking, Mathf.FloorToInt(Mathf.Clamp01(f.Progress) * 100f));
                return false;
            }
            if (f.State != "ready")
            {
                Status(StatusBakeFirst);
                if (bake) ctx.ShowResult(DrapeCalls.Bake(ctx, h.NodeId));   // the field for the pose now; the next press finds it
                return false;
            }
            Status(null);
            return true;
        }

        /// <summary>
        /// (7.3a) True when the hit is on a still cloth garment a mend or weak-spot stroke may work on now: shown, not live, its character standing still (the stroke's
        /// points are taken where the garment stands); no body field is needed, since the stroke changes no shape. Else the status says why.
        /// </summary>
        bool UsableEdit(ToolPick hit, out DrapeHit h)
        {
            h = default;
            var cp = DrapeCalls.Part(ctx);
            if (cp == null || hit == null || !hit.Hit || hit.Renderer == null || hit.NodeId == null)
            {
                Status(null);
                return false;
            }
            if (!cp.HitOf(hit.Renderer, hit.Triangle, hit.Point, out h))
            {
                Status(IsGarment(hit) ? StatusNotCloth : null);
                return false;
            }
            if (h.Mode == ClothPartEntry.ModeLive)
            {
                Status(StatusLive);
                return false;
            }
            if (cp.IsHidden(h.NodeId, h.Key))
            {
                Status(StatusNotCloth);
                return false;
            }
            if (Plays(h.NodeId))
            {
                Status(StatusPause);
                return false;
            }
            Status(null);
            return true;
        }

        static bool IsGarment(ToolPick hit) => hit.Part != null && (hit.Part.StartsWith("clothes:", StringComparison.Ordinal) || hit.Part.StartsWith("acc:", StringComparison.Ordinal));

        /// <summary>The character's motion plays: something of its pose moved beyond the tolerance within the last 0.5 s of real time (ClothPart.Plays, 7.2 trial 2).</summary>
        bool Plays(string node) => DrapeCalls.Part(ctx)?.Plays(node) == true;

        void Status(string key, params object[] args)
        {
            bool same = key == statusKey && (key == null || (args ?? Array.Empty<object>()).SequenceEqual(statusArgs ?? Array.Empty<object>()));
            statusKey = key;
            statusArgs = args;
            if (!same) StatusLine();
        }

        // ------------------------------------------------------------ the press

        public override bool PointerDown(in ToolPointer p)
        {
            if (p.Button != 0 && p.Button != 1) return false;
            bool right = p.Button == 1;
            // the right button has no opposite there: the camera's (Grab: a right press near a grab's handle releases it; Slide: a right press while the stages run on
            // to where the pointer let go cancels the whole slide)
            if (right && Mode == ModeGrab) return ReleaseHandle(p);
            if (right && Mode == ModeSlide && CancelCatchUp())
            {
                press = new Press { Node = lastNode, Button = p.Button, Dead = true };
                Claimed++;
                return true;
            }
            if (right && (Mode == ModeDrag || Mode == ModeSmooth || Mode == ModeRestore || Mode == ModeSlide || Mode == ModeTear || Mode == ModeCut || Mode == ModeMend)) return false;
            var hit = p.Hit;
            DrapeHit h;
            bool edit = IsBrushEdit(Mode);
            if (!(edit ? UsableEdit(hit, out h) : Usable(hit, out h, true)))
            {
                if (hit.Hit) Refused++;
                return false;
            }
            var cp = DrapeCalls.Part(ctx);
            var pr = new Press { Node = h.NodeId, Key = h.Key, Button = p.Button, Renderer = hit.Renderer, Start = hit.Point, Point = hit.Point, Ray = p.Ray, Frame = Time.frameCount };
            pr.Map = cp.ParticleOfVertex(h.NodeId, h.Key);
            pr.Tris = TrianglesOf(hit.Renderer);
            var cam = Cam;
            pr.Forward = cam ? cam.transform.forward : p.Ray.direction;
            if (Mode == ModeButton)
            {
                if (right) return RemoveButton(pr, hit.Point);
                pr.A = h.Vertex;
                pr.Seam = (p.Mods & ToolMods.Shift) != 0;
                press = pr;
                Claimed++;
                return true;
            }
            pr.Topology = TopologyOf(h.NodeId, h.Key);
            pr.PressAt = p.Panel;
            lastNode = h.NodeId;
            refusal = null;
            if (Mode == ModeSlide) ReadRings(h.NodeId, h.Key);
            if (edit)
            {
                // (7.3a) a mend or weak-spot stroke: its points are taken on the garment every frame, one operation at the release
                pr.Brush = true;
                pr.Raise = !right && (p.Mods & ToolMods.Shift) == 0;
                pr.Line.Add(hit.Point);
                pr.Points = 1;
                pr.PlanePoint = pr.Target = pr.Point = hit.Point;
                press = pr;
                Claimed++;
                lastPoints = lastMisses = 0;
                StartTick();
                return true;
            }
            if (Mode == ModeCut)
            {
                // (7.3) no session until the release: the line's points are taken on the garment every frame
                pr.Cut = true;
                pr.Line.Add(hit.Point);
                pr.PlanePoint = pr.Target = pr.Point = hit.Point;
                press = pr;
                Claimed++;
                lastPoints = lastMisses = 0;
                StartTick();
                return true;
            }
            string session = SessionOf(Mode, right);
            bool undress = session == DrapeModes.Slide || session == DrapeModes.Tear || session == DrapeModes.Grab;
            var b = new DrapeBegin
            {
                Mode = session,
                Radius = session == DrapeModes.Tear ? Mathf.Max(DrapeCalls.RadiusMin, TearShare * DrapeToolValues.Radius)
                    : session == DrapeModes.Grab ? Mathf.Max(DrapeCalls.RadiusMin, GrabShare * DrapeToolValues.Radius) : DrapeToolValues.Radius,
                Strength = Mode == ModeDrag || Mode == ModeSlide || Mode == ModeGrab ? DrapeToolValues.DragStrength : DrapeToolValues.StrokeStrength,
                Eye = DrapeToolValues.FrontOnly && (session == DrapeModes.Freeze || session == DrapeModes.Thaw || session == DrapeModes.Pin || session == DrapeModes.Unpin) && cam
                    ? cam.transform.position : (Vector3?)null,
                Centre = Mode == ModeDrag || Mode == ModeGrab ? h.Particle : -1,
                At = hit.Point,
                NearField = true,   // the field Usable found ready within the pose tolerance: the press does not wait for a bake over jitter
            };
            if (session == DrapeModes.Slide) b.Whole = (p.Mods & ToolMods.Shift) != 0 ? false : (bool?)null;   // Shift: the ring alone; else the opening's default
            var r = undress ? DrapeCalls.UndressPress(ctx, h.NodeId, h.Key, b) : DrapeCalls.Press(ctx, h.NodeId, h.Key, b);
            if (!r.Ok)
            {
                if (undress) Refuse(r);
                else
                {
                    ctx.ShowResult(r);
                    Refused++;
                }
                return false;
            }
            pr.Session = session;
            pr.Centre = h.Particle;
            pr.PlanePoint = hit.Point;
            pr.Target = hit.Point;
            press = pr;
            Claimed++;
            lastPoints = lastMisses = 0;
            if (!Drags(session))
            {
                if (session == DrapeModes.Tear) pr.Line.Add(hit.Point);
                if (DrapeCalls.Point(ctx, pr.Node, hit.Point, Mathf.Min(Time.unscaledDeltaTime, MaxStrokeDt))) pr.Points++;   // the press's frame paints too (once the session took its inputs)
                StartTick();
            }
            return true;
        }

        /// <summary>(7.3) A slide of the last press's character running on to where the pointer let go is cancelled (the shape back, no entry); false when none runs.</summary>
        bool CancelCatchUp()
        {
            var s = lastNode != null ? DrapeCalls.Part(ctx)?.SessionOf(lastNode) : null;
            if (s == null || s.Mode != DrapeModes.Slide || !s.CatchingUp) return false;
            DrapeCalls.Cancel(ctx, lastNode, DrapeCalls.CancelSession);
            return true;
        }

        /// <summary>
        /// (7.3) Every automatic follow whose target does not stand still (SessionOf: follow, Automatic, Endless) is cancelled: the shape back, no entry, its grabs
        /// wait until their targets moved again and stood still. The number cancelled.
        /// </summary>
        int CancelEndless()
        {
            var cp = DrapeCalls.Part(ctx);
            if (cp == null) return 0;
            int n = 0;
            foreach (var node in cp.ClothCharacters())
            {
                var s = cp.SessionOf(node);
                if (s == null || s.Mode != DrapeModes.Follow || !s.Automatic || !s.Endless) continue;
                ctx.ShowResult(DrapeCalls.Cancel(ctx, node, DrapeCalls.CancelSession));
                n++;
            }
            return n;
        }

        /// <summary>(7.3) A number that changes when the garment's topology changes (a tear, a cut, a mend): its particles and render vertices now.</summary>
        long TopologyOf(string node, ClothGarmentKey key)
        {
            var row = DrapeCalls.Part(ctx)?.Instance(node, key);
            return row == null ? -1 : ((long)row.Particles << 32) ^ (uint)row.Vertices ^ ((long)row.TearOperations << 20);
        }

        // (7.3) after a split under the press the copy's triangles and the vertex-to-particle map are read again
        void Retopo(Press pr)
        {
            long t = TopologyOf(pr.Node, pr.Key);
            if (t == pr.Topology) return;
            pr.Topology = t;
            pr.Map = DrapeCalls.Part(ctx)?.ParticleOfVertex(pr.Node, pr.Key);
            pr.Tris = TrianglesOf(pr.Renderer);
        }

        static string SessionOf(string mode, bool right)
        {
            switch (mode)
            {
                case ModeDrag: return DrapeModes.Drag;
                case ModeFreeze: return right ? DrapeModes.Thaw : DrapeModes.Freeze;
                case ModePin: return right ? DrapeModes.Unpin : DrapeModes.Pin;
                case ModePush: return right ? DrapeModes.Pull : DrapeModes.Push;
                case ModeSmooth: return DrapeModes.Smooth;
                case ModeRestore: return DrapeModes.Restore;
                case ModeSlide: return DrapeModes.Slide;
                case ModeTear: return DrapeModes.Tear;
                case ModeGrab: return DrapeModes.Grab;
                default: return null;
            }
        }

        // the sessions that rest after their release (a drag, and a stroke that moved particles; 7.3: a slide, a tear, a grab): a middle press or Alt keeps their
        // shape at once
        static bool HasRelax(string session) => session == DrapeModes.Drag || session == DrapeModes.Smooth || session == DrapeModes.Restore || session == DrapeModes.Push
            || session == DrapeModes.Pull || session == DrapeModes.Slide || session == DrapeModes.Tear || session == DrapeModes.Grab;

        public override void PointerMove(in ToolPointer p)
        {
            var pr = press;
            if (pr == null)
            {
                Hover(p);
                return;
            }
            if (pr.Dead || OtherButton(pr, p.Buttons)) return;
            pr.Ray = p.Ray;
            pr.MovedPx = Mathf.Max(pr.MovedPx, (p.Panel - pr.PressAt).magnitude);
            if (Drags(pr.Session))
            {
                pr.Target = OnPlane(p.Ray, pr.PlanePoint, pr.Forward) + pr.Forward * pr.Depth;
                DrapeCalls.Move(ctx, pr.Node, pr.Target);   // a slide's point: the cloth part projects it on the path at the ring
            }
            else if (pr.Session == null && !pr.Cut && !pr.Brush) pr.Point = OnPlane(p.Ray, pr.Start, pr.Forward);
        }

        public override void PointerUp(in ToolPointer p)
        {
            var pr = press;
            if (pr == null) return;
            if (!pr.Dead && OtherButton(pr, p.Buttons))
            {
                Finish(pr);
                return;
            }
            pr.MovedPx = Mathf.Max(pr.MovedPx, (p.Panel - pr.PressAt).magnitude);
            Finish(pr);
            if (pr.Dead) return;
            if (pr.Cut)
            {
                CutRelease(pr, p);
                return;
            }
            if (pr.Brush)
            {
                BrushRelease(pr, p);
                return;
            }
            if (pr.Session == DrapeModes.Grab)
            {
                GrabRelease(pr, p.Ray, (p.Mods & ToolMods.Alt) == 0);
                return;
            }
            if (pr.Session == null)
            {
                if (pr.A < 0) return;
                // the view's pick at the release (it sees what lies in front): the same garment only, another vertex; else nothing, and the status line says so
                if (!ReleaseVertex(pr, p.Hit, out int b) || b == pr.A) { Note(StatusButtonOff); return; }
                noteKey = null;
                ctx.ShowResult(DrapeCalls.ButtonAdd(ctx, pr.Node, pr.Key, pr.A, b, pr.Seam));
                return;
            }
            DrapeCalls.Release(ctx, pr.Node, (p.Mods & ToolMods.Alt) == 0);   // Alt held: keep the shape now; the session knows which modes rest after their release
        }

        public override void PointerCancel()
        {
            var pr = press;
            if (pr == null) return;
            Finish(pr);
            if (!pr.Dead && pr.Session != null) DrapeCalls.Cancel(ctx, pr.Node, DrapeCalls.CancelSession);
        }

        void Finish(Press pr)
        {
            if (press == pr) press = null;
            lastPoints = pr.Points;
            lastMisses = pr.Misses;
            StopTick();
        }

        /// <summary>
        /// Another button pressed during the press, seen at a pointer event: the right one cancels (the shape back, no entry), the middle one keeps the shape at once
        /// without the rest (the sessions HasRelax names: drag, push, pull, smooth, restore, slide, tear, grab). True when the press ends here.
        /// </summary>
        bool OtherButton(Press pr, int buttons)
        {
            int other = buttons & ~(1 << pr.Button);
            if ((other & 2) != 0)
            {
                pr.Dead = true;
                StopTick();
                if (pr.Session != null) DrapeCalls.Cancel(ctx, pr.Node, DrapeCalls.CancelSession);
                return true;
            }
            if ((other & 4) != 0 && HasRelax(pr.Session))
            {
                pr.Dead = true;
                StopTick();
                if (pr.Session == DrapeModes.Grab) GrabRelease(pr, pr.Ray, false);   // held where the pointer is now, without the rest
                else DrapeCalls.Release(ctx, pr.Node, false);
                return true;
            }
            return false;
        }

        public override bool Wheel(float notches, in ToolPointer p)
        {
            var pr = press;
            if (pr == null || pr.Dead || !Drags(pr.Session)) return false;
            pr.Depth += WheelStep * notches * ((p.Mods & ToolMods.Shift) != 0 ? WheelShift : 1f);
            pr.Target = OnPlane(pr.Ray, pr.PlanePoint, pr.Forward) + pr.Forward * pr.Depth;
            DrapeCalls.Move(ctx, pr.Node, pr.Target);
            return true;
        }

        static Vector3 OnPlane(Ray ray, Vector3 p0, Vector3 n)
        {
            float den = Vector3.Dot(ray.direction, n);
            if (Mathf.Abs(den) < 1e-6f) return p0;
            return ray.GetPoint(Vector3.Dot(p0 - ray.origin, n) / den);
        }

        // ------------------------------------------------------------ strokes, every frame of the press

        void StartTick()
        {
            if (ticking) return;
            ticking = true;
            PanelTicker.Add(tick);
        }

        void StopTick()
        {
            if (!ticking) return;
            ticking = false;
            PanelTicker.Remove(tick);
        }

        void Tick()
        {
            var pr = press;
            if (pr == null || pr.Dead || (pr.Session == null && !pr.Cut && !pr.Brush) || Drags(pr.Session))
            {
                StopTick();
                return;
            }
            if (Time.frameCount == pr.Frame) return;   // the press painted this frame
            pr.Frame = Time.frameCount;
            if (pr.Session == DrapeModes.Tear) Retopo(pr);   // a tear splits under the stroke
            if (!TargetPick(pr, pr.Ray, out var point, out _))
            {
                pr.Misses++;
                return;
            }
            pr.Point = point;
            if (pr.Brush)
            {
                // (7.3a) the stroke's points, a quarter of the size apart, kept for the release
                if ((pr.Line[pr.Line.Count - 1] - point).magnitude >= Mathf.Max(CutSpacing, BrushSpacing * DrapeToolValues.Radius) && pr.Line.Count < CutPointsMax)
                {
                    pr.Line.Add(point);
                    pr.Points++;
                }
                return;
            }
            bool farEnough = pr.Line.Count == 0 || (pr.Line[pr.Line.Count - 1] - point).magnitude >= CutSpacing;
            if (pr.Cut)
            {
                // the line's points, kept for the release
                if (farEnough && pr.Line.Count < CutPointsMax)
                {
                    pr.Line.Add(point);
                    pr.Points++;
                }
                return;
            }
            if (pr.Session == DrapeModes.Tear && farEnough && pr.Line.Count < CutPointsMax) pr.Line.Add(point);
            if (DrapeCalls.Point(ctx, pr.Node, point, Mathf.Min(Time.unscaledDeltaTime, MaxStrokeDt))) pr.Points++;
        }

        // ------------------------------------------------------------ (7.3) the Cut release, the Grab release and its handles

        /// <summary>A Cut press ends: a click cuts a hole of half the size at the press's point; a line of at least two points cuts along it and the view's direction at the press.</summary>
        void CutRelease(Press pr, in ToolPointer p)
        {
            OpResult r;
            if (pr.MovedPx < ClickPixels)
            {
                LastCutHole = true;
                LastCutPoints = 1;
                // (7.3a) a mesh hole when half the size reaches 1.5 of the garment's mean edges; else a small hole drawn on the garment, which the status line names
                r = DrapeCalls.CutClick(ctx, pr.Node, pr.Key, pr.Start, Mathf.Max(DrapeCalls.RadiusMin, HoleShare * DrapeToolValues.Radius));
                if (r == null) return;
                LastCutSmall = r.Ok && r.Value is UndressHolesResult;
                if (LastCutSmall) DrapeUndress.Note(pr.Node, DrapeUndress.StatusSmallHole);
            }
            else
            {
                if (TargetPick(pr, p.Ray, out var last, out _) && (pr.Line[pr.Line.Count - 1] - last).magnitude >= CutSpacing && pr.Line.Count < CutPointsMax) pr.Line.Add(last);
                LastCutHole = false;
                LastCutPoints = pr.Line.Count;
                if (pr.Line.Count < 2) return;   // the pointer moved but never over the garment: nothing to cut
                r = DrapeCalls.CutLine(ctx, pr.Node, pr.Key, pr.Line.ToList(), pr.Forward);
            }
            if (!r.Ok) Refuse(r);
            else ctx.ShowResult(r);
        }

        /// <summary>
        /// (7.3a) A mend or weak-spot stroke ends: its points (and the release's) go to one operation with the size as the radius. «Mend»: the touched tears with
        /// those that grew from them and the small holes under the stroke, one entry «Mend tears», and the status line says how many; «Weak spots»: the paint, one
        /// entry «Weak spots». A refusal shows its words.
        /// </summary>
        void BrushRelease(Press pr, in ToolPointer p)
        {
            if (TargetPick(pr, p.Ray, out var last, out _) && (pr.Line[pr.Line.Count - 1] - last).magnitude >= CutSpacing && pr.Line.Count < CutPointsMax) pr.Line.Add(last);
            var points = pr.Line.ToList();
            float radius = DrapeToolValues.Radius;
            if (Mode == ModeMend)
            {
                var r = DrapeCalls.MendBrush(ctx, pr.Node, pr.Key, points, radius);
                if (r == null) return;
                if (!r.Ok) { Refuse(r); return; }
                ctx.ShowResult(r);
                var m = r.Value as UndressMendResult;
                LastMend = m ?? new UndressMendResult();
                DrapeUndress.Note(pr.Node, DrapeUndress.StatusMended, LastMend.Mended, LastMend.Holes, LastMend.Dependents);
                return;
            }
            var w = DrapeCalls.WeakSpots(ctx, pr.Node, pr.Key, points, radius, DrapeToolValues.StrokeStrength, pr.Raise);
            if (w == null) return;
            if (!w.Ok) { Refuse(w); return; }
            ctx.ShowResult(w);
            LastPainted = w.Value is int n ? n : 0;
            paintAt = 0f;   // the overlay reads the paint again
        }

        /// <summary>
        /// A Grab press ends: what lies under the pointer (the view's pick, the dragged garment left out) holds the garment from now on: a hand of a character near
        /// the pick, a bone, an item, or a point in space on the drag plane; then the rest (unless <paramref name="relax"/> is false) and one entry «Grab».
        /// </summary>
        void GrabRelease(Press pr, Ray ray, bool relax)
        {
            var cp = DrapeCalls.Part(ctx);
            if (cp == null) return;
            var hit = PickPast(ray, pr);
            DrapeGrabTarget t = null;
            try { t = cp.GrabTargetOf(hit != null && hit.Hit && hit.NodeId != null ? hit.Renderer : null, hit?.Triangle ?? -1, hit?.Point ?? pr.Target, pr.Target); }
            catch (Exception e) { Debug.LogWarning("drape tool: the grab's target: " + e.Message); }
            var to = t?.To ?? ClothPoint.World(new Vec3(pr.Target.x, pr.Target.y, pr.Target.z));
            heldNode = pr.Node;
            heldText = LastGrabTarget = DrapeUndress.TargetText(ctx, t ?? new DrapeGrabTarget { Kind = DrapeUndress.TargetPoint, To = to });
            if (!DrapeCalls.ReleaseGrab(ctx, pr.Node, to, relax))
            {
                heldNode = heldText = null;
                DrapeCalls.Cancel(ctx, pr.Node, DrapeCalls.CancelSession);   // no grab session to hold: nothing stays half made
            }
        }

        /// <summary>The view's pick along <paramref name="ray"/> with every node allowed, past the dragged garment's own surface (at most four times); null on a miss.</summary>
        ToolPick PickPast(Ray ray, Press pr)
        {
            var cp = DrapeCalls.Part(ctx);
            var r = ray;
            for (int i = 0; i < 4; i++)
            {
                var hit = ctx.Tools.Pick(r);
                if (hit == null || !hit.Hit) return null;
                bool own = hit.Renderer == pr.Renderer || (hit.Renderer != null && cp != null && cp.HitOf(hit.Renderer, hit.Triangle, hit.Point, out var h) && h.NodeId == pr.Node && h.Key.Equals(pr.Key));
                if (!own) return hit;
                r = new Ray(hit.Point + r.direction.normalized * 1e-3f, r.direction);
            }
            return null;
        }

        // the grabs the overlay shows and a right press can release, read at most every GrabsSeconds (and after a session ends)
        readonly List<DrapeGrabRow> grabs = new List<DrapeGrabRow>();
        float grabsAt;

        void ReadGrabs(bool now)
        {
            float t = Time.realtimeSinceStartup;
            if (!now && t < grabsAt) return;
            grabsAt = t + GrabsSeconds;
            grabs.Clear();
            var cp = DrapeCalls.Part(ctx);
            if (cp == null) return;
            foreach (var node in cp.ClothCharacters())
                foreach (var g in DrapeCalls.Grabs(ctx, node))
                    if (!DrapeUndress.IsReleasing(g.NodeId, g.Key, g.Grab)) grabs.Add(g);
        }

        // the garment whose vertex map and particles (in pos) the last handle read, within one pass over the grabs; each pass sets handleRead false first
        bool handleRead;
        string handleNode;
        ClothGarmentKey handleKey;
        int[] handleMap;
        int handleN;

        /// <summary>The world position of a grab's centre now; false when its garment is not built.</summary>
        bool HandleOf(DrapeGrabRow g, out Vector3 at)
        {
            at = default;
            if (!handleRead || g.NodeId != handleNode || !g.Key.Equals(handleKey))
            {
                // the next grab of the same garment reads the same map and the same positions
                handleRead = true;
                handleNode = g.NodeId;
                handleKey = g.Key;
                var cp = DrapeCalls.Part(ctx);
                handleMap = cp?.ParticleOfVertex(g.NodeId, g.Key);
                handleN = Read(g.NodeId, g.Key, false);
            }
            var map = handleMap;
            int n = handleN;
            if (map == null || g.Vertex < 0 || g.Vertex >= map.Length) return false;
            int i = map[g.Vertex];
            if (i < 0 || i >= n) return false;
            at = pos[i];
            return true;
        }

        // a right press in Grab mode: the grab whose handle lies nearest the pointer's ray, within the size, is released («Release grab»)
        bool ReleaseHandle(in ToolPointer p)
        {
            ReadGrabs(true);
            var d = p.Ray.direction.normalized;
            float best = DrapeToolValues.Radius;
            DrapeGrabRow pick = null;
            handleRead = false;
            foreach (var g in grabs)
            {
                if (!HandleOf(g, out var at)) continue;
                var w = at - p.Ray.origin;
                float t = Vector3.Dot(w, d);
                if (t <= 0f) continue;
                float off = (w - d * t).magnitude;
                if (off <= best) { best = off; pick = g; }
            }
            if (pick == null) return false;
            var r = DrapeUndress.Release(ctx, pick.NodeId, pick.Key, pick.Grab);
            if (r != null && !r.Ok) Refuse(r);
            grabsAt = 0f;
            press = new Press { Node = pick.NodeId, Key = pick.Key, Button = p.Button, Dead = true };   // the release does nothing more
            Claimed++;
            return true;
        }

        // ------------------------------------------------------------ the garment of the press alone

        static int[] TrianglesOf(Renderer r)
        {
            var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r != null ? r.GetComponent<MeshFilter>()?.sharedMesh : null;
            if (!mesh) return null;
            try { return mesh.triangles; }
            catch (Exception) { return null; }
        }

        /// <summary>The particles of a garment as they stand now (a drape's skinned now; a session's own): the count read into <see cref="pos"/> and the flags.</summary>
        int Read(string node, ClothGarmentKey key, bool flags)
        {
            var cp = DrapeCalls.Part(ctx);
            var inst = cp?.Instance(node, key);
            if (inst == null) return 0;
            int n = inst.Particles;
            if (pos.Length < n) pos = new Vector3[n];
            if (flags && frozen.Length < n)
            {
                frozen = new bool[n];
                mult = new byte[n];
            }
            return cp.ReadParticles(node, key, pos, flags ? frozen : null, flags ? mult : null);
        }

        // across the ray: two axes at right angles to it, a particle's place on them (a triangle with its three corners on one side cannot be hit)
        float[] acrossX = new float[0], acrossY = new float[0];

        /// <summary>
        /// The ray against the press's garment alone, its triangles at the particles as they stand: the nearest point and the nearest render vertex of the triangle hit
        /// (a back triangle of a double-sided copy counts as its front). A copy that cannot be read falls back to the particle nearest the ray within half the size.
        /// </summary>
        bool TargetPick(Press pr, Ray ray, out Vector3 point, out int vertex)
        {
            point = default;
            vertex = -1;
            int n = Read(pr.Node, pr.Key, false);
            var map = pr.Map;
            if (n == 0 || map == null || map.Length == 0) return false;
            int nv = map.Length;
            var d = ray.direction.normalized;
            var o = ray.origin;
            if (pr.Tris == null)
            {
                float best = float.PositiveInfinity, tol = DrapeToolValues.Radius * 0.5f;
                int bestV = -1;
                for (int v = 0; v < nv; v++)
                {
                    int i = map[v];
                    if (i < 0 || i >= n) continue;
                    var w = pos[i] - o;
                    float t = Vector3.Dot(w, d);
                    if (t <= 0 || t >= best || (w - d * t).sqrMagnitude > tol * tol) continue;
                    best = t;
                    bestV = v;
                }
                if (bestV < 0) return false;
                point = o + d * best;
                vertex = bestV;
                return true;
            }
            if (acrossX.Length < n)
            {
                acrossX = new float[n];
                acrossY = new float[n];
            }
            var a = Vector3.Cross(d, Mathf.Abs(d.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
            var b = Vector3.Cross(d, a);
            for (int i = 0; i < n; i++)
            {
                var w = pos[i] - o;
                acrossX[i] = Vector3.Dot(w, a);
                acrossY[i] = Vector3.Dot(w, b);
            }
            const float margin = 1e-4f;
            var tris = pr.Tris;
            float tBest = float.PositiveInfinity;
            int found = -1;
            for (int k = 0; k + 2 < tris.Length; k += 3)
            {
                int ia = ParticleAt(map, tris[k], n), ib = ParticleAt(map, tris[k + 1], n), ic = ParticleAt(map, tris[k + 2], n);
                if (ia < 0 || ib < 0 || ic < 0) continue;
                float xa = acrossX[ia], xb = acrossX[ib], xc = acrossX[ic];
                if ((xa > margin && xb > margin && xc > margin) || (xa < -margin && xb < -margin && xc < -margin)) continue;
                float ya = acrossY[ia], yb = acrossY[ib], yc = acrossY[ic];
                if ((ya > margin && yb > margin && yc > margin) || (ya < -margin && yb < -margin && yc < -margin)) continue;
                if (Hit(o, d, pos[ia], pos[ib], pos[ic], out float t) && t < tBest)
                {
                    tBest = t;
                    found = k;
                }
            }
            if (found < 0) return false;
            point = o + d * tBest;
            float best2 = float.PositiveInfinity;
            for (int c = 0; c < 3; c++)
            {
                int v = Front(tris[found + c], nv);
                float dd = (pos[map[v]] - point).sqrMagnitude;
                if (dd < best2) { best2 = dd; vertex = v; }
            }
            return true;
        }

        // a copy's vertex as the drape's: a double-sided copy's back half (n + i) is vertex i
        static int Front(int v, int nv) => v >= nv ? v - nv : v;

        static int ParticleAt(int[] map, int v, int n)
        {
            v = Front(v, map.Length);
            if (v < 0 || v >= map.Length) return -1;
            int i = map[v];
            return i >= 0 && i < n ? i : -1;
        }

        /// <summary>Möller–Trumbore, both faces.</summary>
        static bool Hit(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0;
            var e1 = b - a;
            var e2 = c - a;
            var p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-12f) return false;
            float inv = 1f / det;
            var s = o - a;
            float u = Vector3.Dot(s, p) * inv;
            if (u < 0 || u > 1) return false;
            var q = Vector3.Cross(s, e1);
            float w = Vector3.Dot(d, q) * inv;
            if (w < 0 || u + w > 1) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > 0;
        }

        // ------------------------------------------------------------ buttons

        /// <summary>The render vertex of a release's pick on the press's garment (a double-sided back triangle as its front); false when the pick met anything else.</summary>
        bool ReleaseVertex(Press pr, ToolPick hit, out int vertex)
        {
            vertex = -1;
            var cp = DrapeCalls.Part(ctx);
            if (cp == null || hit == null || !hit.Hit || hit.Renderer == null) return false;
            if (!cp.HitOf(hit.Renderer, hit.Triangle, hit.Point, out var h) || h.NodeId != pr.Node || !h.Key.Equals(pr.Key)) return false;
            vertex = h.Vertex;
            return vertex >= 0;
        }

        ClothDefinition DefinitionOf(string node, ClothGarmentKey key)
        {
            var e = DrapeCalls.Block(ctx, node)?.Find(key);
            if (e == null) return null;
            if (def != null && defKey.Equals(key) && string.Equals(defName, e.Def, StringComparison.Ordinal)) return def;
            var d = ClothEdits.DefinitionOf(e, ctx.Model.File?.Res, out _);
            def = d;
            defKey = key;
            defName = e.Def;
            return d;
        }

        // a right press in Button mode: the seam or button whose end lies nearest the point, within the size
        bool RemoveButton(Press pr, Vector3 at)
        {
            var d = DefinitionOf(pr.Node, pr.Key);
            int n = Read(pr.Node, pr.Key, false);
            if (d == null || n == 0 || pr.Map == null) return false;
            float best = DrapeToolValues.Radius;
            ClothSeam pick = null;
            foreach (var s in d.AppliedSeams())
            {
                foreach (int v in new[] { s.A, s.B })
                {
                    int i = v >= 0 && v < pr.Map.Length ? pr.Map[v] : -1;
                    if (i < 0 || i >= n) continue;
                    float dist = Vector3.Distance(pos[i], at);
                    if (dist <= best) { best = dist; pick = s; }
                }
            }
            if (pick == null) return false;
            ctx.ShowResult(DrapeCalls.ButtonRemove(ctx, pr.Node, pr.Key, pick.A, pick.B));
            pr.Dead = true;   // the release does nothing more
            press = pr;
            Claimed++;
            return true;
        }

        // ------------------------------------------------------------ keys

        public override bool Key(string key, ToolMods mods)
        {
            if (press != null) return false;
            string label = KeyNames.Display(key, ctx.Keys.Layout);
            int dir = label == "[" ? -1 : label == "]" ? 1 : 0;
            if (dir == 0) return false;
            if (mods == ToolMods.Shift)
            {
                if (Mode == ModeDrag || Mode == ModeSlide || Mode == ModeGrab) DrapeToolValues.SetDragStrength((float)Math.Round(DrapeToolValues.DragStrength + dir * StrengthStep, 4));
                else DrapeToolValues.SetStrokeStrength((float)Math.Round(DrapeToolValues.StrokeStrength + dir * StrengthStep, 4));
                return true;
            }
            if (mods != ToolMods.None) return false;
            DrapeToolValues.SetRadius(DrapeToolValues.Radius * (dir < 0 ? SizeDown : SizeUp));
            return true;
        }

        // ------------------------------------------------------------ the field by itself (7.2 trial 2)

        float nextAutoBake;

        // every frame while the tool runs (whether the view draws or not): a press may come on any character with cloth, so each is watched (sampled every
        // frame), and a still one without a field for its pose gets its bake
        void Idle()
        {
            part?.WatchAll();
            AutoBakeNow();
            if (Mode == ModeGrab || DrapeUndress.GrabsShown) ReadGrabs(false);   // (7.3) the handles the overlay shows
            ReadPieces();   // (7.3) the listed pieces' particles the overlay outlines
        }

        // (7.3) the particles of the pieces the panel lists (where they stand now), read at most every GrabsSeconds
        readonly List<Vector3[]> pieces = new List<Vector3[]>();
        float piecesAt;

        void ReadPieces()
        {
            float t = Time.realtimeSinceStartup;
            if (t < piecesAt) return;
            piecesAt = t + GrabsSeconds;
            pieces.Clear();
            var cp = DrapeCalls.Part(ctx);
            if (cp == null || !DrapeUndress.PiecesShown(out var node, out var key, out _)) return;
            var list = cp.Pieces(node, key);
            if (list == null) return;
            foreach (var pc in list)
            {
                var x = cp.PieceParticles(node, key, pc.Index);
                if (x != null && x.Length > 0) pieces.Add(x);
            }
        }

        // (7.3) the openings' rings of one garment (Slide's overlay): the particles of each ring, read again when the garment or its topology changes
        string ringsNode;
        ClothGarmentKey ringsKey;
        long ringsTopology = long.MinValue;
        readonly List<int[]> rings = new List<int[]>();

        void ReadRings(string node, ClothGarmentKey key)
        {
            long t = TopologyOf(node, key);
            if (node == ringsNode && key.Equals(ringsKey) && t == ringsTopology) return;
            ringsNode = node;
            ringsKey = key;
            ringsTopology = t;
            rings.Clear();
            foreach (var o in DrapeCalls.Openings(ctx, node, key)) if (o.Particles != null && o.Particles.Length > 1) rings.Add(o.Particles);
        }
        /// <summary>Bakes the tool asked by itself while it ran.</summary>
        public int AutoBakes { get; private set; }

        // four times a second of real time: a bake for each character with still cloth that has stood still for 0.5 s with no field for its pose, once per still
        // period (shared with the panel; the panel may be hidden behind another panel while the tool runs)
        void AutoBakeNow()
        {
            float now = Time.realtimeSinceStartup;
            if (part == null || !DrapePanel.AutoBake || press != null || now < nextAutoBake) return;
            nextAutoBake = now + DrapePanel.RefreshSeconds;
            foreach (var node in part.ClothCharacters())
            {
                if (!part.AutoBakeDue(node)) continue;
                AutoBakes++;
                var r = DrapeCalls.Bake(ctx, node);
                if (!r.Ok) ctx.ShowResult(r);
            }
        }

        // ------------------------------------------------------------ the hover

        void Hover(in ToolPointer p)
        {
            float now = Time.realtimeSinceStartup;
            if (now < nextHover) return;
            nextHover = now + HoverSeconds;
            HoverPicks++;
            var hit = p.Hit;
            DrapeHit h;
            hoverOn = IsBrushEdit(Mode) ? UsableEdit(hit, out h) : Usable(hit, out h, false);   // (7.3a) a mend or weak-spot stroke needs no body field
            if (!hoverOn) return;
            hoverNode = h.NodeId;
            hoverKey = h.Key;
            hoverPoint = hit.Point;
            if (Mode == ModeSlide) ReadRings(h.NodeId, h.Key);   // (7.3) read here, on a pointer event, not in Draw
        }

        // ------------------------------------------------------------ the view

        public override void Draw(IToolDraw d)
        {
            StatusLine();
            DrawnRing = DrawnCrosses = DrawnLines = 0;
            DrawnOpenings = DrawnStroke = DrawnGrabs = DrawnWeakSpots = 0;
            var cam = Cam;
            if (!cam) return;
            var t = cam.transform;
            var eye = t.position;
            var pr = press != null && !press.Dead ? press : null;
            // (7.3) the grabs' handles and a line to each target: in Grab mode, and while the panel's «Grabs» list is open; the listed pieces' particles
            if (Mode == ModeGrab || DrapeUndress.GrabsShown) DrawGrabs(d, eye);
            DrawPieces(d, eye);
            string node;
            ClothGarmentKey key;
            Vector3 at;
            if (pr != null)
            {
                node = pr.Node;
                key = pr.Key;
                at = Drags(pr.Session) ? pr.Target : pr.Point;
            }
            else if (hoverOn && DrapeCalls.Part(ctx)?.Instance(hoverNode, hoverKey) != null)
            {
                node = hoverNode;
                key = hoverKey;
                at = hoverPoint;
            }
            else return;
            var c = DrapeOverlay.ColourOf(Mode);
            DrawnRing = DrapeOverlay.Ring(d, at, t.right, t.up, Mode == ModeTear ? TearShare * DrapeToolValues.Radius : Mode == ModeGrab || Mode == ModeCut
                ? GrabShare * DrapeToolValues.Radius : DrapeToolValues.Radius, c);
            DrapeOverlay.Cross(d, at, eye, DrapeOverlay.PointerArm, c);
            DrawnLines += 3;
            bool flags = Mode == ModeFreeze || Mode == ModePin;
            if (pr == null && !flags && Mode != ModeButton && Mode != ModeSlide && Mode != ModeWeakSpots) return;
            int n = Read(node, key, flags);
            if (n == 0) return;
            if (pr != null && (pr.Session == DrapeModes.Drag || pr.Session == DrapeModes.Grab) && pr.Centre >= 0 && pr.Centre < n)
            {
                d.Line(pos[pr.Centre], pr.Target, Mode == ModeGrab ? DrapeOverlay.Grab : DrapeOverlay.Drag);
                DrawnLines++;
            }
            if (Mode == ModeSlide && node == ringsNode && key.Equals(ringsKey))
            {
                // the openings' rings where the garment stands now
                foreach (var ring in rings)
                {
                    int room0 = DrapeOverlay.ViewLines - (Used);
                    int drawn = DrapeOverlay.Polyline(d, pos, ring.Length, k => ring[k] < n ? ring[k] : -1, true, DrapeOverlay.Opening, room0);
                    DrawnOpenings += drawn;
                    DrawnLines += drawn;
                }
            }
            if (pr != null && pr.Line.Count > 1)
            {
                // the stroke of a tear or the line of a cut; (7.3a) a mend or weak-spot stroke in its mode's colour
                var line = pr.Line;
                if (strokeBuf.Length < line.Count) strokeBuf = new Vector3[Math.Max(line.Count, 2 * strokeBuf.Length)];
                line.CopyTo(strokeBuf);
                DrawnStroke = DrapeOverlay.Polyline(d, strokeBuf, line.Count, k => k, false, IsBrushEdit(Mode) ? c : DrapeOverlay.Stroke, DrapeOverlay.ViewLines - (Used));
                DrawnLines += DrawnStroke;
            }
            int room = DrapeOverlay.CrossesAfter(Used);   // no cross the view would drop
            if (Mode == ModeFreeze) DrawnCrosses = DrapeOverlay.Crosses(d, pos, n, i => frozen[i], i => DrapeOverlay.Freeze, at, eye, room);
            else if (Mode == ModePin) DrawnCrosses = DrapeOverlay.Crosses(d, pos, n, i => mult[i] < 100, i => DrapeOverlay.PinColour(mult[i]), at, eye, room);
            else if (Mode == ModeButton) DrawSeams(d, node, key, n, pr);
            else if (Mode == ModeWeakSpots) DrawnWeakSpots = DrawWeakSpots(d, node, key, n, at, eye, room);
        }

        // (7.3a) the weak-spot paint of the garment under the pointer or the press: its definition's bytes and the vertex-to-particle map, read at most every
        // GrabsSeconds (and after a stroke); per particle the painted value farthest from neutral
        float paintAt;
        string paintNode;
        ClothGarmentKey paintKey;
        int[] paintMap;
        byte[] paintBytes;
        int[] shade = new int[0];

        int DrawWeakSpots(IToolDraw d, string node, ClothGarmentKey key, int n, Vector3 at, Vector3 eye, int room)
        {
            float t = Time.realtimeSinceStartup;
            if (t >= paintAt || node != paintNode || !key.Equals(paintKey))
            {
                paintAt = t + GrabsSeconds;
                paintNode = node;
                paintKey = key;
                paintMap = DrapeCalls.Part(ctx)?.ParticleOfVertex(node, key);
                paintBytes = DefinitionOf(node, key)?.WeakSpots;
            }
            if (paintMap == null || paintBytes == null || n <= 0) return 0;
            if (shade.Length < n) shade = new int[n];
            Array.Clear(shade, 0, n);
            int m = Math.Min(paintBytes.Length, paintMap.Length);
            for (int v = 0; v < m; v++)
            {
                int i = paintMap[v];
                if (i < 0 || i >= n) continue;
                int dv = paintBytes[v] - ClothWeakSpots.Neutral;
                if (Math.Abs(dv) > Math.Abs(shade[i])) shade[i] = dv;
            }
            var w = DrapeOverlay.WeakSpot;
            return DrapeOverlay.Crosses(d, pos, n, i => shade[i] != 0, i =>
            {
                if (shade[i] < 0) return DrapeOverlay.WeakSpotLow;
                float k = 0.5f + 0.5f * Mathf.Clamp01(shade[i] / 127f);
                return new Color(w.r * k, w.g * k, w.b * k, 1f);
            }, at, eye, room);
        }

        // the view's lines the last Draw issued so far (a cross is three)
        int Used => DrawnRing + DrawnLines + DrawnGrabs * 4 + DrawnPieces * DrapeOverlay.CrossLines;

        /// <summary>(7.3) The crosses the last Draw issued for the listed pieces.</summary>
        public int DrawnPieces { get; private set; }

        // (7.3) a cross per particle of each listed piece (its outline), at most a quarter of the frame's lines
        void DrawPieces(IToolDraw d, Vector3 eye)
        {
            DrawnPieces = 0;
            int room = DrapeOverlay.CrossesAfter(DrapeOverlay.ViewLines * 3 / 4);
            foreach (var x in pieces)
                for (int i = 0; i < x.Length && DrawnPieces < room; i++)
                {
                    DrapeOverlay.Cross(d, x[i], eye, DrapeOverlay.ParticleArm, DrapeOverlay.Piece);
                    DrawnPieces++;
                }
        }

        // (7.3) a cross at each grab's centre and a line to where its target is now (a target gone: the cross alone)
        void DrawGrabs(IToolDraw d, Vector3 eye)
        {
            handleRead = false;
            foreach (var g in grabs)
            {
                if (DrapeUndress.IsReleasing(g.NodeId, g.Key, g.Grab) || !HandleOf(g, out var at)) continue;
                DrapeOverlay.Cross(d, at, eye, DrapeOverlay.ParticleArm, DrapeOverlay.Grab);
                if (g.Target?.At is Vector3 to) d.Line(at, to, DrapeOverlay.Grab);
                DrawnGrabs++;
            }
        }

        // the seams broken now (DrawSeams, every frame): reused
        readonly HashSet<int> brokenSet = new HashSet<int>();

        void DrawSeams(IToolDraw d, string node, ClothGarmentKey key, int n, Press pr)
        {
            var map = pr?.Map ?? DrapeCalls.Part(ctx)?.ParticleOfVertex(node, key);
            var def0 = DefinitionOf(node, key);
            if (map == null || def0 == null) return;
            var broken = brokenSet;
            broken.Clear();
            var brokenNow = DrapeCalls.Part(ctx)?.BrokenNow(node, key);
            if (brokenNow != null) foreach (var x in brokenNow) broken.Add(x);
            int k = 0;
            foreach (var s in def0.AppliedSeams())
            {
                int a = s.A >= 0 && s.A < map.Length ? map[s.A] : -1, b = s.B >= 0 && s.B < map.Length ? map[s.B] : -1;
                if (a >= 0 && a < n && b >= 0 && b < n)
                {
                    d.Line(pos[a], pos[b], broken.Contains(k) ? DrapeOverlay.Broken : DrapeOverlay.Intact);
                    DrawnLines++;
                }
                k++;
            }
            if (pr != null && pr.A >= 0 && pr.A < map.Length && map[pr.A] >= 0 && map[pr.A] < n)
            {
                d.Line(pos[map[pr.A]], pr.Point, DrapeOverlay.Button);   // the button being made, to the pointer
                DrawnLines++;
            }
        }

        // the status line says why a press would not be taken; with nothing to say it shows the mode's hint
        void StatusLine()
        {
            var bar = ctx.Shell?.StatusBar;
            if (bar == null) return;
            string note = NoteKey;
            // (7.3) a refusal's own words, then what runs on the character of the press or the hover (taking off, finishing a slide, following, a note)
            string node = press?.Node ?? lastNode ?? (hoverOn ? hoverNode : null);
            string want = StatusText ?? RefusalText ?? (note != null ? ctx.L10n.Get(note) : null) ?? (node != null ? DrapeUndress.Line(ctx, node) : null)
                ?? ctx.Tools.HintText ?? "";
            if (bar.Hint.text != want) bar.Hint.text = want;
            var show = want.Length > 0 ? UnityEngine.UIElements.DisplayStyle.Flex : UnityEngine.UIElements.DisplayStyle.None;
            if (bar.Hint.style.display != show) bar.Hint.style.display = show;
        }
    }
}
