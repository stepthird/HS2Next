// The dynamic state of one instance (particles, anchors, pins, sleep, long-range attachments), its seams and its grabs.
// Structure of arrays, persistent allocator, freed with the instance; one instance's particles are never shared.
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    public sealed class ClothState : IDisposable
    {
        public readonly int Count;
        /// <summary>Positions (world), positions at the substep's start, velocities.</summary>
        public NativeArray<float3> X, P, V;
        /// <summary>Positions at the step's start (the step's largest move is read against them).</summary>
        public NativeArray<float3> X0;
        /// <summary>The skinned target (world) and the anchor moved out of the body (a′).</summary>
        public NativeArray<float3> Anchor, AnchorOut;
        /// <summary>Inverse mass (1 free, 0 kinematic) and max distance (units; 0 = pinned).</summary>
        public NativeArray<float> InvMass, MaxDistance;
        public NativeArray<byte> Flags;
        /// <summary>Consecutive substeps under the sleep move.</summary>
        public NativeArray<int> Sleep;
        /// <summary>Per particle, the body-field contact distance of the relative contact (set with the anchors).</summary>
        public NativeArray<float> ContactTarget;
        /// <summary>Long-range attachments: the nearest pinned particle by geodesic distance (-1 none) and that distance.</summary>
        public NativeArray<int> LraTarget;
        public NativeArray<float> LraRest;
        /// <summary>Self-collision scratch (Jacobi sums) and its spatial hash (rebuilt each substep).</summary>
        public NativeArray<float3> Accum;
        public NativeArray<int> AccumCount;
        /// <summary>Holders of the self-collision hash lists (resized inside the jobs): [0] bucket starts, [1] entries; cells.</summary>
        public NativeArray<UnsafeList<int>> SelfHash;
        public NativeArray<UnsafeList<int3>> SelfHashCell;
        /// <summary>Step statistics written by the last step: [0] max move, [1] awake free, [2] free, [3] broken seams.</summary>
        public NativeArray<float> Stats;
        public int LongRangeCount { get; private set; }
        /// <summary>The edit solve's arrays (the drape tools), empty until <see cref="EnsureEdit"/>: where each frozen particle
        /// is held (world), and the stretch rest per edge and the bending rest per interior edge an edit solve uses
        /// (<see cref="ClothParams.UseEdgeTarget"/>, <see cref="ClothParams.UseBendTarget"/>).</summary>
        public NativeArray<float3> Hold;
        public NativeArray<float> EdgeTarget, BendTarget;
        /// <summary>The island-attach rests an edit solve uses (<see cref="ClothParams.UseAttachTarget"/>; per attach constraint of the
        /// graph), empty until <see cref="EnsureEdit"/>: the instance's own copy, so a re-take never writes the graph.</summary>
        public NativeArray<float> AttachTarget;
        /// <summary>The last step-end report of overstretched edges (7.3; <see cref="ClothSolver.Step"/> with
        /// <see cref="ClothParams.TearLimit"/> above 0): the taken candidates in their order (at most <see cref="ClothTear.MaxPerStep"/>).
        /// Not created until the first report, so a state that never tears holds nothing more.</summary>
        public NativeList<ClothTearCandidate> TearReport;
        /// <summary>Edges over the limit at the last report (before the cap); 0 when the report is off.</summary>
        public int TearOver;

        public ClothState(ClothGraph g)
        {
            int n = g.ParticleCount;
            Count = n;
            X = new NativeArray<float3>(g.Reference, Allocator.Persistent);
            P = new NativeArray<float3>(g.Reference, Allocator.Persistent);
            V = new NativeArray<float3>(n, Allocator.Persistent);
            X0 = new NativeArray<float3>(g.Reference, Allocator.Persistent);
            Anchor = new NativeArray<float3>(g.Reference, Allocator.Persistent);
            AnchorOut = new NativeArray<float3>(g.Reference, Allocator.Persistent);
            InvMass = new NativeArray<float>(n, Allocator.Persistent);
            MaxDistance = new NativeArray<float>(n, Allocator.Persistent);
            Flags = new NativeArray<byte>(n, Allocator.Persistent);
            Sleep = new NativeArray<int>(n, Allocator.Persistent);
            LraTarget = new NativeArray<int>(n, Allocator.Persistent);
            LraRest = new NativeArray<float>(n, Allocator.Persistent);
            ContactTarget = new NativeArray<float>(n, Allocator.Persistent);
            for (int i = 0; i < n; i++) ContactTarget[i] = float.MaxValue;
            Accum = new NativeArray<float3>(n, Allocator.Persistent);
            AccumCount = new NativeArray<int>(n, Allocator.Persistent);
            SelfHash = new NativeArray<UnsafeList<int>>(2, Allocator.Persistent);
            SelfHash[0] = new UnsafeList<int>(64, Allocator.Persistent);
            SelfHash[1] = new UnsafeList<int>(64, Allocator.Persistent);
            SelfHashCell = new NativeArray<UnsafeList<int3>>(1, Allocator.Persistent);
            SelfHashCell[0] = new UnsafeList<int3>(64, Allocator.Persistent);
            Stats = new NativeArray<float>(3, Allocator.Persistent);
            Hold = new NativeArray<float3>(0, Allocator.Persistent);
            EdgeTarget = new NativeArray<float>(0, Allocator.Persistent);
            BendTarget = new NativeArray<float>(0, Allocator.Persistent);
            AttachTarget = new NativeArray<float>(0, Allocator.Persistent);
            for (int i = 0; i < n; i++)
            {
                LraTarget[i] = -1;
                byte f = g.BuildFlags[i];
                Flags[i] = (byte)(f & (ClothFlags.Stray | ClothFlags.IslandAttached));
            }
            SetMaxDistance(0.5f);
        }

        /// <summary>Every particle's max distance to one value (0 pins); stray particles stay pinned.</summary>
        public void SetMaxDistance(float r)
        {
            for (int i = 0; i < Count; i++) SetMaxDistance(i, r);
        }

        /// <summary>One particle's max distance (0 pins it: kinematic at its anchor; a <see cref="ClothFlags.Detached"/> particle is
        /// never pinned by it, a stray one always is).</summary>
        public void SetMaxDistance(int i, float r)
        {
            byte f = Flags[i];
            bool pinned = (r <= 0f && (f & ClothFlags.Detached) == 0) || (f & ClothFlags.Stray) != 0;
            MaxDistance[i] = pinned ? 0f : r;
            InvMass[i] = pinned ? 0f : 1f;
            // a pin change wakes the instance
            Flags[i] = (byte)((pinned ? (byte)((f | ClothFlags.Pinned) & ~ClothFlags.Asleep) : (byte)(f & ~ClothFlags.Pinned)) | ClothFlags.Wake);
        }

        /// <summary>
        /// Max distances from a garment definition's multipliers (one byte per render vertex: value / 100, 0 pins): each
        /// particle takes its bind vertex's multiplier times <paramref name="maxDistance"/>.
        /// </summary>
        public void SetMaxDistance(ClothGraph g, float maxDistance, NativeArray<byte> multipliers)
        {
            for (int i = 0; i < Count; i++)
            {
                int v = g.ParticleVertex[i];
                float m = multipliers.IsCreated && v < multipliers.Length ? multipliers[v] / 100f : 1f;
                SetMaxDistance(i, maxDistance * m);
            }
        }

        /// <summary>A chain's max distances: a root is pinned (kinematic at its animated position), every other particle may
        /// leave its animated position by <paramref name="reach"/> per segment of depth.</summary>
        public void SetChainReach(ClothGraph g, float reach)
        {
            for (int i = 0; i < Count; i++)
            {
                int depth = 0;
                for (int p = g.Parent[i]; p >= 0; p = g.Parent[p]) depth++;
                SetMaxDistance(i, depth == 0 ? 0f : depth * reach);
            }
        }

        /// <summary>Puts every particle at its anchor out of the body with no velocity and wakes it (the start of a run and a
        /// jump's reset).</summary>
        public void ResetToAnchors()
        {
            for (int i = 0; i < Count; i++)
            {
                float3 a = (Flags[i] & ClothFlags.Pinned) != 0 ? Anchor[i] : AnchorOut[i];
                X[i] = a; P[i] = a; X0[i] = a; V[i] = float3.zero; Sleep[i] = 0;
                Flags[i] = (byte)(Flags[i] & ~(ClothFlags.Asleep | ClothFlags.Wake));
            }
        }

        /// <summary>Wakes the instance (a tool or a command touched it).</summary>
        public void WakeAll()
        {
            for (int i = 0; i < Count; i++) { Sleep[i] = 0; Flags[i] = (byte)(Flags[i] & ~(ClothFlags.Asleep | ClothFlags.Wake)); }
        }

        /// <summary>Asks the instance to wake through one particle (it wakes as a whole at the end of the next substep).</summary>
        public void Wake(int i) { Sleep[i] = 0; Flags[i] = (byte)((Flags[i] & ~ClothFlags.Asleep) | ClothFlags.Wake); }

        /// <summary>
        /// New anchors (world; e.g. a chain's animated positions): copied in by a Burst job; any anchor that moved more than
        /// <paramref name="wakeMove"/> wakes the instance.
        /// </summary>
        public void MoveAnchors(NativeArray<float3> anchors, float wakeMove = 1e-4f)
        {
            new MoveAnchorsJob { New = anchors, Anchor = Anchor, Flags = Flags, WakeMove = wakeMove }.Schedule(Count, 256).Complete();
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct MoveAnchorsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> New;
            public NativeArray<float3> Anchor;
            public NativeArray<byte> Flags;
            public float WakeMove;
            public void Execute(int i)
            {
                float3 a = New[i];
                if (math.distance(a, Anchor[i]) > WakeMove) Flags[i] = (byte)(Flags[i] | ClothFlags.Wake);
                Anchor[i] = a;
            }
        }

        /// <summary>Particles asleep now.</summary>
        public int AsleepCount { get { int c = 0; for (int i = 0; i < Count; i++) if ((Flags[i] & ClothFlags.Asleep) != 0) c++; return c; } }

        /// <summary>
        /// The long-range attachments of the pins as they are now: every free particle gets its nearest pinned particle by
        /// geodesic distance over the edges (rest lengths), ties to the lower index; none when nothing is pinned (Kim et al. 2012).
        /// A detached particle (7.3) gets none.
        /// </summary>
        public void BuildLongRange(ClothGraph g)
        {
            var count = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                new LraJob { Edges = g.Edges, EdgeRest = g.EdgeRest, RingStart = g.RingStart, Ring = g.Ring, InvMass = InvMass, Flags = Flags, Target = LraTarget, Rest = LraRest, Count = count }.Run();
                LongRangeCount = count[0];
            }
            finally { count.Dispose(); }
        }

        public long Bytes => (long)Count * (12 * 7 + 4 * 3 + 1 + 4 + 4 + 4 + 4) + (SelfHash.IsCreated ? (SelfHash[0].Capacity + SelfHash[1].Capacity) * 4L + SelfHashCell[0].Capacity * 12L : 0L)
                             + (Hold.IsCreated ? Hold.Length * 12L : 0L) + (EdgeTarget.IsCreated ? EdgeTarget.Length * 4L : 0L) + (BendTarget.IsCreated ? BendTarget.Length * 4L : 0L)
                             + (AttachTarget.IsCreated ? AttachTarget.Length * 4L : 0L)
                             + (TearReport.IsCreated ? TearReport.Capacity * (long)UnsafeUtility.SizeOf<ClothTearCandidate>() : 0L);

        // ------------------------------------------------------------ detached particles (7.3)

        /// <summary>True when particle <paramref name="i"/> is detached from the skin.</summary>
        public bool IsDetached(int i) => (Flags[i] & ClothFlags.Detached) != 0;

        /// <summary>Detached particles now.</summary>
        public int DetachedCount { get { int c = 0; for (int i = 0; i < Count; i++) if ((Flags[i] & ClothFlags.Detached) != 0) c++; return c; } }

        /// <summary>
        /// Detaches particle <paramref name="i"/> from the skin (7.3: a piece, a garment falling off): flagged
        /// <see cref="ClothFlags.Detached"/>, unpinned and free (inverse mass 1) unless it is stray, its long-range attachment
        /// dropped, the instance woken. Its max distance is kept but no solve projects it. True when it was not detached before.
        /// </summary>
        public bool Detach(int i)
        {
            byte f = Flags[i];
            if ((f & ClothFlags.Detached) != 0) return false;
            f |= ClothFlags.Detached;
            if ((f & ClothFlags.Stray) == 0)
            {
                f = (byte)(f & ~ClothFlags.Pinned);
                InvMass[i] = 1f;
            }
            if (LraTarget[i] >= 0) { LraTarget[i] = -1; LraRest[i] = 0f; LongRangeCount--; }
            Flags[i] = (byte)((f & ~ClothFlags.Asleep) | ClothFlags.Wake);
            Sleep[i] = 0;
            return true;
        }

        /// <summary>Joins a detached particle to the skin again with max distance <paramref name="maxDistance"/> (0 pins it, as
        /// <see cref="SetMaxDistance(int, float)"/>); the long-range attachments are the caller's to build again. True when it was
        /// detached.</summary>
        public bool Rejoin(int i, float maxDistance)
        {
            byte f = Flags[i];
            if ((f & ClothFlags.Detached) == 0) return false;
            Flags[i] = (byte)(f & ~ClothFlags.Detached);
            SetMaxDistance(i, maxDistance);
            return true;
        }

        // ------------------------------------------------------------ the edit solve (the drape tools)

        /// <summary>
        /// Sizes the edit arrays (once; a later call keeps them): <see cref="Hold"/> starts at the positions now,
        /// <see cref="EdgeTarget"/>, <see cref="BendTarget"/> and <see cref="AttachTarget"/> at the graph's rests (so an edit solve
        /// with them and no other change solves as before).
        /// </summary>
        public void EnsureEdit(ClothGraph g)
        {
            EnsureHold();
            if (EdgeTarget.Length != g.Edges.Length) { EdgeTarget.Dispose(); EdgeTarget = new NativeArray<float>(g.EdgeRest, Allocator.Persistent); }
            if (BendTarget.Length != g.Bends.Length) { BendTarget.Dispose(); BendTarget = new NativeArray<float>(g.BendRest, Allocator.Persistent); }
            if (AttachTarget.Length != g.Attach.Length) { AttachTarget.Dispose(); AttachTarget = new NativeArray<float>(g.AttachRest, Allocator.Persistent); }
        }

        void EnsureHold()
        {
            if (Hold.Length == Count) return;
            Hold.Dispose();
            Hold = new NativeArray<float3>(X, Allocator.Persistent);
        }

        /// <summary>True when particle <paramref name="i"/> is frozen.</summary>
        public bool IsFrozen(int i) => (Flags[i] & ClothFlags.Frozen) != 0;

        /// <summary>Frozen particles now.</summary>
        public int FrozenCount { get { int c = 0; for (int i = 0; i < Count; i++) if ((Flags[i] & ClothFlags.Frozen) != 0) c++; return c; } }

        /// <summary>
        /// Freezes particle <paramref name="i"/> where it is now (kinematic at <see cref="Hold"/>); a pinned, stray or kinematic
        /// particle is not frozen. Wakes the instance (it wakes as a whole at the end of the next substep). True when it froze.
        /// </summary>
        public bool Freeze(int i)
        {
            byte f = Flags[i];
            if ((f & (ClothFlags.Pinned | ClothFlags.Stray)) != 0 || InvMass[i] <= 0f) return false;
            EnsureHold();
            Hold[i] = X[i];
            Flags[i] = (byte)((f & ~ClothFlags.Asleep) | ClothFlags.Frozen | ClothFlags.Wake);
            Sleep[i] = 0;
            V[i] = float3.zero;
            return true;
        }

        /// <summary>Thaws particle <paramref name="i"/> (free again where it is held); wakes the instance. True when it was frozen.</summary>
        public bool Thaw(int i)
        {
            byte f = Flags[i];
            if ((f & ClothFlags.Frozen) == 0) return false;
            Flags[i] = (byte)((f & ~ClothFlags.Frozen) | ClothFlags.Wake);
            Sleep[i] = 0;
            V[i] = float3.zero;
            return true;
        }

        /// <summary>Every free particle frozen where it is (freeze all); the count frozen by this call.</summary>
        public int FreezeAll() { int c = 0; for (int i = 0; i < Count; i++) if ((Flags[i] & ClothFlags.Frozen) == 0 && Freeze(i)) c++; return c; }

        /// <summary>Every frozen particle thawed; the count.</summary>
        public int ThawAll() { int c = 0; for (int i = 0; i < Count; i++) if (Thaw(i)) c++; return c; }

        /// <summary>Every frozen particle held where it is now (an edit solve's start after the particles were placed, e.g. at
        /// the drape carried to a new pose); a frozen particle's position is its hold from then on.</summary>
        public void HoldFrozenHere()
        {
            if (FrozenCount == 0) return;
            EnsureHold();
            for (int i = 0; i < Count; i++) if ((Flags[i] & ClothFlags.Frozen) != 0) Hold[i] = X[i];
        }

        public void Dispose()
        {
            void D<T>(ref NativeArray<T> a) where T : struct { if (a.IsCreated) a.Dispose(); a = default; }
            D(ref X); D(ref P); D(ref V); D(ref X0); D(ref Anchor); D(ref AnchorOut); D(ref InvMass); D(ref MaxDistance); D(ref Flags); D(ref Sleep);
            D(ref LraTarget); D(ref LraRest); D(ref ContactTarget); D(ref Accum); D(ref AccumCount); D(ref Stats);
            D(ref Hold); D(ref EdgeTarget); D(ref BendTarget); D(ref AttachTarget);
            if (TearReport.IsCreated) TearReport.Dispose();
            TearReport = default;
            if (SelfHash.IsCreated) { for (int k = 0; k < SelfHash.Length; k++) SelfHash[k].Dispose(); SelfHash.Dispose(); }
            if (SelfHashCell.IsCreated) { SelfHashCell[0].Dispose(); SelfHashCell.Dispose(); }
        }

        struct HeapItem
        {
            public float D;
            public int Src, Node;
            public bool Less(HeapItem o) => D < o.D || (D == o.D && (Src < o.Src || (Src == o.Src && Node < o.Node)));
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct LraJob : IJob
        {
            [ReadOnly] public NativeArray<int2> Edges;
            [ReadOnly] public NativeArray<float> EdgeRest;
            [ReadOnly] public NativeArray<int> RingStart, Ring;
            [ReadOnly] public NativeArray<float> InvMass;
            [ReadOnly] public NativeArray<byte> Flags;
            public NativeArray<int> Target;
            public NativeArray<float> Rest;
            public NativeArray<int> Count;

            float EdgeLength(int a, int b)
            {
                int lo = math.min(a, b), hi = math.max(a, b);
                // the edges are sorted by (lo, hi)
                int l = 0, h = Edges.Length - 1;
                while (l <= h)
                {
                    int m = (l + h) >> 1;
                    int2 e = Edges[m];
                    if (e.x < lo || (e.x == lo && e.y < hi)) l = m + 1;
                    else if (e.x == lo && e.y == hi) return EdgeRest[m];
                    else h = m - 1;
                }
                return 0f;
            }

            public void Execute()
            {
                int n = Target.Length;
                var dist = new NativeArray<float>(n, Allocator.Temp);
                var src = new NativeArray<int>(n, Allocator.Temp);
                var heap = new NativeList<HeapItem>(n, Allocator.Temp);
                bool any = false;
                for (int i = 0; i < n; i++)
                {
                    dist[i] = float.MaxValue; src[i] = -1; Target[i] = -1; Rest[i] = 0f;
                    if ((Flags[i] & ClothFlags.Pinned) != 0 && (Flags[i] & ClothFlags.Stray) == 0) { dist[i] = 0f; src[i] = i; Push(heap, new HeapItem { D = 0f, Src = i, Node = i }); any = true; }
                }
                int count = 0;
                if (any)
                {
                    while (heap.Length > 0)
                    {
                        var it = Pop(heap);
                        if (it.D != dist[it.Node] || it.Src != src[it.Node]) continue;
                        for (int k = RingStart[it.Node]; k < RingStart[it.Node + 1]; k++)
                        {
                            int j = Ring[k];
                            float nd = it.D + EdgeLength(it.Node, j);
                            if (nd < dist[j] || (nd == dist[j] && it.Src < src[j]))
                            {
                                dist[j] = nd; src[j] = it.Src;
                                Push(heap, new HeapItem { D = nd, Src = it.Src, Node = j });
                            }
                        }
                    }
                    // a detached particle (7.3) gets no long-range attachment
                    for (int i = 0; i < n; i++)
                        if (InvMass[i] > 0f && src[i] >= 0 && src[i] != i && (Flags[i] & ClothFlags.Detached) == 0) { Target[i] = src[i]; Rest[i] = dist[i]; count++; }
                }
                Count[0] = count;
                dist.Dispose(); src.Dispose(); heap.Dispose();
            }

            static void Push(NativeList<HeapItem> h, HeapItem x)
            {
                h.Add(x);
                int i = h.Length - 1;
                while (i > 0)
                {
                    int p = (i - 1) >> 1;
                    if (!h[i].Less(h[p])) break;
                    var t = h[i]; h[i] = h[p]; h[p] = t; i = p;
                }
            }

            static HeapItem Pop(NativeList<HeapItem> h)
            {
                var top = h[0];
                int last = h.Length - 1;
                h[0] = h[last];
                h.RemoveAt(last);
                int i = 0, n = h.Length;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, m = i;
                    if (l < n && h[l].Less(h[m])) m = l;
                    if (r < n && h[r].Less(h[m])) m = r;
                    if (m == i) break;
                    var t = h[i]; h[i] = h[m]; h[m] = t; i = m;
                }
                return top;
            }
        }
    }

    /// <summary>Breakable seams and buttons of an instance (particle pairs from render vertex pairs). A seam of kind
    /// <see cref="KindStepEnd"/> tests its break once per step, on the step's end positions (after the last substep's grabs and
    /// contacts); every other kind tests it at each of its projections (7.1).</summary>
    public sealed class ClothSeams : IDisposable
    {
        /// <summary>The kind whose break is tested at the step's end: a fastened button (7.2 trial, the lead's ruling: a transient
        /// inside a substep does not break it; its distance at the step's end does).</summary>
        public const byte KindStepEnd = 2;
        public NativeArray<int2> Pairs;
        public NativeArray<float> Rest, Break;
        public NativeArray<byte> Kind;
        /// <summary>1 when broken (never solved again; part of the state).</summary>
        public NativeArray<byte> Broken;
        public ClothBatches Batches;
        public int Count => Pairs.IsCreated ? Pairs.Length : 0;
        /// <summary>Seams whose two ends weld into one particle: kept as inert slots (length 0, never move or break) so a kernel seam's index is its
        /// definition index.</summary>
        public int Inert { get; private set; }

        public static ClothSeams Empty(int particles) => Make(new int2[0], new float[0], new byte[0], null, particles);

        /// <summary>
        /// Seams from render vertex pairs, one per pair in order (a pair whose ends weld into one particle stays as an inert
        /// slot, counted in <see cref="Inert"/>); rests from the graph's reference shape.
        /// </summary>
        public static ClothSeams FromRenderPairs(ClothGraph g, int2[] vertexPairs, float[] breakRatio, byte[] kind)
        {
            var pairs = new System.Collections.Generic.List<int2>();
            var br = new System.Collections.Generic.List<float>();
            var kd = new System.Collections.Generic.List<byte>();
            int inert = 0;
            for (int k = 0; k < vertexPairs.Length; k++)
            {
                int a = g.RenderToParticle[vertexPairs[k].x], b = g.RenderToParticle[vertexPairs[k].y];
                if (a == b) inert++;
                pairs.Add(new int2(a, b)); br.Add(breakRatio != null && k < breakRatio.Length ? breakRatio[k] : 1.5f); kd.Add(kind != null && k < kind.Length ? kind[k] : (byte)0);
            }
            var s = Make(pairs.ToArray(), br.ToArray(), kd.ToArray(), g, g.ParticleCount);
            s.Inert = inert;
            return s;
        }

        static ClothSeams Make(int2[] pairs, float[] br, byte[] kind, ClothGraph g, int particles)
        {
            var s = new ClothSeams
            {
                Pairs = new NativeArray<int2>(pairs, Allocator.Persistent),
                Break = new NativeArray<float>(br, Allocator.Persistent),
                Kind = new NativeArray<byte>(kind, Allocator.Persistent),
                Rest = new NativeArray<float>(pairs.Length, Allocator.Persistent),
                Broken = new NativeArray<byte>(pairs.Length, Allocator.Persistent),
            };
            if (g != null) for (int k = 0; k < pairs.Length; k++) s.Rest[k] = RestOf(g.Reference, pairs[k]);
            s.Batches = ClothGraph.Colour(s.Pairs, particles);
            return s;
        }

        static float RestOf(NativeArray<float3> x, int2 p) => math.distance(x[p.x], x[p.y]);

        public int BrokenCount { get { int c = 0; for (int i = 0; i < Count; i++) if (Broken[i] != 0) c++; return c; } }

        public void Dispose()
        {
            if (Pairs.IsCreated) Pairs.Dispose();
            if (Rest.IsCreated) Rest.Dispose();
            if (Break.IsCreated) Break.Dispose();
            if (Kind.IsCreated) Kind.Dispose();
            if (Broken.IsCreated) Broken.Dispose();
            Batches.Dispose();
        }
    }

    /// <summary>The grabs of an instance: each a set of particles around a centre with falloff weights and offsets, pulled
    /// towards a target that moves from <see cref="Target0"/> to <see cref="Target1"/> over a step's substeps.</summary>
    public sealed class ClothGrabs : IDisposable
    {
        /// <summary>The default grab compliance (the lead's ruling: a grab holds firmly; the spec's 1e-6 left 0.016 under load).</summary>
        public const float DefaultCompliance = 1e-7f;

        /// <summary>Set of grab g: Particle[Start[g] .. Start[g + 1]) with weights and offsets from the centre.</summary>
        public NativeList<int> Start, Particle;
        public NativeList<float> Weight;
        public NativeList<float3> Offset;
        public NativeList<float3> Target0, Target1;
        public NativeList<float> Compliance;
        /// <summary>Each grab's summed |λ| / h² over its particles in the last substep (the force a later phase needs).</summary>
        public NativeList<float> Force;
        public NativeList<int> Id;

        public ClothGrabs()
        {
            Start = new NativeList<int>(4, Allocator.Persistent); Start.Add(0);
            Particle = new NativeList<int>(16, Allocator.Persistent);
            Weight = new NativeList<float>(16, Allocator.Persistent);
            Offset = new NativeList<float3>(16, Allocator.Persistent);
            Target0 = new NativeList<float3>(4, Allocator.Persistent);
            Target1 = new NativeList<float3>(4, Allocator.Persistent);
            Compliance = new NativeList<float>(4, Allocator.Persistent);
            Force = new NativeList<float>(4, Allocator.Persistent);
            Id = new NativeList<int>(4, Allocator.Persistent);
        }

        public int Count => Id.Length;

        /// <summary>
        /// Grabs the particles within <paramref name="radius"/> of particle <paramref name="centre"/> (positions now),
        /// weighted by a smooth falloff (1 at the centre, 0 at the radius), each keeping its offset from the centre; wakes
        /// them and marks them grabbed. Kinematic and frozen particles are not taken. Returns the number of particles taken.
        /// </summary>
        public int Add(int id, ClothState s, int centre, float radius, float compliance = DefaultCompliance)
        {
            float3 c = s.X[centre];
            int taken = 0;
            for (int i = 0; i < s.Count; i++)
            {
                if (s.InvMass[i] <= 0f) continue;
                if ((s.Flags[i] & ClothFlags.Frozen) != 0) continue;
                float d = math.distance(s.X[i], c);
                if (i != centre && d >= radius) continue;
                float t = radius > 0f ? math.saturate(d / radius) : 0f;
                float w = i == centre ? 1f : 1f - t * t * (3f - 2f * t);
                if (w <= 0f) continue;
                Particle.Add(i); Weight.Add(w); Offset.Add(s.X[i] - c);
                s.Wake(i);
                s.Flags[i] = (byte)(s.Flags[i] | ClothFlags.Grabbed);
                taken++;
            }
            Start.Add(Particle.Length);
            Target0.Add(c); Target1.Add(c); Compliance.Add(compliance); Force.Add(0f); Id.Add(id);
            return taken;
        }

        /// <summary>Moves a grab's target; the next step goes from the old target to this one over its substeps.</summary>
        public void MoveTo(int id, float3 target)
        {
            int g = Id.AsArray().IndexOf(id);
            if (g < 0) return;
            Target0[g] = Target1[g];
            Target1[g] = target;
        }

        /// <summary>Holds every target where it is (the next step does not move them).</summary>
        public void Hold()
        {
            for (int g = 0; g < Count; g++) Target0[g] = Target1[g];
        }

        /// <summary>Releases a grab (its particles lose the grabbed flag unless another grab holds them).</summary>
        public void Release(int id, ClothState s)
        {
            int g = Id.AsArray().IndexOf(id);
            if (g < 0) return;
            int a = Start[g], b = Start[g + 1], len = b - a;
            for (int k = a; k < b; k++) s.Flags[Particle[k]] = (byte)(s.Flags[Particle[k]] & ~ClothFlags.Grabbed);
            Particle.RemoveRange(a, len); Weight.RemoveRange(a, len); Offset.RemoveRange(a, len);
            Start.RemoveAt(g + 1);
            for (int k = g + 1; k < Start.Length; k++) Start[k] -= len;
            Target0.RemoveAt(g); Target1.RemoveAt(g); Compliance.RemoveAt(g); Force.RemoveAt(g); Id.RemoveAt(g);
            for (int h = 0; h < Count; h++)
                for (int k = Start[h]; k < Start[h + 1]; k++) s.Flags[Particle[k]] = (byte)(s.Flags[Particle[k]] | ClothFlags.Grabbed);
            // a release wakes the instance
            if (len > 0 && s.Count > 0) s.Wake(0);
        }

        public void Dispose()
        {
            Start.Dispose(); Particle.Dispose(); Weight.Dispose(); Offset.Dispose(); Target0.Dispose(); Target1.Dispose(); Compliance.Dispose(); Force.Dispose(); Id.Dispose();
        }
    }
}
