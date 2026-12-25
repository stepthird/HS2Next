// The kernel's arithmetic, called from the Burst jobs (and from the tests through jobs): the XPBD update of a distance and
// a dihedral constraint (Macklin, Mueller, Chentanez 2016; the dihedral angle of Mueller et al. 2007 with its gradient
// derived from d = n1 . n2), the closest point on a triangle (Ericson 2005, 5.1.5), the solid angle of a triangle
// (the generalised winding number, Jacobson et al. 2013), shape distances, the field's trilinear sample and its analytic
// gradient, and position-based friction (Macklin et al. 2014, 6.1).
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    public static class ClothMath
    {
        public const float FourPi = 12.566370614359172f;

        /// <summary>The shortest-arc rotation that turns unit vector <paramref name="a"/> into unit vector <paramref name="b"/>.</summary>
        public static quaternion FromTo(float3 a, float3 b)
        {
            float d = math.dot(a, b);
            if (d < -0.999999f)
            {
                // opposite: half a turn about any axis perpendicular to a
                float3 axis = math.cross(new float3(1f, 0f, 0f), a);
                if (math.lengthsq(axis) < 1e-12f) axis = math.cross(new float3(0f, 1f, 0f), a);
                axis = math.normalize(axis);
                return new quaternion(axis.x, axis.y, axis.z, 0f);
            }
            float3 c = math.cross(a, b);
            return math.normalize(new quaternion(c.x, c.y, c.z, 1f + d));
        }

        // ------------------------------------------------------------ constraints

        /// <summary>
        /// One XPBD update of the distance constraint C = |xi - xj| - rest with λ = 0 before it (one iteration per substep,
        /// λ reset per substep): Δλ = -C / (wi + wj + α/h²), Δxi = wi n Δλ, Δxj = -wj n Δλ. False when nothing moves.
        /// </summary>
        public static bool Distance(float3 xi, float3 xj, float wi, float wj, float rest, float alphaTilde, out float dLambda, out float3 dxi, out float3 dxj)
        {
            dLambda = 0f; dxi = dxj = float3.zero;
            float3 d = xi - xj;
            float len = math.length(d);
            float denom = wi + wj + alphaTilde;
            if (len < 1e-12f || denom <= 0f) return false;
            float3 n = d / len;
            float c = len - rest;
            dLambda = -c / denom;
            dxi = wi * dLambda * n;
            dxj = -wj * dLambda * n;
            return true;
        }

        /// <summary>
        /// The dihedral angle of the triangles (p1, p2, p3) and (p1, p2, p4) over their shared edge p1 p2:
        /// acos(n1 . n2) with n1 = e x a / |e x a|, n2 = e x b / |e x b| (e = p2 - p1, a = p3 - p1, b = p4 - p1).
        /// False when a triangle is degenerate.
        /// </summary>
        public static bool DihedralAngle(float3 p1, float3 p2, float3 p3, float3 p4, out float angle)
        {
            double3 e = (double3)p2 - p1, a = (double3)p3 - p1, b = (double3)p4 - p1;
            double3 u = math.cross(e, a), v = math.cross(e, b);
            double lu = math.length(u), lv = math.length(v);
            angle = 0f;
            if (lu < 1e-12 || lv < 1e-12) return false;
            double d = math.clamp(math.dot(u / lu, v / lv), -1.0, 1.0);
            angle = (float)math.acos(d);
            return true;
        }

        /// <summary>
        /// One XPBD update of the dihedral constraint C = acos(d) - rest (λ = 0 before it). With q_i = ∂d/∂p_i and
        /// s = sqrt(1 - d²): ∇C_i = -q_i / s, Δλ = -C s² / (Σ w_i |q_i|² + α̃ s²), Δp_i = w_i ∇C_i Δλ = w_i q_i C s / (Σ w|q|² + α̃ s²)
        /// (the same update written without dividing by s). Computed in double (the gradient's q1 = -(q2 + q3 + q4) cancels);
        /// false when nothing moves.
        /// </summary>
        public static bool Dihedral(float3 p1, float3 p2, float3 p3, float3 p4, float w1, float w2, float w3, float w4, float rest, float alphaTilde,
                                    out float dLambda, out float3 d1, out float3 d2, out float3 d3, out float3 d4)
        {
            dLambda = 0f; d1 = d2 = d3 = d4 = float3.zero;
            double3 e = (double3)p2 - p1, a = (double3)p3 - p1, b = (double3)p4 - p1;
            double3 u = math.cross(e, a), v = math.cross(e, b);
            double lu = math.length(u), lv = math.length(v);
            if (lu < 1e-12 || lv < 1e-12) return false;
            double3 n1 = u / lu, n2 = v / lv;
            double d = math.clamp(math.dot(n1, n2), -1.0, 1.0);
            // ∂d/∂u and ∂d/∂v
            double3 g1 = (n2 - d * n1) / lu;
            double3 g2 = (n1 - d * n2) / lv;
            // u = e x a, v = e x b: ∂d/∂e = a x g1 + b x g2, ∂d/∂a = g1 x e, ∂d/∂b = g2 x e
            double3 q2 = math.cross(a, g1) + math.cross(b, g2);
            double3 q3 = math.cross(g1, e);
            double3 q4 = math.cross(g2, e);
            double3 q1 = -(q2 + q3 + q4);
            double s2 = math.max(0.0, 1.0 - d * d);
            double s = math.sqrt(s2);
            double c = math.acos(d) - (double)rest;
            double sum = w1 * math.lengthsq(q1) + w2 * math.lengthsq(q2) + w3 * math.lengthsq(q3) + w4 * math.lengthsq(q4);
            double denom = sum + (double)alphaTilde * s2;
            if (denom <= 1e-30) return false;
            dLambda = (float)(-c * s2 / denom);
            double k = c * s / denom;
            d1 = (float3)(w1 * k * q1); d2 = (float3)(w2 * k * q2); d3 = (float3)(w3 * k * q3); d4 = (float3)(w4 * k * q4);
            return true;
        }

        // ------------------------------------------------------------ geometry

        /// <summary>The closest point of triangle abc to p (Ericson 5.1.5) and its barycentric weights (u for a, v for b, w for c).</summary>
        public static float3 ClosestOnTriangle(float3 p, float3 a, float3 b, float3 c, out float3 bary)
        {
            float3 ab = b - a, ac = c - a, ap = p - a;
            float d1 = math.dot(ab, ap), d2 = math.dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) { bary = new float3(1f, 0f, 0f); return a; }
            float3 bp = p - b;
            float d3 = math.dot(ab, bp), d4 = math.dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) { bary = new float3(0f, 1f, 0f); return b; }
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f)
            {
                float v = d1 / (d1 - d3);
                bary = new float3(1f - v, v, 0f);
                return a + v * ab;
            }
            float3 cp = p - c;
            float d5 = math.dot(ab, cp), d6 = math.dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) { bary = new float3(0f, 0f, 1f); return c; }
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f)
            {
                float w = d2 / (d2 - d6);
                bary = new float3(1f - w, 0f, w);
                return a + w * ac;
            }
            float va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f)
            {
                float w = (d4 - d3) / ((d4 - d3) + (d5 - d6));
                bary = new float3(0f, 1f - w, w);
                return b + w * (c - b);
            }
            float denom = 1f / (va + vb + vc);
            float vv = vb * denom, ww = vc * denom;
            bary = new float3(1f - vv - ww, vv, ww);
            return a + ab * vv + ac * ww;
        }

        /// <summary>The solid angle of triangle abc seen from q (Van Oosterom and Strackee); positive when the triangle's
        /// normal (b - a) x (c - a) points away from q. Divided by 4π it is the triangle's share of the winding number.</summary>
        public static float SolidAngle(float3 q, float3 a, float3 b, float3 c)
        {
            float3 ra = a - q, rb = b - q, rc = c - q;
            float la = math.length(ra), lb = math.length(rb), lc = math.length(rc);
            float det = math.dot(ra, math.cross(rb, rc));
            float den = la * lb * lc + math.dot(ra, rb) * lc + math.dot(rb, rc) * la + math.dot(rc, ra) * lb;
            return 2f * math.atan2(det, den);
        }

        /// <summary>The barycentric weights of the projection of p onto the plane of abc, and the plane's unit normal
        /// ((b - a) x (c - a)); false for a degenerate triangle.</summary>
        public static bool PlaneProject(float3 p, float3 a, float3 b, float3 c, out float3 n, out float3 bary, out float dist)
        {
            float3 ab = b - a, ac = c - a;
            float3 nn = math.cross(ab, ac);
            float l2 = math.lengthsq(nn);
            n = float3.zero; bary = float3.zero; dist = 0f;
            if (l2 < 1e-24f) return false;
            float l = math.sqrt(l2);
            n = nn / l;
            float3 ap = p - a;
            dist = math.dot(ap, n);
            float3 pp = ap - dist * n;
            // barycentric of pp in (ab, ac)
            float d00 = math.dot(ab, ab), d01 = math.dot(ab, ac), d11 = math.dot(ac, ac);
            float d20 = math.dot(pp, ab), d21 = math.dot(pp, ac);
            float den = d00 * d11 - d01 * d01;
            if (math.abs(den) < 1e-30f) return false;
            float v = (d11 * d20 - d01 * d21) / den;
            float w = (d00 * d21 - d01 * d20) / den;
            bary = new float3(1f - v - w, v, w);
            return true;
        }

        // ------------------------------------------------------------ shapes

        /// <summary>The signed distance of p to a shape (negative inside) and the outward unit normal there.</summary>
        public static float ShapeDistance(in ClothShape s, float3 p, out float3 n)
        {
            if (s.Kind == ClothShape.Box)
            {
                quaternion inv = math.conjugate(s.Rotation);
                float3 l = math.mul(inv, p - s.Center);
                float3 q = math.abs(l) - s.HalfExtents;
                float3 qp = math.max(q, 0f);
                float outside = math.length(qp);
                float inside = math.min(math.cmax(q), 0f);
                float3 sg = math.select(new float3(-1f), new float3(1f), l >= 0f);
                float3 nl;
                if (outside > 0f) nl = qp * sg / outside;
                else if (q.x >= q.y && q.x >= q.z) nl = new float3(sg.x, 0f, 0f);
                else if (q.y >= q.z) nl = new float3(0f, sg.y, 0f);
                else nl = new float3(0f, 0f, sg.z);
                n = math.mul(s.Rotation, nl);
                return outside + inside;
            }
            float3 c = s.Center;
            if (s.Kind == ClothShape.Capsule)
            {
                float3 axis = math.mul(s.Rotation, new float3(0f, 1f, 0f));
                float t = math.clamp(math.dot(p - s.Center, axis), -s.HalfLength, s.HalfLength);
                c = s.Center + axis * t;
            }
            float3 v = p - c;
            float len = math.length(v);
            n = len > 1e-12f ? v / len : new float3(0f, 1f, 0f);
            return len - s.Radius;
        }

        /// <summary>How far the shape's material point at p moved since the previous pose.</summary>
        public static float3 ShapeMotion(in ClothShape s, float3 p)
        {
            float3 l = math.mul(math.conjugate(s.Rotation), p - s.Center);
            float3 prev = s.PrevCenter + math.mul(s.PrevRotation, l);
            return p - prev;
        }

        // ------------------------------------------------------------ fields

        /// <summary>
        /// The trilinear distance at a point of the field's space and its gradient from the cell's analytic derivative;
        /// false outside the grid.
        /// </summary>
        public static bool SampleLocal(in ClothFieldDesc f, float3 p, out float d, out float3 grad)
        {
            d = 0f; grad = float3.zero;
            float3 g = (p - f.Origin) / f.Voxel;
            int3 i0 = (int3)math.floor(g);
            if (math.any(i0 < 0) || math.any(i0 >= f.Dims - 1)) return false;
            float3 t = g - i0;
            int sx = 1, sy = f.Dims.x, sz = f.Dims.x * f.Dims.y;
            int b = i0.x + i0.y * sy + i0.z * sz;
            float c000 = f.Grid[b], c100 = f.Grid[b + sx], c010 = f.Grid[b + sy], c110 = f.Grid[b + sx + sy];
            float c001 = f.Grid[b + sz], c101 = f.Grid[b + sx + sz], c011 = f.Grid[b + sy + sz], c111 = f.Grid[b + sx + sy + sz];
            float ux = 1f - t.x, uy = 1f - t.y, uz = 1f - t.z;
            float c00 = c000 * ux + c100 * t.x, c10 = c010 * ux + c110 * t.x, c01 = c001 * ux + c101 * t.x, c11 = c011 * ux + c111 * t.x;
            float c0 = c00 * uy + c10 * t.y, c1 = c01 * uy + c11 * t.y;
            d = c0 * uz + c1 * t.z;
            float gx = (uy * uz * (c100 - c000) + t.y * uz * (c110 - c010) + uy * t.z * (c101 - c001) + t.y * t.z * (c111 - c011));
            float gy = (ux * uz * (c010 - c000) + t.x * uz * (c110 - c100) + ux * t.z * (c011 - c001) + t.x * t.z * (c111 - c101));
            float gz = (ux * uy * (c001 - c000) + t.x * uy * (c101 - c100) + ux * t.y * (c011 - c010) + t.x * t.y * (c111 - c110));
            grad = new float3(gx, gy, gz) / f.Voxel;
            return true;
        }

        /// <summary>The field's distance and world gradient at a world point; false outside the grid or beyond the band.</summary>
        public static bool SampleWorld(in ClothFieldDesc f, float3 pw, out float d, out float3 gradWorld)
        {
            float3 p = math.transform(f.WorldToField, pw);
            gradWorld = float3.zero;
            if (!SampleLocal(f, p, out d, out float3 g)) return false;
            if (d <= -f.Band || d >= f.Band) return false;
            gradWorld = math.rotate(f.FieldToWorld, g);
            return true;
        }

        /// <summary>How far the field's material point at a world point moved since the field's previous placement.</summary>
        public static float3 FieldMotion(in ClothFieldDesc f, float3 pw)
        {
            float3 l = math.transform(f.WorldToField, pw);
            return pw - math.transform(f.PrevFieldToWorld, l);
        }

        // ------------------------------------------------------------ friction

        /// <summary>
        /// Position-based friction after a contact pushed x out by <paramref name="depth"/> along n: the tangential
        /// displacement over the substep relative to the collider is removed when it is under μs depth, else scaled by
        /// min(μk depth / |Δt|, 1).
        /// </summary>
        public static float3 Friction(float3 x, float3 p, float3 n, float depth, float3 colliderMove, float mus, float muk)
        {
            float3 dx = (x - p) - colliderMove;
            float3 dt = dx - math.dot(dx, n) * n;
            float lt = math.length(dt);
            if (lt <= 0f) return x;
            if (lt < mus * depth) return x - dt;
            return x - dt * math.min(muk * depth / lt, 1f);
        }
    }
}
