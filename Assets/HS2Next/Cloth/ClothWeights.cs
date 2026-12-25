// Weight re-paint (the first stage of Abdrashitov, Raichstat, Monsen and Hill 2023, robust skin weights transfer): each
// particle (or each render vertex, TransferPerVertex) takes the closest point on the source's triangles; it is accepted when
// that point is within the reach and the angle between the particle's normal and the source's normal at that point (the
// triangle's vertex normals interpolated by the barycentric coordinates, as the paper's) is at most 60 degrees, and then
// takes the triangle's corner weights blended by the barycentric coordinates (summed per bone; the four largest kept,
// influences below 1e-5 dropped as rounding, renormalised). In place of
// the paper's inpainting, the particles not accepted are filled sweep after sweep (at most 200) with the mean weight set of
// their accepted or filled edge neighbours; a particle no sweep reaches (an island without an accepted particle) takes its
// closest point's weights without the thresholds. Bone indices are the caller's (the target renderer's bones followed by
// the added ones); a source influence whose index is below 0 names a bone that was not found: it is dropped and counted,
// and a particle left without any influence keeps its old weights. Burst jobs.
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>The source of a re-paint, at the request frame.</summary>
    public struct ClothWeightsSource
    {
        /// <summary>The source's vertex positions (world).</summary>
        public NativeArray<float3> Positions;
        /// <summary>The source's triangles (vertex triples).</summary>
        public NativeArray<int> Indices;
        /// <summary>Per source vertex: four bone indices into the target's bone list (below 0: a bone not found) and the weights.</summary>
        public NativeArray<int4> BoneIndex;
        public NativeArray<float4> BoneWeight;
    }

    /// <summary>What a re-paint did (per particle counts).</summary>
    public struct ClothWeightsResult
    {
        /// <summary>Particles accepted by the closest point (within the reach and the angle).</summary>
        public int Accepted;
        /// <summary>Particles filled from their neighbours.</summary>
        public int Filled;
        /// <summary>Particles that took their closest point's weights without the thresholds.</summary>
        public int Closest;
        /// <summary>Particles left without an influence (old weights kept).</summary>
        public int Kept;
        /// <summary>Source influences dropped (their bone was not found), summed over the particles that read them.</summary>
        public int Dropped;
        /// <summary>Fill sweeps run.</summary>
        public int Sweeps;
        /// <summary>The accepted particles' distances to their closest points (units).</summary>
        public double MeanDistance, MaxDistance;
        public double Ms;
    }

    public static class ClothWeights
    {
        /// <summary>The default reach (units).</summary>
        public const float DefaultReach = 0.3f;
        /// <summary>The largest angle (degrees) between a particle's normal and the source triangle's normal.</summary>
        public const float MaxAngle = 60f;
        /// <summary>At most this many fill sweeps.</summary>
        public const int MaxSweeps = 200;
        /// <summary>An influence below this after the blend is rounding, not paint: dropped, the rest renormalised.</summary>
        public const float MinInfluence = 1e-5f;

        /// <summary>Per particle status after <see cref="Transfer"/>.</summary>
        public const byte Accepted = 1, Filled = 2, Closest = 3, Kept = 4;

        /// <summary>
        /// Re-paints the weights of <paramref name="graph"/>'s particles at <paramref name="positions"/> (world, now) from
        /// <paramref name="source"/>. <paramref name="oldIndex"/> / <paramref name="oldWeight"/>: the particles' weights before
        /// (default: the graph's); out per particle: four bone indices and weights (largest first; an unused slot is index 0,
        /// weight 0) and the status (<see cref="Accepted"/>, <see cref="Filled"/>, <see cref="Closest"/>, <see cref="Kept"/>).
        /// </summary>
        public static ClothWeightsResult Transfer(ClothGraph graph, NativeArray<float3> positions, in ClothWeightsSource source, float reach,
                                                  NativeArray<int4> oldIndex, NativeArray<float4> oldWeight,
                                                  NativeArray<int4> outIndex, NativeArray<float4> outWeight, NativeArray<byte> status)
        {
            int np = graph.ParticleCount;
            if (positions.Length != np || outIndex.Length != np || outWeight.Length != np || status.Length != np)
                throw new ArgumentException("weights: positions " + positions.Length + ", out " + outIndex.Length + " / " + outWeight.Length + ", status " + status.Length + " for " + np + " particles");
            return Run(graph, positions, source, reach, false, default, oldIndex.IsCreated ? oldIndex : graph.BoneIndex, oldWeight.IsCreated ? oldWeight : graph.BoneWeight,
                       outIndex, outWeight, status, default);
        }

        /// <summary>
        /// <see cref="Transfer"/> with a result per render vertex (the lead's ruling after DO5): each render vertex takes the closest point at its
        /// particle's position, its own normal (area-weighted over <paramref name="renderIndices"/>, the render mesh's triangles, at the particles'
        /// positions) in the 60 degree test (ties at one distance to a triangle of <paramref name="ownSource"/>[v], its own source vertex when the garment is
        /// re-painted from itself, else -1); a rejected render vertex takes an accepted sibling's result (the first in render order), and the fill
        /// and the threshold-free closest point run per particle only where every render vertex was rejected. <paramref name="oldIndex"/> /
        /// <paramref name="oldWeight"/>, the outputs and <paramref name="status"/> are per render vertex (<see cref="ClothGraph.RenderToParticle"/>).
        /// The counts are of render vertices (accepted, kept) and of particles (filled, closest).
        /// </summary>
        public static ClothWeightsResult TransferPerVertex(ClothGraph graph, NativeArray<float3> positions, in ClothWeightsSource source, float reach,
                                                           NativeArray<int> renderIndices, NativeArray<int> ownSource, NativeArray<int4> oldIndex, NativeArray<float4> oldWeight,
                                                           NativeArray<int4> outIndex, NativeArray<float4> outWeight, NativeArray<byte> status)
        {
            int np = graph.ParticleCount, nv = graph.RenderToParticle.Length;
            if (positions.Length != np) throw new ArgumentException("weights: positions " + positions.Length + " for " + np + " particles");
            if (ownSource.Length != nv || oldIndex.Length != nv || oldWeight.Length != nv || outIndex.Length != nv || outWeight.Length != nv || status.Length != nv)
                throw new ArgumentException("weights: per render vertex arrays of " + ownSource.Length + " / " + oldIndex.Length + " / " + oldWeight.Length + " / " + outIndex.Length + " / " + outWeight.Length + " / " + status.Length + " for " + nv + " render vertices");
            return Run(graph, positions, source, reach, true, ownSource, oldIndex, oldWeight, outIndex, outWeight, status, renderIndices);
        }

        static ClothWeightsResult Run(ClothGraph graph, NativeArray<float3> positions, in ClothWeightsSource source, float reach, bool perVertex, NativeArray<int> ownSource,
                                      NativeArray<int4> oi, NativeArray<float4> ow, NativeArray<int4> outIndex, NativeArray<float4> outWeight, NativeArray<byte> status,
                                      NativeArray<int> renderIndices)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int np = graph.ParticleCount;
            if (source.BoneIndex.Length != source.Positions.Length || source.BoneWeight.Length != source.Positions.Length)
                throw new ArgumentException("weights: the source has " + source.Positions.Length + " vertices and " + source.BoneIndex.Length + " / " + source.BoneWeight.Length + " weights");
            int nu = perVertex ? graph.RenderToParticle.Length : np;
            int ns = source.Indices.Length / 3;
            var tris = new NativeArray<int3>(ns, Allocator.TempJob);
            var triNormal = new NativeArray<float3>(ns, Allocator.TempJob);
            var sourceNormal = new NativeArray<float3>(source.Positions.Length, Allocator.TempJob);
            var normals = new NativeArray<float3>(np, Allocator.TempJob);
            var unitParticle = new NativeArray<int>(nu, Allocator.TempJob);
            var unitNormal = new NativeArray<float3>(nu, Allocator.TempJob);
            var own = new NativeArray<int>(perVertex ? nu : 0, Allocator.TempJob);
            var best = new NativeArray<int>(nu, Allocator.TempJob);
            var bary = new NativeArray<float3>(nu, Allocator.TempJob);
            var dist = new NativeArray<float>(nu, Allocator.TempJob);
            var hash = new NativeArray<UnsafeList<int>>(2, Allocator.TempJob);
            var hashCell = new NativeArray<UnsafeList<int3>>(1, Allocator.TempJob);
            var info = new NativeArray<float>(2, Allocator.TempJob);
            var stats = new NativeArray<double>(8, Allocator.TempJob);
            hash[0] = new UnsafeList<int>(64, Allocator.TempJob);
            hash[1] = new UnsafeList<int>(64, Allocator.TempJob);
            hashCell[0] = new UnsafeList<int3>(64, Allocator.TempJob);
            try
            {
                for (int u = 0; u < nu; u++) unitParticle[u] = perVertex ? graph.RenderToParticle[u] : u;
                if (perVertex) NativeArray<int>.Copy(ownSource, own);
                new PrepareJob
                {
                    Indices = source.Indices, SourcePositions = source.Positions, Tris = tris, TriNormal = triNormal, SourceNormal = sourceNormal, Count = ns,
                    Positions = positions, GraphTris = graph.Triangles, Normals = normals, Reach = reach,
                    Hash = hash, HashCell = hashCell, Info = info,
                }.Run();
                // each unit's own normal: a particle's over the welded graph; a render vertex's over its render triangles at its particle's position
                if (perVertex && renderIndices.IsCreated && renderIndices.Length >= 3)
                {
                    var vpos = new NativeArray<float3>(nu, Allocator.TempJob);
                    var rtri = new NativeArray<int3>(renderIndices.Length / 3, Allocator.TempJob);
                    try
                    {
                        for (int u = 0; u < nu; u++) vpos[u] = positions[unitParticle[u]];
                        for (int t = 0; t < rtri.Length; t++) rtri[t] = new int3(renderIndices[3 * t], renderIndices[3 * t + 1], renderIndices[3 * t + 2]);
                        ClothPorts.AreaNormals(vpos, rtri, unitNormal);
                    }
                    finally { vpos.Dispose(); rtri.Dispose(); }
                }
                else for (int u = 0; u < nu; u++) unitNormal[u] = normals[unitParticle[u]];
                new ClosestJob
                {
                    SourcePositions = source.Positions, Tris = tris, TriNormal = triNormal, SourceNormal = sourceNormal, Count = ns, Positions = positions,
                    UnitParticle = unitParticle, Own = own, UnitNormal = unitNormal,
                    Hash = hash, HashCell = hashCell, Info = info, Reach = reach, MaxAngleDeg = MaxAngle,
                    Best = best, Bary = bary, Dist = dist,
                }.Schedule(nu, 64).Complete();
                new BlendJob
                {
                    SourcePositions = source.Positions, Tris = tris, Count = ns, SourceIndex = source.BoneIndex, SourceWeight = source.BoneWeight,
                    Positions = positions, RingStart = graph.RingStart, Ring = graph.Ring, OldIndex = oi, OldWeight = ow, UnitParticle = unitParticle,
                    Best = best, Bary = bary, Dist = dist, OutIndex = outIndex, OutWeight = outWeight, Status = status, Stats = stats,
                }.Run();
                return new ClothWeightsResult
                {
                    Accepted = (int)stats[0], Filled = (int)stats[1], Closest = (int)stats[2], Kept = (int)stats[3], Dropped = (int)stats[4], Sweeps = (int)stats[5],
                    MeanDistance = stats[0] > 0 ? stats[6] / stats[0] : 0.0, MaxDistance = stats[7], Ms = sw.Elapsed.TotalMilliseconds,
                };
            }
            finally
            {
                hash[0].Dispose(); hash[1].Dispose(); hashCell[0].Dispose();
                tris.Dispose(); triNormal.Dispose(); sourceNormal.Dispose(); normals.Dispose(); unitParticle.Dispose(); unitNormal.Dispose(); own.Dispose(); best.Dispose(); bary.Dispose(); dist.Dispose();
                hash.Dispose(); hashCell.Dispose(); info.Dispose(); stats.Dispose();
            }
        }

        /// <summary>The closest point of the source triangles to <paramref name="p"/> over every triangle (ties to the lower
        /// index): its triangle (-1 when none), barycentric weights and distance.</summary>
        internal static int ClosestAll(float3 p, NativeArray<float3> sv, NativeArray<int3> tris, int count, out float3 bary, out float dist)
        {
            int best = -1; float bd = float.MaxValue; bary = float3.zero;
            for (int t = 0; t < count; t++)
            {
                int3 f = tris[t];
                float3 q = ClothMath.ClosestOnTriangle(p, sv[f.x], sv[f.y], sv[f.z], out float3 b);
                float d = math.distancesq(p, q);
                if (d < bd) { bd = d; best = t; bary = b; }
            }
            dist = best >= 0 ? math.sqrt(bd) : float.MaxValue;
            return best;
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct PrepareJob : IJob
        {
            [ReadOnly] public NativeArray<int> Indices;
            [ReadOnly] public NativeArray<float3> SourcePositions;
            public NativeArray<int3> Tris;
            public NativeArray<float3> TriNormal;
            public NativeArray<float3> SourceNormal;
            public int Count;
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<int3> GraphTris;
            public NativeArray<float3> Normals;
            public float Reach;
            public NativeArray<UnsafeList<int>> Hash;
            public NativeArray<UnsafeList<int3>> HashCell;
            public NativeArray<float> Info;

            public void Execute()
            {
                double sum = 0; int ne = 0;
                for (int t = 0; t < Count; t++)
                {
                    int3 f = new int3(Indices[3 * t], Indices[3 * t + 1], Indices[3 * t + 2]);
                    Tris[t] = f;
                    float3 a = SourcePositions[f.x], b = SourcePositions[f.y], c = SourcePositions[f.z];
                    float3 n = math.cross(b - a, c - a);
                    float l = math.length(n);
                    TriNormal[t] = l > 1e-20f ? n / l : float3.zero;
                    sum += math.distance(a, b) + math.distance(b, c) + math.distance(c, a); ne += 3;
                }
                ClothPorts.AreaNormals(Positions, GraphTris, Normals);
                ClothPorts.AreaNormals(SourcePositions, Tris, SourceNormal);
                float cell = ne > 0 ? (float)(2.0 * sum / ne) : 1f;
                cell = math.max(cell, Reach);
                if (!(cell > 0f)) cell = 1f;
                Info[0] = cell;
                var start = Hash[0]; var entry = Hash[1]; var entryCell = HashCell[0];
                ClothCollision.BuildTriangleHash(SourcePositions, Tris, cell, Reach, ref start, ref entry, ref entryCell, out int mask);
                Hash[0] = start; Hash[1] = entry; HashCell[0] = entryCell;
                Info[1] = mask;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ClosestJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> SourcePositions;
            [ReadOnly] public NativeArray<int3> Tris;
            [ReadOnly] public NativeArray<float3> TriNormal, SourceNormal;
            public int Count;
            [ReadOnly] public NativeArray<float3> Positions;
            /// <summary>Per unit (a particle or a render vertex): its particle; per render vertex its own source vertex (empty for particles).</summary>
            [ReadOnly] public NativeArray<int> UnitParticle, Own;
            /// <summary>Per unit: its own normal (a particle's over the welded graph, a render vertex's over its render triangles).</summary>
            [ReadOnly] public NativeArray<float3> UnitNormal;
            [ReadOnly] public NativeArray<UnsafeList<int>> Hash;
            [ReadOnly] public NativeArray<UnsafeList<int3>> HashCell;
            [ReadOnly] public NativeArray<float> Info;
            public float Reach, MaxAngleDeg;
            public NativeArray<int> Best;
            public NativeArray<float3> Bary;
            public NativeArray<float> Dist;

            public void Execute(int i)
            {
                Best[i] = -1; Bary[i] = float3.zero; Dist[i] = float.MaxValue;
                if (Count == 0) return;
                float cell = Info[0];
                int mask = (int)Info[1];
                var start = Hash[0]; var entry = Hash[1]; var cells = HashCell[0];
                int pi = UnitParticle[i];
                int own = Own.Length > 0 ? Own[i] : -1;
                float3 p = Positions[pi];
                int3 c = (int3)math.floor(p / cell);
                int bk = ClothCollision.Bucket(c, mask);
                int best = -1; float bd = float.MaxValue; float3 bb = float3.zero; bool bestOwn = false;
                for (int k = start[bk]; k < start[bk + 1]; k++)
                {
                    if (math.any(cells[k] != c)) continue;
                    int t = entry[k];
                    int3 f = Tris[t];
                    float3 q = ClothMath.ClosestOnTriangle(p, SourcePositions[f.x], SourcePositions[f.y], SourcePositions[f.z], out float3 b);
                    float d = math.distancesq(p, q);
                    bool isOwn = own >= 0 && math.any(f == own);
                    // ties at one distance: a triangle of the render vertex's own source vertex first, then the lower index
                    if (d < bd || (d == bd && ((isOwn && !bestOwn) || (isOwn == bestOwn && t < best)))) { bd = d; best = t; bb = b; bestOwn = isOwn; }
                }
                if (best < 0) return;
                float dist = math.sqrt(bd);
                if (!(dist <= Reach)) return;
                // the source's normal at the closest point: its triangle's vertex normals blended by the barycentric coordinates
                int3 fb = Tris[best];
                float3 sn = bb.x * SourceNormal[fb.x] + bb.y * SourceNormal[fb.y] + bb.z * SourceNormal[fb.z];
                float snl = math.length(sn);
                sn = snl > 1e-20f ? sn / snl : TriNormal[best];
                if (!(math.dot(UnitNormal[i], sn) >= math.cos(math.radians(MaxAngleDeg)))) return;
                Best[i] = best; Bary[i] = bb; Dist[i] = dist;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct BlendJob : IJob
        {
            [ReadOnly] public NativeArray<float3> SourcePositions;
            [ReadOnly] public NativeArray<int3> Tris;
            public int Count;
            [ReadOnly] public NativeArray<int4> SourceIndex;
            [ReadOnly] public NativeArray<float4> SourceWeight;
            [ReadOnly] public NativeArray<float3> Positions;
            [ReadOnly] public NativeArray<int> RingStart, Ring;
            [ReadOnly] public NativeArray<int4> OldIndex;
            [ReadOnly] public NativeArray<float4> OldWeight;
            [ReadOnly] public NativeArray<int> UnitParticle;
            [ReadOnly] public NativeArray<int> Best;
            [ReadOnly] public NativeArray<float3> Bary;
            [ReadOnly] public NativeArray<float> Dist;
            public NativeArray<int4> OutIndex;
            public NativeArray<float4> OutWeight;
            public NativeArray<byte> Status;
            public NativeArray<double> Stats;

            /// <summary>Adds w to bone b in the per-bone sums (first seen first).</summary>
            static void Add(NativeList<int> bones, NativeList<float> sums, int b, float w)
            {
                for (int k = 0; k < bones.Length; k++) if (bones[k] == b) { sums[k] = sums[k] + w; return; }
                bones.Add(b); sums.Add(w);
            }

            /// <summary>The four largest sums (ties to the lower bone), renormalised; false when they sum to 0.</summary>
            static bool Top4(NativeList<int> bones, NativeList<float> sums, out int4 bi, out float4 bw)
            {
                bi = int4.zero; bw = float4.zero;
                int4 taken = new int4(-1);
                for (int s = 0; s < 4; s++)
                {
                    int pick = -1;
                    for (int k = 0; k < bones.Length; k++)
                    {
                        if (math.any(taken == k) || !(sums[k] > 0f)) continue;
                        if (pick < 0 || sums[k] > sums[pick] || (sums[k] == sums[pick] && bones[k] < bones[pick])) pick = k;
                    }
                    if (pick < 0) break;
                    taken[s] = pick;
                    bi[s] = bones[pick]; bw[s] = sums[pick];
                }
                float total = bw.x + bw.y + bw.z + bw.w;
                if (!(total > 0f)) { bi = int4.zero; bw = float4.zero; return false; }
                bw /= total;
                // an influence below MinInfluence is rounding (a closest point a hair off its vertex), not paint: dropped, the rest renormalised
                bool drop = false;
                for (int s = 0; s < 4; s++) if (bw[s] > 0f && bw[s] < MinInfluence) { bw[s] = 0f; bi[s] = 0; drop = true; }
                if (drop)
                {
                    total = bw.x + bw.y + bw.z + bw.w;
                    if (!(total > 0f)) { bi = int4.zero; bw = float4.zero; return false; }
                    bw /= total;
                }
                return true;
            }

            /// <summary>The barycentric blend of triangle t's corner weights; counts the dropped influences.</summary>
            bool Blend(int t, float3 b, NativeList<int> bones, NativeList<float> sums, ref int dropped, out int4 bi, out float4 bw)
            {
                bones.Clear(); sums.Clear();
                int3 f = Tris[t];
                for (int k = 0; k < 3; k++)
                {
                    float bk = b[k];
                    if (!(bk > 0f)) continue;
                    int v = f[k];
                    int4 si = SourceIndex[v]; float4 sw = SourceWeight[v];
                    for (int j = 0; j < 4; j++)
                    {
                        if (!(sw[j] > 0f)) continue;
                        if (si[j] < 0) { dropped++; continue; }
                        Add(bones, sums, si[j], bk * sw[j]);
                    }
                }
                return Top4(bones, sums, out bi, out bw);
            }

            public void Execute()
            {
                int np = Positions.Length, nu = UnitParticle.Length;
                var bones = new NativeList<int>(16, Allocator.Temp);
                var sums = new NativeList<float>(16, Allocator.Temp);
                // per particle: its weights for the fill (the first accepted unit's), 1 when it has them, the state the rejected units take
                var pIndex = new NativeArray<int4>(np, Allocator.Temp);
                var pWeight = new NativeArray<float4>(np, Allocator.Temp);
                var assigned = new NativeArray<byte>(np, Allocator.Temp);
                var pStatus = new NativeArray<byte>(np, Allocator.Temp);
                var pKept = new NativeArray<byte>(np, Allocator.Temp);
                var was = new NativeArray<byte>(np, Allocator.Temp);
                int accepted = 0, filled = 0, closest = 0, kept = 0, dropped = 0, sweeps = 0;
                double sumDist = 0, maxDist = 0;
                for (int u = 0; u < nu; u++)
                {
                    Status[u] = 0;
                    OutIndex[u] = OldIndex[u]; OutWeight[u] = OldWeight[u];
                    if (Best[u] < 0) continue;
                    int p = UnitParticle[u];
                    if (Blend(Best[u], Bary[u], bones, sums, ref dropped, out int4 bi, out float4 bw))
                    {
                        OutIndex[u] = bi; OutWeight[u] = bw; Status[u] = Accepted;
                        if (assigned[p] == 0) { pIndex[p] = bi; pWeight[p] = bw; assigned[p] = 1; pStatus[p] = Accepted; }
                    }
                    else { Status[u] = Kept; pKept[p] = 1; }
                    accepted++;
                    sumDist += Dist[u];
                    maxDist = math.max(maxDist, Dist[u]);
                }
                // fill, per particle only where no unit was accepted: sweep after sweep, the mean weight set of the neighbours assigned before the sweep
                for (int s = 0; s < MaxSweeps; s++)
                {
                    for (int i = 0; i < np; i++) was[i] = assigned[i];
                    int added = 0;
                    for (int i = 0; i < np; i++)
                    {
                        if (was[i] != 0 || pKept[i] != 0) continue;
                        bones.Clear(); sums.Clear();
                        int n = 0;
                        for (int k = RingStart[i]; k < RingStart[i + 1]; k++)
                        {
                            int j = Ring[k];
                            if (was[j] == 0) continue;
                            n++;
                            int4 ji = pIndex[j]; float4 jw = pWeight[j];
                            for (int q = 0; q < 4; q++) if (jw[q] > 0f) Add(bones, sums, ji[q], jw[q]);
                        }
                        if (n == 0) continue;
                        float inv = 1f / n;
                        for (int k = 0; k < sums.Length; k++) sums[k] = sums[k] * inv;
                        if (Top4(bones, sums, out int4 bi, out float4 bw)) { pIndex[i] = bi; pWeight[i] = bw; pStatus[i] = Filled; assigned[i] = 1; filled++; added++; }
                    }
                    if (added == 0) break;
                    sweeps = s + 1;
                }
                // what no sweep reached: the closest point without the thresholds
                for (int i = 0; i < np; i++)
                {
                    if (assigned[i] != 0 || pKept[i] != 0) continue;
                    int t = ClosestAll(Positions[i], SourcePositions, Tris, Count, out float3 b, out _);
                    if (t >= 0 && Blend(t, b, bones, sums, ref dropped, out int4 bi, out float4 bw)) { pIndex[i] = bi; pWeight[i] = bw; pStatus[i] = Closest; assigned[i] = 1; closest++; }
                    else pKept[i] = 1;
                }
                // the units not accepted take their particle's result (an accepted sibling's, the fill's or the closest point's); none: their old weights
                for (int u = 0; u < nu; u++)
                {
                    if (Status[u] == Accepted || Status[u] == Kept) continue;
                    int p = UnitParticle[u];
                    if (assigned[p] != 0) { OutIndex[u] = pIndex[p]; OutWeight[u] = pWeight[p]; Status[u] = pStatus[p]; }
                    else Status[u] = Kept;
                }
                for (int u = 0; u < nu; u++) if (Status[u] == Kept) kept++;
                Stats[0] = accepted; Stats[1] = filled; Stats[2] = closest; Stats[3] = kept; Stats[4] = dropped; Stats[5] = sweeps; Stats[6] = sumDist; Stats[7] = maxDist;
                bones.Dispose(); sums.Dispose(); pIndex.Dispose(); pWeight.Dispose(); assigned.Dispose(); pStatus.Dispose(); pKept.Dispose(); was.Dispose();
            }
        }
    }
}
