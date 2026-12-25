// The posed body's signed distance field, baked by Burst jobs: the body and head renderers skinned on the CPU (bone
// weights, bind poses, bone matrices, the current blend-shape weights), welded per renderer by equal positions, then all
// welded within 1e-4 units in world space; a bounding volume hierarchy (median split, leaves of at most 4 triangles) with
// the dipole terms of the fast winding number (Barill et al. 2018, beta 2); exact distances within the band (closest point
// on a triangle, Ericson 5.1.5), clamped outside; band nodes signed by the tree-approximated generalised winding number
// (inside at 0.5 or more, Jacobson et al. 2013); far nodes by 6-connected components (touching the border: outside;
// enclosed: the majority of their adjacent band nodes). The grid is float32, x fastest.
// (7.4) keepWeights: one part baked in its mesh space (its skin matrices are not applied, its
// blend shapes are) whose band nodes keep the skin weights of their nearest surface point (the nearest triangle's vertex
// weights blended by the barycentric coordinates of the closest point, the 4 largest renormalised), for SkinnedField. Its
// welds and fill are separate jobs computing the same distances as the plain bake (the grid is the same to the bit); the grid is
// then kept block-sparse (8^3 blocks; a block wholly beyond the band is one value) and every bone keeps up to 16 sample vertices
// of the surface it dominates (the skinned field's start for a point with no node yet).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>One renderer of the field's surface (the body, the head, or an item's mesh in the item's own space).</summary>
    public struct BodyFieldPart
    {
        public NativeArray<float3> Vertices;
        public NativeArray<int> Indices;
        /// <summary>Per vertex bone indices and weights; with <see cref="SkinMatrices"/> unset the vertices are taken as they are.</summary>
        public NativeArray<int4> BoneIndex;
        public NativeArray<float4> BoneWeight;
        public NativeArray<float4x4> SkinMatrices;
        /// <summary>Active blend shapes: <see cref="BlendWeights"/>[k] x the deltas BlendDeltas[k x vertices + v] are added before skinning.</summary>
        public NativeArray<float3> BlendDeltas;
        public NativeArray<float> BlendWeights;
    }

    /// <summary>A node of the field's hierarchy: bounds, children (-1 for a leaf), the leaf's triangle range in the order
    /// array, and the dipole terms (vector area, area-weighted centre, radius).</summary>
    public struct BodyFieldNode
    {
        public float3 Min, Max;
        public int Left, Right, First, Count;
        public float3 AreaVector, Centre;
        public float Area, Radius;
    }

    /// <summary>The field's welded world surface and its hierarchy (kept when asked, for queries and tests).</summary>
    public struct BodyFieldMesh : IDisposable
    {
        public NativeList<float3> Vertices;
        public NativeList<int3> Triangles;
        public NativeList<BodyFieldNode> Nodes;
        /// <summary>Triangle indices in leaf order.</summary>
        public NativeList<int> Order;
        /// <summary>+1 when the triangles' normals (b - a) x (c - a) point outward, -1 when inward (the winding number is multiplied by it).</summary>
        public float Orientation;
        public const float Beta = 2f;
        /// <summary>(7.4, keepWeights only) Per welded vertex its bone indices and weights (the first welded vertex's).</summary>
        public NativeList<int4> VertexBones;
        public NativeList<float4> VertexWeights;

        public bool IsCreated => Vertices.IsCreated;

        public void Dispose()
        {
            if (Vertices.IsCreated) Vertices.Dispose();
            if (Triangles.IsCreated) Triangles.Dispose();
            if (Nodes.IsCreated) Nodes.Dispose();
            if (Order.IsCreated) Order.Dispose();
            if (VertexBones.IsCreated) VertexBones.Dispose();
            if (VertexWeights.IsCreated) VertexWeights.Dispose();
        }

        static float AabbDist2(in BodyFieldNode n, float3 q)
        {
            float3 d = math.max(math.max(n.Min - q, q - n.Max), 0f);
            return math.lengthsq(d);
        }

        /// <summary>The exact unsigned distance from q to the surface when it is under <paramref name="bound"/> (else bound),
        /// and the triangle; <paramref name="hint"/> (a triangle or -1) only seeds the search.</summary>
        public static float Nearest(NativeArray<float3> v, NativeArray<int3> tris, NativeArray<BodyFieldNode> nodes, NativeArray<int> order, float3 q, float bound, int hint, out int tri)
        {
            float best2 = bound * bound;
            tri = -1;
            if (hint >= 0)
            {
                int3 f = tris[hint];
                float d2 = math.distancesq(q, ClothMath.ClosestOnTriangle(q, v[f.x], v[f.y], v[f.z], out _));
                if (d2 < best2) { best2 = d2; tri = hint; }
            }
            if (nodes.Length == 0) return math.sqrt(best2);
            var stack = new FixedList512Bytes<int>();
            stack.Add(0);
            while (stack.Length > 0)
            {
                int ni = stack[stack.Length - 1];
                stack.RemoveAt(stack.Length - 1);
                var n = nodes[ni];
                if (AabbDist2(n, q) >= best2) continue;
                if (n.Left < 0)
                {
                    for (int k = n.First; k < n.First + n.Count; k++)
                    {
                        int t = order[k];
                        int3 f = tris[t];
                        float d2 = math.distancesq(q, ClothMath.ClosestOnTriangle(q, v[f.x], v[f.y], v[f.z], out _));
                        if (d2 < best2) { best2 = d2; tri = t; }
                    }
                    continue;
                }
                float dl = AabbDist2(nodes[n.Left], q), dr = AabbDist2(nodes[n.Right], q);
                if (dl <= dr) { stack.Add(n.Right); stack.Add(n.Left); }
                else { stack.Add(n.Left); stack.Add(n.Right); }
            }
            return math.sqrt(best2);
        }

        /// <summary>The generalised winding number at q by the tree (a node whose centre is farther than beta times its
        /// radius counts by its dipole term; leaves nearer by the exact solid angles).</summary>
        public static float Winding(NativeArray<float3> v, NativeArray<int3> tris, NativeArray<BodyFieldNode> nodes, NativeArray<int> order, float3 q)
        {
            if (nodes.Length == 0) return 0f;
            float w = 0f;
            var stack = new FixedList512Bytes<int>();
            stack.Add(0);
            while (stack.Length > 0)
            {
                int ni = stack[stack.Length - 1];
                stack.RemoveAt(stack.Length - 1);
                var n = nodes[ni];
                float3 dv = n.Centre - q;
                float dl = math.length(dv);
                if (n.Area > 0f && dl > Beta * n.Radius)
                {
                    w += math.dot(dv, n.AreaVector) / (ClothMath.FourPi * dl * dl * dl);
                    continue;
                }
                if (n.Left < 0)
                {
                    for (int k = n.First; k < n.First + n.Count; k++)
                    {
                        int3 f = tris[order[k]];
                        w += ClothMath.SolidAngle(q, v[f.x], v[f.y], v[f.z]) / ClothMath.FourPi;
                    }
                    continue;
                }
                stack.Add(n.Right);
                stack.Add(n.Left);
            }
            return w;
        }
    }

    public sealed class BodyField : IDisposable
    {
        /// <summary>The most grid nodes an obstacle's field bake allocates (32 M = 128 MB of float32; ClothPart passes it to
        /// Bake): a larger grid is refused with an <see cref="ArgumentException"/> before anything is allocated. Other bakes
        /// are limited only by the int node count.</summary>
        public const long MaxNodes = 32L << 20;
        /// <summary>Distances (units) at the nodes, negative inside, ±<see cref="Band"/> beyond the band.</summary>
        public UnsafeList<float> Grid;
        public float3 Origin;
        public int3 Dims;
        public float Voxel, Band;
        public BodyFieldMesh Mesh;
        public int Nodes => Dims.x * Dims.y * Dims.z;
        public long Bytes => Sparse ? 0 : (long)Nodes * 4;
        public int SurfaceVertices { get; private set; }
        public int SurfaceTriangles { get; private set; }
        public int DegenerateDropped { get; private set; }
        public int BandNodes { get; private set; }
        public float Orientation => Mesh.Orientation;
        /// <summary>Milliseconds of the bake: total (start to completion), skin + weld, hierarchy, the scheduled jobs (distances,
        /// band signs and far signs, start of the jobs to completion).</summary>
        public double Ms, MsSkin, MsStructure, MsFill;
        public bool Disposed { get; private set; }

        // ---- (7.4) the band nodes' skin weights (keepWeights; not created otherwise)

        /// <summary>Per 64-node word of the grid (node n in word n / 64, bit n % 64): the slot in <see cref="NodeWeights"/> of the
        /// word's first band node.</summary>
        public UnsafeList<int> WeightBase;
        /// <summary>Per 64-node word: bit b set when node 64 w + b is a band node (|d| under the band) and so has weights.</summary>
        public UnsafeList<ulong> WeightMask;
        /// <summary>The band nodes' weights in node order.</summary>
        public UnsafeList<SkinnedNodeWeights> NodeWeights;
        /// <summary>Per bone of the part: the weighted centroid of the welded surface in mesh space (xyz) and the weight mass (w;
        /// 0 for a bone no vertex uses).</summary>
        public UnsafeList<float4> BoneCentroids;
        /// <summary>Per bone up to <see cref="SamplesPerBone"/> welded vertices it dominates (its largest weight; an even stride over them in
        /// vertex order): mesh-space positions, their weights, and the count per bone.</summary>
        public UnsafeList<float3> BoneSamples;
        public UnsafeList<SkinnedNodeWeights> BoneSampleWeights;
        public UnsafeList<int> BoneSampleCount;
        public const int SamplesPerBone = 16;
        /// <summary>The block-sparse grid (keepWeights): blocks of 8^3 nodes, per block the index of its 512 values in
        /// <see cref="BlockValues"/>, or -1 (every node +band) or -2 (every node -band); the dense <see cref="Grid"/> is freed.</summary>
        public UnsafeList<int> BlockIndex;
        public UnsafeList<float> BlockValues;
        public int3 BlockDims;
        public bool Sparse => BlockIndex.IsCreated && !Grid.IsCreated;
        /// <summary>The sparse grid's bytes (0 for a dense field).</summary>
        public long SparseBytes => BlockIndex.IsCreated ? (long)BlockIndex.Length * 4 + (long)BlockValues.Length * 4 : 0;
        /// <summary>The block-sparse grid's view (keepWeights).</summary>
        public SparseGridDesc SparseDesc => new SparseGridDesc { Origin = Origin, Dims = Dims, Voxel = Voxel, Band = Band, BlockDims = BlockDims, BlockIndex = BlockIndex, BlockValues = BlockValues };
        /// <summary>True when the bake kept weights (<see cref="Schedule"/> with keepWeights).</summary>
        public bool HasWeights => NodeWeights.IsCreated;
        /// <summary>The band nodes that carry weights.</summary>
        public int WeightNodes => NodeWeights.IsCreated ? NodeWeights.Length : 0;
        /// <summary>Bytes of the weights and their lookup (0 without weights).</summary>
        public long WeightBytes => !NodeWeights.IsCreated ? 0 : (long)NodeWeights.Length * 16 + (long)WeightBase.Length * 4 + (long)WeightMask.Length * 8 + (long)BoneCentroids.Length * 16
                                   + (long)BoneSamples.Length * 12 + (long)BoneSampleWeights.Length * 16 + (long)BoneSampleCount.Length * 4;

        BodyField() { }

        /// <summary>The solver's view of the field placed by <paramref name="fieldToWorld"/>.</summary>
        public ClothFieldDesc Desc(float4x4 fieldToWorld, float4x4 prevFieldToWorld) => new ClothFieldDesc
        {
            Grid = Grid, Origin = Origin, Dims = Dims, Voxel = Voxel, Band = Band,
            WorldToField = math.fastinverse(fieldToWorld), FieldToWorld = fieldToWorld, PrevFieldToWorld = prevFieldToWorld,
        };

        public ClothFieldDesc Desc() => Desc(float4x4.identity, float4x4.identity);

        /// <summary>Bakes a field synchronously (<see cref="Schedule"/> then <see cref="BodyFieldBake.Complete"/>).
        /// <paramref name="keepMesh"/> keeps the welded surface and its hierarchy (<see cref="Mesh"/>) for queries.</summary>
        public static BodyField Bake(IReadOnlyList<BodyFieldPart> parts, float voxel, float band = 0.3f, float margin = 0.3f, bool keepMesh = false, long maxNodes = int.MaxValue, bool keepWeights = false) =>
            Schedule(parts, voxel, band, margin, keepMesh, maxNodes, keepWeights).Complete();

        /// <summary>
        /// Starts a bake: the skinning, the welds and the hierarchy run now (milliseconds); the distances with their band
        /// signs (parallel over blocks of 8^3 nodes) and the far signs are scheduled, and the caller completes the returned
        /// bake in a later frame. The parts' arrays may be disposed when this returns.
        /// (7.4) <paramref name="keepWeights"/>: exactly one part with bone indices and weights per vertex, baked in its mesh space
        /// (its skin matrices are not applied; its blend shapes are); the band nodes keep the weights of their nearest surface point
        /// (<see cref="NodeWeights"/>) and every bone its centroid (<see cref="BoneCentroids"/>), computed by jobs after the far signs.
        /// </summary>
        public static BodyFieldBake Schedule(IReadOnlyList<BodyFieldPart> parts, float voxel, float band = 0.3f, float margin = 0.3f, bool keepMesh = false, long maxNodes = int.MaxValue, bool keepWeights = false)
        {
            if (keepWeights)
            {
                if (parts == null || parts.Count != 1) throw new ArgumentException("a bake with weights takes exactly one part", nameof(parts));
                var p0 = parts[0];
                if (!p0.BoneIndex.IsCreated || !p0.BoneWeight.IsCreated || p0.BoneIndex.Length != p0.Vertices.Length || p0.BoneWeight.Length != p0.Vertices.Length)
                    throw new ArgumentException("a bake with weights needs bone indices and weights for every vertex", nameof(parts));
            }
            var sw = Stopwatch.StartNew();
            var f = new BodyField { Voxel = voxel, Band = band };
            var mesh = new BodyFieldMesh
            {
                Vertices = new NativeList<float3>(1024, Allocator.Persistent),
                Triangles = new NativeList<int3>(1024, Allocator.Persistent),
                Nodes = new NativeList<BodyFieldNode>(1024, Allocator.Persistent),
                Order = new NativeList<int>(1024, Allocator.Persistent),
            };
            if (keepWeights)
            {
                mesh.VertexBones = new NativeList<int4>(1024, Allocator.Persistent);
                mesh.VertexWeights = new NativeList<float4>(1024, Allocator.Persistent);
            }
            BodyFieldBake bake = null;
            try
            {
                // skin every part (blend shapes first), weld per part by equal positions, then all within 1e-4 in world space
                var world = new NativeList<float3>(1024, Allocator.TempJob);
                var tris = new NativeList<int3>(1024, Allocator.TempJob);
                var counts = new NativeArray<int>(1, Allocator.TempJob);
                var worldBones = new NativeList<int4>(keepWeights ? 1024 : 1, Allocator.TempJob);
                var worldWeights = new NativeList<float4>(keepWeights ? 1024 : 1, Allocator.TempJob);
                try
                {
                    foreach (var p in parts)
                    {
                        int nv = p.Vertices.Length;
                        var skinned = new NativeArray<float3>(nv, Allocator.TempJob);
                        var e4 = new NativeArray<int4>(0, Allocator.TempJob);
                        var ew = new NativeArray<float4>(0, Allocator.TempJob);
                        var em = new NativeArray<float4x4>(0, Allocator.TempJob);
                        var ed = new NativeArray<float3>(0, Allocator.TempJob);
                        var ef = new NativeArray<float>(0, Allocator.TempJob);
                        try
                        {
                            // with weights the part stays in its mesh space (no skin matrices)
                            bool skin = !keepWeights && p.SkinMatrices.IsCreated && p.SkinMatrices.Length > 0;
                            bool blend = p.BlendWeights.IsCreated && p.BlendWeights.Length > 0;
                            new SkinJob
                            {
                                V = p.Vertices, BoneIndex = skin ? p.BoneIndex : e4, BoneWeight = skin ? p.BoneWeight : ew, Skin = skin ? p.SkinMatrices : em,
                                Deltas = blend ? p.BlendDeltas : ed, Weights = blend ? p.BlendWeights : ef,
                                Out = skinned, UseSkin = skin, UseBlend = blend,
                            }.Schedule(nv, 256).Complete();
                            if (keepWeights)
                                new PartWeldWeightsJob { V = p.Vertices, Skinned = skinned, Indices = p.Indices, Bones = p.BoneIndex, Weights = p.BoneWeight, World = world, Tris = tris, WorldBones = worldBones, WorldWeights = worldWeights }.Run();
                            else
                                new PartWeldJob { V = p.Vertices, Skinned = skinned, Indices = p.Indices, World = world, Tris = tris }.Run();
                        }
                        finally { skinned.Dispose(); e4.Dispose(); ew.Dispose(); em.Dispose(); ed.Dispose(); ef.Dispose(); }
                    }
                    if (keepWeights)
                        new WorldWeldWeightsJob { World = world, Tris = tris, Bones = worldBones, Weights = worldWeights, OutV = mesh.Vertices, OutT = mesh.Triangles, OutBones = mesh.VertexBones, OutWeights = mesh.VertexWeights, Counts = counts }.Run();
                    else
                        new WorldWeldJob { World = world, Tris = tris, OutV = mesh.Vertices, OutT = mesh.Triangles, Counts = counts }.Run();
                    f.DegenerateDropped = counts[0];
                }
                finally { world.Dispose(); tris.Dispose(); counts.Dispose(); worldBones.Dispose(); worldWeights.Dispose(); }
                f.MsSkin = sw.Elapsed.TotalMilliseconds;
                var orient = new NativeArray<float>(1, Allocator.TempJob);
                try
                {
                    new HierarchyJob { V = mesh.Vertices.AsArray(), T = mesh.Triangles.AsArray(), Nodes = mesh.Nodes, Order = mesh.Order, Orientation = orient }.Run();
                    mesh.Orientation = orient[0];
                }
                finally { orient.Dispose(); }
                f.SurfaceVertices = mesh.Vertices.Length;
                f.SurfaceTriangles = mesh.Triangles.Length;
                f.MsStructure = sw.Elapsed.TotalMilliseconds - f.MsSkin;
                // the grid: posed bounds + margin on each side
                float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue);
                for (int i = 0; i < mesh.Vertices.Length; i++) { lo = math.min(lo, mesh.Vertices[i]); hi = math.max(hi, mesh.Vertices[i]); }
                if (mesh.Vertices.Length == 0) { lo = hi = float3.zero; }
                f.Origin = lo - margin;
                float3 size = (hi + margin) - f.Origin;
                float3 cells = math.ceil(size / voxel) + 1f;
                double total = (double)cells.x * cells.y * cells.z;
                if (!(total <= maxNodes))
                    throw new ArgumentException($"the field's grid would have {total:0} nodes (at most {maxNodes}): the surface spans {size.x:0.##} x {size.y:0.##} x {size.z:0.##} units at voxel {voxel}", nameof(parts));
                f.Dims = (int3)cells;
                f.Grid = new UnsafeList<float>(f.Nodes, Allocator.Persistent);
                f.Grid.Resize(f.Nodes, NativeArrayOptions.UninitializedMemory);
                f.Mesh = mesh;
                int3 blocks = (f.Dims + 7) / 8;
                int nb = blocks.x * blocks.y * blocks.z;
                bake = new BodyFieldBake(f, nb, keepMesh, sw);
                if (!keepWeights)
                {
                    var fill = new FillJob
                    {
                        V = mesh.Vertices.AsArray(), T = mesh.Triangles.AsArray(), Nodes = mesh.Nodes.AsArray(), Order = mesh.Order.AsArray(),
                        Orientation = mesh.Orientation, Grid = f.Grid, Origin = f.Origin, Dims = f.Dims, Blocks = blocks, H = voxel, Band = band, BandCount = bake.BandCount,
                        Done = bake.BlockDone,
                    }.Schedule(nb, 1);
                    bake.FillHandle = fill;
                    bake.Handle = new FloodJob { Grid = f.Grid, Dims = f.Dims, Band = band }.Schedule(fill);
                    return bake;
                }
                // (7.4) with weights: the same distances with each band node's nearest triangle, then the far signs, the band nodes'
                // slots and the bones' centroids, then every band node's weights
                bake.NearTri = new UnsafeList<int>(f.Nodes, Allocator.Persistent);
                bake.NearTri.Resize(f.Nodes, NativeArrayOptions.UninitializedMemory);
                int words = (f.Nodes + 63) / 64;
                f.WeightBase = new UnsafeList<int>(words, Allocator.Persistent);
                f.WeightBase.Resize(words, NativeArrayOptions.ClearMemory);
                f.WeightMask = new UnsafeList<ulong>(words, Allocator.Persistent);
                f.WeightMask.Resize(words, NativeArrayOptions.ClearMemory);
                // the weights list grows inside a job: it is held in a one-element array (a job's own copy of an UnsafeList would lose the growth)
                bake.WeightHolder = new NativeArray<UnsafeList<SkinnedNodeWeights>>(1, Allocator.Persistent);
                bake.WeightHolder[0] = new UnsafeList<SkinnedNodeWeights>(1024, Allocator.Persistent);
                int bones = 0;
                var pb = parts[0].BoneIndex;
                var pw = parts[0].BoneWeight;
                for (int i = 0; i < pb.Length; i++)
                {
                    int4 b = pb[i]; float4 w = pw[i];
                    for (int k = 0; k < 4; k++) if (w[k] > 0f && b[k] >= bones) bones = b[k] + 1;
                }
                f.BoneCentroids = new UnsafeList<float4>(math.max(1, bones), Allocator.Persistent);
                f.BoneCentroids.Resize(bones, NativeArrayOptions.ClearMemory);
                f.BoneSamples = new UnsafeList<float3>(math.max(1, bones * SamplesPerBone), Allocator.Persistent);
                f.BoneSamples.Resize(bones * SamplesPerBone, NativeArrayOptions.ClearMemory);
                f.BoneSampleWeights = new UnsafeList<SkinnedNodeWeights>(math.max(1, bones * SamplesPerBone), Allocator.Persistent);
                f.BoneSampleWeights.Resize(bones * SamplesPerBone, NativeArrayOptions.ClearMemory);
                f.BoneSampleCount = new UnsafeList<int>(math.max(1, bones), Allocator.Persistent);
                f.BoneSampleCount.Resize(bones, NativeArrayOptions.ClearMemory);
                f.BlockDims = blocks;
                f.BlockIndex = new UnsafeList<int>(math.max(1, nb), Allocator.Persistent);
                f.BlockIndex.Resize(nb, NativeArrayOptions.ClearMemory);
                bake.ValueHolder = new NativeArray<UnsafeList<float>>(1, Allocator.Persistent);
                bake.ValueHolder[0] = new UnsafeList<float>(1024, Allocator.Persistent);
                var fillW = new FillWeightsJob
                {
                    V = mesh.Vertices.AsArray(), T = mesh.Triangles.AsArray(), Nodes = mesh.Nodes.AsArray(), Order = mesh.Order.AsArray(),
                    Orientation = mesh.Orientation, Grid = f.Grid, Origin = f.Origin, Dims = f.Dims, Blocks = blocks, H = voxel, Band = band, BandCount = bake.BandCount,
                    Done = bake.BlockDone, NearTri = bake.NearTri,
                }.Schedule(nb, 1);
                bake.FillHandle = fillW;
                var flood = new FloodJob { Grid = f.Grid, Dims = f.Dims, Band = band }.Schedule(fillW);
                var slots = new WeightSlotsJob
                {
                    Grid = f.Grid, Band = band, Base = f.WeightBase, Mask = f.WeightMask, Holder = bake.WeightHolder,
                    V = mesh.Vertices.AsArray(), VB = mesh.VertexBones.AsArray(), VW = mesh.VertexWeights.AsArray(), Centroids = f.BoneCentroids,
                }.Schedule(flood);
                bake.Handle = new NodeWeightsJob
                {
                    V = mesh.Vertices.AsArray(), T = mesh.Triangles.AsArray(), VB = mesh.VertexBones.AsArray(), VW = mesh.VertexWeights.AsArray(),
                    NearTri = bake.NearTri, Base = f.WeightBase, Mask = f.WeightMask, Holder = bake.WeightHolder,
                    Origin = f.Origin, Dims = f.Dims, H = voxel, Nodes = f.Nodes,
                }.Schedule(words, 64, slots);
                bake.Handle = new BoneSamplesJob
                {
                    V = mesh.Vertices.AsArray(), VB = mesh.VertexBones.AsArray(), VW = mesh.VertexWeights.AsArray(),
                    Samples = f.BoneSamples, SampleWeights = f.BoneSampleWeights, Count = f.BoneSampleCount,
                }.Schedule(bake.Handle);
                bake.Handle = new SparseJob { Grid = f.Grid, Dims = f.Dims, Blocks = blocks, Band = band, Index = f.BlockIndex, Holder = bake.ValueHolder }.Schedule(bake.Handle);
                return bake;
            }
            catch
            {
                if (bake != null)
                {
                    // wait for any job already scheduled before freeing what it reads and writes
                    bake.Handle.Complete();
                    bake.FillHandle.Complete();
                    if (bake.BandCount.IsCreated) bake.BandCount.Dispose();
                    if (bake.BlockDone.IsCreated) bake.BlockDone.Dispose();
                    bake.DisposeWeightTemps();
                }
                if (!f.Mesh.IsCreated) mesh.Dispose();
                f.Dispose();
                throw;
            }
        }

        /// <summary>(keepWeights) The sparse grid replaces the dense one.</summary>
        internal void DropDense()
        {
            if (Grid.IsCreated) Grid.Dispose();
            Grid = default;
        }

        internal void FinishBake(int bandNodes, double msJobs, bool keepMesh, double total)
        {
            BandNodes = bandNodes;
            MsFill = msJobs;
            if (!keepMesh) { float o = Mesh.Orientation; Mesh.Dispose(); Mesh = new BodyFieldMesh { Orientation = o }; }
            Ms = total;
        }

        /// <summary>The trilinear distance and gradient at a point of the field's space (main thread; false outside the grid).</summary>
        public bool Sample(float3 p, out float d, out float3 grad) => Sparse ? SkinnedQuery.SampleSparse(SparseDesc, p, out d, out grad) : ClothMath.SampleLocal(Desc(), p, out d, out grad);

        /// <summary>The node value at (i, j, k).</summary>
        public float At(int i, int j, int k) => Sparse ? SkinnedQuery.Node(SparseDesc, i, j, k) : Grid[i + j * Dims.x + k * Dims.x * Dims.y];

        public void Dispose()
        {
            if (Grid.IsCreated) Grid.Dispose();
            Grid = default;
            Mesh.Dispose();
            if (WeightBase.IsCreated) WeightBase.Dispose();
            if (WeightMask.IsCreated) WeightMask.Dispose();
            if (NodeWeights.IsCreated) NodeWeights.Dispose();
            if (BoneCentroids.IsCreated) BoneCentroids.Dispose();
            WeightBase = default; WeightMask = default; NodeWeights = default; BoneCentroids = default;
            if (BoneSamples.IsCreated) BoneSamples.Dispose();
            if (BoneSampleWeights.IsCreated) BoneSampleWeights.Dispose();
            if (BoneSampleCount.IsCreated) BoneSampleCount.Dispose();
            if (BlockIndex.IsCreated) BlockIndex.Dispose();
            if (BlockValues.IsCreated) BlockValues.Dispose();
            BoneSamples = default; BoneSampleWeights = default; BoneSampleCount = default; BlockIndex = default; BlockValues = default;
            Disposed = true;
        }

        // ------------------------------------------------------------ jobs

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SkinJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> V;
            [ReadOnly] public NativeArray<int4> BoneIndex;
            [ReadOnly] public NativeArray<float4> BoneWeight;
            [ReadOnly] public NativeArray<float4x4> Skin;
            [ReadOnly] public NativeArray<float3> Deltas;
            [ReadOnly] public NativeArray<float> Weights;
            public NativeArray<float3> Out;
            public bool UseSkin, UseBlend;

            public void Execute(int i)
            {
                float3 p = V[i];
                if (UseBlend)
                {
                    int nv = V.Length;
                    for (int k = 0; k < Weights.Length; k++) p += Weights[k] * Deltas[k * nv + i];
                }
                Out[i] = UseSkin ? ClothGraph.Skin(Skin, BoneIndex[i], BoneWeight[i], p) : p;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct PartWeldJob : IJob
        {
            [ReadOnly] public NativeArray<float3> V, Skinned;
            [ReadOnly] public NativeArray<int> Indices;
            public NativeList<float3> World;
            public NativeList<int3> Tris;

            public void Execute()
            {
                int nv = V.Length;
                var map = new NativeParallelHashMap<int3, int>(math.max(1, nv), Allocator.Temp);
                var remap = new NativeArray<int>(math.max(1, nv), Allocator.Temp);
                int off = World.Length;
                for (int v = 0; v < nv; v++)
                {
                    float3 p = V[v];
                    p = math.select(p, float3.zero, p == 0f);
                    int3 key = math.asint(p);
                    if (!map.TryGetValue(key, out int id)) { id = World.Length - off; map.Add(key, id); World.Add(Skinned[v]); }
                    remap[v] = off + id;
                }
                for (int t = 0; t + 2 < Indices.Length; t += 3) Tris.Add(new int3(remap[Indices[t]], remap[Indices[t + 1]], remap[Indices[t + 2]]));
                map.Dispose(); remap.Dispose();
            }
        }

        static int Find(NativeArray<int> parent, int i)
        {
            while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; }
            return i;
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct WorldWeldJob : IJob
        {
            [ReadOnly] public NativeList<float3> World;
            [ReadOnly] public NativeList<int3> Tris;
            public NativeList<float3> OutV;
            public NativeList<int3> OutT;
            public NativeArray<int> Counts;

            public void Execute()
            {
                const float Tol = 1e-4f;
                int n = World.Length;
                var parent = new NativeArray<int>(math.max(1, n), Allocator.Temp);
                for (int i = 0; i < n; i++) parent[i] = i;
                var cells = new NativeParallelMultiHashMap<int3, int>(math.max(1, n), Allocator.Temp);
                for (int i = 0; i < n; i++)
                {
                    float3 p = World[i];
                    int3 c = (int3)math.floor(p / Tol);
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (!cells.TryGetFirstValue(c + new int3(dx, dy, dz), out int j, out var it)) continue;
                                do
                                {
                                    if (math.distance(p, World[j]) <= Tol)
                                    {
                                        int ra = Find(parent, i), rb = Find(parent, j);
                                        if (ra != rb) { if (ra < rb) parent[rb] = ra; else parent[ra] = rb; }
                                    }
                                }
                                while (cells.TryGetNextValue(out j, ref it));
                            }
                    cells.Add(c, i);
                }
                var idx = new NativeArray<int>(math.max(1, n), Allocator.Temp);
                for (int i = 0; i < n; i++) if (Find(parent, i) == i) { idx[i] = OutV.Length; OutV.Add(World[i]); }
                for (int i = 0; i < n; i++) idx[i] = idx[Find(parent, i)];
                int dropped = 0;
                for (int t = 0; t < Tris.Length; t++)
                {
                    int3 f = Tris[t];
                    int a = idx[f.x], b = idx[f.y], c = idx[f.z];
                    if (a == b || b == c || a == c) { dropped++; continue; }
                    float area = 0.5f * math.length(math.cross(OutV[b] - OutV[a], OutV[c] - OutV[a]));
                    if (!(area >= 1e-12f)) { dropped++; continue; }
                    OutT.Add(new int3(a, b, c));
                }
                Counts[0] = dropped;
                parent.Dispose(); cells.Dispose(); idx.Dispose();
            }
        }

        struct AxisCompare : IComparer<int>
        {
            public NativeArray<float3> C;
            public int Axis;
            public int Compare(int a, int b)
            {
                float ca = C[a][Axis], cb = C[b][Axis];
                if (ca < cb) return -1;
                if (ca > cb) return 1;
                return a.CompareTo(b);
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct HierarchyJob : IJob
        {
            [ReadOnly] public NativeArray<float3> V;
            [ReadOnly] public NativeArray<int3> T;
            public NativeList<BodyFieldNode> Nodes;
            public NativeList<int> Order;
            public NativeArray<float> Orientation;

            public void Execute()
            {
                int nt = T.Length;
                // orientation from the signed volume about the centroid
                double3 cen = 0;
                for (int i = 0; i < V.Length; i++) cen += V[i];
                if (V.Length > 0) cen /= V.Length;
                double vol = 0;
                for (int t = 0; t < nt; t++)
                {
                    int3 f = T[t];
                    double3 a = V[f.x] - cen, b = V[f.y] - cen, c = V[f.z] - cen;
                    vol += math.dot(a, math.cross(b, c));
                }
                Orientation[0] = vol >= 0 ? 1f : -1f;
                if (nt == 0) return;
                var centroid = new NativeArray<float3>(nt, Allocator.Temp);
                for (int t = 0; t < nt; t++) { int3 f = T[t]; centroid[t] = (V[f.x] + V[f.y] + V[f.z]) / 3f; Order.Add(t); }
                var order = Order.AsArray();
                // nodes over ranges, built parents first
                var range = new NativeList<int2>(nt, Allocator.Temp);
                Nodes.Add(default); range.Add(new int2(0, nt));
                for (int ni = 0; ni < Nodes.Length; ni++)
                {
                    int2 r = range[ni];
                    float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue), clo = lo, chi = hi;
                    for (int k = r.x; k < r.y; k++)
                    {
                        int3 f = T[order[k]];
                        lo = math.min(lo, math.min(V[f.x], math.min(V[f.y], V[f.z])));
                        hi = math.max(hi, math.max(V[f.x], math.max(V[f.y], V[f.z])));
                        clo = math.min(clo, centroid[order[k]]); chi = math.max(chi, centroid[order[k]]);
                    }
                    var node = new BodyFieldNode { Min = lo, Max = hi, Left = -1, Right = -1, First = r.x, Count = r.y - r.x };
                    if (r.y - r.x > 4)
                    {
                        float3 ext = chi - clo;
                        int axis = ext.x >= ext.y && ext.x >= ext.z ? 0 : ext.y >= ext.z ? 1 : 2;
                        order.GetSubArray(r.x, r.y - r.x).Sort(new AxisCompare { C = centroid, Axis = axis });
                        int mid = (r.x + r.y) >> 1;
                        node.Left = Nodes.Length; Nodes.Add(default); range.Add(new int2(r.x, mid));
                        node.Right = Nodes.Length; Nodes.Add(default); range.Add(new int2(mid, r.y));
                        node.Count = 0;
                    }
                    Nodes[ni] = node;
                }
                // dipole terms, children before parents
                for (int ni = Nodes.Length - 1; ni >= 0; ni--)
                {
                    var n = Nodes[ni];
                    if (n.Left < 0)
                    {
                        float3 av = float3.zero, wc = float3.zero; float area = 0f;
                        int2 r = range[ni];
                        for (int k = r.x; k < r.y; k++)
                        {
                            int3 f = T[order[k]];
                            float3 cr = 0.5f * math.cross(V[f.y] - V[f.x], V[f.z] - V[f.x]);
                            float ar = math.length(cr);
                            av += cr; area += ar; wc += ar * centroid[order[k]];
                        }
                        float3 c = area > 0f ? wc / area : (n.Min + n.Max) * 0.5f;
                        float rad = 0f;
                        for (int k = r.x; k < r.y; k++)
                        {
                            int3 f = T[order[k]];
                            rad = math.max(rad, math.max(math.distance(c, V[f.x]), math.max(math.distance(c, V[f.y]), math.distance(c, V[f.z]))));
                        }
                        n.AreaVector = av; n.Area = area; n.Centre = c; n.Radius = rad;
                    }
                    else
                    {
                        var l = Nodes[n.Left]; var rr = Nodes[n.Right];
                        n.AreaVector = l.AreaVector + rr.AreaVector;
                        n.Area = l.Area + rr.Area;
                        n.Centre = n.Area > 0f ? (l.Area * l.Centre + rr.Area * rr.Centre) / n.Area : (n.Min + n.Max) * 0.5f;
                        n.Radius = math.max(math.distance(n.Centre, l.Centre) + l.Radius, math.distance(n.Centre, rr.Centre) + rr.Radius);
                    }
                    Nodes[ni] = n;
                }
                centroid.Dispose(); range.Dispose();
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct FillJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> V;
            [ReadOnly] public NativeArray<int3> T;
            [ReadOnly] public NativeArray<BodyFieldNode> Nodes;
            [ReadOnly] public NativeArray<int> Order;
            public float Orientation;
            public UnsafeList<float> Grid;
            public float3 Origin;
            public int3 Dims, Blocks;
            public float H, Band;
            public NativeArray<int> BandCount;
            /// <summary>Per block, set to 1 when its distances are filled (read by the main thread for the progress while the job runs; no value of the field depends on it).</summary>
            public UnsafeList<int> Done;

            public void Execute(int b)
            {
                int bx = b % Blocks.x, by = (b / Blocks.x) % Blocks.y, bz = b / (Blocks.x * Blocks.y);
                int3 n0 = new int3(bx, by, bz) * 8;
                int3 n1 = math.min(n0 + 8, Dims);
                float3 c = Origin + ((float3)(n0 + n1 - 1)) * 0.5f * H;
                float half = math.length((float3)(n1 - n0 - 1)) * 0.5f * H;
                int sy = Dims.x, sz = Dims.x * Dims.y;
                float bd = BodyFieldMesh.Nearest(V, T, Nodes, Order, c, Band + half, -1, out _);
                if (bd >= Band + half)
                {
                    for (int k = n0.z; k < n1.z; k++)
                        for (int j = n0.y; j < n1.y; j++)
                            for (int i = n0.x; i < n1.x; i++) Grid[i + j * sy + k * sz] = Band;
                    BandCount[b] = 0;
                    Done[b] = 1;
                    return;
                }
                int count = 0, prev = -1;
                for (int k = n0.z; k < n1.z; k++)
                    for (int j = n0.y; j < n1.y; j++)
                        for (int i = n0.x; i < n1.x; i++)
                        {
                            float3 q = Origin + new float3(i, j, k) * H;
                            float d = BodyFieldMesh.Nearest(V, T, Nodes, Order, q, Band, prev, out int tri);
                            if (tri >= 0) prev = tri;
                            float value = Band;
                            if (d < Band)
                            {
                                float w = BodyFieldMesh.Winding(V, T, Nodes, Order, q) * Orientation;
                                value = w >= 0.5f ? -d : d;
                                count++;
                            }
                            Grid[i + j * sy + k * sz] = value;
                        }
                BandCount[b] = count;
                Done[b] = 1;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct FloodJob : IJob
        {
            public UnsafeList<float> Grid;
            public int3 Dims;
            public float Band;

            public void Execute()
            {
                int n = Dims.x * Dims.y * Dims.z;
                int sy = Dims.x, sz = Dims.x * Dims.y;
                var seen = new NativeArray<byte>(n, Allocator.Temp);
                var queue = new NativeList<int>(1024, Allocator.Temp);
                for (int s = 0; s < n; s++)
                {
                    if (seen[s] != 0 || Grid[s] != Band) continue;
                    queue.Clear();
                    queue.Add(s);
                    seen[s] = 1;
                    bool border = false;
                    int inside = 0, outside = 0;
                    for (int qi = 0; qi < queue.Length; qi++)
                    {
                        int id = queue[qi];
                        int i = id % sy, j = (id / sy) % Dims.y, k = id / sz;
                        if (i == 0 || j == 0 || k == 0 || i == Dims.x - 1 || j == Dims.y - 1 || k == Dims.z - 1) border = true;
                        for (int dir = 0; dir < 6; dir++)
                        {
                            int ni = i, nj = j, nk = k;
                            if (dir == 0) ni--; else if (dir == 1) ni++; else if (dir == 2) nj--; else if (dir == 3) nj++; else if (dir == 4) nk--; else nk++;
                            if (ni < 0 || nj < 0 || nk < 0 || ni >= Dims.x || nj >= Dims.y || nk >= Dims.z) continue;
                            int nid = ni + nj * sy + nk * sz;
                            float g = Grid[nid];
                            if (g == Band) { if (seen[nid] == 0) { seen[nid] = 1; queue.Add(nid); } }
                            else if (g < 0f) inside++;
                            else outside++;
                        }
                    }
                    if (!border && inside > outside)
                        for (int qi = 0; qi < queue.Length; qi++) Grid[queue[qi]] = -Band;
                }
                seen.Dispose(); queue.Dispose();
            }
        }

        // ------------------------------------------------------------ (7.4) the bake with weights

        /// <summary><see cref="PartWeldJob"/> with each kept vertex's bone indices and weights (the first vertex of its position).</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct PartWeldWeightsJob : IJob
        {
            [ReadOnly] public NativeArray<float3> V, Skinned;
            [ReadOnly] public NativeArray<int> Indices;
            [ReadOnly] public NativeArray<int4> Bones;
            [ReadOnly] public NativeArray<float4> Weights;
            public NativeList<float3> World;
            public NativeList<int3> Tris;
            public NativeList<int4> WorldBones;
            public NativeList<float4> WorldWeights;

            public void Execute()
            {
                int nv = V.Length;
                var map = new NativeParallelHashMap<int3, int>(math.max(1, nv), Allocator.Temp);
                var remap = new NativeArray<int>(math.max(1, nv), Allocator.Temp);
                int off = World.Length;
                for (int v = 0; v < nv; v++)
                {
                    float3 p = V[v];
                    p = math.select(p, float3.zero, p == 0f);
                    int3 key = math.asint(p);
                    if (!map.TryGetValue(key, out int id)) { id = World.Length - off; map.Add(key, id); World.Add(Skinned[v]); WorldBones.Add(Bones[v]); WorldWeights.Add(Weights[v]); }
                    remap[v] = off + id;
                }
                for (int t = 0; t + 2 < Indices.Length; t += 3) Tris.Add(new int3(remap[Indices[t]], remap[Indices[t + 1]], remap[Indices[t + 2]]));
                map.Dispose(); remap.Dispose();
            }
        }

        /// <summary><see cref="WorldWeldJob"/> with each kept vertex's bone indices and weights (those of the lowest index it welds).</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct WorldWeldWeightsJob : IJob
        {
            [ReadOnly] public NativeList<float3> World;
            [ReadOnly] public NativeList<int3> Tris;
            [ReadOnly] public NativeList<int4> Bones;
            [ReadOnly] public NativeList<float4> Weights;
            public NativeList<float3> OutV;
            public NativeList<int3> OutT;
            public NativeList<int4> OutBones;
            public NativeList<float4> OutWeights;
            public NativeArray<int> Counts;

            public void Execute()
            {
                const float Tol = 1e-4f;
                int n = World.Length;
                var parent = new NativeArray<int>(math.max(1, n), Allocator.Temp);
                for (int i = 0; i < n; i++) parent[i] = i;
                var cells = new NativeParallelMultiHashMap<int3, int>(math.max(1, n), Allocator.Temp);
                for (int i = 0; i < n; i++)
                {
                    float3 p = World[i];
                    int3 c = (int3)math.floor(p / Tol);
                    for (int dz = -1; dz <= 1; dz++)
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                if (!cells.TryGetFirstValue(c + new int3(dx, dy, dz), out int j, out var it)) continue;
                                do
                                {
                                    if (math.distance(p, World[j]) <= Tol)
                                    {
                                        int ra = Find(parent, i), rb = Find(parent, j);
                                        if (ra != rb) { if (ra < rb) parent[rb] = ra; else parent[ra] = rb; }
                                    }
                                }
                                while (cells.TryGetNextValue(out j, ref it));
                            }
                    cells.Add(c, i);
                }
                var idx = new NativeArray<int>(math.max(1, n), Allocator.Temp);
                for (int i = 0; i < n; i++) if (Find(parent, i) == i) { idx[i] = OutV.Length; OutV.Add(World[i]); OutBones.Add(Bones[i]); OutWeights.Add(Weights[i]); }
                for (int i = 0; i < n; i++) idx[i] = idx[Find(parent, i)];
                int dropped = 0;
                for (int t = 0; t < Tris.Length; t++)
                {
                    int3 f = Tris[t];
                    int a = idx[f.x], b = idx[f.y], c = idx[f.z];
                    if (a == b || b == c || a == c) { dropped++; continue; }
                    float area = 0.5f * math.length(math.cross(OutV[b] - OutV[a], OutV[c] - OutV[a]));
                    if (!(area >= 1e-12f)) { dropped++; continue; }
                    OutT.Add(new int3(a, b, c));
                }
                Counts[0] = dropped;
                parent.Dispose(); cells.Dispose(); idx.Dispose();
            }
        }

        /// <summary><see cref="FillJob"/> (the same distances and signs) that also keeps each band node's nearest triangle (-1 elsewhere).</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct FillWeightsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> V;
            [ReadOnly] public NativeArray<int3> T;
            [ReadOnly] public NativeArray<BodyFieldNode> Nodes;
            [ReadOnly] public NativeArray<int> Order;
            public float Orientation;
            public UnsafeList<float> Grid;
            public float3 Origin;
            public int3 Dims, Blocks;
            public float H, Band;
            public NativeArray<int> BandCount;
            public UnsafeList<int> Done;
            public UnsafeList<int> NearTri;

            public void Execute(int b)
            {
                int bx = b % Blocks.x, by = (b / Blocks.x) % Blocks.y, bz = b / (Blocks.x * Blocks.y);
                int3 n0 = new int3(bx, by, bz) * 8;
                int3 n1 = math.min(n0 + 8, Dims);
                float3 c = Origin + ((float3)(n0 + n1 - 1)) * 0.5f * H;
                float half = math.length((float3)(n1 - n0 - 1)) * 0.5f * H;
                int sy = Dims.x, sz = Dims.x * Dims.y;
                float bd = BodyFieldMesh.Nearest(V, T, Nodes, Order, c, Band + half, -1, out _);
                if (bd >= Band + half)
                {
                    for (int k = n0.z; k < n1.z; k++)
                        for (int j = n0.y; j < n1.y; j++)
                            for (int i = n0.x; i < n1.x; i++) { Grid[i + j * sy + k * sz] = Band; NearTri[i + j * sy + k * sz] = -1; }
                    BandCount[b] = 0;
                    Done[b] = 1;
                    return;
                }
                int count = 0, prev = -1;
                for (int k = n0.z; k < n1.z; k++)
                    for (int j = n0.y; j < n1.y; j++)
                        for (int i = n0.x; i < n1.x; i++)
                        {
                            float3 q = Origin + new float3(i, j, k) * H;
                            float d = BodyFieldMesh.Nearest(V, T, Nodes, Order, q, Band, prev, out int tri);
                            if (tri >= 0) prev = tri;
                            float value = Band;
                            int near = -1;
                            if (d < Band)
                            {
                                float w = BodyFieldMesh.Winding(V, T, Nodes, Order, q) * Orientation;
                                value = w >= 0.5f ? -d : d;
                                count++;
                                near = tri;
                            }
                            Grid[i + j * sy + k * sz] = value;
                            NearTri[i + j * sy + k * sz] = near;
                        }
                BandCount[b] = count;
                Done[b] = 1;
            }
        }

        /// <summary>The band nodes' slots (the nodes the fill measured: a nearest triangle and |d| under the band) and the bones' centroids.</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct WeightSlotsJob : IJob
        {
            public UnsafeList<float> Grid;
            public float Band;
            public UnsafeList<int> Base;
            public UnsafeList<ulong> Mask;
            public NativeArray<UnsafeList<SkinnedNodeWeights>> Holder;
            [ReadOnly] public NativeArray<float3> V;
            [ReadOnly] public NativeArray<int4> VB;
            [ReadOnly] public NativeArray<float4> VW;
            public UnsafeList<float4> Centroids;

            public void Execute()
            {
                int n = Grid.Length, run = 0;
                for (int w = 0; w < Mask.Length; w++)
                {
                    Base[w] = run;
                    ulong m = 0;
                    int end = math.min(64, n - w * 64);
                    for (int b = 0; b < end; b++)
                    {
                        float g = Grid[w * 64 + b];
                        if (g < Band && g > -Band) { m |= 1UL << b; run++; }
                    }
                    Mask[w] = m;
                }
                var l = Holder[0];
                l.Resize(run, NativeArrayOptions.ClearMemory);
                Holder[0] = l;
                // the bones' centroids: the weighted mean of the welded vertices (double sums in vertex order)
                int nb = Centroids.Length;
                var sum = new NativeArray<double4>(math.max(1, nb), Allocator.Temp);
                for (int v = 0; v < V.Length; v++)
                {
                    int4 b = VB[v]; float4 wt = VW[v];
                    for (int k = 0; k < 4; k++)
                    {
                        if (!(wt[k] > 0f) || b[k] < 0 || b[k] >= nb) continue;
                        sum[b[k]] += new double4((double3)V[v] * wt[k], wt[k]);
                    }
                }
                for (int j = 0; j < nb; j++)
                {
                    double4 s = sum[j];
                    Centroids[j] = s.w > 0 ? new float4((float3)(s.xyz / s.w), (float)s.w) : float4.zero;
                }
                sum.Dispose();
            }
        }

        /// <summary>Per bone its sample vertices: the welded vertices whose largest weight is the bone's (ties to the lower bone), an even
        /// stride over them in vertex order, at most <see cref="SamplesPerBone"/>; their weights as stored for the nodes.</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct BoneSamplesJob : IJob
        {
            [ReadOnly] public NativeArray<float3> V;
            [ReadOnly] public NativeArray<int4> VB;
            [ReadOnly] public NativeArray<float4> VW;
            public UnsafeList<float3> Samples;
            public UnsafeList<SkinnedNodeWeights> SampleWeights;
            public UnsafeList<int> Count;

            static int Dominant(int4 b, float4 w)
            {
                int best = -1; float bw = 0f;
                for (int k = 0; k < 4; k++)
                {
                    if (!(w[k] > 0f) || b[k] < 0) continue;
                    if (best < 0 || w[k] > bw || (w[k] == bw && b[k] < best)) { best = b[k]; bw = w[k]; }
                }
                return best;
            }

            public void Execute()
            {
                int nb = Count.Length;
                var total = new NativeArray<int>(math.max(1, nb), Allocator.Temp);
                for (int v = 0; v < V.Length; v++) { int d = Dominant(VB[v], VW[v]); if (d >= 0 && d < nb) total[d] = total[d] + 1; }
                var seen = new NativeArray<int>(math.max(1, nb), Allocator.Temp);
                for (int j = 0; j < nb; j++) Count[j] = 0;
                for (int v = 0; v < V.Length; v++)
                {
                    int d = Dominant(VB[v], VW[v]);
                    if (d < 0 || d >= nb) continue;
                    int k = seen[d];
                    seen[d] = k + 1;
                    int stride = (total[d] + SamplesPerBone - 1) / SamplesPerBone;
                    if (stride < 1) stride = 1;
                    if (k % stride != 0 || Count[d] >= SamplesPerBone) continue;
                    int at = d * SamplesPerBone + Count[d];
                    Samples[at] = V[v];
                    SampleWeights[at] = SkinnedNodeWeights.Blend(VB[v], VW[v], 1f, new int4(-1), float4.zero, 0f, new int4(-1), float4.zero, 0f);
                    Count[d] = Count[d] + 1;
                }
                total.Dispose(); seen.Dispose();
            }
        }

        /// <summary>The block-sparse grid of a dense one: a block whose nodes are all +band or all -band is that value, else its 512 values
        /// (x fastest in the block; nodes beyond the grid +band) in block order.</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SparseJob : IJob
        {
            public UnsafeList<float> Grid;
            public int3 Dims, Blocks;
            public float Band;
            public UnsafeList<int> Index;
            public NativeArray<UnsafeList<float>> Holder;

            public void Execute()
            {
                int nb = Blocks.x * Blocks.y * Blocks.z;
                int sy = Dims.x, sz = Dims.x * Dims.y;
                int dense = 0;
                for (int b = 0; b < nb; b++)
                {
                    int bx = b % Blocks.x, by = (b / Blocks.x) % Blocks.y, bz = b / (Blocks.x * Blocks.y);
                    int3 n0 = new int3(bx, by, bz) * 8, n1 = math.min(n0 + 8, Dims);
                    bool allPos = true, allNeg = true;
                    for (int k = n0.z; k < n1.z && (allPos || allNeg); k++)
                        for (int j = n0.y; j < n1.y && (allPos || allNeg); j++)
                            for (int i = n0.x; i < n1.x; i++)
                            {
                                float g = Grid[i + j * sy + k * sz];
                                if (g != Band) allPos = false;
                                if (g != -Band) allNeg = false;
                            }
                    Index[b] = allPos ? -1 : allNeg ? -2 : dense++;
                }
                var l = Holder[0];
                l.Resize(dense * 512, NativeArrayOptions.ClearMemory);
                for (int b = 0; b < nb; b++)
                {
                    int at = Index[b];
                    if (at < 0) continue;
                    int bx = b % Blocks.x, by = (b / Blocks.x) % Blocks.y, bz = b / (Blocks.x * Blocks.y);
                    int3 n0 = new int3(bx, by, bz) * 8;
                    for (int k = 0; k < 8; k++)
                        for (int j = 0; j < 8; j++)
                            for (int i = 0; i < 8; i++)
                            {
                                int3 n = n0 + new int3(i, j, k);
                                float g = math.all(n < Dims) ? Grid[n.x + n.y * sy + n.z * sz] : Band;
                                l[at * 512 + i + (j << 3) + (k << 6)] = g;
                            }
                }
                Holder[0] = l;
            }
        }

        /// <summary>Every band node's weights: the closest point on its nearest triangle, the three vertices' weights blended by its
        /// barycentric coordinates, the 4 largest (ties to the lower bone) renormalised and stored as 16-bit fractions summing to 65535.</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct NodeWeightsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> V;
            [ReadOnly] public NativeArray<int3> T;
            [ReadOnly] public NativeArray<int4> VB;
            [ReadOnly] public NativeArray<float4> VW;
            public UnsafeList<int> NearTri;
            public UnsafeList<int> Base;
            public UnsafeList<ulong> Mask;
            [ReadOnly] public NativeArray<UnsafeList<SkinnedNodeWeights>> Holder;
            public float3 Origin;
            public int3 Dims;
            public float H;
            public int Nodes;

            public void Execute(int w)
            {
                ulong m = Mask[w];
                if (m == 0) return;
                var list = Holder[0];
                int slot = Base[w];
                int sy = Dims.x, sz = Dims.x * Dims.y;
                for (int b = 0; b < 64; b++)
                {
                    if ((m & (1UL << b)) == 0) continue;
                    int node = w * 64 + b;
                    int tri = NearTri[node];
                    SkinnedNodeWeights nw = default;
                    if (tri >= 0)
                    {
                        int i = node % sy, j = (node / sy) % Dims.y, k = node / sz;
                        float3 q = Origin + new float3(i, j, k) * H;
                        int3 f = T[tri];
                        ClothMath.ClosestOnTriangle(q, V[f.x], V[f.y], V[f.z], out float3 bary);
                        nw = SkinnedNodeWeights.Blend(VB[f.x], VW[f.x], bary.x, VB[f.y], VW[f.y], bary.y, VB[f.z], VW[f.z], bary.z);
                    }
                    list[slot++] = nw;
                }
            }
        }
    }

    /// <summary>A field bake in progress: the distances and signs run as jobs; <see cref="Complete"/> waits for them and
    /// hands the field over. A newer bake may supersede an older one: complete the older and dispose its field.</summary>
    public sealed class BodyFieldBake
    {
        readonly BodyField field;
        readonly bool keepMesh;
        readonly Stopwatch sw;
        internal NativeArray<int> BandCount;
        /// <summary>Per block, 1 once the fill job has filled its distances (written by the jobs, read for the progress).</summary>
        internal UnsafeList<int> BlockDone;
        internal JobHandle FillHandle, Handle;
        /// <summary>(7.4, keepWeights) Per node its nearest triangle (band nodes) or -1, for the weights; freed at completion.</summary>
        internal UnsafeList<int> NearTri;
        /// <summary>(7.4, keepWeights) The band nodes' weights while the jobs grow them; handed to the field at completion.</summary>
        internal NativeArray<UnsafeList<SkinnedNodeWeights>> WeightHolder;
        /// <summary>(7.4, keepWeights) The sparse grid's values while the job grows them.</summary>
        internal NativeArray<UnsafeList<float>> ValueHolder;
        BodyField done;
        public int Blocks { get; }

        internal void DisposeWeightTemps()
        {
            if (NearTri.IsCreated) NearTri.Dispose();
            NearTri = default;
            if (WeightHolder.IsCreated)
            {
                var l = WeightHolder[0];
                if (l.IsCreated) l.Dispose();
                WeightHolder.Dispose();
            }
            if (ValueHolder.IsCreated)
            {
                var l = ValueHolder[0];
                if (l.IsCreated) l.Dispose();
                ValueHolder.Dispose();
            }
        }

        internal BodyFieldBake(BodyField f, int blocks, bool keepMesh, Stopwatch sw)
        {
            field = f; this.keepMesh = keepMesh; this.sw = sw; Blocks = blocks;
            BandCount = new NativeArray<int>(blocks, Allocator.Persistent);
            BlockDone = new UnsafeList<int>(blocks, Allocator.Persistent);
            BlockDone.Resize(blocks, NativeArrayOptions.ClearMemory);
        }

        /// <summary>The scheduled jobs have finished (Complete still has to be called).</summary>
        public bool IsCompleted => done != null || Handle.IsCompleted;

        /// <summary>
        /// The progress: 0.9 x the blocks whose distances are filled over all blocks, 0.9 when every block is (the far signs run), 1 when done. The
        /// blocks are counted from flags the fill job sets as it goes (a value may lag a block behind; the field never depends on it).
        /// </summary>
        public float Progress
        {
            get
            {
                if (done != null || Handle.IsCompleted) return 1f;
                if (FillHandle.IsCompleted || !BlockDone.IsCreated || Blocks == 0) return 0.9f;
                int n = 0;
                for (int b = 0; b < BlockDone.Length; b++) n += BlockDone[b];
                return 0.9f * n / Blocks;
            }
        }

        /// <summary>Waits for the jobs and returns the field (the same object on every call).</summary>
        public BodyField Complete()
        {
            if (done != null) return done;
            double before = sw.Elapsed.TotalMilliseconds;
            Handle.Complete();
            int bn = 0;
            for (int b = 0; b < BandCount.Length; b++) bn += BandCount[b];
            BandCount.Dispose();
            if (BlockDone.IsCreated) BlockDone.Dispose();
            if (WeightHolder.IsCreated)
            {
                field.NodeWeights = WeightHolder[0];
                WeightHolder[0] = default;
                WeightHolder.Dispose();
            }
            if (NearTri.IsCreated) { NearTri.Dispose(); NearTri = default; }
            if (ValueHolder.IsCreated)
            {
                field.BlockValues = ValueHolder[0];
                ValueHolder[0] = default;
                ValueHolder.Dispose();
                field.DropDense();
            }
            field.FinishBake(bn, sw.Elapsed.TotalMilliseconds - field.MsSkin - field.MsStructure, keepMesh, sw.Elapsed.TotalMilliseconds);
            done = field;
            return done;
        }
    }
}
