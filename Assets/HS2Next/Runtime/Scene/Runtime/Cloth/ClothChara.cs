// One character's cloth at run time: its instances (one per worn garment renderer under the foundation) and chain instances (one per part under hair
// physics), its two stages (only while it has one of them), its body field and fitted shapes, the settle in progress and the live solve.
//   a settle   reads the pose at its start (anchors, field, colliders, floor) and keeps those inputs for its whole run, so its result depends on the start
//              state and the step count only. It runs in the part's LateApply over frames, each frame whole steps until the main thread has waited
//              cloth.settleFrameMs; instances by layer (each lower layer to its end first, then the next against it as a fixed surface), then by
//              part and renderer. Every frame writes the shape to the copy with the start's skin matrices, so the view shows it settling. Its end
//              makes the drapes (and seams broken in it) the block's, one entry «Drape» with the options it was started with; a cancel (a reset,
//              an undo, the part's change, a rebuild) puts back the drape before it and makes none.
//   live       stage 810: every live instance and chain, in substeps of the frame's time, against the fitted shapes (or the ragdoll's colliders),
//              other characters, obstacles, plugin colliders and the floor
//   chains     (7.4) inside 810: every chain instance's animated pose read first, then one kernel job an instance
//              (independent instances together), then the bone ports in the instances' order (by part key: a bone two parts share is the later
//              part's); an entry whose ref is not the worn part's is inactive (kept, reported missing, spec 15.3)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using HS2Next.ClothKernel;
using HS2Next.Motion;
using HS2Next.Motion.DynamicBones;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HS2Next.Scenes.Runtime
{
    public sealed partial class ClothChara : IDisposable
    {
        public readonly ClothPart Part;
        public readonly string NodeId;
        public CharaRealization R { get; private set; }
        public readonly List<ClothInstance> Instances = new List<ClothInstance>();
        public readonly List<ChainInstance> Chains = new List<ChainInstance>();
        /// <summary>Refusals of entries the character wears (key -> finding).</summary>
        public readonly Dictionary<ClothGarmentKey, string> Refused = new Dictionary<ClothGarmentKey, string>();
        public readonly Dictionary<ClothGarmentKey, ClothSettleResult> LastSettles = new Dictionary<ClothGarmentKey, ClothSettleResult>();
        /// <summary>DynamicBone chains this character's cloth parts switched to the foundation (not the chain instances' own).</summary>
        readonly List<DynamicBoneChain> clothChains = new List<DynamicBoneChain>();
        ClothRestoreStage restore;
        ClothStepStage step;
        CharaMotion stagedOn;
        public bool Buried, Suspended;

        // the body field
        BodyField field;
        string fieldDigest;
        BodyFieldBake bake;
        string bakeDigest;
        float bakeVoxel;
        double bakeStart;
        readonly List<ClothRun> bakeRuns = new List<ClothRun>();
        public readonly ClothFieldInfo FieldInfo = new ClothFieldInfo();
        // 7.2: a cancelled bake runs on until its jobs end and its result is dropped at the next poll; the tools read "cancelled" until the next request
        bool bakeCancelled, fieldCancelled;
        // 7.2 trial 2: the pose of the field's request as the tolerance reads it (the field's state, a tool session's field)
        PoseSample fieldSample, bakeSample;
        /// <summary>Field bakes scheduled for this character (tests: a cancel and a request in one frame give one bake).</summary>
        public int BakesScheduled { get; private set; }
        public ClothBodyFit Fit;

        // the settle in progress
        Settle settle;

        // the live solve
        ClothCollision liveCol;
        readonly List<ClothShape> liveShapes = new List<ClothShape>();
        /// <summary>Each live shape's identity (in the order of the live shapes) and the shapes of the previous live solve by identity.</summary>
        readonly List<ClothColliders.ShapeKey> liveKeys = new List<ClothColliders.ShapeKey>();
        readonly Dictionary<ClothColliders.ShapeKey, ClothShape> lastShapes = new Dictionary<ClothColliders.ShapeKey, ClothShape>();
        /// <summary>The number of leading live shapes that are the character's own body (ragdoll or fitted shapes).</summary>
        int liveBodyShapes;
        /// <summary>Each mesh obstacle's placement (by node) in the previous live solve of this character.</summary>
        readonly Dictionary<string, float4x4> lastObstacles = new Dictionary<string, float4x4>(StringComparer.Ordinal);
        /// <summary>Scratch lists of the live step (the instances in layer order, a layer's lower graphs and states), reused from frame to frame.</summary>
        readonly List<ClothInstance> liveOrder = new List<ClothInstance>();
        readonly List<ClothGraph> layerGs = new List<ClothGraph>();
        readonly List<ClothState> layerSs = new List<ClothState>();
        readonly ClothFloor liveFloor = new ClothFloor();
        bool liveFloorSet;
        public float Accum;
        public long Dropped;
        public int LastSubsteps;
        /// <summary>The shapes the last live solve read (own body, other characters, obstacles, plugins), in their stable order.</summary>
        public IReadOnlyList<ClothShape> LiveShapes => liveShapes;

        public ClothChara(ClothPart part, string nodeId)
        {
            Part = part;
            NodeId = nodeId;
        }

        // (7.4) the character root -> its cloth state, for the chain hooks outside the scene (ChainInstance.RestoreFor), beside ClothDriver's own table
        static readonly ConditionalWeakTable<GameObject, ClothChara> byRoot = new ConditionalWeakTable<GameObject, ClothChara>();

        /// <summary>The cloth state of a character root; null when it has none.</summary>
        internal static ClothChara Of(GameObject root) => root && byRoot.TryGetValue(root, out var c) ? c : null;

        void BindRoot()
        {
            var r = R?.Root;
            if (!r) return;
            byRoot.Remove(r);
            byRoot.Add(r, this);
        }

        void UnbindRoot()
        {
            var r = R?.Root;
            if (r && byRoot.TryGetValue(r, out var x) && x == this) byRoot.Remove(r);
        }

        /// <summary>
        /// (7.4, spec 10.5, 10.6) A hook between frames: every chain instance's written bones back to their start pose, held there in frames of no time
        /// until a frame with a substep; <paramref name="retake"/> (a DynBone flush) also has every instance take its chains again.
        /// </summary>
        internal void RestoreChainsNow(bool retake)
        {
            foreach (var c in Chains)
            {
                c.Restore();
                c.HeldAtRest = true;
                if (retake) c.RetakePending = true;
            }
        }

        public bool Empty => Instances.Count == 0 && Chains.Count == 0;
        public bool HasLive
        {
            get
            {
                if (Chains.Count > 0) return true;
                foreach (var i in Instances) if (i.IsLive) return true;
                return false;
            }
        }

        public bool IsSettling => settle != null;
        /// <summary>A seek moved a live instance's anchors more than jumpDistance in a frame of no time: the part arms the jump rule after the motion pass.</summary>
        public bool SeekPending;
        GameObject root;
        float3[] seekAnchors = new float3[0], seekScratch = new float3[0];
        int seekCount = -1;   // the anchors held in seekAnchors; -1: no frame of no time since the last running frame
        public BodyField Field => field;

        // ------------------------------------------------------------ following the block

        /// <summary>The instances and chain instances as the block says, on the character as built now.</summary>
        public void Sync(CharaRealization r, CharaCloth block)
        {
            if (!ReferenceEquals(R, r) || root != r.Root)
            {
                if (R != null) { ClothDriver.Unbind(this); UnbindRoot(); Drop(true); }
                LastSolveDigest = null;
                LastSolveSample = null;
                R = r;
                root = r.Root;
                Fit = null;
                poseShapes = null;
                ClothDriver.Bind(this);
                BindRoot();
            }
            Buried = r.InGraveyard;
            var worn = Part.WornOf(r);
            lastWorn = worn;   // 7.4: the garments the chains meet are taken from the parts worn at the last sync
            var wornKeys = new HashSet<ClothGarmentKey>();
            var smrByKey = new Dictionary<ClothGarmentKey, SkinnedMeshRenderer>();
            foreach (var p in worn)
                foreach (var w in p.Renderers)
                {
                    wornKeys.Add(w.Key);
                    if (!smrByKey.ContainsKey(w.Key) && Part.RendererOf(w) is SkinnedMeshRenderer s) smrByKey[w.Key] = s;
                }
            var entries = block == null ? new List<ClothPartEntry>() : block.ActiveParts(wornKeys);
            var byKey = new Dictionary<ClothGarmentKey, ClothPartEntry>();
            foreach (var e in entries) if (!byKey.ContainsKey(e.Key)) byKey[e.Key] = e;
            bool cancel = false;
            // instances whose entry went or whose renderer changed
            for (int i = Instances.Count - 1; i >= 0; i--)
            {
                var inst = Instances[i];
                if (byKey.TryGetValue(inst.Key, out var e) && smrByKey.TryGetValue(inst.Key, out var s) && s == inst.Smr && inst.Smr) continue;
                if (SessionSolves(inst)) CancelSession("cancelled: the garment changed");
                cancel |= inst.Settling;
                Instances.RemoveAt(i);
                inst.Dispose();
            }
            if (cancel) CancelSettle(null);
            foreach (var k in new List<ClothGarmentKey>(Refused.Keys)) if (!byKey.ContainsKey(k)) Refused.Remove(k);
            foreach (var e in entries)
            {
                var inst = Instances.Find(x => x.Key.Equals(e.Key));
                if (inst != null)
                {
                    // 7.3: a take-off's stage D runs: its instances are left as they are (they are rebuilt after it, contract T2 and T4)
                    if (Session != null && Session.InStageD && SessionSolves(inst)) continue;
                    // an edit of an instance a settle runs (a reset, an undo, a value) cancels the settle first; a session likewise
                    if (inst.Settling && settle != null && !settle.Ending && inst.Changes(e)) CancelSettle(null);
                    if (SessionSolves(inst) && inst.Changes(e)) CancelSession("cancelled: the garment's entry changed");
                    bool before = inst.HasDrape;
                    var drapeBefore = inst.Drape;
                    inst.Apply(e);
                    if (!ReferenceEquals(drapeBefore, inst.Drape) || before != inst.HasDrape) CoverageDirty = true;
                    continue;
                }
                if (!smrByKey.TryGetValue(e.Key, out var smr)) continue;
                var made = ClothInstance.Make(this, smr, e, out string why);
                if (made == null) { Refused[e.Key] = why; continue; }
                Refused.Remove(e.Key);
                Instances.Add(made);
                CoverageDirty = true;
            }
            Instances.Sort((a, b) => Order(a.Key, b.Key));
            SyncChains(r, block, worn);
            SyncClothChains(r);
            SyncStages();
            // the drapes as built are the last solve (a load or a build asks for no re-settle)
            if (LastSolveDigest == null && Instances.Count > 0)
            {
                var sv = Part.SceneValues;
                LastSolveDigest = PoseDigest(sv.Voxel, sv.SkinOffset);
                LastSolveSample = SamplePose(sv.Voxel, sv.SkinOffset);
            }
            SyncMasks(block);
        }

        static int Order(ClothGarmentKey a, ClothGarmentKey b)
        {
            int c = string.CompareOrdinal(ClothPartKeys.Canonical(a.Part) ?? a.Part, ClothPartKeys.Canonical(b.Part) ?? b.Part);
            if (c != 0) return c;
            c = string.CompareOrdinal(a.Renderer, b.Renderer);
            return c != 0 ? c : a.Vertices.CompareTo(b.Vertices);
        }

        /// <summary>(7.4) The chain entries whose ref is not the worn part's (or whose part is not worn): kept and inactive (hair.status missing).</summary>
        public readonly List<ClothChainEntry> MissingChains = new List<ClothChainEntry>();

        void SyncChains(CharaRealization r, CharaCloth block, List<ClothWornPart> worn)
        {
            var db = r.Motion ? r.Motion.Get<DynamicBoneStage>() : null;
            var refs = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var p in worn) if (p.Part != null && !refs.ContainsKey(p.Part)) refs[p.Part] = p.Ref ?? "";
            var want = new Dictionary<string, ClothChainEntry>(StringComparer.Ordinal);
            MissingChains.Clear();
            if (block != null)
            {
                foreach (var c in block.ActiveChains(refs)) { string k = ClothPartKeys.Canonical(c.Part) ?? c.Part; if (!want.ContainsKey(k)) want[k] = c; }
                MissingChains.AddRange(block.InactiveChains(refs));
            }
            for (int i = Chains.Count - 1; i >= 0; i--)
            {
                var ch = Chains[i];
                if (want.TryGetValue(ch.Part, out var e) && db != null && ch.Chains.TrueForAll(c => db.Chains.Contains(c)) && ch.Chains.Count > 0 &&
                    SameChains(ch, Part.ChainsOf(r, db, ch.Part)))
                {
                    if (ch.RetakePending) ch.Retake(e);   // 7.4: a DynBone flush captured the chains anew (spec 10.6)
                    else ch.ApplyEntry(e);
                    want.Remove(ch.Part);
                    continue;
                }
                Chains.RemoveAt(i);
                ch.Dispose();
                if (db != null) foreach (var c in db.Chains) c.SetActive(db.WantActive(c));
            }
            if (db == null) return;
            foreach (var kv in want)
            {
                var chains = Part.ChainsOf(r, db, kv.Key);
                if (chains.Count == 0) continue;
                var ci = new ChainInstance(this, kv.Key);
                ci.Build(chains, kv.Value);
                foreach (var c in chains) c.SetActive(db.WantActive(c));
                Chains.Add(ci);
            }
            Chains.Sort((a, b) => string.CompareOrdinal(a.Part, b.Part));
            NoteSharedBones();
            if (Chains.Count == 0) { DropSkinnedBody(); surfaces?.Dispose(); surfaces = null; }   // IE3: nothing of the chains without an instance
        }

        static bool SameChains(ChainInstance ch, List<DynamicBoneChain> now)
        {
            int k = 0;
            foreach (var c in now) if (c != null && c.ParticleCount > 0 && c.Root) { if (k >= ch.Chains.Count || ch.Chains[k] != c) return false; k++; }
            return k == ch.Chains.Count;
        }

        /// <summary>(7.4, spec 6.7) A bone two instances write: both name it (hair.sharedBones); the later instance in part order wins.</summary>
        void NoteSharedBones()
        {
            foreach (var ch in Chains) ch.Findings.Remove(ChainFindings.SharedBones);
            if (Chains.Count < 2) return;
            var owner = new Dictionary<Transform, ChainInstance>();
            foreach (var ch in Chains)
                for (int k = 0; k < ch.BoneCount; k++)
                {
                    var t = ch.Bone(k);
                    if (!t || ch.IsRoot(k)) continue;
                    if (owner.TryGetValue(t, out var o) && o != ch)
                    {
                        if (!o.Findings.Contains(ChainFindings.SharedBones)) o.Findings.Add(ChainFindings.SharedBones);
                        if (!ch.Findings.Contains(ChainFindings.SharedBones)) ch.Findings.Add(ChainFindings.SharedBones);
                    }
                    owner[t] = ch;
                }
        }

        /// <summary>The DynamicBone chains of every part that has a cloth instance go to the foundation; those of parts that have none come back.</summary>
        void SyncClothChains(CharaRealization r)
        {
            var db = r.Motion ? r.Motion.Get<DynamicBoneStage>() : null;
            var now = new List<DynamicBoneChain>();
            if (db != null)
            {
                var parts = new HashSet<string>(StringComparer.Ordinal);
                foreach (var i in Instances) parts.Add(ClothPartKeys.Canonical(i.Key.Part) ?? i.Key.Part);
                foreach (var p in parts) now.AddRange(Part.ChainsOf(r, db, p));
            }
            foreach (var c in clothChains)
            {
                if (now.Contains(c) || c == null) continue;
                bool held = false;
                foreach (var ch in Chains) held |= ch.Chains.Contains(c);
                if (held) continue;
                c.Foundation = false;
                if (db != null && db.Chains.Contains(c)) c.SetActive(db.WantActive(c));
            }
            clothChains.Clear();
            foreach (var c in now)
            {
                clothChains.Add(c);
                if (c.Foundation) continue;
                c.Foundation = true;
                c.SetActive(db.WantActive(c));
            }
        }

        /// <summary>The renderers weighted to the bones of the chains this character's cloth parts switched off, other than the parts' own (the shared-bone report).</summary>
        public List<string> SharedChainRenderers()
        {
            var l = new List<string>();
            if (R?.Context == null || clothChains.Count == 0) return l;
            var bones = new HashSet<Transform>();
            foreach (var c in clothChains)
                for (int i = 0; i < c.ParticleCount; i++) { var t = c.ParticleTransform(i); if (t) bones.Add(t); }
            var own = new HashSet<SkinnedMeshRenderer>();
            foreach (var i in Instances) if (i.Smr) own.Add(i.Smr);
            foreach (var smr in R.Root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (own.Contains(smr)) continue;
                foreach (var b in smr.bones)
                    if (b && bones.Contains(b)) { l.Add(smr.name); break; }
            }
            l.Sort(StringComparer.Ordinal);
            return l;
        }

        void SyncStages()
        {
            var m = R != null && R.State == RealizationState.Built ? R.Motion : null;
            bool want = !Empty && m;
            if (stagedOn && (!want || stagedOn != m)) RemoveStages();
            if (!want || stagedOn) return;
            restore = new ClothRestoreStage(this);
            step = new ClothStepStage(this);
            m.Add(restore);
            m.Add(step);
            stagedOn = m;
            JumpReset();
        }

        void RemoveStages()
        {
            if (stagedOn)
            {
                stagedOn.Remove(restore);
                stagedOn.Remove(step);
            }
            stagedOn = null;
            restore = null;
            step = null;
        }

        /// <summary>The stages of the character now (tests).</summary>
        public bool Staged => stagedOn;

        // ------------------------------------------------------------ the field

        /// <summary>The pose digest of the body and head as they stand now, at a voxel and skin offset.</summary>
        public string PoseDigest(float voxel, float skinOffset)
        {
            var ctx = R?.Context;
            if (ctx?.BodyRenderer == null) return null;
            using (var sha = SHA256.Create())
            {
                var buf = new List<byte>(16384);
                void F(float f) { buf.AddRange(BitConverter.GetBytes(f)); }
                foreach (var smr in BodyRenderers())
                {
                    foreach (var b in smr.bones)
                    {
                        if (!b) { F(float.NaN); continue; }
                        var m = b.localToWorldMatrix;
                        for (int k = 0; k < 16; k++) F(m[k]);
                    }
                    var mesh = smr.sharedMesh;
                    int n = mesh ? mesh.blendShapeCount : 0;
                    var blink = BlinkShapes(smr);
                    for (int s = 0; s < n; s++) if (!blink.Contains(s)) F(smr.GetBlendShapeWeight(s));
                }
                F(voxel);
                F(skinOffset);
                var h = sha.ComputeHash(buf.ToArray());
                return BitConverter.ToString(h).Replace("-", "");
            }
        }

        static readonly HashSet<int> NoShapes = new HashSet<int>();

        /// <summary>
        /// The blend shapes of <paramref name="smr"/> the face's blink drives: every shape of the eye control's patterns (closed and open) on that renderer,
        /// and of the eyebrow control's when it follows the blink, from the face rig of the character's expression stage. The field's input takes them at
        /// weight 0 and the pose digest leaves them out, so a blink is no pose change (the drawn head is never changed).
        /// </summary>
        public HashSet<int> BlinkShapes(SkinnedMeshRenderer smr)
        {
            var st = R != null && R.Motion ? R.Motion.Get<HS2Next.Motion.Face.ExpressionStage>() : null;
            var rig = st?.Rig;
            if (rig == null || !smr) return NoShapes;
            HashSet<int> set = null;
            void Add(HS2Next.Motion.Face.FbsControlData c)
            {
                if (c?.Targets == null) return;
                foreach (var t in c.Targets)
                {
                    if (t == null || t.Renderer != smr) continue;
                    foreach (var i in t.Close) if (i >= 0) (set ??= new HashSet<int>()).Add(i);
                    foreach (var i in t.Open) if (i >= 0) (set ??= new HashSet<int>()).Add(i);
                }
            }
            Add(rig.Eyes);
            if (rig.Eyebrow != null && rig.Eyebrow.SyncBlink) Add(rig.Eyebrow);
            return set ?? NoShapes;
        }

        List<SkinnedMeshRenderer> BodyRenderers()
        {
            var l = new List<SkinnedMeshRenderer>();
            var ctx = R?.Context;
            if (ctx?.BodyRenderer) l.Add(ctx.BodyRenderer);
            if (ctx?.Head)
                foreach (var s in ctx.Head.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.name == "o_head") { l.Add(s); break; }
            return l;
        }

        /// <summary>Starts a bake of the body field at <paramref name="voxel"/> unless the cached field has the pose's digest. The run ends when it is ready.</summary>
        public ClothRun RequestField(float voxel, float skinOffset)
        {
            string digest = PoseDigest(voxel, skinOffset);
            if (digest == null) return ClothRun.Failed(ClothPart.Unavailable, "this character has no body renderer to bake a field from");
            var run = new ClothRun();
            fieldCancelled = false;
            if (field != null && fieldDigest == digest)
            {
                run.Cached = true;
                run.Field = Snapshot();
                run.Finish();
                return run;
            }
            if (bake != null && bakeDigest == digest)
            {
                // a cancelled bake of this pose still running: taken back (a cancel and a request in one frame give one bake)
                bakeCancelled = false;
                bakeRuns.Add(run);
                return run;
            }
            var owned = new List<IDisposable>();
            try
            {
                var parts = BodyParts(owned);
                if (parts == null) return ClothRun.Failed(ClothPart.Unavailable, ClothFindings.MeshUnreadable + ": the body or head mesh cannot be read");
                // a newer request supersedes an older one: the older's jobs complete and are dropped
                DropBake();
                bakeStart = Stopwatch.GetTimestamp();
                bake = BodyField.Schedule(parts, voxel);
                Unity.Jobs.JobHandle.ScheduleBatchedJobs();   // the workers start now, not at the next sync point
                BakesScheduled++;
                bakeCancelled = false;
                bakeDigest = digest;
                bakeSample = SamplePose(voxel, skinOffset);
                bakeVoxel = voxel;
                FieldInfo.State = "baking";
                FieldInfo.Voxel = voxel;
            }
            finally { foreach (var d in owned) d.Dispose(); }
            bakeRuns.Add(run);
            return run;
        }

        void DropBake()
        {
            if (bake == null) return;
            BodyField f = null;
            try { f = bake.Complete(); } catch (Exception e) { Debug.LogWarning("cloth: a superseded field bake failed: " + e.Message); }
            // the settle (or session) waiting for this pose keeps its field (the pose of its request), owning it; a cancelled bake's result is dropped
            var w = WaitingInputs();
            if (f != null && !bakeCancelled && w != null && bakeDigest == w.Digest) w.TakeField(f, true);
            else f?.Dispose();
            bake = null;
            bakeDigest = null;
            bakeSample = null;
            bakeCancelled = false;
        }

        /// <summary>A bake in progress completes when its jobs are done (polled once a frame); true when the field is ready.</summary>
        public bool PollField(bool wait = false)
        {
            if (bake == null) return field != null;
            if (!wait && !bake.IsCompleted) return false;
            BodyField f = null;
            try { f = bake.Complete(); }
            catch (Exception e) { Debug.LogWarning("cloth: field bake failed: " + e); }
            bake = null;
            if (bakeCancelled)
            {
                // a cancelled bake: its result is dropped, the field held before (if any) stays
                f?.Dispose();
                bakeCancelled = false;
                bakeDigest = null;
                bakeSample = null;
                FieldInfo.State = field != null ? "ready" : "none";
                if (field == null) { FieldInfo.Nodes = 0; FieldInfo.Bytes = 0; }
                return field != null;
            }
            // the field a settle holds goes on with the settle (it disposes it at its end)
            if (field != null)
            {
                var holder = HolderOf(field);
                if (holder != null) holder.OwnsField = true;
                else field.Dispose();
            }
            field = f;
            fieldDigest = f != null ? bakeDigest : null;
            fieldSample = f != null ? bakeSample : null;
            bakeDigest = null;
            bakeSample = null;
            var w = WaitingInputs();
            if (f != null && w != null && fieldDigest == w.Digest) w.TakeField(f, false);
            FieldInfo.State = f != null ? "ready" : "none";
            FieldInfo.Voxel = f != null ? bakeVoxel : 0f;
            FieldInfo.Ms = (Stopwatch.GetTimestamp() - bakeStart) * 1000.0 / Stopwatch.Frequency;
            FieldInfo.Nodes = f?.Nodes ?? 0;
            FieldInfo.Bytes = f?.Bytes ?? 0;
            var runs = new List<ClothRun>(bakeRuns);
            bakeRuns.Clear();
            foreach (var r in runs)
            {
                r.Field = Snapshot();
                if (f == null) r.Finish(CommandCodes.Internal, "the field bake failed");
                else r.Finish();
            }
            return f != null;
        }

        public bool Baking => bake != null;
        public bool FieldMatches(string digest) => field != null && fieldDigest == digest;
        /// <summary>No bake runs or its jobs are done (Complete still to be called at the next poll) - tests (EK9).</summary>
        public bool BakeJobsDone => bake == null || bake.IsCompleted;

        ClothFieldInfo Snapshot() => new ClothFieldInfo { State = FieldInfo.State, Voxel = FieldInfo.Voxel, Ms = FieldInfo.Ms, Nodes = FieldInfo.Nodes, Bytes = FieldInfo.Bytes };

        /// <summary>The body and head as field parts (CPU skinning with the bones now and the blend shapes' weights); null when a mesh cannot be read.</summary>
        List<BodyFieldPart> BodyParts(List<IDisposable> owned)
        {
            var parts = new List<BodyFieldPart>();
            foreach (var r in BodyRenderers())
            {
                var m = r.sharedMesh;
                if (!m || !m.isReadable) return null;
                var v = m.vertices;
                var bw = m.boneWeights;
                var p = new BodyFieldPart
                {
                    Vertices = new NativeArray<float3>(v.Length, Allocator.Persistent),
                    Indices = new NativeArray<int>(m.triangles, Allocator.Persistent),
                    BoneIndex = new NativeArray<int4>(v.Length, Allocator.Persistent),
                    BoneWeight = new NativeArray<float4>(v.Length, Allocator.Persistent),
                    SkinMatrices = new NativeArray<float4x4>(m.bindposes.Length, Allocator.Persistent),
                };
                for (int i = 0; i < v.Length; i++)
                {
                    p.Vertices[i] = v[i];
                    if (bw.Length != v.Length) continue;
                    var w = bw[i];
                    p.BoneIndex[i] = new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3);
                    p.BoneWeight[i] = new float4(w.weight0, w.weight1, w.weight2, w.weight3);
                }
                var bones = r.bones;
                var bp = m.bindposes;
                for (int k = 0; k < bp.Length; k++) p.SkinMatrices[k] = k < bones.Length && bones[k] ? (float4x4)(bones[k].localToWorldMatrix * bp[k]) : float4x4.zero;
                var deltas = new List<float3>();
                var weights = new List<float>();
                var dv = new Vector3[v.Length];
                var blink = BlinkShapes(r);
                for (int s = 0; s < m.blendShapeCount; s++)
                {
                    // the shapes the blink drives are taken at weight 0 (a blink is no pose change; the drawn head is untouched)
                    if (blink.Contains(s)) continue;
                    float w = r.GetBlendShapeWeight(s);
                    if (w == 0f) continue;
                    int frames = m.GetBlendShapeFrameCount(s);
                    int k1 = 0;
                    while (k1 < frames - 1 && m.GetBlendShapeFrameWeight(s, k1) < w) k1++;
                    float w1 = m.GetBlendShapeFrameWeight(s, k1);
                    if (k1 == 0 || w >= w1)
                    {
                        m.GetBlendShapeFrameVertices(s, k1, dv, null, null);
                        foreach (var x in dv) deltas.Add(x);
                        weights.Add(w1 != 0f ? w / w1 : 0f);
                    }
                    else
                    {
                        float w0 = m.GetBlendShapeFrameWeight(s, k1 - 1);
                        float t = (w - w0) / (w1 - w0);
                        m.GetBlendShapeFrameVertices(s, k1 - 1, dv, null, null);
                        foreach (var x in dv) deltas.Add(x);
                        weights.Add(1f - t);
                        m.GetBlendShapeFrameVertices(s, k1, dv, null, null);
                        foreach (var x in dv) deltas.Add(x);
                        weights.Add(t);
                    }
                }
                p.BlendDeltas = new NativeArray<float3>(deltas.ToArray(), Allocator.Persistent);
                p.BlendWeights = new NativeArray<float>(weights.ToArray(), Allocator.Persistent);
                owned.Add(p.Vertices); owned.Add(p.Indices); owned.Add(p.BoneIndex); owned.Add(p.BoneWeight); owned.Add(p.SkinMatrices); owned.Add(p.BlendDeltas); owned.Add(p.BlendWeights);
                parts.Add(p);
            }
            return parts.Count > 0 ? parts : null;
        }

        /// <summary>The fitted shapes, made when first needed and after a body-shape flush.</summary>
        public ClothBodyFit FitNow()
        {
            if (Fit == null && R?.Context != null) Fit = ClothBodyFit.Make(R);
            return Fit;
        }

        // ------------------------------------------------------------ the settle

        internal sealed class Settle
        {
            public ClothRun Run;
            /// <summary>A re-settle (7.2): the edit solve's values with the carried drape's max distance; its end refreshes the coverage and the last re-settle.</summary>
            public bool Resettle;
            /// <summary>The worn garments that are not cloth as fixed lower layers (7.2, avoidOthers): their meshes skinned at the request.</summary>
            public readonly List<(ClothGraph graph, ClothState state, int layer)> Others = new List<(ClothGraph, ClothState, int)>();
            public ExecuteOptions O;
            public int? Steps;
            public readonly List<ClothInstance> Queue = new List<ClothInstance>();
            public int Index;
            public ClothInstance Current;
            public ClothSettle Run1;
            public ClothCollision Col;
            /// <summary>The current instance's skin matrices (one of <see cref="Skins"/>).</summary>
            public NativeArray<float4x4> Skin;
            public string Digest;
            /// <summary>The request's pose as the tolerance reads it (7.2 trial 2: the drapes' last solve for resettleAuto).</summary>
            public PoseSample Sample;
            // the inputs of the request's frame (ZQ17): the field of the request's pose, the still garments' skin matrices, the grabs' targets,
            // the lower layers' positions, the colliders and the floor patch
            public BodyField Field;
            public bool OwnsField;
            public readonly Dictionary<ClothInstance, NativeArray<float4x4>> Skins = new Dictionary<ClothInstance, NativeArray<float4x4>>();
            public readonly Dictionary<ClothInstance, Vector3?[]> Grabs = new Dictionary<ClothInstance, Vector3?[]>();
            public readonly List<ClothInstance> LayerSet = new List<ClothInstance>();
            public readonly Dictionary<ClothInstance, NativeArray<float3>> LayerX = new Dictionary<ClothInstance, NativeArray<float3>>();
            public readonly List<ClothShape> Shapes = new List<ClothShape>();
            public readonly List<(BodyField field, float4x4 at)> Obstacles = new List<(BodyField, float4x4)>();
            public ClothFloor Floor;
            public bool Started, Ending;
            /// <summary>Frames (AdvanceSettle calls) the settle waited for its field after the request.</summary>
            public int Waited;
            public readonly Dictionary<ClothGarmentKey, ClothSettleResult> Results = new Dictionary<ClothGarmentKey, ClothSettleResult>();
            public readonly List<ClothSettleResult> Order = new List<ClothSettleResult>();
            public long T0;

            public void TakeField(BodyField f, bool owns)
            {
                Field = f;
                OwnsField = owns;
            }

            public void Dispose()
            {
                Col?.Dispose();
                Col = null;
                Skin = default;
                foreach (var o in Others) { o.state.Dispose(); o.graph.Dispose(); }
                Others.Clear();
                foreach (var a in Skins.Values) if (a.IsCreated) a.Dispose();
                Skins.Clear();
                foreach (var a in LayerX.Values) if (a.IsCreated) a.Dispose();
                LayerX.Clear();
                if (OwnsField) Field?.Dispose();
                Field = null;
                OwnsField = false;
            }
        }

        /// <summary>The running settle has its field and began its steps (tests: EK9).</summary>
        public bool SettleBegun => settle != null && settle.Started;

        /// <summary>Frames the last settle that began waited for its field after its request (-1: none began yet).</summary>
        public int LastFieldWait { get; private set; } = -1;

        /// <summary>Starts a settle of these still instances; busy while one runs.</summary>
        public ClothRun StartSettle(IReadOnlyList<ClothGarmentKey> keys, int? steps, ExecuteOptions o, bool resettle = false)
        {
            if (settle != null) return ClothRun.Failed(CommandCodes.Busy, DrapeFindings.BusyTool + ": a " + (settle.Resettle ? "re-settle" : "settle") + " of " + NodeId + " is running");
            if (Session != null) return ClothRun.Failed(CommandCodes.Busy, DrapeFindings.BusyTool + ": a drape session of " + NodeId + " is running");
            var s = new Settle { Run = new ClothRun(), O = o, Steps = steps, T0 = Stopwatch.GetTimestamp(), Resettle = resettle };
            foreach (var k in keys)
            {
                var inst = Instances.Find(x => x.Key.Equals(k));
                if (inst == null) return ClothRun.Failed(ClothPart.Unavailable, "no instance of " + k + " is built");
                if (inst.IsLive) return ClothRun.Failed(CommandCodes.BadArgs, "a live instance is not settled; set mode still first");
                if (!s.Queue.Contains(inst)) s.Queue.Add(inst);
            }
            if (s.Queue.Count == 0) return ClothRun.Failed(CommandCodes.NotFound, "no still instance to settle");
            s.Queue.Sort((a, b) => a.Layer != b.Layer ? a.Layer.CompareTo(b.Layer) : Order(a.Key, b.Key));
            foreach (var i in s.Queue) i.Settling = true;
            var sv = Part.SceneValues;
            s.Digest = PoseDigest(sv.Voxel, sv.SkinOffset);
            s.Sample = SamplePose(sv.Voxel, sv.SkinOffset);
            settle = s;
            if (s.Digest == null) { FinishSettle(ClothPart.Unavailable, "this character has no body renderer to bake a field from"); return s.Run; }
            Snapshot(s);
            if (FieldMatches(s.Digest))
            {
                s.TakeField(field, false);
                // the run carries the field it took (cloth.resettle's reply: field {ms, cached}; the lead's ruling after DrapeCheck.player 20261110-1739)
                s.Run.Cached = true;
                s.Run.Field = Snapshot();
            }
            else
            {
                // the field of the request's pose (a bake of the same pose already running is joined)
                var fr = RequestField(sv.Voxel, sv.SkinOffset);
                if (fr.Done && fr.ErrorCode != null) { FinishSettle(fr.ErrorCode, fr.Error); return s.Run; }
                var run = s.Run;
                fr.WhenDone(x => { run.Field = x.Field; run.Cached = x.Cached; });
            }
            return s.Run;
        }

        /// <summary>
        /// The settle's inputs at the frame of its request (ZQ17; spec 7.1's "the pose at its start" is the request's frame): every still garment's
        /// skin matrices and its drape skinned with them, the grabs' targets, the lower layers' positions, the other characters' shapes, the
        /// obstacles, the plugin colliders and the floor patch. The settle runs from them whenever its field arrives; the pose moving afterwards
        /// does not enter it.
        /// </summary>
        void Snapshot(Settle s)
        {
            foreach (var i in Instances)
            {
                if (i.IsLive || i.Sim == null) continue;
                var sk = new NativeArray<float4x4>(i.Skin.Length, Allocator.Persistent);
                i.ReadSkin(sk);
                s.Skins[i] = sk;
                i.StillHere(sk);
            }
            foreach (var i in s.Queue) s.Grabs[i] = i.GrabPointsNow();
            foreach (var o in Instances)
            {
                if (o.Sim == null || o.Sleeping) continue;
                s.LayerSet.Add(o);
                if (!s.Queue.Contains(o)) s.LayerX[o] = new NativeArray<float3>(o.Sim.State.X, Allocator.Persistent);
            }
            if (s.Queue.Exists(i => i.Values.AvoidOthers)) TakeOthers(s);
            var bounds = BoundsOf(s.Queue);
            Part.OtherShapes(this, bounds, s.Shapes);
            Part.ObstacleInputs(s.Obstacles, s.Shapes);
            Part.ExtraShapes(s.Shapes);
            s.Floor = new ClothFloor();
            s.Floor.Build(Part.Runtime, R, bounds, Part.SceneValues.Floor);
        }

        /// <summary>The settle's work of one frame (the part's LateApply): wait for the field, then whole steps until the budget is spent.</summary>
        public void AdvanceSettle(double budgetMs)
        {
            var s = settle;
            if (s == null) return;
            if (Buried || Suspended) return;
            if (!s.Started)
            {
                s.Waited++;
                if (s.Field == null)
                {
                    PollField();   // hands the field of the request's pose to the settle when it is ready
                    if (s.Field == null)
                    {
                        if (Baking) return;
                        FinishSettle(CommandCodes.Internal, "the field bake failed");
                        return;
                    }
                }
                BeginSettle(s);
            }
            var sw = Stopwatch.StartNew();
            while (settle == s)
            {
                if (s.Current == null)
                {
                    if (s.Index >= s.Queue.Count) { EndSettle(s); return; }
                    StartOne(s, s.Queue[s.Index]);
                }
                double left = budgetMs - sw.Elapsed.TotalMilliseconds;
                if (budgetMs > 0 && left <= 0) return;
                bool ended = s.Run1.Advance(budgetMs > 0 ? left : 0);
                s.Current.WritePort(s.Skin);
                if (settle != s) return;   // a mesh swap cancelled the settle (ClothInstance.Readopt)
                if (!ended) return;
                var r = new ClothSettleResult { Key = s.Current.Key, Steps = s.Run1.Steps, Settled = s.Run1.Settled, Ms = s.Run1.Ms, MaxMove = s.Run1.MaxMoveLast10 };
                s.Results[s.Current.Key] = r;
                s.Order.Add(r);
                s.Current = null;
                s.Run1 = null;
                s.Index++;
            }
        }

        /// <summary>The collider set of the whole settle from its request's snapshot: the field, the obstacles' fields, the shapes, the floor patch.</summary>
        void BeginSettle(Settle s)
        {
            s.Started = true;
            LastFieldWait = s.Waited;
            s.Col = new ClothCollision();
            s.Col.AddField(s.Field, float4x4.identity);
            foreach (var (f, m) in s.Obstacles) s.Col.AddField(f, m, null, body: false);
            foreach (var sh in s.Shapes) s.Col.AddShape(sh);
            s.Floor.Apply(s.Col);
        }

        void StartOne(Settle s, ClothInstance inst)
        {
            s.Current = inst;
            var prm = inst.Params(Part.SceneValues, true);
            if (s.Resettle)
            {
                // a re-settle (spec 7.4a): the drape's own rests (below), gravity 0, quasi-static, the max distance from the drape carried here, 7.1's friction
                prm = ClothEditSolve.Params(prm, inst.Values.Compression, false);
                prm.UseEdgeTarget = false;
                prm.UseBendTarget = false;
                prm.UseAttachTarget = false;
                prm.QuasiStatic = true;
                prm.OverrideFriction = false;
            }
            SetSettleLayers(s, inst, prm);
            if (!s.Skins.TryGetValue(inst, out var sk))
            {
                sk = new NativeArray<float4x4>(inst.Skin.Length, Allocator.Persistent);
                inst.ReadSkin(sk);
                s.Skins[inst] = sk;
            }
            s.Skin = sk;
            inst.Anchors(s.Col, prm, sk);
            inst.Sim.State.ResetToAnchors();
            // frozen particles (7.2) are held where the start puts them: the drape carried to the request's pose
            inst.Sim.State.HoldFrozenHere();
            if (inst.HasDrape)
            {
                // EN12 (7.1, fixed in 7.2): a drape's settle or re-settle takes its stretch, bending and island-attach rests from its start shape, the
                // drape skinned with the request frame's matrices (no shrink), not from the pose the instance was last built at; a garment without a
                // drape keeps the source rests (7.1)
                ClothEditSolve.Retake(inst.Sim.Graph, inst.Sim.State, inst.Sim.State.X);
                prm.UseEdgeTarget = true;
                prm.UseBendTarget = true;
                prm.UseAttachTarget = true;
            }
            s.Grabs.TryGetValue(inst, out var points);
            inst.RegrabHere(points);
            int cap = s.Steps ?? inst.Values.SettleSteps;
            s.Run1 = new ClothSettle(inst.Sim, s.Col, prm, cap);
        }

        /// <summary>
        /// The lower layers of a settle: those of the request (a garment settled earlier in the same settle as it ended; the others as they stood at
        /// the request).
        /// </summary>
        void SetSettleLayers(Settle s, ClothInstance inst, in ClothParams prm)
        {
            var gs = new List<ClothGraph>();
            var ss = new List<ClothState>();
            var temp = new List<ClothState>();
            try
            {
                foreach (var o in s.LayerSet)
                {
                    if (o == inst || o.Sim == null || o.Layer >= inst.Layer) continue;
                    if (s.LayerX.TryGetValue(o, out var x))
                    {
                        if (x.Length != o.Sim.Graph.ParticleCount) continue;
                        var st = new ClothState(o.Sim.Graph);
                        NativeArray<float3>.Copy(x, st.X);
                        temp.Add(st);
                        gs.Add(o.Sim.Graph);
                        ss.Add(st);
                    }
                    else
                    {
                        gs.Add(o.Sim.Graph);
                        ss.Add(o.Sim.State);
                    }
                }
                // the worn garments that are not cloth, as fixed lower layers (7.2, avoidOthers; off by default)
                if (inst.Values.AvoidOthers)
                {
                    foreach (var o in s.Others)
                        if (o.layer < inst.Layer) { gs.Add(o.graph); ss.Add(o.state); }
                }
                s.Col.ClearLayers();
                // the settle's outward comes from its body field (Fields[0]); its shapes are other characters, obstacles and plugin colliders
                if (gs.Count > 0) s.Col.SetLayers(gs.ToArray(), ss.ToArray(), prm.LayerGap, prm.LayerDepth, 0);
            }
            finally { foreach (var t in temp) t.Dispose(); }
        }

        /// <summary>The lower layers of the same character as a fixed surface for <paramref name="inst"/> (none: cleared).</summary>
        void SetLayers(ClothCollision c, ClothInstance inst, in ClothParams prm)
        {
            var gs = layerGs;
            var ss = layerSs;
            gs.Clear();
            ss.Clear();
            foreach (var o in Instances)
            {
                if (o == inst || o.Sim == null || o.Layer >= inst.Layer || o.Sleeping) continue;
                gs.Add(o.Sim.Graph);
                ss.Add(o.Sim.State);
            }
            c.ClearLayers();
            if (gs.Count > 0) c.SetLayers(gs.ToArray(), ss.ToArray(), prm.LayerGap, prm.LayerDepth, liveBodyShapes);
        }

        static Bounds BoundsOf(List<ClothInstance> l)
        {
            bool any = false;
            var b = new Bounds();
            foreach (var i in l)
            {
                if (i.Sim == null) continue;
                var x = i.Sim.State.Anchor;
                for (int k = 0; k < x.Length; k++)
                {
                    if (!any) { b = new Bounds(x[k], Vector3.zero); any = true; }
                    else b.Encapsulate(x[k]);
                }
            }
            return b;
        }

        void EndSettle(Settle s)
        {
            s.Ending = true;
            var res = Part.Res;
            var st = R?.Node?.State as CharaNodeState;
            CommandResult edit = null;
            if (st != null && res != null)
            {
                var block = st.Cloth.Clone();
                foreach (var inst in s.Queue)
                {
                    var e = block.Find(inst.Key);
                    var d = inst.DrapeKept();
                    if (e == null || d == null) continue;
                    Part.StoreDrape(e, d, res);
                    e.Broken.Clear();
                    e.Broken.AddRange(inst.BrokenNow());
                }
                edit = Part.Runtime.Session.Commands.Execute(new ClothEditCommand(NodeId, block, ClothEditCommand.LabelDrape), s.O);
            }
            foreach (var r in s.Order) LastSettles[r.Key] = r;
            s.Run.Results.AddRange(s.Order);
            // the reads give the settled positions until the entry's change rebuilds the instances from their kept drape (7.1's ReadPositions)
            FollowSettled(s.Queue);   // 7.3: the grabs' forces of the last solve (ClothFollow.cs)
            foreach (var inst in s.Queue) { inst.Settling = false; inst.KeptAhead = true; }
            if (edit != null && !edit.Ok)
                foreach (var inst in s.Queue) if (inst.Sim != null && inst.Smr && Instances.Contains(inst)) { inst.KeptAhead = false; inst.Rebuild(); }   // a refused entry: each instance back to its block (the drape before)
            settle = null;
            s.Dispose();
            LastSolveDigest = s.Digest;
            LastSolveSample = s.Sample;
            if (s.Resettle)
            {
                var info = new DrapeResettleInfo { Settled = true, Ms = (Stopwatch.GetTimestamp() - s.T0) * 1000.0 / Stopwatch.Frequency };
                foreach (var r in s.Order) { info.Steps = Math.Max(info.Steps, r.Steps); info.Settled &= r.Settled; }
                LastResettle = info;
            }
            CoverageDirty = true;
            if (edit != null && !edit.Ok) s.Run.Finish(edit.Code, "the drape could not be kept: " + edit.Message);
            else s.Run.Finish();
            foreach (var r in s.Order) Part.RaiseSettleEnded(NodeId, r.Key, r.Settled);
        }

        void FinishSettle(string code, string error)
        {
            var s = settle;
            if (s == null) return;
            settle = null;
            foreach (var inst in s.Queue)
            {
                inst.Settling = false;
                inst.StillHere();
                inst.WriteRest();
            }
            s.Dispose();
            s.Run.Finish(code, error);
        }

        /// <summary>Cancels the settle of these instances (null: every one): no entry, each shape back to its drape before. How many instances.</summary>
        public int CancelSettle(IReadOnlyList<ClothGarmentKey> keys)
        {
            var s = settle;
            if (s == null || s.Ending) return 0;
            int n = 0;
            foreach (var inst in s.Queue)
                if (keys == null || ContainsKey(keys, inst.Key)) n++;
            if (n == 0) return 0;
            FinishSettle(ClothPart.Unavailable, "cancelled: the " + (s.Resettle ? "re-settle" : "settle") + " was cancelled");
            return n;
        }

        static bool ContainsKey(IReadOnlyList<ClothGarmentKey> l, ClothGarmentKey k)
        {
            for (int i = 0; i < l.Count; i++) if (l[i].Equals(k)) return true;
            return false;
        }

        // ------------------------------------------------------------ 7.2: the field's cancel and state, the inputs waiting for a field, the other garments

        /// <summary>The digest of the pose of the drapes' last solve (a settle's, a re-settle's or a session's request, or the build): resettleAuto compares the pose with it.</summary>
        public string LastSolveDigest;
        /// <summary>The last re-settle that ended (null before any).</summary>
        public DrapeResettleInfo LastResettle;
        /// <summary>A source garment's drape changed (a commit, a settle's or re-settle's end, an undo, a load): the coverage is computed again at the next Apply.</summary>
        public bool CoverageDirty;

        /// <summary>
        /// Cancels the field's bake: the state reads cancelled at once; the jobs run on and their result is dropped at the next poll; every request
        /// waiting for it ends without an entry (unavailable, "cancelled: ..."): the bake runs, a settle or re-settle, a session waiting to begin, the
        /// flap classifications. 1 when a bake ran, else 0.
        /// </summary>
        public int CancelField()
        {
            if (bake == null || bakeCancelled) return 0;
            bakeCancelled = true;
            fieldCancelled = true;
            const string why = "cancelled: the body field was cancelled";
            var runs = new List<ClothRun>(bakeRuns);
            bakeRuns.Clear();
            foreach (var r in runs) r.Finish(ClothPart.Unavailable, why);
            if (settle != null && !settle.Started && settle.Field == null) FinishSettle(ClothPart.Unavailable, why);
            if (Session != null && !Session.Started) EndSession(Session, false, why);
            CancelFlaps(why);
            return 1;
        }

        /// <summary>
        /// The field as the tools read it (none, baking, ready, cancelled, stale with <paramref name="poseCheck"/>), its progress and size. With the pose check a ready
        /// field reads stale only when the pose now is beyond the tolerance of the field's request (7.2 trial 2: <see cref="Near"/>), not at every changed bit.
        /// </summary>
        public DrapeFieldInfo DrapeField(bool poseCheck)
        {
            var d = new DrapeFieldInfo { Voxel = FieldInfo.Voxel, Ms = FieldInfo.Ms, Nodes = FieldInfo.Nodes, Bytes = FieldInfo.Bytes };
            if (fieldCancelled) { d.State = "cancelled"; d.Progress = 0f; if (field == null) { d.Nodes = 0; d.Bytes = 0; } }
            else if (bake != null) { d.State = "baking"; d.Progress = Math.Min(bake.Progress, 0.999f); d.Voxel = bakeVoxel; }
            else if (field != null)
            {
                d.State = "ready";
                d.Progress = 1f;
                if (poseCheck && !FieldNearNow()) d.State = "stale";
            }
            else { d.Progress = 0f; d.Nodes = 0; d.Bytes = 0; }
            return d;
        }

        /// <summary>The field's request pose is within the tolerance of the pose now, at the scene's voxel and skin offset (false without a field).</summary>
        bool FieldNearNow()
        {
            if (field == null) return false;
            var sv = Part.SceneValues;
            if (fieldSample == null) return PoseDigest(sv.Voxel, sv.SkinOffset) == fieldDigest;
            nearNow ??= new PoseSample();
            return Fill(nearNow, sv.Voxel, sv.SkinOffset) && Near(fieldSample, nearNow, true);
        }

        PoseSample nearNow;

        /// <summary>The inputs waiting for their field: a settle's or a session's that has not begun and holds none.</summary>
        Settle WaitingInputs()
        {
            if (settle != null && !settle.Started && settle.Field == null) return settle;
            var si = Session?.In;
            if (si != null && !si.Started && si.Field == null) return si;
            return null;
        }

        /// <summary>The settle or session holding <paramref name="f"/> (it then owns and disposes it).</summary>
        Settle HolderOf(BodyField f)
        {
            if (settle != null && ReferenceEquals(settle.Field, f)) return settle;
            var si = Session?.In;
            if (si != null && ReferenceEquals(si.Field, f)) return si;
            return null;
        }

        /// <summary>
        /// The character's worn garments that are not cloth (clothes and accessories; active, readable, skinned) at the request: each as a graph and a state
        /// at its skin now, with its kind's layer (7.2, avoidOthers).
        /// </summary>
        void TakeOthers(Settle s)
        {
            if (R == null) return;
            var own = new HashSet<SkinnedMeshRenderer>();
            foreach (var i in Instances) if (i.Smr) own.Add(i.Smr);
            foreach (var p in Part.WornOf(R))
            {
                if (ClothPartKeys.KindOf(p.Part) == ClothPartKeys.Kind.Hair) continue;
                int layer = ClothValues.DefaultLayer(p.Part);
                foreach (var w in p.Renderers)
                {
                    var smr = Part.RendererOf(w);
                    if (!smr || own.Contains(smr) || !smr.gameObject.activeInHierarchy || !w.Readable) continue;
                    var m = smr.sharedMesh;
                    if (!m || !m.isReadable || m.vertexCount == 0) continue;
                    var taken = SkinnedGraph(smr, m);
                    if (taken.graph != null) s.Others.Add((taken.graph, taken.state, layer));
                }
            }
        }

        /// <summary>A renderer's mesh as a graph with a state at its skin now (positions only; the fixed lower layer of a solve).</summary>
        internal static (ClothGraph graph, ClothState state) SkinnedGraph(SkinnedMeshRenderer smr, Mesh m)
        {
            int n = m.vertexCount;
            var v = m.vertices;
            var bw = m.boneWeights;
            var bp = m.bindposes;
            var bones = smr.bones;
            var pos = new NativeArray<float3>(n, Allocator.TempJob);
            var idx = new NativeArray<int>(m.triangles, Allocator.TempJob);
            var bi = new NativeArray<int4>(n, Allocator.TempJob);
            var bwt = new NativeArray<float4>(n, Allocator.TempJob);
            var sk = new NativeArray<float4x4>(bp.Length, Allocator.TempJob);
            try
            {
                for (int i = 0; i < n; i++)
                {
                    pos[i] = v[i];
                    if (bw.Length != n) { bwt[i] = new float4(1, 0, 0, 0); continue; }
                    var w = bw[i];
                    bi[i] = new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3);
                    bwt[i] = new float4(w.weight0, w.weight1, w.weight2, w.weight3);
                }
                for (int k = 0; k < bp.Length; k++) sk[k] = k < bones.Length && bones[k] ? (float4x4)(bones[k].localToWorldMatrix * bp[k]) : float4x4.zero;
                var opt = ClothBuildOptions.Defaults;
                var g = ClothGraph.Build(new ClothMeshData { Vertices = pos, Indices = idx, BoneIndex = bi, BoneWeight = bwt, SkinMatrices = sk }, opt);
                var st = new ClothState(g);
                ClothSolver.SkinAnchors(g, g.BindPosition, sk, st.X);
                return (g, st);
            }
            catch (Exception e)
            {
                Debug.LogWarning("cloth: a worn garment could not be taken as a layer: " + e.Message);
                return (null, null);
            }
            finally { pos.Dispose(); idx.Dispose(); bi.Dispose(); bwt.Dispose(); sk.Dispose(); }
        }

        // ------------------------------------------------------------ 7.2 trial 2: the pose within a tolerance, and stillness

        /// <summary>
        /// The tolerance of the field's state, of a tool session's field and of stillness: every bone of the body and the head within this distance (units) of its
        /// world position, each axis of its world matrix within this angle (degrees) of its direction and this share of its length, and every blend weight that the
        /// blink does not drive within this much (of 100). The pose digest stays bit for bit for commands, settles, re-settles, flaps and cloth.bake's cached answer.
        /// </summary>
        public const double PoseMove = 1e-4, PoseTurn = 0.01, PoseScale = 1e-4, PoseWeight = 0.01;
        /// <summary>A character is still after this long (seconds of real time) in which nothing of its pose moved beyond the tolerance.</summary>
        public const double StillSeconds = 0.5;
        /// <summary>A read of the stillness keeps the character watched, its pose sampled every frame, this long (seconds of real time).</summary>
        public const double WatchSeconds = 1.0;
        static readonly double TurnLimit = PoseTurn * Math.PI / 180.0;

        /// <summary>A pose as the tolerance reads it: the world matrix of every bone of the body and the head, the blend weights the blink does not drive, the voxel and skin offset.</summary>
        public sealed class PoseSample
        {
            internal Matrix4x4[] M;
            internal bool[] Has;
            internal float[] W;
            internal float Voxel, Skin;
        }

        sealed class PoseShape
        {
            public SkinnedMeshRenderer Smr;
            public Mesh Mesh;
            public Transform[] Bones;
            public int[] Shapes;
        }

        // the body and head renderers with their bones and the shapes that are not the blink's, kept while the renderers and meshes stay (rebuilt after a sync)
        List<PoseShape> poseShapes;

        List<PoseShape> PoseShapes()
        {
            if (poseShapes != null)
            {
                bool same = true;
                foreach (var x in poseShapes) if (!x.Smr || x.Smr.sharedMesh != x.Mesh) { same = false; break; }
                if (same) return poseShapes;
            }
            var l = new List<PoseShape>();
            foreach (var smr in BodyRenderers())
            {
                var mesh = smr.sharedMesh;
                var blink = BlinkShapes(smr);
                var shapes = new List<int>();
                int n = mesh ? mesh.blendShapeCount : 0;
                for (int s = 0; s < n; s++) if (!blink.Contains(s)) shapes.Add(s);
                l.Add(new PoseShape { Smr = smr, Mesh = mesh, Bones = smr.bones, Shapes = shapes.ToArray() });
            }
            poseShapes = l;
            return l;
        }

        /// <summary>The pose now as the tolerance reads it; null without a body renderer.</summary>
        public PoseSample SamplePose(float voxel, float skinOffset)
        {
            var s = new PoseSample();
            return Fill(s, voxel, skinOffset) ? s : null;
        }

        bool Fill(PoseSample s, float voxel, float skinOffset)
        {
            var ps = PoseShapes();
            if (ps.Count == 0) return false;
            int nb = 0, nw = 0;
            foreach (var x in ps) { nb += x.Bones.Length; nw += x.Shapes.Length; }
            if (s.M == null || s.M.Length != nb) { s.M = new Matrix4x4[nb]; s.Has = new bool[nb]; }
            if (s.W == null || s.W.Length != nw) s.W = new float[nw];
            int i = 0, k = 0;
            foreach (var x in ps)
            {
                foreach (var b in x.Bones)
                {
                    s.Has[i] = b;
                    s.M[i] = b ? b.localToWorldMatrix : default;
                    i++;
                }
                foreach (int sh in x.Shapes) s.W[k++] = x.Smr.GetBlendShapeWeight(sh);
            }
            s.Voxel = voxel;
            s.Skin = skinOffset;
            return true;
        }

        /// <summary>
        /// Two poses within the tolerance: every bone within <see cref="PoseMove"/> units, each axis of its world matrix within <see cref="PoseTurn"/> degrees of its
        /// direction and <see cref="PoseScale"/> of its length, every weight within <see cref="PoseWeight"/>; with <paramref name="values"/> the voxel and skin
        /// offset equal. A NaN is never near.
        /// </summary>
        public static bool Near(PoseSample a, PoseSample b, bool values)
        {
            if (a == null || b == null || a.M.Length != b.M.Length || a.W.Length != b.W.Length) return false;
            if (values && (a.Voxel != b.Voxel || a.Skin != b.Skin)) return false;
            for (int i = 0; i < a.M.Length; i++)
            {
                if (a.Has[i] != b.Has[i]) return false;
                if (a.Has[i] && !a.M[i].Equals(b.M[i]) && !BoneNear(a.M[i], b.M[i])) return false;
            }
            for (int k = 0; k < a.W.Length; k++)
                if (!(Math.Abs((double)a.W[k] - b.W[k]) <= PoseWeight)) return false;
            return true;
        }

        static bool BoneNear(in Matrix4x4 a, in Matrix4x4 b)
        {
            double dx = (double)a.m03 - b.m03, dy = (double)a.m13 - b.m13, dz = (double)a.m23 - b.m23;
            if (!(dx * dx + dy * dy + dz * dz <= PoseMove * PoseMove)) return false;
            for (int c = 0; c < 3; c++)
            {
                double ax = a[0, c], ay = a[1, c], az = a[2, c], bx = b[0, c], by = b[1, c], bz = b[2, c];
                double la = Math.Sqrt(ax * ax + ay * ay + az * az), lb = Math.Sqrt(bx * bx + by * by + bz * bz);
                if (!(Math.Abs(la - lb) <= PoseScale * Math.Max(la, lb))) return false;
                double cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
                double turn = Math.Atan2(Math.Sqrt(cx * cx + cy * cy + cz * cz), ax * bx + ay * by + az * bz);
                if (!(turn <= TurnLimit)) return false;
            }
            return true;
        }

        /// <summary>The pose of the drapes' last solve as the tolerance reads it (resettleAuto compares the pose now with it).</summary>
        public PoseSample LastSolveSample;

        /// <summary>
        /// The still pose (the stillness tracker's anchor, within the tolerance of the pose now) is beyond the tolerance of the drapes' last solve (resettleAuto); a
        /// character with no last solve takes the pose now as its last.
        /// </summary>
        public bool MovedSinceSolve()
        {
            if (stillAnchor == null) return false;
            if (LastSolveSample == null) { SolvedHere(); return false; }
            return !Near(LastSolveSample, stillAnchor, false);
        }

        /// <summary>The pose now becomes the drapes' last solve without a solve (a refused re-settle is not asked again for this pose).</summary>
        public void SolvedHere()
        {
            var sv = Part.SceneValues;
            LastSolveDigest = PoseDigest(sv.Voxel, sv.SkinOffset);
            LastSolveSample = SamplePose(sv.Voxel, sv.SkinOffset);
        }

        // the stillness tracker: the pose at the start of the still period (the anchor) and the frame's sample; the real times of the last move, of the watch's start,
        // of the last sample and of the watch's end
        PoseSample stillAnchor, stillNow;
        double movedAt = double.NegativeInfinity, watchedSince = double.NegativeInfinity, lastTrack = double.NegativeInfinity, watchUntil = double.NegativeInfinity;

        static double Now => Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency;

        /// <summary>
        /// The pose sampled now against the anchor: beyond the tolerance, the anchor becomes this pose and the character moved now. A sample after the watch lapsed
        /// starts a new watch (what happened while nobody watched counts as motion: the character is still only after <see cref="StillSeconds"/> of watching).
        /// </summary>
        void Track(double now)
        {
            var sv = Part.SceneValues;
            stillNow ??= new PoseSample();
            if (!Fill(stillNow, sv.Voxel, sv.SkinOffset)) { stillAnchor = null; return; }
            if (now - lastTrack > WatchSeconds) watchedSince = now;
            lastTrack = now;
            if (stillAnchor == null || !Near(stillAnchor, stillNow, false))
            {
                (stillAnchor, stillNow) = (stillNow, stillAnchor);
                movedAt = now;
            }
        }

        /// <summary>Every frame from the part's LateApply: a sample while the character is watched (a read in the last second) or <paramref name="all"/> (a drape tool runs).</summary>
        internal void TrackStill(double now, bool all)
        {
            if (R == null || Buried || Suspended) return;
            if (all) watchUntil = Math.Max(watchUntil, now + WatchSeconds);
            if (now < watchUntil) Track(now);
        }

        /// <summary>
        /// Seconds of real time the character has stood still: no bone of the body or the head and no blend weight the blink does not drive moved beyond the
        /// tolerance since then, sampled every frame while watched. Reading it keeps the character watched for a second. 0 while it moves.
        /// </summary>
        public double StillFor()
        {
            double now = Now;
            watchUntil = now + WatchSeconds;
            Track(now);
            return stillAnchor == null ? 0 : now - StillSince;
        }

        /// <summary>
        /// The stillness from this frame's sample (the part's LateApply took it), keeping the character watched without a sample of its own (resettleAuto, every
        /// frame); 0 when no sample of the present watch is at hand.
        /// </summary>
        internal double StillForWatched(double now)
        {
            watchUntil = Math.Max(watchUntil, now + WatchSeconds);
            if (stillAnchor == null || now - lastTrack > WatchSeconds) return 0;
            return now - StillSince;
        }

        /// <summary>The real time (Stopwatch seconds) the present still period began: the last move, or the watch's start when later.</summary>
        public double StillSince => Math.Max(movedAt, watchedSince);

        /// <summary>The still period (its <see cref="StillSince"/>) in which the panel or a drape tool last asked a bake by itself (ClothPart.AutoBakeDue).</summary>
        internal double AutoBakedSince = double.NaN;

        /// <summary>The character's motion plays: something of its pose moved beyond the tolerance within the last <see cref="StillSeconds"/> (or it has not been watched that long).</summary>
        public bool Plays() => StillFor() < StillSeconds;

        /// <summary>The field is ready within the tolerance of the pose now (a tool session takes it then, 7.2 trial 2).</summary>
        public bool FieldNear() => field != null && !fieldCancelled && FieldNearNow();

        // ------------------------------------------------------------ the live solve (stage 810) and the jumps

        ClothParams LiveParams(ClothInstance inst) => inst.Params(Part.SceneValues, false);

        /// <summary>The live solve's floor patch (tests, diagnostics).</summary>
        public ClothFloor LiveFloor => liveFloor;

        /// <summary>
        /// The bounds of what the live solve steps: the anchors of the live, awake instances and of the chains that are on or wanted (the animated
        /// positions the last step refreshed). Still, sleeping and suspended instances do not count. False when there is none.
        /// </summary>
        bool LiveBounds(out Bounds b)
        {
            bool any = false;
            b = new Bounds();
            var db = R != null && R.Motion ? R.Motion.Get<DynamicBoneStage>() : null;
            foreach (var ch in Chains)
                if (ch.Sim != null && (ch.Active || ch.Wanted(db))) Encapsulate(ref b, ref any, ch.Sim.State.Anchor);
            foreach (var i in Instances)
                if (i.IsLive && !i.Sleeping && i.Sim != null && !i.Suspended) Encapsulate(ref b, ref any, i.Sim.State.Anchor);
            return any;
        }

        static void Encapsulate(ref Bounds b, ref bool any, NativeArray<float3> x)
        {
            for (int k = 0; k < x.Length; k++)
            {
                if (!any) { b = new Bounds(x[k], Vector3.zero); any = true; }
                else b.Encapsulate(x[k]);
            }
        }

        /// <summary>The live collider set where everything stands now (shapes keep their previous pose for friction); the other characters and the floor
        /// patch over the bounds of what the live solve steps (kept as they are when it steps nothing).</summary>
        void UpdateLiveColliders()
        {
            liveCol ??= new ClothCollision();
            liveShapes.Clear();
            liveKeys.Clear();
            var body = RagdollDriver.Of(R);
            if (body != null) ClothColliders.RagdollShapes(body, liveShapes, ClothValues.DefaultStaticFriction, ClothValues.DefaultKineticFriction);
            else FitNow()?.AddTo(liveShapes, ClothValues.DefaultStaticFriction, ClothValues.DefaultKineticFriction);
            liveBodyShapes = liveShapes.Count;   // the own body's shapes come first (the layers' outward reads them only)
            int ownGroup = body != null ? ClothColliders.ShapeKey.Ragdoll : ClothColliders.ShapeKey.Fit;
            for (int i = 0; i < liveBodyShapes; i++) liveKeys.Add(new ClothColliders.ShapeKey(ownGroup, null, i));
            bool any = LiveBounds(out var bounds);
            if (any) Part.OtherShapes(this, bounds, liveShapes, liveKeys);
            Part.ObstacleColliders(liveCol, liveShapes, lastObstacles, liveKeys);
            Part.ExtraShapes(liveShapes, liveKeys);
            ClothColliders.KeepPrevious(liveShapes, liveKeys, lastShapes);
            liveCol.ClearShapes();
            foreach (var s in liveShapes) liveCol.AddShape(s);
            if (any && (!liveFloorSet || Vector3.Distance(liveFloor.Centre, bounds.center) > ClothFloor.Refresh || liveFloor.Mode != Part.SceneValues.Floor || liveFloor.MapChanged(Part.Runtime)))
            {
                liveFloor.Build(Part.Runtime, R, bounds, Part.SceneValues.Floor);
                liveFloorSet = true;
            }
            liveFloor.Apply(liveCol);
        }

        public void StepLive(float dt)
        {
            if (Buried || Suspended || R == null) return;
            bool anyLive = Chains.Count > 0;
            foreach (var i in Instances) anyLive |= i.IsLive && !i.Sleeping;
            if (!anyLive) return;
            var sv = Part.SceneValues;
            float h = 1f / (60f * sv.Substeps);
            LastSubsteps = 0;
            if (!(dt > 0f))
            {
                // a frame of no time: nothing is solved; a seek that moved the anchors more than jumpDistance is a jump
                if (SeekMoved(sv.JumpDistance)) SeekPending = true;
                HoldChains();
                return;
            }
            seekCount = -1;
            Accum += dt;
            int k = (int)Math.Floor(Accum / h + 1e-6);
            bool keepAll = Part.Runtime.Stepping || Time.captureDeltaTime > 0f;
            if (k > sv.MaxSubsteps && !keepAll)
            {
                Dropped += k - sv.MaxSubsteps;
                k = sv.MaxSubsteps;
                Accum = 0f;
            }
            else Accum = Mathf.Max(0f, Accum - k * h);
            if (k <= 0) { HoldChains(); return; }
            LastSubsteps = k;
            UpdateLiveColliders();
            var db = R.Motion ? R.Motion.Get<DynamicBoneStage>() : null;
            liveCol.ClearLayers();
            StepChains(k, sv, db);
            // lower layers first
            var order = liveOrder;
            order.Clear();
            order.AddRange(Instances);
            order.Sort((a, b) => a.Layer != b.Layer ? a.Layer.CompareTo(b.Layer) : Order(a.Key, b.Key));
            // the lowest layer of a live instance whose step this frame moved a particle more than the wake distance
            int movedLayer = int.MaxValue;
            foreach (var inst in order)
            {
                if (!inst.IsLive || inst.Sleeping || inst.Sim == null || inst.Suspended) continue;
                var prm = LiveParams(inst);
                prm.StepDt = k * h;
                prm.Substeps = k;
                if (movedLayer < inst.Layer) inst.Sim.State.WakeAll();   // a lower layer moved: its surface is a collider, so this layer wakes before its step
                SetLayers(liveCol, inst, prm);
                inst.Anchors(liveCol, prm);
                inst.MoveGrabs(false);
                var st = inst.Sim.Step(liveCol, prm, ClothLayout.Auto, 1, 1f / k);
                if (st.MaxMove > prm.WakeMove) movedLayer = Math.Min(movedLayer, inst.Layer);
                inst.WritePort(inst.Skin);
            }
        }

        /// <summary>K14 R6: the skinned body's update runs after the garments' frame is scheduled (overlapping its jobs). Tests only (the
        /// control; never set by the product, not a user value): false runs it before, as K13.</summary>
        public static bool BodyAfterGarments = true;

        // (7.4) the chains' step: the instances stepped this frame, their carry measures, the obstacle fields' copies
        readonly List<ChainInstance> chainRun = new List<ChainInstance>();
        float[] chainMove = new float[0], chainTurn = new float[0];
        ChainSettings[] chainSet = new ChainSettings[0];
        /// <summary>The instances' frame data for the group job (K7).</summary>
        ChainSubstep[] chainData = new ChainSubstep[0];
        /// <summary>A jump reset since the chains' last frame: the colliders' previous places are taken again at the next.</summary>
        bool colliderJump;

        /// <summary>
        /// (7.4, spec 5.2, 6.4) The chain instances' frame of <paramref name="k"/> substeps: each wanted instance's switches, animated pose and values
        /// first (before any port of the frame), then the instances against their collision sets as one group job (ChainSolver.ScheduleGroup,
        /// index k steps instance k) scheduled on the garments' frame handle (the lead's 21:3x ruling, K7: no main-thread wait between them; the
        /// same particles bit for bit), then the bone ports in part order.
        /// </summary>
        void StepChains(int k, ClothSceneValues sv, DynamicBoneStage db)
        {
            if (Chains.Count == 0) return;
            bool timed = ChainStageTimes.Parts;   // K12: stage 810's split (off: this test only, the jobs scheduled as without it)
            long tp = timed ? ChainStageTimes.Now : 0;
            chainRun.Clear();
            foreach (var ch in Chains)
            {
                if (ch.RetakePending) ch.Retake(null);   // a flush's re-take not yet synced (spec 10.6)
                ch.SetActive(ch.Wanted(db));
                ch.HeldAtRest = false;
                if (!ch.Active || ch.State == null) continue;
                ch.ReadPose();
                ch.UpdateValues();
                chainRun.Add(ch);
            }
            if (chainRun.Count == 0) return;
            if (timed) { ChainStageTimes.Add(ChainStageTimes.Gather, tp); ChainStageTimes.ChainFrame(); tp = ChainStageTimes.Now; }
            if (chainMove.Length < chainRun.Count) { chainMove = new float[chainRun.Count]; chainTurn = new float[chainRun.Count]; chainSet = new ChainSettings[chainRun.Count]; }
            double time = Part.Runtime != null ? Part.Runtime.Clock.Time : 0.0;
            // the frame's settings and root motion; a carry predicted by the kernel's rule (the thresholds per 1/60 s of the frame) or a jump
            // reset since the last frame makes the colliders' previous places this frame's (no friction from the jump itself)
            bool jump = colliderJump;
            colliderJump = false;
            for (int i = 0; i < chainRun.Count; i++)
            {
                var ch = chainRun[i];
                chainSet[i] = ch.Settings(sv);
                ch.MeasureRoots(out chainMove[i], out chainTurn[i]);
                float scale = math.max(1f, (float)k / math.max(1, chainSet[i].Substeps));
                if (chainSet[i].CarryRule && (chainMove[i] > chainSet[i].JumpDistance * scale || chainTurn[i] > math.degrees(chainSet[i].JumpAngle) * scale)) jump = true;
            }
            if (timed) { ChainStageTimes.Add(ChainStageTimes.Settings, tp); tp = ChainStageTimes.Now; }
            // spec 5.2: the garments' frame runs before the chains' jobs read it: they are scheduled on its handle (K7), their garment view deferred.
            // K14 R6: it is scheduled first, so the skinned body's update below (its fields, bakes polled, the frame's skin matrices; spec 8.1)
            // runs on the main thread while the garments' jobs run (they read neither)
            if (!BodyAfterGarments)
            {
                UpdateSkinnedBody(jump);
                if (timed) { ChainStageTimes.Add(ChainStageTimes.Body, tp); tp = ChainStageTimes.Now; }
            }
            var garmentsFrame = StepGarments(jump, k, out bool anyGarment);
            if (timed) { ChainStageTimes.Add(ChainStageTimes.Garments, tp); tp = ChainStageTimes.Now; }
            if (BodyAfterGarments)
            {
                UpdateSkinnedBody(jump);
                if (timed) { ChainStageTimes.Add(ChainStageTimes.Body, tp); tp = ChainStageTimes.Now; }
            }
            var wind = Part.WindFor();
            if (chainData.Length < chainRun.Count) chainData = new ChainSubstep[chainRun.Count];
            try
            {
                for (int i = 0; i < chainRun.Count; i++)
                {
                    var ch = chainRun[i];
                    FillChainCollision(ch);
                    var st = chainSet[i];
                    st.GarmentMask = anyGarment && st.CollideClothes ? surfaces.MaskFor(ch, ch.BoneSet) : 0UL;
                    ch.Collision.Garments = st.GarmentMask != 0 ? surfaces.Surface : null;
                    chainData[i] = ChainSolver.Data(ch.State, st, ch.Collision, wind, k, (float)time, anyGarment);
                }
                if (timed)
                {
                    // the split reads the two job walls apart: the garments' frame completed first (the same bits, a later schedule)
                    ChainStageTimes.Add(ChainStageTimes.Collide, tp); tp = ChainStageTimes.Now;
                    garmentsFrame.Complete();
                    ChainStageTimes.Add(ChainStageTimes.WaitGarments, tp); tp = ChainStageTimes.Now;
                }
                ChainSolver.ScheduleGroup(chainData, chainRun.Count, garmentsFrame).Complete();
            }
            finally
            {
                garmentsFrame.Complete();
                Array.Clear(chainData, 0, chainRun.Count);
            }
            if (timed) { ChainStageTimes.Add(ChainStageTimes.WaitChains, tp); tp = ChainStageTimes.Now; }
            for (int i = 0; i < chainRun.Count; i++)
            {
                chainRun[i].AfterStep(chainMove[i], chainTurn[i], time);
                chainRun[i].WriteBones();
            }
            if (timed) { ChainStageTimes.Add(ChainStageTimes.Port, tp); tp = ChainStageTimes.Now; }
            if (anyGarment && surfaces.NeedOrient) surfaces.Orient(SkinnedFields());
            if (timed) ChainStageTimes.Add(ChainStageTimes.Orient, tp);
        }

        // ------------------------------------------------------------ (7.4) the garments the chains meet (spec 8.2)

        ChainSurfaces surfaces;
        List<ClothWornPart> lastWorn;
        /// <summary>The garments the chains meet (null while no chain instance collides with the clothes).</summary>
        public ChainSurfaces Surfaces => surfaces;

        Unity.Jobs.JobHandle StepGarments(bool jump, int k, out bool any)
        {
            any = false;
            bool want = false;
            foreach (var ch in chainRun) want |= ch.Values.CollideClothes;
            if (!want) { surfaces?.Dispose(); surfaces = null; return default; }
            surfaces ??= new ChainSurfaces(this);
            long ts = ChainStageTimes.Parts ? ChainStageTimes.Now : 0;
            surfaces.Sync(lastWorn ?? (lastWorn = Part.WornOf(R)));
            if (ChainStageTimes.Parts) ChainStageTimes.Add(ChainStageTimes.GarmentsSync, ts);
            if (surfaces.Count == 0) return default;
            any = true;
            // the chains' bounds and their largest contact reach; the garments' cull is the kernel's reach sphere per simulated particle (K4)
            float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue);
            float reach = 0f;
            for (int c = 0; c < chainRun.Count; c++)
            {
                var ch = chainRun[c];
                var a = ch.State.A; var x = ch.State.X;
                for (int i = 0; i < ch.State.Count; i++) { lo = math.min(lo, math.min(a[i], x[i])); hi = math.max(hi, math.max(a[i], x[i])); }
                reach = math.max(reach, ch.MaxRadius());
            }
            reach += ChainSettings.Defaults.GarmentGap;
            return surfaces.Schedule(reach, lo - 0.5f, hi + 0.5f, chainRun, chainSet, k, jump);
        }

        /// <summary>A garment renderer's drape object (a still or live instance's), for the surface's change test; null without an instance.</summary>
        internal object DrapeOf(SkinnedMeshRenderer smr)
        {
            foreach (var i in Instances) if (i.Smr == smr) return i.IsLive ? LiveDrape : (object)i.Drape ?? i;
            return null;
        }

        /// <summary>The drape mark of a live garment: 7.5's seam (its particles as the surface), not a surface in 7.4.</summary>
        internal static readonly object LiveDrape = new object();

        // ------------------------------------------------------------ (7.4) the skinned body (spec 8.1)

        /// <summary>One renderer's skinned field for the chains: the field in use and the weights it was baked with, a bake running and its weights.</summary>
        sealed class SkinnedBodyPart : IDisposable
        {
            public SkinnedMeshRenderer Smr;
            public Transform[] Bones;
            public Matrix4x4[] Bind;
            public HashSet<int> Blink;
            public float[] MaxDelta;
            public SkinnedField Field;
            public float[] FieldWeights;
            public SkinnedFieldBake Bake;
            public float[] BakeWeights;
            /// <summary>The frame's blend weights (a buffer reused from frame to frame; a bake takes a copy).</summary>
            public float[] Now;
            public readonly List<IDisposable> Owned = new List<IDisposable>();
            public NativeArray<float4x4> Skin;
            public bool SkinSet;
            /// <summary>The skin matrices' gather (K13 R1).</summary>
            public ChainBoneMatrices Gather;

            public void DropBake()
            {
                if (Bake != null)
                {
                    try { Bake.Complete()?.Dispose(); }
                    catch (Exception e) { Debug.LogWarning("chains: skinned field bake failed: " + e.Message); }
                    Bake = null;
                }
                foreach (var d in Owned) d.Dispose();
                Owned.Clear();
            }

            public void Dispose()
            {
                DropBake();
                Field?.Dispose();
                Field = null;
                if (Skin.IsCreated) Skin.Dispose();
                Gather?.Dispose();
                Gather = null;
            }
        }

        SkinnedBodyPart[] skinnedBody;
        Unity.Jobs.JobHandle skinGather;
        /// <summary>The skinned field's voxel and band (spec 8.1) and the blend change (units at any vertex) that asks a new bake.</summary>
        public const float SkinnedVoxel = 0.05f, SkinnedBand = 0.3f, SkinnedRebake = 0.002f;
        /// <summary>Bakes of the skinned body started (tests: IC4).</summary>
        public int SkinnedBakes { get; private set; }

        /// <summary>(7.4) The chains' body now: "field" (a skinned field in use), "fitted" (the fitted shapes, until the first bake ends: hair.fieldPending),
        /// "off" (no instance collides with the body).</summary>
        public string ChainBody
        {
            get
            {
                if (skinnedBody == null) return "off";
                foreach (var p in skinnedBody) if (p.Field != null) return "field";
                return "fitted";
            }
        }

        /// <summary>A skinned field bake runs (hair.fieldPending while no field is in use yet).</summary>
        public bool ChainFieldBaking
        {
            get
            {
                if (skinnedBody != null) foreach (var p in skinnedBody) if (p.Bake != null) return true;
                return false;
            }
        }

        /// <summary>The skinned fields the chains collide with now (tests, the probe's reads).</summary>
        public IReadOnlyList<SkinnedField> ChainBodyFields => SkinnedFields();

        /// <summary>The skinned fields in use (body, head), after their skin matrices of the frame.</summary>
        List<SkinnedField> SkinnedFields()
        {
            var l = skinnedTmp;
            l.Clear();
            if (skinnedBody != null) foreach (var p in skinnedBody) if (p.Field != null && p.SkinSet) l.Add(p.Field);
            return l;
        }

        readonly List<SkinnedField> skinnedTmp = new List<SkinnedField>(2);

        void DropSkinnedBody()
        {
            if (skinnedBody == null) return;
            foreach (var p in skinnedBody) p.Dispose();
            skinnedBody = null;
        }

        /// <summary>
        /// The skinned body of the frame: made for the first instance that collides with the body; a finished bake takes over (the old field stays in use
        /// until then); a blend change of more than <see cref="SkinnedRebake"/> units at any vertex against the field's (or the running bake's) weights
        /// asks a new bake, the newest wins; the frame's skin matrices.
        /// </summary>
        void UpdateSkinnedBody(bool jump)
        {
            bool want = false;
            foreach (var ch in chainRun) want |= ch.Values.CollideBody;
            if (!want) { DropSkinnedBody(); return; }
            if (skinnedBody == null)
            {
                var rs = BodyRenderers();
                skinnedBody = new SkinnedBodyPart[rs.Count];
                for (int i = 0; i < rs.Count; i++)
                {
                    var r = rs[i];
                    var m = r.sharedMesh;
                    var p = new SkinnedBodyPart { Smr = r, Bones = r.bones, Bind = m ? m.bindposes : new Matrix4x4[0], Blink = BlinkShapes(r) };
                    p.MaxDelta = new float[m && m.isReadable ? m.blendShapeCount : 0];
                    if (m && m.isReadable)
                    {
                        var dv = new Vector3[m.vertexCount];
                        for (int sIdx = 0; sIdx < m.blendShapeCount; sIdx++)
                        {
                            int f = m.GetBlendShapeFrameCount(sIdx) - 1;
                            if (f < 0) continue;
                            m.GetBlendShapeFrameVertices(sIdx, f, dv, null, null);
                            float mx = 0f;
                            foreach (var d in dv) mx = Mathf.Max(mx, d.sqrMagnitude);
                            float fw = m.GetBlendShapeFrameWeight(sIdx, f);
                            p.MaxDelta[sIdx] = Mathf.Sqrt(mx) / (fw != 0f ? Mathf.Abs(fw) : 100f);
                        }
                    }
                    p.Skin = new NativeArray<float4x4>(p.Bind.Length, Allocator.Persistent);
                    p.Gather = new ChainBoneMatrices(p.Bones, p.Bind);
                    skinnedBody[i] = p;
                }
            }
            bool changed = false;
            bool timedB = ChainStageTimes.Parts;
            long tb = timedB ? ChainStageTimes.Now : 0;
            long gatherTicks = 0;
            // while the clock steps (scene.step, a capture rate: no substep is dropped there either) a bake completes in the frame it is due, so the
            // same state and steps give the same collisions whatever the machine's speed (spec 14)
            bool stepping = (Part.Runtime != null && Part.Runtime.Stepping) || Time.captureDeltaTime > 0f;
            foreach (var p in skinnedBody)
            {
                if (!p.Smr || !p.Smr.sharedMesh || !p.Smr.sharedMesh.isReadable) continue;
                if (p.Bake != null && (p.Bake.IsCompleted || stepping))
                {
                    SkinnedField f = null;
                    try { f = p.Bake.Complete(); }
                    catch (Exception e) { Debug.LogWarning("chains: skinned field bake failed: " + e.Message); }
                    p.Bake = null;
                    foreach (var d in p.Owned) d.Dispose();
                    p.Owned.Clear();
                    if (f != null)
                    {
                        p.Field?.Dispose();
                        p.Field = f;
                        p.FieldWeights = p.BakeWeights;
                        p.SkinSet = false;
                        changed = true;
                    }
                }
                var w = BlendWeights(p);
                var against = p.Bake != null ? p.BakeWeights : p.FieldWeights;
                if ((p.Field == null && p.Bake == null) || (against != null && BlendMoved(p, against, w) > SkinnedRebake))
                {
                    StartSkinnedBake(p, (float[])w.Clone());
                    if (stepping)
                    {
                        SkinnedField f = null;
                        try { f = p.Bake.Complete(); }
                        catch (Exception e) { Debug.LogWarning("chains: skinned field bake failed: " + e.Message); }
                        p.Bake = null;
                        foreach (var d in p.Owned) d.Dispose();
                        p.Owned.Clear();
                        if (f != null) { p.Field?.Dispose(); p.Field = f; p.FieldWeights = p.BakeWeights; p.SkinSet = false; changed = true; }
                    }
                }
                // K13 R1: the skin matrices gathered by the parts' Burst jobs, scheduled together below
                long tg = timedB ? ChainStageTimes.Now : 0;
                skinGather = Unity.Jobs.JobHandle.CombineDependencies(skinGather, p.Gather.Schedule(p.Skin));
                if (timedB) gatherTicks += ChainStageTimes.Now - tg;
            }
            if (timedB) { long tc = ChainStageTimes.Now; ChainStageTimes.AddTicks(ChainStageTimes.BodyBlend, tc - tb - gatherTicks); tb = tc - gatherTicks; }
            skinGather.Complete();
            skinGather = default;
            if (timedB) { ChainStageTimes.Add(ChainStageTimes.BodyGather, tb); tb = ChainStageTimes.Now; }
            // K13 R1b: SetSkin's copies and world box as Burst jobs, together (with R1's control off: SetSkin on the main thread, as before)
            var setSkins = default(Unity.Jobs.JobHandle);
            bool setSkinJob = ChainBoneMatrices.UseJob;
            foreach (var p in skinnedBody)
            {
                if (!p.Smr || !p.Smr.sharedMesh || !p.Smr.sharedMesh.isReadable || p.Field == null) continue;
                if (setSkinJob) setSkins = Unity.Jobs.JobHandle.CombineDependencies(setSkins, p.Field.ScheduleSetSkin(p.Skin, !p.SkinSet || jump, default));
                else { p.Field.SetSkin(p.Skin, !p.SkinSet || jump); p.SkinSet = true; }
            }
            setSkins.Complete();
            if (setSkinJob)
                foreach (var p in skinnedBody)
                {
                    if (!p.Smr || !p.Smr.sharedMesh || !p.Smr.sharedMesh.isReadable || p.Field == null) continue;
                    p.Field.FinishSetSkin();
                    p.SkinSet = true;
                }
            if (timedB) ChainStageTimes.Add(ChainStageTimes.BodySetSkin, tb);
            if (changed) surfaces?.FieldsChanged();
        }

        float[] BlendWeights(SkinnedBodyPart p)
        {
            if (p.Now == null || p.Now.Length != p.MaxDelta.Length) p.Now = new float[p.MaxDelta.Length];
            var w = p.Now;
            for (int sIdx = 0; sIdx < w.Length; sIdx++) w[sIdx] = p.Blink.Contains(sIdx) ? 0f : p.Smr.GetBlendShapeWeight(sIdx);
            return w;
        }

        /// <summary>An upper bound of the largest vertex move between two weight sets: sum over shapes of |dw| x the shape's largest delta.</summary>
        static float BlendMoved(SkinnedBodyPart p, float[] a, float[] b)
        {
            float s = 0f;
            int n = Math.Min(a.Length, b.Length);
            for (int i = 0; i < n; i++) if (a[i] != b[i]) s += Mathf.Abs(a[i] - b[i]) * p.MaxDelta[i];
            return s;
        }

        /// <summary>A bake of one renderer in its mesh space at the weights given (blink shapes at 0), as jobs; a running one is dropped (the newest wins).</summary>
        void StartSkinnedBake(SkinnedBodyPart p, float[] weights)
        {
            p.DropBake();
            var m = p.Smr.sharedMesh;
            var v = m.vertices;
            var bw = m.boneWeights;
            var part = new BodyFieldPart
            {
                Vertices = new NativeArray<float3>(v.Length, Allocator.Persistent),
                Indices = new NativeArray<int>(m.triangles, Allocator.Persistent),
                BoneIndex = new NativeArray<int4>(v.Length, Allocator.Persistent),
                BoneWeight = new NativeArray<float4>(v.Length, Allocator.Persistent),
            };
            for (int i = 0; i < v.Length; i++)
            {
                part.Vertices[i] = v[i];
                if (bw.Length != v.Length) continue;
                var w = bw[i];
                part.BoneIndex[i] = new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3);
                part.BoneWeight[i] = new float4(w.weight0, w.weight1, w.weight2, w.weight3);
            }
            var deltas = new List<float3>();
            var ws = new List<float>();
            var dv = new Vector3[v.Length];
            for (int sIdx = 0; sIdx < weights.Length; sIdx++)
            {
                float w = weights[sIdx];
                if (w == 0f) continue;
                int frames = m.GetBlendShapeFrameCount(sIdx);
                int k1 = 0;
                while (k1 < frames - 1 && m.GetBlendShapeFrameWeight(sIdx, k1) < w) k1++;
                float w1 = m.GetBlendShapeFrameWeight(sIdx, k1);
                if (k1 == 0 || w >= w1)
                {
                    m.GetBlendShapeFrameVertices(sIdx, k1, dv, null, null);
                    foreach (var x in dv) deltas.Add(x);
                    ws.Add(w1 != 0f ? w / w1 : 0f);
                }
                else
                {
                    float w0 = m.GetBlendShapeFrameWeight(sIdx, k1 - 1);
                    float t = (w - w0) / (w1 - w0);
                    m.GetBlendShapeFrameVertices(sIdx, k1 - 1, dv, null, null);
                    foreach (var x in dv) deltas.Add(x);
                    ws.Add(1f - t);
                    m.GetBlendShapeFrameVertices(sIdx, k1, dv, null, null);
                    foreach (var x in dv) deltas.Add(x);
                    ws.Add(t);
                }
            }
            part.BlendDeltas = new NativeArray<float3>(deltas.ToArray(), Allocator.Persistent);
            part.BlendWeights = new NativeArray<float>(ws.ToArray(), Allocator.Persistent);
            p.Owned.Add(part.Vertices); p.Owned.Add(part.Indices); p.Owned.Add(part.BoneIndex); p.Owned.Add(part.BoneWeight); p.Owned.Add(part.BlendDeltas); p.Owned.Add(part.BlendWeights);
            p.Bake = SkinnedField.Schedule(part, SkinnedVoxel, SkinnedBand);
            p.BakeWeights = weights;
            SkinnedBakes++;
        }

        /// <summary>
        /// (7.4, spec 8) An instance's collision set this frame: the body (the fitted shapes, or the ragdoll's, until the skinned field), the other
        /// characters, the obstacles (boxes and mesh fields, their previous placements as the live set's), the plugin colliders, the floor patch,
        /// and the instance's own part colliders.
        /// </summary>
        void FillChainCollision(ChainInstance ch)
        {
            var c = ch.Collision;
            c.Clear();
            if (ch.Values.CollideBody)
            {
                var fields = SkinnedFields();
                if (fields.Count > 0) foreach (var f in fields) c.AddBody(f);
                else for (int i = 0; i < liveBodyShapes; i++) c.AddShape(liveShapes[i]);   // until the first bake ends (hair.fieldPending)
            }
            for (int i = liveBodyShapes; i < liveShapes.Count; i++) c.AddShape(liveShapes[i]);
            for (int i = 0; i < liveCol.Fields.Length; i++) c.Fields.Add(liveCol.Fields[i]);
            c.Floor = liveCol.Floor;
            for (int i = 0; i < liveCol.FloorHeights.Length; i++) c.FloorHeights.Add(liveCol.FloorHeights[i]);
            ch.AddOwnColliders(c);
        }

        /// <summary>
        /// A frame without a substep (no time, or less than a substep's): the chains hold their last state (the bone port writes the last particles over the
        /// restore at -97); a chain the FK Hair / Skirt switch turns off goes off now (its bones back to rest), one it turns on waits for a frame with a substep.
        /// </summary>
        void HoldChains()
        {
            if (Chains.Count == 0) return;
            var db = R.Motion ? R.Motion.Get<DynamicBoneStage>() : null;
            foreach (var ch in Chains)
            {
                if (!ch.Active) continue;
                if (!ch.Wanted(db)) { ch.SetActive(false); continue; }
                if (ch.HeldAtRest) continue;   // 7.4: a hook restored the bones: the start pose shows until a frame with a substep
                ch.WriteBones();
            }
        }

        /// <summary>True when an anchor of a live instance or chain moved more than <paramref name="limit"/> since the last frame of no time.</summary>
        bool SeekMoved(float limit)
        {
            // the anchors now go into seekScratch, which then swaps with seekAnchors (the last frame's stay in the other buffer)
            int n = 0;
            foreach (var ch in Chains) if (ch.Active && ch.Sim != null) { ch.ReadPose(); SeekAppend(ch.Sim.State.Anchor, ref n); }
            foreach (var inst in Instances)
                if (inst.IsLive && !inst.Sleeping && inst.Sim != null) { inst.PoseNow(); SeekAppend(inst.Sim.State.Anchor, ref n); }
            var was = seekAnchors;
            int wasCount = seekCount;
            seekAnchors = seekScratch;
            seekScratch = was;
            seekCount = n;
            if (wasCount < 0 || wasCount != n) return false;
            for (int i = 0; i < n; i++) if (math.distance(was[i], seekAnchors[i]) > limit) return true;
            return false;
        }

        void SeekAppend(NativeArray<float3> a, ref int n)
        {
            if (seekScratch.Length < n + a.Length) Array.Resize(ref seekScratch, Math.Max(n + a.Length, seekScratch.Length * 2));
            NativeArray<float3>.Copy(a, 0, seekScratch, n, a.Length);
            n += a.Length;
        }

        /// <summary>The restore at -97 (and the jump's restore at -1): every bone the chains wrote back to its rest.</summary>
        public void RestoreBones()
        {
            foreach (var c in Chains) c.Restore();
        }

        /// <summary>The jump's reset: every live instance and chain at its anchors now, no velocity, nothing asleep; still drapes untouched.</summary>
        public void JumpReset()
        {
            FollowRebaseHere();   // 7.3: a jump re-bases the follow's points (ClothFollow.cs)
            if (R == null) return;
            if (!HasLive) { Accum = 0f; return; }
            lastObstacles.Clear();   // a jump: the mesh obstacles stand still where they are now
            UpdateLiveColliders();
            var sv = Part.SceneValues;
            colliderJump = true;
            foreach (var ch in Chains) ch.JumpReset();
            foreach (var inst in Instances) if (inst.IsLive && inst.Sim != null) inst.JumpReset(liveCol, LiveParams(inst));
            Accum = 0f;
        }

        // ------------------------------------------------------------ flush, suspend, the end

        /// <summary>A flush ran: a body shape that changed refits the shapes (the field follows the pose digest); a mesh another writer swapped is adopted or dropped.</summary>
        public void AfterFlush(bool bodyChanged) => AfterFlush(bodyChanged, false);

        /// <summary>As <see cref="AfterFlush(bool)"/>; <paramref name="dynBone"/>: the flush rebuilt the DynamicBone chains, so every chain instance takes them again (spec 10.6).</summary>
        public void AfterFlush(bool bodyChanged, bool dynBone)
        {
            if (bodyChanged) { Fit = null; poseShapes = null; }
            foreach (var inst in Instances.ToArray()) inst.CheckMesh();
            if (dynBone) foreach (var c in Chains) c.RetakePending = true;
        }

        public void Suspend()
        {
            if (Suspended) return;
            if (Session != null) CancelSession("cancelled: the character is drawn for a thumbnail or the default pose");
            Suspended = true;
            Masks?.Suspend();
            Look?.Suspend();   // 7.3a: the instances show their source meshes (no look stream): their rows unmarked
            foreach (var i in Instances) i.Suspend();
            foreach (var c in Chains) { c.Restore(); foreach (var d in c.Chains) d.Foundation = false; }
            foreach (var d in clothChains) d.Foundation = false;
            if (step != null) step.Enabled = false;
            if (restore != null) restore.Enabled = false;
        }

        public void Resume()
        {
            if (!Suspended) return;
            Suspended = false;
            foreach (var i in Instances) i.Resume();
            Masks?.Resume();
            Look?.Resume();
            var db = R?.Motion ? R.Motion.Get<DynamicBoneStage>() : null;
            foreach (var c in Chains) if (!c.ShowGame) foreach (var d in c.Chains) { d.Foundation = true; if (db != null) d.SetActive(db.WantActive(d)); }   // 7.4: the A/B switch keeps its HS2 chains
            foreach (var d in clothChains) { d.Foundation = true; if (db != null) d.SetActive(db.WantActive(d)); }
            if (step != null) step.Enabled = true;
            if (restore != null) restore.Enabled = true;
            JumpReset();
        }

        /// <summary>Every instance and chain off (sources back, chains back to DynamicBone), the stages gone; <paramref name="keepField"/> keeps the field.</summary>
        public void Drop(bool keepField = false)
        {
            if (Session != null) CancelSession("cancelled: the character's cloth went", false);
            CancelWaiting("cancelled: the character's cloth went");
            CancelFlaps("cancelled: the character's cloth went");
            DropMasks();
            if (settle != null) CancelSettle(null);
            foreach (var i in Instances) i.Dispose();
            Instances.Clear();
            var db = R != null && R.Motion ? R.Motion.Get<DynamicBoneStage>() : null;
            foreach (var c in Chains) c.Dispose();
            Chains.Clear();
            DropSkinnedBody();
            surfaces?.Dispose();
            surfaces = null;
            foreach (var c in clothChains) if (c != null) c.Foundation = false;
            if (db != null) foreach (var c in db.Chains) c.SetActive(db.WantActive(c));
            clothChains.Clear();
            RemoveStages();
            liveCol?.Dispose();
            liveCol = null;
            lastShapes.Clear();
            liveKeys.Clear();
            lastObstacles.Clear();
            liveFloorSet = false;
            Accum = 0f;
            if (!keepField)
            {
                DropBake();
                field?.Dispose();
                field = null;
                fieldDigest = null;
                fieldSample = null;
                FieldInfo.State = "none";
                foreach (var r in bakeRuns) r.Finish(ClothPart.Unavailable, "the character's cloth went");
                bakeRuns.Clear();
            }
        }

        public void Dispose()
        {
            Drop();
            ClothDriver.Unbind(this);
            UnbindRoot();
        }

        public long Bytes
        {
            get
            {
                long b = field?.Bytes ?? 0;
                foreach (var i in Instances) b += i.Bytes;
                foreach (var c in Chains) b += c.Bytes;
                return b;
            }
        }
    }
}
