// (7.4) The worn garments a character's chains meet, as one-sided surfaces: every registered garment
// renderer (its current mesh's vertices, triangles and skin weights; up to 64, each a slot of the instances' garment masks) skinned
// on the CPU in a Burst job with the frame's skin matrices (linear blend: the blended matrix of the four weights, as the kernel's
// other jobs), the active slots' triangles near the chains (their box grown by the reach meets the chains' bounds) collected with
// their outward normals and bounding spheres and put in a cell hash (each triangle in the cells its own box touches, cells of twice
// the mean edge). A chain frame gathers per particle the triangles within its reach and its travel (a broadphase once a frame); each
// substep tests those candidates (Bridson, Fedkiw, Anderson 2002 proximity). A triangle's outward side is its winding normal
// times a sign taken once per garment and body field (Orient): the skinned field's gradient at its centroid, or beyond the field's
// band the direction from the nearest bone's skinned centroid to it; a triangle with no field keeps its winding. A particle's
// contact (ChainSubstep) reads the per-frame arrays only.
using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>What a chain step reads of the garments (the frame's active triangles, their outward normals, slots and hash).</summary>
    public struct GarmentView
    {
        [ReadOnly] public NativeArray<float3> Positions, PrevPositions;
        [ReadOnly] public NativeArray<int3> Triangles;
        [ReadOnly] public NativeArray<float3> Outward;
        [ReadOnly] public NativeArray<int> Slot;
        /// <summary>Per active triangle its bounding sphere (centre, radius) and the first cell of its box in the hash.</summary>
        [ReadOnly] public NativeArray<float4> Sphere;
        [ReadOnly] public NativeArray<int3> CellMin;
        [ReadOnly] public NativeArray<UnsafeList<int>> Hash;
        [ReadOnly] public NativeArray<UnsafeList<int3>> HashCell;
        /// <summary>[0] the cell, [1] the bucket mask, [2] the largest vertex move since the previous frame, [3] the reach.</summary>
        [ReadOnly] public NativeArray<float> Info;
    }

    public sealed class GarmentSurface : IDisposable
    {
        public const int MaxSlots = 64;

        struct SlotInfo { public bool Used; public int Vertices, Triangles, Bones; }
        readonly SlotInfo[] slots = new SlotInfo[MaxSlots];

        // registered garments, concatenated in slot order (rebuilt when a garment comes or goes)
        NativeList<float3> src;
        NativeList<int4> srcBone;
        NativeList<float4> srcWeight;
        NativeList<int> vertSlot;
        NativeList<int3> tris;
        NativeList<int> triSlot;
        NativeList<sbyte> triSign;
        NativeList<float4x4> skin;
        NativeArray<int> skinStart, vertStart, triStart;
        NativeArray<byte> active, activePrev;
        // the per-slot sources (kept so the concatenation can be rebuilt)
        readonly List<(NativeArray<float3> v, NativeArray<int3> t, NativeArray<int4> b, NativeArray<float4> w)> own = new List<(NativeArray<float3>, NativeArray<int3>, NativeArray<int4>, NativeArray<float4>)>();

        // the frame
        NativeList<float3> pos, prev;
        NativeList<float3> triOut;
        NativeList<float4> triSphere, aSphere;
        NativeList<byte> triKeep;
        NativeList<float> triEdge, vertMove;
        NativeList<int3> aTri;
        NativeList<float3> aOut;
        NativeList<int> aSlot;
        NativeList<int3> aCellMin;
        NativeArray<UnsafeList<int>> hash;
        NativeArray<UnsafeList<int3>> hashCell;
        NativeArray<float> info;
        NativeParallelHashSet<int3> occ;
        NativeArray<int3> occBounds;
        NativeList<float4> occBig;
        // the sphere form's inputs while it schedules (read at schedule time)
        NativeArray<float4> sphereIn;
        bool sphereMode;
        float sphereCell;
        NativeList<byte> vertMark, vertSkinned;
        bool havePositions;
        /// <summary>The blocks of the skinning and the triangle test (K7): per block of <see cref="Block"/> vertices its largest move, per block
        /// of triangles its kept count (the frame job walks the blocks with kept triangles only).</summary>
        NativeList<float> blockMove;
        NativeList<int> blockKept;
        const int Block = 256;
        /// <summary>A diagnostic (false: the product, K7): the frame job scans every triangle and vertex as before K7 (KG's identity control).</summary>
        public bool SerialCompaction = false;
        /// <summary>A diagnostic (false: the product, the lead's ruling of 2026-11-17 17:3x): skin only the vertices of the triangles that were
        /// near the chains' cells at the last frame's positions (grown by twice the garments' last move and 0.05). It misses a garment region
        /// that moves into a particle's reach while unskinned (KG's control); false skins every vertex of the active renderers every frame, and
        /// the kept set is decided on the current positions only.</summary>
        public bool SkinNearOnly = false;
        /// <summary>The culling looks up only the cells inside the occupied cells' bounds (the same triangles kept; false: every cell of a
        /// triangle's range, the diagnostic of KG's identity check).</summary>
        public bool CellBoundsCull = true;

        public GarmentSurface()
        {
            src = new NativeList<float3>(256, Allocator.Persistent);
            srcBone = new NativeList<int4>(256, Allocator.Persistent);
            srcWeight = new NativeList<float4>(256, Allocator.Persistent);
            vertSlot = new NativeList<int>(256, Allocator.Persistent);
            tris = new NativeList<int3>(256, Allocator.Persistent);
            triSlot = new NativeList<int>(256, Allocator.Persistent);
            triSign = new NativeList<sbyte>(256, Allocator.Persistent);
            skin = new NativeList<float4x4>(64, Allocator.Persistent);
            skinStart = new NativeArray<int>(MaxSlots + 1, Allocator.Persistent);
            vertStart = new NativeArray<int>(MaxSlots + 1, Allocator.Persistent);
            triStart = new NativeArray<int>(MaxSlots + 1, Allocator.Persistent);
            active = new NativeArray<byte>(MaxSlots, Allocator.Persistent);
            activePrev = new NativeArray<byte>(MaxSlots, Allocator.Persistent);
            pos = new NativeList<float3>(256, Allocator.Persistent);
            prev = new NativeList<float3>(256, Allocator.Persistent);
            aTri = new NativeList<int3>(256, Allocator.Persistent);
            aOut = new NativeList<float3>(256, Allocator.Persistent);
            aSlot = new NativeList<int>(256, Allocator.Persistent);
            aCellMin = new NativeList<int3>(256, Allocator.Persistent);
            triOut = new NativeList<float3>(256, Allocator.Persistent);
            triSphere = new NativeList<float4>(256, Allocator.Persistent);
            aSphere = new NativeList<float4>(256, Allocator.Persistent);
            triKeep = new NativeList<byte>(256, Allocator.Persistent);
            triEdge = new NativeList<float>(256, Allocator.Persistent);
            vertMove = new NativeList<float>(256, Allocator.Persistent);
            hash = new NativeArray<UnsafeList<int>>(2, Allocator.Persistent);
            var st = new UnsafeList<int>(2, Allocator.Persistent);
            st.Resize(2, NativeArrayOptions.ClearMemory);
            hash[0] = st;
            hash[1] = new UnsafeList<int>(2, Allocator.Persistent);
            hashCell = new NativeArray<UnsafeList<int3>>(1, Allocator.Persistent);
            hashCell[0] = new UnsafeList<int3>(2, Allocator.Persistent);
            info = new NativeArray<float>(4, Allocator.Persistent);
            info[0] = 1f;
            occ = new NativeParallelHashSet<int3>(1024, Allocator.Persistent);
            occBounds = new NativeArray<int3>(2, Allocator.Persistent);
            occBig = new NativeList<float4>(4, Allocator.Persistent);
            vertMark = new NativeList<byte>(256, Allocator.Persistent);
            vertSkinned = new NativeList<byte>(256, Allocator.Persistent);
            blockMove = new NativeList<float>(16, Allocator.Persistent);
            blockKept = new NativeList<int>(16, Allocator.Persistent);
            for (int i = 0; i < MaxSlots; i++) own.Add(default);
        }

        /// <summary>
        /// Registers a garment renderer (its vertices in mesh space, triangles as index triples, per vertex 4 bone indices and weights,
        /// its bone count = the skin matrices it takes): copied; returns its slot (the lowest free, -1 when all 64 are used). The slot is
        /// active and not oriented (its triangles keep their winding until <see cref="Orient"/>).
        /// </summary>
        public int Add(NativeArray<float3> vertices, NativeArray<int> indices, NativeArray<int4> boneIndex, NativeArray<float4> boneWeight, int bones)
        {
            if (boneIndex.Length != vertices.Length || boneWeight.Length != vertices.Length) throw new ArgumentException("a garment needs bone indices and weights for every vertex");
            int s = -1;
            for (int i = 0; i < MaxSlots; i++) if (!slots[i].Used) { s = i; break; }
            if (s < 0) return -1;
            int nt = indices.Length / 3;
            var v = new NativeArray<float3>(vertices, Allocator.Persistent);
            var t = new NativeArray<int3>(nt, Allocator.Persistent);
            for (int k = 0; k < nt; k++) t[k] = new int3(indices[3 * k], indices[3 * k + 1], indices[3 * k + 2]);
            var b = new NativeArray<int4>(boneIndex, Allocator.Persistent);
            var w = new NativeArray<float4>(boneWeight, Allocator.Persistent);
            own[s] = (v, t, b, w);
            slots[s] = new SlotInfo { Used = true, Vertices = vertices.Length, Triangles = nt, Bones = math.max(0, bones) };
            Rebuild();
            active[s] = 1;
            return s;
        }

        /// <summary>Takes a garment off the surface (its slot becomes free).</summary>
        public void Remove(int slot)
        {
            if (slot < 0 || slot >= MaxSlots || !slots[slot].Used) return;
            var o = own[slot];
            o.v.Dispose(); o.t.Dispose(); o.b.Dispose(); o.w.Dispose();
            own[slot] = default;
            slots[slot] = default;
            active[slot] = 0;
            activePrev[slot] = 0;
            Rebuild();
        }

        public bool Used(int slot) => slot >= 0 && slot < MaxSlots && slots[slot].Used;

        /// <summary>Whether a slot's triangles are skinned and met this frame (the runtime's bounds test: the renderer's bounds + 0.5 meeting
        /// the chains' particle bounds).</summary>
        public void SetActive(int slot, bool on) { if (Used(slot)) active[slot] = (byte)(on ? 1 : 0); }
        public bool IsActive(int slot) => Used(slot) && active[slot] != 0;

        /// <summary>Copies a slot's skin matrices for the frame (bone_j.localToWorld x bindpose_j; as many as its bone count).</summary>
        public void SetSkin(int slot, NativeArray<float4x4> matrices)
        {
            if (!Used(slot)) throw new ArgumentException("no garment in slot " + slot);
            int n = math.min(matrices.Length, slots[slot].Bones);
            int at = skinStart[slot];
            for (int i = 0; i < n; i++) skin[at + i] = matrices[i];
        }

        /// <summary>A slot's triangles oriented away from the body (0: by winding, before <see cref="Orient"/> or where no field answered).</summary>
        public int Oriented(int slot)
        {
            if (!Used(slot)) return 0;
            int n = 0;
            for (int t = triStart[slot]; t < triStart[slot + 1]; t++) if (triSign[t] != 0) n++;
            return n;
        }

        public int Vertices => src.Length;
        public int Triangles => tris.Length;
        /// <summary>The active triangles of the last <see cref="Schedule"/>.</summary>
        public int ActiveTriangles => aTri.Length;
        /// <summary>The largest vertex move of the last frame (0 on the first).</summary>
        public float Moved => info[2];

        public long Bytes =>
            (long)src.Length * (12 + 16 + 16 + 4 + 12 + 12) + (long)tris.Length * (12 + 4 + 1) + (long)skin.Length * 64 + (long)aTri.Length * (12 + 12 + 4)
            + (hash[0].Length + hash[1].Length) * 4L + hashCell[0].Length * 12L;

        void Rebuild()
        {
            src.Clear(); srcBone.Clear(); srcWeight.Clear(); vertSlot.Clear(); tris.Clear(); triSlot.Clear(); triSign.Clear(); skin.Clear();
            for (int s = 0; s < MaxSlots; s++)
            {
                vertStart[s] = src.Length; triStart[s] = tris.Length; skinStart[s] = skin.Length;
                if (!slots[s].Used) continue;
                var o = own[s];
                int v0 = src.Length;
                src.AddRange(o.v); srcBone.AddRange(o.b); srcWeight.AddRange(o.w);
                for (int i = 0; i < o.v.Length; i++) vertSlot.Add(s);
                for (int t = 0; t < o.t.Length; t++) { tris.Add(o.t[t] + v0); triSlot.Add(s); triSign.Add(0); }
                for (int b = 0; b < slots[s].Bones; b++) skin.Add(float4x4.identity);
            }
            vertStart[MaxSlots] = src.Length; triStart[MaxSlots] = tris.Length; skinStart[MaxSlots] = skin.Length;
            pos.Resize(src.Length, NativeArrayOptions.ClearMemory);
            prev.Resize(src.Length, NativeArrayOptions.ClearMemory);
            triOut.Resize(tris.Length, NativeArrayOptions.ClearMemory);
            triSphere.Resize(tris.Length, NativeArrayOptions.ClearMemory);
            triKeep.Resize(tris.Length, NativeArrayOptions.ClearMemory);
            triEdge.Resize(tris.Length, NativeArrayOptions.ClearMemory);
            vertMove.Resize(src.Length, NativeArrayOptions.ClearMemory);
            vertMark.Resize(src.Length, NativeArrayOptions.ClearMemory);
            vertSkinned.Resize(src.Length, NativeArrayOptions.ClearMemory);
            blockMove.Resize(math.max(1, (src.Length + Block - 1) / Block), NativeArrayOptions.ClearMemory);
            blockKept.Resize(math.max(1, (tris.Length + Block - 1) / Block), NativeArrayOptions.ClearMemory);
            havePositions = false;
        }

        /// <summary>
        /// The frame: every active slot's vertices skinned (the previous positions kept for the friction of a moving garment), the active
        /// triangles whose box grown by <paramref name="reach"/> meets the chains' bounds (<paramref name="boundsMin"/>, <paramref name="boundsMax"/>;
        /// the default: everything) with their outward normals and bounding spheres, and the hash of them (each in the cells its own box
        /// touches, cells of max(2 x the mean edge, 1e-3)). reach: the largest contact distance of the chains (a radius + the gap). Complete
        /// the handle before reading <see cref="View"/> or changing the surface.
        /// </summary>
        public JobHandle Schedule(float reach, JobHandle dependsOn = default) => Schedule(reach, new float3(-1e9f), new float3(1e9f), dependsOn);

        public JobHandle Schedule(float reach, float3 boundsMin, float3 boundsMax, JobHandle dependsOn = default) =>
            Schedule(reach, boundsMin, boundsMax, default, 0f, dependsOn);

        /// <summary>
        /// The frame with the triangles near the chains' particles only: a triangle is kept when its box grown by <paramref name="pointReach"/>
        /// meets a cell (of that size) holding one of <paramref name="points"/> (the chains' particles and animated positions this frame; the
        /// array is read by the jobs: keep it until the handle completes). pointReach: the largest broadphase radius of a particle
        /// (its contact distance or the deep limit, and its travel over the frame). The skinning and the hash as the bounds form.
        /// </summary>
        public JobHandle Schedule(float reach, NativeArray<float3> points, float pointReach, JobHandle dependsOn = default)
        {
            float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue);
            for (int i = 0; i < points.Length; i++) { lo = math.min(lo, points[i]); hi = math.max(hi, points[i]); }
            if (points.Length == 0) { lo = hi = float3.zero; }
            return Schedule(reach, lo - pointReach, hi + pointReach, points, pointReach, dependsOn);
        }

        /// <summary>
        /// The frame with the triangles near the chains' particles, each particle with its own reach (the lead's ruling of 2026-11-17 16:3x):
        /// <paramref name="spheres"/> (xyz a particle's position at the frame's start, w its broadphase reach; <see cref="ChainSolver.GarmentSpheres"/>)
        /// fill the cells their boxes touch (cells of the spheres' median reach, at least 0.1; a sphere over 16 cells across is tested on its
        /// own), and a triangle is kept when a cell its box touches is filled or it is within a large sphere: every triangle within a
        /// particle's reach is kept and skinned. The array is read by the jobs: keep it until the handle completes.
        /// </summary>
        public JobHandle Schedule(float reach, NativeArray<float4> spheres, JobHandle dependsOn = default)
        {
            float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue);
            var radii = new float[spheres.Length];
            for (int i = 0; i < spheres.Length; i++)
            {
                float4 q = spheres[i];
                lo = math.min(lo, q.xyz - q.w); hi = math.max(hi, q.xyz + q.w);
                radii[i] = q.w;
            }
            if (spheres.Length == 0) { lo = hi = float3.zero; }
            System.Array.Sort(radii);
            sphereCell = math.max(0.1f, radii.Length == 0 ? 0.1f : radii[radii.Length / 2]);
            sphereIn = spheres;
            sphereMode = true;
            try { return Schedule(reach, lo, hi, default, 0f, dependsOn); }
            finally { sphereMode = false; sphereIn = default; }
        }

        /// <summary>Runs the sphere form and completes it.</summary>
        public void Update(float reach, NativeArray<float4> spheres) => Schedule(reach, spheres).Complete();

        /// <summary>The sphere form stage by stage with a clock (as <see cref="UpdateTimed(float, NativeArray{float3}, float, double[])"/>).</summary>
        public void UpdateTimed(float reach, NativeArray<float4> spheres, double[] ms)
        {
            stageMs = ms;
            try { Schedule(reach, spheres).Complete(); }
            finally { stageMs = null; }
        }

        /// <summary>The points form of the frame run stage by stage with a clock (the occupancy, the skinning, the triangles, the compaction and
        /// hash): milliseconds per stage into <paramref name="ms"/> (4 entries; a diagnostic of the time rows, the same results).</summary>
        public void UpdateTimed(float reach, NativeArray<float3> points, float pointReach, double[] ms)
        {
            stageMs = ms;
            try { Schedule(reach, points, pointReach).Complete(); }
            finally { stageMs = null; }
        }

        double[] stageMs;
        static double Ms(long t0) => (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

        JobHandle Schedule(float reach, float3 boundsMin, float3 boundsMax, NativeArray<float3> points, float pointReach, JobHandle dependsOn)
        {
            if (stageMs != null) return ScheduleTimed(reach, boundsMin, boundsMax, points, pointReach, dependsOn);
            bool useOcc = sphereMode || (points.IsCreated && pointReach > 0f);
            float occCell = sphereMode ? sphereCell : math.max(pointReach, 0.1f);
            float occReach = sphereMode ? 0f : math.max(pointReach, reach);
            bool near = useOcc && SkinNearOnly && havePositions && !jump;
            if (useOcc) dependsOn = sphereMode
                ? new SphereOccJob { Spheres = sphereIn, Cell = occCell, Set = occ, Bounds = occBounds, Big = occBig, Unbounded = !CellBoundsCull }.Schedule(dependsOn)
                : new OccJob { Points = points, Cell = occCell, Set = occ, Bounds = occBounds, Big = occBig, Unbounded = !CellBoundsCull }.Schedule(dependsOn);
            if (near) dependsOn = MarkSchedule(occCell, occReach, dependsOn);
            var h = new SkinJob
            {
                Src = src.AsArray(), Bone = srcBone.AsArray(), Weight = srcWeight.AsArray(), VertSlot = vertSlot.AsArray(), Skin = skin.AsArray(), SkinStart = skinStart,
                Active = active, ActivePrev = activePrev, Pos = pos.AsArray(), Prev = prev.AsArray(), First = !havePositions || jump,
                NearOnly = near, Mark = vertMark.AsArray(), Skinned = vertSkinned.AsArray(), Move = vertMove.AsArray(), BlockMove = blockMove.AsArray(), N = src.Length,
            }.Schedule(blockMove.Length, 1, dependsOn);
            havePositions = true;
            jump = false;
            h = new TriJob
            {
                Pos = pos.AsArray(), Tris = tris.AsArray(), TriSlot = triSlot.AsArray(), TriSign = triSign.AsArray(), Active = active,
                Out = triOut.AsArray(), Sphere = triSphere.AsArray(), Keep = triKeep.AsArray(), Edge = triEdge.AsArray(), Lo = boundsMin - reach, Hi = boundsMax + reach,
                UseOcc = useOcc, Occ = occ, OccBounds = occBounds, OccCell = occCell, OccReach = occReach, Skinned = vertSkinned.AsArray(),
                Conservative = sphereMode, Big = occBig.AsDeferredJobArray(), BlockKept = blockKept.AsArray(), N = tris.Length,
            }.Schedule(blockKept.Length, 1, h);
            return new FrameJob
            {
                Pos = pos.AsArray(), Prev = prev.AsArray(), Tris = tris.AsArray(), TriSlot = triSlot.AsArray(), Active = active, VertSlot = vertSlot.AsArray(),
                TriOut = triOut.AsArray(), TriSphere = triSphere.AsArray(), Keep = triKeep.AsArray(), Skinned = vertSkinned.AsArray(), Edge = triEdge.AsArray(), Move = vertMove.AsArray(),
                ATri = aTri, AOut = aOut, ASlot = aSlot, ASphere = aSphere, ACellMin = aCellMin, Hash = hash, HashCell = hashCell, Info = info, Reach = math.max(reach, 1e-3f), ActivePrev = activePrev,
                BlockMove = blockMove.AsArray(), BlockKept = blockKept.AsArray(), Serial = SerialCompaction,
            }.Schedule(h);
        }

        JobHandle ScheduleTimed(float reach, float3 boundsMin, float3 boundsMax, NativeArray<float3> points, float pointReach, JobHandle dependsOn)
        {
            dependsOn.Complete();
            bool useOcc = sphereMode || (points.IsCreated && pointReach > 0f);
            float occCell = sphereMode ? sphereCell : math.max(pointReach, 0.1f);
            float occReach = sphereMode ? 0f : math.max(pointReach, reach);
            long t = System.Diagnostics.Stopwatch.GetTimestamp();
            bool near = useOcc && SkinNearOnly && havePositions && !jump;
            if (useOcc)
            {
                if (sphereMode) new SphereOccJob { Spheres = sphereIn, Cell = occCell, Set = occ, Bounds = occBounds, Big = occBig, Unbounded = !CellBoundsCull }.Schedule().Complete();
                else new OccJob { Points = points, Cell = occCell, Set = occ, Bounds = occBounds, Big = occBig, Unbounded = !CellBoundsCull }.Schedule().Complete();
            }
            if (near) MarkSchedule(occCell, occReach, default).Complete();
            stageMs[0] = Ms(t); t = System.Diagnostics.Stopwatch.GetTimestamp();
            new SkinJob
            {
                Src = src.AsArray(), Bone = srcBone.AsArray(), Weight = srcWeight.AsArray(), VertSlot = vertSlot.AsArray(), Skin = skin.AsArray(), SkinStart = skinStart,
                Active = active, ActivePrev = activePrev, Pos = pos.AsArray(), Prev = prev.AsArray(), First = !havePositions || jump,
                NearOnly = near, Mark = vertMark.AsArray(), Skinned = vertSkinned.AsArray(), Move = vertMove.AsArray(), BlockMove = blockMove.AsArray(), N = src.Length,
            }.Schedule(blockMove.Length, 1).Complete();
            havePositions = true;
            jump = false;
            stageMs[1] = Ms(t); t = System.Diagnostics.Stopwatch.GetTimestamp();
            new TriJob
            {
                Pos = pos.AsArray(), Tris = tris.AsArray(), TriSlot = triSlot.AsArray(), TriSign = triSign.AsArray(), Active = active,
                Out = triOut.AsArray(), Sphere = triSphere.AsArray(), Keep = triKeep.AsArray(), Edge = triEdge.AsArray(), Lo = boundsMin - reach, Hi = boundsMax + reach,
                UseOcc = useOcc, Occ = occ, OccBounds = occBounds, OccCell = occCell, OccReach = occReach, Skinned = vertSkinned.AsArray(),
                Conservative = sphereMode, Big = occBig.AsDeferredJobArray(), BlockKept = blockKept.AsArray(), N = tris.Length,
            }.Schedule(blockKept.Length, 1).Complete();
            stageMs[2] = Ms(t); t = System.Diagnostics.Stopwatch.GetTimestamp();
            new FrameJob
            {
                Pos = pos.AsArray(), Prev = prev.AsArray(), Tris = tris.AsArray(), TriSlot = triSlot.AsArray(), Active = active, VertSlot = vertSlot.AsArray(),
                TriOut = triOut.AsArray(), TriSphere = triSphere.AsArray(), Keep = triKeep.AsArray(), Skinned = vertSkinned.AsArray(), Edge = triEdge.AsArray(), Move = vertMove.AsArray(),
                ATri = aTri, AOut = aOut, ASlot = aSlot, ASphere = aSphere, ACellMin = aCellMin, Hash = hash, HashCell = hashCell, Info = info, Reach = math.max(reach, 1e-3f), ActivePrev = activePrev,
                BlockMove = blockMove.AsArray(), BlockKept = blockKept.AsArray(), Serial = SerialCompaction,
            }.Schedule().Complete();
            stageMs[3] = Ms(t);
            return default;
        }

        /// <summary>The vertices of the triangles near the chains' cells at the last frame's positions (grown by twice the garments' last move and
        /// 0.05) marked for the skinning.</summary>
        JobHandle MarkSchedule(float occCell, float occReach, JobHandle dependsOn)
        {
            var h = new ClearMarkJob { Mark = vertMark.AsArray() }.Schedule(vertMark.Length, 1024, dependsOn);
            return new MarkJob
            {
                Pos = pos.AsArray(), Tris = tris.AsArray(), TriSlot = triSlot.AsArray(), Active = active, Occ = occ, OccBounds = occBounds, OccCell = occCell,
                OccReach = occReach, Info = info, Mark = vertMark.AsArray(), Conservative = sphereMode, Big = occBig.AsDeferredJobArray(),
            }.Schedule(tris.Length, 256, h);
        }

        bool jump;

        /// <summary>A jump (a carry frame: the body or the garments teleported): the next frame skins every vertex and takes its positions as
        /// the previous ones too (Prev := Pos, the frame's move 0), so the contacts' friction does not drag a particle by the jump.</summary>
        public void Jump() => jump = true;

        /// <summary>Runs <see cref="Schedule(float, JobHandle)"/> and completes it.</summary>
        public void Update(float reach) => Schedule(reach).Complete();

        /// <summary>Runs the points form of the frame and completes it.</summary>
        public void Update(float reach, NativeArray<float3> points, float pointReach) => Schedule(reach, points, pointReach).Complete();

        /// <summary>Runs <see cref="Schedule(float, float3, float3, JobHandle)"/> with the chains' bounds and completes it.</summary>
        public void Update(float reach, float3 boundsMin, float3 boundsMax) => Schedule(reach, boundsMin, boundsMax).Complete();

        /// <summary>
        /// The sides of every triangle (all slots, at their last skinned positions: run after a frame): the skinned fields' outward direction
        /// at the triangle's centroid where a field answers (the field with the smallest |d|), else the direction from the nearest bone's
        /// skinned centroid of the first field, else the winding (0). Run once a garment is added and when a body field is (re)baked.
        /// </summary>
        public void Orient(IReadOnlyList<SkinnedField> fields)
        {
            var desc = new NativeArray<SkinnedFieldDesc>(fields?.Count ?? 0, Allocator.TempJob);
            try
            {
                for (int i = 0; i < desc.Length; i++) desc[i] = fields[i].Desc;
                new OrientJob { Pos = pos.AsArray(), Tris = tris.AsArray(), Sign = triSign.AsArray(), Fields = desc }.Schedule(tris.Length, 64).Complete();
            }
            finally { desc.Dispose(); }
        }

        /// <summary>The frame's arrays for a chain step.</summary>
        public GarmentView View => new GarmentView
        {
            Positions = pos.AsArray(), PrevPositions = prev.AsArray(), Triangles = aTri.AsArray(), Outward = aOut.AsArray(), Slot = aSlot.AsArray(),
            Sphere = aSphere.AsArray(), CellMin = aCellMin.AsArray(), Hash = hash, HashCell = hashCell, Info = info,
        };

        /// <summary>The frame's arrays for a chain step scheduled on the frame's handle before it completes (K7, the lead's 21:3x ruling: the
        /// lists the frame job sizes are read at the step's start; the step reads the active count there).</summary>
        public GarmentView DeferredView => new GarmentView
        {
            Positions = pos.AsDeferredJobArray(), PrevPositions = prev.AsDeferredJobArray(), Triangles = aTri.AsDeferredJobArray(), Outward = aOut.AsDeferredJobArray(),
            Slot = aSlot.AsDeferredJobArray(), Sphere = aSphere.AsDeferredJobArray(), CellMin = aCellMin.AsDeferredJobArray(), Hash = hash, HashCell = hashCell, Info = info,
        };

        /// <summary>The skinned position of vertex <paramref name="i"/> of a slot (tests).</summary>
        public float3 Position(int slot, int i) => pos[vertStart[slot] + i];

        /// <summary>Vertex <paramref name="i"/> of a slot was skinned in the last frame (tests: a vertex not skinned keeps an older position
        /// and its triangles are not kept).</summary>
        public bool Fresh(int slot, int i) => vertSkinned[vertStart[slot] + i] != 0;

        public void Dispose()
        {
            for (int s = 0; s < MaxSlots; s++)
            {
                if (!slots[s].Used) continue;
                var o = own[s];
                o.v.Dispose(); o.t.Dispose(); o.b.Dispose(); o.w.Dispose();
                slots[s] = default;
            }
            src.Dispose(); srcBone.Dispose(); srcWeight.Dispose(); vertSlot.Dispose(); tris.Dispose(); triSlot.Dispose(); triSign.Dispose(); skin.Dispose();
            skinStart.Dispose(); vertStart.Dispose(); triStart.Dispose(); active.Dispose(); activePrev.Dispose();
            pos.Dispose(); prev.Dispose(); aTri.Dispose(); aOut.Dispose(); aSlot.Dispose(); triOut.Dispose(); triSphere.Dispose(); aSphere.Dispose(); triKeep.Dispose(); aCellMin.Dispose(); triEdge.Dispose(); vertMove.Dispose();
            for (int k = 0; k < hash.Length; k++) hash[k].Dispose();
            hash.Dispose();
            hashCell[0].Dispose(); hashCell.Dispose();
            info.Dispose();
            occ.Dispose(); occBounds.Dispose(); occBig.Dispose();
            vertMark.Dispose(); vertSkinned.Dispose();
            blockMove.Dispose(); blockKept.Dispose();
        }

        // ------------------------------------------------------------ the contact (called from the chain substep)

        /// <summary>
        /// The broadphase of one particle for a frame: the active triangles of <paramref name="mask"/> whose bounding sphere comes within
        /// <paramref name="radius"/> of x (its contact distance and its travel over the frame), nearest first when more than the list holds
        /// (<paramref name="max"/> entries from <paramref name="at"/>). Returns the count.
        /// </summary>
        public static int Broadphase(in GarmentView g, float3 x, float radius, ulong mask, NativeArray<int> into, NativeArray<float> dist, int at, int max)
        {
            if (g.Triangles.Length == 0) return 0;
            float cell = g.Info[0];
            int hmask = (int)g.Info[1];
            var start = g.Hash[0];
            var entry = g.Hash[1];
            var cells = g.HashCell[0];
            int3 c0 = (int3)math.floor((x - radius) / cell), c1 = (int3)math.floor((x + radius) / cell);
            c1 = math.min(c1, c0 + 15);
            int n = 0;
            for (int cz = c0.z; cz <= c1.z; cz++)
                for (int cy = c0.y; cy <= c1.y; cy++)
                    for (int cx = c0.x; cx <= c1.x; cx++)
                    {
                        int3 c = new int3(cx, cy, cz);
                        int bk = ClothCollision.Bucket(c, hmask);
                        for (int k = start[bk]; k < start[bk + 1]; k++)
                        {
                            if (math.any(cells[k] != c)) continue;
                            int t = entry[k];
                            if (((mask >> g.Slot[t]) & 1UL) == 0) continue;
                            float4 sp = g.Sphere[t];
                            float d = math.distance(x, sp.xyz) - sp.w;
                            if (d > radius) continue;
                            // once a triangle: only from the first of its cells inside the queried range
                            if (math.any(math.max(g.CellMin[t], c0) != c)) continue;
                            if (n < max) { into[at + n] = t; dist[at + n] = d; n++; continue; }
                            // full: replace the farthest when nearer (ties keep the earlier)
                            int far = 0;
                            for (int j = 1; j < n; j++) if (dist[at + j] > dist[at + far]) far = j;
                            if (d < dist[at + far]) { into[at + far] = t; dist[at + far] = d; }
                        }
                    }
            return n;
        }

        /// <summary>
        /// One particle against its candidate triangles: a triangle whose plane projection of x falls inside it and on whose inner
        /// side (or within <paramref name="want"/> = r + gap on its outer side) x lies is a contact, unless the particle began the substep (p)
        /// more than <paramref name="deep"/> on its inner side (left there; counted in <paramref name="leftInside"/> while it is still on
        /// the inner side); the largest push to the outer side at <paramref name="want"/> wins, then friction against the triangle's motion
        /// (the frame's, times <paramref name="motionScale"/>). Returns x.
        /// </summary>
        public static float3 Contact(in GarmentView g, float3 x, float3 p, NativeArray<int> cand, int at, int count, float want, float deep, float mus, float muk, float motionScale, ref bool leftInside, ref int contacts) =>
            Contact(g, x, p, cand, at, count, want, deep, mus, muk, motionScale, ref leftInside, ref contacts, out _, out _, out _);

        /// <summary>As <see cref="Contact(in GarmentView, float3, float3, NativeArray{int}, int, int, float, float, float, float, float, ref bool, ref int)"/>,
        /// with the push it made: its normal, depth (0: none) and the triangle's move over the substep (the frame's times motionScale).</summary>
        public static float3 Contact(in GarmentView g, float3 x, float3 p, NativeArray<int> cand, int at, int count, float want, float deep, float mus, float muk, float motionScale, ref bool leftInside, ref int contacts,
                                     out float3 pushNormal, out float pushDepth, out float3 pushMove) =>
            Contact(g, x, p, cand, default, at, count, float.MaxValue, want, deep, mus, muk, motionScale, ref leftInside, ref contacts, out pushNormal, out pushDepth, out pushMove);

        /// <summary>As the contact above, with (4') the lead's 21:4x ruling: a candidate whose frame-broadphase sphere distance
        /// (<paramref name="candDist"/>) exceeds <paramref name="skip"/> (the caller's bound: the test's own bound plus the particle's move since
        /// the broadphase plus the float margin) cannot pass the sphere check and is skipped; the order of the rest kept (float.MaxValue: none
        /// skipped; candDist is then not read).</summary>
        public static float3 Contact(in GarmentView g, float3 x, float3 p, NativeArray<int> cand, NativeArray<float> candDist, int at, int count, float skip, float want, float deep, float mus, float muk, float motionScale,
                                     ref bool leftInside, ref int contacts, out float3 pushNormal, out float pushDepth, out float3 pushMove)
        {
            pushNormal = float3.zero; pushDepth = 0f; pushMove = float3.zero;
            float best = 0f;
            float3 bn = float3.zero, bmove = float3.zero;
            bool skipping = skip < float.MaxValue;
            for (int j = 0; j < count; j++)
            {
                if (skipping && candDist[at + j] > skip) continue;
                int t = cand[at + j];
                float4 sp = g.Sphere[t];
                if (math.distance(x, sp.xyz) - sp.w > math.max(want, deep)) continue;
                int3 f = g.Triangles[t];
                float3 a = g.Positions[f.x], b = g.Positions[f.y], cc = g.Positions[f.z];
                if (!ClothMath.PlaneProject(x, a, b, cc, out float3 n, out float3 bary, out float dist)) continue;
                if (math.any(bary < 0f)) continue;
                float3 o = g.Outward[t];
                if (math.dot(n, o) < 0f) { n = -n; dist = -dist; }
                // where the particle began the substep
                float dp = math.dot(p - a, n);
                if (dp < -deep) { if (dist < 0f) leftInside = true; continue; }
                if (dist >= want) continue;
                float push = want - dist;
                if (push > best)
                {
                    best = push; bn = n;
                    bmove = bary.x * (a - g.PrevPositions[f.x]) + bary.y * (b - g.PrevPositions[f.y]) + bary.z * (cc - g.PrevPositions[f.z]);
                }
            }
            if (best > 0f)
            {
                contacts++;
                pushNormal = bn; pushDepth = best; pushMove = bmove * motionScale;
                x += bn * best;
                x = ClothMath.Friction(x, p, bn, best, bmove * motionScale, mus, muk);
            }
            return x;
        }

        // ------------------------------------------------------------ jobs

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SkinJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Src;
            [ReadOnly] public NativeArray<int4> Bone;
            [ReadOnly] public NativeArray<float4> Weight;
            [ReadOnly] public NativeArray<int> VertSlot;
            [ReadOnly] public NativeArray<float4x4> Skin;
            [ReadOnly] public NativeArray<int> SkinStart;
            [ReadOnly] public NativeArray<byte> Active, ActivePrev;
            [NativeDisableParallelForRestriction] public NativeArray<float3> Pos, Prev;
            public bool First;
            public bool NearOnly;
            [ReadOnly] public NativeArray<byte> Mark;
            [NativeDisableParallelForRestriction] public NativeArray<byte> Skinned;
            /// <summary>Per vertex its move over the frame (|Pos - Prev|; 0 when not skinned): the frame job's largest move.</summary>
            [NativeDisableParallelForRestriction] public NativeArray<float> Move;
            /// <summary>Per block of <see cref="Block"/> vertices the largest move of its skinned vertices (0 when none; K7).</summary>
            public NativeArray<float> BlockMove;
            public int N;

            public void Execute(int blk)
            {
                int i0 = blk * Block, i1 = math.min(N, i0 + Block);
                float most = 0f;
                for (int i = i0; i < i1; i++)
                {
                    int s = VertSlot[i];
                    if (Active[s] == 0) { Skinned[i] = 0; Move[i] = 0f; continue; }
                    if (NearOnly && Mark[i] == 0) { Skinned[i] = 0; Move[i] = 0f; continue; }
                    bool fresh = Skinned[i] == 0;
                    Skinned[i] = 1;
                    int at = SkinStart[s], n = SkinStart[s + 1] - at;
                    int4 bi = Bone[i];
                    float4 w = Weight[i];
                    float4x4 m = float4x4.zero;
                    for (int k = 0; k < 4; k++)
                    {
                        float wk = w[k];
                        int b = bi[k];
                        if (wk > 0f && b >= 0 && b < n) m += wk * Skin[at + b];
                    }
                    float3 p = math.transform(m, Src[i]);
                    Prev[i] = First || ActivePrev[s] == 0 || fresh ? p : Pos[i];
                    Pos[i] = p;
                    Move[i] = math.distance(p, Prev[i]);
                    most = math.max(most, Move[i]);
                }
                BlockMove[blk] = most;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ClearMarkJob : IJobParallelFor
        {
            public NativeArray<byte> Mark;
            public void Execute(int i) => Mark[i] = 0;
        }

        /// <summary>A triangle of an active slot near the chains' cells at the last frame's positions marks its three vertices (the same value
        /// from every triangle: the order of the writes does not matter).</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct MarkJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Pos;
            [ReadOnly] public NativeArray<int3> Tris;
            [ReadOnly] public NativeArray<int> TriSlot;
            [ReadOnly] public NativeArray<byte> Active;
            [ReadOnly] public NativeParallelHashSet<int3> Occ;
            [ReadOnly] public NativeArray<int3> OccBounds;
            [ReadOnly] public NativeArray<float> Info;
            public float OccCell, OccReach;
            [NativeDisableParallelForRestriction] public NativeArray<byte> Mark;
            /// <summary>The sphere form: a range over 8 cells counts as near, and the large spheres are tested one by one.</summary>
            public bool Conservative;
            [ReadOnly] public NativeArray<float4> Big;

            public void Execute(int t)
            {
                if (Active[TriSlot[t]] == 0) return;
                int3 f = Tris[t];
                float3 a = Pos[f.x], b = Pos[f.y], c = Pos[f.z];
                float grow = OccReach + 2f * Info[2] + 0.05f;
                float3 lo = math.min(a, math.min(b, c)) - grow, hi = math.max(a, math.max(b, c)) + grow;
                float inv = 1f / OccCell;
                int3 c0 = (int3)math.floor(lo * inv), c1 = (int3)math.floor(hi * inv);
                if (Conservative && (math.any(c1 - c0 > 7) || NearBig(Big, lo, hi))) { Mark[f.x] = 1; Mark[f.y] = 1; Mark[f.z] = 1; return; }
                c1 = math.min(c1, c0 + 7);
                // only the cells inside the occupied cells' bounds can hold a point (the same answer, fewer lookups)
                c0 = math.max(c0, OccBounds[0]); c1 = math.min(c1, OccBounds[1]);
                for (int z = c0.z; z <= c1.z; z++)
                    for (int y = c0.y; y <= c1.y; y++)
                        for (int x = c0.x; x <= c1.x; x++)
                            if (Occ.Contains(new int3(x, y, z))) { Mark[f.x] = 1; Mark[f.y] = 1; Mark[f.z] = 1; return; }
            }
        }

        /// <summary>The occupied cells of the chains' points.</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct OccJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Points;
            public float Cell;
            public bool Unbounded;
            public NativeParallelHashSet<int3> Set;
            public NativeList<float4> Big;
            /// <summary>[0] the smallest, [1] the largest occupied cell per axis (empty: [0] > [1]).</summary>
            public NativeArray<int3> Bounds;
            public void Execute()
            {
                Set.Clear();
                Big.Clear();
                float inv = 1f / Cell;
                int3 lo = new int3(int.MaxValue), hi = new int3(int.MinValue);
                for (int i = 0; i < Points.Length; i++)
                {
                    int3 c = (int3)math.floor(Points[i] * inv);
                    Set.Add(c);
                    lo = math.min(lo, c); hi = math.max(hi, c);
                }
                if (Unbounded) { lo = new int3(int.MinValue); hi = new int3(int.MaxValue); }
                Bounds[0] = lo; Bounds[1] = hi;
            }
        }

        /// <summary>The cells the spheres' boxes touch; a sphere over 16 cells across goes to the large list (tested one by one).</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SphereOccJob : IJob
        {
            [ReadOnly] public NativeArray<float4> Spheres;
            public float Cell;
            public bool Unbounded;
            public NativeParallelHashSet<int3> Set;
            public NativeArray<int3> Bounds;
            public NativeList<float4> Big;
            public void Execute()
            {
                Set.Clear();
                Big.Clear();
                float inv = 1f / Cell;
                int3 lo = new int3(int.MaxValue), hi = new int3(int.MinValue);
                for (int i = 0; i < Spheres.Length; i++)
                {
                    float4 q = Spheres[i];
                    int3 c0 = (int3)math.floor((q.xyz - q.w) * inv), c1 = (int3)math.floor((q.xyz + q.w) * inv);
                    if (math.any(c1 - c0 > 15)) { Big.Add(q); continue; }
                    for (int z = c0.z; z <= c1.z; z++)
                        for (int y = c0.y; y <= c1.y; y++)
                            for (int x = c0.x; x <= c1.x; x++) Set.Add(new int3(x, y, z));
                    lo = math.min(lo, c0); hi = math.max(hi, c1);
                }
                if (Unbounded) { lo = new int3(int.MinValue); hi = new int3(int.MaxValue); }
                Bounds[0] = lo; Bounds[1] = hi;
            }
        }

        /// <summary>A box [lo, hi] within a large sphere's reach.</summary>
        static bool NearBig(NativeArray<float4> big, float3 lo, float3 hi)
        {
            for (int k = 0; k < big.Length; k++)
            {
                float4 q = big[k];
                float3 d = math.max(lo - q.xyz, math.max(float3.zero, q.xyz - hi));
                if (math.lengthsq(d) <= q.w * q.w) return true;
            }
            return false;
        }

        /// <summary>Per triangle: kept (an active slot, not degenerate, its box grown by the reach meeting the chains' bounds, and with the points
        /// form an occupied cell within its box grown by their reach), its outward normal and bounding sphere.</summary>
        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct TriJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Pos;
            [ReadOnly] public NativeArray<int3> Tris;
            [ReadOnly] public NativeArray<int> TriSlot;
            [ReadOnly] public NativeArray<sbyte> TriSign;
            [ReadOnly] public NativeArray<byte> Active;
            [NativeDisableParallelForRestriction] public NativeArray<float3> Out;
            [NativeDisableParallelForRestriction] public NativeArray<float4> Sphere;
            [NativeDisableParallelForRestriction] public NativeArray<byte> Keep;
            /// <summary>A kept triangle's edge lengths summed (the frame job's mean edge, summed in triangle order).</summary>
            [NativeDisableParallelForRestriction] public NativeArray<float> Edge;
            /// <summary>Per block of <see cref="Block"/> triangles the kept count (K7).</summary>
            public NativeArray<int> BlockKept;
            public int N;
            public float3 Lo, Hi;
            public bool UseOcc;
            [ReadOnly] public NativeParallelHashSet<int3> Occ;
            [ReadOnly] public NativeArray<int3> OccBounds;
            public float OccCell, OccReach;
            [ReadOnly] public NativeArray<byte> Skinned;
            public bool Conservative;
            [ReadOnly] public NativeArray<float4> Big;

            public void Execute(int blk)
            {
                int t0 = blk * Block, t1 = math.min(N, t0 + Block);
                int kept = 0;
                for (int t = t0; t < t1; t++) if (Test(t)) kept++;
                BlockKept[blk] = kept;
            }

            bool Test(int t)
            {
                Keep[t] = 0;
                if (Active[TriSlot[t]] == 0) return false;
                int3 f = Tris[t];
                if (Skinned[f.x] == 0 || Skinned[f.y] == 0 || Skinned[f.z] == 0) return false;
                float3 a = Pos[f.x], b = Pos[f.y], c = Pos[f.z];
                float3 lo = math.min(a, math.min(b, c)), hi = math.max(a, math.max(b, c));
                if (math.any(hi < Lo) || math.any(lo > Hi)) return false;
                if (UseOcc)
                {
                    float inv = 1f / OccCell;
                    int3 c0 = (int3)math.floor((lo - OccReach) * inv), c1 = (int3)math.floor((hi + OccReach) * inv);
                    bool near = Conservative && (math.any(c1 - c0 > 7) || NearBig(Big, lo - OccReach, hi + OccReach));
                    c1 = math.min(c1, c0 + 7);
                    c0 = math.max(c0, OccBounds[0]); c1 = math.min(c1, OccBounds[1]);   // the same answer, fewer lookups
                    for (int z = c0.z; z <= c1.z && !near; z++)
                        for (int y = c0.y; y <= c1.y && !near; y++)
                            for (int x = c0.x; x <= c1.x && !near; x++)
                                if (Occ.Contains(new int3(x, y, z))) near = true;
                    if (!near) return false;
                }
                float3 n = math.cross(b - a, c - a);
                float l = math.length(n);
                if (!(l > 1e-20f)) return false;
                n /= l;
                if (TriSign[t] < 0) n = -n;
                float3 cen = (a + b + c) / 3f;
                float r = math.max(math.distance(cen, a), math.max(math.distance(cen, b), math.distance(cen, c)));
                Out[t] = n; Sphere[t] = new float4(cen, r); Keep[t] = 1;
                Edge[t] = math.distance(a, b) + math.distance(b, c) + math.distance(c, a);   // the frame job's former expression
                return true;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct FrameJob : IJob
        {
            [ReadOnly] public NativeArray<float3> Pos, Prev;
            [ReadOnly] public NativeArray<int3> Tris;
            [ReadOnly] public NativeArray<int> TriSlot, VertSlot;
            [ReadOnly] public NativeArray<byte> Active, Keep;
            [ReadOnly] public NativeArray<float3> TriOut;
            [ReadOnly] public NativeArray<float4> TriSphere;
            [ReadOnly] public NativeArray<byte> Skinned;
            [ReadOnly] public NativeArray<float> Edge, Move;
            public NativeList<int3> ATri;
            public NativeList<float3> AOut;
            public NativeList<int> ASlot;
            public NativeList<float4> ASphere;
            public NativeList<int3> ACellMin;
            public NativeArray<UnsafeList<int>> Hash;
            public NativeArray<UnsafeList<int3>> HashCell;
            public NativeArray<float> Info;
            public float Reach;
            public NativeArray<byte> ActivePrev;
            [ReadOnly] public NativeArray<float> BlockMove;
            [ReadOnly] public NativeArray<int> BlockKept;
            /// <summary>The former full scans (GarmentSurface.SerialCompaction, KG's control).</summary>
            public bool Serial;

            public void Execute()
            {
                ATri.Clear(); AOut.Clear(); ASlot.Clear(); ASphere.Clear(); ACellMin.Clear();
                double sum = 0; int ne = 0;
                // K7: only the blocks with kept triangles, in triangle order (the same lists and the same edge sum, bit for bit)
                for (int blk = 0; blk < BlockKept.Length; blk++)
                {
                    if (!Serial && BlockKept[blk] == 0) continue;
                    int t0 = blk * Block, t1 = math.min(Tris.Length, t0 + Block);
                    for (int t = t0; t < t1; t++)
                    {
                        if (Keep[t] == 0) continue;
                        int3 f = Tris[t];
                        ATri.Add(f); AOut.Add(TriOut[t]); ASlot.Add(TriSlot[t]); ASphere.Add(TriSphere[t]);
                        sum += Edge[t]; ne += 3;
                    }
                }
                float moved = 0f;
                if (Serial) { for (int i = 0; i < Pos.Length; i++) if (Skinned[i] != 0 && Active[VertSlot[i]] != 0) moved = math.max(moved, Move[i]); }
                else for (int blk = 0; blk < BlockMove.Length; blk++) moved = math.max(moved, BlockMove[blk]);   // K7: the skinning's block maxima
                float cell = ne > 0 ? (float)(2.0 * sum / ne) : 1f;
                if (!(cell > 1e-3f)) cell = 1e-3f;
                Info[0] = cell;
                float inv = 1f / cell;
                for (int t = 0; t < ATri.Length; t++)
                {
                    int3 f = ATri[t];
                    float3 lo = math.min(Pos[f.x], math.min(Pos[f.y], Pos[f.z]));
                    ACellMin.Add((int3)math.floor(lo * inv));   // the same expression as the hash's first cell
                }
                var start = Hash[0]; var entry = Hash[1]; var entryCell = HashCell[0];
                ClothCollision.BuildTriangleHash(Pos, ATri.AsArray(), cell, 0f, ref start, ref entry, ref entryCell, out int mask);
                Hash[0] = start; Hash[1] = entry; HashCell[0] = entryCell;
                Info[1] = mask;
                Info[2] = moved;
                Info[3] = Reach;
                for (int s = 0; s < Active.Length; s++) ActivePrev[s] = Active[s];
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct OrientJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Pos;
            [ReadOnly] public NativeArray<int3> Tris;
            public NativeArray<sbyte> Sign;
            [ReadOnly] public NativeArray<SkinnedFieldDesc> Fields;

            public void Execute(int t)
            {
                int3 f = Tris[t];
                float3 a = Pos[f.x], b = Pos[f.y], c = Pos[f.z];
                float3 n = math.cross(b - a, c - a);
                sbyte sign = 0;
                if (math.lengthsq(n) > 1e-30f && Fields.Length > 0)
                {
                    float3 cen = (a + b + c) / 3f;
                    float bestD = float.MaxValue;
                    float3 outward = float3.zero;
                    for (int k = 0; k < Fields.Length; k++)
                    {
                        int node = -1;
                        if (!SkinnedQuery.Query(Fields[k], cen, ref node, out float d, out float3 o, out _, out _)) continue;
                        if (math.abs(d) < bestD) { bestD = math.abs(d); outward = o; }
                    }
                    if (bestD == float.MaxValue)
                    {
                        // beyond every field's band: away from the nearest bone's skinned centroid (the first field with bones)
                        for (int k = 0; k < Fields.Length; k++)
                        {
                            int j = SkinnedQuery.NearestBone(Fields[k], cen);
                            if (j < 0) continue;
                            outward = cen - math.transform(Fields[k].Skin[j], Fields[k].BoneCentroids[j].xyz);
                            break;
                        }
                    }
                    if (math.lengthsq(outward) > 0f) sign = (sbyte)(math.dot(n, outward) >= 0f ? 1 : -1);
                }
                Sign[t] = sign;
            }
        }
    }
}
