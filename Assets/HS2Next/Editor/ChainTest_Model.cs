// ChainTest, the model parts without a character (spec 6.9, 7): the kernel's best-fit rotation (ChainMath.BestFit, the one implementation the port
// calls; the lead's ruling 2026-11-17 14:1x) against an independent optimum (Horn's matrix solved here by cyclic Jacobi rotations in double, the
// residual from its largest eigenvalue), on random branching bones and the named edge cases (IM6's table part).
using System;
using System.Collections.Generic;
using HS2Next.ClothKernel;
using Unity.Collections;
using Unity.Mathematics;

public static partial class ChainTest
{
    /// <summary>The optimum sum w |R cur - want|^2 by Horn's matrix: its largest eigenvalue by cyclic Jacobi (written here, independent of the kernel's).</summary>
    static double KabschResidual(double[] cur, double[] want, double[] w, int n)
    {
        double sxx = 0, sxy = 0, sxz = 0, syx = 0, syy = 0, syz = 0, szx = 0, szy = 0, szz = 0, e0 = 0;
        for (int c = 0; c < n; c++)
        {
            double ax = cur[3 * c], ay = cur[3 * c + 1], az = cur[3 * c + 2], bx = want[3 * c], by = want[3 * c + 1], bz = want[3 * c + 2], k = w[c];
            sxx += k * ax * bx; sxy += k * ax * by; sxz += k * ax * bz;
            syx += k * ay * bx; syy += k * ay * by; syz += k * ay * bz;
            szx += k * az * bx; szy += k * az * by; szz += k * az * bz;
            e0 += k * (ax * ax + ay * ay + az * az + bx * bx + by * by + bz * bz);
        }
        var a = new double[4, 4]
        {
            { sxx + syy + szz, syz - szy, szx - sxz, sxy - syx },
            { syz - szy, sxx - syy - szz, sxy + syx, szx + sxz },
            { szx - sxz, sxy + syx, -sxx + syy - szz, syz + szy },
            { sxy - syx, szx + sxz, syz + szy, -sxx - syy + szz },
        };
        for (int sweep = 0; sweep < 60; sweep++)
        {
            double off = 0;
            for (int p = 0; p < 4; p++) for (int q = p + 1; q < 4; q++) off += a[p, q] * a[p, q];
            if (off < 1e-30) break;
            for (int p = 0; p < 4; p++)
                for (int q = p + 1; q < 4; q++)
                {
                    if (Math.Abs(a[p, q]) < 1e-300) continue;
                    double th = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    double t = Math.Sign(th) / (Math.Abs(th) + Math.Sqrt(th * th + 1));
                    if (th == 0) t = 1;
                    double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                    for (int k = 0; k < 4; k++)
                    {
                        double akp = a[k, p], akq = a[k, q];
                        a[k, p] = c * akp - s * akq;
                        a[k, q] = s * akp + c * akq;
                    }
                    for (int k = 0; k < 4; k++)
                    {
                        double apk = a[p, k], aqk = a[q, k];
                        a[p, k] = c * apk - s * aqk;
                        a[q, k] = s * apk + c * aqk;
                    }
                }
        }
        double lmax = Math.Max(Math.Max(a[0, 0], a[1, 1]), Math.Max(a[2, 2], a[3, 3]));
        // sum w |R a - b|^2 = sum w (|a|^2 + |b|^2) - 2 lambda_max
        return Math.Max(0, e0 - 2 * lmax);
    }

    /// <summary>v rotated by the unit quaternion q (w, x, y, z), in double.</summary>
    static void Rotate(double[] q, double vx, double vy, double vz, out double x, out double y, out double z)
    {
        double w = q[0], a = q[1], b = q[2], c = q[3];
        double tx = 2 * (b * vz - c * vy), ty = 2 * (c * vx - a * vz), tz = 2 * (a * vy - b * vx);
        x = vx + w * tx + (b * tz - c * ty);
        y = vy + w * ty + (c * tx - a * tz);
        z = vz + w * tz + (a * ty - b * tx);
    }

    /// <summary>sum w |R cur - want|^2 for the kernel's (float) rotation, in double.</summary>
    static double Residual(double[] cur, double[] want, double[] w, int n, quaternion r)
    {
        var q = new double[] { r.value.w, r.value.x, r.value.y, r.value.z };
        double l = Math.Sqrt(q[0] * q[0] + q[1] * q[1] + q[2] * q[2] + q[3] * q[3]);
        for (int i = 0; i < 4; i++) q[i] /= l;
        double s = 0;
        for (int c = 0; c < n; c++)
        {
            Rotate(q, cur[3 * c], cur[3 * c + 1], cur[3 * c + 2], out double x, out double y, out double z);
            double dx = x - want[3 * c], dy = y - want[3 * c + 1], dz = z - want[3 * c + 2];
            s += w[c] * (dx * dx + dy * dy + dz * dz);
        }
        return s;
    }

    /// <summary>The kernel's best fit of a set (from <paramref name="start"/>, or the first child's single turn).</summary>
    static quaternion KernelFit(double[] cur, double[] want, double[] w, int n, quaternion? start = null)
    {
        var a = new NativeArray<float3>(n, Allocator.TempJob); var b = new NativeArray<float3>(n, Allocator.TempJob); var k = new NativeArray<float>(n, Allocator.TempJob);
        try
        {
            for (int c = 0; c < n; c++)
            {
                a[c] = new float3((float)cur[3 * c], (float)cur[3 * c + 1], (float)cur[3 * c + 2]);
                b[c] = new float3((float)want[3 * c], (float)want[3 * c + 1], (float)want[3 * c + 2]);
                k[c] = (float)w[c];
            }
            quaternion s = start ?? (quaternion)UnityEngine.Quaternion.FromToRotation(a[0], b[0]);
            return ChainMath.BestFit(a, b, k, n, s);
        }
        finally { a.Dispose(); b.Dispose(); k.Dispose(); }
    }

    static void Headless_A_Model()
    {
        Group("IM6m", "the port's best-fit rotation (the kernel's ChainMath.BestFit, from the first child's turn) against the optimum", () =>
        {
            var rng = new System.Random(74);
            double worst = 0, worstRel = 0;
            int over = 0, cases = 3000, n2 = 0;
            for (int t = 0; t < cases; t++)
            {
                int n = 2 + rng.Next(4);
                if (n == 2) n2++;
                var cur = new double[3 * n]; var want = new double[3 * n]; var wt = new double[n];
                double ang = rng.NextDouble() * Math.PI / 3;
                double ax = rng.NextDouble() - 0.5, ay = rng.NextDouble() - 0.5, az = rng.NextDouble() - 0.5, al = Math.Sqrt(ax * ax + ay * ay + az * az);
                var rq = new[] { Math.Cos(ang / 2), Math.Sin(ang / 2) * ax / al, Math.Sin(ang / 2) * ay / al, Math.Sin(ang / 2) * az / al };
                double noise = t % 3 == 0 ? 0 : t % 3 == 1 ? 0.05 : 0.3;
                for (int c = 0; c < n; c++)
                {
                    double len = 0.3 + 1.2 * rng.NextDouble();
                    double dx = (rng.NextDouble() - 0.5) * 1.2, dy = -1, dz = (rng.NextDouble() - 0.5) * 1.2, dl = Math.Sqrt(dx * dx + dy * dy + dz * dz);
                    cur[3 * c] = dx / dl * len; cur[3 * c + 1] = dy / dl * len; cur[3 * c + 2] = dz / dl * len;
                    Rotate(rq, cur[3 * c], cur[3 * c + 1], cur[3 * c + 2], out double x, out double y, out double z);
                    double s = 1 + (rng.NextDouble() - 0.5) * 0.2;
                    want[3 * c] = x * s + (rng.NextDouble() - 0.5) * noise * len;
                    want[3 * c + 1] = y * s + (rng.NextDouble() - 0.5) * noise * len;
                    want[3 * c + 2] = z * s + (rng.NextDouble() - 0.5) * noise * len;
                    wt[c] = len;
                }
                var q = KernelFit(cur, want, wt, n);
                double res = Residual(cur, want, wt, n, q), opt = KabschResidual(cur, want, wt, n);
                double d = Math.Abs(res - opt);
                double scale = 0;
                for (int c = 0; c < n; c++) scale += wt[c] * (want[3 * c] * want[3 * c] + want[3 * c + 1] * want[3 * c + 1] + want[3 * c + 2] * want[3 * c + 2]);
                worst = Math.Max(worst, d); worstRel = Math.Max(worstRel, d / scale);
                if (d > 1e-4) over++;
            }
            Check($"random branching bones: the residual equals the optimum within 1e-4 (present: {cases} sets, {n2} of two children)", over == 0,
                  $"worst |residual - optimum| {G(worst)} (relative {G(worstRel)}), over 1e-4: {over}");
            // edge 1: children exactly in a line (an eigenvalue tie: the turn about their line is free)
            {
                var cur = new double[] { 0, -0.5, 0, 0, -1.0, 0, 0, -1.5, 0 };
                var rq = new[] { Math.Cos(0.35), Math.Sin(0.35), 0, 0 };
                var want = new double[9];
                for (int c = 0; c < 3; c++) Rotate(rq, cur[3 * c], cur[3 * c + 1], cur[3 * c + 2], out want[3 * c], out want[3 * c + 1], out want[3 * c + 2]);
                want[0] += 0.05; want[5] -= 0.04;
                var wt = new double[] { 0.5, 1.0, 1.5 };
                var q = KernelFit(cur, want, wt, 3);
                double res = Residual(cur, want, wt, 3, q), opt = KabschResidual(cur, want, wt, 3);
                Check("children exactly in a line (an eigenvalue tie): any optimum, the residual equals the optimum within 1e-4", Math.Abs(res - opt) <= 1e-4, $"residual {G(res)}, optimum {G(opt)}");
            }
            // edge 2: a start normal to the dominant eigenvector (a half turn about x; the start the identity): the guard takes the power's largest column
            {
                var cur = new double[] { 0.2, -1, 0.1, -0.3, -0.8, 0.2, 0.1, -0.6, -0.4 };
                var rq = new double[] { 0, 1, 0, 0 };
                var want = new double[9];
                for (int c = 0; c < 3; c++) Rotate(rq, cur[3 * c], cur[3 * c + 1], cur[3 * c + 2], out want[3 * c], out want[3 * c + 1], out want[3 * c + 2]);
                var wt = new double[] { 1, 1, 1 };
                var q = KernelFit(cur, want, wt, 3, quaternion.identity);
                double res = Residual(cur, want, wt, 3, q), start = Residual(cur, want, wt, 3, quaternion.identity);
                Check($"a start normal to the optimum reaches it (present: the start's residual {G(start)} > 1)", res <= 1e-4 && start > 1, $"residual {G(res)}, q ({F(q.value.w)}, {F(q.value.x)}, {F(q.value.y)}, {F(q.value.z)})");
            }
        });
    }
}
