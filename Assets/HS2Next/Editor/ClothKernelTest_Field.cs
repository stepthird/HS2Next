// ClothKernelTest: the posed body's field against an exact reference (EC1) and its positive control (EC2): BR-Chan Idle_00,
// Chair_A and HERO107 Idle_00 at 0.05 and 0.035. Reference as 7.0's Z4: 10,000 points, System.Random(1), uniform in the
// posed bounds grown by 0.3, kept when the exact unsigned distance (the hierarchy, unbounded) is under 0.3; the exact sign
// by the direct winding-number sum over every triangle.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using HS2Next.Chara;
using HS2Next.ClothKernel;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

public static partial class ClothKernelTest
{
    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ExactDistanceJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> V, Q;
        [ReadOnly] public NativeArray<int3> T;
        [ReadOnly] public NativeArray<BodyFieldNode> Nodes;
        [ReadOnly] public NativeArray<int> Order;
        public NativeArray<float> D;
        public void Execute(int i) => D[i] = BodyFieldMesh.Nearest(V, T, Nodes, Order, Q[i], 1e9f, -1, out _);
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ExactWindingJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> V, Q;
        [ReadOnly] public NativeArray<int3> T;
        public NativeArray<double> W;
        public void Execute(int i)
        {
            double w = 0;
            float3 q = Q[i];
            for (int t = 0; t < T.Length; t++) w += ClothMath.SolidAngle(q, V[T[t].x], V[T[t].y], V[T[t].z]);
            W[i] = w / (4.0 * math.PI);
        }
    }

    static double ExactWinding(BodyField f, double3 q)
    {
        double w = 0;
        var v = f.Mesh.Vertices; var t = f.Mesh.Triangles;
        for (int k = 0; k < t.Length; k++)
        {
            double3 a = (double3)v[t[k].x] - q, b = (double3)v[t[k].y] - q, c = (double3)v[t[k].z] - q;
            double la = math.length(a), lb = math.length(b), lc = math.length(c);
            double det = math.dot(a, math.cross(b, c));
            double den = la * lb * lc + math.dot(a, b) * lc + math.dot(b, c) * la + math.dot(c, a) * lb;
            w += 2 * Math.Atan2(det, den);
        }
        return w / (4 * Math.PI) * f.Orientation;
    }

    static void Headless_C_Field()
    {
        if (!(Want("EC1") || Want("EC2"))) return;
        var e = Env.Get();
        string br = e.BrChan();
        var poses = new List<(string name, string id, int g, int c, int n)> { ("BR-Chan Idle_00", br, 19, 0, 0), ("BR-Chan Chair_A", br, 19, 1, 11), ("HERO107 Idle_00", null, 19, 0, 0) };
        var ec1 = new List<string>();
        var ec2 = new List<string>();
        bool ec1Ok = true, ec2Ok = true;
        foreach (var pose in poses)
        {
            string id = pose.id ?? e.Hero();
            e.Pose(id, pose.g, pose.c, pose.n);
            var ctx = e.Ctx(id);
            foreach (float h in new[] { 0.05f, 0.035f })
            {
                BodyField f = null;
                try
                {
                    f = BakeBody(ctx, h, true, out string info);
                    Measure($"field {pose.name} at {h}: {F(f.Ms, 1)} ms (skin + weld {F(f.MsSkin, 1)}, hierarchy {F(f.MsStructure, 1)}, distances, band signs and far signs as jobs {F(f.MsFill, 1)}), " +
                            $"{f.Dims.x}x{f.Dims.y}x{f.Dims.z} = {f.Nodes} nodes, {f.Bytes} B, band nodes {f.BandNodes}, surface {f.SurfaceVertices} vertices / {f.SurfaceTriangles} triangles (degenerate dropped {f.DegenerateDropped}), orientation {f.Orientation} ({Load()})");
                    // the reference points
                    float3 lo = new float3(float.MaxValue), hi = new float3(float.MinValue);
                    foreach (var p in f.Mesh.Vertices) { lo = math.min(lo, p); hi = math.max(hi, p); }
                    lo -= 0.3f; hi += 0.3f;
                    var rnd = new System.Random(1);
                    var accepted = new List<(float3 p, float d)>();
                    int drawn = 0;
                    while (accepted.Count < 10000 && drawn < 400000)
                    {
                        var cand = new float3[20000];
                        for (int i = 0; i < cand.Length; i++)
                            cand[i] = new float3((float)(lo.x + (hi.x - lo.x) * rnd.NextDouble()), (float)(lo.y + (hi.y - lo.y) * rnd.NextDouble()), (float)(lo.z + (hi.z - lo.z) * rnd.NextDouble()));
                        var q = new NativeArray<float3>(cand, Allocator.TempJob);
                        var d = new NativeArray<float>(cand.Length, Allocator.TempJob);
                        try
                        {
                            new ExactDistanceJob { V = f.Mesh.Vertices.AsArray(), T = f.Mesh.Triangles.AsArray(), Nodes = f.Mesh.Nodes.AsArray(), Order = f.Mesh.Order.AsArray(), Q = q, D = d }.Schedule(cand.Length, 64).Complete();
                            for (int i = 0; i < cand.Length && accepted.Count < 10000; i++) { drawn++; if (d[i] < 0.3f) accepted.Add((cand[i], d[i])); }
                        }
                        finally { q.Dispose(); d.Dispose(); }
                    }
                    var qa = new NativeArray<float3>(accepted.Select(x => x.p).ToArray(), Allocator.TempJob);
                    var wa = new NativeArray<double>(qa.Length, Allocator.TempJob);
                    var errs = new List<double>();
                    int inside = 0, disagree = 0, disagreeFar = 0, far = 0;
                    try
                    {
                        new ExactWindingJob { V = f.Mesh.Vertices.AsArray(), T = f.Mesh.Triangles.AsArray(), Q = qa, W = wa }.Schedule(qa.Length, 16).Complete();
                        var desc = f.Desc();
                        for (int i = 0; i < accepted.Count; i++)
                        {
                            bool isIn = wa[i] * f.Orientation >= 0.5;
                            if (isIn) inside++;
                            double exact = isIn ? -accepted[i].d : accepted[i].d;
                            if (!ClothMath.SampleLocal(desc, accepted[i].p, out float tri, out _)) { errs.Add(double.MaxValue); continue; }
                            errs.Add(Math.Abs(tri - exact));
                            bool diff = (tri < 0f) != (exact < 0);
                            if (Math.Abs(exact) > h) far++;
                            if (diff) { disagree++; if (Math.Abs(exact) > h) disagreeFar++; }
                        }
                    }
                    finally { qa.Dispose(); wa.Dispose(); }
                    errs.Sort();
                    double p50 = errs[errs.Count / 2], p99 = errs[(int)(errs.Count * 0.99)], max = errs[errs.Count - 1];
                    double bar = h > 0.04f ? 0.0125 : 0.010;
                    bool ok = p99 <= bar && disagreeFar == 0 && accepted.Count == 10000;
                    ec1Ok &= ok;
                    ec1.Add($"{pose.name} {h}: p50 {G(p50)}, p99 {G(p99)} (bar {bar}), max {G(max)}; sign disagreements {disagree} ({disagreeFar} beyond one voxel, of {far}); inside {inside} of {accepted.Count} (drawn {drawn})");
                    // EC2: from cf_J_Spine03 along the root's forward, the first hit where the ray leaves the body
                    var origin = (double3)(float3)ctx.BodyBones["cf_J_Spine03"].position;
                    var dir = (double3)(float3)ctx.Root.transform.forward;
                    var hits = new List<(double t, double3 n)>();
                    var V = f.Mesh.Vertices; var T = f.Mesh.Triangles;
                    for (int k = 0; k < T.Length; k++)
                    {
                        double3 a = V[T[k].x], b = V[T[k].y], c = V[T[k].z];
                        double3 e1 = b - a, e2 = c - a, pv = math.cross(dir, e2);
                        double det = math.dot(e1, pv);
                        if (Math.Abs(det) < 1e-12) continue;
                        double inv = 1 / det;
                        double3 tv = origin - a;
                        double u = math.dot(tv, pv) * inv;
                        if (u < 0 || u > 1) continue;
                        double3 qv = math.cross(tv, e1);
                        double vv = math.dot(dir, qv) * inv;
                        if (vv < 0 || u + vv > 1) continue;
                        double t = math.dot(e2, qv) * inv;
                        if (t <= 0) continue;
                        hits.Add((t, math.normalize(math.cross(e1, e2)) * f.Orientation));
                    }
                    string ctl = "no hit";
                    bool found = false;
                    foreach (var hit in hits.OrderBy(x => x.t))
                    {
                        if (math.dot(hit.n, dir) <= 0) continue;
                        double3 p = origin + dir * hit.t;
                        double3 pin = p - 0.05 * hit.n, pout = p + 0.05 * hit.n;
                        if (ExactWinding(f, pin) < 0.5 || ExactWinding(f, pout) >= 0.5) continue;
                        float din = f.Sample((float3)pin, out float a1, out _) ? a1 : float.NaN;
                        float dout = f.Sample((float3)pout, out float a2, out _) ? a2 : float.NaN;
                        bool okc = din < 0f && dout > 0f;
                        ec2Ok &= okc;
                        ctl = $"{pose.name} {h}: 0.05 in {G(din)}, 0.05 out {G(dout)} ({(okc ? "ok" : "WRONG")}; hit {hits.Count(x => x.t < hit.t)} skipped of {hits.Count})";
                        found = true;
                        break;
                    }
                    if (!found) { ec2Ok = false; ctl = $"{pose.name} {h}: no outer-surface hit of {hits.Count}"; }
                    ec2.Add(ctl);
                }
                finally { f?.Dispose(); }
            }
        }
        current = "EC1";
        if (Want("EC1"))
        {
            rep.AppendLine(); rep.AppendLine("== EC1 the field against the exact reference (10,000 points, seed 1)");
            foreach (var l in ec1) Info(l);
            Check("p99 under half the skin offset it serves (<= 0.0125 at 0.05, <= 0.010 at 0.035); beyond one voxel 0 sign errors (present: the points inside, printed)", ec1Ok && ec1.Count == 6, $"{ec1.Count} fields");
        }
        current = "EC2";
        if (Want("EC2"))
        {
            rep.AppendLine(); rep.AppendLine("== EC2 the field's positive control (0.05 inside and outside the chest's outer surface)");
            foreach (var l in ec2) Info(l);
            Check("inside reads < 0 and outside > 0 for every field (present: both read)", ec2Ok && ec2.Count == 6, $"{ec2.Count} fields");
        }
    }
}
