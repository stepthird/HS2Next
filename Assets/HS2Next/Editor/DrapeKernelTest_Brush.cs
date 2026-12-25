// DrapeKernelTest, the brushes on synthetic fixtures: DM7 (the falloff), DM8 (push out and in along a box field), DM9 (smooth
// and restore against a double hand computation), DM10 (front only: two layers and a field in front).
using System;
using System.Collections.Generic;
using System.Linq;
using HS2Next.ClothKernel;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

public static partial class DrapeKernelTest
{
    static void Headless_B_Brush()
    {
        Group("DM7", "the brush falloff: smoothstep 1, 0.5, 0 at 0, r/2, r; 0 outside; the hard sphere", DM7);
        Group("DM8", "push out to the contact distance and on by the amount; push in down to -0.3", DM8);
        Group("DM9", "smooth by lambda times the Laplacian; restore half the way to the source", DM9);
        Group("DM10", "front only: the back layer and what a negative field hides are left out", DM10);
    }

    // ------------------------------------------------------------ DM7

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct FalloffJob : IJob
    {
        [ReadOnly] public NativeArray<float> D;
        public float R;
        public NativeArray<float> Smooth, Hard;
        public void Execute()
        {
            for (int i = 0; i < D.Length; i++) { Smooth[i] = ClothBrush.Falloff(D[i], R); Hard[i] = ClothBrush.HardFalloff(D[i], R); }
        }
    }

    static void DM7()
    {
        const float r = 0.4f;
        var ds = new[] { 0f, r / 2f, r, 1.5f * r, 0.999f * r, 0.25f * r };
        var d = new NativeArray<float>(ds, Allocator.TempJob);
        var sm = new NativeArray<float>(ds.Length, Allocator.TempJob);
        var hd = new NativeArray<float>(ds.Length, Allocator.TempJob);
        try
        {
            new FalloffJob { D = d, R = r, Smooth = sm, Hard = hd }.Run();
            Check("smoothstep: 1 at 0, 0.5 at r/2, 0 at r, 0 outside (in a Burst job)", sm[0] == 1f && sm[1] == 0.5f && sm[2] == 0f && sm[3] == 0f && sm[4] > 0f && sm[4] < 1e-4f,
                  string.Join(", ", ds.Select((x, i) => $"d {G(x)}: {G(sm[i])}")));
            Check("hard sphere: 1 inside, 0 at and beyond r", hd[0] == 1f && hd[1] == 1f && hd[4] == 1f && hd[5] == 1f && hd[2] == 0f && hd[3] == 0f,
                  string.Join(", ", ds.Select((x, i) => $"d {G(x)}: {G(hd[i])}")));
        }
        finally { d.Dispose(); sm.Dispose(); hd.Dispose(); }
        // the brush weights of a sheet against 7.1's grab weights (the same falloff; a report, not a check)
        var (v, idx) = Sheet(11, 11, 0.05f, new float3(-0.25f, 0f, -0.25f), new float3(1, 0, 0), new float3(0, 0, 1));
        using (var sim = SimOf(v, idx, 100f))
        using (var w = new NativeArray<float>(sim.State.Count, Allocator.TempJob))
        {
            int centre = sim.Graph.RenderToParticle[5 * 11 + 5];
            int n = ClothBrush.Weights(sim.State.X, sim.State.X[centre], 0.2f, false, default, w);
            sim.Grabs.Add(1, sim.State, centre, 0.2f);
            double maxDiff = 0; int same = 0;
            for (int k = sim.Grabs.Start[0]; k < sim.Grabs.Start[1]; k++)
            {
                int i = sim.Grabs.Particle[k];
                double diff = Math.Abs(sim.Grabs.Weight[k] - w[i]);
                maxDiff = Math.Max(maxDiff, diff);
                if (math.asint(sim.Grabs.Weight[k]) == math.asint(w[i])) same++;
            }
            Info($"brush weights on a sheet against 7.1's grab weights (radius 0.2): {n} particles weighted, the grab took {sim.Grabs.Start[1]}; bit-equal {same}, largest difference {E(maxDiff)}");
            Info($"a drag's grab compliance by strength: 1 -> {G(ClothEditSolve.GrabCompliance(1f))}, 0.8 -> {G(ClothEditSolve.GrabCompliance(0.8f))}, 0 -> {G(ClothEditSolve.GrabCompliance(0f))}");
        }
    }

    // ------------------------------------------------------------ DM8

    static void DM8()
    {
        var box = BoxMesh(float3.zero, new float3(1f, 1f, 1f), 8);
        using (var field = FieldOf(box, 0.05f))
        {
            // a 3 x 3 patch on the box's +x face (the field reads 0 there), spacing 0.05
            var (v, idx) = Sheet(3, 3, 0.05f, new float3(1f, -0.05f, -0.05f), new float3(0, 1, 0), new float3(0, 0, 1));
            using (var sim = SimOf(v, idx, 100f))
            using (var w = new NativeArray<float>(sim.State.Count, Allocator.TempJob))
            {
                var s = sim.State;
                var desc = field.Desc();
                float contact = ClothParams.Defaults.SkinOffset + ClothParams.Defaults.Thickness / 2f;
                int p = sim.Graph.RenderToParticle[4];
                float d0 = FieldAt(field, s.X[p]);
                // a frozen particle of the patch is never moved
                int fz = sim.Graph.RenderToParticle[1];
                s.Freeze(fz);
                float3 fzAt = s.X[fz];
                const float amount = 0.001f;   // DM8's fixture (the command's default amount before the 7.2 trial's 0.005)
                var outs = new List<(int k, double d, double x)>();
                bool frozenStill = true;
                for (int k = 1; k <= 5; k++)
                {
                    // a command point: the brush centre at the particle (w = 1), strength 1
                    ClothBrush.Weights(s.X, s.X[p], 0.1f, false, default, w);
                    ClothBrush.Push(s, desc, w, 1f, amount, true, contact, ClothBrush.PushFloor);
                    outs.Add((k, FieldAt(field, s.X[p]), s.X[p].x - 1.0));
                    frozenStill &= BitEqual(s.X[fz], fzAt);
                }
                double worst = outs.Max(o => Math.Abs(o.d - (contact + o.k * amount)));
                double worstX = outs.Max(o => Math.Abs(o.x - (contact + o.k * amount)));
                Check("push out: after point k the particle reads contact + k amount (w = s = 1; the snap to the contact distance, then the step; <= 1e-5; present: the start is inside the contact distance)",
                      worst <= 1e-5 && worstX <= 1e-5 && d0 < contact,
                      $"start {G(d0)} (contact {G(contact)}); " + string.Join(", ", outs.Select(o => $"{o.k}: {G(o.d)}")) + $"; worst {E(worst)} (position {E(worstX)})");
                // push in: 0.1 a point, down to the floor
                var ins = new List<double>();
                for (int k = 0; k < 7; k++)
                {
                    ClothBrush.Weights(s.X, s.X[p], 0.2f, false, default, w);
                    ClothBrush.Push(s, desc, w, 1f, 0.1f, false, contact, ClothBrush.PushFloor);
                    ins.Add(FieldAt(field, s.X[p]));
                    frozenStill &= BitEqual(s.X[fz], fzAt);
                }
                double last = ins[ins.Count - 1];
                bool monotone = true;
                for (int k = 1; k < ins.Count; k++) monotone &= ins[k] <= ins[k - 1] + 1e-7;
                Check("push in stops at d = -0.3 (within 1e-5, never below)", Math.Abs(last + 0.3) <= 1e-5 && ins.Min() >= -0.3 - 1e-5 && monotone,
                      string.Join(", ", ins.Select(x => G(x))));
                Check("a frozen particle is never moved by a push", frozenStill && s.IsFrozen(fz), $"frozen {s.IsFrozen(fz)}, bit-equal {frozenStill}");
            }
        }
    }

    // ------------------------------------------------------------ DM9

    static void DM9()
    {
        const int n = 11;
        var (v, idx) = Sheet(n, n, 0.05f, new float3(-0.25f, 0f, -0.25f), new float3(1, 0, 0), new float3(0, 0, 1));
        using (var sim = SimOf(v, idx, 100f))
        using (var w = new NativeArray<float>(sim.State.Count, Allocator.TempJob))
        using (var source = new NativeArray<float3>(sim.State.X, Allocator.TempJob))
        {
            var s = sim.State;
            var g = sim.Graph;
            int bump = g.RenderToParticle[(n / 2) * n + n / 2];
            s.X[bump] += new float3(0f, 0.1f, 0f);
            float bumpHeight = s.X[bump].y;
            // a frozen neighbour of the bump is never moved
            int fz = g.Ring[g.RingStart[bump]];
            s.Freeze(fz);
            float3 fzAt = s.X[fz];
            // smooth: one point at the bump, radius 0.2, strength 1, a command point's 1/60 s
            var before = s.X.ToArray();
            int weighted = ClothBrush.Weights(s.X, s.X[bump], 0.2f, false, default, w);
            int moved = ClothBrush.Smooth(g, s, w, 1f, ClothBrush.CommandDt);
            double rate = Math.Min(1.0, 10.0 * ClothBrush.CommandDt);
            double worst = 0, bumpErr = 0;
            int checkedN = 0;
            for (int i = 0; i < s.Count; i++)
            {
                if (!(w[i] > 0f) || i == fz) continue;
                double3 sum = 0;
                int a = g.RingStart[i], b = g.RingStart[i + 1];
                for (int k = a; k < b; k++) sum += D(before[g.Ring[k]]);
                double3 x = D(before[i]);
                double3 lap = sum / (b - a) - x;
                double lambda = (double)w[i] * 1.0 * rate;
                double err = math.length(D(s.X[i]) - (x + lambda * lap));
                worst = Math.Max(worst, err);
                if (i == bump) bumpErr = err;
                checkedN++;
            }
            Check("smooth moves every weighted particle by lambda x its Laplacian (Jacobi, double hand computation, <= 1e-6; present: the bump > 0.05)",
                  worst <= 1e-6 && bumpErr <= 1e-6 && bumpHeight > 0.05f && moved == checkedN,
                  $"weighted {weighted}, moved {moved}, checked {checkedN}; the bump {G(bumpHeight)} -> {G(s.X[bump].y)}; worst {E(worst)} (the bump {E(bumpErr)})");
            // restore: from the smoothed state, rate 1 (dt 0.1): half the way to the source times w s
            var before2 = s.X.ToArray();
            ClothBrush.Weights(s.X, s.X[bump], 0.2f, false, default, w);
            int restored = ClothBrush.Restore(s, source, w, 1f, 0.1f);
            double worst2 = 0; int n2 = 0;
            for (int i = 0; i < s.Count; i++)
            {
                if (!(w[i] > 0f) || i == fz) continue;
                double3 x = D(before2[i]);
                double3 want = x + 0.5 * w[i] * 1.0 * (D(source[i]) - x);
                worst2 = Math.Max(worst2, math.length(D(s.X[i]) - want));
                n2++;
            }
            double bumpShare = (before2[bump].y - s.X[bump].y) / (before2[bump].y - source[bump].y);
            Check("restore moves 0.5 x w x s of the way to the source (rate 1; double hand computation, <= 1e-6)", worst2 <= 1e-6 && restored == n2 && Math.Abs(bumpShare - 0.5 * w[bump]) <= 1e-5,
                  $"restored {restored}; the bump went {G(bumpShare)} of the way (w {G(w[bump])}); worst {E(worst2)}");
            Check("a frozen particle is never moved by smooth or restore", BitEqual(s.X[fz], fzAt) && s.IsFrozen(fz), $"frozen {s.IsFrozen(fz)}");
        }
    }

    // ------------------------------------------------------------ DM10

    static void DM10()
    {
        // two parallel sheets 0.1 apart (front z = 0, back z = 0.1), the eye at z = -5
        const int n = 11;
        var (fv, fi) = Sheet(n, n, 0.05f, new float3(-0.25f, -0.25f, 0f), new float3(1, 0, 0), new float3(0, 1, 0));
        var (bv, bi) = Sheet(n, n, 0.05f, new float3(-0.25f, -0.25f, 0.1f), new float3(1, 0, 0), new float3(0, 1, 0));
        var v = fv.Concat(bv).ToList();
        var idx = fi.Concat(bi.Select(i => i + fv.Count)).ToList();
        float3 eye = new float3(0f, 0f, -5f), centre = float3.zero;
        const float r = 0.31f;
        using (var sim = SimOf(v, idx, 100f))
        using (var w = new NativeArray<float>(sim.State.Count, Allocator.TempJob))
        {
            var cache = new NativeArray<byte>(sim.State.Count, Allocator.TempJob);
            try
            {
            var s = sim.State;
            var front = new List<int>(); var back = new List<int>();
            for (int i = 0; i < s.Count; i++)
            {
                if (!(math.distance(s.X[i], centre) < r)) continue;
                if (s.X[i].z < 0.05f) front.Add(i); else back.Add(i);
            }
            // (a) triangles only
            int judged = ClothBrush.FrontOnly(sim.Graph, s.X, null, eye, centre, r, cache);
            int frontSeen = front.Count(i => cache[i] == ClothBrush.Visible), backHidden = back.Count(i => cache[i] == ClothBrush.Hidden);
            int outside = Enumerable.Range(0, s.Count).Count(i => !front.Contains(i) && !back.Contains(i) && cache[i] != ClothBrush.Unknown);
            Check("the back layer's particles within r are left out, the front's are in (present: each layer has >= 10 particles in r)",
                  frontSeen == front.Count && backHidden == back.Count && front.Count >= 10 && back.Count >= 10 && judged == front.Count + back.Count && outside == 0,
                  $"front {front.Count} in r, seen {frontSeen}; back {back.Count} in r, hidden {backHidden}; judged {judged}; judged outside r {outside}");
            int withCache = ClothBrush.Weights(s.X, centre, r, false, cache, w);
            int without = ClothBrush.Weights(s.X, centre, r, false, default, w);
            Check("with front only off both layers are in", without == front.Count + back.Count && withCache == front.Count, $"weighted without front only {without}, with {withCache}");
            // (b) a box field between the eye and the front sheet's right part: x 0.12 to 0.72, z -1.3 to -0.7
            var box = BoxMesh(new float3(0.42f, 0f, -1f), new float3(0.3f, 1f, 0.3f), 8);
            using (var field = FieldOf(box, 0.05f))
            using (var col = new ClothCollision())
            {
                col.AddField(field, float4x4.identity);
                for (int i = 0; i < cache.Length; i++) cache[i] = ClothBrush.Unknown;
                ClothBrush.FrontOnly(sim.Graph, s.X, col, eye, centre, r, cache);
                var behind = front.Where(i => s.X[i].x >= 0.199f).ToList();
                var clear = front.Where(i => s.X[i].x <= 0.151f).ToList();
                int behindHidden = behind.Count(i => cache[i] == ClothBrush.Hidden), clearSeen = clear.Count(i => cache[i] == ClothBrush.Visible);
                int backHidden2 = back.Count(i => cache[i] == ClothBrush.Hidden);
                Check("a particle behind a negative field is left out (the front sheet's x >= 0.2 behind the box; x <= 0.15 clear of it)",
                      behind.Count >= 1 && behindHidden == behind.Count && clearSeen == clear.Count && backHidden2 == back.Count,
                      $"behind {behind.Count}, hidden {behindHidden}; clear {clear.Count}, seen {clearSeen}; back hidden {backHidden2} of {back.Count}");
            }
            }
            finally { cache.Dispose(); }
        }
    }
}
