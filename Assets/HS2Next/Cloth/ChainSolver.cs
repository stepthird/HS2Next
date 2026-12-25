// (7.4) The chain solve: a part's DynamicBone chains as one particle set (parents before children,
// each chain's particles contiguous from its root), stepped in XPBD substeps of one iteration (Macklin, Mueller, Chentanez 2016;
// Macklin et al. 2019). Per frame of k substeps: the rest offsets q_i = R_j^-1 (a_i - a_j) and lengths l_i = |a_i - a_j| from the
// animated pose; the carry rule (a chain root moving more than jumpDistance x max(1, k/n) or turning more than 45 deg x max(1, k/n)
// carries its chain rigidly); then per substep (u = (s + 1)/k; anchors a(u) = lerp(a0, a, u), frames R(u) = slerp(R0, R, u)):
//   1 predict: the world-motion share mu_i of the owner's move carried by x and p; v = v D_i + (f_i F_chain + sag + wind) h; x += v h;
//     roots at a(u)
//   2 per particle, parents first: ChainTarget (x toward t_i = x_j + R_j(u) q_i, XPBD compliance 1/k_i, the parent unmoved), ChainCone
//     (|x - t| <= rho_i = 2 l_i sin(theta_i / 2), a projection; Mueller et al. 2007), ChainLength (x at l_i from x_j along their line,
//     the parent unmoved; Mueller, Kim, Chentanez 2012's one-sided length); l_i under 1e-4 or under the particle's radius: x on t (a
//     segment shorter than its contact distance cannot collide meaningfully: it rides on its parent's target, the lead's ruling of
//     2026-11-17 17:3x; it takes no contacts of a kind whose distance exceeds its rest length - the garments' max(r + gap, deep), the
//     body field's, item fields', shapes' and the floor's r)
//   3 ChainLateral: neighbour pairs outside (1 +- band) x their animated distance, projected pair by pair in the pairs' fixed order
//     (Gauss-Seidel; the instance is one job, so the order is the same for any worker count), each correction shared equally
//   4 contacts, last: the skinned body fields, item fields, the garments (one-sided), the shapes (an Inside shape keeps a particle in),
//     the floor; friction (Macklin et al. 2014); an inelastic depenetration (the lead's ruling of 2026-11-17 18:3x): of a push, the part
//     the substep caused - the particle's own approach plus the collider's normal move - becomes velocity; the rest (a penetration the
//     substep found, as after a reset with the animated pose inside the body) moves the substep's start p too and adds none
//   5 v = (x - p) / h minus the follow-the-leader term s d_child / h (Mueller, Kim, Chentanez 2012; s = 0.5, the lead's ruling of
//     2026-11-17 21:0x: the one-sided length's projection otherwise pumps energy toward the tip), the speed limit relative to the
//     animated motion; the instance's sleep
// The frame's output (XOut, what the bone port reads): the particles with exact rest lengths (ChainLengthPass.Exact, the lead's ruling of
// 2026-11-18 00:5x): parents first, each child at its parent's output + l along its X direction, then rounds of the contacts (with the
// segment's midpoint against the body fields) and the re-normalisation to l, a turn about the parent, so the port's rotations draw XOut
// exactly; the simulated state is untouched, so the solve does not depend on how the substeps fall into frames (the lead's rulings of
// 2026-11-17 15:5x and 16:1x on ChainBench IM5v; OutputTwice, the K3-K9 output, is kept as a control).
// The values: the HS2 chain's (damping d, elasticity e) mapped by the exact fit of the n-substep map (ChainFit.Substep: per substep
// mu^2 - beta (1 + D) mu + beta D = 0 with beta = a~/(1 + a~), D = e^(-c h); mu = lambda^(1/n) of the HS2 per-step roots, so the
// 60-Hz step has the HS2 chain's eigenvalues for any n; the lead's ruling of 2026-11-17 13:29), the force factor f = k (1 - e)/e
// with the damping applied before the force (the HS2 still offset F (1 - e)/e exact), the movable angle theta = 2 asin(1 - s').
// One job per instance in index order; the arithmetic is FloatMode.Strict; no hidden state: the same inputs give the same bits.
using System;
using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary> The response fit: the HS2 chain's per-step response of one particle (x' = x + (1 - d)(x - p), x_new = (1 - e) x' toward
    /// the target: lambda^2 - (1 - e)(2 - d) lambda + (1 - e)(1 - d) = 0) mapped to a compliance and a per-substep damping.</summary>
    public static class ChainFit
    {
        /// <summary>
        /// The exact fit of the n-substep map (the product mapping): beta (the kept share of a target projection, 1/(1 + a~), a~ = alpha/h^2)
        /// and D (the per-substep velocity factor) such that n substeps of v = v D, x += v h, x = t + beta (x - t) have the eigenvalues of
        /// HS2's step. Edges: e not above 0: no target (alpha = -1), D = (1 - d)^(1/n); e at or above 0.999: a hard target (alpha 0);
        /// d at or above 0.999: D = 0 and beta = (1 - e)^(1/n). alpha = a~ h^2 (h = dt / n); k = 1/alpha (0 without a target or hard).
        /// </summary>
        public static void Substep(double d, double e, int n, double dt, out double alpha, out double damp)
        {
            d = math.clamp(d, 0.0, 1.0); e = math.clamp(e, 0.0, 1.0);
            n = math.max(1, n);
            double h = dt / n;
            double inv = 1.0 / n;
            if (e <= 0.0)
            {
                alpha = -1.0;
                damp = d >= 0.999 ? 0.0 : math.pow(1.0 - d, inv);
                return;
            }
            if (e >= 0.999)
            {
                alpha = 0.0;
                damp = d >= 0.999 ? 0.0 : math.pow(1.0 - d, inv);
                return;
            }
            double beta;
            if (d >= 0.999)
            {
                damp = 0.0;
                beta = math.pow(1.0 - e, inv);
            }
            else
            {
                double a = (1.0 - e) * (2.0 - d), b = (1.0 - e) * (1.0 - d);
                double disc = a * a - 4.0 * b;
                double S, P;
                if (disc < 0.0)
                {
                    double r = math.sqrt(b), th = math.acos(math.clamp(a / (2.0 * r), -1.0, 1.0));
                    double rn = math.pow(r, inv);
                    S = 2.0 * rn * math.cos(th * inv);
                    P = rn * rn;
                }
                else
                {
                    double sq = math.sqrt(disc);
                    double l1 = 0.5 * (a + sq), l2 = 0.5 * (a - sq);
                    double m1 = math.pow(l1, inv), m2 = l2 > 0.0 ? math.pow(l2, inv) : 0.0;
                    S = m1 + m2; P = m1 * m2;
                }
                beta = S - P;
                damp = beta > 0.0 ? P / beta : 0.0;
            }
            beta = math.clamp(beta, 0.0, 1.0 - 1e-12);
            alpha = beta / (1.0 - beta) * h * h;
        }

        /// <summary>The spec's continuous fit (IM1's reported column and control): the continuous spring and damper whose exact
        /// 60-Hz step has HS2's eigenvalues, s = ln(lambda) / dt, k = s1 s2, c = -(s1 + s2); alpha = 1/k, D = e^(-c h).</summary>
        public static void Continuous(double d, double e, int n, double dt, out double alpha, out double damp)
        {
            d = math.clamp(d, 0.0, 1.0); e = math.clamp(e, 0.0, 1.0);
            double h = dt / math.max(1, n);
            if (e <= 0.0) { alpha = -1.0; damp = d >= 0.999 ? 0.0 : math.exp(math.log(1.0 - d) / dt * h); return; }
            if (e >= 0.999 || d >= 0.999) { Substep(d, e, n, dt, out alpha, out damp); return; }   // the edges as the product's
            double a = (1.0 - e) * (2.0 - d), b = (1.0 - e) * (1.0 - d);
            double disc = a * a - 4.0 * b;
            double k, c;
            if (disc < 0.0)
            {
                double r = math.sqrt(b), th = math.acos(math.clamp(a / (2.0 * r), -1.0, 1.0));
                double sre = math.log(r) / dt, sim = th / dt;
                k = sre * sre + sim * sim; c = -2.0 * sre;
            }
            else
            {
                double sq = math.sqrt(disc);
                double s1 = math.log(0.5 * (a + sq)) / dt, s2 = math.log(math.max(0.5 * (a - sq), 1e-300)) / dt;
                k = s1 * s2; c = -(s1 + s2);
            }
            alpha = 1.0 / k;
            damp = math.exp(-c * h);
        }

        /// <summary>The eigenvalues (as complex numbers x + iy) of n substeps of v = v D, x += v h, x = t + beta (x - t) on one particle,
        /// beta = 1/(1 + alpha/h^2) (alpha below 0: beta = 1, no target).</summary>
        public static void StepEigen(double alpha, double damp, int n, double dt, out double2 l1, out double2 l2)
        {
            double h = dt / math.max(1, n);
            double beta = alpha < 0.0 ? 1.0 : alpha == 0.0 ? 0.0 : (alpha / (h * h)) / (1.0 + alpha / (h * h));
            // per substep: mu^2 - beta (1 + D) mu + beta D = 0
            double S = beta * (1.0 + damp), P = beta * damp;
            double disc = S * S - 4.0 * P;
            double2 m1, m2;
            if (disc < 0.0) { double im = math.sqrt(-disc) * 0.5; m1 = new double2(S * 0.5, im); m2 = new double2(S * 0.5, -im); }
            else { double sq = math.sqrt(disc); m1 = new double2(0.5 * (S + sq), 0.0); m2 = new double2(0.5 * (S - sq), 0.0); }
            l1 = CPow(m1, math.max(1, n)); l2 = CPow(m2, math.max(1, n));
        }

        /// <summary>HS2's per-step eigenvalues of (d, e) as complex numbers.</summary>
        public static void Hs2Eigen(double d, double e, out double2 l1, out double2 l2)
        {
            double a = (1.0 - e) * (2.0 - d), b = (1.0 - e) * (1.0 - d);
            double disc = a * a - 4.0 * b;
            if (disc < 0.0) { double im = math.sqrt(-disc) * 0.5; l1 = new double2(a * 0.5, im); l2 = new double2(a * 0.5, -im); }
            else { double sq = math.sqrt(disc); l1 = new double2(0.5 * (a + sq), 0.0); l2 = new double2(0.5 * (a - sq), 0.0); }
        }

        static double2 CPow(double2 z, int n)
        {
            double2 r = new double2(1.0, 0.0);
            for (int i = 0; i < n; i++) r = new double2(r.x * z.x - r.y * z.y, r.x * z.y + r.y * z.x);
            return r;
        }
    }

    /// <summary> The best-fit rotation of a branching bone (Kabsch 1976 in Horn's 1987 quaternion form).</summary>
    public static class ChainMath
    {
        /// <summary>
        /// The rotation R* minimising sum_c w_c |R* cur_c - want_c|^2: the eigenvector of the largest eigenvalue of Horn's symmetric 4 x 4
        /// matrix of S = sum_c w_c cur_c want_c^T, found by cyclic Jacobi rotations in double (12 sweeps, fixed order: deterministic, no
        /// library); its sign is the one nearer <paramref name="start"/> (the first child's single turn). Sixteen power iterations from the
        /// start (the draft) left residuals up to 1.24 on random cases where the top eigenvalues are close; the Jacobi form is exact.
        /// </summary>
        public static quaternion BestFit(NativeArray<float3> cur, NativeArray<float3> want, NativeArray<float> w, int count, quaternion start)
        {
            double Sxx = 0, Sxy = 0, Sxz = 0, Syx = 0, Syy = 0, Syz = 0, Szx = 0, Szy = 0, Szz = 0;
            for (int c = 0; c < count; c++)
            {
                double3 a = cur[c], b = want[c];
                double wc = w[c];
                Sxx += wc * a.x * b.x; Sxy += wc * a.x * b.y; Sxz += wc * a.x * b.z;
                Syx += wc * a.y * b.x; Syy += wc * a.y * b.y; Syz += wc * a.y * b.z;
                Szx += wc * a.z * b.x; Szy += wc * a.z * b.y; Szz += wc * a.z * b.z;
            }
            // Horn's N (symmetric), rows (w, x, y, z)
            var N = new double4x4(
                new double4(Sxx + Syy + Szz, Syz - Szy, Szx - Sxz, Sxy - Syx),
                new double4(Syz - Szy, Sxx - Syy - Szz, Sxy + Syx, Szx + Sxz),
                new double4(Szx - Sxz, Sxy + Syx, -Sxx + Syy - Szz, Syz + Szy),
                new double4(Sxy - Syx, Szx + Sxz, Syz + Szy, -Sxx - Syy + Szz));
            double4x4 Vm = double4x4.identity;
            for (int sweep = 0; sweep < 12; sweep++)
            {
                double off = 0;
                for (int p = 0; p < 3; p++) for (int q = p + 1; q < 4; q++) off += N[q][p] * N[q][p];
                if (off < 1e-60) break;
                for (int p = 0; p < 3; p++)
                    for (int q = p + 1; q < 4; q++)
                    {
                        double apq = N[q][p];
                        if (math.abs(apq) < 1e-300) continue;
                        double app = N[p][p], aqq = N[q][q];
                        double theta = (aqq - app) / (2.0 * apq);
                        double t = (theta >= 0 ? 1.0 : -1.0) / (math.abs(theta) + math.sqrt(theta * theta + 1.0));
                        double cs = 1.0 / math.sqrt(t * t + 1.0), sn = t * cs;
                        // N <- J^T N J with J the rotation in the (p, q) plane (columns p and q)
                        for (int k = 0; k < 4; k++)
                        {
                            double nkp = N[p][k], nkq = N[q][k];   // column-major: N[col][row]; rows k of columns p, q
                            N[p][k] = cs * nkp - sn * nkq;
                            N[q][k] = sn * nkp + cs * nkq;
                        }
                        for (int k = 0; k < 4; k++)
                        {
                            double npk = N[k][p], nqk = N[k][q];
                            N[k][p] = cs * npk - sn * nqk;
                            N[k][q] = sn * npk + cs * nqk;
                        }
                        for (int k = 0; k < 4; k++)
                        {
                            double vkp = Vm[p][k], vkq = Vm[q][k];
                            Vm[p][k] = cs * vkp - sn * vkq;
                            Vm[q][k] = sn * vkp + cs * vkq;
                        }
                    }
            }
            int best = 0;
            for (int k = 1; k < 4; k++) if (N[k][k] > N[best][best]) best = k;
            double4 v = Vm[best];   // the eigenvector: column best of V
            double4 s0 = new double4(start.value.w, start.value.x, start.value.y, start.value.z);
            if (math.dot(v, s0) < 0) v = -v;
            double l = math.length(v);
            if (!(l > 1e-300)) return start;
            v /= l;
            return new quaternion((float)v.y, (float)v.z, (float)v.w, (float)v.x);
        }
    }

    /// <summary>One part's chain particles and their state. Particles: parents before children, each chain's particles contiguous
    /// from its root (a particle with parent -1); the runtime writes the frame's inputs (A, Rot, Owner) before every step.
    /// Built on a <see cref="ClothState"/> (<see cref="Cloth"/>) when one is given: X, P, V, the animated positions A (its Anchor; its AnchorOut
    /// kept equal) and its Flags (a root Pinned) are that state's arrays, not copies, so 7.1's readers of a chain's ClothState see the chain.</summary>
    public sealed class ChainState : IDisposable
    {
        public const int MaxFields = 4;
        /// <summary>The garment triangles a particle tests in a frame's substeps (the nearest when more come within its reach).</summary>
        public const int MaxGarmentCandidates = 48;
        public readonly int Count, ChainCount;
        /// <summary>The cloth state the particles live in (null when the chain state owns its arrays).</summary>
        public readonly ClothState Cloth;
        readonly bool ownsCore;

        // topology
        public NativeArray<int> Parent, ChainOf, ChainStart;
        // the frame's inputs (the runtime writes them)
        /// <summary>The animated positions at the frame's end (bones as the pose sources left them; tips at their offsets).</summary>
        public NativeArray<float3> A;
        /// <summary>The animated world rotations at the frame's end of the particles' transforms (a tip: any; it has no child).</summary>
        public NativeArray<quaternion> Rot;
        /// <summary>Per chain: its owner's position at the frame's end (the world-motion share's object).</summary>
        public NativeArray<float3> Owner;
        public NativeArray<ChainParams> Params;
        public NativeArray<ChainRootValues> Roots;
        public NativeList<int2> Pairs;
        // the state
        public NativeArray<float3> X, P, V, A0, Owner0, Q, Tgt, Turb, Accum, XF;
        /// <summary>The frame's output, what the bone port reads: X with one more length pass and the contacts (ChainLengthPass.Output), else
        /// a copy of X; written at the end of every stepped frame and by <see cref="Reset"/>.</summary>
        public NativeArray<float3> XOut;
        public NativeArray<quaternion> Rot0;
        public NativeArray<float> Len;
        public NativeArray<int> AccumCount;
        // derived values (the step prepares them when the values or the substeps change)
        public NativeArray<float> Pull, Damp, FScale, RhoF, Mu, Radius;
        /// <summary>Per particle and skinned field (MaxFields a particle): the node its last query fell in, or -1; and the query's cache of its
        /// last blended inverse within a frame.</summary>
        public NativeArray<int> FieldNode;
        public NativeArray<SkinnedQueryCache> FieldCache;
        /// <summary>Per particle, the last substep: <see cref="FlagInsideGarment"/> left inside a garment (it began the substep more than the
        /// deep limit inside), <see cref="FlagContact"/> in contact.</summary>
        public NativeArray<byte> ChainFlags;
        /// <summary>The cloth flags (the <see cref="Cloth"/> state's when given): a root <see cref="ClothFlags.Pinned"/>; the solve reads none.</summary>
        public NativeArray<byte> Flags;
        /// <summary>a' (the <see cref="Cloth"/> state's AnchorOut when given): kept equal to A.</summary>
        public NativeArray<float3> AnchorOut;
        public NativeArray<float3> ChainForce;
        public NativeArray<byte> Carried;
        /// <summary>Per particle the frame's garment candidates (MaxGarmentCandidates a particle), their sphere distances and count.</summary>
        public NativeArray<int> GCand, GCandN;
        public NativeArray<float> GCandD;
        /// <summary>Per particle the smallest of its frame's candidate sphere distances (GCandD; the substeps' triangle-inequality skip, K7).</summary>
        public NativeArray<float> GCandMin;
        /// <summary>[0] the substeps the values were prepared for (0: not), [1] values changed, [2] substep counter, [3] asleep, [4] calm
        /// substeps, [5] carries so far, [6] chains carried in the last frame, [7] contacts in the last substep, [8] particles left inside a
        /// garment in the last substep, [9] a wake asked, [10] frames stepped, [11] the test trace's records, [12] the first stepped frame
        /// after a reset is still to come (its colliders count as unmoved); with ChainSettings.CountGarment the last frame's garment candidates:
        /// [13] tested in the substeps' contacts, [14] failing the sphere test, [15] skippable by the triangle inequality.</summary>
        public NativeArray<int> Ints;
        /// <summary>Per particle the length projection's correction this substep (ChainSettings.FtlDamping).</summary>
        public NativeArray<float3> LenCorr;
        /// <summary>The test trace of ChainSettings.TraceParticle1 (xyz, w a tag: 1000 x frame-local substep + stage), Ints[11] records; one
        /// record of room until <see cref="EnableTrace"/>.</summary>
        public NativeArray<float4> Trace;
        /// <summary>Per trace record the particle (ChainSettings.TraceAll); a scratch of positions for the trace's stage moves.</summary>
        public NativeArray<int> TraceWho;
        public NativeArray<float3> TraceX;

        /// <summary>Room for the test trace (tests; not while a step runs).</summary>
        public void EnableTrace(int capacity = 1024)
        {
            if (Trace.Length >= capacity) return;
            Trace.Dispose(); TraceWho.Dispose(); TraceX.Dispose();
            Trace = new NativeArray<float4>(capacity, Allocator.Persistent);
            TraceWho = new NativeArray<int>(capacity, Allocator.Persistent);
            TraceX = new NativeArray<float3>(Count, Allocator.Persistent);
        }
        /// <summary>[0] the largest particle move of the last frame, [1] the largest residual stretch (|x_i - x_j| / l_i - 1) at its end,
        /// [2] the same of the output (XOut).</summary>
        public NativeArray<float> Stats;

        public const byte FlagInsideGarment = 1, FlagContact = 2;

        /// <summary>A state of particles whose parents are <paramref name="parent"/> (-1 for a chain's root; a parent before its child); a chain
        /// is a root and the particles after it up to the next root.</summary>
        public ChainState(IList<int> parent, ClothState cloth = null)
        {
            Count = parent.Count;
            if (cloth != null && cloth.Count != Count) throw new ArgumentException($"the cloth state has {cloth.Count} particles, the chains {Count}");
            Cloth = cloth;
            ownsCore = cloth == null;
            int chains = 0;
            for (int i = 0; i < Count; i++)
            {
                int p = parent[i];
                if (p >= i) throw new ArgumentException($"particle {i}: its parent {p} must come before it");
                if (p < 0) chains++;
                else if (i > 0 && chains == 0) throw new ArgumentException("the first particle must be a root");
            }
            if (Count > 0 && parent[0] >= 0) throw new ArgumentException("the first particle must be a root");
            ChainCount = chains;
            var al = Allocator.Persistent;
            Parent = new NativeArray<int>(Count, al); ChainOf = new NativeArray<int>(Count, al); ChainStart = new NativeArray<int>(chains + 1, al);
            int c = -1;
            for (int i = 0; i < Count; i++)
            {
                Parent[i] = parent[i];
                if (parent[i] < 0) { c++; ChainStart[c] = i; }
                else if (parent[i] < ChainStart[c]) throw new ArgumentException($"particle {i}: its parent {parent[i]} is in another chain");
                ChainOf[i] = c;
            }
            ChainStart[chains] = Count;
            if (ownsCore)
            {
                A = new NativeArray<float3>(Count, al); X = new NativeArray<float3>(Count, al); P = new NativeArray<float3>(Count, al); V = new NativeArray<float3>(Count, al);
                Flags = new NativeArray<byte>(Count, al); AnchorOut = new NativeArray<float3>(Count, al);
            }
            else { A = cloth.Anchor; X = cloth.X; P = cloth.P; V = cloth.V; Flags = cloth.Flags; AnchorOut = cloth.AnchorOut; }
            for (int i = 0; i < Count; i++) if (Parent[i] < 0) Flags[i] = (byte)(Flags[i] | ClothFlags.Pinned);
            Rot = new NativeArray<quaternion>(Count, al); Owner = new NativeArray<float3>(chains, al);
            Params = new NativeArray<ChainParams>(Count, al); Roots = new NativeArray<ChainRootValues>(chains, al);
            Pairs = new NativeList<int2>(0, al);
            A0 = new NativeArray<float3>(Count, al); Owner0 = new NativeArray<float3>(chains, al); Q = new NativeArray<float3>(Count, al);
            Tgt = new NativeArray<float3>(Count, al); Turb = new NativeArray<float3>(Count, al); Accum = new NativeArray<float3>(Count, al); XF = new NativeArray<float3>(Count, al); XOut = new NativeArray<float3>(Count, al);
            Rot0 = new NativeArray<quaternion>(Count, al); Len = new NativeArray<float>(Count, al); AccumCount = new NativeArray<int>(Count, al);
            Pull = new NativeArray<float>(Count, al); Damp = new NativeArray<float>(Count, al); FScale = new NativeArray<float>(Count, al);
            RhoF = new NativeArray<float>(Count, al); Mu = new NativeArray<float>(Count, al); Radius = new NativeArray<float>(Count, al);
            FieldNode = new NativeArray<int>(Count * MaxFields, al);
            FieldCache = new NativeArray<SkinnedQueryCache>(Count * MaxFields, al);
            ChainFlags = new NativeArray<byte>(Count, al);
            LenCorr = new NativeArray<float3>(Count, al);
            ChainForce = new NativeArray<float3>(chains, al);
            Carried = new NativeArray<byte>(chains, al);
            GCand = new NativeArray<int>(Count * MaxGarmentCandidates, al); GCandD = new NativeArray<float>(Count * MaxGarmentCandidates, al); GCandN = new NativeArray<int>(Count, al);
            GCandMin = new NativeArray<float>(Count, al);
            Ints = new NativeArray<int>(16, al);
            Ints[12] = 1;   // the first stepped frame takes the colliders as unmoved (as after a reset)
            Stats = new NativeArray<float>(4, al);
            Trace = new NativeArray<float4>(1, al);   // the test trace's room: EnableTrace
            TraceWho = new NativeArray<int>(1, al); TraceX = new NativeArray<float3>(1, al);
            for (int i = 0; i < Count; i++) { Rot[i] = quaternion.identity; Rot0[i] = quaternion.identity; Params[i] = ChainParams.Of(0.1f, 0.1f, 0.1f, 0f, 0.05f); }
            for (int k = 0; k < chains; k++) Roots[k] = ChainRootValues.Of(float3.zero, float3.zero, float3.zero, 1f);
            for (int i = 0; i < FieldNode.Length; i++) { FieldNode[i] = -1; FieldCache[i] = SkinnedQueryCache.None; }
            Ints[1] = 1;
        }

        /// <summary>The values changed (<see cref="Params"/> or <see cref="Roots"/>' object scale): the next step maps them again.</summary>
        public void ValuesChanged() => Ints[1] = 1;

        /// <summary>Wakes the instance at its next step (a command, a value change).</summary>
        public void Wake() => Ints[9] = 1;

        public bool Asleep => Ints[3] != 0;
        /// <summary>Chains carried by the carry rule so far, and in the last frame stepped.</summary>
        public int Carries => Ints[5];
        public int CarriedLastFrame => Ints[6];
        /// <summary>Particles left inside a garment in the last substep (ruling 4).</summary>
        public int InsideGarment => Ints[8];
        public int Contacts => Ints[7];

        /// <summary>The chain particle <paramref name="i"/> belongs to, and the range of chain c's particles.</summary>
        public int ChainRange(int c, out int end) { end = ChainStart[c + 1]; return ChainStart[c]; }

        /// <summary>
        /// The neighbour pairs (particle indices of simulated particles): a pair whose rest distance (|A_a - A_b| now: fill A with the start
        /// pose first) is under <paramref name="minRest"/> is dropped (coincident strands move as one). Returns the pairs kept.
        /// </summary>
        public int SetPairs(IEnumerable<int2> pairs, float minRest = 0.02f)
        {
            Pairs.Clear();
            foreach (var p in pairs)
            {
                if (p.x < 0 || p.y < 0 || p.x >= Count || p.y >= Count || p.x == p.y) continue;
                if (math.distance(A[p.x], A[p.y]) < minRest) continue;
                Pairs.Add(p);
            }
            return Pairs.Length;
        }

        /// <summary>The jump reset: every particle at its animated position, no velocity, the frames taken as they stand, the
        /// field nodes forgotten, awake (call after writing A, Rot and Owner).</summary>
        public void Reset()
        {
            for (int i = 0; i < Count; i++) { X[i] = A[i]; XOut[i] = A[i]; P[i] = A[i]; V[i] = float3.zero; A0[i] = A[i]; AnchorOut[i] = A[i]; Rot0[i] = Rot[i]; ChainFlags[i] = 0; Turb[i] = float3.zero; }
            for (int c = 0; c < ChainCount; c++) { Owner0[c] = Owner[c]; Carried[c] = 0; }
            for (int i = 0; i < FieldNode.Length; i++) { FieldNode[i] = -1; FieldCache[i] = SkinnedQueryCache.None; }
            Ints[2] = 0; Ints[3] = 0; Ints[4] = 0; Ints[9] = 0;
            Ints[12] = 1;   // the first stepped frame after a reset takes the colliders as unmoved
        }

        public long Bytes
        {
            get
            {
                // per particle: 9 float3 + 2 quaternion + 8 floats/ints + MaxFields ints + flags + params
                long per = 10 * 12 + 2 * 16 + 8 * 4 + MaxFields * 4 + 1 + UnsafeUtility.SizeOf<ChainParams>() + 4 * 3 + MaxGarmentCandidates * 8 + 4;
                return Count * per + ChainCount * (12 * 3 + 1 + UnsafeUtility.SizeOf<ChainRootValues>() + 4) + Pairs.Length * 8L + 16 * 4 + 4 * 4;
            }
        }

        public void Dispose()
        {
            Parent.Dispose(); ChainOf.Dispose(); ChainStart.Dispose();
            if (ownsCore) { A.Dispose(); X.Dispose(); P.Dispose(); V.Dispose(); Flags.Dispose(); AnchorOut.Dispose(); }
            Rot.Dispose(); Owner.Dispose(); Params.Dispose(); Roots.Dispose(); Pairs.Dispose();
            A0.Dispose(); Owner0.Dispose(); Q.Dispose(); Tgt.Dispose(); Turb.Dispose(); Accum.Dispose(); XF.Dispose(); XOut.Dispose();
            Rot0.Dispose(); Len.Dispose(); AccumCount.Dispose();
            Pull.Dispose(); Damp.Dispose(); FScale.Dispose(); RhoF.Dispose(); Mu.Dispose(); Radius.Dispose();
            FieldNode.Dispose(); FieldCache.Dispose(); ChainFlags.Dispose(); LenCorr.Dispose(); ChainForce.Dispose(); Carried.Dispose(); Ints.Dispose(); Stats.Dispose(); Trace.Dispose(); TraceWho.Dispose(); TraceX.Dispose(); GCand.Dispose(); GCandD.Dispose(); GCandN.Dispose(); GCandMin.Dispose();
        }
    }

    /// <summary>What a character's chains collide with: its skinned body fields, item fields, the garments, shapes (other characters'
    /// fitted shapes, items, accessories' colliders (Outside or Inside), plugin colliders, the fitted shapes until the body field is
    /// baked) and the floor. The runtime fills it each frame (bodies after their skin matrices are set).</summary>
    public sealed class ChainCollision : IDisposable
    {
        public NativeList<SkinnedFieldDesc> Bodies;
        public NativeList<ClothFieldDesc> Fields;
        public NativeList<ClothShape> Shapes;
        /// <summary>Per shape: 1 keeps particles inside it (a DynamicBoneCollider with m_Bound Inside), 0 outside.</summary>
        public NativeList<byte> ShapeInside;
        public ClothFloorDesc Floor;
        public NativeList<float> FloorHeights;
        /// <summary>The garments the chains meet (null: none). The runtime runs its frame (<see cref="GarmentSurface.Schedule"/>) first.</summary>
        public GarmentSurface Garments;
        internal readonly GarmentSurface NoGarments;
        internal readonly ClothWind NoWind;

        public ChainCollision()
        {
            Bodies = new NativeList<SkinnedFieldDesc>(2, Allocator.Persistent);
            Fields = new NativeList<ClothFieldDesc>(2, Allocator.Persistent);
            Shapes = new NativeList<ClothShape>(8, Allocator.Persistent);
            ShapeInside = new NativeList<byte>(8, Allocator.Persistent);
            FloorHeights = new NativeList<float>(1, Allocator.Persistent);
            NoGarments = new GarmentSurface();
            NoWind = new ClothWind();
        }

        /// <summary>Adds a skinned body field (after its <see cref="SkinnedField.SetSkin"/> of the frame; at most <see cref="ChainState.MaxFields"/>).</summary>
        public void AddBody(SkinnedField f)
        {
            if (Bodies.Length >= ChainState.MaxFields) throw new InvalidOperationException("at most " + ChainState.MaxFields + " skinned fields");
            Bodies.Add(f.Desc);
        }

        /// <summary>Adds an item's field placed by <paramref name="fieldToWorld"/> (its previous placement for friction).</summary>
        public void AddField(BodyField f, float4x4 fieldToWorld, float4x4? prev = null)
        {
            var d = f.Desc(fieldToWorld, prev ?? fieldToWorld);
            d.Body = 0;
            Fields.Add(d);
        }

        public void AddShape(ClothShape s, bool inside = false) { Shapes.Add(s); ShapeInside.Add((byte)(inside ? 1 : 0)); }

        public void SetFloor(float2 origin, float cell, int2 dims, float[] heights)
        {
            Floor = new ClothFloorDesc { On = true, Origin = origin, Cell = cell, Dims = dims };
            FloorHeights.Clear();
            foreach (var h in heights) FloorHeights.Add(h);
        }

        public void SetFloorPlane(float y) => SetFloor(new float2(-1e6f, -1e6f), 2e6f, new int2(1, 1), new[] { y });
        public void ClearFloor() { Floor = default; FloorHeights.Clear(); }

        /// <summary>Everything off but the garments' reference.</summary>
        public void Clear() { Bodies.Clear(); Fields.Clear(); Shapes.Clear(); ShapeInside.Clear(); ClearFloor(); }

        public void Dispose()
        {
            Bodies.Dispose(); Fields.Dispose(); Shapes.Dispose(); ShapeInside.Dispose(); FloorHeights.Dispose();
            NoGarments.Dispose(); NoWind.Dispose();
        }
    }

    /// <summary>What one chain step reports.</summary>
    public struct ChainStepStats
    {
        public int Substeps, Carried, Contacts, InsideGarment;
        public bool Asleep;
        public float MaxMove, MaxStretch, MaxStretchOut;
        public double Ms;
    }

    /// <summary>Everything one frame of a chain instance reads and writes, with the per-element functions (one job, index order).</summary>
    public struct ChainSubstep
    {
        public ChainSettings S;
        public int K, N;
        public float H, InvH, TimeEnd, MotionScale;
        // the colliders' motion scale this frame (MotionScale; 0 on the first stepped frame after a reset)
        float colliderScale;
        public bool WindOn;
        public ClothWindValues Wind;
        [ReadOnly] public NativeArray<int> WindPerm;
        [ReadOnly] public NativeArray<ClothWindZone> WindZones;

        [ReadOnly] public NativeArray<int> Parent, ChainOf, ChainStart;
        [ReadOnly] public NativeArray<float3> A, Owner;
        [ReadOnly] public NativeArray<quaternion> Rot;
        [ReadOnly] public NativeArray<ChainParams> Params;
        [ReadOnly] public NativeArray<ChainRootValues> Roots;
        [ReadOnly] public NativeArray<int2> Pairs;
        // the instance's own arrays: in a group job (ChainSolver.ScheduleGroup) index k runs instance k whole, so the parallel-for range
        // restriction is off for them (each array belongs to one instance, written by one index)
        [NativeDisableParallelForRestriction] public NativeArray<float3> X, P, V, A0, Owner0, Q, Tgt, Turb, Accum, ChainForce, XF, XOut;
        [NativeDisableParallelForRestriction] public NativeArray<quaternion> Rot0;
        [NativeDisableParallelForRestriction] public NativeArray<float> Len, Pull, Damp, FScale, RhoF, Mu, Radius, Stats;
        [NativeDisableParallelForRestriction] public NativeArray<int> AccumCount, FieldNode, Ints;
        [NativeDisableParallelForRestriction] public NativeArray<float4> Trace;
        [NativeDisableParallelForRestriction] public NativeArray<int> TraceWho;
        [NativeDisableParallelForRestriction] public NativeArray<float3> TraceX;
        int traceS;
        // the garments' broadphase ran in this frame (the candidates and their distances are from XF): the substeps' skip may use them
        bool gFresh;
        // K9 V4: the output pass is running (its body query retries from the nearest bone's weights when the warm node finds nothing)
        bool outputPass;
        [NativeDisableParallelForRestriction] public NativeArray<SkinnedQueryCache> FieldCache;
        [NativeDisableParallelForRestriction] public NativeArray<byte> ChainFlags, Carried;
        [NativeDisableParallelForRestriction] public NativeArray<float3> LenCorr;
        [NativeDisableParallelForRestriction] public NativeArray<float3> AnchorOut;
        [NativeDisableParallelForRestriction] public NativeArray<int> GCand, GCandN;
        [NativeDisableParallelForRestriction] public NativeArray<float> GCandD, GCandMin;

        [ReadOnly] public NativeArray<SkinnedFieldDesc> Bodies;
        [ReadOnly] public NativeArray<ClothFieldDesc> Fields;
        [ReadOnly] public NativeArray<ClothShape> Shapes;
        [ReadOnly] public NativeArray<byte> ShapeInside;
        public ClothFloorDesc Floor;
        [ReadOnly] public NativeArray<float> FloorHeights;
        public GarmentView Garments;
        public bool HasGarments;

        int Count => X.Length;
        bool Simulated(int i) => Parent[i] >= 0 && Roots[ChainOf[i]].Mode == ChainModes.Simulate;
        /// <summary>A particle riding on its parent's target: its rest segment under 1e-4 or under its radius (no contacts, no lateral weight;
        /// re-placed after the contacts so its segment keeps the animated direction).</summary>
        bool Riding(int i) => Len[i] < 1e-4f || Len[i] < Radius[i];

        /// <summary>The riding particles back on their parents' targets after the parents' contacts (parents first) at substep fraction u.</summary>
        void Ride(NativeArray<float3> x, float u)
        {
            for (int i = 0; i < Count; i++)
            {
                if (!Simulated(i) || !Riding(i)) continue;
                int j = Parent[i];
                x[i] = x[j] + math.rotate(math.slerp(Rot0[j], Rot[j], u), Q[i]);
            }
        }

        // ------------------------------------------------------------ values

        /// <summary>The per-particle mapping: the fit, the force factor, the cone, the world-motion share, the radius.</summary>
        public void Prepare()
        {
            double dt = S.StepDt;
            double h = dt / N;
            for (int i = 0; i < Count; i++)
            {
                var p = Params[i];
                float objScale = Roots[ChainOf[i]].ObjScale;
                double alpha, damp;
                if (S.ContinuousFit) ChainFit.Continuous(p.Damping, p.Elasticity, N, dt, out alpha, out damp);
                else ChainFit.Substep(p.Damping, p.Elasticity, N, dt, out alpha, out damp);
                double pull;
                double f;
                if (alpha < 0.0) { pull = -1.0; f = 1.0 / (dt * dt); }
                else if (alpha == 0.0) { pull = p.Shape > 0f ? 1.0 : -1.0; f = 0.0; }
                else
                {
                    double k = 1.0 / alpha;
                    double e = math.clamp((double)p.Elasticity, 0.0, 1.0);
                    f = k * (1.0 - e) / e;
                    pull = p.Shape > 0f ? 1.0 / (1.0 + alpha / p.Shape / (h * h)) : -1.0;
                }
                double ds = math.max(0.0, (double)p.DampingScale);
                double dmp = damp <= 0.0 ? 0.0 : (ds == 1.0 ? damp : math.pow(damp, ds));
                // the movable angle: s' = lerp(1, s, w), theta = 2 asin(clamp01(1 - s')); paint replaces, the multiplier scales; 180 deg: no cone;
                // K18 (the lead's ruling of 2026-11-18 16:0x): the shape (the value x the painted percent) divides the mapped angle, theta x angle / shape,
                // capped at 180 deg (shape 0: no cone), so «Stiffness» lowers a swing that the cone or the contacts hold (K17); a painted angle is absolute
                double sp = 1.0 + ((double)math.clamp(p.Stiffness, 0f, 1f) - 1.0) * math.clamp(p.Weight, 0f, 1f);
                double theta = 2.0 * math.asin(math.clamp(1.0 - sp, 0.0, 1.0));
                theta = p.AngleSet >= 0f ? p.AngleSet : p.Shape > 0f ? math.min(math.PI_DBL, theta * math.max(0f, p.Angle) / p.Shape) : math.PI_DBL;
                double rho = theta < math.PI_DBL - 1e-9 ? 2.0 * math.sin(theta * 0.5) : -1.0;
                Pull[i] = (float)pull;
                Damp[i] = (float)dmp;
                FScale[i] = (float)(f * math.max(0f, p.GravityScale));
                RhoF[i] = (float)rho;
                Mu[i] = math.min(1f, math.max(0f, p.Inert * p.InertiaScale));
                Radius[i] = math.max(S.MinRadius, p.Radius * objScale * math.max(0f, p.RadiusScale));
            }
            Ints[0] = N * (S.ContinuousFit ? -1 : 1);
            Ints[1] = 0;
        }

        // ------------------------------------------------------------ the frame

        public void Frame()
        {
            if (K <= 0) return;
            if (HasGarments && Garments.Triangles.Length == 0) HasGarments = false;   // a deferred view (the group job on the garments' handle)
            gFresh = false;
            if (Ints[1] != 0 || Ints[0] != N * (S.ContinuousFit ? -1 : 1)) Prepare();
            int n = Count;
            // the rest offsets and lengths of the frame's animated pose (a' = a for chains)
            for (int i = 0; i < n; i++)
            {
                AnchorOut[i] = A[i];
                int j = Parent[i];
                if (j < 0) { Q[i] = float3.zero; Len[i] = 0f; continue; }
                float3 off = A[i] - A[j];
                Q[i] = math.rotate(math.conjugate(Rot[j]), off);
                Len[i] = math.length(off);
            }
            // the carry rule (ruling 1: the thresholds per 1/60 s of the frame's stepped time)
            int carried = 0;
            float scale = math.max(1f, (float)K / N);
            for (int c = 0; c < Carried.Length; c++)
            {
                Carried[c] = 0;
                if (!S.CarryRule || Roots[c].Mode != ChainModes.Simulate) continue;
                int r = ChainStart[c];
                float dpos = math.distance(A[r], A0[r]);
                float dang = Angle(Rot0[r], Rot[r]);
                if (!(dpos > S.JumpDistance * scale) && !(dang > S.JumpAngle * scale)) continue;
                quaternion rc = math.mul(Rot[r], math.conjugate(Rot0[r]));
                float3 o0 = A0[r], o1 = A[r];
                for (int i = ChainStart[c]; i < ChainStart[c + 1]; i++)
                {
                    X[i] = o1 + math.rotate(rc, X[i] - o0);
                    V[i] = math.rotate(rc, V[i]);
                    A0[i] = A[i]; Rot0[i] = Rot[i];
                }
                Owner0[c] = Owner[c];
                Carried[c] = 1;
                carried++;
            }
            Ints[5] += carried;
            Ints[6] = carried;
            // the colliders' previous places are not this chain's history on the first stepped frame after a reset (a build or a jump
            // reset: their last skin may be from long ago), nor for a chain the carry rule carried: their motion counts 0 there (the lead's
            // 17:1x defect: friction dragged particles by the colliders' apparent move)
            colliderScale = Ints[12] != 0 && !S.NoResetGuard ? 0f : MotionScale;
            Ints[12] = 0;
            if (S.TraceAll && TraceX.Length == Count) { Ints[11] = 0; traceS = 0; for (int i = 0; i < n; i++) TraceX[i] = X[i]; }
            if (S.TraceParticle1 > 0) { Ints[11] = 0; traceS = 0; Rec(X[S.TraceParticle1 - 1], 1); Rec(A[S.TraceParticle1 - 1], 2); Rec(V[S.TraceParticle1 - 1], 3); }
            // sleep: woken by a command, the wind, a carry, a moved anchor or collider
            if (Ints[3] != 0)
            {
                bool wake = Ints[9] != 0 || WindOn || carried > 0 || AnchorsMoved() || CollidersMoved();
                if (wake) { Ints[3] = 0; Ints[4] = 0; }
            }
            Ints[9] = 0;
            float maxMove = 0f;
            bool awake = Ints[3] == 0;
            if (S.CountGarment) { Ints[13] = 0; Ints[14] = 0; Ints[15] = 0; }
            // the garments' broadphase: per particle the triangles within its contact distance (or the deep limit) and its travel. It runs on
            // an asleep frame too (K8, the lead's 23:5x): the output pass reads the candidates, which index this frame's active-triangle list
            // (an asleep chain read the last stepped frame's indices into a list since rebuilt: out of range, or another triangle)
            if (awake || !S.StaleGarmentCandidates)
            {
                if (HasGarments && S.CollideClothes)
                    for (int rep = 0; rep < (S.BroadphaseTwice ? 2 : 1); rep++)
                        for (int i = 0; i < n; i++)
                        {
                            GCandN[i] = 0;
                            GCandMin[i] = float.MaxValue;
                            if (!Simulated(i)) continue;
                            int c = ChainOf[i];
                            float travel = math.distance(A[i], A0[i]) + math.length(V[i]) * K * H + Mu[i] * math.distance(Owner[c], Owner0[c]) + 0.02f;
                            float reach = math.max(Radius[i] + S.GarmentGap, S.GarmentDeep) + travel;
                            int at = i * ChainState.MaxGarmentCandidates;
                            int nc = GarmentSurface.Broadphase(Garments, X[i], reach, S.GarmentMask, GCand, GCandD, at, ChainState.MaxGarmentCandidates);
                            GCandN[i] = nc;
                            float dmin = float.MaxValue;
                            for (int j = 0; j < nc; j++) dmin = math.min(dmin, GCandD[at + j]);
                            GCandMin[i] = dmin;
                        }
                gFresh = HasGarments && S.CollideClothes;
                for (int i = 0; i < n; i++) XF[i] = X[i];   // the frame's start (where the broadphase measured), for the frame's move
            }
            if (awake)
            {
                for (int s = 0; s < K; s++) Substep(s);
                for (int i = 0; i < n; i++) maxMove = math.max(maxMove, math.distance(X[i], XF[i]));
            }
            // the frame's end
            for (int i = 0; i < n; i++) { A0[i] = A[i]; Rot0[i] = Rot[i]; }
            for (int c = 0; c < Owner0.Length; c++) Owner0[c] = Owner[c];
            float stretch = 0f;
            for (int i = 0; i < n; i++)
            {
                int j = Parent[i];
                if (j < 0 || Len[i] < 1e-4f) continue;
                stretch = math.max(stretch, math.abs(math.distance(X[i], X[j]) / Len[i] - 1f));
            }
            Stats[0] = maxMove;
            Stats[1] = stretch;
            Output();
            float stretchOut = 0f;
            for (int i = 0; i < n; i++)
            {
                int j = Parent[i];
                if (j < 0 || Len[i] < 1e-4f) continue;
                stretchOut = math.max(stretchOut, math.abs(math.distance(XOut[i], XOut[j]) / Len[i] - 1f));
            }
            Stats[2] = stretchOut;
            if (S.TraceAll && TraceX.Length == Count) { traceS = 99; for (int i = 0; i < n; i++) { float3 d = XOut[i] - X[i]; if (math.lengthsq(d) > 0.0025f) RecAll(i, d, 95); } }
            Ints[10]++;
        }

        void Rec(float3 v, int stage)
        {
            int k = Ints[11];
            if (k >= Trace.Length) return;
            Trace[k] = new float4(v, 1000 * traceS + stage);
            Ints[11] = k + 1;
        }

        void TraceX1(int stage)
        {
            if (S.TraceParticle1 > 0) Rec(X[S.TraceParticle1 - 1], stage);
            if (!S.TraceAll || TraceX.Length != Count) return;
            float min2 = TraceMin2;
            for (int i = 0; i < Count; i++)
            {
                float3 d = X[i] - TraceX[i];
                if (math.lengthsq(d) > min2) RecAll(i, d, stage);
                TraceX[i] = X[i];
            }
        }

        void RecAll(int i, float3 v, int stage)
        {
            int k = Ints[11];
            if (k >= Trace.Length || k >= TraceWho.Length) return;
            Trace[k] = new float4(v, 1000 * traceS + stage);
            TraceWho[k] = i;
            Ints[11] = k + 1;
        }

        bool TracingAll(int i, bool write) => write && S.TraceAll && TraceX.Length == Count;
        float TraceMin2 => S.TraceMin > 0f ? S.TraceMin * S.TraceMin : 0.0025f;

        /// <summary>The frame's output (XOut): a copy of the particles; with <see cref="ChainLengthPass.Output"/> one ChainLength pass on the
        /// copy (parents first) and the contacts on it (OutputTwice: two rounds) (no state written: the field nodes and caches, the flags and counts stay the last
        /// substep's).</summary>
        void Output()
        {
            int n = Count;
            for (int i = 0; i < n; i++) XOut[i] = X[i];
            if (S.LengthAfterContacts == ChainLengthPass.Exact) { OutputExact(); return; }
            int rounds = S.LengthAfterContacts == ChainLengthPass.Output ? 1 : S.LengthAfterContacts == ChainLengthPass.OutputTwice ? 2 : 0;
            bool lengthOn = (S.KindsOff & (1 << (ChainKinds.Length - ChainKinds.Target))) == 0;
            for (int round = 0; round < rounds; round++)
            {
                for (int i = 0; i < n; i++)
                {
                    if (!Simulated(i) || !lengthOn || Len[i] < 1e-4f) continue;
                    float3 e = XOut[Parent[i]] - XOut[i];
                    float el = math.length(e);
                    if (el > 0f) XOut[i] = XOut[i] + e * ((el - Len[i]) / el);
                }
                for (int i = 0; i < n; i++)
                {
                    if (!Simulated(i)) continue;
                    // a particle not in contact in the last substep and still where the simulation's last contacts left it would find the
                    // same nothing: its query is skipped (the same XOut bits; OutputAllContacts is the check's control)
                    if (!S.OutputAllContacts && (ChainFlags[i] & ChainState.FlagContact) == 0 && XOut[i].Equals(X[i])) continue;
                    bool hit = false, left = false;
                    XOut[i] = Contact(i, XOut[i], false, ref hit, ref left);
                }
                Ride(XOut, 1f);
            }
        }

        /// <summary>K8's output (<see cref="ChainLengthPass.Exact"/>): parents first; a riding particle at its parent's output + R_p q (its rest
        /// length); a simulated particle at its parent's output + l along (X - the parent's output), then up to OutputIterations rounds of the
        /// contacts (every kind, as the substep's, nothing written) and the re-normalisation to l about the parent, until no push. Every
        /// segment ends at its rest length, so the port's rotations draw XOut; a contact the sphere of radius l about the parent cannot clear
        /// is left as close as the rounds bring it.</summary>
        void OutputExact()
        {
            outputPass = true;
            OutputExactRounds();
            outputPass = false;
        }

        void OutputExactRounds()
        {
            int n = Count;
            bool lengthOn = (S.KindsOff & (1 << (ChainKinds.Length - ChainKinds.Target))) == 0;
            int rounds = math.max(1, S.OutputIterations);
            for (int i = 0; i < n; i++)
            {
                if (!Simulated(i)) continue;
                int p = Parent[i];
                if (Riding(i)) { XOut[i] = XOut[p] + math.rotate(math.slerp(Rot0[p], Rot[p], 1f), Q[i]); continue; }
                float l = Len[i];
                float3 c = X[i];
                if (lengthOn)
                {
                    float3 e = X[i] - XOut[p];
                    float el = math.length(e);
                    float3 dir = el > 1e-9f ? e / el : math.normalizesafe(A[i] - A[p], new float3(0f, -1f, 0f));
                    c = XOut[p] + dir * l;
                }
                for (int r = 0; r < rounds; r++)
                {
                    bool hit = false, left = false;
                    float3 c2 = Contact(i, c, false, ref hit, ref left);
                    if (S.OutputSegments && lengthOn) c2 += 2f * MidpointPush(i, 0.5f * (XOut[p] + c2));
                    if (c2.Equals(c)) break;
                    c = c2;
                    if (!lengthOn) break;
                    float3 e = c - XOut[p];
                    float el = math.length(e);
                    if (!(el > 1e-9f)) break;
                    c = XOut[p] + e * (l / el);
                }
                XOut[i] = c;
            }
        }

        /// <summary>K9 (V3): the push a segment's midpoint q needs out of the body fields at the particle's radius (the fields' contact
        /// without friction or motion; nothing written; the deep answer as in the substep when DeepBody).</summary>
        float3 MidpointPush(int i, float3 q)
        {
            float r = Radius[i];
            float3 push = float3.zero;
            if (!S.CollideBody || Len[i] < r) return push;
            for (int k = 0; k < Bodies.Length; k++)
            {
                var f = Bodies[k];
                if (math.any(q < f.WorldMin - (f.Grid.Band + r)) || math.any(q > f.WorldMax + (f.Grid.Band + r))) continue;
                int node = FieldNode[i * ChainState.MaxFields + k];
                var cache = SkinnedQueryCache.None;
                bool found = SkinnedQuery.Query(f, q, ref node, ref cache, -1, out float d, out float3 nrm, out _, out _, out bool deep);
                if (!found && !deep && S.OutputBoneRetry) found = SkinnedQuery.QueryFromBone(f, q, out d, out nrm, out _, out _, out deep);
                if (!found && deep && S.DeepBody)
                {
                    int b = SkinnedQuery.NearestBone(f, q);
                    if (b < 0) continue;
                    float3 dir = math.normalizesafe(q - math.transform(f.Skin[b], f.BoneCentroids[b].xyz), new float3(0f, 1f, 0f));
                    push += dir * (f.Grid.Band + r);
                    continue;
                }
                if (found && d < r) push += nrm * (r - d);
            }
            return push;
        }

        static float Angle(quaternion a, quaternion b)
        {
            quaternion dq = math.mul(b, math.conjugate(a));
            return 2f * math.atan2(math.length(dq.value.xyz), math.abs(dq.value.w));
        }

        bool AnchorsMoved()
        {
            for (int i = 0; i < Count; i++) if (math.distance(A[i], A0[i]) > S.WakeMove) return true;
            for (int c = 0; c < Owner.Length; c++) if (math.distance(Owner[c], Owner0[c]) > S.WakeMove) return true;
            return false;
        }

        bool CollidersMoved()
        {
            for (int k = 0; k < Bodies.Length; k++)
            {
                var f = Bodies[k];
                if (f.SkinPrev.Length != f.Skin.Length) return true;
                int nb = math.min(f.BoneCentroids.Length, f.Skin.Length);
                for (int j = 0; j < nb; j++)
                {
                    float4 c = f.BoneCentroids[j];
                    if (!(c.w > 0f)) continue;
                    if (math.distance(math.transform(f.Skin[j], c.xyz), math.transform(f.SkinPrev[j], c.xyz)) > S.WakeMove) return true;
                }
            }
            for (int k = 0; k < Shapes.Length; k++) if (math.distance(Shapes[k].Center, Shapes[k].PrevCenter) > S.WakeMove || !Shapes[k].Rotation.Equals(Shapes[k].PrevRotation)) return true;
            for (int k = 0; k < Fields.Length; k++) if (!Fields[k].FieldToWorld.Equals(Fields[k].PrevFieldToWorld)) return true;
            if (HasGarments && Garments.Info[2] > S.WakeMove) return true;
            return false;
        }

        // ------------------------------------------------------------ one substep

        public void Substep(int s)
        {
            float u = (s + 1f) / K;
            float t = TimeEnd - (K - 1 - s) * H;
            int n = Count;
            // the chains' HS2 force: (G_eff + F) objScale, G_eff = G - g^ max(0, (R_root(u) localG) . g^)
            for (int c = 0; c < ChainForce.Length; c++)
            {
                var rv = Roots[c];
                int r = ChainStart[c];
                float3 g = rv.Gravity;
                float gl = math.length(g);
                float3 geff = float3.zero;
                if (gl > 0f)
                {
                    float3 gh = g / gl;
                    float3 grest = math.rotate(math.slerp(Rot0[r], Rot[r], u), rv.LocalGravity);
                    geff = g - gh * math.max(0f, math.dot(grest, gh));
                }
                ChainForce[c] = (geff + rv.Force) * rv.ObjScale;
            }
            // the wind's turbulence on the substep clock: every n-th substep of the instance (a 60-Hz clock independent of the frame rate)
            float3 gust = float3.zero;
            if (WindOn)
            {
                if (Ints[2] % N == 0)
                    for (int i = 0; i < n; i++)
                        Turb[i] = (Wind.Speed > 0f && Wind.Turbulence > 0f ? Wind.Speed * Wind.Turbulence * ClothWind.Turbulence(WindPerm, X[i], t, Wind.Scale) : float3.zero)
                                  + ClothWind.ZonesAt(Wind, WindPerm, WindZones, X[i], t);
                gust = ClothWind.Base(Wind, WindPerm, float3.zero, t, false);
            }
            Ints[2]++;
            float3 sag = new float3(0f, -98.1f * S.Sag, 0f);
            traceS = s + 1;
            // 1 predict
            for (int i = 0; i < n; i++) Predict(i, u, sag, gust);
            TraceX1(10);
            if (S.FtlDamping > 0f) for (int i = 0; i < n; i++) LenCorr[i] = float3.zero;
            // 2 shape, cone, length (parents first)
            for (int i = 0; i < n; i++) Shape(i, u);
            TraceX1(20);
            // 3 lateral (Gauss-Seidel in the pairs' order; Jacobi as a diagnostic flag)
            if (S.Lateral > 0f && Pairs.Length > 0) Lateral(u);
            TraceX1(30);
            // 4 contacts
            int contacts = 0, inside = 0;
            for (int i = 0; i < n; i++) Contacts(i, ref contacts, ref inside);
            TraceX1(40);
            Ride(X, u);
            TraceX1(45);
            if (S.LengthAfterContacts == ChainLengthPass.EverySubstep || (S.LengthAfterContacts == ChainLengthPass.LastSubstep && s == K - 1))
            {
                // the bench's variants (ChainBench IM5v): one more length pass (parents first), then the contacts once more in the simulation
                for (int i = 0; i < n; i++) if (Simulated(i)) Constraint(ChainKinds.Length, i);
                contacts = 0; inside = 0;
                for (int i = 0; i < n; i++) Contacts(i, ref contacts, ref inside);
            }
            Ints[7] = contacts;
            Ints[8] = inside;
            // 5 velocity, the speed limit, the sleep
            float maxMove = 0f;
            if (S.FtlDamping > 0f)
            {
                // follow-the-leader's velocity term: the children's length corrections summed per parent (Accum is free here)
                for (int i = 0; i < n; i++) Accum[i] = float3.zero;
                for (int i = 0; i < n; i++) if (Parent[i] >= 0) Accum[Parent[i]] = Accum[Parent[i]] + LenCorr[i];
            }
            for (int i = 0; i < n; i++)
            {
                if (!Simulated(i)) { if (Parent[i] < 0 || Roots[ChainOf[i]].Mode != ChainModes.Simulate) V[i] = float3.zero; continue; }
                float3 v = (X[i] - P[i]) * InvH;
                if (S.FtlDamping > 0f) v -= S.FtlDamping * Accum[i] * InvH;
                if (S.MaxSpeed > 0f)
                {
                    float3 av = (A[i] - A0[i]) / (K * H);
                    float3 rel = v - av;
                    float rl = math.length(rel);
                    if (rl > S.MaxSpeed) v = av + rel * (S.MaxSpeed / rl);
                }
                V[i] = v;
                maxMove = math.max(maxMove, math.distance(X[i], P[i]));
            }
            if (S.TraceParticle1 > 0) Rec(V[S.TraceParticle1 - 1], 90);
            if (S.TraceAll && TraceX.Length == Count) for (int i = 0; i < n; i++) if (math.lengthsq(V[i]) > 10000f) RecAll(i, V[i], 90);
            if (S.TraceAll && TraceX.Length == Count && S.TraceMin > 0f && S.TraceMin < 1e-3f) for (int i = 0; i < n; i++) RecAll(i, V[i], 91);   // the energy trace
            if (!WindOn && maxMove < S.SleepMove) Ints[4]++; else Ints[4] = 0;
            if (Ints[4] >= S.SleepSubsteps && S.SleepSubsteps > 0)
            {
                Ints[3] = 1;
                for (int i = 0; i < n; i++) V[i] = float3.zero;
            }
        }

        public void Predict(int i, float u, float3 sag, float3 gust)
        {
            int c = ChainOf[i];
            byte mode = Roots[c].Mode;
            float3 au = math.lerp(A0[i], A[i], u);
            if (Parent[i] < 0 || mode == ChainModes.Follow) { P[i] = X[i]; X[i] = au; V[i] = float3.zero; return; }
            if (mode == ChainModes.Hold) { P[i] = X[i]; V[i] = float3.zero; return; }
            // the world-motion share of the owner's move over this substep: carried by x and p together (no velocity)
            float3 carry = Mu[i] * (Owner[c] - Owner0[c]) * MotionScale;
            float3 xs = X[i] + carry;
            P[i] = xs;
            float3 acc = FScale[i] * ChainForce[c] + sag;
            if (WindOn)
            {
                // the response: K x the relative wind across the segment (a strand catches crosswind, not wind along itself)
                float3 w = gust + Turb[i];
                float3 rel = w - V[i];
                float3 seg = xs - P[Parent[i]];
                float sl = math.length(seg);
                if (sl > 1e-9f) { float3 th = seg / sl; rel -= math.dot(rel, th) * th; }
                acc += S.WindResponse * rel;
            }
            // the damping before the force: the still offset of a constant force is f F alpha exactly
            float3 v = V[i] * Damp[i] + acc * H;
            V[i] = v;
            X[i] = xs + v * H;
        }

        /// <summary>A particle's target t (into <see cref="Tgt"/>) and its three kinds, parents first.</summary>
        public void Shape(int i, float u)
        {
            if (!Simulated(i)) return;
            int j = Parent[i];
            quaternion rj = math.slerp(Rot0[j], Rot[j], u);
            Tgt[i] = X[j] + math.rotate(rj, Q[i]);
            Constraint(ChainKinds.Target, i);
            Constraint(ChainKinds.Cone, i);
            Constraint(ChainKinds.Length, i);
        }

        /// <summary>One constraint of a chain kind: Target, Cone and Length on particle c (its target in Tgt), Lateral on pair c (applied
        /// at once; with the Jacobi test flag accumulated, <see cref="Lateral"/> applies the averages).</summary>
        public void Constraint(int kind, int c)
        {
            if ((S.KindsOff & (1 << (kind - ChainKinds.Target))) != 0) return;
            switch (kind)
            {
                case ChainKinds.Target:
                {
                    if (Len[c] < 1e-4f || Len[c] < Radius[c]) { X[c] = Tgt[c]; return; }   // rides on its parent's target
                    float pull = Pull[c];
                    if (pull > 0f) X[c] = X[c] + (Tgt[c] - X[c]) * pull;
                    return;
                }
                case ChainKinds.Cone:
                {
                    if (Len[c] < 1e-4f) return;
                    float rf = RhoF[c];
                    if (!(rf >= 0f)) return;
                    float rho = rf * Len[c];
                    float3 d = Tgt[c] - X[c];
                    float dl = math.length(d);
                    if (dl > rho) X[c] = X[c] + d * ((dl - rho) / dl);
                    return;
                }
                case ChainKinds.Length:
                {
                    if (Len[c] < 1e-4f) return;
                    float3 e = X[Parent[c]] - X[c];
                    float el = math.length(e);
                    if (el > 0f)
                    {
                        float3 d = e * ((el - Len[c]) / el);
                        X[c] = X[c] + d;
                        if (S.FtlDamping > 0f) LenCorr[c] = LenCorr[c] + d;
                    }
                    return;
                }
                case ChainKinds.Lateral:
                {
                    int2 pr = Pairs[c];
                    int a = pr.x, b = pr.y;
                    float wa = Simulated(a) && !Riding(a) ? 1f : 0f, wb = Simulated(b) && !Riding(b) ? 1f : 0f;
                    float3 d = X[a] - X[b];
                    float el = math.length(d);
                    if (el < 1e-12f) return;
                    float L = math.distance(math.lerp(A0[a], A[a], LateralU), math.lerp(A0[b], A[b], LateralU));
                    float lo = (1f - S.LateralBand) * L, hi = (1f + S.LateralBand) * L;
                    if (el >= lo && el <= hi) return;
                    float cv = el - (el > hi ? hi : lo);
                    float denom = wa + wb + LateralAlphaTilde;
                    if (!(denom > 0f)) return;
                    float dl = -cv / denom;
                    float3 nrm = d / el;
                    if (!S.LateralJacobi)
                    {
                        // the product: applied at once, pair by pair in the pairs' order
                        if (wa > 0f) X[a] = X[a] + wa * dl * nrm;
                        if (wb > 0f) X[b] = X[b] - wb * dl * nrm;
                        return;
                    }
                    if (wa > 0f) { Accum[a] += wa * dl * nrm; AccumCount[a] += 1; }
                    if (wb > 0f) { Accum[b] -= wb * dl * nrm; AccumCount[b] += 1; }
                    return;
                }
            }
        }

        float LateralU, LateralAlphaTilde;

        void Lateral(float u)
        {
            LateralU = u;
            float alpha = 1e-2f * math.pow(1e-4f, math.min(S.Lateral, 1f));
            LateralAlphaTilde = alpha * InvH * InvH;
            if (!S.LateralJacobi)
            {
                for (int k = 0; k < Pairs.Length; k++) Constraint(ChainKinds.Lateral, k);
                return;
            }
            for (int i = 0; i < Count; i++) { Accum[i] = float3.zero; AccumCount[i] = 0; }
            for (int k = 0; k < Pairs.Length; k++) Constraint(ChainKinds.Lateral, k);
            float relax = S.LateralRelaxation > 0f ? S.LateralRelaxation : 1f;
            for (int i = 0; i < Count; i++)
            {
                int cnt = AccumCount[i];
                if (cnt > 0) X[i] = relax == 1f ? X[i] + Accum[i] / cnt : X[i] + Accum[i] * (relax / cnt);
            }
        }

        // ------------------------------------------------------------ contacts

        public void Contacts(int i, ref int contacts, ref int inside)
        {
            ChainFlags[i] = 0;
            if (!Simulated(i)) return;
            bool hit = false, left = false;
            float3 x = Contact(i, X[i], true, ref hit, ref left);
            if (left) { ChainFlags[i] = (byte)(ChainFlags[i] | ChainState.FlagInsideGarment); inside++; }
            if (hit) { ChainFlags[i] = (byte)(ChainFlags[i] | ChainState.FlagContact); contacts++; }
            X[i] = x;
        }

        /// <summary>Particle i's contacts at x (its substep start P[i] for the friction); <paramref name="write"/> keeps the field nodes and
        /// caches the queries leave (the simulation), false leaves them (the output pass).</summary>
        /// <summary>(4') A candidate of particle i at x is skipped when its frame-start sphere distance (GCandD) exceeds this: the contact
        /// test's bound max(r + gap, deep) plus the particle's move since the frame's start plus a margin of 1e-3 + 1e-6 |x|max for the
        /// float error of both distances (a skipped candidate fails the test's sphere check exactly as computed).</summary>
        float GarmentSkipBound(int i, float3 x, float r)
        {
            float3 xs = XF[i];
            float scale = math.cmax(math.max(math.abs(x), math.abs(xs)));
            return math.max(r + S.GarmentGap, S.GarmentDeep) + math.distance(x, xs) + 1e-3f + 1e-6f * scale;
        }

        /// <summary>K7's split (ChainSettings.CountGarment): the candidates the substep's contact tests, those failing its sphere check, those
        /// the triangle inequality skips (Ints[13..15]).</summary>
        void CountGarment(int i, float3 x, float r, int at, float skip)
        {
            float lim = math.max(r + S.GarmentGap, S.GarmentDeep);
            int nc = GCandN[i];
            Ints[13] += nc;
            for (int j = 0; j < nc; j++)
            {
                float4 sp = Garments.Sphere[GCand[at + j]];
                if (math.distance(x, sp.xyz) - sp.w > lim) Ints[14]++;
                if (GCandD[at + j] > skip) Ints[15]++;
            }
        }

        float3 Contact(int i, float3 x, bool write, ref bool hit, ref bool left)
        {
            float3 p = P[i];
            float r = Radius[i];
            float cms = Carried[ChainOf[i]] != 0 ? 0f : colliderScale;
            float3 pShift = float3.zero;   // the depenetration's part of the pushes (the simulation moves p by it)
            // a rest segment shorter than a kind's contact distance takes no contacts of that kind (the lead's 17:3x ruling)
            bool nearKinds = Len[i] >= r;
            bool garmentKind = Len[i] >= math.max(r + S.GarmentGap, S.GarmentDeep);
            // the skinned body fields
            if (S.CollideBody && nearKinds)
                for (int k = 0; k < Bodies.Length; k++)
                {
                    var fb = Bodies[k];
                    // outside the field's world box (grown by its band and the radius) a query finds nothing and keeps its node: skipped
                    if (!S.NoFieldSkip && (math.any(x < fb.WorldMin - (fb.Grid.Band + r)) || math.any(x > fb.WorldMax + (fb.Grid.Band + r)))) continue;
                    int slot = i * ChainState.MaxFields + k;
                    int node = FieldNode[slot];
                    if (node < 0 && Parent[i] >= 0) node = FieldNode[Parent[i] * ChainState.MaxFields + k];
                    var f = Bodies[k];
                    var cache = FieldCache[slot];
                    bool found = SkinnedQuery.Query(f, x, ref node, ref cache, Ints[10], out float d, out float3 nrm, out float3 m, out var w, out bool deep);
                    if (!found && !deep && (S.BodyBoneRetry || (outputPass && S.OutputBoneRetry)))
                        found = SkinnedQuery.QueryFromBone(f, x, out d, out nrm, out m, out w, out deep);   // K9 V4/V5 (b): a stale node's weights
                    if (!found && deep && S.DeepBody)
                    {
                        // K9 (V2): beyond the band on the inside - marched out along the nearest bone's outward direction, a band a step
                        int b = SkinnedQuery.NearestBone(f, x);
                        if (b >= 0)
                        {
                            float3 dir = math.normalizesafe(x - math.transform(f.Skin[b], f.BoneCentroids[b].xyz), new float3(0f, 1f, 0f));
                            float3 x0d = x;
                            for (int st = 0; st < 4 && !found && deep; st++)
                            {
                                x += dir * f.Grid.Band;
                                found = SkinnedQuery.Query(f, x, ref node, ref cache, Ints[10], out d, out nrm, out m, out w, out deep);
                            }
                            pShift += Depenetration(x0d, p, dir, math.distance(x, x0d), float3.zero);
                            hit = true;
                        }
                    }
                    if (write) FieldCache[slot] = cache;
                    if (found)
                    {
                        if (d < r)
                        {
                            float depth = r - d;
                            float3 move = cms > 0f ? SkinnedQuery.Motion(f, x, m, w) * cms : float3.zero;
                            if (write && S.TraceParticle1 == i + 1) { Rec(nrm * depth, 41 + 2 * k); Rec(move, 42 + 2 * k); }
                            if (TracingAll(i, write) && depth * depth > TraceMin2) RecAll(i, nrm * depth, 41 + 2 * k);
                            pShift += Depenetration(x, p, nrm, depth, move);
                            x += nrm * depth;
                            x = ClothMath.Friction(x, p, nrm, depth, move, S.StaticFriction, S.KineticFriction);
                            hit = true;
                        }
                    }
                    if (write) FieldNode[slot] = node;
                }
            // item fields
            for (int k = 0; k < (nearKinds ? Fields.Length : 0); k++)
            {
                var f = Fields[k];
                if (!ClothMath.SampleWorld(f, x, out float d, out float3 g) || d >= r) continue;
                float gl = math.length(g);
                if (gl < 1e-12f) continue;
                float3 nrm = g / gl;
                float depth = r - d;
                float3 x0f = x;
                x += nrm * depth;
                float3 fm = cms == 0f || f.FieldToWorld.Equals(f.PrevFieldToWorld) ? float3.zero : ClothMath.FieldMotion(f, x) * cms;   // unmoved: exactly 0
                pShift += Depenetration(x0f, p, nrm, depth, fm);
                x = ClothMath.Friction(x, p, nrm, depth, fm, S.StaticFriction, S.KineticFriction);
                hit = true;
            }
            // the garments (one-sided)
            if (S.CollideClothes && HasGarments && garmentKind)
            {
                int before = 0;
                float3 xg = x;
                int gat = i * ChainState.MaxGarmentCandidates;
                // (4') the lead's 21:4x ruling: a candidate whose frame-start sphere distance less this particle's move since the frame's start
                // (XF: where the broadphase measured it) clears the contact test's bound by a margin cannot pass the test (the triangle
                // inequality; the margin covers the float error): it is skipped, the order of the rest kept; none left: the call is skipped
                float gbound = gFresh ? GarmentSkipBound(i, x, r) : float.MaxValue;
                float gskip = S.NoGarmentSkip ? float.MaxValue : gbound;
                if (S.CountGarment && write) CountGarment(i, x, r, gat, gbound);
                float3 gn = float3.zero, gm = float3.zero;
                float gd = 0f;
                if (!(GCandMin[i] > gskip))
                    x = GarmentSurface.Contact(Garments, x, p, GCand, GCandD, gat, GCandN[i], gskip, r + S.GarmentGap, S.GarmentDeep, S.StaticFriction, S.KineticFriction, cms, ref left, ref before,
                                               out gn, out gd, out gm);
                if (gd > 0f) pShift += Depenetration(xg, p, gn, gd, gm);
                if (TracingAll(i, write) && gd * gd > TraceMin2) RecAll(i, gn * gd, 55);
                if (write && S.TraceParticle1 == i + 1) Rec(x - xg, 50);
                if (before > 0) hit = true;
            }
            // the shapes
            for (int k = 0; k < (nearKinds ? Shapes.Length : 0); k++)
            {
                var sh = Shapes[k];
                float dist = ClothMath.ShapeDistance(sh, x, out float3 nrm);
                float depth;
                if (ShapeInside[k] != 0)
                {
                    if (dist <= -r) continue;
                    depth = dist + r;
                    nrm = -nrm;
                }
                else
                {
                    if (dist >= r) continue;
                    depth = r - dist;
                }
                float3 x0s = x;
                x += nrm * depth;
                // an unmoved shape moves exactly 0 (ShapeMotion's round trip leaves a rounding residue, which 1/k would make depend on the frame grouping)
                float3 sm = cms == 0f || (sh.Center.Equals(sh.PrevCenter) && sh.Rotation.Equals(sh.PrevRotation)) ? float3.zero : ClothMath.ShapeMotion(sh, x) * cms;
                pShift += Depenetration(x0s, p, nrm, depth, sm);
                x = ClothMath.Friction(x, p, nrm, depth, sm, sh.StaticFriction, sh.KineticFriction);
                hit = true;
            }
            // the floor
            if (nearKinds && Floor.On && FloorHeight(x, out float fh) && x.y < fh + r)
            {
                float depth = fh + r - x.y;
                pShift += Depenetration(x, p, new float3(0f, 1f, 0f), depth, float3.zero);
                x.y = fh + r;
                x = ClothMath.Friction(x, p, new float3(0f, 1f, 0f), depth, float3.zero, S.StaticFriction, S.KineticFriction);
                hit = true;
            }
            if (TracingAll(i, write) && math.lengthsq(pShift) > TraceMin2) RecAll(i, pShift, 58);
            if (write && !S.ElasticDepenetration && math.any(pShift != float3.zero))
            {
                P[i] = P[i] + pShift;
            }
            return x;
        }

        /// <summary>Of a push of <paramref name="depth"/> along <paramref name="n"/> at x (before the push), the part the substep did not
        /// cause: depth minus the particle's own approach (-(x - p).n) and the collider's normal move (move.n, when toward the particle).</summary>
        static float3 Depenetration(float3 x, float3 p, float3 n, float depth, float3 move)
        {
            float caused = math.max(0f, -math.dot(x - p, n)) + math.max(0f, math.dot(move, n));
            float extra = depth - caused;
            return extra > 0f ? n * extra : float3.zero;
        }

        bool FloorHeight(float3 x, out float h)
        {
            h = 0f;
            int2 dims = Floor.Dims;
            if (dims.x == 1 && dims.y == 1) { h = FloorHeights[0]; return true; }
            float gx = (x.x - Floor.Origin.x) / Floor.Cell, gz = (x.z - Floor.Origin.y) / Floor.Cell;
            int ix = (int)math.floor(gx), iz = (int)math.floor(gz);
            if (ix < 0 || iz < 0 || ix >= dims.x - 1 || iz >= dims.y - 1) return false;
            float tx = gx - ix, tz = gz - iz;
            int b = ix + iz * dims.x;
            float h00 = FloorHeights[b], h10 = FloorHeights[b + 1], h01 = FloorHeights[b + dims.x], h11 = FloorHeights[b + dims.x + 1];
            h = (h00 * (1f - tx) + h10 * tx) * (1f - tz) + (h01 * (1f - tx) + h11 * tx) * tz;
            return true;
        }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainFrameJob : IJob
    {
        public ChainSubstep D;
        public void Execute() => D.Frame();
    }

    // (2) the lead's 21:3x ruling: a character's instances in one job (index k steps instance k whole; the parallel-for restriction is off on
    // the instances' own arrays, the shared collision and wind arrays are read-only); one type a group size so no slot is unassigned
    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainGroupJob2 : IJobParallelFor
    {
        public ChainSubstep D0, D1;
        public void Execute(int k) { if (k == 0) D0.Frame(); else D1.Frame(); }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainGroupJob3 : IJobParallelFor
    {
        public ChainSubstep D0, D1, D2;
        public void Execute(int k) { if (k == 0) D0.Frame(); else if (k == 1) D1.Frame(); else D2.Frame(); }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainGroupJob4 : IJobParallelFor
    {
        public ChainSubstep D0, D1, D2, D3;
        public void Execute(int k) { switch (k) { case 0: D0.Frame(); break; case 1: D1.Frame(); break; case 2: D2.Frame(); break; default: D3.Frame(); break; } }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainGroupJob5 : IJobParallelFor
    {
        public ChainSubstep D0, D1, D2, D3, D4;
        public void Execute(int k) { switch (k) { case 0: D0.Frame(); break; case 1: D1.Frame(); break; case 2: D2.Frame(); break; case 3: D3.Frame(); break; default: D4.Frame(); break; } }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainGroupJob6 : IJobParallelFor
    {
        public ChainSubstep D0, D1, D2, D3, D4, D5;
        public void Execute(int k)
        {
            switch (k) { case 0: D0.Frame(); break; case 1: D1.Frame(); break; case 2: D2.Frame(); break; case 3: D3.Frame(); break; case 4: D4.Frame(); break; default: D5.Frame(); break; }
        }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainGroupJob7 : IJobParallelFor
    {
        public ChainSubstep D0, D1, D2, D3, D4, D5, D6;
        public void Execute(int k)
        {
            switch (k)
            {
                case 0: D0.Frame(); break; case 1: D1.Frame(); break; case 2: D2.Frame(); break; case 3: D3.Frame(); break; case 4: D4.Frame(); break;
                case 5: D5.Frame(); break; default: D6.Frame(); break;
            }
        }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainGroupJob8 : IJobParallelFor
    {
        public ChainSubstep D0, D1, D2, D3, D4, D5, D6, D7;
        public void Execute(int k)
        {
            switch (k)
            {
                case 0: D0.Frame(); break; case 1: D1.Frame(); break; case 2: D2.Frame(); break; case 3: D3.Frame(); break; case 4: D4.Frame(); break;
                case 5: D5.Frame(); break; case 6: D6.Frame(); break; default: D7.Frame(); break;
            }
        }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainPrepareJob : IJob
    {
        public ChainSubstep D;
        public void Execute() => D.Prepare();
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainFitJob : IJob
    {
        [ReadOnly] public NativeArray<float2> De;
        public int N;
        public double Dt;
        public bool Continuous;
        public NativeArray<double2> Out;
        public void Execute()
        {
            for (int i = 0; i < De.Length; i++)
            {
                double a, d;
                if (Continuous) ChainFit.Continuous(De[i].x, De[i].y, N, Dt, out a, out d);
                else ChainFit.Substep(De[i].x, De[i].y, N, Dt, out a, out d);
                Out[i] = new double2(a, d);
            }
        }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ChainBestFitJob : IJob
    {
        [ReadOnly] public NativeArray<float3> Cur, Want;
        [ReadOnly] public NativeArray<float> W;
        public quaternion Start;
        public NativeArray<quaternion> Out;
        public void Execute() => Out[0] = ChainMath.BestFit(Cur, Want, W, Cur.Length, Start);
    }

    /// <summary>The chain step of one instance.</summary>
    public static class ChainSolver
    {
        /// <summary>The frame data of an instance against its collision set and the scene's wind (null: none).</summary>
        public static ChainSubstep Data(ChainState s, in ChainSettings prm, ChainCollision c, ClothWind wind, int substeps, float timeEnd) =>
            Data(s, prm, c, wind, substeps, timeEnd, false);

        /// <summary>As <see cref="Data(ChainState, in ChainSettings, ChainCollision, ClothWind, int, float)"/>; <paramref name="garmentsPending"/>:
        /// the garments' frame is still running (the step is scheduled on its handle): their deferred view, and whether any triangle is active is
        /// read in the job (the same answer as ActiveTriangles after the garments' frame).</summary>
        public static ChainSubstep Data(ChainState s, in ChainSettings prm, ChainCollision c, ClothWind wind, int substeps, float timeEnd, bool garmentsPending)
        {
            int n = math.max(1, prm.Substeps);
            float h = prm.StepDt / n;
            var w = wind ?? c.NoWind;
            var g = c.Garments ?? c.NoGarments;
            var d = new ChainSubstep
            {
                S = prm, K = math.max(0, substeps), N = n, H = h, InvH = 1f / h, TimeEnd = timeEnd, MotionScale = substeps > 0 ? 1f / substeps : 1f,
                WindOn = wind != null && wind.On, Wind = w.Values, WindPerm = w.Perm, WindZones = w.Zones.AsArray(),
                Parent = s.Parent, ChainOf = s.ChainOf, ChainStart = s.ChainStart, A = s.A, Owner = s.Owner, Rot = s.Rot, Params = s.Params, Roots = s.Roots,
                Pairs = s.Pairs.AsArray(),
                X = s.X, P = s.P, V = s.V, A0 = s.A0, Owner0 = s.Owner0, Q = s.Q, Tgt = s.Tgt, Turb = s.Turb, Accum = s.Accum, ChainForce = s.ChainForce, XF = s.XF, XOut = s.XOut,
                Rot0 = s.Rot0, Len = s.Len, Pull = s.Pull, Damp = s.Damp, FScale = s.FScale, RhoF = s.RhoF, Mu = s.Mu, Radius = s.Radius, Stats = s.Stats,
                AccumCount = s.AccumCount, Trace = s.Trace, TraceWho = s.TraceWho, TraceX = s.TraceX, FieldNode = s.FieldNode, FieldCache = s.FieldCache, Ints = s.Ints, ChainFlags = s.ChainFlags, LenCorr = s.LenCorr, Carried = s.Carried, AnchorOut = s.AnchorOut, GCand = s.GCand, GCandN = s.GCandN, GCandD = s.GCandD, GCandMin = s.GCandMin,
                Bodies = c.Bodies.AsArray(), Fields = c.Fields.AsArray(), Shapes = c.Shapes.AsArray(), ShapeInside = c.ShapeInside.AsArray(),
                Floor = c.Floor, FloorHeights = c.FloorHeights.AsArray(),
                Garments = garmentsPending ? g.DeferredView : g.View,
                HasGarments = c.Garments != null && prm.CollideClothes && (garmentsPending || c.Garments.ActiveTriangles > 0),
            };
            if (c.ShapeInside.Length != c.Shapes.Length) throw new InvalidOperationException("ChainCollision: a shape added without its bound (use AddShape)");
            return d;
        }

        /// <summary>Schedules one frame of <paramref name="substeps"/> substeps (k; 0 steps nothing) ending at scene time
        /// <paramref name="timeEnd"/> (the wind's clock). Complete the handle before reading or changing the state.</summary>
        public static JobHandle Schedule(ChainState s, in ChainSettings prm, ChainCollision c, ClothWind wind, int substeps, float timeEnd, JobHandle dependsOn = default) =>
            new ChainFrameJob { D = Data(s, prm, c, wind, substeps, timeEnd) }.Schedule(dependsOn);

        /// <summary>The largest group of <see cref="ScheduleGroup"/> in one job.</summary>
        public const int GroupJobSize = 8;

        /// <summary>
        /// (2) the lead's 21:3x ruling: one frame of several instances (a character's), their frame data <paramref name="d"/>[0..count) (from
        /// <see cref="Data(ChainState, in ChainSettings, ChainCollision, ClothWind, int, float, bool)"/>), as one parallel job over the
        /// instances (index k steps instance k whole, as <see cref="Schedule"/> does: the same particles, bit for bit), up to
        /// <see cref="GroupJobSize"/> a job, after <paramref name="dependsOn"/> (the garments' frame when their view is deferred). Complete the
        /// handle before reading or changing a state. The instances must not share a state.
        /// </summary>
        public static JobHandle ScheduleGroup(ChainSubstep[] d, int count, JobHandle dependsOn = default)
        {
            var all = dependsOn;
            bool any = false;
            try
            {
                for (int at = 0; at < count; at += GroupJobSize)
                {
                    var h = ScheduleGroupPart(d, at, math.min(GroupJobSize, count - at), dependsOn);
                    all = any ? JobHandle.CombineDependencies(all, h) : h;
                    any = true;
                }
            }
            catch
            {
                all.Complete();   // the jobs scheduled before a failed schedule end before the caller sees the exception
                throw;
            }
            return all;
        }

        // the group's job data is built in a local and scheduled by reference (Mono refuses a by-value argument the size of 8 instances' data)
        static JobHandle ScheduleGroupPart(ChainSubstep[] d, int at, int m, JobHandle dependsOn)
        {
            switch (m)
            {
                case 1: { var j = new ChainFrameJob { D = d[at] }; return j.ScheduleByRef(dependsOn); }
                case 2: { var j = new ChainGroupJob2 { D0 = d[at], D1 = d[at + 1] }; return j.ScheduleByRef(2, 1, dependsOn); }
                case 3: { var j = new ChainGroupJob3 { D0 = d[at], D1 = d[at + 1], D2 = d[at + 2] }; return j.ScheduleByRef(3, 1, dependsOn); }
                case 4: { var j = new ChainGroupJob4 { D0 = d[at], D1 = d[at + 1], D2 = d[at + 2], D3 = d[at + 3] }; return j.ScheduleByRef(4, 1, dependsOn); }
                case 5: { var j = new ChainGroupJob5 { D0 = d[at], D1 = d[at + 1], D2 = d[at + 2], D3 = d[at + 3], D4 = d[at + 4] }; return j.ScheduleByRef(5, 1, dependsOn); }
                case 6: { var j = new ChainGroupJob6 { D0 = d[at], D1 = d[at + 1], D2 = d[at + 2], D3 = d[at + 3], D4 = d[at + 4], D5 = d[at + 5] }; return j.ScheduleByRef(6, 1, dependsOn); }
                case 7: { var j = new ChainGroupJob7 { D0 = d[at], D1 = d[at + 1], D2 = d[at + 2], D3 = d[at + 3], D4 = d[at + 4], D5 = d[at + 5], D6 = d[at + 6] }; return j.ScheduleByRef(7, 1, dependsOn); }
                default: { var j = new ChainGroupJob8 { D0 = d[at], D1 = d[at + 1], D2 = d[at + 2], D3 = d[at + 3], D4 = d[at + 4], D5 = d[at + 5], D6 = d[at + 6], D7 = d[at + 7] }; return j.ScheduleByRef(8, 1, dependsOn); }
            }
        }

        /// <summary>The garment surface's reach spheres for the coming frame of <paramref name="substeps"/> (the lead's rulings of 16:0x and
        /// 16:3x): per simulated particle (from <paramref name="at"/> in <paramref name="into"/>) its position X at the frame's start and its
        /// broadphase reach as the frame takes it: the contact distance max(r + gap, deep) and the travel bound (the anchor's move, |v| k h, the
        /// owner's share, 0.02); on a frame the carry rule takes the chain, the carried particle's displacement instead of the anchor's move and
        /// the owner's share (the frame's broadphase then starts from the carried place with A0 = A). Every triangle the frame's broadphase can
        /// pick is within a sphere. Call after writing the frame's inputs (A, Rot, Owner) and before the step. Returns the spheres written.</summary>
        public static int GarmentSpheres(ChainState s, in ChainSettings prm, int substeps, NativeArray<float4> into, int at)
        {
            int n = math.max(1, prm.Substeps);
            float h = prm.StepDt / n;
            float scale = math.max(1f, (float)substeps / n);
            int w = at;
            for (int c = 0; c < s.ChainCount; c++)
            {
                var rv = s.Roots[c];
                if (rv.Mode != ChainModes.Simulate) continue;
                int r = s.ChainStart[c];
                bool carry = false;
                quaternion rc = quaternion.identity;
                if (prm.CarryRule && substeps > 0)
                {
                    float dpos = math.distance(s.A[r], s.A0[r]);
                    quaternion dq = math.mul(s.Rot[r], math.conjugate(s.Rot0[r]));
                    float dang = 2f * math.atan2(math.length(dq.value.xyz), math.abs(dq.value.w));
                    carry = dpos > prm.JumpDistance * scale || dang > prm.JumpAngle * scale;
                    rc = dq;
                }
                int end = c + 1 < s.ChainCount ? s.ChainStart[c + 1] : s.Count;
                for (int i = r; i < end; i++)
                {
                    if (s.Parent[i] < 0) continue;
                    var p = s.Params[i];
                    float rad = math.max(prm.MinRadius, p.Radius * rv.ObjScale * math.max(0f, p.RadiusScale));
                    float mu = math.min(1f, math.max(0f, p.Inert * p.InertiaScale));
                    float3 x = s.X[i];
                    float travel = math.length(s.V[i]) * math.max(0, substeps) * h + 0.02f;
                    if (carry) travel += math.distance(s.A[r] + math.rotate(rc, x - s.A0[r]), x);
                    else travel += math.distance(s.A[i], s.A0[i]) + mu * math.distance(s.Owner[c], s.Owner0[c]);
                    into[w++] = new float4(x, math.max(rad + prm.GarmentGap, prm.GarmentDeep) + travel);
                }
            }
            return w - at;
        }

        /// <summary>The particles of a state whose rest segment (the animated pose now: call after writing A) is shorter than a contact
        /// distance (the lead's 17:3x ruling; hair.status's finding): <paramref name="riding"/> shorter than the radius (on their parent's target,
        /// no contacts), the returned count shorter than the garments' max(r + gap, deep) (no garment contacts; riding ones included).</summary>
        public static int ShortSegments(ChainState s, in ChainSettings prm, out int riding)
        {
            int noGarment = 0;
            riding = 0;
            for (int i = 0; i < s.Count; i++)
            {
                int j = s.Parent[i];
                var rv = s.Roots[s.ChainOf[i]];
                if (j < 0 || rv.Mode != ChainModes.Simulate) continue;
                var p = s.Params[i];
                float r = math.max(prm.MinRadius, p.Radius * rv.ObjScale * math.max(0f, p.RadiusScale));
                float len = math.distance(s.A[i], s.A[j]);
                if (len < math.max(r + prm.GarmentGap, prm.GarmentDeep)) noGarment++;
                if (len < r) riding++;
            }
            return noGarment;
        }

        /// <summary>The simulated particles of a state (the spheres <see cref="GarmentSpheres"/> writes).</summary>
        public static int SimulatedCount(ChainState s)
        {
            int k = 0;
            for (int i = 0; i < s.Count; i++) if (s.Parent[i] >= 0 && s.Roots[s.ChainOf[i]].Mode == ChainModes.Simulate) k++;
            return k;
        }

        /// <summary>The garment surface's point reach for the coming frame (the points form: the chains' X and A as the points): the largest
        /// reach of <see cref="GarmentSpheres"/>.</summary>
        public static float GarmentReach(ChainState s, in ChainSettings prm, int substeps)
        {
            var tmp = new NativeArray<float4>(math.max(1, SimulatedCount(s)), Allocator.Temp);
            try
            {
                int n = GarmentSpheres(s, prm, substeps, tmp, 0);
                float reach = 0f;
                for (int i = 0; i < n; i++) reach = math.max(reach, tmp[i].w);
                return reach;
            }
            finally { tmp.Dispose(); }
        }

        /// <summary>One frame, completed; its statistics.</summary>
        public static ChainStepStats Step(ChainState s, in ChainSettings prm, ChainCollision c, ClothWind wind, int substeps, float timeEnd)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Schedule(s, prm, c, wind, substeps, timeEnd).Complete();
            return new ChainStepStats
            {
                Substeps = substeps, Carried = s.Ints[6], Contacts = s.Ints[7], InsideGarment = s.Ints[8], Asleep = s.Ints[3] != 0,
                MaxMove = s.Stats[0], MaxStretch = s.Stats[1], MaxStretchOut = s.Stats[2],
                Ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency,
            };
        }

        /// <summary>Maps the values now (a job; the step does it by itself when they changed). For reading k, f, theta after a change.</summary>
        public static void Prepare(ChainState s, in ChainSettings prm, ChainCollision c)
        {
            new ChainPrepareJob { D = Data(s, prm, c, null, 1, 0f) }.Run();
        }

        /// <summary>The fit of many (d, e) pairs in Burst (x = alpha (-1: no target, 0: hard), y = the per-substep damping).</summary>
        public static void Fit(NativeArray<float2> de, int n, double dt, bool continuous, NativeArray<double2> into) =>
            new ChainFitJob { De = de, N = n, Dt = dt, Continuous = continuous, Out = into }.Run();

        /// <summary>The best-fit rotation in Burst.</summary>
        public static quaternion BestFit(NativeArray<float3> cur, NativeArray<float3> want, NativeArray<float> w, quaternion start)
        {
            var o = new NativeArray<quaternion>(1, Allocator.TempJob);
            try { new ChainBestFitJob { Cur = cur, Want = want, W = w, Start = start, Out = o }.Run(); return o[0]; }
            finally { o.Dispose(); }
        }
    }
}
