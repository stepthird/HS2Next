// The drape session (7.2): one character's garment worked by hand or by a command, solved quasi-statically by the foundation's step.
//   inputs     copied at the frame of the request, as a settle's (the still garments' skin matrices, the field of that pose, the lower layers, the
//              obstacles, the other characters' shapes, the plugin colliders, the floor patch); the target's start is its drape skinned with them
//   the solve  the edit solve as ruled (spec 7.4a, Rule P2b): a drag's steps without gravity, quasi-static, the max distance lifted, friction 0, the
//              compression allowance and the drape's own rests taken at the gesture's start (the shrink, 0 by default, on edges that both moved since);
//              frozen particles held where the session found them; only the target solves
//   modes      drag (a grab moved along the hand's or the command's points), freeze and thaw, pin and unpin (the definition's multipliers), push and
//              pull (along the body field), smooth (one Laplacian step) and restore (towards the source); only a drag solves while held, a stroke's
//              brush moves the particles directly; button (the Button mode's fastening, 7.2 trial): two grabs bring two points within the closed gap
//              (2 x the garment's thickness), then a button joins them (it breaks at its rest + 0.05 units); not within the gap in time: cancelled
//   release    a drag's release or the end of a stroke that moved particles: contacts-only passes (at most 8), the stretch, bending and island-attach
//              rests re-taken from that shape (plastic), then the relax with 7.1's friction; a pull's pushed-in particles keep their depth (their
//              contact references re-taken before the passes, 7.2 trial)
//   the clock  each frame in ClothPart.LateApply: an interactive session solves whole steps until cloth.toolFrameMs (at least one), a scripted one
//              runs its points with a fixed number of steps each whatever the budget (the steps split over frames give the same bits)
//   the end    a release (and the relax, up to cloth.toolRelaxSteps steps or 7.1's criterion) then the commit: the shape inverted to bind space with
//              the request's matrices becomes the drape (frozen set and weights kept), pins the definition, broken seams the entry's, as ONE entry
//              with the caller's options; a cancel puts everything back from the block (no entry)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>A session on one still instance of a character (the character holds at most one).</summary>
    internal sealed partial class DrapeSession : IDisposable
    {
        /// <summary>The grab id of a session's drag (the entry's saved grabs use 1 and up); a button's second end takes the next id.</summary>
        public const int GrabId = 0x7202, GrabIdB = GrabId + 1;
        /// <summary>A fastened button (7.2 trial, the lead's rulings): the closed gap in the garment's thicknesses; its give before it breaks (units
        /// over its rest); its grabs' targets move in stages of at most this many units (each with <see cref="DrapeBegin.StepsPer"/> steps); after the
        /// stages, at most this many steps more bring the ends within the gap.</summary>
        public const float ButtonGapThicknesses = 2f, ButtonGive = 0.05f, ButtonStage = 0.05f;
        public const int ButtonHoldSteps = 120;

        public readonly ClothChara C;
        public readonly ClothInstance Target;
        public readonly DrapeBegin B;
        public readonly ExecuteOptions O;
        public readonly string Mode;
        public readonly DrapeRun Run;
        public readonly DrapeSessionResult Result;
        /// <summary>The request frame's inputs (a settle's snapshot; its queue is the target).</summary>
        public ClothChara.Settle In;
        public bool Scripted => B.Points != null || IsButton || (IsSlide && (!float.IsNaN(B.By) || B.To.HasValue)) || GrabScripted || B.Quick != null;
        public bool Started => In != null && In.Started;
        public bool Released, Relaxing;
        public ClothParams Prm;
        public NativeArray<float4x4> Skin;
        public NativeArray<float3> SourceW;
        /// <summary>The gesture's start: the target's drape skinned with the request's matrices (the drag's rests, spec 7.4a).</summary>
        public NativeArray<float3> StartW;
        /// <summary>The relax's values: <see cref="Prm"/> with 7.1's friction and the re-taken island-attach rests.</summary>
        public ClothParams RelaxPrm;
        // drag
        public int Centre = -1;
        public float3 CentreStart;
        bool grabbed;
        float3 lastTarget;
        // strokes
        NativeArray<float> weights;
        NativeArray<byte> front;
        NativeArray<float> multipliers;
        NativeArray<byte> crease;
        public bool MultipliersChanged, PositionsChanged, FrozenChanged;
        readonly HashSet<int> touched = new HashSet<int>();
        // scripted progress
        int point, stepsLeft;
        bool pointApplied;
        // button: the ends (particles), the targets' stages, the steps held after them, the gap, the break ratio given; why it cannot begin (null: it can)
        int endA = -1, endB = -1, held;
        readonly List<(float3 a, float3 b)> stages = new List<(float3, float3)>();
        public float Gap, ButtonBreak;
        public string ButtonWhy;
        ClothSettle relaxRun;
        public readonly long T0 = Stopwatch.GetTimestamp();
        // 7.3: a take-off's stages, its run, its begin, its part and the part's renderers left out; stage D running; a slide's ring move
        internal ClothTakeOffRun TakeOff;
        internal TakeOffRun TakeOffRun;
        internal TakeOffBegin TakeOffBegin;
        internal string TakeOffPart;
        internal readonly List<GameObject> LeftOutObjects = new List<GameObject>();
        /// <summary>The take-off's stage D runs (C's delegate, contract T2): FinishSessionNow answers true and changes nothing; the sync leaves its instances.</summary>
        internal bool InStageD;
        internal ClothRingMove Ring;
        /// <summary>A slide's opening (the 03:21 / 03:36 rules), why it cannot begin (null: it can) and the code; the press's arclength on the path (the tool's
        /// slide); the catch-up after the release (spec 7.2 item 6) and the relax asked at the release.</summary>
        internal ClothOpeningRow SlideOpening;
        internal string SlideWhy, SlideWhyCode;
        float slidePressS;
        internal bool CatchingUp, CatchUpRelax;

        public DrapeSession(ClothChara c, ClothInstance target, DrapeBegin b, ExecuteOptions o, DrapeRun run = null)
        {
            Run = run ?? new DrapeRun();
            C = c;
            Target = target;
            B = b;
            O = o;
            Mode = b.Mode;
            Result = new DrapeSessionResult { Key = target.Key, Mode = b.Mode, Quick = b.Quick };
            GrabWork = DrapeGrabWork.Of(b);   // 7.3: a follow's or a grab's release (ClothFollow.cs)
        }

        public int Steps => Result.Steps + Result.RelaxSteps;
        public bool IsDrag => Mode == DrapeModes.Drag || IsGrabPress;   // 7.3: the tool's «Grab» press is a drag until its release (ClothFollow.cs)
        public bool IsFreeze => Mode == DrapeModes.Freeze || Mode == DrapeModes.Thaw;
        public bool IsPin => Mode == DrapeModes.Pin || Mode == DrapeModes.Unpin;
        public bool IsPush => Mode == DrapeModes.Push || Mode == DrapeModes.Pull;
        public bool IsSmooth => Mode == DrapeModes.Smooth;
        public bool IsRestore => Mode == DrapeModes.Restore;
        public bool IsButton => Mode == DrapeModes.Button;
        public bool IsSlide => Mode == DrapeModes.Slide;
        // 7.3: tears (spec 8.2-8.5)
        public bool IsTear => Mode == DrapeModes.Tear;
        public bool IsCut => Mode == DrapeModes.Cut;
        public bool IsHole => Mode == DrapeModes.Hole;
        public bool IsTearOp => IsTear || IsCut || IsHole;
        /// <summary>The tool's «Tear» stroke (its points on the garment, collected until the release).</summary>
        internal readonly List<float3> Stroke = new List<float3>();
        /// <summary>Why a tear, cut or hole was refused (cloth.limit, ...); null when it applied or did nothing.</summary>
        internal string TearWhy;
        readonly HashSet<int> stretchSplit = new HashSet<int>();
        /// <summary>An interactive session's stretch candidates of this frame: the report of the frame's latest step that had one (split after the frame's steps).</summary>
        readonly List<ClothTearCandidate> frameReport = new List<ClothTearCandidate>();
        bool tearDone, stretchOff, stretchOp, tearMade;
        /// <summary>(7.3a, spec 8.3) The running stretch tear: the gesture's tip flags (both particles of every split it made), handed to the report with
        /// ClothParams.TearRuns when the garment's `tearRuns` is on; null otherwise (7.3's key).</summary>
        ClothTearTips tips;
        /// <summary>(7.3, the lead's ruling 06:45 (4)) The tear, cut or hole ran and touched nothing: no operation, no entry (EndNothing).</summary>
        internal bool TearNothing;
        /// <summary>(7.3a) The last operation's own time on the instance (Retopo: the torn arrays, the copy, the graph), milliseconds.</summary>
        internal double LastApplyMs;

        /// <summary>The pin multipliers as the session holds them (per render vertex, 0-255 as floats); not created for other modes.</summary>
        public NativeArray<float> Multipliers => multipliers;

        // ------------------------------------------------------------ the start (the field is there)

        /// <summary>The target at its drape as the request's matrices skin it (the colliders and <see cref="Prm"/> set first), the mode's own state.</summary>
        public void Start()
        {
            var sim = Target.Sim;
            In.Skins.TryGetValue(Target, out Skin);
            Target.Anchors(In.Col, Prm, Skin);
            sim.State.ResetToAnchors();
            sim.State.HoldFrozenHere();
            In.Grabs.TryGetValue(Target, out var points);
            Target.RegrabHere(points);
            int np = sim.Graph.ParticleCount;
            SourceW = new NativeArray<float3>(np, Allocator.Persistent);
            Target.SourceAt(Skin, SourceW);
            StartW = new NativeArray<float3>(sim.State.X, Allocator.Persistent);
            StartRests();
            weights = new NativeArray<float>(np, Allocator.Persistent);
            if (B.Eye.HasValue && (IsFreeze || IsPin)) front = new NativeArray<byte>(np, Allocator.Persistent);
            if (IsPin)
            {
                var bytes = Target.Definition.MultipliersOrDefault();
                using (var nb = new NativeArray<byte>(bytes, Allocator.TempJob))
                {
                    multipliers = new NativeArray<float>(bytes.Length, Allocator.Persistent);
                    ClothBrush.MultiplierFloats(nb, multipliers);
                }
            }
            if (StartGrabWork()) return;   // 7.3: a follow, a grab's release, a grab press over the limit (ClothFollow.cs)
            if (IsButton) { StartButton(); return; }
            if (IsSlide) { StartSlide(); return; }
            if (IsDrag)
            {
                Centre = B.Centre >= 0 && B.Centre < np && IsFree(B.Centre) ? B.Centre : NearestFree(B.At);
                if (Centre < 0) return;
                CentreStart = sim.State.X[Centre];
                Result.Centre = sim.Graph.ParticleVertex[Centre];
                sim.Grabs.Add(GrabId, sim.State, Centre, B.Radius, ClothEditSolve.GrabCompliance(B.Strength));
                lastTarget = CentreStart;
                sim.Grabs.MoveTo(GrabId, lastTarget);
                sim.Grabs.Hold();
                grabbed = true;
            }
        }

        /// <summary>
        /// The button's start: its ends are the particles of the two render vertices; the meeting point is their midpoint, moved out of the body field to
        /// the contact distance when it lies nearer (at most 8 projections along the re-sampled gradient); each free end is grabbed (radius the size, at
        /// most half the ends' distance, so the two grabs share no particle) and its target moves in stages to a quarter of the gap from the meeting
        /// point (a held end stays and the free one comes to half the gap from it). Ends already within the gap need no step.
        /// </summary>
        void StartButton()
        {
            var sim = Target.Sim;
            var rp = sim.Graph.RenderToParticle;
            if (B.VertexA < 0 || B.VertexA >= rp.Length || B.VertexB < 0 || B.VertexB >= rp.Length) { ButtonWhy = "a button joins two vertices of the garment's " + rp.Length; return; }
            endA = rp[B.VertexA];
            endB = rp[B.VertexB];
            if (endA == endB) { ButtonWhy = "the two vertices are one particle of the cloth"; return; }
            bool freeA = IsFree(endA), freeB = IsFree(endB);
            if (!freeA && !freeB) { ButtonWhy = "both points are held (frozen or pinned)"; return; }
            var x = sim.State.X;
            float3 xa = x[endA], xb = x[endB];
            float d0 = math.distance(xa, xb);
            Gap = ButtonGapThicknesses * Target.Values.Thickness;
            Result.ButtonGap = Gap;
            Result.ButtonStart = d0;
            Result.Centre = B.VertexA;
            if (d0 <= Gap) return;
            float3 u = (xb - xa) / d0;
            float3 ta, tb;
            if (freeA && freeB)
            {
                float3 m = 0.5f * (xa + xb);
                var f = In.Field.Desc();
                float contact = C.Part.SceneValues.SkinOffset + Target.Values.Thickness * 0.5f;
                for (int k = 0; k < ClothBrush.PushPasses; k++)
                {
                    if (!ClothMath.SampleWorld(f, m, out float d, out float3 g) || !(d < contact)) break;
                    float gl = math.length(g);
                    if (gl < 1e-12f) break;
                    m += g / gl * (contact - d);
                }
                ta = m - u * (0.25f * Gap);
                tb = m + u * (0.25f * Gap);
            }
            else if (freeA) { ta = xb - u * (0.5f * Gap); tb = xb; }
            else { ta = xa; tb = xa + u * (0.5f * Gap); }
            float r = math.min(B.Radius, 0.5f * d0);
            float comp = ClothEditSolve.GrabCompliance(B.Strength);
            if (freeA) { sim.Grabs.Add(GrabId, sim.State, endA, r, comp); sim.Grabs.MoveTo(GrabId, xa); }
            if (freeB) { sim.Grabs.Add(GrabIdB, sim.State, endB, r, comp); sim.Grabs.MoveTo(GrabIdB, xb); }
            sim.Grabs.Hold();
            grabbed = true;
            int n = Math.Max(1, (int)math.ceil(math.max(math.distance(xa, ta), math.distance(xb, tb)) / ButtonStage));
            for (int k = 1; k <= n; k++)
            {
                float t = (float)k / n;
                stages.Add((math.lerp(xa, ta, t), math.lerp(xb, tb, t)));
            }
        }

        /// <summary>
        /// The slide's start (spec 7.2 with the lead's rules of 03:21, 03:36 and 03:40): the opening (its index; else for the tool's press the one whose ring
        /// passes within 3 x the radius of the press point; else the main band), its path, the move's length (a command's `by` in arclength, or `to`
        /// projected on the path; the tool's: its goal follows SessionMove), the hold (the opening's default, or Whole), the ring's grabs. A slide sees no floor.
        /// </summary>
        void StartSlide()
        {
            var sim = Target.Sim;
            var src = new NativeArray<float3>(sim.State.Count, Allocator.TempJob);
            List<ClothOpeningRow> rows;
            try
            {
                Target.SourceAt(Skin, src);
                rows = C.OpeningsIn(Target.Key.Part, sim.Graph, Target.Bones, src, sim.State.X, false, In.Field);
            }
            finally { src.Dispose(); }
            ClothOpeningRow o = null;
            if (B.Opening >= 0) o = rows.Find(r => r.Index == B.Opening);
            else if (!Scripted)
            {
                float best = 3f * B.Radius;
                float3 at = B.At;
                foreach (var r in rows)
                    foreach (int p in r.Particles)
                    {
                        float d = math.distance(sim.State.X[p], at);
                        if (d < best) { best = d; o = r; }
                    }
            }
            if (o == null && B.Opening < 0) o = rows.Find(r => r.Main);
            if (o == null || o.Path == null)
            {
                SlideWhyCode = CommandCodes.NotFound;
                SlideWhy = ClothFindings.NoOpening + ": " + (B.Opening >= 0 ? "no opening " + B.Opening + " on " : "no main opening on ") + Target.Key.Renderer;
                return;
            }
            SlideOpening = o;
            Result.Opening = o.Index;
            bool interactive = !Scripted;
            float3 centre = o.Centre;
            float len = interactive ? 0f : B.To.HasValue ? o.Path.Project(B.To.Value) - o.Path.Project(centre) : B.By;
            // 03:51 (3): a waist's `by` is clamped at its path's end (the feet)
            if (o.EndsAtFeet && !float.IsNaN(o.Remaining) && len > o.Remaining) { len = Math.Max(0f, o.Remaining); Result.AtEnd = true; }
            var hold = ClothRingMove.HoldOf(sim.Graph, o, B.Whole);
            float contact = C.Part.SceneValues.SkinOffset + Target.Values.Thickness * 0.5f;
            Ring = new ClothRingMove(sim, In.Col, o.Particles, o.Path, len, hold, ClothEditSolve.GrabCompliance(B.Strength > 0f ? B.Strength : ClothRingMove.RingStrength), contact,
                                     Math.Max(1, B.StepsPer), B.Stage, interactive);
            Ring.Floor = In.Floor;
            Ring.Field = In.Field;
            Ring.PartAt = p => { C.NearestPartName(p, out string part); return part; };
            if (Ring.Ring.Length == 0) { SlideWhyCode = CommandCodes.BadArgs; SlideWhy = "the opening has no free particle to move"; return; }
            if (interactive) slidePressS = o.Path.Project(B.At);
        }

        /// <summary>The tool's slide: the pointer's point on the drag plane projected on the opening's path sets the goal (arclength from the press).</summary>
        public void SlideToward(float3 point)
        {
            if (Ring == null || SlideOpening?.Path == null) return;
            Ring.SetGoal(SlideOpening.Path.Project(point) - slidePressS);
        }

        /// <summary>A command's slide: its stages and hold until the budget is spent (0: to the end), at least one step. True when it ended.</summary>
        bool AdvanceSlide(double budgetMs)
        {
            if (Ring == null) return true;
            var sw = Stopwatch.StartNew();
            while (true)
            {
                if (!Ring.BeforeStep()) return true;
                Step();
                if (Ring.AfterStep()) return true;
                if (budgetMs > 0 && sw.Elapsed.TotalMilliseconds >= budgetMs) return false;
            }
        }

        /// <summary>The catch-up after the tool's release (spec 7.2 item 6): the remaining stages to the release's goal and the hold (bounded by spec 6.3's
        /// count). True when it ended.</summary>
        public bool AdvanceCatchUp(double budgetMs)
        {
            if (Ring == null) return GrabCatchUp(budgetMs);   // 7.3: a grab press's hold after its release (ClothFollow.cs)
            var sw = Stopwatch.StartNew();
            bool done, stepped = false;
            while (true)
            {
                if (Ring.CaughtUp() || !Ring.BeforeStep()) { done = true; break; }
                Step();
                stepped = true;
                Result.CatchUpSteps++;
                if (Ring.AfterStep()) { done = true; break; }
                if (budgetMs > 0 && sw.Elapsed.TotalMilliseconds >= budgetMs) { done = false; break; }
            }
            // the catch-up's steps tear an armed garment once a frame (spec 6.2), as the held slide's own frames did (Step() already tears a scripted session)
            if (stepped && Prm.TearLimit > 0f && !Scripted && !stretchOff) StretchTear();
            return done;
        }

        /// <summary>The button's ends' distance now (units); 0 for any other mode.</summary>
        public float EndsApart => endA >= 0 && endB >= 0 && Target.Sim != null ? math.distance(Target.Sim.State.X[endA], Target.Sim.State.X[endB]) : 0f;

        /// <summary>The button's render vertices (the press's and the release's) when its session can run.</summary>
        public bool ButtonEnds(out int a, out int b)
        {
            a = B.VertexA;
            b = B.VertexB;
            return IsButton && ButtonWhy == null && endA >= 0 && endB >= 0;
        }

        bool IsFree(int i)
        {
            var s = Target.Sim.State;
            return s.InvMass[i] > 0f && !s.IsFrozen(i);
        }

        /// <summary>The free particle (not pinned, not frozen) nearest to <paramref name="at"/> where the target is now; -1 when none.</summary>
        int NearestFree(Vector3 at)
        {
            var x = Target.Sim.State.X;
            float3 p = at;
            int best = -1;
            float bd = float.PositiveInfinity;
            for (int k = 0; k < x.Length; k++)
            {
                if (!IsFree(k)) continue;
                float d = math.distance(x[k], p);
                if (d < bd) { bd = d; best = k; }
            }
            return best;
        }

        /// <summary>The particle nearest to <paramref name="at"/> (any); a scripted stroke's brush centre is its position.</summary>
        int Nearest(Vector3 at)
        {
            var x = Target.Sim.State.X;
            float3 p = at;
            int best = -1;
            float bd = float.PositiveInfinity;
            for (int k = 0; k < x.Length; k++)
            {
                float d = math.distance(x[k], p);
                if (d < bd) { bd = d; best = k; }
            }
            return best;
        }

        // ------------------------------------------------------------ the work

        /// <summary>The drag's rests: the gesture's start shape, the edges that both moved since shortened by the shrink (spec 7.4a).</summary>
        int StartRests() => ClothEditSolve.StartRests(Target.Sim.Graph, Target.Sim.State, StartW, Target.Values.Shrink, Target.Values.ShrinkMoved);

        /// <summary>One edit step of a drag (the rests from the gesture's start again, so edges that moved since shrink when the shrink is not 0).</summary>
        public void Step()
        {
            StartRests();
            Target.Sim.Step(In.Col, Prm);
            Result.Steps++;
            ClothPart.SessionStepProbe?.Invoke(C.NodeId, Target, Result.Steps);
            PositionsChanged = true;
            // a grab's target moves over the first step after a move, then holds
            if (grabbed) Target.Sim.Grabs.Hold();
            // 7.3 (spec 6.2, 8.2): an armed garment splits after every step of a command's gesture that reported; an interactive one keeps the report and
            // splits once a frame, after the frame's steps
            if (Prm.TearLimit > 0f && !stretchOff)
            {
                if (Scripted) StretchTear();
                else KeepReport();
            }
        }

        /// <summary>The last step's stretch report as the frame's candidates when it holds any (an interactive session; StretchTear takes them).</summary>
        void KeepReport()
        {
            var st = Target.Sim.State;
            if (!st.TearReport.IsCreated || st.TearReport.Length == 0) return;
            frameReport.Clear();
            for (int i = 0; i < st.TearReport.Length; i++) frameReport.Add(st.TearReport[i]);
        }

        /// <summary>The drag's target now (world).</summary>
        public void MoveTarget(float3 target)
        {
            if (!grabbed) return;
            Target.Sim.Grabs.MoveTo(GrabId, target);
            lastTarget = target;
        }

        /// <summary>
        /// A brush point: the weights around <paramref name="centre"/> (front only from the eye of the stroke's start for freeze and pin), then the mode's
        /// effect at the frame's time <paramref name="dt"/> (push and pull: <paramref name="amount"/> units at weight and strength 1). No solve step
        /// follows a stroke's point (spec 7.4a); its release does the passes, the re-take and the relax. The particles touched are counted. True when this
        /// point moved particles (push, pull, smooth, restore).
        /// </summary>
        public bool Brush(float3 centre, float dt, float amount)
        {
            var sim = Target.Sim;
            var x = sim.State.X;
            if (front.IsCreated) ClothBrush.FrontOnly(sim.Graph, x, In.Col, (float3)B.Eye.Value, centre, B.Radius, front);
            int n = ClothBrush.Weights(x, centre, B.Radius, IsFreeze, front, weights);
            if (n == 0) return false;
            bool moved = false;
            for (int i = 0; i < weights.Length; i++) if (weights[i] > 0f) touched.Add(i);
            Result.Touched = touched.Count;
            float s = B.Strength;
            if (IsFreeze) { if (ClothBrush.Freeze(sim.State, weights, Mode == DrapeModes.Freeze) > 0) FrozenChanged = true; }
            else if (IsPin) { if (ClothBrush.Pin(sim.Graph, weights, multipliers, s, dt, Mode == DrapeModes.Pin) > 0) MultipliersChanged = true; }
            else if (IsPush)
            {
                var sv = C.Part.SceneValues;
                float contact = sv.SkinOffset + Target.Values.Thickness * 0.5f;
                if (!crease.IsCreated) crease = new NativeArray<byte>(sim.State.Count, Allocator.Persistent);
                if (ClothBrush.Push(sim.State, In.Field.Desc(), weights, s, amount, Mode == DrapeModes.Push, contact, ClothBrush.PushFloor, out int shortOf, crease) > 0) moved = true;
                Result.PushShort += shortOf;
            }
            else if (IsSmooth) { if (ClothBrush.Smooth(sim.Graph, sim.State, weights, s, dt) > 0) moved = true; }
            else if (IsRestore) { if (ClothBrush.Restore(sim.State, SourceW, weights, s, dt) > 0) moved = true; }
            if (moved) PositionsChanged = true;
            return moved;
        }

        /// <summary>
        /// A scripted session's work until <paramref name="budgetMs"/> is spent (0: no limit), at least one unit: each point applied, then its steps.
        /// True when the points are done.
        /// </summary>
        public bool AdvanceScripted(double budgetMs)
        {
            if (GrabScripted) return AdvanceGrabWork(budgetMs);   // 7.3: a command's follow, a grab's release (ClothFollow.cs)
            if (IsTearOp) return RunTearOp(budgetMs);
            if (IsButton) return AdvanceButton(budgetMs);
            if (IsSlide) return AdvanceSlide(budgetMs);
            var sw = Stopwatch.StartNew();
            var pts = B.Points;
            while (point < pts.Count)
            {
                if (!pointApplied)
                {
                    float3 p = pts[point];
                    if (IsDrag) MoveTarget(p);
                    else
                    {
                        int c = Nearest(pts[point]);
                        if (c >= 0) Brush(Target.Sim.State.X[c], ClothBrush.CommandDt, IsPush ? B.Amount : 0f);
                    }
                    pointApplied = true;
                    stepsLeft = IsDrag ? Math.Max(1, B.StepsPer) : 0;
                }
                if (stepsLeft > 0) { Step(); stepsLeft--; }
                if (stepsLeft == 0) { point++; pointApplied = false; }
                if (budgetMs > 0 && sw.Elapsed.TotalMilliseconds >= budgetMs) return point >= pts.Count;
            }
            return true;
        }

        /// <summary>
        /// The button's work until <paramref name="budgetMs"/> is spent (0: no limit), at least one step: each stage's targets, then its steps; after the
        /// stages, steps while the ends are farther apart than the gap, at most <see cref="ButtonHoldSteps"/>. True when it is done.
        /// </summary>
        bool AdvanceButton(double budgetMs)
        {
            var sw = Stopwatch.StartNew();
            while (true)
            {
                if (point < stages.Count)
                {
                    if (!pointApplied)
                    {
                        Target.Sim.Grabs.MoveTo(GrabId, stages[point].a);
                        Target.Sim.Grabs.MoveTo(GrabIdB, stages[point].b);
                        pointApplied = true;
                        stepsLeft = Math.Max(1, B.StepsPer);
                    }
                    Step();
                    if (--stepsLeft == 0) { point++; pointApplied = false; }
                }
                else
                {
                    if (stages.Count == 0 || EndsApart <= Gap || held >= ButtonHoldSteps) return true;
                    Step();
                    held++;
                }
                if (budgetMs > 0 && sw.Elapsed.TotalMilliseconds >= budgetMs) return false;
            }
        }

        /// <summary>
        /// The button joined in the solver at the ends' distance now, so the relax keeps them together: the instance's seams again from the definition's
        /// pairs plus this one (the existing ones keep their rests and broken state), this one of kind fastened (its break tested at each step's end) with
        /// the distance now as its rest and a break ratio of 1 + <see cref="ButtonGive"/> / rest (it breaks at its rest + 0.05 units; the lead's rules).
        /// Returns that ratio, 0 when it is no button's.
        /// </summary>
        public float JoinButton()
        {
            if (!ButtonEnds(out int va, out int vb)) return 0f;
            var sim = Target.Sim;
            var old = sim.Seams;
            var seams = new List<ClothSeam>(Target.Definition.AppliedSeams());
            int nv = sim.Graph.RenderToParticle.Length;
            var pairs = new int2[seams.Count + 1];
            var brk = new float[seams.Count + 1];
            var kind = new byte[seams.Count + 1];
            for (int i = 0; i < seams.Count; i++)
            {
                pairs[i] = new int2(Mathf.Clamp(seams[i].A, 0, nv - 1), Mathf.Clamp(seams[i].B, 0, nv - 1));
                brk[i] = seams[i].Break;
                kind[i] = seams[i].Kind;
            }
            float rest = math.max(EndsApart, 1e-4f);
            float ratio = 1f + ButtonGive / rest;
            pairs[seams.Count] = new int2(va, vb);
            brk[seams.Count] = ratio;
            kind[seams.Count] = ClothSeam.KindFastened;   // = ClothSeams.KindStepEnd: its break tested at the step's end
            var s = ClothSeams.FromRenderPairs(sim.Graph, pairs, brk, kind);
            int k0 = old?.Count ?? 0;
            for (int i = 0; i < k0 && i < s.Count - 1; i++)
            {
                s.Rest[i] = old.Rest[i];
                s.Broken[i] = old.Broken[i];
            }
            s.Rest[s.Count - 1] = rest;
            sim.SetSeams(s);
            return ratio;
        }

        /// <summary>An interactive session's work this frame: a pressed drag solves whole steps until the budget (at least one); a stroke's points solve nothing.</summary>
        public void AdvanceInteractive(double budgetMs)
        {
            if (IsSlide)
            {
                if (Ring == null) return;
                var sws = Stopwatch.StartNew();
                do
                {
                    if (!Ring.BeforeStep()) break;
                    Step();
                    Ring.AfterStep();
                }
                while (budgetMs > 0 && sws.Elapsed.TotalMilliseconds < budgetMs);
                if (Prm.TearLimit > 0f && !stretchOff) StretchTear();
                return;
            }
            if (!IsDrag || !grabbed) return;
            var sw = Stopwatch.StartNew();
            do Step();
            while (budgetMs > 0 && sw.Elapsed.TotalMilliseconds < budgetMs);
            if (Prm.TearLimit > 0f && !stretchOff) StretchTear();
        }

        /// <summary>The release's work applies: a drag that stepped, or a smooth, restore or push stroke that moved particles.</summary>
        bool Moved => ForceMoved || (IsDrag || IsButton || IsSlide || IsFollow ? Result.Steps > 0 : (IsSmooth || IsRestore || IsPush || IsTearOp) && PositionsChanged);

        /// <summary>
        /// The release (spec 7.4a): the drag's grab let go; when the gesture moved particles, the contacts-only passes (their counts in the result, DN6)
        /// and, when a relax is asked, the stretch, bending and island-attach rests re-taken from that shape and the relax with 7.1's friction. True when
        /// a relax runs.
        /// </summary>
        public bool Release(bool relax)
        {
            Released = true;
            var sim = Target.Sim;
            if (grabbed)
            {
                sim.Grabs.Release(GrabId, sim.State);
                sim.Grabs.Release(GrabIdB, sim.State);
                grabbed = false;
            }
            if (IsDrag && Centre >= 0) Result.MovedAtRelease = math.distance(sim.State.X[Centre], CentreStart);
            if (Ring != null)
            {
                Result.MovedAtRelease = Ring.Progress();
                Result.Stuck = Ring.Stuck;
                if (Ring.Arrived) Result.AtEnd = true;
                Result.Crossed.Clear();
                Result.Crossed.AddRange(Ring.Crossed);
                if (Ring.Stuck) { C.NearestPartName(Ring.CentreNow(), out string at); Result.StuckAt = at; }
                Ring.Release();
            }
            if (IsButton)
            {
                Result.ButtonAtRelease = EndsApart;
                Result.ButtonClosed = ButtonWhy == null && Result.ButtonAtRelease <= Gap;
                if (!Result.ButtonClosed) return false;   // the caller cancels: no unfastened button (the lead's ruling)
                ButtonBreak = JoinButton();
            }
            if (!Moved) return false;
            // a pull's pushed-in particles keep their depth (7.2 trial): their contact references re-taken before the passes (P2c's rule, floored at
            // -0.3), so neither the passes nor the relax push them back; only they can lie inside their reference (the others sit where it was taken)
            if (Mode == DrapeModes.Pull) Result.ContactsRetaken = ClothEditSolve.RetakeContactTargets(sim, In.Col, Prm);
            var beforePasses = sim.State.X.ToArray();
            var cp = ClothEditSolve.ContactPasses(sim, In.Col, Prm);
            var movedByPasses = new List<int>();
            for (int i = 0; i < beforePasses.Length; i++) if (!sim.State.X[i].Equals(beforePasses[i])) movedByPasses.Add(i);
            Result.PassesMoved = movedByPasses.ToArray();
            Result.ContactsBefore = cp.Before;
            Result.ContactPasses = cp.Passes;
            Result.ContactsAfter = cp.After;
            if (cp.Passes > 0) PositionsChanged = true;
            if (!relax || ClothPart.ToolRelaxSteps <= 0) return false;
            // P2c (the lead's ruling after DD3): the contact references re-taken with the rests, so the relax does not fight the plastic shape
            Result.ContactsRetaken += ClothEditSolve.RetakeContactTargets(sim, In.Col, Prm);
            ClothEditSolve.Retake(sim.Graph, sim.State, sim.State.X);
            GrabBeforeRelax();   // 7.3: a grab press's new grab acts in its relax (ClothFollow.cs)
            RelaxPrm = Prm;
            RelaxPrm.TearLimit = 0f;   // the relax never tears (spec 6.2: a gesture's steps do)
            RelaxPrm.OverrideFriction = false;
            RelaxPrm.UseAttachTarget = true;
            relaxRun = new ClothSettle(sim, In.Col, RelaxPrm, ClothPart.ToolRelaxSteps);
            C.LastRelaxMoves.Clear();
            Relaxing = true;
            return true;
        }

        /// <summary>The relax's steps until <paramref name="budgetMs"/> (0: to its end); true when it ended.</summary>
        public bool AdvanceRelax(double budgetMs)
        {
            if (relaxRun == null) return true;
            var sw = Stopwatch.StartNew();
            while (!relaxRun.Ended)
            {
                relaxRun.Step();
                Result.RelaxSteps = relaxRun.Steps;
                C.LastRelaxMoves.Add(relaxRun.MaxMove);
                PositionsChanged = true;
                if (budgetMs > 0 && sw.Elapsed.TotalMilliseconds >= budgetMs) break;
            }
            Result.Settled = relaxRun.Settled;
            return relaxRun.Ended;
        }

        // ------------------------------------------------------------ 7.3: tears (spec 8.2-8.6)

        float TearOpen => B.Open >= 0f ? B.Open : Target.Values.TearOpen;

        /// <summary>A tear, cut or hole's operation, once (a command's points, the tool's stroke at its release). True: done.</summary>
        internal bool RunTearOp(double budgetMs = 0)
        {
            if (B.Quick != null) return DamageNext(budgetMs);   // (73f, 7.3a) «Quick tear»: one operation a call at most, the frame's budget (DrapeQuickTear.cs, ClothDamage.cs)
            if (tearDone) return true;
            tearDone = true;
            var pts = new List<float3>();
            if (B.Points != null) foreach (var p in B.Points) pts.Add(p);
            else pts.AddRange(Stroke);
            if (IsTear) TearBrush(pts);
            else if (IsCut) TearCut(pts);
            else TearHole(B.At, B.Radius);
            TearNothing = !tearMade && TearWhy == null;
            return true;
        }

        /// <summary>The operation applied to the instance (its log, the torn mesh, the graph and state) and the session's per-particle arrays carried over.</summary>
        bool ApplyTearWork(ClothTearWork w, ClothTearOp op, bool merge = false)
        {
            var applyWatch = Stopwatch.StartNew();
            string why = Target.Retopo(w, op, merge);
            LastApplyMs = applyWatch.Elapsed.TotalMilliseconds;
            if (why != null) { TearWhy = why; return false; }
            int n = Target.Sim.State.Count;
            SourceW = Carry(SourceW, w, n);
            StartW = Carry(StartW, w, n);
            weights = Grow(weights, n);
            if (front.IsCreated) front = Grow(front, n);
            if (crease.IsCreated) crease = Grow(crease, n);
            PositionsChanged = true;
            tearMade = true;
            Result.Added += op.Vertices.Count;
            Result.Pieces = Target.PieceSets.Count;
            return true;
        }

        static NativeArray<float3> Carry(NativeArray<float3> a, ClothTearWork w, int n)
        {
            if (!a.IsCreated) return a;
            var b = new NativeArray<float3>(n, Allocator.Persistent);
            for (int k = 0; k < n; k++)
            {
                if (k < a.Length) { b[k] = a[k]; continue; }
                var (pa, pb, t) = w.Parents[k - w.BaseParticles];
                b[k] = pa == pb ? b[pa] : b[pa] + (b[pb] - b[pa]) * t;
            }
            a.Dispose();
            return b;
        }

        static NativeArray<T> Grow<T>(NativeArray<T> a, int n) where T : struct
        {
            if (!a.IsCreated || a.Length == n) return a;
            var b = new NativeArray<T>(n, Allocator.Persistent);
            NativeArray<T>.Copy(a, b, Math.Min(a.Length, n));
            a.Dispose();
            return b;
        }

        /// <summary>The bind-space point of a world point at particle <paramref name="p"/>'s render vertex (the log's path, spec 8.8).</summary>
        float3 Bind(int p, float3 world) => Target.ToBind(Target.Sim.Graph.ParticleVertex[p], world, Skin);

        /// <summary>
        /// A stretch tear (spec 8.2): the kernel's report (at most 8 edges past tearLimit x their rest) split by Müller et al.'s plane, one operation of kind
        /// stretch; a particle splits at most once in it (another candidate of it waits for the next step). A command's session takes the last step's report;
        /// an interactive one the report of the frame's latest step that had one (KeepReport), so a step that reported is not lost to the steps after it.
        /// </summary>
        void StretchTear()
        {
            List<ClothTearCandidate> cands;
            if (Scripted)
            {
                var st = Target.Sim.State;
                if (!st.TearReport.IsCreated || st.TearReport.Length == 0) return;
                cands = new List<ClothTearCandidate>();
                for (int i = 0; i < st.TearReport.Length; i++) cands.Add(st.TearReport[i]);
            }
            else
            {
                if (frameReport.Count == 0) return;
                cands = new List<ClothTearCandidate>(frameReport);
                frameReport.Clear();
            }
            var w = Target.NewWork();
            foreach (int p in stretchSplit) w.Split.Add(p);
            var at = new List<float3>();
            var pulls = new List<float3>();
            int made = w.Stretch(cands, at, pulls);
            foreach (int p in w.Split) stretchSplit.Add(p);
            Result.Skipped += w.Skipped;
            if (made == 0) return;
            var path = new List<float3>();
            for (int i = 0; i < made; i++) path.Add(Bind(w.Pairs[i].parent, at[i]));
            var pull = Target.DirToBind(Target.Sim.Graph.ParticleVertex[w.Pairs[0].parent], pulls[0], Skin);
            var op = w.Op(ClothTearOp.KindStretch, 0, pull, path, 0f);
            if (tips != null) op.Flags = ClothTearOp.FlagRunning;   // (7.3a) section 7's flag bit 2: made with the running key
            if (!ApplyTearWork(w, op, stretchOp)) { stretchOff = true; return; }
            stretchOp = true;
            Result.Splits += made;
            // (7.3a, spec 8.3) the splits' particles are the tear's tips: the next steps continue it from them (the flags grow with the rebuilt graph)
            if (tips != null)
            {
                tips.Resize(Target.Sim.Graph.ParticleCount);
                for (int i = 0; i < made; i++) { tips.Mark(w.Pairs[i].parent); tips.Mark(w.Pairs[i].copy); }
                Prm = tips.Apply(Prm, true);
            }
            Result.TearLimit = Target.Values.TearLimit;
        }

        /// <summary>The reach of a stroke's or a cut line's box and of a hole's cylinder outward from the touched surface along its normal (the lead's rulings
        /// 06:45 (2) and 07:36 (3)).</summary>
        internal const float TearDepth = ClothTopology.TearDepth;
        /// <summary>The most a box or a cylinder reaches inward (07:36 (3)): down to the skin, at most this, and this where the body field gives no value.</summary>
        internal const float TearInMax = ClothTopology.TearInMax;

        /// <summary>The particle in a drawn triangle (not a stray) nearest to <paramref name="at"/>, on one of <paramref name="islands"/> when given; -1 when none.</summary>
        int NearestKept(float3 at, HashSet<int> islands = null)
        {
            var x = Target.Sim.State.X;
            var g = Target.Sim.Graph;
            int best = -1;
            float bd = float.PositiveInfinity;
            for (int k = 0; k < x.Length; k++)
            {
                if ((g.BuildFlags[k] & ClothFlags.Stray) != 0 || (islands != null && !islands.Contains(g.Island[k]))) continue;
                float d = math.distance(x[k], at);
                if (d < bd) { bd = d; best = k; }
            }
            return best;
        }

        /// <summary>The particles' normals now (zero for a stray).</summary>
        float3[] ParticleNormalsNow()
        {
            var sim = Target.Sim;
            var nrm = new NativeArray<float3>(sim.Graph.ParticleCount, Allocator.TempJob);
            try { ClothPorts.ParticleNormals(sim.State.X, sim.Graph.Triangles, nrm); return nrm.ToArray(); }
            finally { nrm.Dispose(); }
        }

        static float LineLength(List<float3> pts)
        {
            float l = 0f;
            for (int i = 0; i + 1 < pts.Count; i++) l += math.distance(pts[i], pts[i + 1]);
            return l;
        }

        /// <summary>How far inward a box reaches at <paramref name="p"/> (07:36 (3)): the body field's distance there + TearDepth, at least TearDepth, at most
        /// TearInMax; TearInMax where the field gives no value.</summary>
        float InwardAt(float3 p)
        {
            var f = In?.Field;
            if (f == null || !f.Sample(p, out float d, out _)) return TearInMax;
            return math.clamp(d + TearDepth, TearDepth, TearInMax);
        }

        /// <summary><paramref name="n"/> turned away from the body (the field's gradient at <paramref name="p"/>); as it is where the field gives no value.</summary>
        float3 Outward(float3 p, float3 n)
        {
            var f = In?.Field;
            if (f != null && f.Sample(p, out _, out float3 gr) && math.dot(gr, n) < 0f) return -n;
            return n;
        }

        /// <summary>What the last tear, cut or hole did (UndressTest's prints): a line's walk (ClothTearLast.WalkText, the lead's ruling 09:00 (3)) or a hole's
        /// candidates, then the clip's counts.</summary>
        void TearStats(string what, int segs, float given, float used, ClothTearWork w)
        {
            int edge = 0, copies = 0;
            if (w != null) foreach (var v in w.Vertices) { if (v.IsSplit) copies++; else edge++; }
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string head = what == "hole"
                ? what + " (one operation): candidates " + (w?.ByCorner ?? 0) + " by a corner, " + (w?.ByCrossing ?? 0) + " crossed inside the cylinder"
                : what + " (" + segs + " segments, one operation): the line " + given.ToString("0.###", inv) + " units given, " + used.ToString("0.###", inv) + " on the cloth; " +
                  ClothTearLast.WalkText();
            Target.LastTearStats = head + "; edge vertices " + edge + ", copies " + copies + ", ends " + (w?.Ends ?? 0) + ", one-sided " + (w?.OneSided ?? 0) + ", clipped " +
                (w?.Clipped ?? 0) + ", removed " + (w?.Removed ?? 0) + (w == null || w.Empty ? "; touched nothing" : "");
        }

        /// <summary>
        /// A stroke's or a cut line's work (the lead's rulings 09:00 and 09:14): ClothCutLine (ClothTopology.cs) moves the line onto the touched islands' surface,
        /// gives each particle near it one blended value, walks the crossed triangles from the seeds and clips the walked set. Null when fewer than two samples lie
        /// on the cloth. <paramref name="line"/>: the samples; <paramref name="parts"/>: per sample a particle of its triangle (the log's path binds the sample
        /// there); <paramref name="n0"/>: the first segment's side direction. A cut's command normal holds for every segment. (7.3a) <paramref name="ragged"/>: a
        /// damage set's ragged term on the side values (spec 8.1); null for the tool's and the commands' cuts (73f's to the bit).
        /// </summary>
        ClothTearWork LineWork(List<float3> given, bool useNormal, out List<float3> line, out List<int> parts, out int segs, out float3 n0, Func<float, double> ragged = null)
        {
            float3? nrm = null;
            if (useNormal && B.Normal.HasValue)
            {
                float3 d = math.normalizesafe((float3)B.Normal.Value);
                if (math.lengthsq(d) > 0.5f) nrm = d;
            }
            var cl = new ClothCutLine(Target, In?.Field, nrm, ragged);
            var w = cl.Run(given);
            line = cl.Samples;
            parts = cl.SampleParticle;
            segs = cl.Segments;
            n0 = cl.FirstSide;
            return w;
        }

        /// <summary>
        /// The «Tear» brush (spec 8.3 as the lead ruled at 06:45 (1), 07:36 and 09:00): the stroke is cut as a cut line is (LineWork), recorded as kind brush;
        /// the sides opened by tearOpen; one operation.
        /// </summary>
        void TearBrush(List<float3> pts)
        {
            var w = LineWork(pts, false, out var line, out var parts, out int segs, out float3 n0);
            if (w == null || w.Empty) { TearStats("brush", segs, LineLength(pts), LineLength(line), w); return; }
            if (!BrushApply(w, line, parts, n0, B.Seed)) return;
            TearStats("brush", segs, LineLength(pts), LineLength(line), w);
        }

        /// <summary>A stroke's work applied (the brush and «Quick tear»): the sides opened by tearOpen, the path bound per sample, kind brush with
        /// <paramref name="seed"/>; the counts. False when the instance refused it (TearWhy). (7.3a) A damage set's operation carries its click's
        /// <paramref name="group"/> and <paramref name="flags"/> (section 7); 0 and 0 for every other.</summary>
        bool BrushApply(ClothTearWork w, List<float3> line, List<int> parts, float3 n0, uint seed, uint group = 0, byte flags = 0)
        {
            w.Open(TearOpen);
            var path = new List<float3>();
            for (int i = 0; i < parts.Count; i++) path.Add(Bind(parts[i], line[i]));
            var pull = Target.DirToBind(Target.Sim.Graph.ParticleVertex[parts[0]], n0, Skin);
            var op = w.Op(ClothTearOp.KindBrush, seed, pull, path, 0f);
            op.Group = group;
            op.Flags = flags;
            if (!ApplyTearWork(w, op)) return false;
            Result.Clipped += w.Clipped;
            Result.Splits += w.Pairs.Count;
            return true;
        }

        /// <summary>
        /// The «Cut» line (spec 8.4 with the lead's rulings 06:45, 07:36 and 09:00): the walked triangles clipped at the linear zero of their corners' values; the
        /// edge vertices with cut pieces on both sides split, the sides opened by tearOpen; one operation.
        /// </summary>
        void TearCut(List<float3> pts)
        {
            if (pts.Count < 2) return;
            var w = LineWork(pts, true, out var line, out var parts, out int segs, out _);
            if (w == null || w.Empty) { TearStats("cut", segs, LineLength(pts), LineLength(line), w); return; }
            w.Open(TearOpen);
            var path = new List<float3>();
            for (int i = 0; i < parts.Count; i++) path.Add(Bind(parts[i], line[i]));
            var op = w.Op(ClothTearOp.KindCut, B.Seed, float3.zero, path, 0f);
            if (!ApplyTearWork(w, op)) return;
            Result.Clipped += w.Clipped;
            Result.Splits += w.Pairs.Count;
            TearStats("cut", segs, LineLength(pts), LineLength(line), w);
        }

        /// <summary>
        /// A hole (spec 8.5 with the lead's rulings 06:45 and 07:36 (3)): a cylinder of radius r about the surface normal at the centre (a command's normal when
        /// given), turned away from the body, reaching TearDepth outward and inward to the skin (InwardAt the centre); the value is the distance to its axis less
        /// r; the clip makes the circle's vertices, the triangles inside it go; a triangle the cylinder crosses inside its reach is cut although no corner of it
        /// lies inside.
        /// </summary>
        void TearHole(float3 c, float r)
        {
            var w = HoleWork(c, r);
            if (w == null) return;
            if (w.Empty) { TearStats("hole", 0, 0f, 0f, w); return; }
            if (!HoleApply(w, c, r, B.Seed)) return;
            TearStats("hole", 0, 0f, 0f, w);
        }

        /// <summary>A hole's work (TearHole's cylinder and clip), not applied; null for a radius that is not positive. (7.3a, spec 8.1, 8.4) With
        /// <paramref name="shape"/> (a damage set's hole) the value is |x - c| - r(theta) + the ragged term at r theta, theta the angle about the axis from a fixed
        /// frame, r(theta) the flaps' radius; the cylinder reaches past the radius by the term's amplitude; the shape receives the frame. Null: 7.3's hole.</summary>
        ClothTearWork HoleWork(float3 c, float r, DamageHoleShape shape = null)
        {
            if (!(r > 0f)) return null;
            float3 nrm;
            if (B.Normal.HasValue) nrm = math.normalizesafe((float3)B.Normal.Value);
            else
            {
                int c0 = NearestKept(c);
                var pn = ParticleNormalsNow();
                nrm = c0 >= 0 ? math.normalizesafe(pn[c0]) : float3.zero;
            }
            if (!(math.lengthsq(nrm) > 0.5f)) nrm = new float3(0f, 0f, 1f);
            nrm = Outward(c, nrm);
            float inward = InwardAt(c);
            ClothTearLast.Clear();
            ClothTearLast.HoleCentre = c; ClothTearLast.HoleAxis = nrm; ClothTearLast.HoleRadius = r; ClothTearLast.HoleIn = inward; ClothTearLast.HoleOut = TearDepth;
            ClothTearLast.MeanEdge = Target.Sim.Graph.MeanEdge;
            double cx = c.x, cy = c.y, cz = c.z, nx = nrm.x, ny = nrm.y, nz = nrm.z, rr = r;
            // (7.3a) a damage set's hole: the angle's frame about the axis, the reach past the radius
            float3 e1 = math.normalizesafe(math.cross(nrm, math.abs(nrm.y) < 0.9f ? new float3(0f, 1f, 0f) : new float3(1f, 0f, 0f)));
            float3 e2 = math.cross(nrm, e1);
            double ax = e1.x, ay = e1.y, az = e1.z, bx = e2.x, by = e2.y, bz = e2.z;
            float rIn = r;
            if (shape != null)
            {
                shape.Centre = c; shape.Axis = nrm; shape.E1 = e1; shape.E2 = e2; shape.Radius = r; shape.Inward = inward;
                rIn = r + 1.3f * (float)shape.Amp;
            }
            double Value(HS2Next.Scenes.Cut.CutVec p)
            {
                double qx = p.X - cx, qy = p.Y - cy, qz = p.Z - cz;
                double along = qx * nx + qy * ny + qz * nz;
                double perp = Math.Sqrt(Math.Max(0.0, qx * qx + qy * qy + qz * qz - along * along));
                if (shape == null) return perp - rr;
                double th = Math.Atan2(qx * bx + qy * by + qz * bz, qx * ax + qy * ay + qz * az);
                if (th < 0) th += 2 * Math.PI;
                return perp - ClothTopology.FlapRadius(rr, th, shape.Flaps, shape.Phase) + ClothTopology.Rag(rr * th, shape.Seed, shape.Amp, shape.Tooth, 2 * Math.PI * rr);
            }
            bool Inside(float3 q)
            {
                float3 dq = q - c;
                float along = math.dot(dq, nrm);
                return along <= TearDepth && along >= -inward && math.lengthsq(dq - along * nrm) < rIn * rIn;
            }
            bool Crosses(float3 p1, float3 p2)
            {
                float d1 = math.dot(p1 - c, nrm), d2 = math.dot(p2 - c, nrm);
                return math.min(d1, d2) <= TearDepth && math.max(d1, d2) >= -inward;
            }
            var w = Target.NewWork();
            w.Clip(Value, Inside, true, _ => float3.zero, Crosses);
            return w;
        }

        /// <summary>A hole's work applied (TearHole and «Quick tear»): kind hole with <paramref name="seed"/>, its centre bound at the nearest kept particle; the
        /// counts. False when the instance refused it (TearWhy). (7.3a) A damage set's hole carries its click's group and flags.</summary>
        bool HoleApply(ClothTearWork w, float3 c, float r, uint seed, uint group = 0, byte flags = 0)
        {
            int cc = NearestKept(c);
            var path = new List<float3> { cc >= 0 ? Bind(cc, c) : c };
            var op = w.Op(ClothTearOp.KindHole, seed, float3.zero, path, r);
            op.Group = group;
            op.Flags = flags;
            if (!ApplyTearWork(w, op)) return false;
            Result.Clipped += w.Clipped;
            // the triangles that left the garment: the ones inside removed whole and the ones cut by the circle (their outside pieces appended)
            Result.Removed += w.Removed + w.Clipped;
            return true;
        }

        /// <summary>(7.3a, spec 8.3) A drag of a tearable garment runs its tear from its tips when the garment's `tearRuns` is on: the flags cleared, the key and
        /// the tips' factor (<see cref="ClothPart.TearTipFactor"/>) in the solve's values. Off: 7.3's key 0, the values as 7.3 set them.</summary>
        internal void ArmRuns()
        {
            if (!(Prm.TearLimit > 0f) || !Target.Values.TearRuns || Target.Sim == null) return;
            tips?.Dispose();
            tips = new ClothTearTips(Target.Sim.Graph.ParticleCount);
            Prm = tips.Apply(Prm, true);
            Prm.TearTipFactor = ClothPart.TearTipFactor;
        }

        public void Dispose()
        {
            if (crease.IsCreated)
            {
                // the push's crease particles, reported once at the end (read after the run)
                var cl = new List<int>();
                for (int i = 0; i < crease.Length; i++) if (crease[i] != 0) cl.Add(i);
                Result.PushCrease = cl.ToArray();
            }
            tips?.Dispose();
            tips = null;
            if (grabbed && Target.Sim != null) { Target.Sim.Grabs.Release(GrabId, Target.Sim.State); Target.Sim.Grabs.Release(GrabIdB, Target.Sim.State); grabbed = false; }
            if (SourceW.IsCreated) SourceW.Dispose();
            if (StartW.IsCreated) StartW.Dispose();
            if (weights.IsCreated) weights.Dispose();
            if (front.IsCreated) front.Dispose();
            if (multipliers.IsCreated) multipliers.Dispose();
            if (crease.IsCreated) crease.Dispose();
            TakeOff?.Dispose();
            Ring?.Release();
            In?.Dispose();
            In = null;
        }
    }

    public sealed partial class ClothChara
    {
        /// <summary>The drape session of the character (null when none).</summary>
        internal DrapeSession Session;
        /// <summary>The largest particle move of each step of the last relax (diagnostics: a relax that does not come to rest).</summary>
        public readonly List<float> LastRelaxMoves = new List<float>();

        /// <summary>True when the character's session solves <paramref name="i"/> (its particles are the session's).</summary>
        public bool SessionSolves(ClothInstance i) => Session != null && (ReferenceEquals(Session.Target, i) || (Session.TakeOff != null && Session.TakeOff.Touched.Contains(i)));

        /// <summary>What runs on the character now.</summary>
        public ClothBusy BusyNow()
        {
            if (Session != null) return Session.Relaxing ? ClothBusy.Relax : ClothBusy.Session;
            if (Waiting != null) return ClothBusy.Session;
            if (settle != null) return settle.Resettle ? ClothBusy.Resettle : ClothBusy.Settle;
            return ClothBusy.None;
        }

        static string DefaultLabel(string mode)
        {
            switch (mode)
            {
                case DrapeModes.Drag: return "Drag";
                case DrapeModes.Freeze: case DrapeModes.Thaw: return "Freeze";
                case DrapeModes.Pin: case DrapeModes.Unpin: return "Pin";
                case DrapeModes.Push: case DrapeModes.Pull: return "Push";
                case DrapeModes.Smooth: return "Smooth";
                case DrapeModes.Restore: return "Restore";
                case DrapeModes.Button: return "Button";
                case DrapeModes.Slide: return "Slide";
                case DrapeModes.Tear: return "Tear";
                case DrapeModes.Cut: return "Cut cloth";
                case DrapeModes.Hole: return "Hole";
                case DrapeModes.Grab: return "Grab";
                case DrapeModes.Follow: return "Grab follows";
                default: return ClothEditCommand.LabelCloth;
            }
        }

        /// <summary>(7.3, contract R11 and the lead's ruling 03:22 Q3) A command's session entry waiting by real time for the character to stand still; null when none.</summary>
        internal sealed class StillWait
        {
            public double Until;
            public Action Begin;
            public Action<string, string> Refuse;
            public string Text;
            /// <summary>The requested session's garment (a take-off's first instance) and mode (SessionOf reports the waiting entry: R-F (i)).</summary>
            public ClothGarmentKey Key;
            public string Mode;
        }

        /// <summary>The entry waiting for the character's stillness (it counts as a session for Busy and CancelSession).</summary>
        internal StillWait Waiting;

        /// <summary>R11's refusal: "cloth.followPlays: character &lt;id&gt; plays; pause it first" (a follow: "the grab follows when the motion stops").</summary>
        internal string PlaysText(bool follow) =>
            ClothFindings.FollowPlays + ": character " + NodeId + (follow ? " plays; the grab follows when the motion stops" : " plays; pause it first");

        /// <summary>An entry that waits for stillness (R11): a command's or a panel button's session of the 7.3 modes (scripted: points, `by` or `to`, «Quick tear»); a tool's press keeps 7.2's rule.</summary>
        static bool WaitsForStill(DrapeBegin b) => Array.IndexOf(DrapeModes.Undress, b.Mode) >= 0 && (b.Points != null || !float.IsNaN(b.By) || b.To.HasValue || FollowWaits(b) || b.Quick != null);

        /// <summary>
        /// R11: when the character plays (it moved within the last 0.5 s of real time, or has not been watched that long), the entry waits by real time - at most
        /// <see cref="StillSeconds"/> + 1 s - until it has stood still that long, then begins (its inputs copied at that frame); still moving then, it is refused
        /// busy with <see cref="PlaysText"/>. False when the character stands still now (the caller begins at once).
        /// </summary>
        internal bool WaitForStill(Action begin, Action<string, string> refuse, bool follow, ClothGarmentKey key, string mode)
        {
            if (!Plays()) return false;
            Waiting = new StillWait { Until = Now + StillSeconds + 1.0, Begin = begin, Refuse = refuse, Text = PlaysText(follow), Key = key, Mode = mode };
            return true;
        }

        /// <summary>The waiting entry's frame (the part's LateApply): it begins when the character has stood still long enough, or is refused at its deadline.</summary>
        internal void AdvanceWaiting()
        {
            var w = Waiting;
            if (w == null) return;
            if (!Buried && !Suspended && R != null && !Plays()) { Waiting = null; w.Begin(); return; }
            if (Now >= w.Until) { Waiting = null; w.Refuse(CommandCodes.Busy, w.Text); }
        }

        /// <summary>The waiting entry refused (a cancel, the character's cloth going); false when none waits.</summary>
        internal bool CancelWaiting(string why)
        {
            var w = Waiting;
            if (w == null) return false;
            Waiting = null;
            w.Refuse(ClothPart.Unavailable, why ?? "cancelled: the session was cancelled");
            return true;
        }

        /// <summary>Begins a session (see ClothPart.BeginSession).</summary>
        public DrapeRun BeginSession(ClothGarmentKey key, DrapeBegin b, ExecuteOptions o) => BeginSession(key, b, o, null);

        DrapeRun BeginSession(ClothGarmentKey key, DrapeBegin b, ExecuteOptions o, DrapeRun into)
        {
            if (b?.Quick != null && b.Quick.EnterTs == 0) b.Quick.EnterTs = Stopwatch.GetTimestamp();   // (7.3a) the one-second rule's measure
            if (Waiting != null) return DrapeRun.Failed(CommandCodes.Busy, DrapeFindings.BusyTool + ": a drape session of " + NodeId + " waits for the character to stand still");
            if (b == null || !DrapeModes.IsMode(b.Mode)) return DrapeRun.Failed(CommandCodes.BadArgs, "mode: " + string.Join(", ", DrapeModes.All));
            if (b.Mode == DrapeModes.TakeOff) return DrapeRun.Failed(CommandCodes.BadArgs, "mode takeoff: a take-off begins through TakeOff");
            if (b.Mode == DrapeModes.Follow && DrapeGrabWork.Of(b) == null) return DrapeRun.Failed(CommandCodes.BadArgs, "mode follow: a follow begins through Follow");
            if (Session != null)
            {
                if (!Session.Relaxing) return DrapeRun.Failed(CommandCodes.Busy, DrapeFindings.BusyTool + ": a drape session of " + NodeId + " is running");
                FinishSession(Session);   // a relax running is committed as it stands (its own entry)
                Part.Runtime?.ApplyNow();   // the committed entry rebuilds the instance before the new session snapshots it (commit, then begin)
            }
            if (settle != null) return DrapeRun.Failed(CommandCodes.Busy, DrapeFindings.BusyTool + ": a " + (settle.Resettle ? "re-settle" : "settle") + " of " + NodeId + " is running");
            var inst = Instances.Find(x => x.Key.Equals(key));
            if (inst == null || inst.Sim == null) return DrapeRun.Failed(ClothPart.Unavailable, "no instance of " + key + " is built");
            if (inst.IsLive) return DrapeRun.Failed(CommandCodes.BadArgs, "a live garment is not draped by hand; set mode still first");
            if (inst.Sleeping) return DrapeRun.Failed(ClothPart.Unavailable, key.Renderer + " is hidden by its clothes state");
            if (b.Points != null && b.Points.Count == 0) return DrapeRun.Failed(CommandCodes.BadArgs, "points: at least one");
            if (Buried || Suspended) return DrapeRun.Failed(ClothPart.Unavailable, "character " + NodeId + " is not drawn now");
            if (into == null && WaitsForStill(b))
            {
                var run = new DrapeRun();
                if (WaitForStill(() =>
                    {
                        var r = BeginSession(key, b, o, run);
                        if (!ReferenceEquals(r, run)) run.Finish(r.ErrorCode, r.Error);
                    }, (code, why) => run.Finish(code, why), b.Mode == DrapeModes.Follow, key, b.Mode)) return run;
            }
            var sv = Part.SceneValues;
            var s = new DrapeSession(this, inst, b, o, into);
            if (b.Quick != null) b.Quick.BeginTs = s.T0;
            s.In = new Settle { O = o, T0 = Stopwatch.GetTimestamp() };
            s.In.Queue.Add(inst);
            s.In.Digest = PoseDigest(sv.Voxel, sv.SkinOffset);
            if (s.In.Digest == null) { s.Dispose(); return DrapeRun.Failed(ClothPart.Unavailable, "this character has no body renderer to bake a field from"); }
            s.In.Sample = SamplePose(sv.Voxel, sv.SkinOffset);
            Session = s;
            Snapshot(s.In);
            if (b.Quick != null) b.Quick.PosedTs = Stopwatch.GetTimestamp();
            // the field of the press's pose; a tool press and a panel's action take the ready field within the tolerance (7.2 trial 2: no wait for a bake over
            // jitter; R-F (g): with physics and look on a «Down 5 cm» waited 0.38 s for a bake of a field the panel read as ready)
            if (FieldMatches(s.In.Digest) || ((b.NearField || b.Action) && FieldNear()))
            {
                s.In.TakeField(field, false);
                if (b.Quick != null) b.Quick.FieldReady = true;
            }
            else
            {
                var fr = RequestField(sv.Voxel, sv.SkinOffset);
                if (fr.Done && fr.ErrorCode != null) { EndSession(s, false, fr.Error, fr.ErrorCode); return s.Run; }
            }
            if (s.In.Field != null) StartSession(s);
            return s.Run;
        }

        void StartSession(DrapeSession s)
        {
            var quick = s.B.Quick;
            if (quick != null) { quick.FieldTs = Stopwatch.GetTimestamp(); quick.FieldWaited = s.In.Waited; }
            BeginSettle(s.In);
            if (quick != null) quick.SettledTs = Stopwatch.GetTimestamp();
            if (s.TakeOff != null) return;   // the take-off sets each instance's values as its stages reach it
            // the edit solve's values (spec 7.4a: a drag quasi-static with friction 0), the lower layers, then the target at its drape as the request's
            // matrices skin it (7.1's settle start order)
            s.Prm = ClothEditSolve.Params(s.Target.Params(Part.SceneValues, true), s.Target.Values.Compression, true);
            s.Prm.QuasiStatic = true;
            s.Prm.OverrideFriction = true;
            s.Prm.OverrideStaticFriction = 0f;
            s.Prm.OverrideKineticFriction = 0f;
            // 7.3 (spec 6.2, 8.1): an armed garment tears in a drag's and a slide's steps (never in a settle, a relax or a take-off)
            if (s.Target.Values.Tearable && (s.IsDrag || s.IsSlide || s.IsFollow)) s.Prm.TearLimit = s.Target.Values.TearLimit;
            s.ArmRuns();   // (7.3a, spec 8.3) the running stretch tear (tearRuns)
            SetSettleLayers(s.In, s.Target, s.Prm);
            s.Start();
            if (quick != null) quick.StartedTs = Stopwatch.GetTimestamp();
            if (s.GrabWhy != null) EndSession(s, false, s.GrabWhy, s.GrabWhyCode);   // 7.3 (ClothFollow.cs)
            else if (s.IsDrag && s.Centre < 0) EndSession(s, false, "no free particle of " + s.Target.Key.Renderer + " can be grabbed", CommandCodes.BadArgs);
            else if (s.IsButton && s.ButtonWhy != null) EndSession(s, false, s.ButtonWhy, CommandCodes.BadArgs);
            else if (s.IsSlide && s.SlideWhy != null) EndSession(s, false, s.SlideWhy, s.SlideWhyCode);
        }

        /// <summary>The session's work of one frame (the part's LateApply): wait for the field, then the points, the steps, the relax, the commit.</summary>
        public void AdvanceSession(double budgetMs)
        {
            var s = Session;
            if (s == null || Buried || Suspended) return;
            if (s.TakeOff != null) { AdvanceTakeOff(s, budgetMs); return; }
            if (s.B.Action) budgetMs = ActionFrameMs;
            if (s.Target.Sim == null || !Instances.Contains(s.Target)) { EndSession(s, false, "cancelled: the garment went"); return; }
            if (s.Target.Sleeping) { EndSession(s, false, "cancelled: the garment is hidden"); return; }
            if (!s.Started)
            {
                s.In.Waited++;
                if (s.In.Field == null)
                {
                    PollField();
                    if (s.In.Field == null)
                    {
                        if (Baking) return;
                        EndSession(s, false, "the field bake failed", CommandCodes.Internal);
                        return;
                    }
                }
                StartSession(s);
                if (Session != s) return;
            }
            if (s.Relaxing)
            {
                bool ended = s.AdvanceRelax(budgetMs);
                s.Target.WritePort(s.Skin);
                if (ended) EndSession(s, true, null);
                return;
            }
            if (s.Scripted && !s.Released)
            {
                bool done = s.AdvanceScripted(budgetMs);
                if (s.IsTearOp && s.TearWhy != null && !s.PositionsChanged) { EndSession(s, false, s.TearWhy, CommandCodes.BadArgs); return; }
                if (s.IsTearOp && s.TearNothing) { EndNothing(s); return; }
                if (s.PositionsChanged) s.Target.WritePort(s.Skin);
                if (!done) return;
                bool relaxing = s.Release(s.B.Relax);
                if (s.IsButton && !s.Result.ButtonClosed)
                {
                    var inv = System.Globalization.CultureInfo.InvariantCulture;
                    EndSession(s, false, ButtonNotClosed + " (" + s.Result.ButtonAtRelease.ToString("0.####", inv) + " units apart, the gap " + s.Gap.ToString("0.####", inv) + ")", ClothPart.Unavailable);
                    return;
                }
                if (!relaxing) EndSession(s, true, null);
                return;
            }
            if (s.IsFollow && !s.Scripted && !s.Released) { AdvanceAutoFollow(s, budgetMs); return; }   // 7.3: the watch's follow (ClothFollow.cs)
            if (!s.Released)
            {
                int before = s.Result.Steps;
                if (s.CatchingUp)
                {
                    bool caught = s.AdvanceCatchUp(budgetMs);
                    if (s.Result.Steps != before) s.Target.WritePort(s.Skin);
                    if (!caught) return;
                    if (!s.Release(s.CatchUpRelax)) EndSession(s, true, null);
                    return;
                }
                s.AdvanceInteractive(budgetMs);
                if (s.Result.Steps != before) s.Target.WritePort(s.Skin);
            }
        }

        /// <summary>The error of a button's session that could not bring its two points within the gap (it cancels: no entry, no button).</summary>
        public const string ButtonNotClosed = "cancelled: the two points could not be brought together";

        /// <summary>
        /// A relax, a released press's catch-up or a scripted session runs to its commit now and an automatic follow is committed as it stands (the
        /// bake's wait); false while an interactive press is held.
        /// </summary>
        public bool FinishSessionNow()
        {
            var s = Session;
            if (s == null) return true;
            if (s.TakeOff != null) return s.InStageD;   // a take-off: busy while its stages run; during stage D true and nothing changes (contract T2)
            // an automatic follow («Grab follows») running is committed as it stands, its own entry (as «Release» does); its relax runs on below
            if (s.IsFollow && s.GrabWork != null && s.GrabWork.Automatic && !s.Released)
            {
                if (!s.Started) CancelSession("cancelled: the follow had not begun");
                else CommitAsItStands(s);
                return Session != s;
            }
            if (!s.Scripted && !s.Released && !s.CatchingUp) return false;
            for (int guard = 0; guard < 4096 && Session == s; guard++)
            {
                if (!s.Started && Baking) PollField(true);
                AdvanceSession(0);
            }
            return Session != s;
        }

        /// <summary>The relax (or a scripted session) committed as it stands now.</summary>
        void FinishSession(DrapeSession s)
        {
            if (s.Started && s.PositionsChanged) s.Target.WritePort(s.Skin);
            EndSession(s, s.Started, s.Started ? null : "cancelled: the session ended before its field was ready");
        }

        /// <summary>
        /// The session's end: commit (the drape, frozen set, multipliers and broken seams of the target into the block, one entry with the session's options) or
        /// cancel (the target rebuilt from its block, no entry; not when <paramref name="restore"/> is false - the instances go - or the target's renderer is
        /// gone). The run ends and SessionEnded is raised whatever happens on the way (an exception still propagates after them).
        /// </summary>
        internal void EndSession(DrapeSession s, bool commit, string why, string code = null, bool restore = true)
        {
            if (Session != s) return;
            if (s.TakeOff != null) { CancelTakeOff(s, commit ? null : why, code); return; }
            Session = null;
            var inst = s.Target;
            var r = s.Result;
            string node = NodeId;
            CommandResult edit = null;
            bool ended = false;
            try
            {
                EndWork(s, commit, restore, inst, r, node, ref edit);
                ended = true;
            }
            finally
            {
                s.Run.Session = r;
                s.Dispose();
                if (!ended) s.Run.Finish(ClothPart.Unavailable, commit ? "the drape could not be kept: the session's end failed" : why ?? "cancelled: the session was cancelled");
                else if (commit && edit != null && !edit.Ok) s.Run.Finish(edit.Code, "the drape could not be kept: " + edit.Message);
                else if (commit) s.Run.Finish();
                else s.Run.Finish(code ?? ClothPart.Unavailable, why ?? "cancelled: the session was cancelled");
                Part.RaiseSessionEnded(node, r);
            }
        }

        void EndWork(DrapeSession s, bool commit, bool restore, ClothInstance inst, DrapeSessionResult r, string node, ref CommandResult edit)
        {
            if (commit)
            {
                // the reads give the committed positions until the entry's change rebuilds the instance from the kept drape
                if (s.Started && inst.Sim != null) inst.KeptAhead = true;
                if (s.PositionsChanged && s.Started && inst.Sim != null) inst.WritePort(s.Skin);
                if (s.IsDrag && s.Centre >= 0) r.Moved = math.distance(inst.Sim.State.X[s.Centre], s.CentreStart);
                if (s.Ring != null) r.Moved = s.Ring.Progress();
                var res = Part.Res;
                var st = R?.Node?.State as CharaNodeState;
                if (st != null && res != null && inst.Sim != null)
                {
                    var block = st.Cloth.Clone();
                    var e = block.Find(inst.Key);
                    if (e != null)
                    {
                        if (s.PositionsChanged || s.FrozenChanged)
                        {
                            var d = inst.DrapeKept();
                            if (d != null) Part.StoreDrape(e, d, res);
                        }
                        if (s.ButtonBreak > 1f && s.ButtonEnds(out int va, out int vb))
                        {
                            if (inst.Torn != null) { va = inst.Torn.RootOf(va); vb = inst.Torn.RootOf(vb); }
                            // the fastened button joins the definition in the same entry: at the next build its rest is the drape's distance (the closed one)
                            var bdef = ClothEdits.DefinitionOf(e, res, out string _) ?? new ClothDefinition(inst.Key);
                            if (ClothEdits.FindSeam(bdef, va, vb) < 0 && ClothEdits.AddSeam(bdef, va, vb, s.ButtonBreak, ClothSeam.KindFastened, out string _) >= 0)
                                ClothEdits.StoreDefinition(e, bdef, res);
                            r.ButtonEnd = s.EndsApart;
                        }
                        if (s.MultipliersChanged && s.Multipliers.IsCreated)
                        {
                            var def = ClothEdits.DefinitionOf(e, res, out string _) ?? new ClothDefinition(inst.Key);
                            var bytes = new NativeArray<byte>(s.Multipliers.Length, Allocator.TempJob);
                            try
                            {
                                ClothBrush.MultiplierBytes(s.Multipliers, bytes);
                                def.Multipliers = bytes.ToArray();
                            }
                            finally { bytes.Dispose(); }
                            ClothEdits.StoreDefinition(e, def, res);
                        }
                        e.Broken.Clear();
                        e.Broken.AddRange(inst.BrokenNow());
                        // (7.3a, spec 9.1) a damage click's small holes join the same entry as its drape: one «Quick tear», one undo (no look value: R1)
                        if (s.B.Quick != null)
                        {
                            string dwhy = s.DamageCommit(block, inst.Key);
                            if (dwhy != null) Debug.LogWarning("cloth: the damage set's small holes were not kept: " + dwhy);
                        }
                        GrabsInto(s, e, inst);   // 7.3: a grab made, moved or released; the grabs' forces (ClothFollow.cs)
                        var o = s.O;
                        string label = o.Label ?? DefaultLabel(s.Mode);
                        o.Label = label;
                        edit = Part.Runtime.Session.Commands.Execute(new ClothEditCommand(node, block, label), o);
                        r.Committed = edit.Ok && edit.Status == CommandStatus.Ok;
                        if (r.Committed && s.B.Quick != null && s.B.Quick.HolesMerged) Part.ReportHolesMerged(node, inst.Key);
                        if (!edit.Ok && s.Started && inst.Sim != null && inst.Smr) { inst.KeptAhead = false; inst.Rebuild(); }   // a refused entry: the target back to its block as a cancel does (view and model agree)
                    }
                }
                LastSolveDigest = s.In?.Digest ?? LastSolveDigest;
                LastSolveSample = s.In?.Sample ?? LastSolveSample;
                CoverageDirty = true;
            }
            else
            {
                r.Cancelled = true;
                FollowCancelled(s);   // 7.3: an automatic follow cancelled waits until its targets moved again and stood still (ClothFollow.cs)
                // the target back to its block, while it stays and its renderer is there (a part swap, a card change or a scene's end destroys it first)
                if (restore && inst.Sim != null && s.Started && inst.Smr) inst.Rebuild();
            }
        }

        /// <summary>
        /// (7.3, the lead's ruling 06:45 (4)) A tear, cut or hole that touched nothing makes nothing: no log operation, no entry; the run ends ok with its counts 0
        /// (Committed and Cancelled false: the reply says so). The target back to its block as a cancel does (nothing of it changed).
        /// </summary>
        internal void EndNothing(DrapeSession s)
        {
            if (Session != s) return;
            Session = null;
            var inst = s.Target;
            var r = s.Result;
            string node = NodeId;
            try { if (inst.Sim != null && s.Started && inst.Smr) inst.Rebuild(); }
            finally
            {
                s.Run.Session = r;
                s.Dispose();
                s.Run.Finish();
                Part.RaiseSessionEnded(node, r);
            }
        }

        /// <summary>Cancels the session (1) or does nothing (0); <paramref name="restore"/> false when the instances go right after (no rebuild).</summary>
        public int CancelSession(string why = null, bool restore = true)
        {
            var s = Session;
            if (s == null) return CancelWaiting(why) ? 1 : 0;
            EndSession(s, false, why ?? "cancelled: the session was cancelled", null, restore);
            return 1;
        }
    }

    public sealed partial class ClothPart
    {
        // ------------------------------------------------------------ settings (AppSettings.Finish sets them)

        /// <summary>cloth.toolFrameMs (2-50, default 8): the main thread's time a frame for an interactive session's solve (at least one step a frame).</summary>
        public static int ToolFrameMs = 8;
        /// <summary>cloth.toolRelaxSteps (0-1200, default 120): the cap of a relax after a release.</summary>
        public static int ToolRelaxSteps = 120;
        /// <summary>cloth.coverReach (0.02-1, default 0.15 units): the distance under which cloth covers the skin.</summary>
        public static float CoverReach = 0.15f;
        /// <summary>(7.3a, the lead's ruling 2026-11-12 15:46) The running stretch tear's tip factor the session passes (ClothParams.TearTipFactor): an edge at a
        /// tear's tip is over at tearLimit x this. A constant of the runtime (no saved value, no setting, no command argument): 1 until the lead rules after QE3;
        /// QE3's report sets it for its own runs.</summary>
        public static float TearTipFactor = 1f;

        /// <summary>(tests) Called after every step of a session (node, instance, the session's steps so far); null in the app (nothing runs).</summary>
        public static Action<string, ClothInstance, int> SessionStepProbe;

        /// <summary>A session ended (node, result): committed, unchanged or cancelled.</summary>
        public event Action<string, DrapeSessionResult> SessionEnded;

        internal void RaiseSessionEnded(string node, DrapeSessionResult r)
        {
            var h = SessionEnded;
            if (h == null) return;
            foreach (Action<string, DrapeSessionResult> d in h.GetInvocationList())
            {
                try { d(node, r); }
                catch (Exception e) { Debug.LogWarning("cloth: a SessionEnded handler threw: " + e); }
            }
        }

        /// <summary>What runs on the character now (None for an unknown node).</summary>
        public ClothBusy Busy(string nodeId) => CharaOf(nodeId)?.BusyNow() ?? ClothBusy.None;

        /// <summary>The stage SessionOf reads for an entry waiting for the character's stillness.</summary>
        public const string WaitStage = "wait";

        /// <summary>
        /// The session of the character; null when none runs. A command's entry waiting for the character's stillness (contract R11) reads as its session:
        /// the requested mode and garment, Steps 0, Stage "wait" (R-F (i): Busy reads Session then too).
        /// </summary>
        public DrapeSessionInfo SessionOf(string nodeId)
        {
            var c = CharaOf(nodeId);
            var s = c?.Session;
            if (s == null)
            {
                var w = c?.Waiting;
                return w == null ? null : new DrapeSessionInfo { Key = w.Key, Mode = w.Mode, Steps = 0, Scripted = true, Stage = WaitStage };
            }
            var info = new DrapeSessionInfo { Key = s.Target.Key, Mode = s.Mode, Steps = s.Steps, Relaxing = s.Relaxing, Scripted = s.Scripted, CatchingUp = s.CatchingUp };
            FollowInfo(s, info);   // 7.3 (ClothFollow.cs)
            if (s.TakeOff != null)
            {
                info.Stage = s.InStageD || s.TakeOff.Done ? "item" : s.TakeOff.Stage;
                info.Progress = s.TakeOff.Progress;
                info.Steps = s.TakeOff.Result.SlideSteps + s.TakeOff.Result.LiftSteps + s.TakeOff.Result.FallSteps;
            }
            return info;
        }

        /// <summary>
        /// Begins a session on a still instance at this frame (its inputs copied now, 7.1's settle rule). A relax of the character running is committed first as it
        /// stands (its own entry). Refused (a done run): busy (cloth.busyTool) with a press, scripted points, a settle or a re-settle running; unavailable with no
        /// instance; bad_args for a live instance or a mode that is none. The field of the request's pose is baked when it is not ready and the session waits for
        /// it. Scripted (<see cref="DrapeBegin.Points"/> given): the points run with their steps over frames, then the relax, then the commit; the run is done at
        /// the commit. Interactive: the run is done at the commit after SessionRelease, or at a cancel. The commit is one entry with <paramref name="o"/>.
        /// </summary>
        public DrapeRun BeginSession(string nodeId, ClothGarmentKey key, DrapeBegin b, ExecuteOptions o)
        {
            var c = CharaOf(nodeId);
            if (c == null) return DrapeRun.Failed(Unavailable, "character " + nodeId + " has no cloth instance");
            return c.BeginSession(key, b, o);
        }

        /// <summary>Interactive drag: the grab's target now (world). False when no interactive drag runs.</summary>
        public bool SessionMove(string nodeId, Vector3 target)
        {
            var s = CharaOf(nodeId)?.Session;
            if (s != null && s.IsSlide && !s.Scripted && !s.Released && !s.CatchingUp && s.Started) { s.SlideToward(target); return true; }
            if (s == null || s.Scripted || s.Released || !s.IsDrag || !s.Started) return false;
            s.MoveTarget(target);
            return true;
        }

        /// <summary>Interactive stroke: a brush point at the hit on the target (not snapped), with the frame's real time (at most 1/30 s). False when no interactive stroke runs.</summary>
        public bool SessionPoint(string nodeId, Vector3 point, float dt)
        {
            var c = CharaOf(nodeId);
            var s = c?.Session;
            if (s == null || s.Scripted || s.Released || s.IsDrag || !s.Started) return false;
            if (s.IsTearOp) { s.Stroke.Add(point); return true; }
            float t = Mathf.Clamp(dt, 0f, ClothBrush.MaxFrameDt);
            if (s.Brush(point, t, ClothBrush.PushRate * t)) s.Target.WritePort(s.Skin);
            return true;
        }

        /// <summary>The release of an interactive session: with <paramref name="relax"/> the relax runs (drag, smooth, restore) and the commit follows; without, the commit is now. False when none.</summary>
        public bool SessionRelease(string nodeId, bool relax)
        {
            var c = CharaOf(nodeId);
            var s = c?.Session;
            if (s == null || s.Scripted || s.Released) return false;
            if (!s.Started) { c.CancelSession("cancelled: released before the field was ready"); return true; }
            if (s.IsSlide)
            {
                // the slide's catch-up: the remaining stages to where the pointer let go, then the release and the relax (spec 7.2 item 6)
                if (s.CatchingUp) return true;
                s.CatchingUp = true;
                s.CatchUpRelax = relax;
                return true;
            }
            if (s.IsTearOp)
            {
                s.RunTearOp();
                if (s.TearWhy != null && !s.PositionsChanged) { c.EndSession(s, false, s.TearWhy, CommandCodes.BadArgs); return true; }
                if (s.TearNothing) { c.EndNothing(s); return true; }
                if (s.PositionsChanged) s.Target.WritePort(s.Skin);
            }
            if (!s.Release(relax)) c.EndSession(s, true, null);
            return true;
        }

        /// <summary>Cancels the character's session (pressed, scripted or relaxing): everything back to its start, no entry. 1 when one ran, else 0.</summary>
        public int CancelSession(string nodeId) => CharaOf(nodeId)?.CancelSession() ?? 0;

        /// <summary>
        /// A bake of the character waits for its session: a relax, a released press's catch-up or a scripted session runs to its commit now (synchronously)
        /// and an automatic follow is committed as it stands; true then and when none runs. False while an interactive press is held. FinishSettleNow calls it
        /// first.
        /// </summary>
        public bool FinishSessionNow(string nodeId)
        {
            var c = CharaOf(nodeId);
            if (c == null) return true;
            bool ok = c.FinishSessionNow();
            if (ok) rt?.ApplyNow();
            return ok;
        }
    }
}
