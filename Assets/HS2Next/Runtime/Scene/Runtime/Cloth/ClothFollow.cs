// Grabs at run time (7.3): what a grab holds, the grabs of a character, the tool's «Grab» (a drag whose release names
// what holds the garment), the panel's «Release», and the follow (a session that brings grabbed cloth to targets that moved in a still scene).
//   the stages   a grab's target moves along a straight line from where its centre is to its point in stages of at most `stage` units, each held for
//                `stepsPer` steps; after the last stage the targets are held until every centre is within 0.02 units of its target or 120 more steps
//                have run (spec 6.3); a command's fixed steps run exactly that many steps (the stages spread over them, the rest held)
//   the watch    once a frame after the part's motion, only while a character has a grab on a still instance: each grab's point now against the point
//                of the instance's last solve; a build of the instance (a commit, an undo, a redo, a load, a cancel), a change of its grabs, an undo or
//                a redo of anything and a jump re-base the points without a solve (the history restores both sides; spec 9.4); a point more than 0.01
//                units from its base starts a follow session when the character stands still, nothing else runs on it and no automatic re-settle is
//                due in the same still period (one solve a still period)
//   the follow   automatic: the targets followed each frame under cloth.toolFrameMs; released when its stages and hold are done and every target has
//                stood still for cloth.followQuietMs counted from its last motion; one entry «Grab follows» (the system's); a cancel restores the shape
//                and suspends those grabs until their targets have moved again and then stood still (cloth.followSuspended); a refused automatic
//                follow is tried again once its targets have stood still for cloth.followQuietMs after the refusal. A command's (cloth.follow,
//                cloth.grab.move): the targets at the request's points, fixed steps or spec 6.3's count, then the release passes, P2c, the re-take and the relax
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>(7.3) What a grab holds, resolved now (cloth.grabs' target, the panel's grab list, the follow's busy text, the tool's release).</summary>
    public sealed class DrapeGrabTarget
    {
        /// <summary>handL, handR (cf_J_Hand_L / _R of a character: its ragdoll's hand too), bone (any other bone), item (a node), point (world), missing
        /// (the node or the bone does not resolve now: the grab stays saved and inert, spec 14.2).</summary>
        public string Kind;
        /// <summary>The character or item node (null for a point); the bone (null unless handL, handR or bone).</summary>
        public string NodeId, Bone;
        /// <summary>The target as the block keeps it.</summary>
        public ClothPoint To;
        /// <summary>The target's world point now; null when missing.</summary>
        public Vector3? At;
    }

    /// <summary>(7.3) One grab of a character's cloth block (cloth.grabs, the panel's grab list), built or not.</summary>
    public sealed class DrapeGrabRow
    {
        /// <summary>The garment: the character, its part and renderer, its key.</summary>
        public string NodeId, Part, Renderer;
        public ClothGarmentKey Key;
        /// <summary>The grab's id in its entry (g1, g2, ...), its centre render vertex (a source vertex, spec 13 / S's rule 4), its radius.</summary>
        public string Grab;
        public int Vertex;
        public float Radius;
        /// <summary>Its target resolved now (Kind missing when it does not resolve).</summary>
        public DrapeGrabTarget Target;
        /// <summary>The grabbed centre's distance to the target now (units); null while the instance is not built or the target is missing.</summary>
        public float? Reach;
        /// <summary>The last solve's force on the grab (7.1 5.4: sum |lambda| / h^2); 0 before any solve.</summary>
        public float Force;
    }

    /// <summary>
    /// (7.3, spec 6.3) Grab targets moved in stages: each target along the straight line from where it starts to its goal by at most the stage length a stage,
    /// each stage held for its steps; after the last stage, held until every grabbed centre is within <see cref="Reach"/> of its goal or <see cref="HoldSteps"/>
    /// more steps have run. With fixed steps exactly that many steps run: the move is split into min(ceil(L / stage), steps / stepsPer) equal stages (at least
    /// one), the steps left held at the goals. A goal that moves (the automatic follow) starts new stages from where the targets are.
    /// </summary>
    internal sealed class ClothGrabStages
    {
        public const int HoldSteps = 120;
        public const float Reach = 0.02f;
        /// <summary>(the lead's 09:19 (3)) The hold ends by stall: from this many hold steps on, when the centres' largest distance to their targets has shrunk
        /// by less than <see cref="StallShrink"/> over the last this many steps (a target the contact keeps out of reach). Not for fixed steps.</summary>
        public const int StallSteps = 16;
        public const float StallShrink = 0.002f;
        readonly List<float> holdReach = new List<float>();
        /// <summary>The hold ended by stall (not within reach, not at its 120 steps).</summary>
        public bool Stalled { get; private set; }

        readonly ClothSim sim;
        public readonly int[] Kids, Centres;
        public readonly float3[] At, Goal;
        readonly float stage;
        readonly int stepsPer, fixedSteps;
        readonly float3[] inc;
        readonly int fixedStages;
        int stagesDone, inStage, held;
        /// <summary>Steps run so far.</summary>
        public int Steps;
        /// <summary>(the lead's 08:35 (3)) Stages begun, steps in stages, steps in holds, the largest centre-to-target distance every 8 hold steps; the real times
        /// (Stopwatch seconds) the last hold began and the move ended.</summary>
        public int StagesRun, StageSteps, HeldSteps;
        public readonly List<float> Reach8 = new List<float>();
        public double HoldBegan = double.NaN, Ended = double.NaN;
        /// <summary>The move ended: its stages and its hold (or its fixed steps).</summary>
        public bool Done { get; private set; }

        public ClothGrabStages(ClothSim sim, int[] kids, int[] centres, float3[] start, float3[] goal, float stage, int stepsPer, int fixedSteps)
        {
            this.sim = sim;
            Kids = kids;
            Centres = centres;
            At = (float3[])start.Clone();
            Goal = (float3[])goal.Clone();
            this.stage = stage > 0f ? stage : 0.05f;
            this.stepsPer = Math.Max(1, stepsPer);
            this.fixedSteps = fixedSteps;
            if (fixedSteps > 0)
            {
                float len = 0f;
                for (int i = 0; i < At.Length; i++) len = math.max(len, math.distance(At[i], Goal[i]));
                fixedStages = len > 0f ? Math.Min((int)math.ceil(len / this.stage), Math.Max(1, fixedSteps / this.stepsPer)) : 0;
                inc = new float3[At.Length];
                for (int i = 0; i < At.Length && fixedStages > 0; i++) inc[i] = (Goal[i] - At[i]) / fixedStages;
            }
        }

        /// <summary>A new goal of target <paramref name="i"/> (a target that moved): the stages start again from where the targets are.</summary>
        public void SetGoal(int i, float3 g)
        {
            if (fixedSteps > 0 || Goal[i].Equals(g)) return;
            Goal[i] = g;
            Done = false;
            Stalled = false;
            held = 0;
            holdReach.Clear();
        }

        /// <summary>Before a step: a stage's targets when the last stage was held its steps; false when the move is done (no step).</summary>
        public bool BeforeStep()
        {
            if (fixedSteps > 0)
            {
                if (Steps >= fixedSteps) { Done = true; return false; }
                if (inStage <= 0 && stagesDone < fixedStages)
                {
                    stagesDone++;
                    for (int i = 0; i < At.Length; i++)
                    {
                        At[i] = stagesDone == fixedStages ? Goal[i] : At[i] + inc[i];
                        sim.Grabs.MoveTo(Kids[i], At[i]);
                    }
                    inStage = stepsPer;
                    StagesRun++;
                }
                return true;
            }
            if (Done) return false;
            if (inStage > 0) return true;
            bool any = false;
            for (int i = 0; i < At.Length; i++)
            {
                float3 d = Goal[i] - At[i];
                float len = math.length(d);
                if (!(len > 1e-6f)) continue;
                At[i] = len <= stage ? Goal[i] : At[i] + d * (stage / len);
                sim.Grabs.MoveTo(Kids[i], At[i]);
                any = true;
            }
            if (any) { inStage = stepsPer; held = 0; holdReach.Clear(); StagesRun++; return true; }
            float r = ReachNow();
            if (held == 0 && holdReach.Count == 0) holdReach.Add(r);   // the distance at the hold's start
            if (held >= HoldSteps || r <= Reach) { Done = true; Ended = Clock; return false; }
            if (held >= StallSteps && holdReach.Count > held && holdReach[held - StallSteps] - holdReach[held] < StallShrink) { Done = true; Stalled = true; Ended = Clock; return false; }
            return true;
        }

        static double Clock => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

        /// <summary>After a step: the targets held where the step moved them; the stage's or the hold's count.</summary>
        public void AfterStep()
        {
            Steps++;
            sim.Grabs.Hold();
            if (inStage > 0)
            {
                inStage--;
                StageSteps++;
                if (inStage == 0 && (fixedSteps <= 0 || stagesDone >= fixedStages)) HoldBegan = Clock;
            }
            else
            {
                if (held == 0 && double.IsNaN(HoldBegan)) HoldBegan = Clock;
                held++;
                HeldSteps++;
                float r = ReachNow();
                if (fixedSteps <= 0) holdReach.Add(r);
                if (held % 8 == 0) Reach8.Add(r);
            }
            if (fixedSteps > 0 && Steps >= fixedSteps) { Done = true; Ended = Clock; }
        }

        /// <summary>The largest distance of a grabbed centre to its goal now (units).</summary>
        public float ReachNow()
        {
            var x = sim.State.X;
            float r = 0f;
            for (int i = 0; i < Centres.Length; i++) if (Centres[i] >= 0 && Centres[i] < x.Length) r = math.max(r, math.distance(x[Centres[i]], Goal[i]));
            return r;
        }
    }

    /// <summary>(7.3) What a session of the grab's modes carries: the follow (automatic or a command's), the tool's grab press at its release, a grab's release.</summary>
    internal sealed class DrapeGrabWork
    {
        static readonly ConditionalWeakTable<DrapeBegin, DrapeGrabWork> table = new ConditionalWeakTable<DrapeBegin, DrapeGrabWork>();

        /// <summary>The work a begin carries (the follow's and the release's begins are made by this file); null for every other begin.</summary>
        internal static DrapeGrabWork Of(DrapeBegin b) => b != null && table.TryGetValue(b, out var w) ? w : null;

        internal static DrapeBegin Attach(DrapeBegin b, DrapeGrabWork w)
        {
            table.Remove(b);
            table.Add(b, w);
            return b;
        }

        /// <summary>The watch's follow (not a command's).</summary>
        public bool Automatic;
        /// <summary>(the lead's 09:19 (5)) An automatic follow a follow command took over: ended without an entry and without suspending its grabs.</summary>
        public bool TakenOver;
        /// <summary>Taken over by a command that does not follow this instance: the bases kept, no grab suspended, so the watch follows it again (spec 9.4).</summary>
        public bool Resume;
        /// <summary>(the lead's 10:53 (2)) An automatic follow: the targets of the garment's grabs that were in the model when it began (a node or a bone of one);
        /// one that leaves the model (deleted) cancels the follow at once.</summary>
        public readonly List<ClothPoint> LiveAtBegin = new List<ClothPoint>();
        /// <summary>Cancelled because such a target left the model: the shape back, no entry, the bases kept, no grab suspended.</summary>
        public bool TargetGone;
        /// <summary>A grab's release (the panel's «Release»): the grab's id.</summary>
        public string Release;
        /// <summary>cloth.grab.move: the grab moved (null: every grab of the instance) and its new target (null: it keeps its target).</summary>
        public string Only;
        public ClothPoint To;
        /// <summary>Fixed steps (a command's, 1-4800); -1: spec 6.3's count.</summary>
        public int Steps = -1;
        /// <summary>The automatic follow: each grab's last motion (real time) as the watch saw it, and the grabs that wait (suspended).</summary>
        public readonly Dictionary<string, double> MovedAt = new Dictionary<string, double>(StringComparer.Ordinal);
        public readonly HashSet<string> Skip = new HashSet<string>(StringComparer.Ordinal);
        public double Begun;
        public bool Endless;
        /// <summary>The tool's grab press at its release (SessionReleaseGrab): what holds the garment and its point.</summary>
        public ClothPoint HoldTo;
        public float3 HoldAt;
        public bool Holding;
        // the session's stages and what they move: per target the grab's id and its point (followed each frame by the automatic follow)
        public ClothGrabStages Stages;
        public readonly List<(string id, ClothPoint to, double movedAt)> Targets = new List<(string, ClothPoint, double)>();
        /// <summary>(the lead's 08:35 (3) and (4)) The real times (Stopwatch seconds) the session's stages began (its field ready) and its release ran.</summary>
        public double Started = double.NaN, Released = double.NaN;
        /// <summary>The solver id of the press's new grab during its relax.</summary>
        public const int NewKid = 0x7310;
    }

    internal sealed partial class DrapeSession
    {
        /// <summary>(7.3) The work of a follow, a grab press at its release, or a grab's release; null for every other session.</summary>
        internal DrapeGrabWork GrabWork;
        /// <summary>(7.3) Why a session of the grab's modes cannot begin (null: it can) and its code.</summary>
        internal string GrabWhy, GrabWhyCode;
        /// <summary>(7.3) The release runs its passes, the re-take and the relax although nothing stepped (a grab's release).</summary>
        internal bool ForceMoved;

        public bool IsFollow => Mode == DrapeModes.Follow;
        /// <summary>The tool's «Grab» press (a drag until its release names what holds the garment).</summary>
        public bool IsGrabPress => Mode == DrapeModes.Grab && GrabWork?.Release == null;
        /// <summary>A grab's release (the panel's «Release»).</summary>
        public bool IsGrabRelease => Mode == DrapeModes.Grab && GrabWork?.Release != null;
        /// <summary>A command's follow (fixed or spec 6.3's steps) or a grab's release: run as a scripted session.</summary>
        bool GrabScripted => GrabWork != null && (IsGrabRelease || (IsFollow && !GrabWork.Automatic));

        /// <summary>The session's start for the grab's modes (after the request's grabs were taken again); true when the mode's start is done here.</summary>
        bool StartGrabWork()
        {
            var sim = Target.Sim;
            if (IsGrabPress)
            {
                var e = C.EntryOf(Target.Key);
                if (e != null && e.Grabs.Count >= ClothLimits.MaxGrabs)
                {
                    GrabWhyCode = CommandCodes.BadArgs;
                    GrabWhy = ClothFindings.Limit + ": more than " + ClothLimits.MaxGrabs + " grabs on " + Target.Key.Part + " " + Target.Key.Renderer;
                    return true;
                }
                return false;
            }
            var w = GrabWork;
            if (w == null) return false;
            var rows = Target.GrabRows;
            if (IsGrabRelease)
            {
                int k = IndexOfGrab(rows, w.Release);
                if (k < 0) { GrabWhyCode = CommandCodes.NotFound; GrabWhy = "no grab \"" + w.Release + "\" on " + Target.Key.Part + " " + Target.Key.Renderer; return true; }
                sim.Grabs.Release(rows[k].kid, sim.State);
                ForceMoved = true;
                Result.Grab = w.Release;
                return true;
            }
            if (!IsFollow) return false;
            // the followed grabs: their targets start where their centres are (the request's re-grab put each target at its point: held back here) and move in
            // stages to their points (the request's, or a re-target's); the others stay at the request's points as in every session
            In.Grabs.TryGetValue(Target, out var points);
            var rp = sim.Graph.RenderToParticle;
            var kids = new List<int>();
            var centres = new List<int>();
            var start = new List<float3>();
            var goal = new List<float3>();
            var ids = sim.Grabs.Id.AsArray();
            for (int k = 0; k < rows.Count; k++)
            {
                var g = rows[k];
                if (w.Only != null && !string.Equals(g.id, w.Only, StringComparison.Ordinal)) continue;
                if (w.Skip.Contains(g.id)) continue;
                int gi = ids.IndexOf(g.kid);
                if (gi < 0 || g.vertex < 0 || g.vertex >= rp.Length) continue;
                var to = w.Only != null && w.To != null ? w.To : g.to;
                Vector3 at;
                if (w.Only != null && w.To != null) { if (!C.Part.PointOf(to, out at)) continue; }
                else if (points != null && k < points.Length && points[k].HasValue) at = points[k].Value;
                else continue;   // its point does not resolve: inert (spec 14.2)
                float3 c0 = sim.Grabs.Target0[gi];
                sim.Grabs.Target1[gi] = c0;
                kids.Add(g.kid);
                centres.Add(rp[g.vertex]);
                start.Add(c0);
                goal.Add(at);
                w.Targets.Add((g.id, to, w.MovedAt.TryGetValue(g.id, out double m) ? m : double.NegativeInfinity));
            }
            if (kids.Count == 0)
            {
                GrabWhyCode = CommandCodes.NotFound;
                GrabWhy = w.Only != null ? "no grab \"" + w.Only + "\" of " + Target.Key.Renderer + " has a target to follow" : "no grab of " + Target.Key.Renderer + " has a target to follow";
                return true;
            }
            int steps = w.Automatic ? -1 : w.Steps;
            w.Stages = new ClothGrabStages(sim, kids.ToArray(), centres.ToArray(), start.ToArray(), goal.ToArray(), B.Stage, B.StepsPer, steps);
            w.Started = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            Result.Grabs = kids.Count;
            Result.Grab = w.Only;
            return true;
        }

        static int IndexOfGrab(IReadOnlyList<(string id, int kid, ClothPoint to, float radius, float compliance, int vertex)> rows, string id)
        {
            for (int k = 0; k < rows.Count; k++) if (string.Equals(rows[k].id, id, StringComparison.Ordinal)) return k;
            return -1;
        }

        /// <summary>A command's follow (its stages and hold, or its fixed steps) or a grab's release (nothing to step) until the budget; true when done.</summary>
        bool AdvanceGrabWork(double budgetMs)
        {
            var st = GrabWork?.Stages;
            if (IsGrabRelease || st == null) return true;
            var sw = Stopwatch.StartNew();
            while (true)
            {
                if (!st.BeforeStep()) { Result.Reach = st.ReachNow(); return true; }
                Step();
                st.AfterStep();
                if (budgetMs > 0 && sw.Elapsed.TotalMilliseconds >= budgetMs) return false;
            }
        }

        /// <summary>The automatic follow's frame: the followed points now (a moved one starts new stages), steps under the budget, the stretch tear once a frame.
        /// True when its stages and hold are done and every target has stood still for cloth.followQuietMs (the caller releases it).</summary>
        internal bool AdvanceFollowFrame(double budgetMs, double now)
        {
            var w = GrabWork;
            var st = w?.Stages;
            if (st == null) return true;
            for (int i = 0; i < w.Targets.Count; i++)
            {
                var t = w.Targets[i];
                if (!C.Part.PointOf(t.to, out Vector3 at)) continue;   // gone: held where it is
                // the goal is the point where the target's quiet clock last started (the lead's 08:35 (1)): within the tolerance of it the target stands
                if (!(math.distance(st.Goal[i], (float3)at) > ClothChara.FollowMotion)) continue;
                w.Targets[i] = (t.id, t.to, now);
                st.SetGoal(i, at);
            }
            int before = Result.Steps;
            var sw = Stopwatch.StartNew();
            do
            {
                if (!st.BeforeStep()) break;
                Step();
                st.AfterStep();
            }
            while (budgetMs > 0 && sw.Elapsed.TotalMilliseconds < budgetMs);
            if (Result.Steps != before)
            {
                Target.WritePort(Skin);
                if (Prm.TearLimit > 0f && !stretchOff) StretchTear();
            }
            Result.Reach = st.ReachNow();
            double quiet = ClothPart.FollowQuietMs / 1000.0, last = double.NegativeInfinity;
            foreach (var t in w.Targets) last = Math.Max(last, t.movedAt);
            bool still = now - last >= quiet;
            w.Endless = !still && now - w.Begun >= Math.Max(1.0, 2.0 * quiet);
            return st.Done && still;
        }

        /// <summary>The tool's grab press after its release: the drag's target moved in stages to the point that holds the garment; true when done.</summary>
        bool GrabCatchUp(double budgetMs)
        {
            var st = GrabWork?.Stages;
            if (st == null || !IsGrabPress) return true;
            var sw = Stopwatch.StartNew();
            bool done, stepped = false;
            while (true)
            {
                if (!st.BeforeStep()) { done = true; break; }
                Step();
                stepped = true;
                Result.CatchUpSteps++;
                st.AfterStep();
                if (budgetMs > 0 && sw.Elapsed.TotalMilliseconds >= budgetMs) { done = false; break; }
            }
            // the gesture's steps tear an armed garment once a frame (spec 6.2), as the press's own frames did
            if (stepped && Prm.TearLimit > 0f && !stretchOff) StretchTear();
            return done;
        }

        /// <summary>The tool's grab press, its release named a target: the stages from the drag's last target to the target's point now. False when it cannot.</summary>
        internal bool HoldGrabAt(ClothPoint to, Vector3 at)
        {
            if (!IsGrabPress || !grabbed || Centre < 0) return false;
            GrabWork ??= new DrapeGrabWork();
            GrabWork.HoldTo = to;
            GrabWork.HoldAt = at;
            GrabWork.Holding = true;
            GrabWork.Stages = new ClothGrabStages(Target.Sim, new[] { GrabId }, new[] { Centre }, new[] { lastTarget }, new[] { (float3)at }, B.Stage > 0f ? B.Stage : ButtonStage, Math.Max(1, B.StepsPer), -1);
            GrabWork.Started = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            return true;
        }

        /// <summary>The press's new grab takes hold before the relax (its radius the session's, its compliance from its strength), its target at the held point.</summary>
        void GrabBeforeRelax()
        {
            var w = GrabWork;
            if (w != null) w.Released = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;
            if (!IsGrabPress || w == null || !w.Holding || Centre < 0) return;
            var sim = Target.Sim;
            sim.Grabs.Add(DrapeGrabWork.NewKid, sim.State, Centre, GrabRadius, ClothEditSolve.GrabCompliance(B.Strength));
            sim.Grabs.MoveTo(DrapeGrabWork.NewKid, w.HoldAt);
            sim.Grabs.Hold();
        }

        /// <summary>The press's grab radius as the entry keeps it (ClothEdits' limits).</summary>
        internal float GrabRadius => Mathf.Clamp(B.Radius, ClothEdits.MinRadius, ClothEdits.MaxRadius);
    }

    public sealed partial class ClothChara
    {
        /// <summary>(7.3; the lead's 12:48: 1 mm, so a move the eye cannot see makes no entry of its own) A grab's target moved this far (units) from its
        /// point of the last solve: a follow is due (spec 9.4). A slow drift is followed once it has grown to this from the base.</summary>
        public const float FollowStart = 0.01f;
        /// <summary>(7.3, the lead's 08:35 (1)) A grab's target farther than this (units, the pose tolerance) from the point where its quiet clock last started:
        /// its motion; the clock restarts there (a slow drift never reads as stillness).</summary>
        public const float FollowMotion = 1e-4f;

        sealed class FollowGrab
        {
            public string Id;
            /// <summary>The point of the last solve; the point where the quiet clock last started (the lead's 08:35 (1)).</summary>
            public Vector3? Base, Seen;
            public double MovedAt = double.NegativeInfinity;
            public bool Suspended;
            /// <summary>When the grab was suspended (Stopwatch seconds): its quiet time is counted from here when the target has not moved since.</summary>
            public double SuspendedAt = double.NegativeInfinity;
            /// <summary>A cancelled follow's grab: its suspension ends only after the target moved again (after SuspendedAt) and then stood still.</summary>
            public bool UntilMoved;
        }

        sealed class FollowRec
        {
            public ClothSim Sim;
            public string Sig;
            public bool KeepBase;
            public readonly List<FollowGrab> Grabs = new List<FollowGrab>();
        }

        Dictionary<ClothInstance, FollowRec> followRecs;
        readonly List<ClothInstance> followDrop = new List<ClothInstance>();
        bool followRebaseHere;
        /// <summary>(7.3, tests) Grab points sampled by the watch; automatic follows begun; the last refusal of one; the grabs' forces of the last solve.</summary>
        public long FollowSamples { get; private set; }
        public int FollowsBegun { get; private set; }
        public string FollowRefused { get; private set; }
        readonly Dictionary<(ClothGarmentKey, string), float> lastForce = new Dictionary<(ClothGarmentKey, string), float>();

        /// <summary>(7.3, the lead's 08:35 (3) and (4); tests and the report) The last session of the grab's modes that ended on the character: its phases.</summary>
        public sealed class GrabTrace
        {
            public string Mode;
            public bool Automatic, Committed;
            /// <summary>Real times (Stopwatch seconds): the session's request, its stages' start (the field ready), its last hold's start, its move's end, its
            /// release, its end.</summary>
            public double Begun, Started, HoldBegan, MoveEnded, Released, Ended;
            public int Stages, StageSteps, HoldSteps, RelaxSteps, Steps, CatchUpSteps;
            public bool Stalled;
            public float Reach;
            public readonly List<float> Reach8 = new List<float>();
            public override string ToString()
            {
                var inv = System.Globalization.CultureInfo.InvariantCulture;
                string T(double t) => double.IsNaN(t) ? "-" : (t - Begun).ToString("0.000", inv);
                return Mode + (Automatic ? " (automatic)" : "") + (Committed ? " committed" : " not committed") + ": stages " + Stages + " (" + StageSteps + " steps), hold "
                       + HoldSteps + " steps" + (Stalled ? " (ended by stall)" : "") + ", catch-up " + CatchUpSteps + ", relax " + RelaxSteps + ", steps " + Steps + ", reach " + Reach.ToString("0.0000", inv)
                       + "; the centre's distance every 8 hold steps [" + string.Join(", ", Reach8.ConvertAll(r => r.ToString("0.0000", inv))) + "]; times from the request: stages "
                       + T(Started) + " s, hold " + T(HoldBegan) + " s, move ended " + T(MoveEnded) + " s, release " + T(Released) + " s, end " + T(Ended) + " s";
            }
        }

        /// <summary>The last grab-mode session's phases (null before any).</summary>
        public GrabTrace LastGrabTrace { get; private set; }

        void KeepTrace(DrapeSession s, bool committed)
        {
            var w = s.GrabWork;
            if (w == null || (!s.IsFollow && !s.IsGrabPress && !s.IsGrabRelease)) return;
            var st = w.Stages;
            var t = new GrabTrace
            {
                Mode = s.Mode, Automatic = w.Automatic, Committed = committed, Begun = s.T0 / (double)Stopwatch.Frequency, Started = w.Started, Released = w.Released,
                Ended = Now, RelaxSteps = s.Result.RelaxSteps, Steps = s.Result.Steps, CatchUpSteps = s.Result.CatchUpSteps, Reach = s.Result.Reach,
            };
            if (st != null)
            {
                t.Stages = st.StagesRun;
                t.StageSteps = st.StageSteps;
                t.HoldSteps = st.HeldSteps;
                t.Stalled = st.Stalled;
                t.HoldBegan = st.HoldBegan;
                t.MoveEnded = st.Ended;
                t.Reach8.AddRange(st.Reach8);
            }
            LastGrabTrace = t;
        }

        /// <summary>The character's block entry of a garment now (the model's), or null.</summary>
        internal ClothPartEntry EntryOf(ClothGarmentKey key) => (R?.Node?.State as CharaNodeState)?.Cloth?.Find(key);

        /// <summary>A jump (or a rebuild of the character): the follow's points re-based at the next watch.</summary>
        internal void FollowRebaseHere() => followRebaseHere = true;

        /// <summary>
        /// The watch (spec 9.4), once a frame from the part's LateApply: nothing while no still instance of the character has a grab (OI8); else each grab's point
        /// now against its base (the point of the instance's last solve), its motion, its suspension; a follow begun when one is due and the character may solve.
        /// </summary>
        internal void FollowWatch(double now, bool rebaseAll)
        {
            if (R == null || Buried || Suspended) return;
            // the lead's 10:53 (2), spec 14.2: a running automatic follow whose grab's target left the model (deleted) is cancelled at once: the shape back to its
            // start, no entry; the bases kept and no grab suspended, so the garment's grabs with live targets are followed again by the watch as usual
            if (Session is DrapeSession fs && fs.IsFollow && fs.GrabWork is DrapeGrabWork fw && fw.Automatic && !fw.TakenOver && fw.LiveAtBegin.Count > 0 &&
                fw.LiveAtBegin.Exists(p => !Part.InModel(p.Key)))
            {
                fw.TargetGone = true;
                EndSession(fs, false, "cancelled: a grab's target left the scene");
            }
            bool any = false;
            foreach (var i in Instances) if (!i.IsLive && i.Sim != null && i.GrabCount > 0) { any = true; break; }
            bool rebase = rebaseAll || followRebaseHere;
            followRebaseHere = false;
            if (!any)
            {
                if (followRecs != null && followRecs.Count > 0) followRecs.Clear();
                return;
            }
            followRecs ??= new Dictionary<ClothInstance, FollowRec>();
            if (followRecs.Count > 0)
            {
                followDrop.Clear();
                foreach (var k in followRecs.Keys) if (!Instances.Contains(k) || k.Sim == null || k.GrabCount == 0) followDrop.Add(k);
                foreach (var k in followDrop) followRecs.Remove(k);
            }
            double quiet = ClothPart.FollowQuietMs / 1000.0;
            ClothInstance due = null;
            FollowRec dueRec = null;
            foreach (var inst in Instances)
            {
                if (inst.IsLive || inst.Sim == null || inst.GrabCount == 0 || inst.Sleeping) continue;
                bool fresh = !followRecs.TryGetValue(inst, out var rec);
                if (fresh) followRecs[inst] = rec = new FollowRec();
                // a solve that ended in this frame (its entry not yet applied: the kept drape ahead of the instance) re-bases at the rebuild (the lead's 09:19 (2))
                bool solving = SessionSolves(inst) || inst.Settling || inst.KeptAhead;
                if (!solving)
                {
                    bool built = !ReferenceEquals(rec.Sim, inst.Sim), regrabbed = rec.Sig != inst.GrabSig;
                    if (rec.KeepBase && !fresh && !rebase && built && !regrabbed) rec.Sim = inst.Sim;   // a cancelled follow's rebuild keeps the bases (spec 9.4)
                    else if (fresh || rebase || built || regrabbed) Rebase(rec, inst);
                    rec.KeepBase = false;
                }
                bool dueHere = false;
                var rows = inst.GrabRows;
                for (int k = 0; k < rows.Count && k < rec.Grabs.Count; k++)
                {
                    var g = rec.Grabs[k];
                    FollowSamples++;
                    if (Part.PointOf(rows[k].to, out Vector3 at))
                    {
                        if (!g.Seen.HasValue || Vector3.Distance(g.Seen.Value, at) > FollowMotion) { g.Seen = at; g.MovedAt = now; }
                        if (g.Suspended && (!g.UntilMoved || g.MovedAt > g.SuspendedAt) && now - Math.Max(g.MovedAt, g.SuspendedAt) >= quiet)
                        {
                            g.Suspended = false;
                            g.UntilMoved = false;
                        }
                        if (!g.Suspended && g.Base.HasValue && Vector3.Distance(g.Base.Value, at) > FollowStart) dueHere = true;
                    }
                    else g.Seen = null;
                }
                if (dueHere && due == null && !solving) { due = inst; dueRec = rec; }
            }
            if (due == null || Session != null || Waiting != null || settle != null) return;
            // one solve a still period (spec 9.4, OG10): with resettleAuto on, a character whose pose left its drapes' last solve is the re-settle's
            if (Part.SceneValues.ResettleAuto && HasStillDrapeNow() && MovedSinceSolve()) return;
            if (Plays()) return;   // the character's own motion: no solve while it plays (spec 9.6); reading it keeps the character watched
            if (DrapeField(false).State == "cancelled") return;   // the user cancelled its field: no bake by the app itself
            BeginAutoFollow(due, dueRec, now);
        }

        bool HasStillDrapeNow()
        {
            foreach (var i in Instances) if (!i.IsLive && i.HasDrape && i.Sim != null) return true;
            return false;
        }

        /// <summary>The bases of an instance's grabs: their points now (a grab's suspension and last motion kept by its id).</summary>
        void Rebase(FollowRec rec, ClothInstance inst)
        {
            var old = new Dictionary<string, FollowGrab>(StringComparer.Ordinal);
            foreach (var g in rec.Grabs) if (g.Id != null) old[g.Id] = g;
            rec.Grabs.Clear();
            rec.Sim = inst.Sim;
            rec.Sig = inst.GrabSig;
            foreach (var r in inst.GrabRows)
            {
                Vector3? p = Part.PointOf(r.to, out Vector3 at) ? at : (Vector3?)null;
                var g = new FollowGrab { Id = r.id, Base = p, Seen = p };
                if (old.TryGetValue(r.id, out var o)) { g.MovedAt = o.MovedAt; g.Suspended = o.Suspended; g.SuspendedAt = o.SuspendedAt; g.UntilMoved = o.UntilMoved; }
                rec.Grabs.Add(g);
            }
        }

        void BeginAutoFollow(ClothInstance inst, FollowRec rec, double now)
        {
            var w = new DrapeGrabWork { Automatic = true, Begun = now };
            foreach (var g in rec.Grabs)
            {
                if (g.Id == null) continue;
                w.MovedAt[g.Id] = g.MovedAt;
                if (g.Suspended) w.Skip.Add(g.Id);
            }
            foreach (var r in inst.GrabRows) if (r.to != null && !r.to.IsWorld && Part.InModel(r.to.Key)) w.LiveAtBegin.Add(r.to);
            var b = DrapeGrabWork.Attach(new DrapeBegin { Mode = DrapeModes.Follow, NearField = true, Relax = true }, w);
            // the follow bakes its own field through the share of the panel and the tool (spec 9.4): one bake by the app itself a still period
            if (!FieldNear()) Part.AutoBakeDue(NodeId);
            var run = BeginSession(inst.Key, b, new ExecuteOptions { Source = CommandSource.System, Label = StudioOps.Labels.ClothFollow });
            FollowsBegun++;
            if (run.Done && run.ErrorCode != null)
            {
                // refused: those grabs wait until their targets have stood still for cloth.followQuietMs counted from the refusal (no new attempt every
                // frame); this overrides the wait for a motion that a cancel inside the refused session may have set
                FollowRefused = run.ErrorCode + ": " + run.Error;
                foreach (var g in rec.Grabs) { g.Suspended = true; g.SuspendedAt = now; g.UntilMoved = false; }
            }
        }

        /// <summary>The automatic follow's frame (AdvanceSession): steps under the budget; released (the passes, P2c, the re-take, the relax) when it is done and still.</summary>
        void AdvanceAutoFollow(DrapeSession s, double budgetMs)
        {
            if (!s.AdvanceFollowFrame(budgetMs, Now)) return;
            if (!s.Release(s.B.Relax)) EndSession(s, true, null);
        }

        /// <summary>An automatic follow cancelled (Esc, cloth.cancel, the undo router, a refusal): its grabs wait until their targets have moved again and then
        /// stood still, and the rebuild of the cancel keeps the bases (the follow is due again then, spec 9.4).</summary>
        void FollowCancelled(DrapeSession s)
        {
            KeepTrace(s, false);
            var w = s.GrabWork;
            if (!s.IsFollow || w == null || !w.Automatic || followRecs == null || !followRecs.TryGetValue(s.Target, out var rec)) return;
            if (w.TakenOver)
            {
                // taken over by a command for another garment: the bases kept, nothing suspended, so the watch follows it again after the command
                if (w.Resume) rec.KeepBase = true;
                return;
            }
            rec.KeepBase = true;
            if (w.TargetGone) return;   // the lead's 10:53 (2): a target that left the model suspends nothing; the live ones are followed again as usual
            foreach (var g in rec.Grabs)
            {
                if (g.Id == null || !w.Targets.Exists(t => string.Equals(t.id, g.Id, StringComparison.Ordinal))) continue;
                g.Suspended = true;
                g.SuspendedAt = Now;
                g.UntilMoved = true;
            }
        }

        /// <summary>A session's commit: the grab the press made, the grab moved or released, into the entry; the result's grab numbers; the grabs' forces.</summary>
        void GrabsInto(DrapeSession s, ClothPartEntry e, ClothInstance inst)
        {
            var w = s.GrabWork;
            var r = s.Result;
            if (w != null && s.IsGrabPress && w.Holding && s.Centre >= 0 && inst.Sim != null)
            {
                int v = inst.Sim.Graph.ParticleVertex[s.Centre];
                if (inst.Torn != null) v = inst.Torn.RootOf(v);
                var g = ClothEdits.Grab(e, v, s.GrabRadius, w.HoldTo, ClothEditSolve.GrabCompliance(s.B.Strength), out string why);
                r.Grab = g?.Id;
                r.Grabs = g != null ? 1 : 0;
                r.Reach = math.distance(inst.Sim.State.X[s.Centre], w.HoldAt);
                if (g == null && why != null) FollowRefused = why;
            }
            else if (w != null && s.IsGrabRelease) ClothEdits.Release(e, w.Release);
            else if (w != null && s.IsFollow && w.Only != null && w.To != null) ClothEdits.MoveGrab(e, w.Only, w.To, out _);
            if (w?.Stages != null && !s.IsGrabPress) r.Reach = w.Stages.ReachNow();
            KeepForces(inst);
            KeepTrace(s, true);
            if (w != null && s.IsGrabPress && w.Holding && inst.Sim != null) inst.Sim.Grabs.Release(DrapeGrabWork.NewKid, inst.Sim.State);
            if (w != null && s.IsFollow && w.Stages != null && followRecs != null && followRecs.TryGetValue(inst, out var rec))
                for (int i = 0; i < w.Targets.Count; i++)
                {
                    if (w.Only != null && w.To != null && string.Equals(w.Targets[i].id, w.Only, StringComparison.Ordinal)) continue;   // re-targeted: its regrab re-bases it
                    var g = rec.Grabs.Find(x => string.Equals(x.Id, w.Targets[i].id, StringComparison.Ordinal));
                    if (g != null) g.Base = w.Stages.Goal[i];
                }
        }

        /// <summary>The grabs' forces of a solve that ended (cloth.grabs' force: the last solve's, 7.1 5.4).</summary>
        void KeepForces(ClothInstance inst)
        {
            var sim = inst?.Sim;
            if (sim == null) return;
            var ids = sim.Grabs.Id.AsArray();
            foreach (var g in inst.GrabRows)
            {
                int gi = ids.IndexOf(g.kid);
                if (gi >= 0) lastForce[(inst.Key, g.id)] = sim.Grabs.Force[gi];
            }
        }

        /// <summary>A settle or a re-settle ended on these instances: their grabs' forces.</summary>
        void FollowSettled(List<ClothInstance> queue)
        {
            foreach (var i in queue) if (i.GrabCount > 0) KeepForces(i);
        }

        /// <summary>The last solve's force of a grab (0 before any).</summary>
        internal float ForceOf(ClothGarmentKey key, string grab) => lastForce.TryGetValue((key, grab), out float f) ? f : 0f;

        /// <summary>A command's follow waits for the character's stillness (contract R11), as the other sessions of a command; the automatic one never waits.</summary>
        static bool FollowWaits(DrapeBegin b) => b.Mode == DrapeModes.Follow && DrapeGrabWork.Of(b) is DrapeGrabWork w && !w.Automatic && w.Release == null;

        // the queue of a cloth.follow over several garments: one instance after another, merged into one entry
        sealed class FollowChain
        {
            public readonly List<(ClothGarmentKey key, DrapeBegin b)> Next = new List<(ClothGarmentKey, DrapeBegin)>();
            public ExecuteOptions O;
            public DrapeRun All;
            public DrapeSessionResult Sum;
            public DrapeRun Now;
        }

        FollowChain chain;

        internal DrapeRun FollowChainBegin(List<(ClothGarmentKey key, DrapeBegin b)> begins, ExecuteOptions o)
        {
            if (begins.Count == 1) return BeginSession(begins[0].key, begins[0].b, o);
            if (o.MergeKey == null) o.MergeKey = "cloth.follow:" + NodeId + ":" + Stopwatch.GetTimestamp();
            var ch = new FollowChain { O = o, All = new DrapeRun(), Sum = new DrapeSessionResult { Key = begins[0].key, Mode = DrapeModes.Follow, Settled = true } };
            ch.Next.AddRange(begins);
            chain = ch;
            ChainNext(ch);
            return ch.All;
        }

        void ChainNext(FollowChain ch)
        {
            if (ch.Next.Count == 0) { chain = null; ch.All.Session = ch.Sum; ch.All.Finish(); return; }
            var (key, b) = ch.Next[0];
            ch.Next.RemoveAt(0);
            var run = BeginSession(key, b, ch.O);
            ch.Now = run;
            run.WhenDone(r =>
            {
                var s = r.Session;
                if (s != null)
                {
                    ch.Sum.Grabs += s.Grabs;
                    ch.Sum.Steps += s.Steps;
                    ch.Sum.RelaxSteps += s.RelaxSteps;
                    ch.Sum.Reach = Math.Max(ch.Sum.Reach, s.Reach);
                    ch.Sum.Settled &= s.Settled;
                    ch.Sum.Splits += s.Splits;
                    ch.Sum.Skipped += s.Skipped;
                    if (s.TearLimit > 0f) ch.Sum.TearLimit = s.TearLimit;
                    ch.Sum.Committed |= s.Committed;
                    ch.Sum.Cancelled |= s.Cancelled;
                }
                if (r.ErrorCode != null) { chain = null; ch.All.Session = ch.Sum; ch.All.Finish(r.ErrorCode, r.Error); }
                else ch.Now = null;   // the next one begins at the next watch (not inside this session's end)
            });
        }

        /// <summary>The chain's next garment, from the watch's frame when the character is free.</summary>
        internal void FollowChainAdvance()
        {
            var ch = chain;
            if (ch == null || ch.Now != null || Session != null || Waiting != null) return;
            ChainNext(ch);
        }

    }

    public sealed partial class ClothPart
    {
        int followRebase;

        /// <summary>An undo or a redo: every character's follow points re-based over the next two frames (the pose it restored reaches the bones; spec 9.4).</summary>
        void FollowRebase() => followRebase = 2;

        /// <summary>(tests, OW2) Stopwatch ticks the follow watch took, summed over frames.</summary>
        public static long WatchTicks;

        /// <summary>The follow watch of every character (LateApply, after the automatic re-settle).</summary>
        void FollowWatch(double now)
        {
            long t0 = Stopwatch.GetTimestamp();
            try
            {
                if (charas == null || charas.Count == 0) { followRebase = 0; return; }
                bool rebase = followRebase > 0;
                if (followRebase > 0) followRebase--;
                foreach (var c in charas.Values)
                {
                    c.FollowChainAdvance();
                    c.FollowWatch(now, rebase);
                }
            }
            finally { WatchTicks += Stopwatch.GetTimestamp() - t0; }
        }

        /// <summary>SessionOf's follow: started by the watch or not, endless, and the target it follows (the one that moved last; before its start the first grab's).</summary>
        void FollowInfo(DrapeSession s, DrapeSessionInfo info)
        {
            var w = s.GrabWork;
            if (!s.IsFollow || w == null) return;
            info.Automatic = w.Automatic;
            info.Endless = w.Endless;
            ClothPoint to = null;
            double last = double.NegativeInfinity;
            foreach (var t in w.Targets) if (to == null || t.movedAt > last) { to = t.to; last = t.movedAt; }
            if (to == null)
                foreach (var g in s.Target.GrabRows)
                    if ((w.Only == null || string.Equals(g.id, w.Only, StringComparison.Ordinal)) && !w.Skip.Contains(g.id)) { to = w.Only != null && w.To != null ? w.To : g.to; break; }
            info.Following = to != null ? TargetOf(to) : null;
        }

        /// <summary>(the lead's 09:19 (1)) The node's realization is in the model (a deleted node's lives in the graveyard: a grab to it is inert everywhere).</summary>
        internal bool InModel(string id)
        {
            var r = rt?.Find(id);
            return r != null && rt.IsInModel(r);
        }

        /// <summary>What a grab's point holds, resolved now (Kind missing when it does not resolve).</summary>
        internal DrapeGrabTarget TargetOf(ClothPoint to)
        {
            var t = new DrapeGrabTarget { To = to };
            if (to == null) { t.Kind = "missing"; return t; }
            if (to.IsWorld) t.Kind = "point";
            else if (string.IsNullOrEmpty(to.Bone)) { t.Kind = "item"; t.NodeId = to.Key; }
            else
            {
                t.NodeId = to.Key;
                t.Bone = to.Bone;
                t.Kind = to.Bone == HandL ? "handL" : to.Bone == HandR ? "handR" : "bone";
            }
            if (PointOf(to, out Vector3 at)) t.At = at;
            else t.Kind = "missing";
            return t;
        }

        /// <summary>The hand bones a grab's release offers (spec 9.2).</summary>
        public const string HandL = "cf_J_Hand_L", HandR = "cf_J_Hand_R";
        /// <summary>A release within this distance (units) of a character's hand bone holds the garment in that hand (spec 9.2).</summary>
        public const float HandReach = 0.3f;

        /// <summary>Every grab of the character's cloth block (entries in block order, grabs in entry order), built or not; null for a node without cloth.</summary>
        public List<DrapeGrabRow> Grabs(string nodeId)
        {
            var block = (rt?.Model?.Find(nodeId)?.State as CharaNodeState)?.Cloth;
            if (block == null) return null;
            var c = CharaOf(nodeId);
            var l = new List<DrapeGrabRow>();
            foreach (var e in block.Parts)
            {
                var inst = c?.Instances.Find(i => i.Key.Equals(e.Key));
                NativeArray<float3> x = default;
                try
                {
                    foreach (var g in e.AppliedGrabs())
                    {
                        var row = new DrapeGrabRow { NodeId = nodeId, Part = e.Part, Renderer = e.Renderer, Key = e.Key, Grab = g.Id, Vertex = g.Vertex, Radius = g.Radius, Target = TargetOf(g.To) };
                        if (inst?.Sim != null && row.Target.At.HasValue)
                        {
                            var rp = inst.Sim.Graph.RenderToParticle;
                            if (g.Vertex >= 0 && g.Vertex < rp.Length)
                            {
                                if (!x.IsCreated) x = Here(inst);
                                int p = rp[g.Vertex];
                                if (p >= 0 && p < x.Length) row.Reach = math.distance(x[p], (float3)row.Target.At.Value);
                            }
                        }
                        row.Force = row.Target.Kind == "missing" ? 0f : c?.ForceOf(e.Key, g.Id) ?? 0f;
                        l.Add(row);
                    }
                }
                finally { if (x.IsCreated) x.Dispose(); }
            }
            return l;
        }

        /// <summary>
        /// U's release in Grab mode: what a release on this pick holds (spec 9.2). <paramref name="picked"/> a character's renderer: the hand bone of that character
        /// within 0.3 units of <paramref name="hit"/>, else the bone with the largest weight at <paramref name="triangle"/> (a bone of the character's body or head;
        /// else the renderer's bone nearest the hit that is one); an item's renderer: the item; null, the map or a renderer of no node: a world point at
        /// <paramref name="plane"/> (the drag plane). The offset is the hit (the plane point for a point) in the bone's or node's space now.
        /// </summary>
        public DrapeGrabTarget GrabTargetOf(Renderer picked, int triangle, Vector3 hit, Vector3 plane)
        {
            string node = picked ? NodeOfRenderer(picked) : null;
            if (node == null) return TargetOf(ClothPoint.World(new Vec3(plane.x, plane.y, plane.z)));
            var r = rt.FindChara(node);
            if (r == null)
            {
                var holder = rt.HolderOf(node);
                if (!holder) return TargetOf(ClothPoint.World(new Vec3(plane.x, plane.y, plane.z)));
                return TargetOf(ClothPoint.Of(node, null, V(holder.InverseTransformPoint(hit))));
            }
            if (r.State != RealizationState.Built) return TargetOf(ClothPoint.World(new Vec3(hit.x, hit.y, hit.z)));
            Transform best = null;
            string bestName = null;
            float bd = HandReach;
            foreach (var name in new[] { HandL, HandR })
            {
                var t = AdvancedPoseResolver.Resolve(r, name);
                if (!t) continue;
                float d = Vector3.Distance(t.position, hit);
                if (d <= bd) { bd = d; best = t; bestName = name; }
            }
            if (best == null) (best, bestName) = HeaviestBone(r, picked as SkinnedMeshRenderer, triangle, hit);
            if (best == null) return TargetOf(ClothPoint.World(new Vec3(hit.x, hit.y, hit.z)));
            return TargetOf(ClothPoint.Of(node, bestName, V(best.InverseTransformPoint(hit))));
        }

        static Vec3 V(Vector3 v) => new Vec3(v.x, v.y, v.z);

        /// <summary>The scene node whose holder is the renderer's deepest holder ancestor; null for none (the map).</summary>
        string NodeOfRenderer(Renderer picked)
        {
            if (rt == null || !picked) return null;
            var holders = new Dictionary<Transform, string>();
            foreach (var x in rt.Realizations)
                if (x.Holder && rt.IsInModel(x)) holders[x.Holder] = x.NodeId;
            for (var t = picked.transform; t; t = t.parent)
                if (holders.TryGetValue(t, out var id)) return id;
            return null;
        }

        /// <summary>The bone with the largest summed weight at the triangle's corners that resolves by its name on the character (a body or head bone); else the
        /// renderer's resolving bone nearest the hit.</summary>
        static (Transform, string) HeaviestBone(CharaRealization r, SkinnedMeshRenderer smr, int triangle, Vector3 hit)
        {
            if (!smr) return (null, null);
            var bones = smr.bones;
            var mesh = smr.sharedMesh;
            if (mesh && mesh.isReadable && triangle >= 0)
            {
                var tris = mesh.triangles;
                var w = mesh.boneWeights;
                if (3 * triangle + 2 < tris.Length && w.Length == mesh.vertexCount)
                {
                    var sum = new Dictionary<int, float>();
                    for (int c = 0; c < 3; c++)
                    {
                        var bw = w[tris[3 * triangle + c]];
                        Add(sum, bw.boneIndex0, bw.weight0);
                        Add(sum, bw.boneIndex1, bw.weight1);
                        Add(sum, bw.boneIndex2, bw.weight2);
                        Add(sum, bw.boneIndex3, bw.weight3);
                    }
                    var order = new List<KeyValuePair<int, float>>(sum);
                    order.Sort((a, b) => b.Value != a.Value ? b.Value.CompareTo(a.Value) : a.Key.CompareTo(b.Key));
                    foreach (var kv in order)
                    {
                        var b = kv.Key >= 0 && kv.Key < bones.Length ? bones[kv.Key] : null;
                        if (b && AdvancedPoseResolver.Resolve(r, b.name) == b) return (b, b.name);
                    }
                }
            }
            Transform best = null;
            float bd = float.PositiveInfinity;
            foreach (var b in bones)
            {
                if (!b) continue;
                float d = (b.position - hit).sqrMagnitude;
                if (d < bd && AdvancedPoseResolver.Resolve(r, b.name) == b) { bd = d; best = b; }
            }
            return best ? (best, best.name) : (null, null);
        }

        static void Add(Dictionary<int, float> sum, int bone, float w)
        {
            if (w <= 0f || bone < 0) return;
            sum.TryGetValue(bone, out float s);
            sum[bone] = s + w;
        }

        /// <summary>
        /// The tool's release in Grab mode: the session's centre held at <paramref name="to"/> (a new grab of the entry, radius = the session's Radius, compliance
        /// from its Strength as 7.2's drag): the drag's target moved in stages to the target's point, the release passes, the grab, then the relax with it
        /// acting (unless <paramref name="relax"/> is false), then the commit: one entry «Grab» (the session's options). False when no grab press runs or the
        /// target does not resolve.
        /// </summary>
        public bool SessionReleaseGrab(string nodeId, ClothPoint to, bool relax)
        {
            var c = CharaOf(nodeId);
            var s = c?.Session;
            if (s == null || !s.IsGrabPress || s.Scripted || s.Released || s.CatchingUp || to == null) return false;
            if (!s.Started) { c.CancelSession("cancelled: released before the field was ready"); return true; }
            if (!PointOf(to, out Vector3 at) || !s.HoldGrabAt(to, at)) return false;
            s.CatchingUp = true;
            s.CatchUpRelax = relax;
            return true;
        }

        /// <summary>
        /// The panel's «Release» (and a right press on a handle): the grab leaves the entry, a relax runs (quasi-static, no gravity), one entry with
        /// <paramref name="o"/> («Release grab»). An automatic follow of the character running is committed first («Grab follows»). Refused as a done run: busy
        /// (another session, a settle), not_found (no such grab), unavailable (not built).
        /// </summary>
        public DrapeRun ReleaseGrab(string nodeId, ClothGarmentKey key, string grab, ExecuteOptions o)
        {
            var c = CharaOf(nodeId);
            if (c == null) return DrapeRun.Failed(Unavailable, "character " + nodeId + " has no cloth instance");
            var s = c.Session;
            if (s != null && s.IsFollow && s.GrabWork != null && s.GrabWork.Automatic) CommitFollow(nodeId);
            var inst = c.Instances.Find(i => i.Key.Equals(key));
            if (inst == null || inst.Sim == null) return DrapeRun.Failed(Unavailable, "no instance of " + key + " is built");
            bool has = false;
            foreach (var g in inst.GrabRows) has |= string.Equals(g.id, grab, StringComparison.Ordinal);
            if (!has) return DrapeRun.Failed(CommandCodes.NotFound, "no grab \"" + grab + "\" on " + key.Part + " " + key.Renderer);
            var b = DrapeGrabWork.Attach(new DrapeBegin { Mode = DrapeModes.Grab, Relax = true, NearField = true }, new DrapeGrabWork { Release = grab });
            return c.BeginSession(key, b, o);
        }

        /// <summary>
        /// cloth.follow (<paramref name="key"/> null: every grab of the character's still instances that can follow now - an instance hidden by its clothes
        /// state or whose grabs all have no target now (inert, spec 14.2) is left out - one instance after another, one entry) and cloth.grab.move
        /// (<paramref name="key"/> and <paramref name="grab"/>: that grab re-targeted to <paramref name="to"/> when not null, ClothEdits.MoveGrab in the same
        /// commit): the grabs' targets moved in stages (spec 6.3) to their points at the request; <paramref name="steps"/> &gt; 0 fixed steps (repeatable), else
        /// spec 6.3's count; then the release passes, P2c, the re-take and the relax; one entry with <paramref name="o"/> («Grab follows» / «Grab»). Refused as a
        /// done run as BeginSession; not_found when there is no grab to follow and cloth.follow's not_found / unavailable when no garment is left; busy with
        /// cloth.followPlays when the character plays (after the wait of R11).
        /// </summary>
        public DrapeRun Follow(string nodeId, ClothGarmentKey? key, string grab, ClothPoint to, int steps, ExecuteOptions o)
        {
            var c = CharaOf(nodeId);
            if (c == null) return DrapeRun.Failed(Unavailable, "character " + nodeId + " has no cloth instance");
            var begins = new List<(ClothGarmentKey, DrapeBegin)>();
            string leftOutCode = null, leftOutWhy = null;
            foreach (var inst in c.Instances)
            {
                if (key.HasValue && !inst.Key.Equals(key.Value)) continue;
                if (inst.IsLive || inst.Sim == null || inst.GrabCount == 0) continue;
                if (!key.HasValue)
                {
                    // cloth.follow leaves out a garment that cannot follow now (the same words BeginSession and StartGrabWork give for a single garment)
                    if (inst.Sleeping)
                    {
                        leftOutCode ??= Unavailable;
                        leftOutWhy ??= inst.Key.Renderer + " is hidden by its clothes state";
                        continue;
                    }
                    bool any = false;
                    foreach (var g in inst.GrabRows) if (PointOf(g.to, out _)) { any = true; break; }
                    if (!any)
                    {
                        leftOutCode ??= CommandCodes.NotFound;
                        leftOutWhy ??= "no grab of " + inst.Key.Renderer + " has a target to follow";
                        continue;
                    }
                }
                if (grab != null)
                {
                    bool has = false;
                    foreach (var g in inst.GrabRows) has |= string.Equals(g.id, grab, StringComparison.Ordinal);
                    if (!has) continue;
                }
                var w = new DrapeGrabWork { Only = grab, To = grab != null ? to : null, Steps = steps > 0 ? steps : -1 };
                begins.Add((inst.Key, DrapeGrabWork.Attach(new DrapeBegin { Mode = DrapeModes.Follow, Relax = true, Steps = w.Steps }, w)));
            }
            if (begins.Count == 0)
            {
                if (leftOutCode != null) return DrapeRun.Failed(leftOutCode, leftOutWhy);
                if (key.HasValue && c.Instances.Find(i => i.Key.Equals(key.Value)) is ClothInstance one && one.Sim == null)
                    return DrapeRun.Failed(Unavailable, "no instance of " + key.Value + " is built");
                return DrapeRun.Failed(CommandCodes.NotFound, grab != null ? "no grab \"" + grab + "\" on " + (key.HasValue ? key.Value.Part + " " + key.Value.Renderer : "character " + nodeId)
                                                                          : "character " + nodeId + " has no grab on a still garment to follow");
            }
            // the lead's 09:19 (5): an automatic follow running is taken over when the command follows its garment: ended without an entry and without
            // suspending, its shape back to its start, and the command runs from there (its result does not depend on whether a frame passed between the
            // target's move and the command); a command for another garment ends it too but keeps its bases, so the watch follows it again after the command;
            // a refused command (above) leaves it running
            var auto = c.Session;
            if (auto != null && auto.IsFollow && auto.GrabWork != null && auto.GrabWork.Automatic)
            {
                var ak = auto.Target.Key;
                bool own = begins.Exists(b => b.Item1.Equals(ak));
                auto.GrabWork.TakenOver = true;
                auto.GrabWork.Resume = !own;
                c.EndSession(auto, false, "cancelled: a follow command took the automatic follow over");
                rt?.ApplyNow();
            }
            return c.FollowChainBegin(begins, o);
        }

        /// <summary>An automatic follow of the character running is committed as it stands now («Grab follows», its own entry): true then; false when none runs.</summary>
        public bool CommitFollow(string nodeId)
        {
            var c = CharaOf(nodeId);
            var s = c?.Session;
            if (s == null || !s.IsFollow || s.GrabWork == null || !s.GrabWork.Automatic) return false;
            if (!s.Started) { c.CancelSession("cancelled: the follow had not begun"); return false; }
            bool committed = c.CommitAsItStands(s);
            rt?.ApplyNow();
            return committed;
        }
    }

    public sealed partial class ClothChara
    {
        /// <summary>A session committed as it stands now (no relax; a relax running ends there): true when its entry was made.</summary>
        internal bool CommitAsItStands(DrapeSession s)
        {
            if (Session != s) return false;
            if (s.Started && s.PositionsChanged) s.Target.WritePort(s.Skin);
            EndSession(s, true, null);
            return s.Result.Committed;
        }
    }
}
