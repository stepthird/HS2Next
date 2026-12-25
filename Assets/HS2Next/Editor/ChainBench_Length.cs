// ChainBench -lengthVariants (a diagnostic group): the lead's experiment of 2026-11-17 15:3x, ruled at 15:5x and 16:1x (V1o x2 is the product):
// the residual stretch at the frame's end (on what the port reads) and the contacts, without the extra pass (0) against V1 (in the frame's last
// substep one more ChainLength pass after the contacts, then the contacts once more, in the simulation), V2 (the same in every substep), V1o (the
// pass and the contacts on the frame's output copy, the simulation untouched) and V1o x2 (two rounds on the copy), on primitive fixtures and census parts without any character: IB5's sweeps (a capsule), IB3's push (a
// sphere), a floor plane under «Straight2», «Straight2» around a torso capsule and the pleated skirt among the body skeleton's 21 capsules (p_cf_anim's
// DynamicBoneColliders, no mesh) in a 1-Hz sway; then IB1's, IB3's and IB6's numbers per variant.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using HS2Next.ClothKernel;
using Unity.Mathematics;
using UnityEngine;
using Object = UnityEngine.Object;

public static partial class ChainBench
{
    // the step time and substeps of the last RunB (the experiment's cost per particle-substep)
    static double runStepMs;
    static long runSubsteps;

    sealed class VarStats
    {
        public readonly List<float> Residual = new List<float>();
        public int Ticks, InsideTicks;
        public double Ms; public long ParticleSubsteps;
        public void Add(ChainSet cs, List<float3[]> traj, Func<int, float3, bool> inside)
        {
            for (int k = 0; k < traj.Count; k++)
            {
                bool hit = false;
                for (int i = 0; i < cs.N; i++)
                {
                    int j = cs.Parent[i];
                    if (j < 0) continue;
                    float L = math.distance(cs.Rest[i], cs.Rest[j]);
                    if (L >= 1e-4f) Residual.Add(math.abs(math.distance(traj[k][i], traj[k][j]) / L - 1f));
                    if (inside != null && inside(k, traj[k][i])) hit = true;
                }
                Ticks++;
                if (hit) InsideTicks++;
            }
            Ms += runStepMs; ParticleSubsteps += runSubsteps * cs.N;
        }
        public string Text()
        {
            Residual.Sort();
            float p99 = Residual.Count == 0 ? float.NaN : Residual[Math.Min(Residual.Count - 1, (int)(0.99 * (Residual.Count - 1) + 0.5))];
            float mx = Residual.Count == 0 ? float.NaN : Residual[Residual.Count - 1];
            return $"residual p99 {F(100 * p99, 2)} % max {F(100 * mx, 2)} %; ticks with a particle inside {InsideTicks} of {Ticks}; {F(ParticleSubsteps == 0 ? 0 : Ms * 1000.0 / ParticleSubsteps, 4)} us a particle-substep";
        }
    }

    /// <summary>The variants: ChainLengthPass None, LastSubstep, EverySubstep, Output, OutputTwice (the residual and the inside ticks are read
    /// on what the port reads, the output XOut; the first three's output is the simulated X).</summary>
    const int NV = 5;

    static float CapsuleDepth(float3 a, float3 b, float r, float3 x)
    {
        float3 ab = b - a; float t = math.saturate(math.dot(x - a, ab) / math.max(1e-12f, math.dot(ab, ab)));
        return r - math.distance(x, a + ab * t);
    }

    static void Bench_J_LengthVariants()
    {
        if (!Flag("-lengthVariants")) return;
        Group("IM5v", "a length pass and the contacts after a frame's contacts: V1 the frame's last substep, V2 every substep (both in the simulation), V1o on the frame's output copy, V1o x2 two rounds on it (the product since 16:1x), against none", () =>
        {
            var names = new[] { "none (0)", "V1 last substep (1)", "V2 every substep (2)", "V1o output (3)", "V1o x2 output (4, the product)" };
            var sweep = new VarStats[NV]; var push = new VarStats[NV]; var plane = new VarStats[NV]; var torso = new VarStats[NV]; var legs = new VarStats[NV];
            for (int v = 0; v < NV; v++) { sweep[v] = new VarStats(); push[v] = new VarStats(); plane[v] = new VarStats(); torso[v] = new VarStats(); legs[v] = new VarStats(); }
            ChainSettings Prm(int v) { var p = ChainSettings.Defaults; p.LengthAfterContacts = v; return p; }   // v = the ChainLengthPass value

            // IB5's sweeps: a capsule of radius 0.5 through a strand's middle at 1, 5, 20 units/s on samples 0, 7, 3
            foreach (int idx in new[] { 0, 7, 3 })
            {
                var (part, label, _) = Samples[idx];
                var cs = Merged(part, out _);
                var st = cs.Strands.First(s => s.Count > 0);
                float3 mid = cs.Rest[st[st.Count / 2]];
                foreach (float vel in new[] { 1f, 5f, 20f })
                {
                    const float span = 3f;
                    float t1 = 0.5f + span / vel;
                    (float3 a, float3 b) Cap(float t) { float3 o = new float3(0, 0, -span / 2 + span * math.saturate((t - 0.5f) / (t1 - 0.5f))); return (mid + new float3(-0.6f, 0, 0) + o, mid + new float3(0.6f, 0, 0) + o); }
                    for (int v = 0; v < NV; v++)
                    {
                        var traj = RunB(cs, M("none"), t1 + 0.5f, Prm(v),
                            prepare: (s, col) => { var c = Cap(0f); col.AddShape(ClothShape.MakeCapsule(c.a, c.b, 0.5f)); },
                            perFrame: (t, col) => { var c = Cap(t); var sh = ClothShape.MakeCapsule(c.a, c.b, 0.5f); col.Shapes[0] = col.Shapes[0].MovedTo(sh.Center, sh.Rotation); });
                        sweep[v].Add(cs, traj, (k, x) => { var c = Cap((k + 1) * DT); return CapsuleDepth(c.a, c.b, 0.5f, x) > 0f; });
                    }
                }
            }

            // IB3's push: a sphere of radius 0.8 out through Step 0's strand, lateral on (the product's Gauss-Seidel)
            foreach (var (idx, pushFirst) in new[] { (7, "4.002.L"), (12, "cf_J_sk_002_00"), (0, "c_J_hair_BCRa_02"), (3, "cf_J_Legsk_07_00") })
            {
                var (part, label, _) = Samples[idx];
                var cs = Merged(part, out _);
                var rule = NeighbourRule(cs);
                var strands = cs.Strands.Where(s => s.Count > 0).ToList();
                var s0 = strands.First(s => cs.Names[s[0]] == pushFirst);
                bool ring = rule.Kind == "ring";
                float3 mid = ring ? cs.Rest[s0[s0.Count - 1]] : cs.Rest[s0[s0.Count / 2]];
                var firsts = strands.Select(s => cs.Rest[s[0]]).ToList();
                float3 cen = new float3(firsts.Average(p => p.x), mid.y, firsts.Average(p => p.z));
                float3 dir = math.normalizesafe(mid - cen, new float3(1, 0, 0));
                float3 c0 = cen + dir * 0.2f, c1 = mid + dir * 0.8f;
                float3 Centre(float t) => math.lerp(c0, c1, math.saturate((t - 0.5f) / 0.6f));
                var pairs = rule.Cons.Select(c => new int2(c.a, c.b)).ToList();
                for (int v = 0; v < NV; v++)
                {
                    var traj = RunB(cs, M("none"), 2.5f, Prm(v),
                        prepare: (s, col) => col.AddShape(ClothShape.MakeSphere(Centre(0f), 0.8f)),
                        perFrame: (t, col) => { var sh = col.Shapes[0]; col.Shapes[0] = sh.MovedTo(Centre(t), quaternion.identity); }, pairs: pairs);
                    push[v].Add(cs, traj, (k, x) => math.distance(x, Centre((k + 1) * DT)) < 0.8f);
                }
            }

            // a floor plane under «Straight2»: the strands hang onto it (sag 0.3) and sway
            {
                var (part, label, _) = Samples[7];
                var cs = Merged(part, out _);
                float lo = cs.Rest.Min(p => p.y), hi = cs.Rest.Max(p => p.y);
                float floorY = lo + 0.25f * (hi - lo);
                for (int v = 0; v < NV; v++)
                {
                    var p = Prm(v); p.Sag = 0.3f;
                    var traj = RunB(cs, M("sway", 0.5f), 3f, p, prepare: (s, col) => col.SetFloorPlane(floorY));
                    plane[v].Add(cs, traj, (k, x) => x.y < floorY);
                }
            }

            // «Straight2» around a torso capsule (vertical through the ring's axis, radius 0.9 x the nearest simulated particle's distance from the
            // axis within the capsule's height: nothing inside at rest), a 1-Hz sway of 0.5 units that carries the capsule with the roots
            {
                var (part, label, _) = Samples[7];
                var cs = Merged(part, out _);
                var strands = cs.Strands.Where(s => s.Count > 0).ToList();
                var firsts = strands.Select(s => cs.Rest[s[0]]).ToList();
                float cx = firsts.Average(p => p.x), cz = firsts.Average(p => p.z), top = firsts.Max(p => p.y);
                float3 a0 = new float3(cx, top - 1f, cz), b0 = new float3(cx, top - 9f, cz);
                float near = float.MaxValue;
                for (int i = 0; i < cs.N; i++)
                    if (cs.Parent[i] >= 0 && cs.Rest[i].y <= a0.y + 1.5f && cs.Rest[i].y >= b0.y - 1.5f)
                        near = math.min(near, math.distance(new float2(cs.Rest[i].x, cs.Rest[i].z), new float2(cx, cz)));
                float r = 0.9f * near;
                var sway = M("sway", 0.5f);
                for (int v = 0; v < NV; v++)
                {
                    List<float3[]> traj = null; double best = double.MaxValue;
                    for (int rep = 0; rep < 5; rep++)
                    {
                        traj = RunB(cs, sway, 3f, Prm(v),
                            prepare: (s, col) => col.AddShape(ClothShape.MakeCapsule(a0, b0, r)),
                            perFrame: (t, col) => { var sh = ClothShape.MakeCapsule(sway.Apply(t, a0), sway.Apply(t, b0), r); col.Shapes[0] = col.Shapes[0].MovedTo(sh.Center, sh.Rotation); });
                        best = Math.Min(best, runStepMs);
                    }
                    runStepMs = best;   // the cost: the fastest of five runs (the machine is shared)
                    torso[v].Add(cs, traj, (k, x) => CapsuleDepth(sway.Apply((k + 1) * DT, a0), sway.Apply((k + 1) * DT, b0), r, x) > 0f);
                }
                Info($"«Straight2» torso capsule radius {F(r, 3)} along the ring's axis ({cs.N} particles; the cost the fastest of five runs)");
            }

            // the pleated skirt among the body skeleton's 21 capsules (p_cf_anim's DynamicBoneColliders under cf_J_Root, as HS2 places them), a sway
            {
                var (part, label, _) = Samples[3];
                var rig = Build(part);
                var cs = SetOf(rig, rig.Dbs, label);
                var caps = new List<(float3 a, float3 b, float r)>();
                foreach (var c in rig.Skeleton.GetComponentsInChildren<DynamicBoneCollider>(true))
                {
                    if (!c.enabled || c.m_Bound != 0) continue;
                    float rad = c.m_Radius * Mathf.Abs(c.transform.lossyScale.x);
                    float h = c.m_Height * 0.5f - c.m_Radius;
                    Vector3 axis = c.m_Direction == 0 ? Vector3.right : c.m_Direction == 1 ? Vector3.up : Vector3.forward;
                    float3 pa = c.transform.TransformPoint(c.m_Center - axis * math.max(h, 0f)), pb = c.transform.TransformPoint(c.m_Center + axis * math.max(h, 0f));
                    caps.Add((pa, pb, rad));
                }
                foreach (var g in new[] { rig.Pivot, rig.Item, rig.Skeleton }) if (g) { trash.Remove(g); Object.DestroyImmediate(g); }
                var sway = M("sway", 0.5f);
                for (int v = 0; v < NV; v++)
                {
                    List<float3[]> traj = null; double best = double.MaxValue;
                    for (int rep = 0; rep < 5; rep++)
                    {
                        traj = RunB(cs, sway, 3f, Prm(v),
                            prepare: (s, col) => { foreach (var c in caps) col.AddShape(ClothShape.MakeCapsule(c.a, c.b, c.r)); },
                            perFrame: (t, col) => { for (int q = 0; q < caps.Count; q++) { var sh = ClothShape.MakeCapsule(sway.Apply(t, caps[q].a), sway.Apply(t, caps[q].b), caps[q].r); col.Shapes[q] = col.Shapes[q].MovedTo(sh.Center, sh.Rotation); } });
                        best = Math.Min(best, runStepMs);
                    }
                    runStepMs = best;
                    legs[v].Add(cs, traj, (k, x) => { float t = (k + 1) * DT; foreach (var c in caps) if (CapsuleDepth(sway.Apply(t, c.a), sway.Apply(t, c.b), c.r, x) > 0f) return true; return false; });
                }
                // the same at rest (no motion): the residual of the rest pose's own conflicts (a particle the capsules hold out of its length)
                {
                    var still = RunB(cs, M("none"), 2f, Prm(0), prepare: (s, col) => { foreach (var c in caps) col.AddShape(ClothShape.MakeCapsule(c.a, c.b, c.r)); });
                    var vs = new VarStats(); vs.Add(cs, still, null);
                    int restInside = 0;
                    for (int i = 0; i < cs.N; i++) if (cs.Parent[i] >= 0) foreach (var c in caps) if (CapsuleDepth(c.a, c.b, c.r, cs.Rest[i]) > 0f) { restInside++; break; }
                    Info($"the pleat among {caps.Count} body capsules ({cs.N} particles, {restInside} simulated particles inside a capsule at the rest pose); at rest without motion, without the pass: {vs.Text()}");
                }
            }

            for (int v = 0; v < NV; v++)
                Info($"{names[v]}: sweeps {sweep[v].Text()} | push {push[v].Text()} | floor plane {plane[v].Text()} | «Straight2» torso {torso[v].Text()} | pleat among the body capsules {legs[v].Text()}");

            // IB1 per variant (IB1's census: the components with two or more particles, Step 0's root filter; HS2 run once a component)
            var within = new int[NV]; var stillMax = new float[NV]; int comps = 0;
            {
                var still = M("none"); var shake = M("shake");
                foreach (var (part, label, onlyRoot) in Samples)
                {
                    Rig rig;
                    try { rig = Build(part); }
                    catch (Exception e) { Info($"{label}: {e.Message}"); continue; }
                    var sets = new List<(int idx, ChainSet cs)>();
                    for (int i = 0; i < rig.Dbs.Count; i++)
                    {
                        var cs = SetOf(rig, new[] { rig.Dbs[i] }, label);
                        if (cs.N < 2) continue;
                        if (onlyRoot != null && cs.RootNames[0] != onlyRoot) continue;
                        sets.Add((i, cs));
                    }
                    foreach (var g in new[] { rig.Pivot, rig.Item, rig.Skeleton }) if (g) { trash.Remove(g); Object.DestroyImmediate(g); }
                    foreach (var (idx, cs) in sets)
                    {
                        var hs2Still = RunHs2(part, new[] { idx }, still, 3f).Last();
                        var hs2 = ShakeMetrics(cs, RunHs2(part, new[] { idx }, shake, 3.5f), shake, 0.65f);
                        comps++;
                        for (int v = 0; v < NV; v++)
                        {
                            float stl = StillError(cs, RunB(cs, still, 3f, Prm(v)).Last(), hs2Still);
                            var w = Within(cs.Length, stl, ShakeMetrics(cs, RunB(cs, shake, 3.5f, Prm(v)), shake, 0.65f), hs2);
                            if (w.still && w.over && w.settle) within[v]++;
                            stillMax[v] = math.max(stillMax[v], stl);
                        }
                    }
                }
            }

            // IB3 and IB6 per variant
            for (int v = 0; v < NV; v++)
            {
                var line = new StringBuilder($"{names[v]}: IB1 {within[v]} / {comps} (still max {F(stillMax[v], 4)}); ");
                foreach (var (idx, pushFirst) in new[] { (7, "4.002.L"), (12, "cf_J_sk_002_00"), (0, "c_J_hair_BCRa_02") })
                {
                    var (part, label, _) = Samples[idx];
                    var cs = Merged(part, out _);
                    var rule = NeighbourRule(cs);
                    var strands = cs.Strands.Where(s => s.Count > 0).ToList();
                    var s0 = strands.First(s => cs.Names[s[0]] == pushFirst);
                    float3 mid = rule.Kind == "ring" ? cs.Rest[s0[s0.Count - 1]] : cs.Rest[s0[s0.Count / 2]];
                    var firsts = strands.Select(s => cs.Rest[s[0]]).ToList();
                    float3 cen = new float3(firsts.Average(p => p.x), mid.y, firsts.Average(p => p.z));
                    float3 dir = math.normalizesafe(mid - cen, new float3(1, 0, 0));
                    float3 c0 = cen + dir * 0.2f, c1 = mid + dir * 0.8f;
                    float3 Centre(float t) => math.lerp(c0, c1, math.saturate((t - 0.5f) / 0.6f));
                    var traj = RunB(cs, M("none"), 2.5f, Prm(v), prepare: (s, col) => col.AddShape(ClothShape.MakeSphere(Centre(0f), 0.8f)),
                        perFrame: (t, col) => { var shp = col.Shapes[0]; col.Shapes[0] = shp.MovedTo(Centre(t), quaternion.identity); }, pairs: rule.Cons.Select(c => new int2(c.a, c.b)).ToList());
                    float worst = 1f;
                    foreach (var x in traj) foreach (var (pa, pb, rest) in rule.Cons) worst = math.max(worst, math.distance(x[pa], x[pb]) / rest);
                    line.Append($"IB3 {label} {F(worst, 3)}; ");
                }
                float ib6 = 0f;
                foreach (int idx in new[] { 0, 3, 7 })
                {
                    var (part, label, _) = Samples[idx];
                    var cs = Merged(part, out _);
                    var jump = M("jump", 5f);
                    ib6 = math.max(ib6, JumpOvershoot(cs, RunB(cs, jump, 2.5f, Prm(v)), jump, 0.5f));
                }
                line.Append($"IB6 with the carry rule worst {F(ib6, 4)}");
                Info(line.ToString());
            }
        });
    }
}
