// The edit solve of the drape tools (Rule P2b): a drag runs 7.1's step without gravity, quasi-static (velocities zeroed every
// substep), with the max distance lifted, friction 0 against the body, the compression allowance of Choi and Ko 2002 and the
// drape's own rests taken at the gesture's start (edges that both moved since then shortened by the shrink, 0 by default); at
// the release, contacts-only passes, then the stretch, bending and island-attach rests re-taken from that shape (plastic: the
// drag's shape is the new rest); the relax and a re-settle run with 7.1's friction. The rests come from Burst jobs; the source
// garment's rests (Targets with the source) remain available.
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    public static class ClothEditSolve
    {
        /// <summary>The damping of an edit solve (per second): the shape stops where the hand leaves it.</summary>
        public const float Damping = 20f;
        /// <summary>The default shrink of the edges that moved (a share of their rest): 0 (Rule P2b; the owner's 0.04 made a lifted
        /// hem keep moving).</summary>
        public const float DefaultShrink = 0f;
        /// <summary>The default distance (units) both ends of an edge must have moved from the source for it to shrink.</summary>
        public const float DefaultShrinkMoved = 0.02f;
        /// <summary>The default compression allowance.</summary>
        public const float DefaultCompression = 0.9f;
        /// <summary>A release's contacts-only passes: at most this many, until no particle is inside its contact distance by more
        /// than <see cref="ContactTolerance"/> (units).</summary>
        public const int DefaultContactPasses = 8;
        public const float ContactTolerance = 1e-5f;

        /// <summary>
        /// The values of an edit solve from a garment's solve values: gravity off, damping <see cref="Damping"/>, the max
        /// distance lifted (<paramref name="liftMaxDistance"/>: a session or a relax) or kept (a re-settle), the compression
        /// allowance, and the state's targets as the stretch and bending rests (set them first with <see cref="Targets(ClothGraph,
        /// ClothState, NativeArray{float3}, float, bool, float)"/>). Everything else stays as given.
        /// </summary>
        public static ClothParams Params(in ClothParams values, float compression, bool liftMaxDistance)
        {
            var p = values;
            p.GravityScale = 0f;
            p.Damping = Damping;
            p.MaxDistanceLifted = liftMaxDistance;
            p.Compression = math.clamp(compression, 0f, 1f);
            p.UseEdgeTarget = true;
            p.UseBendTarget = true;
            return p;
        }

        /// <summary>
        /// The rests of an edit solve: per edge the source length |s_i - s_j| at the snapshot pose, times (1 - <paramref name="shrink"/>)
        /// when both particles moved at least <paramref name="shrinkMoved"/> from their source positions (|x - s|, every edge when
        /// <paramref name="movedOnly"/> is false); per interior edge the source dihedral angle (pi for a degenerate triangle, as
        /// the graph's rests). <paramref name="sourceWorld"/> and <paramref name="positionsNow"/> are per particle (world); the
        /// targets are per edge (<see cref="ClothGraph.Edges"/>) and per interior edge (<see cref="ClothGraph.Bends"/>).
        /// Returns the number of edges shortened.
        /// </summary>
        public static int Targets(ClothGraph graph, NativeArray<float3> sourceWorld, NativeArray<float3> positionsNow, float shrink, bool movedOnly, float shrinkMoved,
                                  NativeArray<float> edgeTarget, NativeArray<float> bendTarget)
        {
            if (sourceWorld.Length != graph.ParticleCount || positionsNow.Length != graph.ParticleCount)
                throw new System.ArgumentException("targets: " + sourceWorld.Length + " source and " + positionsNow.Length + " positions for " + graph.ParticleCount + " particles");
            if (edgeTarget.Length != graph.Edges.Length || bendTarget.Length != graph.Bends.Length)
                throw new System.ArgumentException("targets: " + edgeTarget.Length + " edge and " + bendTarget.Length + " bending targets for " + graph.Edges.Length + " edges and " + graph.Bends.Length + " interior edges");
            var count = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                new TargetsJob
                {
                    Source = sourceWorld, Now = positionsNow, Edges = graph.Edges, Bends = graph.Bends,
                    Shrink = shrink, MovedOnly = movedOnly, Moved = shrinkMoved,
                    EdgeTarget = edgeTarget, BendTarget = bendTarget, Shrunk = count,
                }.Run();
                return count[0];
            }
            finally { count.Dispose(); }
        }

        /// <summary>The rests of an edit solve into the state's targets (sized first by <see cref="ClothState.EnsureEdit"/>), with
        /// the state's positions now; returns the number of edges shortened.</summary>
        public static int Targets(ClothGraph graph, ClothState state, NativeArray<float3> sourceWorld, float shrink, bool movedOnly, float shrinkMoved)
        {
            state.EnsureEdit(graph);
            return Targets(graph, sourceWorld, state.X, shrink, movedOnly, shrinkMoved, state.EdgeTarget, state.BendTarget);
        }

        /// <summary>
        /// The drag's rests (Rule P2b): the lengths and dihedral angles of <paramref name="start"/> (per particle, world: the drape at
        /// the gesture's start, i.e. the drape's own reference at the snapshot's pose), each edge whose two particles both moved at
        /// least <paramref name="shrinkMoved"/> from <paramref name="start"/> (the state's positions now) shortened by
        /// <paramref name="shrink"/> (0 by default: no edge shortened). Into the state's edge and bending targets (sized first);
        /// the island-attach targets are not touched. Returns the number of edges shortened.
        /// </summary>
        public static int StartRests(ClothGraph graph, ClothState state, NativeArray<float3> start, float shrink, float shrinkMoved)
        {
            state.EnsureEdit(graph);
            return Targets(graph, start, state.X, shrink, true, shrinkMoved, state.EdgeTarget, state.BendTarget);
        }

        /// <summary>
        /// The plastic re-take (Rule P2b, at a release after the contacts-only passes): the stretch rests (edge lengths), bending rests
        /// (dihedral angles; pi for a degenerate triangle) and island-attach rests (distances) of <paramref name="positions"/> (per
        /// particle, world) into the state's own targets (sized first; the graph's rests are never written); seams and buttons keep
        /// theirs. With <see cref="ClothParams.UseEdgeTarget"/>, <see cref="ClothParams.UseBendTarget"/> and
        /// <see cref="ClothParams.UseAttachTarget"/> a solve from these positions has nothing to correct. One Burst job.
        /// </summary>
        public static void Retake(ClothGraph graph, ClothState state, NativeArray<float3> positions)
        {
            if (positions.Length != graph.ParticleCount) throw new System.ArgumentException("re-take: " + positions.Length + " positions for " + graph.ParticleCount + " particles");
            state.EnsureEdit(graph);
            new RetakeJob
            {
                X = positions, Edges = graph.Edges, Bends = graph.Bends, Attach = graph.Attach,
                EdgeTarget = state.EdgeTarget, BendTarget = state.BendTarget, AttachTarget = state.AttachTarget,
            }.Run();
        }

        /// <summary>
        /// The release's contact references (P2c, the lead's ruling after DD3): a free particle still closer to the body than its contact distance
        /// after the contacts-only passes (min(skin offset + contact offset, its reference) with the relative contact) takes its field distance now,
        /// floored at <paramref name="floor"/> (the band, -0.3), as its reference; the relax then keeps it where it is instead of fighting the plastic
        /// rests (the release shape is the new drape; the Push brush stays the way to push such particles out). Returns how many were re-taken.
        /// </summary>
        public static int RetakeContactTargets(ClothSim sim, ClothCollision collision, in ClothParams prm, float floor = -0.3f)
        {
            var count = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                new ContactTargetJob
                {
                    X = sim.State.X, Flags = sim.State.Flags, InvMass = sim.State.InvMass, Target = sim.State.ContactTarget, Fields = collision.Fields.AsArray(),
                    Full = prm.SkinOffset + prm.ContactOffset, Relative = prm.RelativeContact, Floor = floor, Count = count,
                }.Run();
                return count[0];
            }
            finally { count.Dispose(); }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ContactTargetJob : IJob
        {
            [ReadOnly] public NativeArray<float3> X;
            [ReadOnly] public NativeArray<byte> Flags;
            [ReadOnly] public NativeArray<float> InvMass;
            public NativeArray<float> Target;
            [ReadOnly] public NativeArray<ClothFieldDesc> Fields;
            public float Full, Floor;
            public bool Relative;
            public NativeArray<int> Count;
            public void Execute()
            {
                int n = 0;
                for (int i = 0; i < X.Length; i++)
                {
                    if ((Flags[i] & (ClothFlags.Pinned | ClothFlags.Frozen)) != 0 || InvMass[i] <= 0f) continue;
                    float target = Relative ? math.min(Full, Target[i]) : Full;
                    float dmin = float.MaxValue;
                    bool any = false;
                    for (int k = 0; k < Fields.Length; k++)
                    {
                        if (Fields[k].Body == 0) continue;
                        if (ClothMath.SampleWorld(Fields[k], X[i], out float d, out _)) { any = true; dmin = math.min(dmin, d); }
                    }
                    if (!any || !(dmin < target)) continue;
                    Target[i] = math.max(dmin, Floor);
                    n++;
                }
                Count[0] = n;
            }
        }

        /// <summary>A release's contacts-only passes on a sim as it stands (<see cref="ClothSolver.ContactPasses"/>).</summary>
        public static ClothContactPasses ContactPasses(ClothSim sim, ClothCollision collision, in ClothParams prm, int maxPasses = DefaultContactPasses, float tolerance = ContactTolerance) =>
            ClothSolver.ContactPasses(sim.Graph, sim.State, sim.Seams, sim.Grabs, collision, prm, maxPasses, tolerance);

        /// <summary>The source garment's particles at a pose (world): each particle's bind position of the graph skinned with
        /// <paramref name="skinMatrices"/> (the same arithmetic as the anchors).</summary>
        public static void SourceWorld(ClothGraph graph, NativeArray<float4x4> skinMatrices, NativeArray<float3> output) =>
            ClothSolver.SkinAnchors(graph, graph.BindPosition, skinMatrices, output);

        /// <summary>A drag's grab compliance from the tool's strength s (0-1): 10^(-7 + 6 (1 - s)) (s 1: 1e-7, 7.1's grab;
        /// 0.8: 1.6e-6; 0: 0.1), computed in a Burst job so every build gets the same bits.</summary>
        public static float GrabCompliance(float strength)
        {
            var o = new NativeArray<float>(1, Allocator.TempJob);
            try { new ComplianceJob { Strength = strength, Out = o }.Run(); return o[0]; }
            finally { o.Dispose(); }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct RetakeJob : IJob
        {
            [ReadOnly] public NativeArray<float3> X;
            [ReadOnly] public NativeArray<int2> Edges, Attach;
            [ReadOnly] public NativeArray<int4> Bends;
            public NativeArray<float> EdgeTarget, BendTarget, AttachTarget;
            public void Execute()
            {
                for (int e = 0; e < Edges.Length; e++) EdgeTarget[e] = math.distance(X[Edges[e].x], X[Edges[e].y]);
                for (int b = 0; b < Bends.Length; b++)
                {
                    int4 q = Bends[b];
                    BendTarget[b] = ClothMath.DihedralAngle(X[q.x], X[q.y], X[q.z], X[q.w], out float a) ? a : math.PI;
                }
                for (int k = 0; k < Attach.Length; k++) AttachTarget[k] = math.distance(X[Attach[k].x], X[Attach[k].y]);
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ComplianceJob : IJob
        {
            public float Strength;
            public NativeArray<float> Out;
            public void Execute() => Out[0] = math.pow(10f, -7f + 6f * (1f - math.saturate(Strength)));
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct TargetsJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Source, Now;
            [ReadOnly] public NativeArray<int2> Edges;
            [ReadOnly] public NativeArray<int4> Bends;
            public float Shrink, Moved;
            public bool MovedOnly;
            public NativeArray<float> EdgeTarget, BendTarget;
            public NativeArray<int> Shrunk;

            public void Execute()
            {
                int shrunk = 0;
                float keep = 1f - Shrink;
                for (int e = 0; e < Edges.Length; e++)
                {
                    int2 ed = Edges[e];
                    float l = math.distance(Source[ed.x], Source[ed.y]);
                    bool moved = !MovedOnly || (math.distance(Now[ed.x], Source[ed.x]) >= Moved && math.distance(Now[ed.y], Source[ed.y]) >= Moved);
                    if (moved) { l *= keep; shrunk++; }
                    EdgeTarget[e] = l;
                }
                for (int b = 0; b < Bends.Length; b++)
                {
                    int4 q = Bends[b];
                    BendTarget[b] = ClothMath.DihedralAngle(Source[q.x], Source[q.y], Source[q.z], Source[q.w], out float a) ? a : math.PI;
                }
                Shrunk[0] = shrunk;
            }
        }
    }
}
