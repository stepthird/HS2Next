// One restore rule for jumps of a character's bones: what a jump resets is held here, in one place, and each caller keeps when it resets.
//   ResetNow      at once, from wherever the caller is (inside a stage after the bones jumped, as the ragdoll's write at 410; in Apply, as the
//                 reset after a reparent or a revive): the dynamic-bone chains drop their history, the bust chains drop theirs, and every live
//                 cloth or chain instance of the character starts again where its anchors are now, with no velocity. Chains switched off get
//                 the frame's bone reset and their particles at the bones too only when the caller asks (the reparent and the revive, as
//                 before: a chain off while buried comes on again later in the pass); the ragdoll and the Timeline keep their own sets
//   ArmNextStep   for the character's next motion step, as two one-shot stages: "jumps.restore" at -1 puts every active chain's bones back to
//                 their start pose (and every foundation chain's bones to their rest) before the pose sources write over them, and
//                 "jumps.reset" at 740 (after the corrections, before the bust chains) drops the history as ResetNow does (switched-off chains
//                 left alone). The stages are added
//                 when armed and taken off after the frame's motion (AfterMotion), so a stage list holds them only in a frame with a jump. A
//                 stage cannot join a motion step that is running, which is why a caller inside a step uses ResetNow.
// A character without cloth gets the same bones in the same frames as before the rule moved here: the set is the one its callers ran.
// Each call counts per scene runtime (Count, LastReasons); the callers keep their own counters through the callback of ArmNextStep.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HS2Next.Motion;
using HS2Next.Motion.DynamicBones;
using UnityEngine;

namespace HS2Next.Motion
{
    /// <summary>A stage the paused settle (CharaMotion.Settle) runs with time and resets first, like the dynamic bones and the bust chains (internal marker; the cloth step).</summary>
    internal interface IPhysicsStage : IMotionStage { }
}

namespace HS2Next.Scenes.Runtime
{
    /// <summary>A motion stage that holds live foundation instances: a jump restores and resets them (internal; the cloth stages).</summary>
    internal interface IJumpTarget : IMotionStage
    {
        /// <summary>Every bone the stage writes back to its rest, before the pose sources (the restore at -1).</summary>
        void JumpRestore();
        /// <summary>Every live instance at its anchors now, no velocity, no multipliers, nothing asleep.</summary>
        void JumpReset();
        /// <summary>True when the stage holds an instance a jump acts on.</summary>
        bool HasJumpTargets { get; }
    }

    /// <summary>What a jump of a character's bones resets (the dynamic-bone chains, the bust chains and the live foundation instances), in one place.</summary>
    public static class PhysicsJumps
    {
        /// <summary>The names and phases of the two one-shot stages of <see cref="ArmNextStep"/>.</summary>
        public const string RestoreName = "jumps.restore", ResetName = "jumps.reset";
        public const MotionPhase RestorePhase = (MotionPhase)(-1), ResetPhase = (MotionPhase)740;
        /// <summary>The reasons the callers give.</summary>
        public const string Ragdoll = "ragdoll", Reparent = "reparent", Timeline = "timeline", Seek = "seek";

        const int KeepReasons = 16;
        static readonly List<JumpStage> armed = new List<JumpStage>();
        static readonly HashSet<string> faults = new HashSet<string>(StringComparer.Ordinal);

        sealed class Counter
        {
            public long Count;
            public readonly List<string> Reasons = new List<string>();
        }

        static readonly ConditionalWeakTable<SceneRuntime, Counter> counters = new ConditionalWeakTable<SceneRuntime, Counter>();
        static readonly Counter noRuntime = new Counter();

        static Counter Of(SceneRuntime rt) => rt == null ? noRuntime : counters.GetValue(rt, _ => new Counter());

        /// <summary>Calls of <see cref="ResetNow"/> and <see cref="ArmNextStep"/> (that armed something) on the characters of a runtime.</summary>
        public static long Count(SceneRuntime rt) => Of(rt).Count;
        /// <summary>The last calls on a runtime as "reason node", oldest first (at most 16).</summary>
        public static IReadOnlyList<string> LastReasons(SceneRuntime rt) => Of(rt).Reasons;
        /// <summary>The one-shot stages on some character's motion now (armed, or ran and not yet taken off).</summary>
        public static int ArmedStages() => armed.Count;

        static void Note(CharaRealization r, string reason)
        {
            var c = Of(r?.Runtime);
            c.Count++;
            c.Reasons.Add((reason ?? "?") + " " + (r?.NodeId ?? "?"));
            if (c.Reasons.Count > KeepReasons) c.Reasons.RemoveAt(0);
        }

        /// <summary>
        /// The jump's reset at once: chains, bust chains and live foundation instances of the character drop their history. With
        /// <paramref name="includeInactiveChains"/> the chains switched off get the frame's bone reset and their particles at the bones too (the
        /// reparent and revive reset; the ragdoll's does not).
        /// </summary>
        public static void ResetNow(CharaRealization r, string reason, bool includeInactiveChains)
        {
            var m = r?.Motion;
            if (!m) return;
            Note(r, reason);
            ResetSet(m, includeInactiveChains);
        }

        /// <summary>
        /// Arms the two one-shot stages for the character's next motion step (the restore at -1, the reset at 740). <paramref name="onReset"/> runs when the
        /// reset ran (a caller's counter); armed again before it ran, the same <paramref name="reason"/> keeps one callback. False when the character has
        /// nothing a jump resets (no dynamic-bone, bust or foundation stage) or no motion.
        /// </summary>
        public static bool ArmNextStep(CharaRealization r, string reason, Action onReset = null)
        {
            var m = r?.Motion;
            if (!m || !HasPhysics(m)) return false;
            Note(r, reason);
            Arm(r, m, true, reason, null);
            Arm(r, m, false, reason, onReset);
            return true;
        }

        static bool HasPhysics(CharaMotion m)
        {
            if (m.Get<DynamicBoneStage>() != null || m.Get<BustStage>() != null) return true;
            foreach (var j in m.GetAll<IJumpTarget>()) if (j.HasJumpTargets) return true;
            return false;
        }

        static void Arm(CharaRealization r, CharaMotion m, bool restore, string reason, Action onReset)
        {
            JumpStage s = null;
            for (int i = 0; i < armed.Count; i++)
                if (ReferenceEquals(armed[i].Motion, m) && armed[i].Restore == restore) { s = armed[i]; break; }
            if (s == null)
            {
                s = new JumpStage(r.Runtime, m, restore);
                try { m.Add(s); }
                catch (Exception e) { Fault("arm", e); return; }
                armed.Add(s);
            }
            s.Armed = true;
            if (onReset != null) s.SetCallback(reason, onReset);
        }

        /// <summary>After the frame's motion: the one-shot stages that ran (and those whose motion is gone) come off their motion. Never call it under a walk of a motion's stages.</summary>
        public static void AfterMotion(SceneRuntime rt)
        {
            if (armed.Count == 0) return;
            Drop(rt, true);
        }

        /// <summary>Every one-shot stage of <paramref name="rt"/> comes off (a scene cleared, a runtime disposed); null: of every runtime.</summary>
        public static void DropAll(SceneRuntime rt)
        {
            if (armed.Count == 0) return;
            Drop(rt, false);
        }

        static void Drop(SceneRuntime rt, bool ranOnly)
        {
            for (int i = armed.Count - 1; i >= 0; i--)
            {
                var s = armed[i];
                bool alive = s.Motion;
                if (alive && rt != null && !ReferenceEquals(s.Runtime, rt)) continue;
                if (ranOnly && alive && !s.Ran) continue;
                if (alive)
                {
                    try { s.Motion.Remove(s); }
                    catch (Exception e) { Fault("drop", e); }
                }
                armed.RemoveAt(i);
            }
        }

        /// <summary>The reset, in this order; the inactive chains' reset only when asked (the reparent and revive caller's set).</summary>
        internal static void ResetSet(CharaMotion m, bool includeInactiveChains)
        {
            foreach (var st in m.GetAll<DynamicBoneStage>())
            {
                st.Reset();
                // chains switched off come back on later (their OnEnable only re-reads the particles): their bones get the frame reset now as well
                if (includeInactiveChains) foreach (var c in st.Chains) if (!c.Active) c.ResetAll();
            }
            foreach (var b in m.GetAll<BustStage>()) b.Reset();
            foreach (var j in m.GetAll<IJumpTarget>()) j.JumpReset();
        }

        /// <summary>The restore before the pose sources: every active chain's bones to their start pose, every foundation chain's bones to their rest.</summary>
        internal static void RestoreSet(CharaMotion m)
        {
            foreach (var st in m.GetAll<DynamicBoneStage>())
                foreach (var c in st.Chains)
                    if (c.Active) c.RestorePose();
            foreach (var j in m.GetAll<IJumpTarget>()) j.JumpRestore();
        }

        static void Fault(string what, Exception e)
        {
            if (faults.Add(what + "|" + e.GetType().Name)) Debug.LogWarning("physics jumps: " + what + " failed: " + e);
        }

        /// <summary>One of a character's two one-shot stages: it runs in the first step after it was armed, then nothing until it comes off.</summary>
        sealed class JumpStage : IMotionStage
        {
            public readonly SceneRuntime Runtime;
            public readonly CharaMotion Motion;
            public readonly bool Restore;
            public bool Armed, Ran;
            List<KeyValuePair<string, Action>> callbacks;

            public JumpStage(SceneRuntime rt, CharaMotion motion, bool restore)
            {
                Runtime = rt;
                Motion = motion;
                Restore = restore;
            }

            public MotionPhase Phase => Restore ? RestorePhase : ResetPhase;
            public string Name => Restore ? RestoreName : ResetName;
            public bool Enabled { get; set; } = true;

            public void SetCallback(string reason, Action a)
            {
                callbacks ??= new List<KeyValuePair<string, Action>>(1);
                for (int i = 0; i < callbacks.Count; i++)
                    if (string.Equals(callbacks[i].Key, reason, StringComparison.Ordinal)) { callbacks[i] = new KeyValuePair<string, Action>(reason, a); return; }
                callbacks.Add(new KeyValuePair<string, Action>(reason, a));
            }

            public void Step(in MotionFrame frame)
            {
                if (!Armed) return;
                Armed = false;
                Ran = true;
                if (Restore)
                {
                    RestoreSet(Motion);
                    return;
                }
                ResetSet(Motion, false);
                var c = callbacks;
                callbacks = null;
                if (c == null) return;
                for (int i = 0; i < c.Count; i++)
                {
                    try { c[i].Value(); }
                    catch (Exception e) { Fault("callback", e); }
                }
            }

            public void Reset() { }
        }
    }
}
