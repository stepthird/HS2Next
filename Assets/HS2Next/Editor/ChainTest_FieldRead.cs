// ChainTest IC1, R's read (spec 19.2; K's read is ChainKernelTest.RunField): the runtime's skinned fields (the body's and the head's, as ClothChara bakes
// them and skins them at 810) against the posed field (7.1's baker on the moment's bones and blend shapes: the truth) on S0-4's probe set drawn as K's
// RunField draws it (every third posed vertex within 0.3 units of a chain particle or segment midpoint, offset along the posed gradient by -0.05, -0.025,
// 0, +0.025, +0.05, +0.1); BR-Chan, HERO107 and the chain-rich variant in dance_00 at three moments. Inside = posed d < -0.0125, outside = posed d > +0.0125;
// the skinned d is the least over the runtime's fields (no answer = outside). IC1's bars: catches >= 99 %, false inside <= 0.5 %, |error| p90 <= 0.02
// (|d_posed| < 0.1). The 7.1 posed parts are read through ClothChara's private BodyParts, as ChainKernelTest_Field reads them.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HS2Next.ClothKernel;
using HS2Next.Scenes.Runtime;
using Unity.Collections;
using Unity.Mathematics;

public static partial class ChainTest
{
    static readonly MethodInfo BodyPartsR = typeof(ClothChara).GetMethod("BodyParts", BindingFlags.Instance | BindingFlags.NonPublic);

    /// <summary>The least distance over the runtime's skinned fields at each point (NaN: no field answered).</summary>
    static float[] SkinnedLeast(ClothChara cc, List<float3> probes)
    {
        int n = probes.Count;
        var least = Enumerable.Repeat(float.NaN, n).ToArray();
        var x = new NativeArray<float3>(probes.ToArray(), Allocator.TempJob);
        var nodes = new NativeArray<int>(n, Allocator.TempJob);
        var d = new NativeArray<float>(n, Allocator.TempJob);
        var nn = new NativeArray<float3>(n, Allocator.TempJob);
        var mm = new NativeArray<float3>(n, Allocator.TempJob);
        var ok = new NativeArray<byte>(n, Allocator.TempJob);
        try
        {
            foreach (var f in cc.ChainBodyFields)
            {
                for (int i = 0; i < n; i++) nodes[i] = -1;
                f.Query(x, nodes, d, nn, mm, ok, true);
                for (int i = 0; i < n; i++) if (ok[i] != 0 && !(least[i] <= d[i])) least[i] = d[i];
            }
        }
        finally { x.Dispose(); nodes.Dispose(); d.Dispose(); nn.Dispose(); mm.Dispose(); ok.Dispose(); }
        return least;
    }

    static void Headless_K_FieldRead()
    {
        Group("IC1", "R's read: the runtime's skinned fields against the posed field on S0-4's probe set (BR-Chan, HERO107, chain-rich; dance_00, three moments)", () =>
        {
            if (BodyPartsR == null) { Check("ClothChara.BodyParts found (the posed parts)", false); return; }
            long inTrue = 0, inCaught = 0, outTrue = 0, outIn = 0;
            var err = new List<double>();
            foreach (var who in new[] { "BR-Chan", "HERO107", "chain-rich" })
            {
                var h = NewHost();
                try
                {
                    var k = who == "HERO107" ? Hero(h) : who == "chain-rich" ? ChainRich(h) : BrChan(h);
                    var l = AllUnder(h, k);
                    Anime(h, k, 11, 5, 0, 0f, 1f);
                    var cc = Chara(h, k);
                    WaitField(h, cc);
                    if (cc.ChainBody != "field") { Check($"{who}: the skinned fields ready", false, cc.ChainBody); continue; }
                    long wIn = 0, wCaught = 0, wOut = 0, wOutIn = 0;
                    for (int m = 0; m < 3; m++)
                    {
                        h.Frames(40);
                        if (cc.ChainFieldBaking) WaitField(h, cc);
                        var pts = new List<float3>();
                        foreach (var ch in l)
                            for (int i = 0; i < ch.State.Count; i++)
                            {
                                pts.Add(ch.State.X[i]);
                                int j = ch.ParentOf(i);
                                if (j >= 0) pts.Add(0.5f * (ch.State.X[i] + ch.State.X[j]));
                            }
                        var owned = new List<IDisposable>();
                        try
                        {
                            var parts = (List<BodyFieldPart>)BodyPartsR.Invoke(cc, new object[] { owned });
                            using (var posed = BodyField.Bake(parts, 0.05f, keepMesh: true))
                            {
                                var probes = new List<float3>();
                                var truth = new List<float>();
                                var mv = posed.Mesh.Vertices;
                                for (int i = 0; i < mv.Length; i += 3)
                                {
                                    float3 v = mv[i];
                                    bool near = false;
                                    foreach (var p in pts) if (math.distancesq(p, v) < 0.09f) { near = true; break; }
                                    if (!near || !posed.Sample(v, out _, out float3 g0)) continue;
                                    float gl = math.length(g0);
                                    if (gl < 0.5f) continue;
                                    float3 nrm = g0 / gl;
                                    foreach (float off in new[] { -0.05f, -0.025f, 0f, 0.025f, 0.05f, 0.1f })
                                    {
                                        float3 q = v + nrm * off;
                                        if (!posed.Sample(q, out float dq, out _)) continue;
                                        probes.Add(q); truth.Add(dq);
                                    }
                                }
                                var ds = SkinnedLeast(cc, probes);
                                for (int i = 0; i < probes.Count; i++)
                                {
                                    bool sIn = ds[i] < 0f;
                                    if (truth[i] < -0.0125f) { wIn++; if (sIn) wCaught++; }
                                    else if (truth[i] > 0.0125f) { wOut++; if (sIn) wOutIn++; }
                                    if (Math.Abs(truth[i]) < 0.1f && !float.IsNaN(ds[i])) err.Add(Math.Abs(ds[i] - truth[i]));
                                }
                            }
                        }
                        finally { foreach (var o in owned) o.Dispose(); }
                    }
                    Info($"{who}: inside {wIn} caught {F(wIn == 0 ? double.NaN : 100.0 * wCaught / wIn, 2)} %, outside {wOut} called inside {F(wOut == 0 ? double.NaN : 100.0 * wOutIn / wOut, 3)} %");
                    inTrue += wIn; inCaught += wCaught; outTrue += wOut; outIn += wOutIn;
                }
                finally { h.Dispose(); }
            }
            err.Sort();
            double Q(double q) => err.Count == 0 ? double.NaN : err[(int)Math.Min(err.Count - 1, Math.Floor(q * err.Count))];
            double caught = inTrue == 0 ? double.NaN : 100.0 * inCaught / inTrue, falseIn = outTrue == 0 ? double.NaN : 100.0 * outIn / outTrue;
            Measure($"IC1 (R) the runtime's skinned fields: catches {F(caught, 2)} % of {inTrue}, outside called inside {F(falseIn, 3)} % of {outTrue}, |error| p50 {F(Q(0.5), 4)} p90 {F(Q(0.9), 4)} p99 {F(Q(0.99), 4)} (n {err.Count})");
            Check($"catches {F(caught, 2)} % >= 99 %, false inside {F(falseIn, 3)} % <= 0.5 %, |error| p90 {F(Q(0.9), 4)} <= 0.02 (present: {inTrue} inside, {outTrue} outside)",
                  inTrue > 0 && outTrue > 0 && caught >= 99.0 && falseIn <= 0.5 && Q(0.9) <= 0.02, "");
        });
    }
}
