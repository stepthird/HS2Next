// DrapeKernelTest on BR-Chan: DM1 with DK4's kernel side (7.1's EK1 settle of her top, Idle_00, the body field at 0.05, cap
// 600: the drape SHA-256 recorded on the tree before the first 7.2 kernel change, also with the edit arrays allocated and every
// flag off, and with edit targets equal to the graph's rests), then measurements of the new jobs on her top and body
// (reports only; the time bars are the player's, rows of the integration).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

public static partial class DrapeKernelTest
{
    const string TopRenderer = "o_top_h2main_2_t_a";

    /// <summary>7.1's EK1 drape of BR-Chan's top, recorded on d6b404b4 (before the first 7.2 kernel change) by the row
    /// ClothKernelTest alone (run_tests -Only ClothKernelTest, 2026-11-10 10:49, 55 PASS / 0 FAIL).</summary>
    const string Ek1Drape = "e333aff7b5f35f32e28d0a0f281452d911dee2064b3e943e8fc5e469cfb2889c";

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct SkinJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> V;
        [ReadOnly] public NativeArray<int4> BoneIndex;
        [ReadOnly] public NativeArray<float4> BoneWeight;
        [ReadOnly] public NativeArray<float4x4> Skin;
        public NativeArray<float3> Out;
        public void Execute(int i)
        {
            float4x4 m = float4x4.zero;
            int4 b = BoneIndex[i]; float4 w = BoneWeight[i];
            for (int k = 0; k < 4; k++) if (w[k] > 0f && b[k] >= 0 && b[k] < Skin.Length) m += w[k] * Skin[b[k]];
            Out[i] = math.transform(m, V[i]);
        }
    }

    static void Headless_D_Garment()
    {
        if (!(Want("DM1") || Want("DMX"))) return;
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
            if (!r) { current = "DM1"; Check("BR-Chan's top renderer", false, why); return; }
            top = GarmentOf(r);
            field = BakeBody(ctx, 0.05f, false, out string finfo);
            Info($"top {r.name}: {top.Mesh.Vertices.Length} render vertices, {top.Mesh.Indices.Length / 3} triangles; body field 0.05: {field.Dims.x}x{field.Dims.y}x{field.Dims.z}, {F(field.Ms, 1)} ms; {finfo}");
            col = new ClothCollision();
            col.AddField(field, float4x4.identity);
            var prm = ClothParams.Defaults;

            Group("DM1", "with every new flag off a substep is 7.1's: EK1's settle (BR-Chan's top, 600 steps) gives the recorded drape", () =>
            {
                var runs = new List<(string label, string sha, int steps, bool settled, int moved, double ms)>();
                foreach (int variant in new[] { 0, 1, 2 })
                {
                    var sim = NewSim(top, col, prm);
                    var p = prm;
                    string label = "7.1's values";
                    if (variant >= 1) { sim.State.EnsureEdit(sim.Graph); label = "the edit arrays allocated, every flag off"; }
                    if (variant == 2) { p.UseEdgeTarget = true; p.UseBendTarget = true; label = "the edit targets on, equal to the graph's rests (compression 0, max distance kept)"; }
                    var s = new ClothSettle(sim, col, p, 600, ClothLayout.Auto);
                    s.Advance(0);
                    using (var d = Write(sim, top)) runs.Add((label, Sha(d.Position), s.Steps, s.Settled, Moved(d, top, 0.01f), s.Ms / Math.Max(1, s.Steps)));
                    Info($"{label}: steps {s.Steps}, settled {s.Settled}, {F(runs[runs.Count - 1].ms)} ms a step, drape {runs[runs.Count - 1].sha.Substring(0, 16)}");
                    if (variant == 0) kept = sim; else sim.Dispose();
                }
                Check("DK4 (kernel): EK1's settle gives the drape recorded before the kernel change (present: the drape differs from the undraped by > 0.01 on >= 100 vertices)",
                      runs[0].sha == Ek1Drape && runs[0].moved >= 100,
                      $"SHA-256 {runs[0].sha} (recorded {Ek1Drape.Substring(0, 16)}); vertices moved > 0.01: {runs[0].moved} of {top.Mesh.Vertices.Length}; steps {runs[0].steps}");
                Check("the same drape with the edit arrays allocated and every flag off, and with the edit targets equal to the rests", runs.All(x => x.sha == Ek1Drape),
                      string.Join("; ", runs.Select(x => $"{x.label}: {x.sha.Substring(0, 16)}")));
                Measure($"DM1 settle of BR-Chan's top (7.1's values): {runs[0].steps} steps, {F(runs[0].ms)} ms a step ({Load()})");
            });

            Group("DMX", "measurements of the new jobs on BR-Chan's top and body (Editor JIT; reports)", () =>
            {
                if (kept == null) { Info("no settled top (DM1 did not run)"); return; }
                var g = kept.Graph;
                int np = g.ParticleCount, nv = top.Mesh.Vertices.Length;
                var t = Stopwatch.StartNew();
                var sourceArr = new float3[nv];
                var drapeArr = new float3[nv];
                using (var source = new NativeArray<float3>(np, Allocator.TempJob))
                {
                    ClothEditSolve.SourceWorld(g, top.Mesh.SkinMatrices, source);
                    for (int v = 0; v < nv; v++) { sourceArr[v] = source[g.RenderToParticle[v]]; drapeArr[v] = kept.State.X[g.RenderToParticle[v]]; }
                }
                using (var source = new NativeArray<float3>(np, Allocator.TempJob))
                using (var sourceR = new NativeArray<float3>(sourceArr, Allocator.TempJob))
                using (var drapeR = new NativeArray<float3>(drapeArr, Allocator.TempJob))
                {
                    ClothEditSolve.SourceWorld(g, top.Mesh.SkinMatrices, source);
                    // flaps on the settled top
                    using (var removed = new NativeArray<byte>(top.Mesh.Indices.Length / 3, Allocator.TempJob))
                    {
                        var fr = ClothFlaps.Classify(g, top.Mesh.Indices, kept.State.X, top.Normals, top.Mesh.BoneIndex, top.Mesh.BoneWeight, top.Mesh.SkinMatrices, field.Desc(), removed);
                        Measure($"flaps on the settled top: {F(fr.Ms, 1)} ms; triangles {fr.Triangles}, excluded {fr.Excluded}, candidates {fr.Candidates}, seeds {fr.Seeds}, flaps {fr.Flaps}, residue {fr.Residue}, removed {fr.Removed}, share {G(fr.Share)}, too many {fr.TooMany}");
                    }
                    // weights: the garment itself, then the body
                    using (var oi = new NativeArray<int4>(np, Allocator.TempJob))
                    using (var ow = new NativeArray<float4>(np, Allocator.TempJob))
                    using (var st = new NativeArray<byte>(np, Allocator.TempJob))
                    {
                        var src = new ClothWeightsSource { Positions = sourceR, Indices = top.Mesh.Indices, BoneIndex = top.Mesh.BoneIndex, BoneWeight = top.Mesh.BoneWeight };
                        var wr = ClothWeights.Transfer(g, kept.State.X, src, ClothWeights.DefaultReach, default, default, oi, ow, st);
                        int changed = 0;
                        for (int i = 0; i < np; i++) if (!oi[i].Equals(g.BoneIndex[i]) || !ow[i].Equals(g.BoneWeight[i])) changed++;
                        Measure($"weights from the garment itself onto the settled top: {F(wr.Ms, 1)} ms; accepted {wr.Accepted}, filled {wr.Filled}, closest {wr.Closest}, kept {wr.Kept}, dropped {wr.Dropped}, sweeps {wr.Sweeps}; distance mean {G(wr.MeanDistance)} max {G(wr.MaxDistance)}; particles whose weights changed {changed} of {np}");
                        var owned = new List<IDisposable>();
                        try
                        {
                            var parts = BodyParts(ctx, owned, out _);
                            var body = parts[0];
                            var bodyR = ctx.BodyRenderer;
                            var bodyW = new NativeArray<float3>(body.Vertices.Length, Allocator.TempJob); owned.Add(bodyW);
                            new SkinJob { V = body.Vertices, BoneIndex = body.BoneIndex, BoneWeight = body.BoneWeight, Skin = body.SkinMatrices, Out = bodyW }.Schedule(bodyW.Length, 256).Complete();
                            // the body's bones into the top's bone list by name (-1: not found)
                            var topBones = r.bones.Select((b, i) => (b ? b.name : null, i)).Where(x => x.Item1 != null).GroupBy(x => x.Item1).ToDictionary(x => x.Key, x => x.First().i);
                            var bb = bodyR.bones;
                            var map = bb.Select(b => b && topBones.TryGetValue(b.name, out int k) ? k : -1).ToArray();
                            var mbi = new NativeArray<int4>(body.BoneIndex.Length, Allocator.TempJob); owned.Add(mbi);
                            for (int i = 0; i < mbi.Length; i++)
                            {
                                int4 x = body.BoneIndex[i];
                                int M(int b) => b >= 0 && b < map.Length ? map[b] : -1;
                                mbi[i] = new int4(M(x.x), M(x.y), M(x.z), M(x.w));
                            }
                            var bsrc = new ClothWeightsSource { Positions = bodyW, Indices = body.Indices, BoneIndex = mbi, BoneWeight = body.BoneWeight };
                            var br2 = ClothWeights.Transfer(g, kept.State.X, bsrc, ClothWeights.DefaultReach, default, default, oi, ow, st);
                            Measure($"weights from the body ({body.Vertices.Length} vertices, {body.Indices.Length / 3} triangles, blend shapes not applied; {map.Count(x => x < 0)} of {map.Length} body bones not in the top's list) onto the settled top: {F(br2.Ms, 1)} ms; accepted {br2.Accepted}, filled {br2.Filled}, closest {br2.Closest}, kept {br2.Kept}, dropped {br2.Dropped}, sweeps {br2.Sweeps}; distance mean {G(br2.MeanDistance)} max {G(br2.MaxDistance)}");
                            // coverage of the body by the settled top, per vertex and as a texture
                            using (var cov = new NativeArray<byte>(bodyW.Length, Allocator.TempJob))
                            using (var rev = new NativeArray<byte>(bodyW.Length, Allocator.TempJob))
                            {
                                var cs = ClothCoverage.Covered(bodyW, body.Indices, drapeR, top.Mesh.Indices, ClothCoverage.DefaultReach, cov, rev);
                                Measure($"coverage of the body by the settled top: {F(cs.Ms, 1)} ms; vertices {cs.Vertices}, covered {cs.Covered}, revealed {cs.Revealed}");
                                var uvs = bodyR.sharedMesh.uv;
                                if (uvs.Length == bodyW.Length)
                                    using (var uv = new NativeArray<float2>(uvs.Select(x => (float2)x).ToArray(), Allocator.TempJob))
                                        foreach (int size in new[] { 1024, 2048 })
                                            using (var texels = new NativeArray<byte>(size * size, Allocator.TempJob))
                                            using (var covers = new NativeArray<byte>(size * size, Allocator.TempJob))
                                            {
                                                var rs = ClothCoverage.Raster(uv, body.Indices, rev, size, size, ClothCoverage.DefaultGrow, texels, covers);
                                                var rs2 = ClothCoverage.Raster(uv, body.Indices, rev, size, size, ClothCoverage.DefaultGrow, texels, default);
                                                Measure($"raster of the body's UV at {size} x {size}: {F(rs2.Ms, 1)} ms ({F(rs.Ms, 1)} ms counting covers); triangles {rs.Triangles}, texels covered {rs.Covered}, overlapping {rs.Overlap}, revealed {rs.RevealedRaw} -> grown {rs.Revealed}");
                                            }
                                else Info($"the body mesh has {uvs.Length} UVs for {bodyW.Length} vertices: no raster");
                            }
                        }
                        finally { foreach (var d in owned) d.Dispose(); }
                    }
                    // an edit drag of the settled top: the particle farthest in front, 1 unit forward over 60 steps, then the relax
                    {
                        var s = kept.State;
                        ClothEditSolve.Targets(g, s, source, ClothEditSolve.DefaultShrink, true, ClothEditSolve.DefaultShrinkMoved);
                        var ep = ClothEditSolve.Params(prm, ClothEditSolve.DefaultCompression, true);
                        int centre = 0;
                        float3 fwd = math.normalize((float3)(Vector3)ctx.BodyBones["cf_J_Spine01"].forward);
                        float bestZ = float.MinValue;
                        for (int i = 0; i < s.Count; i++) { float z = math.dot(s.X[i], fwd); if (z > bestZ && (s.Flags[i] & ClothFlags.Pinned) == 0) { bestZ = z; centre = i; } }
                        float3 start = s.X[centre];
                        int taken = kept.Grabs.Add(1, s, centre, 0.4f, ClothEditSolve.GrabCompliance(0.8f));
                        var dt = Stopwatch.StartNew();
                        for (int k = 1; k <= 60; k++) { kept.Grabs.MoveTo(1, start + fwd * (k / 60f)); kept.Step(col, ep); }
                        double dragMs = dt.Elapsed.TotalMilliseconds / 60;
                        float moved = math.distance(s.X[centre], start);
                        kept.Grabs.Release(1, s);
                        var relax = new ClothSettle(kept, col, ep, 120);
                        relax.Advance(0);
                        Measure($"edit drag of the settled top (strength 0.8, radius 0.4, {taken} particles, 1 unit forward over 60 steps): {F(dragMs)} ms a step; the centre moved {G(moved)}; the relax {relax.Steps} steps, settled {relax.Settled}, max move last 10 {G(relax.MaxMoveLast10)}");
                    }
                }
                Info($"(measurements {F(t.Elapsed.TotalSeconds, 1)} s; {Load()})");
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
