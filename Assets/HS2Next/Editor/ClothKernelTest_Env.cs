// ClothKernelTest: the character environment (the scene runtime the edit-mode tests use, the clothed targets in plain
// poses) and the bridges from renderers to the kernel's arrays (mesh data, skin matrices, the body field's parts).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HS2Next.Chara;
using HS2Next.ClothKernel;
using HS2Next.Content;
using HS2Next.Save;
using HS2Next.Scenes;
using HS2Next.Scenes.Runtime;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

public static partial class ClothKernelTest
{
    sealed class Env
    {
        static Env inst;
        public RuntimeServices Services;
        public SceneSession S;
        public SceneRuntime Rt;
        public string Female, Male;
        public string Br, He;
        public readonly StringBuilder Log = new StringBuilder();

        public static Env Get()
        {
            if (inst != null) return inst;
            var e = new Env();
            var t = TestTargets.Load(Arg("-targets"));
            e.Female = TestTargets.Abs(t.visual.female);
            e.Male = TestTargets.Abs(t.visual.male);
            e.Services = SceneRuntimeTest.NewServices(e.Log);
            e.S = SceneRuntimeTest.NewSession(e.Services);
            e.Rt = new SceneRuntime(e.S, e.Services, null, false);
            inst = e;
            return e;
        }

        public static void Close()
        {
            if (inst == null) return;
            var e = inst;
            inst = null;
            try { e.Rt?.Dispose(); }
            finally { e.Services?.Catalog?.UnloadAll(); }
        }

        public string AddChara(string card)
        {
            var r = Rt.Ops.AddCharaFromCard(card);
            if (r == null || !r.Ok) throw new Exception("add " + System.IO.Path.GetFileName(card) + ": " + r?.Code + " " + r?.Message);
            Rt.ApplyNow();
            return r.NewId;
        }

        /// <summary>A plain animation at time 0, speed 0, applied with three ticks.</summary>
        public void Pose(string id, int g, int c, int n)
        {
            var r = S.SetAnimation(id, new AnimeRef(ContentIds.Vanilla, g, c, n));
            if (!r.Ok) throw new Exception($"anime {g}/{c}/{n}: {r.Code} {r.Message}");
            var r2 = S.Set(id, "chara.anime.speed", 0f);
            if (!r2.Ok) throw new Exception("anime speed 0: " + r2.Message);
            Rt.ApplyNow();
            for (int i = 0; i < 3; i++) Rt.Tick(1f / 60f);
        }

        public CharaContext Ctx(string id) => Rt.FindChara(id).Context;

        /// <summary>BR-Chan, built and posed Idle_00 (once).</summary>
        public string BrChan()
        {
            if (Br != null) return Br;
            Br = AddChara(Female);
            Pose(Br, 19, 0, 0);
            return Br;
        }

        public string Hero()
        {
            if (He != null) return He;
            He = AddChara(Male);
            Pose(He, 19, 0, 0);
            return He;
        }
    }

    // ------------------------------------------------------------ renderers to arrays

    /// <summary>A garment renderer's arrays: the kernel's mesh data (vertices, indices, weights, skin matrices now) and the
    /// source normals and tangents.</summary>
    sealed class Garment : IDisposable
    {
        public SkinnedMeshRenderer R;
        public ClothMeshData Mesh;
        public NativeArray<float3> Normals;
        public NativeArray<float4> Tangents;
        public string Name => R ? R.name : "?";

        public void Dispose()
        {
            if (Mesh.Vertices.IsCreated) Mesh.Vertices.Dispose();
            if (Mesh.Indices.IsCreated) Mesh.Indices.Dispose();
            if (Mesh.BoneIndex.IsCreated) Mesh.BoneIndex.Dispose();
            if (Mesh.BoneWeight.IsCreated) Mesh.BoneWeight.Dispose();
            if (Mesh.SkinMatrices.IsCreated) Mesh.SkinMatrices.Dispose();
            if (Normals.IsCreated) Normals.Dispose();
            if (Tangents.IsCreated) Tangents.Dispose();
        }

        /// <summary>Reads the bones' matrices again (after a pose change).</summary>
        public void Reskin() => SkinMatrices(R, Mesh.SkinMatrices);
    }

    static void SkinMatrices(SkinnedMeshRenderer r, NativeArray<float4x4> into)
    {
        var b = r.bones;
        var bp = r.sharedMesh.bindposes;
        for (int i = 0; i < into.Length; i++) into[i] = i < b.Length && b[i] ? (float4x4)(b[i].localToWorldMatrix * bp[i]) : float4x4.zero;
    }

    static Garment GarmentOf(SkinnedMeshRenderer r)
    {
        var m = r.sharedMesh;
        if (!m || !m.isReadable) throw new Exception(r.name + ": no readable mesh");
        var g = new Garment { R = r };
        var v = m.vertices;
        var bw = m.boneWeights;
        g.Mesh.Vertices = new NativeArray<float3>(v.Select(x => (float3)x).ToArray(), Allocator.Persistent);
        g.Mesh.Indices = new NativeArray<int>(m.triangles, Allocator.Persistent);
        g.Mesh.BoneIndex = new NativeArray<int4>(bw.Select(w => new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3)).ToArray(), Allocator.Persistent);
        g.Mesh.BoneWeight = new NativeArray<float4>(bw.Select(w => new float4(w.weight0, w.weight1, w.weight2, w.weight3)).ToArray(), Allocator.Persistent);
        g.Mesh.SkinMatrices = new NativeArray<float4x4>(m.bindposes.Length, Allocator.Persistent);
        SkinMatrices(r, g.Mesh.SkinMatrices);
        var n = m.normals; var t = m.tangents;
        g.Normals = new NativeArray<float3>(n.Length == v.Length ? n.Select(x => (float3)x).ToArray() : new float3[v.Length], Allocator.Persistent);
        g.Tangents = new NativeArray<float4>(t.Length == v.Length ? t.Select(x => (float4)x).ToArray() : new float4[v.Length], Allocator.Persistent);
        return g;
    }

    /// <summary>The world positions of a mesh's vertices skinned on the CPU in double from Unity's bone matrices (as the
    /// renderer skins them: the blended matrix of the four weights).</summary>
    static double3[] CpuSkin(SkinnedMeshRenderer r, IList<float3> bind)
    {
        var m = r.sharedMesh;
        var bw = m.boneWeights; var bp = m.bindposes; var b = r.bones;
        var mats = new double4x4[b.Length];
        for (int i = 0; i < b.Length; i++) mats[i] = b[i] ? new double4x4((float4x4)(b[i].localToWorldMatrix * bp[i])) : double4x4.zero;
        var o = new double3[bind.Count];
        for (int k = 0; k < bind.Count; k++)
        {
            var w = bw[k];
            double4x4 mm = double4x4.zero;
            void Add(int i, float x) { if (x > 0 && i >= 0 && i < mats.Length) mm += x * mats[i]; }
            Add(w.boneIndex0, w.weight0); Add(w.boneIndex1, w.weight1); Add(w.boneIndex2, w.weight2); Add(w.boneIndex3, w.weight3);
            o[k] = math.transform(mm, (double3)bind[k]);
        }
        return o;
    }

    /// <summary>The worn garment renderer of a clothes kind: by name when given, else the largest active one.</summary>
    static SkinnedMeshRenderer WornRenderer(CharaContext ctx, int kind, string name, out string why)
    {
        var go = ctx.Clothes[kind];
        if (!go) { why = "no object for kind " + kind; return null; }
        var all = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        why = string.Join("; ", all.Select(r => $"{r.name} active {r.gameObject.activeInHierarchy} v {(r.sharedMesh ? r.sharedMesh.vertexCount : 0)}"));
        if (!string.IsNullOrEmpty(name)) { var byName = all.FirstOrDefault(r => r.name == name); if (byName) return byName; }
        return all.Where(r => r.gameObject.activeInHierarchy && r.enabled && r.sharedMesh).OrderByDescending(r => r.sharedMesh.vertexCount).FirstOrDefault();
    }

    /// <summary>The body field's parts of a character: the body and head renderers with their current blend-shape weights;
    /// the arrays go into <paramref name="owned"/> for the caller to dispose.</summary>
    static List<BodyFieldPart> BodyParts(CharaContext ctx, List<IDisposable> owned, out string info)
    {
        var body = ctx.BodyRenderer;
        var head = ctx.Head ? ctx.Head.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(x => x.name == "o_head") : null;
        if (!body || !head) throw new Exception($"body renderer {(body ? body.name : "missing")}, o_head {(head ? "found" : "missing")}");
        var parts = new List<BodyFieldPart>();
        var sb = new StringBuilder();
        foreach (var r in new[] { body, head })
        {
            var m = r.sharedMesh;
            if (!m.isReadable) throw new Exception(r.name + ": not readable");
            var v = m.vertices; var bw = m.boneWeights;
            var p = new BodyFieldPart
            {
                Vertices = new NativeArray<float3>(v.Select(x => (float3)x).ToArray(), Allocator.Persistent),
                Indices = new NativeArray<int>(m.triangles, Allocator.Persistent),
                BoneIndex = new NativeArray<int4>(bw.Select(w => new int4(w.boneIndex0, w.boneIndex1, w.boneIndex2, w.boneIndex3)).ToArray(), Allocator.Persistent),
                BoneWeight = new NativeArray<float4>(bw.Select(w => new float4(w.weight0, w.weight1, w.weight2, w.weight3)).ToArray(), Allocator.Persistent),
                SkinMatrices = new NativeArray<float4x4>(m.bindposes.Length, Allocator.Persistent),
            };
            SkinMatrices(r, p.SkinMatrices);
            // the current blend shapes: frames bracketing the weight, linear between them
            var deltas = new List<float3>();
            var weights = new List<float>();
            var dv = new Vector3[v.Length];
            int active = 0;
            for (int s = 0; s < m.blendShapeCount; s++)
            {
                float w = r.GetBlendShapeWeight(s);
                if (w == 0f) continue;
                active++;
                int frames = m.GetBlendShapeFrameCount(s);
                int k1 = 0;
                while (k1 < frames - 1 && m.GetBlendShapeFrameWeight(s, k1) < w) k1++;
                float w1 = m.GetBlendShapeFrameWeight(s, k1);
                if (k1 == 0 || w >= w1)
                {
                    m.GetBlendShapeFrameVertices(s, k1, dv, null, null);
                    deltas.AddRange(dv.Select(x => (float3)x)); weights.Add(w1 != 0f ? w / w1 : 0f);
                }
                else
                {
                    float w0 = m.GetBlendShapeFrameWeight(s, k1 - 1);
                    float t = (w - w0) / (w1 - w0);
                    m.GetBlendShapeFrameVertices(s, k1 - 1, dv, null, null);
                    deltas.AddRange(dv.Select(x => (float3)x)); weights.Add(1f - t);
                    m.GetBlendShapeFrameVertices(s, k1, dv, null, null);
                    deltas.AddRange(dv.Select(x => (float3)x)); weights.Add(t);
                }
            }
            p.BlendDeltas = new NativeArray<float3>(deltas.ToArray(), Allocator.Persistent);
            p.BlendWeights = new NativeArray<float>(weights.ToArray(), Allocator.Persistent);
            owned.Add(p.Vertices); owned.Add(p.Indices); owned.Add(p.BoneIndex); owned.Add(p.BoneWeight); owned.Add(p.SkinMatrices); owned.Add(p.BlendDeltas); owned.Add(p.BlendWeights);
            parts.Add(p);
            sb.Append($"{r.name}: {v.Length} vertices, {m.triangles.Length / 3} triangles, blend shapes with weight {active}; ");
        }
        info = sb.ToString();
        return parts;
    }

    static BodyField BakeBody(CharaContext ctx, float voxel, bool keepMesh, out string info)
    {
        var owned = new List<IDisposable>();
        try
        {
            var parts = BodyParts(ctx, owned, out info);
            return BodyField.Bake(parts, voxel, keepMesh: keepMesh);
        }
        finally { foreach (var d in owned) d.Dispose(); }
    }
}
