// The cloth kernel's plain data: values of one solve, build options, flags, colliders, the floor patch and step statistics.
// World unit: 1 unit = 10 cm. Every float computation that feeds a solve runs in the Burst jobs of this assembly.
using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>The values one solve reads (the garment's and the scene's values mapped by the runtime; defaults as the
    /// cloth values' defaults).</summary>
    [Serializable]
    public struct ClothParams
    {
        /// <summary>Seconds of one step (one frame at 60 fps).</summary>
        public float StepDt;
        /// <summary>Substeps of one step (one constraint iteration each).</summary>
        public int Substeps;
        /// <summary>Gravity on y in units per second squared (before <see cref="GravityScale"/>).</summary>
        public float Gravity;
        public float GravityScale;
        /// <summary>Velocity damping per second.</summary>
        public float Damping;
        public float StretchCompliance;
        /// <summary>The stretch limit ε (a hard bound at (1 + ε) of the rest length, applied when the stretch is soft).</summary>
        public float StretchLimit;
        public float BendCompliance;
        public float AttachCompliance;
        public float SeamCompliance;
        /// <summary>Compliance of the distance between second neighbours of a chain.</summary>
        public float ChainBendCompliance;
        public float StaticFriction;
        public float KineticFriction;
        public float Thickness;
        /// <summary>The distance the anchors are moved out of a field or shape to.</summary>
        public float SkinOffset;
        /// <summary>The distance a contact keeps from a field (added to <see cref="SkinOffset"/>), a shape or the floor:
        /// half the thickness for cloth, the particle radius for chains.</summary>
        public float ContactOffset;
        public float LayerGap;
        /// <summary>How far behind a lower layer's triangle an outer particle is still pushed out (units).</summary>
        public float LayerDepth;
        /// <summary>Self-collision (off by default in 7.1 by the lead's ruling: on real garments it agitates the drape and costs
        /// 4-10 x a step; named finding EN2).</summary>
        public bool SelfCollision;
        /// <summary>Displacement over a substep below which a particle counts towards sleep.</summary>
        public float SleepMove;
        public int SleepSubsteps;
        /// <summary>An anchor, or a shape or field of the collision set, that moved more than this since its previous pose wakes
        /// the sleeping instance.</summary>
        public float WakeMove;
        /// <summary>The largest particle displacement over a step below which a step counts towards the settle criterion.</summary>
        public float SettleMove;
        public int SettleSteps;
        /// <summary>Contacts that resolve a penetration already present at the substep's start move the start position too
        /// (pre-stabilization, Macklin et al. 2014), so resolving it adds no velocity.</summary>
        public bool PreStabilize;
        /// <summary>The self-collision's averaged correction times this (successive over-relaxation over the Jacobi average,
        /// Macklin et al. 2014).</summary>
        public float SelfRelaxation;
        /// <summary>Relative body contact: a particle is pushed out of a body field only to min(the contact distance, the
        /// field at its skinned anchor), floored at minus the band (never further out than where the skin put it).</summary>
        public bool RelativeContact;
        /// <summary>The anchor-out rule: anchors moved out of the fields and shapes to <see cref="SkinOffset"/> before the max
        /// distance (off: a' = a).</summary>
        public bool AnchorOut;
        /// <summary>The self-collision hash's cell as a multiple of the mean edge (the result does not depend on it: every
        /// contact's triangle overlaps the particle's cell).</summary>
        public float SelfCellFactor;

        // ---- the edit solve of the drape tools (7.2; every member off by default, so a solve without them is 7.1's to the bit)

        /// <summary>No max-distance limit for the free particles (pinned particles stay at their anchors): a drag may take
        /// the garment as far as the hand goes.</summary>
        public bool MaxDistanceLifted;
        /// <summary>The compression allowance (0-1; 0 = no allowance): a stretch constraint shorter than its rest corrects only
        /// (1 - <see cref="Compression"/>) of its error, so compressed cloth gives way (Choi and Ko 2002).</summary>
        public float Compression;
        /// <summary>The stretch rest (and the stretch limit's) is the state's <see cref="ClothState.EdgeTarget"/>, not the
        /// graph's <see cref="ClothGraph.EdgeRest"/>.</summary>
        public bool UseEdgeTarget;
        /// <summary>The bending rest is the state's <see cref="ClothState.BendTarget"/>, not the graph's
        /// <see cref="ClothGraph.BendRest"/>.</summary>
        public bool UseBendTarget;
        /// <summary>The island-attach rest is the state's <see cref="ClothState.AttachTarget"/>, not the graph's
        /// <see cref="ClothGraph.AttachRest"/> (the plastic re-take of the drape tools).</summary>
        public bool UseAttachTarget;
        /// <summary>Quasi-static: every particle's velocity is zeroed at the start of every substep and left zero at its end, so a
        /// step moves only what the constraints, grabs and contacts move.</summary>
        public bool QuasiStatic;
        /// <summary>The friction against fields, the floor and the lower layers is <see cref="OverrideStaticFriction"/> /
        /// <see cref="OverrideKineticFriction"/> in place of <see cref="StaticFriction"/> / <see cref="KineticFriction"/>
        /// (a shape keeps its own friction).</summary>
        public bool OverrideFriction;
        public float OverrideStaticFriction, OverrideKineticFriction;

        // ---- tearing (7.3; off by default, so a step without it is 7.2's to the bit)

        /// <summary>The stretch ratio above which an edge counts as overstretched at a step's end: |x_i - x_j| &gt; TearLimit x its
        /// rest (the rest the solve uses: <see cref="ClothState.EdgeTarget"/> with <see cref="UseEdgeTarget"/>, else
        /// <see cref="ClothGraph.EdgeRest"/>). 0 (the default) turns the report off; above 0 <see cref="ClothSolver.Step"/> runs
        /// <see cref="ClothTear.Report"/> after its steps (the last step's end positions). The report changes no particle.</summary>
        public float TearLimit;

        // ---- the running stretch tear (7.3a; off by default, so a report without it is 7.3's to the bit)

        /// <summary>(7.3a) A stretch tear runs from its tip: the step-end report's preference key (<see cref="ClothTear.Preference(int, int, NativeArray{byte})"/>)
        /// is 1 for an edge either of whose particles carries a tip flag in <see cref="TearTips"/>, else 0, so the edges at a tear's tips are taken
        /// first, in the order of their stretch. Off (the default): the key is 7.3's constant 0 whatever <see cref="TearTips"/> holds.</summary>
        public bool TearRuns;

        /// <summary>
        /// (7.3a) The tip flags the report reads with <see cref="TearRuns"/>: one byte per particle, non-zero = a tip (the runtime sets both particles of
        /// every split the gesture made, the split vertex and its copy; <see cref="ClothTearTips"/> holds one per instance). A particle at or beyond the
        /// array's length is not a tip; an array that is not created holds no tip. The kernel only reads it, in the report, never in a solve. The step
        /// jobs carry the values whole (<see cref="ClothSubstep.Prm"/>), so the job system's container checks leave this member out: it may be an array
        /// that is not created, and nothing but the report (run after the step's jobs are complete) reads it.
        /// </summary>
        [NativeDisableContainerSafetyRestriction] public NativeArray<byte> TearTips;

        /// <summary>
        /// (7.3a, the lead's ruling 2026-11-12 15:5x) A tear's tip needs less stretch to go on than cloth needs to start tearing: with
        /// <see cref="TearRuns"/> and <see cref="TearTips"/> created, an edge with a tip end is over when its stretch exceeds
        /// <see cref="TearLimit"/> x this factor (each rest at least the report's floor, as every edge); every other edge is tested against
        /// <see cref="TearLimit"/> as before. Default 1 (no change): with 1, with <see cref="TearRuns"/> off or with no array the report is
        /// bit-equal to the report without the factor (at 1 the tip test is not even computed). A factor not above 0 or not finite reads as 1.
        /// A kernel parameter only: no saved value, no cloth value row, no command argument (the runtime passes a constant).
        /// </summary>
        public float TearTipFactor;

        /// <summary>The defaults of a garment's settle (8 substeps of 1/480 s, the values' defaults).</summary>
        public static ClothParams Defaults => new ClothParams
        {
            StepDt = 1f / 60f,
            Substeps = 8,
            Gravity = -98.1f,
            GravityScale = 1f,
            Damping = 2f,
            StretchCompliance = 0f,
            StretchLimit = 0.1f,
            BendCompliance = 1e-3f,
            AttachCompliance = 1e-6f,
            SeamCompliance = 0f,
            ChainBendCompliance = 1e-3f,
            StaticFriction = 0.7f,
            KineticFriction = 0.6f,
            Thickness = 0.01f,
            SkinOffset = 0.025f,
            ContactOffset = 0.005f,
            LayerGap = 0.01f,
            LayerDepth = 0.05f,
            SelfCollision = false,
            SleepMove = 1e-5f,
            SleepSubsteps = 30,
            WakeMove = 1e-4f,
            SettleMove = 1e-4f,
            SettleSteps = 10,
            PreStabilize = true,
            SelfRelaxation = 1.5f,
            RelativeContact = true,
            AnchorOut = false,
            SelfCellFactor = 2f,
            MaxDistanceLifted = false,
            Compression = 0f,
            UseEdgeTarget = false,
            UseBendTarget = false,
            UseAttachTarget = false,
            QuasiStatic = false,
            OverrideFriction = false,
            OverrideStaticFriction = 0f,
            OverrideKineticFriction = 0f,
            TearLimit = 0f,
            TearRuns = false,
            TearTipFactor = 1f,
        };

        /// <summary>The substep length h = <see cref="StepDt"/> / <see cref="Substeps"/>.</summary>
        public float H => StepDt / math.max(1, Substeps);
    }

    /// <summary>The clean-ups of a graph build (defaults on).</summary>
    [Serializable]
    public struct ClothBuildOptions
    {
        /// <summary>Particles within <see cref="SeamWeldDistance"/> are merged (lowest index kept).</summary>
        public bool SeamWeld;
        /// <summary>A triangle whose particles repeat another's (either winding) is dropped from the graph.</summary>
        public bool InnerFaces;
        /// <summary>Every island but the largest is attached to its nearest particle of another island.</summary>
        public bool IslandAttach;
        public float SeamWeldDistance;
        public float IslandAttachRange;
        /// <summary>A (particle, triangle) pair closer than this in the reference shape is never a self contact (1.5 x the
        /// thickness; 0: none excluded).</summary>
        public float SelfExcludeDistance;

        public static ClothBuildOptions Defaults => new ClothBuildOptions
        {
            SeamWeld = true, InnerFaces = true, IslandAttach = true, SeamWeldDistance = 1e-5f, IslandAttachRange = 0.05f, SelfExcludeDistance = 0.015f,
        };
    }

    /// <summary>Particle flags.</summary>
    public static class ClothFlags
    {
        /// <summary>Kinematic at its anchor (max distance 0, or in no triangle).</summary>
        public const byte Pinned = 1;
        /// <summary>Asleep: kinematic at its position until woken (the instance sleeps and wakes as a whole).</summary>
        public const byte Asleep = 2;
        /// <summary>In a grab's set (never sleeps).</summary>
        public const byte Grabbed = 4;
        /// <summary>Has an island attach constraint.</summary>
        public const byte IslandAttached = 8;
        /// <summary>In no kept triangle (a stray vertex or a line): pinned, follows the skin.</summary>
        public const byte Stray = 16;
        /// <summary>Something asked the instance to wake (a tool, a pin, a grab, its anchor moved): the instance wakes as a whole
        /// at the end of the substep.</summary>
        public const byte Wake = 32;
        /// <summary>Frozen by a drape tool: kinematic (no mass) at <see cref="ClothState.Hold"/>, never asleep, never moved by
        /// a projection (a pin still wins: a pinned particle follows its anchor).</summary>
        public const byte Frozen = 64;
        /// <summary>Released from the skin (7.3: a piece that separated, a garment falling off the body): no max-distance
        /// projection to its anchor in any solve (settles included), never pinned by a max distance of 0 (a stray particle stays
        /// pinned), no long-range attachment. Set by <see cref="ClothState.Detach"/>; no particle has it without a tear or a
        /// removal.</summary>
        public const byte Detached = 128;
    }

    /// <summary>How a step is laid out on the job system; both give the same bits.</summary>
    public enum ClothLayout
    {
        /// <summary>One job for the whole step up to <see cref="ClothSolver.SingleJobLimit"/> particles, colour batches above.</summary>
        Auto,
        /// <summary>The whole step (every substep) as one job.</summary>
        Single,
        /// <summary>Each constraint kind as colour batches (parallel jobs), one dependency chain per step.</summary>
        Batches,
    }

    /// <summary>A collider shape (world space). A capsule's axis is the rotation's local y.</summary>
    [Serializable]
    public struct ClothShape
    {
        public const int Sphere = 0, Capsule = 1, Box = 2;
        public int Kind;
        public float3 Center;
        public quaternion Rotation;
        /// <summary>Sphere and capsule radius.</summary>
        public float Radius;
        /// <summary>Half the capsule's segment (from the centre to each end's centre).</summary>
        public float HalfLength;
        /// <summary>Box half size (local).</summary>
        public float3 HalfExtents;
        /// <summary>The pose at the previous solve (for the friction of a moving shape); equal to the pose when it stands.</summary>
        public float3 PrevCenter;
        public quaternion PrevRotation;
        public float StaticFriction;
        public float KineticFriction;

        public static ClothShape MakeSphere(float3 c, float r, float mus = 0.7f, float muk = 0.6f) =>
            new ClothShape { Kind = Sphere, Center = c, PrevCenter = c, Rotation = quaternion.identity, PrevRotation = quaternion.identity, Radius = r, StaticFriction = mus, KineticFriction = muk };

        /// <summary>A capsule between two points.</summary>
        public static ClothShape MakeCapsule(float3 a, float3 b, float r, float mus = 0.7f, float muk = 0.6f)
        {
            float3 d = b - a;
            float len = math.length(d);
            quaternion q = len > 1e-12f ? ClothMath.FromTo(new float3(0f, 1f, 0f), d / len) : quaternion.identity;
            float3 c = (a + b) * 0.5f;
            return new ClothShape { Kind = Capsule, Center = c, PrevCenter = c, Rotation = q, PrevRotation = q, Radius = r, HalfLength = len * 0.5f, StaticFriction = mus, KineticFriction = muk };
        }

        public static ClothShape MakeBox(float3 c, quaternion q, float3 halfExtents, float mus = 0.7f, float muk = 0.6f) =>
            new ClothShape { Kind = Box, Center = c, PrevCenter = c, Rotation = q, PrevRotation = q, HalfExtents = halfExtents, StaticFriction = mus, KineticFriction = muk };

        /// <summary>The same shape moved to a new pose; the old pose becomes the previous one.</summary>
        public ClothShape MovedTo(float3 c, quaternion q)
        {
            var s = this;
            s.PrevCenter = Center; s.PrevRotation = Rotation;
            s.Center = c; s.Rotation = q;
            return s;
        }
    }

    /// <summary>A distance field as the solver reads it: the grid of a <see cref="BodyField"/> and its placement.</summary>
    public struct ClothFieldDesc
    {
        /// <summary>1 for the character's own posed body (the relative contact applies), 0 for another field (an item's).</summary>
        public int Body;
        /// <summary>Distances (units) at the grid nodes, x fastest; negative inside.</summary>
        public UnsafeList<float> Grid;
        public float3 Origin;
        public int3 Dims;
        public float Voxel;
        public float Band;
        /// <summary>World to the field's space (identity for a body field baked in world space).</summary>
        public float4x4 WorldToField;
        public float4x4 FieldToWorld;
        /// <summary>The field's placement at the previous solve (friction of a moving field).</summary>
        public float4x4 PrevFieldToWorld;
    }

    /// <summary>The floor: none, or a height grid (a plane is a 1 x 1 grid).</summary>
    public struct ClothFloorDesc
    {
        public bool On;
        /// <summary>x and z of node (0, 0).</summary>
        public float2 Origin;
        public float Cell;
        public int2 Dims;
    }

    /// <summary>What contacts-only passes did: free particles inside a body field's contact distance (by more than the tolerance)
    /// before the passes, the passes run, and the particles still inside after them.</summary>
    public struct ClothContactPasses
    {
        public int Before, Passes, After;
    }

    /// <summary>What one step reports.</summary>
    public struct ClothStepStats
    {
        /// <summary>The largest particle displacement over the step (units).</summary>
        public float MaxMove;
        /// <summary>Free particles that are awake at the step's end.</summary>
        public int Awake;
        /// <summary>Free particles.</summary>
        public int Free;
        /// <summary>Edges over <see cref="ClothParams.TearLimit"/> at the last step's end (before the cap of
        /// <see cref="ClothTear.MaxPerStep"/>; the taken ones are <see cref="ClothState.TearReport"/>); 0 with the limit off.</summary>
        public int Overstretched;
        public double Ms;
    }

    /// <summary>
    /// (7.3a) One instance's tip flags for the running stretch tear (<see cref="ClothParams.TearRuns"/>): one byte per
    /// particle, cleared at a gesture's start (<see cref="Clear"/>), set on both particles of every split the gesture makes (<see cref="Mark"/>: the
    /// split vertex and its copy), grown with the particles a split adds (<see cref="Resize"/>: a rebuilt graph numbers its particles by the lowest
    /// render vertex, so a split's new particles come after the old ones, which keep their indices and flags). <see cref="Apply"/> puts the flags
    /// into a solve's values. Main thread only, between steps. <see cref="Resize"/> and <see cref="Dispose"/> free the array that earlier values
    /// carry: apply again after either (the Editor refuses a freed array in the report).
    /// </summary>
    public sealed class ClothTearTips : IDisposable
    {
        NativeArray<byte> flags;

        /// <summary>No tip on <paramref name="particles"/> particles.</summary>
        public ClothTearTips(int particles) { flags = new NativeArray<byte>(math.max(0, particles), Allocator.Persistent); }

        /// <summary>The flags, one byte per particle (non-zero = a tip); what <see cref="Apply"/> hands to the report.</summary>
        public NativeArray<byte> Flags => flags;

        /// <summary>The particles the flags cover.</summary>
        public int Particles => flags.IsCreated ? flags.Length : 0;

        /// <summary>The particles flagged now.</summary>
        public int Count
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Particles; i++) if (flags[i] != 0) c++;
                return c;
            }
        }

        /// <summary>Particle <paramref name="i"/> is a tip (<see cref="ClothTear.IsTip"/>).</summary>
        public bool IsTip(int i) => flags.IsCreated && ClothTear.IsTip(flags, i);

        /// <summary>Flags particle <paramref name="i"/> (the array grows to cover it first); true when it was not a tip before.</summary>
        public bool Mark(int i)
        {
            if (i < 0) throw new ArgumentOutOfRangeException(nameof(i), "a tip's particle: " + i);
            if (i >= Particles) Resize(i + 1);
            if (flags[i] != 0) return false;
            flags[i] = 1;
            return true;
        }

        /// <summary>No tip (a gesture's start); the array keeps its size.</summary>
        public void Clear()
        {
            for (int i = 0; i < Particles; i++) flags[i] = 0;
        }

        /// <summary>Covers <paramref name="particles"/> particles: the first min(old, new) keep their flags, the new ones are no tip. A new
        /// array whenever the size changes (the old one is freed: apply again).</summary>
        public void Resize(int particles)
        {
            particles = math.max(0, particles);
            if (flags.IsCreated && flags.Length == particles) return;
            var b = new NativeArray<byte>(particles, Allocator.Persistent);
            int keep = math.min(Particles, particles);
            if (keep > 0) NativeArray<byte>.Copy(flags, b, keep);
            if (flags.IsCreated) flags.Dispose();
            flags = b;
        }

        /// <summary>The values <paramref name="prm"/> with the running tear on (<see cref="ClothParams.TearRuns"/> and these flags) or off (7.3's key,
        /// no flags).</summary>
        public ClothParams Apply(in ClothParams prm, bool runs)
        {
            var p = prm;
            p.TearRuns = runs;
            p.TearTips = runs ? flags : default;
            return p;
        }

        /// <summary>Native bytes held (one a particle).</summary>
        public long Bytes => Particles;

        public void Dispose()
        {
            if (flags.IsCreated) flags.Dispose();
            flags = default;
        }
    }

    // ------------------------------------------------------------ (7.4) chains

    /// <summary>The chain constraint kinds, numbered after the cloth kinds 0-5 of <see cref="ClothSubstep.Constraint"/>;
    /// <see cref="ChainSubstep.Constraint"/> solves them in the chain substep.</summary>
    public static class ChainKinds
    {
        /// <summary>|x_i - t_i| toward t_i = x_j + R_j q_i (the parent's animated rotation at its simulated position), compliance 1 / k_i.</summary>
        public const int Target = 6;
        /// <summary>max(0, |x_i - t_i| - rho_i), rho_i = 2 l_i sin(theta_i / 2): a projection.</summary>
        public const int Cone = 7;
        /// <summary>x_i at l_i from its parent, the parent unmoved (one-sided); l_i under 1e-4: x_i at t_i.</summary>
        public const int Length = 8;
        /// <summary>A neighbour pair kept within (1 +- band) of its animated distance (unilateral), pair by pair in the pairs' order (Gauss-Seidel,
        /// the lead's ruling of 2026-11-17 15:2x), each correction shared equally.</summary>
        public const int Lateral = 9;
    }

    /// <summary>What a chain does in a step (per chain).</summary>
    /// <summary>Where one more ChainLength pass and the contacts run after a frame's contacts (<see cref="ChainSettings.LengthAfterContacts"/>).</summary>
    public static class ChainLengthPass
    {
        /// <summary>None (the bench's control).</summary>
        public const int None = 0;
        /// <summary>In the simulation, in the frame's last substep (the bench's V1: the bits depend on the frame grouping).</summary>
        public const int LastSubstep = 1;
        /// <summary>In the simulation, in every substep (the bench's V2).</summary>
        public const int EverySubstep = 2;
        /// <summary>On the frame's output copy (XOut, what the port reads); the simulated state untouched.</summary>
        public const int Output = 3;
        /// <summary>As Output with two rounds of the length pass and the contacts on the copy (the product until K10; a control since).</summary>
        public const int OutputTwice = 4;
        /// <summary>The output with exact rest lengths (K8, the lead's 23:3x): parents first, each simulated particle at its parent's output +
        /// l along its X direction, then up to <see cref="ChainSettings.OutputIterations"/> rounds of the contacts and the re-normalisation to
        /// l (a rotation about the parent); riding particles at the parent's target; what the port's rotations draw exactly.</summary>
        public const int Exact = 5;
    }

    public static class ChainModes
    {
        /// <summary>Solved.</summary>
        public const byte Simulate = 0;
        /// <summary>Kinematic at its animated pose (a chain whose weight is 0).</summary>
        public const byte Follow = 1;
        /// <summary>Held where it is, no velocity (a distant-disabled chain).</summary>
        public const byte Hold = 2;
    }

    /// <summary>
    /// (7.4) One chain particle's values: the HS2 chain's per-particle values after the distribution curves (damping,
    /// elasticity, stiffness, inert clamped to 0-1; radius in units before the chain's object scale; the chain's weight), and the
    /// part's live multipliers and the paint over them. The kernel maps them (<see cref="ChainFit"/>) inside the step's job.
    /// </summary>
    [Serializable]
    public struct ChainParams
    {
        public float Damping, Elasticity, Stiffness, Inert, Radius;
        /// <summary>The chain's weight w (DBE, SetWeight): the cone's stiffness is lerp(1, s, w).</summary>
        public float Weight;
        /// <summary>x k and / theta (the part's shape x the painted shape percent / 100; theta / shape capped at 180 deg, 0: no cone; K18).</summary>
        public float Shape;
        /// <summary>x theta (the part's movable-angle multiplier; theta capped at 180 degrees).</summary>
        public float Angle;
        /// <summary>A painted movable angle in radians that replaces the mapped theta x <see cref="Angle"/>; below 0: none.</summary>
        public float AngleSet;
        /// <summary>x c, x mu (the product capped at 1), x f, x r.</summary>
        public float DampingScale, InertiaScale, GravityScale, RadiusScale;

        /// <summary>HS2 values with every multiplier at 1, weight 1, no painted angle.</summary>
        public static ChainParams Of(float damping, float elasticity, float stiffness, float inert, float radius) => new ChainParams
        {
            Damping = damping, Elasticity = elasticity, Stiffness = stiffness, Inert = inert, Radius = radius, Weight = 1f,
            Shape = 1f, Angle = 1f, AngleSet = -1f, DampingScale = 1f, InertiaScale = 1f, GravityScale = 1f, RadiusScale = 1f,
        };
    }

    /// <summary>(7.4) One chain's own values: the HS2 chain's m_Gravity (world), m_Force, the gravity in the root's frame at the build
    /// (rest cancellation), its object scale, and what it does in a step (<see cref="ChainModes"/>).</summary>
    [Serializable]
    public struct ChainRootValues
    {
        public float3 Gravity, Force, LocalGravity;
        public float ObjScale;
        public byte Mode;

        public static ChainRootValues Of(float3 gravity, float3 force, float3 localGravity, float objScale) =>
            new ChainRootValues { Gravity = gravity, Force = force, LocalGravity = localGravity, ObjScale = objScale, Mode = ChainModes.Simulate };
    }

    /// <summary>(7.4) One chain instance's values for a step (the part's values and the scene's).</summary>
    [Serializable]
    public struct ChainSettings
    {
        /// <summary>Seconds of one step (1/60) and the scene's substeps n of a step: h = StepDt / n.</summary>
        public float StepDt;
        public int Substeps;
        /// <summary>An extra real gravity (x 98.1 units/s^2 down; the part's `sag`).</summary>
        public float Sag;
        /// <summary>The wind response K (/s).</summary>
        public float WindResponse;
        /// <summary>The speed limit relative to the animated motion (units/s; 0 = off).</summary>
        public float MaxSpeed;
        /// <summary>The lateral strength s (0 = off): compliance 1e-2 x (1e-4)^s.</summary>
        public float Lateral;
        /// <summary>The lateral constraints' free band (a fraction of the animated distance).</summary>
        public float LateralBand;
        /// <summary>The carry rule: a chain root's animated move over JumpDistance x max(1, k/n), or turn over JumpAngle (radians)
        /// x max(1, k/n), in a frame of k substeps carries the chain rigidly. <see cref="CarryRule"/> false turns it off (a test flag).</summary>
        public float JumpDistance, JumpAngle;
        public bool CarryRule;
        public bool CollideBody, CollideClothes;
        /// <summary>The garments (slots of the collision's garment surface) this instance meets.</summary>
        public ulong GarmentMask;
        public float StaticFriction, KineticFriction;
        /// <summary>The garments' gap (added to the particle radius) and the depth beyond which a particle that began a substep inside is left there.</summary>
        public float GarmentGap, GarmentDeep;
        /// <summary>The smallest contact radius.</summary>
        public float MinRadius;
        /// <summary>Sleep: every simulated particle moving less than SleepMove a substep for SleepSubsteps substeps; WakeMove wakes it.</summary>
        public float SleepMove;
        public int SleepSubsteps;
        public float WakeMove;
        /// <summary>A test flag: bit (kind - 6) set turns that chain kind off (<see cref="ChainKinds"/>; 0, the default, runs every kind).
        /// The controls of IM3 and IM5 (the length kind off) and the kernel's own checks use it; the runtime leaves it 0.</summary>
        public int KindsOff;
        /// <summary>A test flag: a particle's index + 1 whose positions the step records stage by stage into ChainState.Trace (0: none).</summary>
        public int TraceParticle1;
        /// <summary>A test flag: every particle's stage moves over 0.05 (a push's parts, a speed over 100 units/s, the output's change) are
        /// recorded into ChainState.Trace / TraceWho (room: ChainState.EnableTrace).</summary>
        public bool TraceAll;
        /// <summary>A test flag: TraceAll's smallest recorded move (0: 0.05).</summary>
        public float TraceMin;
        /// <summary>A test flag (the control of KG's reset check): the first stepped frame after a reset keeps the colliders' motion.</summary>
        public bool NoResetGuard;
        /// <summary>A test flag (the control of ChainKernelTest's bit-equality check): query a body field also outside its world box.</summary>
        public bool NoFieldSkip;
        /// <summary>A test flag (the control of the output pass's bit-equality check): the output pass queries every particle's contacts.</summary>
        public bool OutputAllContacts;
        /// <summary>A test flag (the control of KG's depenetration check): every contact push becomes velocity (the rule before 18:3x).</summary>
        public bool ElasticDepenetration;
        /// <summary>A test flag (the control of K7's bit-equality check, the lead's ruling of 2026-11-17 21:4x): the substeps' garment contacts
        /// test every candidate of the frame's broadphase (no triangle-inequality skip against the frame's candidate distances).</summary>
        public bool NoGarmentSkip;
        /// <summary>A test flag (K7's split): the substeps' garment candidates counted into ChainState.Ints[13..15] per frame (tested, failing
        /// the sphere test, skippable by the triangle inequality).</summary>
        public bool CountGarment;
        /// <summary>A test flag (K7's split, the broadphase's time): the frame's garment broadphase runs twice (the same candidates).</summary>
        public bool BroadphaseTwice;
        /// <summary>A test flag (the control of K8's check, the lead's 23:5x): the garment broadphase on stepped frames only, as before K8, so an
        /// asleep chain's output pass reads the candidate indices of an earlier frame's active-triangle list (the defect).</summary>
        public bool StaleGarmentCandidates;
        /// <summary>Mueller, Kim, Chentanez 2012's follow-the-leader velocity correction, v_i -= s d_child / h, with d_child the correction
        /// the length projection applied to particle i's children this substep: 0.5 (the lead's ruling of 2026-11-17 21:0x, C1; 0: off).</summary>
        public float FtlDamping;
        /// <summary>A test flag: map (damping, elasticity) continuous fit (<see cref="ChainFit.Continuous"/>) instead of the product's
        /// <see cref="ChainFit.Substep"/> (IB1 and IM2 report both; the lead's ruling of 2026-11-17 13:29). The runtime leaves it false.</summary>
        public bool ContinuousFit;
        /// <summary>Test flags (IB3's diagnostic, not product options): the lateral corrections accumulated and applied averaged (Jacobi
        /// draft) times <see cref="LateralRelaxation"/>, instead of the product's pair-by-pair solve (Gauss-Seidel in the pairs' order).</summary>
        public bool LateralJacobi;
        public float LateralRelaxation;
        /// <summary>The ChainLength pass and the contacts after a frame's contacts (<see cref="ChainLengthPass"/>): the product's
        /// <see cref="ChainLengthPass.Exact"/> on the frame's output copy (the lead's ruling of 2026-11-18 00:5x; OutputTwice before);
        /// None, LastSubstep, EverySubstep, Output and OutputTwice are kept for the bench and as controls.</summary>
        public int LengthAfterContacts;
        /// <summary><see cref="ChainLengthPass.Exact"/>'s rounds of the contacts and the re-normalisation a particle (4).</summary>
        public int OutputIterations;
        /// <summary>K9 (V2, the lead's 00:5x): a particle beyond a body field's band on its inside (the query finds -band) is marched out along
        /// the outward direction from the field's nearest bone, a band a step (up to 4), then takes the field's contact.</summary>
        public bool DeepBody;
        /// <summary>K9 (V3): in each <see cref="ChainLengthPass.Exact"/> round the segment's midpoint is tested against the body fields with the
        /// particle's radius; inside, the child is moved by twice the midpoint's push (a turn about the parent) before the re-normalisation.</summary>
        public bool OutputSegments;
        /// <summary>K9 V4 (b): the output pass's body query retries once from the nearest bone's weights when the warm node finds nothing.</summary>
        public bool OutputBoneRetry;
        /// <summary>K9 V5: every body query (the substeps' too) retries once from the nearest bone's weights when the warm node finds nothing.</summary>
        public bool BodyBoneRetry;

        public static ChainSettings Defaults => new ChainSettings
        {
            StepDt = 1f / 60f, Substeps = 8, Sag = 0f, WindResponse = 15f, MaxSpeed = 0f, Lateral = 0.5f, LateralBand = 0.25f,
            JumpDistance = 0.5f, JumpAngle = math.radians(45f), CarryRule = true, CollideBody = true, CollideClothes = true, GarmentMask = ulong.MaxValue,
            StaticFriction = 0.7f, KineticFriction = 0.6f, GarmentGap = 0.01f, GarmentDeep = 0.05f, MinRadius = 0.005f,
            SleepMove = 1e-5f, SleepSubsteps = 30, WakeMove = 1e-4f, LateralRelaxation = 1f, LengthAfterContacts = ChainLengthPass.Exact, OutputIterations = 4, DeepBody = true, OutputSegments = true, OutputBoneRetry = true, BodyBoneRetry = true, FtlDamping = 0.5f,
        };

        /// <summary>The substep h = StepDt / Substeps.</summary>
        public float H => StepDt / math.max(1, Substeps);

        /// <summary>The lateral compliance 1e-2 x (1e-4)^s, or -1 when off (s not above 0).</summary>
        public float LateralCompliance => Lateral > 0f ? 1e-2f * math.pow(1e-4f, math.min(Lateral, 1f)) : -1f;
    }
}
