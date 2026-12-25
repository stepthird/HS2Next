// (7.4, 7, 10, 11, 12) One part's chains under hair physics: every DynamicBone chain of the part in one particle set
// (chains in the stage's order, each chain's particles in its build order, parents first; tips included, notRolls keep their parent particle), solved
// by the kernel's chain step (ChainSolver: a shape target in the parent's animated frame with a movable-angle cone, the one-sided length, lateral
// bands between neighbouring strands, contacts last) in the scene's substeps at stage 810.
//   values   per particle the HS2 chain's values after the curves (the jiggle values in front, DynamicBoneChain's per-particle reads), the
//            chain's weight, the part's live multipliers (the entry's values) and the paint (per chain root: shape percent, movable angle);
//            the kernel maps them by its response fit. Read every frame and handed over only when they changed (a jiggle edit acts at once)
//   chains   per chain its gravity and force (the jiggle values in front) with the HS2 rest cancellation against the root's rotation at the
//            chain's build, its object scale, and its mode: simulated; following its animated pose (weight 0, switched off, the FK groups); held
//            (distant-disabled: the HS2 chain's camera distance, back near with a jump reset of that chain)
//   frame    the animated positions and rotations of the particles' bones as the pose sources left them (tips at their offsets), the owners'
//            positions (the world-motion share), read at 810 before any chain's port of the frame
//   port     after the step, per written bone (a particle's bone with a parent particle and at least one child particle), parents first: from its
//            local rotation as it stands at 810 (the pose sources', a correction's, or the start pose put back at -97), the turn that takes its
//            children's animated directions to their particles' (one child: the shortest turn, twist kept; two or more: the best-fit rotation,
//            the kernel's ChainMath.BestFit), read in the parent's local space; roots and positions never written. Not for a chain that follows its pose
//   restore  at -97 (and the hooks, ChainInstance.RestoreFor): every bone the port wrote back to the chain's captured start pose
// A 7.1 entry (chainBend, chainReach, chainRadius) is read into this chain; those members are unknown members (spec 15.4).
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using HS2Next.Motion.DynamicBones;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;
using SceneWind = HS2Next.Scenes.Cloth.ClothWindValues;

namespace HS2Next.Scenes.Runtime
{
    /// <summary>A carry of the rule of spec 10.3: the largest root move (units) and turn (degrees) of the frame and the scene time it happened.</summary>
    public struct ChainCarry
    {
        public float Move, Turn;
        public double Time;
    }

    public sealed class ChainInstance : IDisposable
    {
        public readonly ClothChara Owner;
        public readonly string Part;
        public readonly List<DynamicBoneChain> Chains = new List<DynamicBoneChain>();
        public ClothChainValues Values = new ClothChainValues();

        /// <summary>The particles' container: a cloth state (X, P, V, Anchor = the animated positions, AnchorOut, Flags) the kernel's chain state
        /// works in, so 7.1's readers of a chain's ClothState read the chain.</summary>
        public ClothSim Sim { get; private set; }
        /// <summary>The kernel's chain state over <see cref="Sim"/>'s state.</summary>
        public ChainState State { get; private set; }
        /// <summary>The instance's collision set (filled every frame by its character; the bench's own when it has no character).</summary>
        public ChainCollision Collision { get; private set; }

        public bool Active { get; private set; }
        public int Particles => State?.Count ?? 0;
        bool wrote;

        /// <summary>The entry the instance was last built or valued from (a re-take builds from it).</summary>
        public ClothChainEntry Entry { get; private set; }
        /// <summary>(spec 10.6) A DynBone flush restored the bones before its capture: the next Sync (or the next substep) re-takes the chains.</summary>
        public bool RetakePending { get; internal set; }
        /// <summary>Re-takes since the instance was made (tests).</summary>
        public int Retakes { get; private set; }
        /// <summary>
        /// (spec 10.5) A hook restored the bones between two frames (an Animator bind, a revive, a correction's base, a flush): frames of no time
        /// write nothing until a frame with a substep, as the HS2 chain's reset shows its start pose until its next running frame.
        /// </summary>
        public bool HeldAtRest { get; internal set; }
        /// <summary>(spec 16.1 hair.compare) The part's HS2 chains run instead (the A/B switch): the instance stands down, its entry stays.</summary>
        public bool ShowGame { get; private set; }

        /// <summary>(the lead's ruling 13:31 item 2) Frames with a carry of the rule of spec 10.3 since the instance was built; the last one.</summary>
        public int Carries { get; private set; }
        /// <summary>Jump resets of this instance so far (PhysicsJumps' reset through ClothChara.JumpReset; tests and hair.state read it).</summary>
        public int JumpResets { get; private set; }
        /// <summary>Tests only (IU2's diagnosis): called inside <see cref="Dispose"/> after the restore ("restored") and after the chains went back
        /// ("released"). Never set by the product.</summary>
        public static Action<ChainInstance, string> DisposeStepForTests;
        public ChainCarry? LastCarry { get; private set; }

        // per particle
        Transform[] tr;
        int[] parent, chainOf, local;
        Vector3[] tipOffset;
        bool[] write, portWritten;
        int[] kidStart, kids;   // the child particles of particle k: kids[kidStart[k] .. kidStart[k + 1])
        // per chain
        Quaternion[] buildRoot;
        bool[] far;
        byte[] mode;
        int[] pairsKept;
        // the frame's values (handed over when they changed)
        ChainParams[] prm;
        ChainRootValues[] roots;
        // the strands and their neighbours
        List<ChainStrand> strands = new List<ChainStrand>();
        /// <summary>The part's strands (spec 7.1), in leaf order.</summary>
        public IReadOnlyList<ChainStrand> Strands => strands;
        /// <summary>The neighbours in use (the rule's, or a definition's) and the rule's own.</summary>
        public ChainNeighbourSet Neighbours { get; private set; }
        public ChainNeighbourSet RuleNeighbours { get; private set; }
        /// <summary>The lateral constraints the kernel keeps (rest distance at least 0.02).</summary>
        public int LateralPairs => State?.Pairs.Length ?? 0;

        // findings of the build (spec 5.3): ids with an optional count / name
        public readonly List<string> Findings = new List<string>();
        /// <summary>Particles on a zero-length segment (spec 6.8), branching bones, chains made for AnimatePhysics, painted roots whose arrays do not fit.</summary>
        public int Degenerate { get; private set; }
        public int Branching { get; private set; }
        public int UpdateModeChains { get; private set; }
        public readonly List<string> PaintMismatch = new List<string>();
        /// <summary>(K5, hair.riding) Simulated particles whose rest segment is under their radius: they sit on their parent's target and take no
        /// contacts (the kernel's riding rule); and those under the garments' contact distance (no garment contacts; the riding ones included).
        /// Refreshed on a build and when the values change.</summary>
        public int Riding { get; private set; }
        public int ShortSegments { get; private set; }

        // the HS2 chains' colliders that are not the body's (inside a hair, clothes or accessory object: an accessory's of an earlier slot, a
        // part's own), as the HS2 chain's list gives them (spec 8.3); the 21 body colliders are the skinned field's now
        readonly List<global::DynamicBoneCollider> ownColliders = new List<global::DynamicBoneCollider>();
        /// <summary>The transforms of the instance's chain particles (a garment weighted to one of them is the chain's own, spec 8.2).</summary>
        public readonly HashSet<Transform> BoneSet = new HashSet<Transform>();

        /// <summary>The largest contact radius of the instance's particles (the garments' reach).</summary>
        public float MaxRadius()
        {
            float m = ChainSettings.Defaults.MinRadius;
            if (prm == null) return m;
            for (int k = 0; k < prm.Length; k++)
            {
                if (parent[k] < 0) continue;
                float os = roots != null && chainOf[k] < roots.Length ? roots[chainOf[k]].ObjScale : 1f;
                m = Mathf.Max(m, prm[k].Radius * os * Mathf.Max(0f, prm[k].RadiusScale));
            }
            return m;
        }

        /// <summary>The DynamicBoneColliders of parts the instance's chains meet (spec 8.3).</summary>
        public IReadOnlyList<global::DynamicBoneCollider> OwnColliders => ownColliders;

        // scratch of the port's best fit (persistent, grown when a bone has more children)
        NativeArray<float3> portCur, portWant;
        NativeArray<float> portW;

        public ChainInstance(ClothChara owner, string part)
        {
            Owner = owner;
            Part = part;
        }

        // ------------------------------------------------------------ the hooks (spec 10.5, 10.6)

        /// <summary>
        /// Beside every DynamicBoneStage.ResetBeforeUpdate (an Animator bind, a revive's pre-reset, a correction taking its base): every bone the
        /// character's chain instances wrote back to its start pose now. Nothing for a character without one.
        /// </summary>
        public static void RestoreFor(GameObject charaRoot) => ClothChara.Of(charaRoot)?.RestoreChainsNow(false);

        /// <summary>Before a DynBone flush captures the chains' start pose: the bones back to it, and the instances re-take their chains.</summary>
        public static void BeforeDynBoneRebuild(GameObject charaRoot) => ClothChara.Of(charaRoot)?.RestoreChainsNow(true);

        // ------------------------------------------------------------ build

        /// <summary>
        /// Takes the part's chains (switched to the foundation; their start pose restored first, so a part switched on while the hair swings takes the
        /// same rests as a rebuild or a load) and builds the particles, the strands and their neighbours (the entry's definition, which hair.use copies
        /// from the garment store's section 7, or the rule).
        /// </summary>
        public void Build(IList<DynamicBoneChain> chains, ClothChainEntry e)
        {
            RetakePending = false;
            Release(false);
            foreach (var c in chains) if (c != null && c.ParticleCount > 0 && c.Root) Chains.Add(c);
            foreach (var c in Chains) c.Foundation = true;
            foreach (var c in Chains) c.RestorePose(keepHeld: true);
            Entry = e;
            Values = ClothValues.Chain(e?.Values, null, Part);
            FindOwnColliders();
            Rebuild(e);
        }

        /// <summary>The chains' collider lists (DynamicBoneSetup gave them: the body's, plus those of accessories of earlier slots) without the body's own.</summary>
        void FindOwnColliders()
        {
            ownColliders.Clear();
            var ctx = Owner?.R?.Context;
            if (ctx == null) return;
            var parts = new HashSet<Transform>();
            if (ctx.Hair != null) foreach (var g in ctx.Hair) if (g) parts.Add(g.transform);
            if (ctx.Clothes != null) foreach (var g in ctx.Clothes) if (g) parts.Add(g.transform);
            if (ctx.Accessories != null) foreach (var a in ctx.Accessories) if (a != null && a.Object) parts.Add(a.Object.transform);
            var seen = new HashSet<global::DynamicBoneCollider>();
            foreach (var c in Chains)
            {
                var list = c.Source ? c.Source.m_Colliders : null;
                if (list == null) continue;
                foreach (var m in list)
                {
                    if (!(m is global::DynamicBoneCollider dc) || !dc || !seen.Add(dc)) continue;
                    bool inPart = false;
                    for (var t = dc.transform; t && !inPart; t = t.parent) inPart = parts.Contains(t);
                    if (inPart) ownColliders.Add(dc);
                }
            }
        }

        /// <summary>The own colliders where they stand, into the collision set (an Inside bound keeps particles in); disabled or inactive ones are left out.</summary>
        public void AddOwnColliders(ChainCollision c)
        {
            foreach (var dc in ownColliders)
            {
                if (!dc || !dc.enabled || !dc.gameObject.activeInHierarchy) continue;
                var s = DynamicBoneColliders.FromCollider(dc, false);
                if (s.Kind == ColliderShapeKind.Sphere) c.AddShape(ClothShape.MakeSphere(s.A, s.Radius, ClothValues.DefaultStaticFriction, ClothValues.DefaultKineticFriction), s.Inside);
                else if (s.Kind == ColliderShapeKind.Capsule) c.AddShape(ClothShape.MakeCapsule(s.A, s.B, s.Radius, ClothValues.DefaultStaticFriction, ClothValues.DefaultKineticFriction), s.Inside);
            }
        }

        /// <summary>The chains taken again after a DynBone flush: their start pose (captured anew), particles and neighbours, whatever the values' text.</summary>
        public void Retake(ClothChainEntry e)
        {
            var l = new List<DynamicBoneChain>(Chains);
            Build(l, e ?? Entry);
            Retakes++;
        }

        /// <summary>A new entry for the same chains: the values and the paint take effect in the next step (no reset); new neighbours rebuild the pairs.</summary>
        public void ApplyEntry(ClothChainEntry e)
        {
            bool neighboursChanged = !SameNeighbours(e?.Neighbours, Entry?.Neighbours) || Values.LateralReach != ClothValues.Chain(e?.Values, null, Part).LateralReach;
            Entry = e;
            Values = ClothValues.Chain(e?.Values, null, Part);
            ApplyPaintFindings();
            if (State == null) return;
            if (neighboursChanged) SetNeighbours(e?.Neighbours);
            State.Wake();
        }

        /// <summary>The values of an entry (7.1's form, kept for its readers): <paramref name="rebuild"/> rebuilds the particles from the bones as they stand now.</summary>
        public void ApplyValues(ClothChainEntry e, bool rebuild = false)
        {
            if (!rebuild) { ApplyEntry(e); return; }
            Entry = e;
            Values = ClothValues.Chain(e?.Values, null, Part);
            Rebuild(e);
        }

        static bool SameNeighbours(ClothChainNeighbours a, ClothChainNeighbours b) => a == null ? b == null : b != null && a.SameAs(b);

        void Rebuild(ClothChainEntry e)
        {
            DisposeSim();
            Findings.Clear();
            PaintMismatch.Clear();
            Degenerate = Branching = UpdateModeChains = 0;
            var lt = new List<Transform>();
            var lp = new List<int>();
            var lc = new List<int>();
            var ll = new List<int>();
            var ltip = new List<Vector3>();
            for (int ci = 0; ci < Chains.Count; ci++)
            {
                var c = Chains[ci];
                int n = c.ParticleCount;
                int b = lt.Count;
                for (int i = 0; i < n; i++)
                {
                    int pp = c.Parent(i);
                    lt.Add(c.ParticleTransform(i));
                    lp.Add(pp >= 0 ? b + pp : -1);   // a notRoll's child keeps its parent particle (spec 6.8, IN5)
                    lc.Add(ci);
                    ll.Add(i);
                    ltip.Add(c.ParticleTransform(i) == null ? c.EndOffset(i) : Vector3.zero);
                }
                if (c.Source && c.Source.m_UpdateMode == 1) UpdateModeChains++;
            }
            int count = lt.Count;
            tr = lt.ToArray(); parent = lp.ToArray(); chainOf = lc.ToArray(); local = ll.ToArray(); tipOffset = ltip.ToArray();
            BoneSet.Clear();
            foreach (var t in tr) if (t) BoneSet.Add(t);
            write = new bool[count]; portWritten = new bool[count];
            var nk = new int[count];
            for (int k = 0; k < count; k++) if (parent[k] >= 0) nk[parent[k]]++;
            kidStart = new int[count + 1];
            for (int k = 0; k < count; k++) kidStart[k + 1] = kidStart[k] + nk[k];
            kids = new int[kidStart[count]];
            var fill = new int[count];
            for (int k = 0; k < count; k++) { int p = parent[k]; if (p >= 0) kids[kidStart[p] + fill[p]++] = k; }
            for (int k = 0; k < count; k++)
            {
                // K9 V4 (the lead's 01:5x): a root is turned too when its bone has one child particle and at most one child transform (HS2
                // DynamicBone's rule); a two-particle chain otherwise draws its tip at the animated place
                write[k] = tr[k] != null && nk[k] > 0 && (parent[k] >= 0 || (nk[k] == 1 && tr[k].childCount <= 1));
                if (write[k] && nk[k] > 1) Branching++;
            }
            int nc = Chains.Count;
            buildRoot = new Quaternion[nc]; far = new bool[nc]; mode = new byte[nc];
            for (int ci = 0; ci < nc; ci++) buildRoot[ci] = OwnBuildRotationForTests && Chains[ci].Root ? Chains[ci].Root.rotation : Chains[ci].BuildRootRotation;
            prm = new ChainParams[count];
            roots = new ChainRootValues[nc];
            Active = false;
            if (count == 0) return;
            var pos = new NativeArray<float3>(count, Allocator.TempJob);
            var np = new NativeArray<int>(parent, Allocator.TempJob);   // BuildChain copies it
            try
            {
                for (int k = 0; k < count; k++) pos[k] = AnimatedPosition(k);
                Sim = new ClothSim(ClothGraph.BuildChain(np, pos));
            }
            finally { pos.Dispose(); np.Dispose(); }
            State = new ChainState(parent, Sim.State);
            Collision = new ChainCollision();
            ReadPose();
            // zero-length segments at the start pose (spec 6.8)
            for (int k = 0; k < count; k++)
                if (parent[k] >= 0 && math.distance(State.A[k], State.A[parent[k]]) < 1e-4f) Degenerate++;
            // the strands at the start pose in the character's root frame, the rule's neighbours, the entry's or the store's definition
            var root = RootFrame();
            var xs = new double[count]; var ys = new double[count]; var zs = new double[count];
            var names = new string[count];
            for (int k = 0; k < count; k++)
            {
                Vector3 p = root != null ? root.InverseTransformPoint((Vector3)State.A[k]) : (Vector3)State.A[k];
                xs[k] = p.x; ys[k] = p.y; zs[k] = p.z;
                names[k] = tr[k] ? tr[k].name : null;
            }
            strands = ChainNeighbours.Strands(parent, names, xs, ys, zs);
            SetNeighbours(e?.Neighbours);
            UpdateValues(true);
            State.Reset();
            ApplyPaintFindings();
            if (Degenerate > 0) Findings.Add(ChainFindings.Degenerate);
            if (Branching > 0) Findings.Add(ChainFindings.Tree);
            if (UpdateModeChains > 0) Findings.Add(ChainFindings.UpdateMode);
            UpdateShortSegments();
        }

        /// <summary>The short-segment counts and the finding hair.riding from the kernel's rule on the animated pose and the values now.</summary>
        void UpdateShortSegments()
        {
            Findings.Remove(ChainFindings.Riding);
            if (State == null) { Riding = ShortSegments = 0; return; }
            ShortSegments = ChainSolver.ShortSegments(State, ChainSettings.Defaults, out int riding);
            Riding = riding;
            if (Riding > 0) Findings.Add(ChainFindings.Riding);
        }

        void ApplyPaintFindings()
        {
            Findings.Remove(ChainFindings.PaintMismatch);
            PaintMismatch.Clear();
            if (Entry?.Paint == null) return;
            foreach (var kv in Entry.Paint)
            {
                var p = kv.Value;
                if (p == null) continue;
                foreach (var c in Chains)
                {
                    if (c.RootName != kv.Key) continue;
                    if ((p.Shape != null && p.Shape.Length != c.ParticleCount) || (p.Angle != null && p.Angle.Length != c.ParticleCount)) { PaintMismatch.Add(kv.Key); break; }
                }
            }
            if (PaintMismatch.Count > 0) Findings.Add(ChainFindings.PaintMismatch);
        }

        /// <summary>The neighbours from the entry's definition or the rule (the part's lateralReach), handed to the kernel.</summary>
        void SetNeighbours(ClothChainNeighbours def)
        {
            RuleNeighbours = ChainNeighbours.Rule(strands, Values.LateralReach);
            Neighbours = def != null ? ChainNeighbours.Defined(strands, def.Rings, def.Pairs, def.None, RuleNeighbours.Rule) : RuleNeighbours;
            Findings.Remove(ChainFindings.NoNeighbours);
            if (Neighbours.Rule == ChainNeighbourRule.None && def == null) Findings.Add(ChainFindings.NoNeighbours);
            if (State == null) return;
            var l = new List<int2>(Neighbours.Constraints.Count);
            foreach (var c in Neighbours.Constraints) l.Add(new int2(c.A, c.B));
            // the rest distance is the start pose's: the pairs' filter reads A, which holds the frame's pose; the rule's own filter used the start pose
            State.SetPairs(l, 0f);
        }

        /// <summary>The neighbours edited (a pair added or removed, or back to the rule): the definition the instance would save (null: the rule's).</summary>
        public ClothChainNeighbours EditedNeighbours(string a, string b, bool add)
        {
            if (Neighbours == null) return null;
            var d = new ClothChainNeighbours { Pairs = ChainNeighbours.Edited(Neighbours, strands, a, b, add) };
            var rule = RuleNeighbours != null ? ChainNeighbours.PairNames(RuleNeighbours, strands) : new List<string[]>();
            return SamePairs(d.Pairs, rule) ? null : d;
        }

        static bool SamePairs(List<string[]> a, List<string[]> b)
        {
            if (a.Count != b.Count) return false;
            var s = new HashSet<string>(StringComparer.Ordinal);
            foreach (var p in a) s.Add(Key(p[0], p[1]));
            foreach (var p in b) if (!s.Contains(Key(p[0], p[1]))) return false;
            return true;
        }

        static string Key(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? a + "\n" + b : b + "\n" + a;

        Transform RootFrame() => Owner?.R?.Root ? Owner.R.Root.transform : null;

        // ------------------------------------------------------------ the frame

        Vector3 AnimatedPosition(int k)
        {
            if (tr[k]) return tr[k].position;
            int p = parent[k];
            return p >= 0 && tr[p] ? tr[p].TransformPoint(tipOffset[k]) : Vector3.zero;
        }

        /// <summary>The frame's animated pose into the kernel's inputs: positions, rotations (a tip takes its parent bone's), the owners' positions.</summary>
        public void ReadPose()
        {
            if (State == null) return;
            var a = State.A;
            var rot = State.Rot;
            for (int k = 0; k < tr.Length; k++)
            {
                var t = tr[k];
                if (t)
                {
                    t.GetPositionAndRotation(out var p, out var q);
                    a[k] = p;
                    rot[k] = q;
                }
                else
                {
                    int p = parent[k];
                    var pt = p >= 0 ? tr[p] : null;
                    a[k] = pt ? pt.TransformPoint(tipOffset[k]) : Vector3.zero;
                    rot[k] = pt ? pt.rotation : Quaternion.identity;
                }
            }
            for (int ci = 0; ci < Chains.Count; ci++)
            {
                var o = Chains[ci].Owner;
                State.Owner[ci] = o ? (float3)o.position : float3.zero;
            }
        }

        /// <summary>
        /// The per-particle and per-chain values of the frame (the jiggle values, the weight, the live values, the paint, the modes); handed to the
        /// kernel when one changed (<paramref name="force"/>: always). A chain whose mode leaves "held" re-starts at its bones.
        /// </summary>
        public void UpdateValues(bool force = false)
        {
            if (State == null) return;
            bool changed = force;
            var v = Values;
            var db = Owner?.R != null && Owner.R.Motion ? Owner.R.Motion.Get<DynamicBoneStage>() : null;
            Camera cam = null;
            bool camRead = false;
            for (int ci = 0; ci < Chains.Count; ci++)
            {
                var c = Chains[ci];
                var src = c.Source;
                // the mode: following its pose (weight 0, switched off), held (distant-disabled, spec 6.8), else simulated
                byte m = ChainModes.Simulate;
                if (c.Weight <= 0f || !ChainWanted(c, db)) m = ChainModes.Follow;
                else if (src && src.m_DistantDisable != 0 && (db == null || db.Options.DistantDisable))
                {
                    Transform rt = src.m_ReferenceObject;
                    if (!rt)
                    {
                        if (!camRead) { cam = Camera.main; camRead = true; }
                        rt = cam ? cam.transform : null;
                    }
                    if (rt)
                    {
                        float d = src.m_DistanceToObject;
                        bool f = (rt.position - c.Owner.position).sqrMagnitude > d * d;
                        if (far[ci] && !f) ResetChain(ci);   // back near: a jump reset of that chain
                        far[ci] = f;
                    }
                    if (far[ci]) m = ChainModes.Hold;
                }
                var o = c.Override;
                Vector3 g = o != null && o.Gravity.HasValue ? o.Gravity.Value : src ? src.m_Gravity : Vector3.zero;
                Vector3 f2 = o != null && o.Force.HasValue ? o.Force.Value : src ? src.m_Force : Vector3.zero;
                var rv = ChainRootValues.Of(g, f2, Quaternion.Inverse(buildRoot[ci]) * g, c.Owner ? Mathf.Abs(c.Owner.lossyScale.x) : 1f);
                rv.Mode = m;
                if (!Same(roots[ci], rv) || mode[ci] != m) { roots[ci] = rv; changed = true; }
                mode[ci] = m;
            }
            var paint = Entry?.Paint;
            ClothPaintedChain pcn = null;
            int pcChain = -1;
            for (int k = 0; k < tr.Length; k++)
            {
                int ci = chainOf[k], i = local[k];
                var c = Chains[ci];
                if (ci != pcChain)
                {
                    pcChain = ci;
                    pcn = paint != null && paint.TryGetValue(c.RootName, out var pp) ? pp : null;
                    if (pcn != null && ((pcn.Shape != null && pcn.Shape.Length != c.ParticleCount) || (pcn.Angle != null && pcn.Angle.Length != c.ParticleCount))) pcn = null;
                }
                float shapePct = pcn?.Shape != null ? pcn.Shape[i] : ClothPaintedChain.UnpaintedShape;
                int angle = pcn?.Angle != null ? pcn.Angle[i] : ClothPaintedChain.UnpaintedAngle;
                var x = new ChainParams
                {
                    Damping = c.Damping(i), Elasticity = c.Elasticity(i), Stiffness = c.Stiffness(i), Inert = c.Inert(i), Radius = c.Radius(i),
                    Weight = Mathf.Clamp01(c.Weight),
                    Shape = v.Shape * shapePct / 100f,
                    Angle = v.Angle,
                    AngleSet = angle >= 0 ? Mathf.Min(angle, 180) * Mathf.Deg2Rad : -1f,
                    DampingScale = v.Damping, InertiaScale = v.Inertia, GravityScale = v.Gravity, RadiusScale = v.Radius,
                };
                if (!Same(prm[k], x)) { prm[k] = x; changed = true; }
            }
            if (!changed) return;
            for (int k = 0; k < tr.Length; k++) State.Params[k] = prm[k];
            for (int ci = 0; ci < roots.Length; ci++) State.Roots[ci] = roots[ci];
            State.ValuesChanged();
            State.Wake();
            UpdateShortSegments();
        }

        static bool Same(in ChainParams a, in ChainParams b) =>
            a.Damping == b.Damping && a.Elasticity == b.Elasticity && a.Stiffness == b.Stiffness && a.Inert == b.Inert && a.Radius == b.Radius && a.Weight == b.Weight &&
            a.Shape == b.Shape && a.Angle == b.Angle && a.AngleSet == b.AngleSet && a.DampingScale == b.DampingScale && a.InertiaScale == b.InertiaScale &&
            a.GravityScale == b.GravityScale && a.RadiusScale == b.RadiusScale;

        static bool Same(in ChainRootValues a, in ChainRootValues b) =>
            a.Gravity.Equals(b.Gravity) && a.Force.Equals(b.Force) && a.LocalGravity.Equals(b.LocalGravity) && a.ObjScale == b.ObjScale && a.Mode == b.Mode;

        /// <summary>The chain's own switches as DynamicBoneStage.WantActive reads them, without the foundation's (a chain switched off follows its pose).</summary>
        static bool ChainWanted(DynamicBoneChain c, DynamicBoneStage st)
        {
            if (st == null) return true;
            if (!st.Enabled || !c.Enabled || c.NoShake || c.ParticleCount == 0) return false;
            if (c.Source == null || !c.Source.enabled || !c.Source.gameObject.activeInHierarchy) return false;
            switch (c.Category)
            {
                case DynamicBoneCategory.Hair: return !st.HairFkActive;
                case DynamicBoneCategory.Clothes: return st.ClothesEnabled && !(c.IsSkirt && st.SkirtFkActive);
                case DynamicBoneCategory.Accessory: return st.AccessoriesEnabled;
                default: return st.OtherEnabled;
            }
        }

        void ResetChain(int ci)
        {
            int s = State.ChainRange(ci, out int e);
            for (int i = s; i < e; i++) { State.X[i] = State.A[i]; State.XOut[i] = State.A[i]; State.P[i] = State.A[i]; State.V[i] = float3.zero; }
        }

        /// <summary>The FK groups and the switches as DynamicBoneStage.WantActive reads them, without the foundation's own switch: any chain wanted.</summary>
        public bool Wanted(DynamicBoneStage st)
        {
            if (st == null || !st.Enabled || State == null || ShowGame) return false;
            foreach (var c in Chains) if (ChainWanted(c, st)) return true;
            return false;
        }

        /// <summary>Switches the instance on (a jump reset: particles at the bones) or off (bones back to their start pose).</summary>
        public void SetActive(bool on)
        {
            if (on == Active) return;
            Active = on;
            if (on) JumpReset();
            else Restore();
        }

        /// <summary>The jump reset (spec 10.4): particles at the animated pose now, no velocity, awake.</summary>
        public void JumpReset()
        {
            if (State == null) return;
            ReadPose();
            UpdateValues();
            State.Reset();
            for (int ci = 0; ci < far.Length; ci++) far[ci] = false;
            JumpResets++;
        }

        /// <summary>Tests only (the gravity check's control): the rest cancellation against the root's rotation at this instance's build instead of the
        /// chain's (HS2's) build. Never set by the product.</summary>
        public static bool OwnBuildRotationForTests;

        /// <summary>Tests only (IM2's second column, the lead's ruling of 13:29): map (damping, elasticity) by spec 11.1's continuous fit instead of the
        /// product's exact substep fit. Never set by the product.</summary>
        public static bool ContinuousFitForTests;

        /// <summary>Tests only (IM5's control): the kernel's chain kinds turned off (ChainSettings.KindsOff). Never set by the product.</summary>
        public static int KindsOffForTests;

        /// <summary>Tests only (IJ4's control, "the rule off"): the kernel's carry rule off (ChainSettings.CarryRule). Never set by the product.</summary>
        public static bool CarryRuleOffForTests;

        /// <summary>
        /// A frame of an instance without a character (the benches: IM2, IM7, the gravity check): the pose read, the values, one kernel frame of
        /// <paramref name="substeps"/> against the instance's own collision set (empty unless the caller filled it), the port. Returns the kernel's stats.
        /// </summary>
        public ChainStepStats StepAlone(int substeps, ClothSceneValues sv, float time)
        {
            if (State == null) return default;
            Restore();   // the -97 restore of a character's frame: the animated pose is read without the last port's writes
            if (!Active) { Active = true; JumpReset(); }
            ReadPose();
            UpdateValues();
            MeasureRoots(out float move, out float turn);
            var st = ChainSolver.Step(State, Settings(sv), Collision, null, substeps, time);
            AfterStep(move, turn, time);
            WriteBones();
            return st;
        }

        /// <summary>The settings of a frame: the part's values over the scene's.</summary>
        public ChainSettings Settings(ClothSceneValues sv)
        {
            var s = ChainSettings.Defaults;
            s.Substeps = Math.Max(1, sv.Substeps);
            s.StepDt = 1f / 60f;
            s.JumpDistance = sv.JumpDistance;
            var v = Values;
            s.Sag = v.Sag;
            s.WindResponse = v.WindResponse;
            s.MaxSpeed = v.MaxSpeed;
            s.Lateral = v.Lateral;
            s.LateralBand = v.LateralBand;
            // the lateral solve: the kernel's product form (K2), Gauss-Seidel over the pairs in ChainNeighbours' order inside the one job (the lead's ruling of 15:10)
            s.CollideBody = v.CollideBody;
            s.CollideClothes = v.CollideClothes;
            s.StaticFriction = ClothValues.DefaultStaticFriction;
            s.KineticFriction = ClothValues.DefaultKineticFriction;
            s.ContinuousFit = ContinuousFitForTests;
            s.KindsOff = KindsOffForTests;
            if (CarryRuleOffForTests) s.CarryRule = false;
            return s;
        }

        /// <summary>The carry rule's moves of the frame about to be stepped (before the step: the kernel's A0 is the last frame's pose).</summary>
        internal void MeasureRoots(out float move, out float turn)
        {
            move = turn = 0f;
            if (State == null) return;
            for (int ci = 0; ci < Chains.Count; ci++)
            {
                int r = State.ChainStart[ci];
                move = Mathf.Max(move, math.distance(State.A[r], State.A0[r]));
                quaternion d = math.mul(State.Rot[r], math.conjugate(State.Rot0[r]));
                turn = Mathf.Max(turn, math.degrees(2f * math.atan2(math.length(d.value.xyz), math.abs(d.value.w))));
            }
        }

        /// <summary>After a stepped frame: the carry counter (frames with a carry) and the last carry.</summary>
        internal void AfterStep(float move, float turn, double time)
        {
            if (State == null || State.CarriedLastFrame <= 0) return;
            Carries++;
            LastCarry = new ChainCarry { Move = move, Turn = turn, Time = time };
        }

        /// <summary>(hair.compare) Shows the part's HS2 chains (<paramref name="game"/>) or the new physics again; neither saved nor an edit.</summary>
        public void SetShowGame(bool game, DynamicBoneStage db)
        {
            if (game == ShowGame) return;
            ShowGame = game;
            if (game)
            {
                Restore();
                Active = false;
                // the HS2 chains restart at the start pose (spec 18.2, the lead's ruling of 16:5x), as on a hand-back
                foreach (var c in Chains) { c.Foundation = false; if (c.Root) c.ResetAll(); if (db != null) c.SetActive(db.WantActive(c)); }
            }
            else
            {
                foreach (var c in Chains) { c.Foundation = true; c.SetActive(false); }
            }
        }

        // ------------------------------------------------------------ the bone port (spec 6.9)

        /// <summary>
        /// Every written bone's local rotation from the particles, parents first (roots and positions never written): from the bone's local rotation as it
        /// stands now, the turn of its children's animated directions to their particles', read in the parent's local space. One child: the shortest
        /// turn (twist kept); two or more: the best-fit rotation (the kernel's ChainMath.BestFit). A chain that follows its pose is not written.
        /// </summary>
        public void WriteBones()
        {
            if (State == null || !Active) return;
            var x = State.XOut;   // the kernel's output of the frame (K3, V1o: one more length pass and the contacts on a copy)
            for (int k = 0; k < tr.Length; k++)
            {
                portWritten[k] = false;
                if (!write[k] || mode[chainOf[k]] == ChainModes.Follow) continue;
                var t = tr[k];
                if (!t) continue;
                var p = t.parent;
                if (!p) continue;
                var baseRot = t.localRotation;
                Vector3 bp = t.position;
                int n = kidStart[k + 1] - kidStart[k];
                if (n == 1)
                {
                    int c = kids[kidStart[k]];
                    Vector3 cur = ChildPosition(c) - bp;
                    Vector3 want = (Vector3)x[c] - bp;   // K9 (the lead's 00:5x): aimed from the drawn position, so an offset above does not carry down
                    Vector3 curL = p.InverseTransformVector(cur), wantL = p.InverseTransformVector(want);
                    if (curL.sqrMagnitude < 1e-20f || wantL.sqrMagnitude < 1e-20f) continue;
                    t.localRotation = Quaternion.FromToRotation(curL, wantL) * baseRot;
                    portWritten[k] = true;
                    continue;
                }
                if (!portCur.IsCreated || portCur.Length < n)
                {
                    DisposePort();
                    int cap = Math.Max(4, n);
                    portCur = new NativeArray<float3>(cap, Allocator.Persistent);
                    portWant = new NativeArray<float3>(cap, Allocator.Persistent);
                    portW = new NativeArray<float>(cap, Allocator.Persistent);
                }
                int m = 0;
                for (int j = kidStart[k]; j < kidStart[k + 1]; j++)
                {
                    int c = kids[j];
                    Vector3 curL = p.InverseTransformVector(ChildPosition(c) - bp), wantL = p.InverseTransformVector((Vector3)x[c] - bp);
                    if (curL.sqrMagnitude < 1e-20f || wantL.sqrMagnitude < 1e-20f) continue;
                    portCur[m] = curL; portWant[m] = wantL;
                    portW[m] = math.distance(State.A[c], State.A[k]);   // the segment's length l_c (spec 6.9's weight)
                    m++;
                }
                if (m == 0) continue;
                quaternion start = Quaternion.FromToRotation(portCur[0], portWant[0]);
                Quaternion r = ChainMath.BestFit(portCur, portWant, portW, m, start);
                t.localRotation = r * baseRot;
                portWritten[k] = true;
            }
            wrote = true;
        }

        /// <summary>A child particle's animated world position as its bones stand now (through skipped bones; a tip at its offset).</summary>
        Vector3 ChildPosition(int c)
        {
            if (tr[c]) return tr[c].position;
            int p = parent[c];
            return tr[p].TransformPoint(tipOffset[c]);
        }

        /// <summary>The restore at -97 (and the hooks): every bone the port wrote back to its chain's captured start-pose local rotation.</summary>
        public void Restore()
        {
            if (!wrote || tr == null) return;
            for (int k = 0; k < tr.Length; k++)
                if (write[k] && tr[k]) tr[k].localRotation = Chains[chainOf[k]].RestLocalRotation(local[k]);
            wrote = false;
        }

        // ------------------------------------------------------------ reads (tests, commands)

        /// <summary>The direction of chain bone <paramref name="k"/> (world, to its first child) and of its particle segment, for the port's check.</summary>
        public bool Segment(int k, out Vector3 bone, out Vector3 particles, out bool written)
        {
            bone = particles = Vector3.zero;
            written = false;
            if (State == null || k < 0 || k >= tr.Length || !tr[k] || kidStart[k + 1] == kidStart[k]) return false;
            int c = kids[kidStart[k]];
            bone = ChildPosition(c) - tr[k].position;
            particles = (Vector3)(State.XOut[c] - State.XOut[k]);
            written = write[k] && portWritten[k];
            return true;
        }

        public int BoneCount => tr?.Length ?? 0;
        public Transform Bone(int k) => tr[k];
        public bool IsRoot(int k) => parent[k] < 0;
        public int ParentOf(int k) => parent[k];
        public int ChildCount(int k) => kidStart[k + 1] - kidStart[k];
        public int ChildOf(int k, int j) => kids[kidStart[k] + j];
        public int ChainOf(int k) => chainOf[k];
        public int LocalIndex(int k) => local[k];
        public byte ModeOf(int chain) => mode[chain];
        /// <summary>The bone was turned by the port in the last write.</summary>
        public bool PortWritten(int k) => portWritten[k];

        /// <summary>The particles' world positions as last solved (hair.state, ICloth.ReadChain); returns the count.</summary>
        public int ReadPositions(Vector3[] into)
        {
            if (State == null) return 0;
            int n = Math.Min(into?.Length ?? 0, State.Count);
            for (int k = 0; k < n; k++) into[k] = State.XOut[k];
            return State.Count;
        }

        /// <summary>A particle a paint reaches: its chain's root name, its index in that chain's build order (the paint arrays' index), the instance's index.</summary>
        public struct PaintTarget
        {
            public string Root;
            public int Chain, Index, Particle;
            public float Distance;
        }

        /// <summary>
        /// (spec 12, hair.paint) The particles within <paramref name="radius"/> of <paramref name="at"/> (their positions as last solved; a chain's root is never
        /// painted), in index order; the paint arrays' length of a root is <see cref="ParticleCountOf"/>.
        /// </summary>
        public List<PaintTarget> ParticlesNear(Vector3 at, float radius)
        {
            var l = new List<PaintTarget>();
            if (State == null) return l;
            for (int k = 0; k < State.Count; k++)
            {
                if (parent[k] < 0) continue;
                float d = math.distance(State.XOut[k], (float3)at);
                if (d <= radius) l.Add(new PaintTarget { Root = Chains[chainOf[k]].RootName, Chain = chainOf[k], Index = local[k], Particle = k, Distance = d });
            }
            return l;
        }

        /// <summary>The particles along a ray within <paramref name="radius"/> of its closest approach to the part's chain polylines (the tool's brush,
        /// spec 12): the closest approach found over the segments, then <see cref="ParticlesNear"/> around it. False when the ray passes no segment
        /// within the radius.</summary>
        public bool BrushPoint(Ray ray, float radius, out Vector3 at)
        {
            at = default;
            if (State == null) return false;
            float best = float.MaxValue;
            for (int k = 0; k < State.Count; k++)
            {
                int j = parent[k];
                if (j < 0) continue;
                Vector3 a = State.XOut[j], b = State.XOut[k];
                ClosestRaySegment(ray, a, b, out var onRay, out var onSeg);
                float d = Vector3.Distance(onRay, onSeg);
                if (d < best) { best = d; at = onSeg; }
            }
            return best <= radius;
        }

        static void ClosestRaySegment(Ray ray, Vector3 a, Vector3 b, out Vector3 onRay, out Vector3 onSeg)
        {
            Vector3 d1 = ray.direction, d2 = b - a, r = ray.origin - a;
            float aa = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r);
            float s, t;
            if (e <= 1e-12f) { s = Mathf.Max(0f, -Vector3.Dot(d1, r) / aa); t = 0f; }
            else
            {
                float c = Vector3.Dot(d1, r), bb = Vector3.Dot(d1, d2), den = aa * e - bb * bb;
                s = den > 1e-12f ? Mathf.Max(0f, (bb * f - c * e) / den) : 0f;
                t = Mathf.Clamp01((bb * s + f) / e);
                s = Mathf.Max(0f, (bb * t - c) / aa);
            }
            onRay = ray.origin + d1 * s;
            onSeg = a + d2 * t;
        }

        /// <summary>The particle count of the chain(s) with that root name (the paint arrays' length); 0 when no chain of the part has it.</summary>
        public int ParticleCountOf(string root)
        {
            foreach (var c in Chains) if (c.RootName == root) return c.ParticleCount;
            return 0;
        }

        /// <summary>
        /// (C's contract 3.7) The movable angle of particle <paramref name="particle"/> in degrees as the part's values map it, before the paint:
        /// theta = 2 asin(clamp01(1 - s')), s' = lerp(1, s, w), times the part's `angle`, at most 180 (180: no cone). A root reads 180.
        /// </summary>
        public float MappedAngle(int particle)
        {
            if (State == null || particle < 0 || particle >= parent.Length || parent[particle] < 0) return 180f;
            var c = Chains[chainOf[particle]];
            float s = Mathf.Clamp01(c.Stiffness(local[particle])), w = Mathf.Clamp01(c.Weight);
            float sp = 1f + (s - 1f) * w;
            float theta = 2f * Mathf.Asin(Mathf.Clamp01(1f - sp)) * Mathf.Rad2Deg * Mathf.Max(0f, Values.Angle);
            return Mathf.Min(180f, theta);
        }

        /// <summary>(R1) The body the instance collides with: "off" (collideBody false), else the character's ChainBody ("field", "fitted").</summary>
        public string BodyState => !Values.CollideBody ? "off" : Owner?.ChainBody ?? "off";

        /// <summary>(R1) The garments the instance meets now (collideClothes false: 0).</summary>
        public int Garments
        {
            get
            {
                if (!Values.CollideClothes || Owner?.Surfaces == null) return 0;
                ulong m = Owner.Surfaces.MaskFor(this, BoneSet);
                int n = 0;
                for (; m != 0; m &= m - 1) n++;
                return n;
            }
        }

        /// <summary>The particles left inside a garment in the last substep (the lead's ruling 4), in index order.</summary>
        public List<int> InsideGarmentParticles()
        {
            var l = new List<int>();
            if (State == null) return l;
            for (int k = 0; k < State.Count; k++) if ((State.ChainFlags[k] & ChainState.FlagInsideGarment) != 0) l.Add(k);
            return l;
        }

        public bool Asleep => State != null && State.Asleep;

        public long Bytes => (Sim?.Bytes ?? 0) + (State?.Bytes ?? 0);

        void DisposePort()
        {
            if (portCur.IsCreated) portCur.Dispose();
            if (portWant.IsCreated) portWant.Dispose();
            if (portW.IsCreated) portW.Dispose();
        }

        void DisposeSim()
        {
            Restore();
            DisposePort();
            State?.Dispose();
            State = null;
            Collision?.Dispose();
            Collision = null;
            Sim?.Dispose();
            Sim = null;
        }

        /// <summary>The chains back to DynamicBone. <paramref name="giveBack"/> (the instance goes: an undo of hair.use, «Game», hair.use off,
        /// hair.compare game): each HS2 chain restarts at the start pose with its own reset, as a jump does (spec 16.2, 18.2; IU2), so its
        /// particles from before the part went under hair physics are not written again.</summary>
        void Release(bool giveBack)
        {
            foreach (var c in Chains)
            {
                if (c == null) continue;
                c.Foundation = false;
                if (giveBack && c.Root) c.ResetAll();
            }
            Chains.Clear();
        }

        public void Dispose()
        {
            Restore();   // spec 16.2 (IU2): a dropped instance (an undo, a part off) leaves its bones at the start pose at once
            DisposeStepForTests?.Invoke(this, "restored");
            DisposeSim();
            Release(true);
            DisposeStepForTests?.Invoke(this, "released");
        }
    }
}
