// (7.4) The garments a character's chains meet: its worn clothes renderers as the kernel's garment surface (one slot each),
// skinned every frame on the CPU in a job with the frame's bone matrices.
//   which      the skinned renderers of the character's clothes parts that are active in the hierarchy (taken-off garments and HS2's hidden halves
//              are not), readable; their current mesh (a drape's copy, a torn garment's cut copy); a renderer whose mesh cannot be read is skipped
//              (hair.surfaceSkipped). Accessory meshes are never garments here
//   per part   an instance meets a garment whose part's layer (ClothValues.DefaultLayer: inner 0, outer 1, hair and accessories 2) is lower than
//              its own part's and that no vertex weights to a bone of the instance's chains (the chain's own garment; EN7's other renderers)
//   sides      the slots' triangles are oriented by the skinned body's fields (GarmentSurface.Orient) after a slot or a field changed
//   weak point 7.3a's small holes and shot holes are drawn, not cut: a garment that has them is named (hair.shaderHoles) and holds a chain
// The seam for 7.5: a live garment's particles and triangles will take a slot's place (not built in 7.4).
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using HS2Next.Save;
using HS2Next.Scenes.Cloth;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace HS2Next.Scenes.Runtime
{
    public sealed class ChainSurfaces : IDisposable
    {
        sealed class Slot
        {
            public int Index = -1;
            public SkinnedMeshRenderer Smr;
            public Mesh Mesh;
            public object Drape;
            public string Part;
            public int Layer;
            public Transform[] Bones;
            public Matrix4x4[] Bind;
            /// <summary>The bones some vertex weights (the "weighted to" of spec 8.2).</summary>
            public HashSet<Transform> Weighted;
            public NativeArray<float4x4> Skin;
            public bool Seen;
            /// <summary>The skin matrices' gather (K13 R1).</summary>
            public ChainBoneMatrices Gather;
        }

        readonly ClothChara owner;
        public readonly GarmentSurface Surface = new GarmentSurface();
        readonly Dictionary<SkinnedMeshRenderer, Slot> slots = new Dictionary<SkinnedMeshRenderer, Slot>();
        readonly List<SkinnedMeshRenderer> drop = new List<SkinnedMeshRenderer>();
        /// <summary>Renderers skipped this sync (their mesh cannot be read) and those with drawn holes (7.3a), by name.</summary>
        public readonly List<string> Skipped = new List<string>(), ShaderHoles = new List<string>();
        /// <summary>A slot was added or changed since the last orientation.</summary>
        public bool NeedOrient { get; private set; }
        /// <summary>Garments in use (tests, hair.status).</summary>
        public int Count => slots.Count;

        public ChainSurfaces(ClothChara owner) { this.owner = owner; }

        /// <summary>The worn garments now: new renderers and changed meshes take a slot, gone ones free theirs.</summary>
        public void Sync(List<ClothWornPart> worn)
        {
            foreach (var s in slots.Values) s.Seen = false;
            Skipped.Clear();
            ShaderHoles.Clear();
            foreach (var p in worn)
            {
                if (ClothPartKeys.KindOf(p.Part) != ClothPartKeys.Kind.Clothes) continue;
                foreach (var w in p.Renderers)
                {
                    var smr = w.Smr;
                    if (!smr || !smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                    var mesh = smr.sharedMesh;
                    if (!mesh) continue;
                    if (!mesh.isReadable) { Skipped.Add(smr.name); continue; }
                    object drape = owner.DrapeOf(smr);
                    if (ReferenceEquals(drape, ClothChara.LiveDrape)) continue;   // a live garment: 7.5's seam
                    if (owner.Look?.RowOf(smr) is ClothLook.Row row && row.Holes.Count > 0) ShaderHoles.Add(smr.name);
                    if (slots.TryGetValue(smr, out var s) && s.Mesh == mesh && ReferenceEquals(s.Drape, drape) && s.Index >= 0)
                    {
                        s.Seen = true;
                        continue;
                    }
                    if (s != null) Free(s);
                    s = Make(smr, mesh, p.Part);
                    s.Drape = drape;
                    s.Seen = true;
                    slots[smr] = s;
                    NeedOrient = true;
                }
            }
            drop.Clear();
            foreach (var kv in slots) if (!kv.Value.Seen) drop.Add(kv.Key);
            foreach (var k in drop) { Free(slots[k]); slots.Remove(k); }
        }

        Slot Make(SkinnedMeshRenderer smr, Mesh mesh, string part)
        {
            var s = new Slot { Smr = smr, Mesh = mesh, Part = part, Layer = ClothValues.DefaultLayer(part), Bones = smr.bones, Bind = mesh.bindposes, Weighted = new HashSet<Transform>() };
            var v = mesh.vertices;
            var bw = mesh.boneWeights;
            var tri = mesh.triangles;
            var used = new bool[s.Bones.Length];
            var verts = new NativeArray<float3>(v.Length, Allocator.Temp);
            var bi = new NativeArray<int4>(v.Length, Allocator.Temp);
            var bwt = new NativeArray<float4>(v.Length, Allocator.Temp);
            var idx = new NativeArray<int>(tri, Allocator.Temp);
            try
            {
                for (int i = 0; i < v.Length; i++)
                {
                    verts[i] = v[i];
                    if (bw.Length != v.Length) continue;
                    var w = bw[i];
                    bi[i] = new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3);
                    bwt[i] = new float4(w.weight0, w.weight1, w.weight2, w.weight3);
                    if (w.weight0 > 0f && w.boneIndex0 < used.Length) used[w.boneIndex0] = true;
                    if (w.weight1 > 0f && w.boneIndex1 < used.Length) used[w.boneIndex1] = true;
                    if (w.weight2 > 0f && w.boneIndex2 < used.Length) used[w.boneIndex2] = true;
                    if (w.weight3 > 0f && w.boneIndex3 < used.Length) used[w.boneIndex3] = true;
                }
                s.Index = Surface.Add(verts, idx, bi, bwt, s.Bind.Length);
            }
            finally { verts.Dispose(); bi.Dispose(); bwt.Dispose(); idx.Dispose(); }
            for (int k = 0; k < used.Length; k++) if (used[k] && s.Bones[k]) s.Weighted.Add(s.Bones[k]);
            s.Skin = new NativeArray<float4x4>(s.Bind.Length, Allocator.Persistent);
            s.Gather = new ChainBoneMatrices(s.Bones, s.Bind);
            return s;
        }

        void Free(Slot s)
        {
            if (s.Index >= 0) Surface.Remove(s.Index);
            s.Index = -1;
            if (s.Skin.IsCreated) s.Skin.Dispose();
            s.Gather?.Dispose();
            s.Gather = null;
        }

        /// <summary>The garments in use: part, renderer, slot (tests, hair.status's garments).</summary>
        public List<(string part, SkinnedMeshRenderer smr, int slot)> Slots()
        {
            var l = new List<(string, SkinnedMeshRenderer, int)>();
            foreach (var s in slots.Values) if (s.Index >= 0) l.Add((s.Part, s.Smr, s.Index));
            l.Sort((x, y) => x.Item3.CompareTo(y.Item3));
            return l;
        }

        /// <summary>The mesh a renderer's slot was made from (its sharedMesh then: a drape's copy, a cut copy); null without a slot.</summary>
        public Mesh MeshOf(SkinnedMeshRenderer smr) => smr && slots.TryGetValue(smr, out var s) && s.Index >= 0 ? s.Mesh : null;

        /// <summary>The slots an instance meets this frame (spec 8.2): a lower layer, not weighted to the instance's chain bones.</summary>
        public ulong MaskFor(ChainInstance ch, HashSet<Transform> chainBones)
        {
            int layer = ClothValues.DefaultLayer(ch.Part);
            ulong m = 0;
            foreach (var s in slots.Values)
            {
                if (s.Index < 0 || s.Layer >= layer) continue;
                bool own = false;
                foreach (var b in s.Weighted) if (chainBones.Contains(b)) { own = true; break; }
                if (!own) m |= 1UL << s.Index;
            }
            return m;
        }

        /// <summary>The chains' reach spheres of the frame (the kernel's sphere form reads them until the frame's handle completes).</summary>
        NativeArray<float4> spheres;

        /// <summary>The frame's skin matrices of every slot, and the garments' frame as a job, in the kernel's sphere form (K4): each simulated
        /// particle's reach sphere for the frame (ChainSolver.GarmentSpheres with the instance's settings <paramref name="set"/> and the frame's
        /// <paramref name="substeps"/>); the triangles a sphere meets are kept, skinned and hashed; the slots outside the chains' bounds
        /// <paramref name="lo"/>..<paramref name="hi"/> + 0.5 are not skinned. Complete the handle within the frame.
        /// <paramref name="jump"/> (a carry or a jump reset this frame): the kernel's jump input first (every vertex skinned, the previous positions this
        /// frame's), so the garments' friction sees no motion from the jump.</summary>
        readonly double[] stageMs = new double[4];

        public JobHandle Schedule(float reach, float3 lo, float3 hi, IReadOnlyList<ChainInstance> chains, ChainSettings[] set, int substeps, bool jump = false)
        {
            bool timed = ChainStageTimes.Parts;   // K14: the garments' own split
            long tp = timed ? ChainStageTimes.Now : 0;
            int n = 0;
            for (int c = 0; c < chains.Count; c++) n += ChainSolver.SimulatedCount(chains[c].State);
            if (!spheres.IsCreated || spheres.Length != n)
            {
                if (spheres.IsCreated) spheres.Dispose();
                spheres = new NativeArray<float4>(n, Allocator.Persistent);
            }
            int at = 0;
            for (int c = 0; c < chains.Count; c++) at += ChainSolver.GarmentSpheres(chains[c].State, set[c], substeps, spheres, at);
            if (timed) { ChainStageTimes.Add(ChainStageTimes.GarmentsSpheres, tp); tp = ChainStageTimes.Now; }
            var gather = default(JobHandle);
            foreach (var s in slots.Values)
            {
                if (s.Index < 0) continue;
                var b = s.Smr ? s.Smr.bounds : default;
                bool near = s.Smr && b.max.x + 0.5f >= lo.x && b.min.x - 0.5f <= hi.x && b.max.y + 0.5f >= lo.y && b.min.y - 0.5f <= hi.y && b.max.z + 0.5f >= lo.z && b.min.z - 0.5f <= hi.z;
                Surface.SetActive(s.Index, near);
                if (!near) continue;
                gather = JobHandle.CombineDependencies(gather, s.Gather.Schedule(s.Skin));   // K13 R1: the slots' skin matrices by Burst jobs
            }
            gather.Complete();
            foreach (var s in slots.Values)
                if (s.Index >= 0 && Surface.IsActive(s.Index)) Surface.SetSkin(s.Index, s.Skin);
            if (jump) Surface.Jump();
            if (timed)
            {
                ChainStageTimes.Add(ChainStageTimes.GarmentsSlots, tp);
                // the surface stage by stage (the same results; its wall read here, so the wait after it is ~0)
                Surface.UpdateTimed(reach, spheres, stageMs);
                ChainStageTimes.AddMs(ChainStageTimes.GarmentsOcc, stageMs[0]); ChainStageTimes.AddMs(ChainStageTimes.GarmentsSkin, stageMs[1]);
                ChainStageTimes.AddMs(ChainStageTimes.GarmentsTris, stageMs[2]); ChainStageTimes.AddMs(ChainStageTimes.GarmentsHash, stageMs[3]);
                return default;
            }
            return Surface.Schedule(reach, spheres);
        }

        /// <summary>After a frame: the slots' triangles oriented by the body's fields (when a slot or a field changed).</summary>
        public void Orient(IReadOnlyList<SkinnedField> fields)
        {
            Surface.Orient(fields);
            NeedOrient = false;
        }

        /// <summary>A field changed: the next frame orients again.</summary>
        public void FieldsChanged() => NeedOrient = slots.Count > 0;

        public void Dispose()
        {
            foreach (var s in slots.Values) Free(s);
            slots.Clear();
            Surface.Dispose();
            if (spheres.IsCreated) spheres.Dispose();
        }
    }
}
