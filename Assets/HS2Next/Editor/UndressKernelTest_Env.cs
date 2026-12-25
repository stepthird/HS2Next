// UndressKernelTest: the character environment (the scene runtime the edit-mode tests use, BR-Chan and HERO107 in Idle_00 as
// 7.1's kernel row builds BR-Chan for EK1) and the bridges from renderers to the kernel's arrays (mesh data, skin matrices, the
// body field's parts, the vertex port's output), as DrapeKernelTest has them.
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

public static partial class UndressKernelTest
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

        /// <summary>HERO107, built and posed Idle_00 (once).</summary>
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

    static BodyField BakeBody(CharaContext ctx, float voxel, out string info)
    {
        var owned = new List<IDisposable>();
        try
        {
            var parts = BodyParts(ctx, owned, out info);
            return BodyField.Bake(parts, voxel, keepMesh: false);
        }
        finally { foreach (var d in owned) d.Dispose(); }
    }

    // ------------------------------------------------------------ the vertex port's output (as 7.1's EK1 hashes it)

    /// <summary>The vertex port's output for a sim (positions, normals, tangents); the caller disposes it.</summary>
    sealed class Drape : IDisposable
    {
        public NativeArray<float3> Position, Normal;
        public NativeArray<float4> Tangent;
        public NativeArray<byte> Singular;
        public void Dispose() { Position.Dispose(); Normal.Dispose(); Tangent.Dispose(); Singular.Dispose(); }
    }

    static Drape Write(ClothSim sim, Garment gd)
    {
        int nv = gd.Mesh.Vertices.Length;
        var d = new Drape
        {
            Position = new NativeArray<float3>(nv, Allocator.Persistent), Normal = new NativeArray<float3>(nv, Allocator.Persistent),
            Tangent = new NativeArray<float4>(nv, Allocator.Persistent), Singular = new NativeArray<byte>(nv, Allocator.Persistent),
        };
        var now = new NativeArray<float3>(sim.Graph.ParticleCount, Allocator.TempJob);
        try
        {
            ClothPorts.ParticleNormals(sim.State.X, sim.Graph.Triangles, now);
            ClothPorts.WriteVertices(
                new ClothVertexInput
                {
                    RenderToParticle = sim.Graph.RenderToParticle, BoneIndex = gd.Mesh.BoneIndex, BoneWeight = gd.Mesh.BoneWeight, SkinMatrices = gd.Mesh.SkinMatrices,
                    X = sim.State.X, RefNormal = sim.Graph.RefNormal, NowNormal = now, SourcePosition = gd.Mesh.Vertices, BaseNormal = gd.Normals, BaseTangent = gd.Tangents,
                },
                new ClothVertexOutput { Position = d.Position, Normal = d.Normal, Tangent = d.Tangent, Singular = d.Singular });
        }
        finally { now.Dispose(); }
        return d;
    }

    /// <summary>A garment's sim at the pose now: max distance 0.5, the field as the collider, anchors out, at a' (EK1's start).</summary>
    static ClothSim NewSim(Garment gd, ClothCollision col, ClothParams prm)
    {
        var sim = new ClothSim(ClothGraph.Build(gd.Mesh, ClothBuildOptions.Defaults));
        sim.State.SetMaxDistance(0.5f);
        sim.SetAnchors(gd.Mesh.SkinMatrices, col, prm);
        sim.State.ResetToAnchors();
        return sim;
    }

    static int Moved(Drape d, Garment gd, float limit)
    {
        int c = 0;
        for (int i = 0; i < gd.Mesh.Vertices.Length; i++) if (math.distance(d.Position[i], gd.Mesh.Vertices[i]) > limit) c++;
        return c;
    }

    static string Load()
    {
        try
        {
            using var p = new System.Diagnostics.PerformanceCounter("Processor", "% Processor Time", "_Total");
            p.NextValue(); System.Threading.Thread.Sleep(200);
            float cpu = p.NextValue();
            return $"cpu {cpu:F0} %";
        }
        catch (Exception e) { return "load unknown (" + e.GetType().Name + ")"; }
    }
}
