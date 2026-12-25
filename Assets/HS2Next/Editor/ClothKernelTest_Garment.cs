// ClothKernelTest on the targets' garments: EM2, EM7, EM8 (undeformed), EM9, EG1, EK1, EK6 on BR-Chan's own top in
// Idle_00 against her body field at 0.05; EK3 on the p90 body suit (Cybor#0, dressed on BR-Chan as 7.0's Z5 did).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.Chara;
using HS2Next.ClothKernel;
using HS2Next.Scenes.Runtime;
using Unity.Collections;
using Unity.Jobs.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine;

public static partial class ClothKernelTest
{
    const string TopRenderer = "o_top_h2main_2_t_a";

    /// <summary>The vertex port's output for a sim (positions, normals, tangents); the caller disposes it.</summary>
    sealed class Drape : IDisposable
    {
        public NativeArray<float3> Position, Normal;
        public NativeArray<float4> Tangent;
        public NativeArray<byte> Singular;
        public int SingularCount;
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
            d.SingularCount = ClothPorts.WriteVertices(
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

    /// <summary>A garment's sim at the pose now: max distance 0.5, the field as the collider, anchors out, at a′.</summary>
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
            // Mono's memory counter reads 0 here: free RAM is recorded by the runner at the start of the run
            return $"cpu {cpu:F0} %";
        }
        catch (Exception e) { return "load unknown (" + e.GetType().Name + ")"; }
    }

    static void Headless_B_Garment()
    {
        if (!(Want("EM2") || Want("EM7") || Want("EM8") || Want("EM9") || Want("EG1") || Want("EK1") || Want("EK6") || Want("EK3"))) return;
        Env e = null;
        Garment top = null;
        BodyField field = null;
        ClothCollision col = null;
        ClothSim kept = null;
        var sw = Stopwatch.StartNew();
        try
        {
            e = Env.Get();
            string br = e.BrChan();
            var ctx = e.Ctx(br);
            Info($"BR-Chan built and posed Idle_00 ({sw.Elapsed.TotalSeconds:F1} s since the part began; {Load()})");
            var r = WornRenderer(ctx, 0, TopRenderer, out string why);
            if (!r) { current = "EM2"; Check("BR-Chan's top renderer", false, why); return; }
            top = GarmentOf(r);
            field = BakeBody(ctx, 0.05f, false, out string finfo);
            Info($"top {r.name}: {top.Mesh.Vertices.Length} render vertices, {top.Mesh.Indices.Length / 3} triangles; body field 0.05: {field.Dims.x}x{field.Dims.y}x{field.Dims.z}, {F(field.Ms, 1)} ms, {field.Bytes} B; {finfo}");
            col = new ClothCollision();
            col.AddField(field, float4x4.identity);
            var prm = ClothParams.Defaults;

            Group("EM2", "two builds of the graph give the same arrays bit for bit (BR-Chan's top)", () =>
            {
                using (var a = ClothGraph.Build(top.Mesh, ClothBuildOptions.Defaults))
                using (var b = ClothGraph.Build(top.Mesh, ClothBuildOptions.Defaults))
                {
                    var diffs = new List<string>();
                    void Cmp<T>(string name, NativeArray<T> x, NativeArray<T> y) where T : struct { if (x.Length != y.Length || Sha(x) != Sha(y)) diffs.Add(name); }
                    Cmp("RenderToParticle", a.RenderToParticle, b.RenderToParticle); Cmp("ParticleVertex", a.ParticleVertex, b.ParticleVertex);
                    Cmp("BindPosition", a.BindPosition, b.BindPosition); Cmp("Reference", a.Reference, b.Reference); Cmp("RefNormal", a.RefNormal, b.RefNormal);
                    Cmp("Triangles", a.Triangles, b.Triangles); Cmp("Edges", a.Edges, b.Edges); Cmp("EdgeRest", a.EdgeRest, b.EdgeRest);
                    Cmp("Bends", a.Bends, b.Bends); Cmp("BendRest", a.BendRest, b.BendRest); Cmp("Attach", a.Attach, b.Attach); Cmp("AttachRest", a.AttachRest, b.AttachRest);
                    Cmp("Island", a.Island, b.Island); Cmp("BuildFlags", a.BuildFlags, b.BuildFlags); Cmp("RingStart", a.RingStart, b.RingStart); Cmp("Ring", a.Ring, b.Ring);
                    Cmp("EdgeBatches.Order", a.EdgeBatches.Order, b.EdgeBatches.Order); Cmp("EdgeBatches.Start", a.EdgeBatches.Start, b.EdgeBatches.Start);
                    Cmp("BendBatches.Order", a.BendBatches.Order, b.BendBatches.Order); Cmp("BendBatches.Start", a.BendBatches.Start, b.BendBatches.Start);
                    Cmp("AttachBatches.Order", a.AttachBatches.Order, b.AttachBatches.Order); Cmp("AttachBatches.Start", a.AttachBatches.Start, b.AttachBatches.Start);
                    Cmp("ExclStart", a.ExclStart, b.ExclStart); Cmp("Excl", a.Excl, b.Excl);
                    Check("the same particle, constraint and batch arrays bit for bit (present: particles > 0, islands >= 1)",
                          diffs.Count == 0 && a.ParticleCount > 0 && a.IslandCount >= 1,
                          $"differ: {(diffs.Count == 0 ? "none" : string.Join(",", diffs))}; particles {a.ParticleCount} (exact weld {a.ExactWeldParticles}, seam weld merged {a.SeamMerged}), " +
                          $"triangles {a.Triangles.Length} (degenerate {a.DroppedDegenerate}, inner faces {a.DroppedInner}), edges {a.Edges.Length}, interior edges {a.InteriorEdges}, islands {a.IslandCount}, " +
                          $"attach {a.Attach.Length}, stray {a.StrayCount}, rest-proximity pairs excluded {a.ExcludedPairs}, mean edge {G(a.MeanEdge)}, build {F(a.BuildMs, 1)} ms, {a.Bytes} B");
                    Check("BR-Chan's top welds to vw 3,363 before the seam weld", a.ExactWeldParticles == 3363, $"exact weld {a.ExactWeldParticles}");
                }
            });

            Group("EM9", "colour batches: no two constraints of a batch share a particle", () =>
            {
                using (var g = ClothGraph.Build(top.Mesh, ClothBuildOptions.Defaults))
                {
                    string Verify(string name, ClothBatches b, Func<int, int[]> parts, out int bad)
                    {
                        bad = 0;
                        var seen = new HashSet<int>();
                        for (int k = 0; k < b.Count; k++)
                        {
                            seen.Clear();
                            for (int j = b.Start[k]; j < b.Start[k + 1]; j++) foreach (var p in parts(b.Order[j])) if (p >= 0 && !seen.Add(p)) bad++;
                        }
                        return $"{name} {b.Count} batches ({b.Order.Length} constraints, shared {bad})";
                    }
                    var s1 = Verify("stretch", g.EdgeBatches, c => new[] { g.Edges[c].x, g.Edges[c].y }, out int b1);
                    var s2 = Verify("bending", g.BendBatches, c => new[] { g.Bends[c].x, g.Bends[c].y, g.Bends[c].z, g.Bends[c].w }, out int b2);
                    var s3 = Verify("attach", g.AttachBatches, c => new[] { g.Attach[c].x, g.Attach[c].y }, out int b3);
                    bool ok = b1 == 0 && b2 == 0 && b3 == 0 && g.EdgeBatches.Count >= 2 && g.BendBatches.Count >= 2;
                    Check("batches are disjoint (present: >= 2 batches)", ok, $"{s1}; {s2}; {s3}");
                }
            });

            // EK1: the same settle three times from the same state
            var hashes = new List<string>();
            ClothSettle firstSettle = null;
            Group("EK1", "the same settle (BR-Chan's top, cap 600) three times: drape SHA-256 equal", () =>
            {
                int moved = 0;
                for (int run = 0; run < 3; run++)
                {
                    var sim = NewSim(top, col, prm);
                    var s = new ClothSettle(sim, col, prm, 600, ClothLayout.Auto);
                    s.Advance(0);
                    using (var d = Write(sim, top))
                    {
                        hashes.Add(Sha(d.Position));
                        if (run == 0) { moved = Moved(d, top, 0.01f); firstSettle = s; }
                    }
                    Info($"run {run}: steps {s.Steps}, settled {s.Settled}, {F(s.Ms / Math.Max(1, s.Steps), 3)} ms a step, max move last 10 {G(s.MaxMoveLast10)}, asleep {sim.State.AsleepCount}, drape {hashes[run].Substring(0, 16)}");
                    if (run == 2) kept = sim; else sim.Dispose();
                }
                Check("three settles give the same drape (present: the drape differs from the undraped by > 0.01 on >= 100 vertices)",
                      hashes.Distinct().Count() == 1 && moved >= 100, $"SHA-256 {hashes[0]}; vertices moved > 0.01: {moved} of {top.Mesh.Vertices.Length}");
                Measure($"EK1 settle of BR-Chan's top (the defaults: self-collision off, n 8, Auto layout): {firstSettle.Steps} steps, settled {firstSettle.Settled}, {F(firstSettle.Ms / Math.Max(1, firstSettle.Steps), 3)} ms a step ({Load()})");
            });

            Group("EK6", "a settle split over frames (5 ms, 25 ms, unlimited) gives the same drape", () =>
            {
                var res = new List<(double budget, int frames, int steps, string sha)>();
                foreach (double budget in new[] { 5.0, 25.0, 0.0 })
                {
                    using (var sim = NewSim(top, col, prm))
                    {
                        var s = new ClothSettle(sim, col, prm, 600, ClothLayout.Auto);
                        int guard = 0;
                        while (!s.Advance(budget) && guard++ < 100000) { }
                        using (var d = Write(sim, top)) res.Add((budget, s.Frames, s.Steps, Sha(d.Position)));
                    }
                }
                bool same = res.Select(x => x.sha).Distinct().Count() == 1 && (hashes.Count == 0 || res[0].sha == hashes[0]);
                Check("the same drape for every budget, and EK1's (present: >= 3 frames in the 5-ms case)", same && res[0].frames >= 3,
                      string.Join("; ", res.Select(x => $"{(x.budget > 0 ? x.budget + " ms" : "unlimited")}: {x.frames} frames, {x.steps} steps, {x.sha.Substring(0, 16)}")));
            });

            Group("EM7", "inverse skinning: M_i (M_i^-1 x) = x within 1e-5, and the CPU re-skin of the written bind positions", () =>
            {
                ClothSim own = kept == null ? NewSim(top, col, prm) : null;   // EM7 without EK1's instance disposes its own
                var sim = kept ?? own;
                using (own)
                using (var d = Write(sim, top))
                {
                    int nv = top.Mesh.Vertices.Length;
                    double maxK = 0, maxCpu = 0;
                    int posed = 0;
                    var bind = new float3[nv];
                    for (int i = 0; i < nv; i++) bind[i] = d.Position[i];
                    var cpu = CpuSkin(top.R, bind);
                    var src = CpuSkin(top.R, top.Mesh.Vertices.ToArray());
                    for (int i = 0; i < nv; i++)
                    {
                        if (d.Singular[i] != 0) continue;
                        float3 x = sim.State.X[sim.Graph.RenderToParticle[i]];
                        float4x4 m = float4x4.zero;
                        var bi = top.Mesh.BoneIndex[i]; var w = top.Mesh.BoneWeight[i];
                        for (int k = 0; k < 4; k++) if (w[k] > 0f && bi[k] >= 0 && bi[k] < top.Mesh.SkinMatrices.Length) m += w[k] * top.Mesh.SkinMatrices[bi[k]];
                        maxK = Math.Max(maxK, math.distance(math.transform(m, d.Position[i]), x));
                        maxCpu = Math.Max(maxCpu, math.length(cpu[i] - (double3)x));
                        if (math.length(src[i] - (double3)top.Mesh.Vertices[i]) > 1e-3) posed++;
                    }
                    Check("every render vertex: M_i (M_i^-1 x) = x within 1e-5 (present: posed differs from bind on >= 90 %)", maxK <= 1e-5 && posed >= 0.9 * nv,
                          $"max {maxK:E2}; posed != bind on {posed} of {nv} ({100.0 * posed / nv:F1} %); singular {d.SingularCount}");
                    Check("re-skinning the written bind positions on the CPU gives the world positions within 1e-5", maxCpu <= 1e-5, $"max {maxCpu:E2}");
                }
            });

            Group("EM8", "an undeformed instance writes the source normals and tangents bit-equal (BR-Chan's top)", () =>
            {
                using (var sim = new ClothSim(ClothGraph.Build(top.Mesh, ClothBuildOptions.Defaults)))
                using (var d = Write(sim, top))
                {
                    int diff = 0;
                    for (int i = 0; i < top.Mesh.Vertices.Length; i++) if (!d.Normal[i].Equals(top.Normals[i]) || !d.Tangent[i].Equals(top.Tangents[i])) diff++;
                    Check("normals and tangents bit-equal to the source", diff == 0, $"{diff} of {top.Mesh.Vertices.Length} differ");
                }
            });

            Group("EG1", "a still drape follows a pose change (FK 30 degrees on the spine)", () =>
            {
                var sim = kept;
                if (sim == null) { Check("a settled instance (EK1)", false); return; }
                using (var d = Write(sim, top))
                {
                    int nv = top.Mesh.Vertices.Length;
                    // the drape into a copy of the renderer's mesh, as the vertex port's runtime does
                    var copy = UnityEngine.Object.Instantiate(top.R.sharedMesh);
                    var spine = ctx.BodyBones["cf_J_Spine01"];
                    var before = spine.localRotation;
                    try
                    {
                        copy.SetVertices(d.Position.Reinterpret<Vector3>());
                        var drawnBind = copy.vertices;
                        var bindArr = drawnBind.Select(x => (float3)x).ToArray();
                        var oldWorld = CpuSkin(top.R, bindArr);
                        spine.localRotation = before * Quaternion.AngleAxis(30f, Vector3.right);
                        top.Reskin();
                        var drawn = CpuSkin(top.R, bindArr);
                        // the drape skinned by the new matrices in the kernel (each particle's bind vertex, as the anchors are skinned)
                        int np = sim.Graph.ParticleCount;
                        var perParticle = new NativeArray<float3>(np, Allocator.TempJob);
                        var kernel = new NativeArray<float3>(np, Allocator.TempJob);
                        try
                        {
                            for (int k = 0; k < np; k++) perParticle[k] = d.Position[sim.Graph.ParticleVertex[k]];
                            ClothSolver.SkinAnchors(sim.Graph, perParticle, top.Mesh.SkinMatrices, kernel);
                            double max = 0; int moved = 0; bool sameBind = true;
                            for (int k = 0; k < np; k++) max = Math.Max(max, math.length(drawn[sim.Graph.ParticleVertex[k]] - (double3)kernel[k]));
                            for (int i = 0; i < nv; i++)
                            {
                                if (math.length(drawn[i] - oldWorld[i]) > 0.01) moved++;
                                sameBind &= drawnBind[i].x == d.Position[i].x && drawnBind[i].y == d.Position[i].y && drawnBind[i].z == d.Position[i].z;
                            }
                            Check("the drawn vertices equal the drape skinned by the new matrices within 1e-5 (present: >= 1,000 vertices moved > 0.01)",
                                  max <= 1e-5 && moved >= 1000 && sameBind, $"max {max:E2} over {np} particles; moved {moved} of {nv}; the copy holds the drape bit for bit {sameBind}");
                        }
                        finally { perParticle.Dispose(); kernel.Dispose(); }
                    }
                    finally
                    {
                        spine.localRotation = before;
                        top.Reskin();
                        UnityEngine.Object.DestroyImmediate(copy);
                    }
                }
            });

            Group("EK3", "worker counts 0, 1, default and the one-job against the batch layout (the p90 body suit Cybor#0)", () =>
            {
                string bottom0 = e.S.Model.Find(br).Appearance.Stored.Coord.Clothes.Parts[1].Item;   // her own bottom, put back at the end
                var op = new StudioOps(e.Rt).ChangeItem(new[] { br }, "appearance.coord.clothes.bottom.item", "Cybor#0");
                if (op == null || !op.Ok) { Check("Cybor#0 dressed on BR-Chan", false, op?.Code + " " + op?.Message); return; }
                try
                {
                    e.Rt.ApplyNow();
                    for (int i = 0; i < 3; i++) e.Rt.Tick(1f / 60f);
                    var c2 = e.Ctx(br);
                    var rr = WornRenderer(c2, 1, "Genesis8Female.Shape", out string why2);
                    if (!rr) { Check("the body suit's renderer", false, why2); return; }
                    using (var suit = GarmentOf(rr))
                    {
                        int workers = JobsUtility.JobWorkerCount;
                        var runs = new List<(string label, string sha, double ms, int particles)>();
                        int moved = 0;
                        const int steps = 60;
                        var prmSelf = prm; prmSelf.SelfCollision = true;   // the one determinism check of the self-collision path (the lead's ruling)
                        try
                        {
                            foreach (var (label, w, layout) in new[] { ("batches, default workers", workers, ClothLayout.Batches), ("batches, 0 workers", 0, ClothLayout.Batches),
                                                                        ("batches, 1 worker", 1, ClothLayout.Batches), ("one job, default workers", workers, ClothLayout.Single) })
                            {
                                JobsUtility.JobWorkerCount = w;
                                using (var sim = NewSim(suit, col, prmSelf))
                                {
                                    var t = Stopwatch.StartNew();
                                    for (int k = 0; k < steps; k++) sim.Step(col, prmSelf, layout);
                                    double ms = t.Elapsed.TotalMilliseconds / steps;
                                    using (var d = Write(sim, suit))
                                    {
                                        runs.Add((label, Sha(d.Position), ms, sim.Graph.ParticleCount));
                                        if (runs.Count == 1) moved = Moved(d, suit, 0.01f);
                                    }
                                }
                            }
                        }
                        finally { JobsUtility.JobWorkerCount = workers; }
                        Check("equal SHA-256 for every worker count and both layouts (present: the drape differs from the undraped by > 0.01 on >= 100 vertices)",
                              runs.Select(x => x.sha).Distinct().Count() == 1 && moved >= 100,
                              $"{rr.name}: {suit.Mesh.Vertices.Length} render vertices, {runs[0].particles} particles; {steps} steps each; " + string.Join("; ", runs.Select(x => $"{x.label} {F(x.ms, 2)} ms a step {x.sha.Substring(0, 16)}")) + $"; moved {moved}");
                        Measure($"EK3 body suit ({runs[0].particles} particles, self-collision on): " + string.Join("; ", runs.Select(x => $"{x.label} {F(x.ms, 2)} ms a step")) + $" ({Load()})");
                    }
                }
                finally
                {
                    // the scene is shared by every part: the groups after this one (EC1, EC2) see BR-Chan in her own outfit, as when run alone
                    if (string.IsNullOrEmpty(bottom0)) Check("BR-Chan's own bottom put back after EK3", false, "no bottom recorded");
                    else
                    {
                        var back = new StudioOps(e.Rt).ChangeItem(new[] { br }, "appearance.coord.clothes.bottom.item", bottom0);
                        e.Rt.ApplyNow();
                        for (int i = 0; i < 3; i++) e.Rt.Tick(1f / 60f);
                        Check("BR-Chan's own bottom put back after EK3", back != null && back.Ok, back?.Code + " " + back?.Message + " (" + bottom0 + ")");
                    }
                }
            });
        }
        finally
        {
            kept?.Dispose();
            col?.Dispose();
            field?.Dispose();
            top?.Dispose();
        }
    }
}
