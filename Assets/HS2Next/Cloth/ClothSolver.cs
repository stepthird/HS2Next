// The XPBD step of one instance (Macklin et al. 2016; small steps, Macklin et al. 2019): n substeps of one iteration each,
// λ reset every substep, velocity from the position change. Substep order: predict, stretch, stretch limit, bending (or
// a chain's second-neighbour distances), long-range attachments, seams (each breaks when its stretch ratio, read before its
// projection, exceeds its break) and island attach, grabs, max distance, contacts (fields, shapes, floor, layers) with
// friction and pre-stabilization, self-collision, velocity, the instance's sleep.
// Two layouts give the same bits: one job for the whole step, or colour batches as parallel jobs in one dependency chain;
// both call the same functions of ClothSubstep in the same order, and the constraints of a batch share no particle.
using System;
using System.Diagnostics;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>Everything one substep reads and writes, with the per-element functions both layouts call.</summary>
    public struct ClothSubstep
    {
        // values
        public ClothParams Prm;
        public float H, InvH, DampFactor;
        public float3 G;
        public float AlphaStretch, AlphaBend, AlphaAttach, AlphaSeam, AlphaDist2, H2;
        /// <summary>The share of a moving collider's motion one substep sees (1 / substeps of the frame).</summary>
        public float MotionScale;
        public int Particles;
        public bool StretchLimitOn, LongRangeOn;

        // graph
        [ReadOnly] public NativeArray<int2> Edges;
        [ReadOnly] public NativeArray<float> EdgeRest;
        [ReadOnly] public NativeArray<int> EdgeOrder, EdgeStart;
        [ReadOnly] public NativeArray<int4> Bends;
        [ReadOnly] public NativeArray<float> BendRest;
        [ReadOnly] public NativeArray<int> BendOrder, BendStart;
        [ReadOnly] public NativeArray<int2> Attach;
        [ReadOnly] public NativeArray<float> AttachRest;
        [ReadOnly] public NativeArray<int> AttachOrder, AttachStart;
        [ReadOnly] public NativeArray<int2> Dist2;
        [ReadOnly] public NativeArray<float> Dist2Rest;
        [ReadOnly] public NativeArray<int> Dist2Order, Dist2Start;
        [ReadOnly] public NativeArray<int3> Tris;
        [ReadOnly] public NativeArray<int> RingStart, Ring, ExclStart, Excl;
        public float MeanEdge;

        // state
        [NativeDisableParallelForRestriction] public NativeArray<float3> X, P, V, X0;
        [ReadOnly] public NativeArray<float3> Anchor, AnchorOut;
        [ReadOnly] public NativeArray<float> InvMass, MaxDistance;
        [NativeDisableParallelForRestriction] public NativeArray<byte> Flags;
        [NativeDisableParallelForRestriction] public NativeArray<int> Sleep;
        [ReadOnly] public NativeArray<int> LraTarget;
        [ReadOnly] public NativeArray<float> LraRest, ContactTarget;
        [NativeDisableParallelForRestriction] public NativeArray<float3> Accum;
        [NativeDisableParallelForRestriction] public NativeArray<int> AccumCount;
        [NativeDisableParallelForRestriction] public NativeArray<UnsafeList<int>> SelfHash;
        [NativeDisableParallelForRestriction] public NativeArray<UnsafeList<int3>> SelfHashCell;
        [NativeDisableParallelForRestriction] public NativeArray<float> Stats;

        // seams
        [ReadOnly] public NativeArray<int2> SeamPairs;
        [ReadOnly] public NativeArray<float> SeamRest, SeamBreak;
        [ReadOnly] public NativeArray<byte> SeamKind;
        [NativeDisableParallelForRestriction] public NativeArray<byte> SeamBroken;
        [ReadOnly] public NativeArray<int> SeamOrder, SeamStart;

        // grabs
        [ReadOnly] public NativeArray<int> GrabStart, GrabParticle;
        [ReadOnly] public NativeArray<float> GrabWeight, GrabCompliance;
        [ReadOnly] public NativeArray<float3> GrabOffset, GrabTarget0, GrabTarget1;
        [NativeDisableParallelForRestriction] public NativeArray<float> GrabForce;

        // collision
        [ReadOnly] public NativeArray<ClothFieldDesc> Fields;
        [ReadOnly] public NativeArray<ClothShape> Shapes;
        public ClothFloorDesc Floor;
        [ReadOnly] public NativeArray<float> FloorHeights;
        [ReadOnly] public NativeArray<float3> LayerPos, LayerOut;
        [ReadOnly] public NativeArray<int3> LayerTri;
        [ReadOnly] public NativeArray<UnsafeList<int>> LayerHash;
        [ReadOnly] public NativeArray<UnsafeList<int3>> LayerHashCell;
        [ReadOnly] public NativeArray<float> LayerInfo;

        // the edit solve (the drape tools): where frozen particles are held, the stretch and bending rests of an edit solve
        [ReadOnly] public NativeArray<float3> Hold;
        [ReadOnly] public NativeArray<float> EdgeTarget, BendTarget;
        [ReadOnly] public NativeArray<float> AttachTarget;

        /// <summary>The friction against fields, the floor and the lower layers: the override's when it is set, else the instance's.</summary>
        float MuS => Prm.OverrideFriction ? Prm.OverrideStaticFriction : Prm.StaticFriction;
        float MuK => Prm.OverrideFriction ? Prm.OverrideKineticFriction : Prm.KineticFriction;

        float WEff(int i) => (Flags[i] & (ClothFlags.Pinned | ClothFlags.Asleep | ClothFlags.Frozen)) != 0 ? 0f : InvMass[i];
        bool Asleep(int i) => (Flags[i] & ClothFlags.Asleep) != 0;

        // ------------------------------------------------------------ step begin / end

        public void Begin(int i) => X0[i] = X[i];

        /// <summary>Step statistics in index order: the largest move over the step, awake and free particles.</summary>
        public void End()
        {
            float max = 0f;
            int awake = 0, free = 0;
            for (int i = 0; i < Particles; i++)
            {
                float m = math.distance(X[i], X0[i]);
                if (m > max) max = m;
                if (InvMass[i] > 0f && (Flags[i] & (ClothFlags.Pinned | ClothFlags.Frozen)) == 0) { free++; if (!Asleep(i)) awake++; }
            }
            // seams of kind KindStepEnd (fastened buttons) test their break here, on the step's end positions
            for (int s = 0; s < SeamBroken.Length; s++)
            {
                if (SeamBroken[s] != 0 || SeamKind[s] != ClothSeams.KindStepEnd) continue;
                int2 e = SeamPairs[s];
                if (math.distance(X[e.x], X[e.y]) / math.max(SeamRest[s], 1e-4f) > SeamBreak[s]) SeamBroken[s] = 1;
            }
            Stats[0] = max; Stats[1] = awake; Stats[2] = free;
        }

        // ------------------------------------------------------------ per particle

        public void Predict(int i)
        {
            byte f = Flags[i];
            float3 x = X[i];
            P[i] = x;
            if ((f & ClothFlags.Pinned) != 0 || InvMass[i] <= 0f) { X[i] = Anchor[i]; return; }
            if ((f & ClothFlags.Frozen) != 0) { X[i] = Hold[i]; V[i] = float3.zero; return; }
            if ((f & ClothFlags.Asleep) != 0) { V[i] = float3.zero; return; }
            float3 v = (Prm.QuasiStatic ? float3.zero : V[i]) + G * H;
            v *= DampFactor;
            V[i] = v;
            X[i] = x + H * v;
        }

        // ------------------------------------------------------------ constraints (one per call; a batch shares no particle)

        void ApplyDistance(int a, int b, float rest, float alphaTilde, bool limitOnly, float limitRest, float give = 0f)
        {
            float3 xa = X[a], xb = X[b];
            float target = limitOnly ? limitRest : rest;
            if (limitOnly && math.distance(xa, xb) <= limitRest) return;
            float wa = WEff(a), wb = WEff(b);
            if (wa + wb <= 0f) return;
            if (ClothMath.Distance(xa, xb, wa, wb, target, alphaTilde, out float dl, out float3 da, out float3 db))
            {
                // the compression allowance: a constraint shorter than its rest (Δλ > 0) corrects only (1 - give) of its error
                if (give > 0f && dl > 0f) { float k = 1f - give; da *= k; db *= k; }
                X[a] = xa + da;
                X[b] = xb + db;
            }
        }

        /// <summary>An edge's stretch rest: the edit solve's target when it is used, else the graph's rest.</summary>
        float StretchRest(int c) => Prm.UseEdgeTarget ? EdgeTarget[c] : EdgeRest[c];

        public void Stretch(int c) { int2 e = Edges[c]; ApplyDistance(e.x, e.y, StretchRest(c), AlphaStretch, false, 0f, Prm.Compression); }

        public void StretchLimit(int c) { int2 e = Edges[c]; float rest = StretchRest(c); ApplyDistance(e.x, e.y, rest, 0f, true, rest * (1f + Prm.StretchLimit)); }

        public void AttachC(int c) { int2 e = Attach[c]; ApplyDistance(e.x, e.y, Prm.UseAttachTarget ? AttachTarget[c] : AttachRest[c], AlphaAttach, false, 0f); }

        public void Dist2C(int c) { int2 e = Dist2[c]; ApplyDistance(e.x, e.y, Dist2Rest[c], AlphaDist2, false, 0f); }

        /// <summary>A seam: its stretch ratio |x_i - x_j| / max(L, 1e-4), read now (after the projections before it in the
        /// substep), breaks it when over its break (never solved again); else it is projected. A seam of kind
        /// <see cref="ClothSeams.KindStepEnd"/> is projected without the test (<see cref="End"/> tests it).</summary>
        public void SeamC(int c)
        {
            if (SeamBroken[c] != 0) return;
            int2 e = SeamPairs[c];
            if (SeamKind[c] != ClothSeams.KindStepEnd)
            {
                float ratio = math.distance(X[e.x], X[e.y]) / math.max(SeamRest[c], 1e-4f);
                if (ratio > SeamBreak[c]) { SeamBroken[c] = 1; return; }
            }
            ApplyDistance(e.x, e.y, SeamRest[c], AlphaSeam, false, 0f);
        }

        public void Bend(int c)
        {
            int4 q = Bends[c];
            float3 p1 = X[q.x], p2 = X[q.y], p3 = X[q.z], p4 = X[q.w];
            float w1 = WEff(q.x), w2 = WEff(q.y), w3 = WEff(q.z), w4 = WEff(q.w);
            if (w1 + w2 + w3 + w4 <= 0f) return;
            float rest = Prm.UseBendTarget ? BendTarget[c] : BendRest[c];
            if (ClothMath.Dihedral(p1, p2, p3, p4, w1, w2, w3, w4, rest, AlphaBend, out _, out float3 d1, out float3 d2, out float3 d3, out float3 d4))
            {
                X[q.x] = p1 + d1; X[q.y] = p2 + d2; X[q.z] = p3 + d3; X[q.w] = p4 + d4;
            }
        }

        /// <summary>A free particle's long-range attachment: max(0, |x_i - x_k| - G_ik) with the pinned particle k fixed.</summary>
        public void LongRange(int i)
        {
            int k = LraTarget[i];
            if (k < 0) return;
            float3 xi = X[i], xk = X[k];
            float3 d = xi - xk;
            float len = math.length(d);
            float over = len - LraRest[i];
            if (over <= 0f || len < 1e-12f) return;
            float3 corr = -over * d / len;
            if (WEff(i) <= 0f) return;
            X[i] = xi + corr;
        }

        /// <summary>Grab g pulls its particles towards the target (interpolated over the step's substeps) plus their offsets;
        /// its force is the summed |λ| / h².</summary>
        public void Grab(int g, float frac)
        {
            float3 t = math.lerp(GrabTarget0[g], GrabTarget1[g], frac);
            float force = 0f;
            for (int k = GrabStart[g]; k < GrabStart[g + 1]; k++)
            {
                int i = GrabParticle[k];
                float w = WEff(i);
                float wt = GrabWeight[k];
                if (w <= 0f || wt <= 0f) continue;
                float3 target = t + GrabOffset[k];
                float3 d = X[i] - target;
                float len = math.length(d);
                if (len < 1e-12f) continue;
                float alpha = GrabCompliance[g] / wt / H2;
                float dl = -len / (w + alpha);
                X[i] = X[i] + w * dl * d / len;
                force += math.abs(dl);
            }
            GrabForce[g] = force / H2;
        }

        /// <summary>Max distance to the anchor (a', or a; none when lifted or for a detached particle), then contacts with fields,
        /// shapes, floor and layers, each with friction. Pinned, frozen and sleeping particles are not projected.</summary>
        public void Contacts(int i)
        {
            byte f = Flags[i];
            if ((f & (ClothFlags.Pinned | ClothFlags.Frozen)) != 0 || InvMass[i] <= 0f || Asleep(i)) return;
            float3 x = X[i];
            float3 a = AnchorOut[i];
            float r = MaxDistance[i];
            // max distance (a detached particle, 7.3, has none)
            float3 d = x - a;
            float len = math.length(d);
            if (!Prm.MaxDistanceLifted && (f & ClothFlags.Detached) == 0 && len > r && len > 0f) x = a + d * (r / len);
            float3 p = P[i];
            x = Collide(x, ref p, Prm.PreStabilize, ContactTarget[i]);
            X[i] = x;
            if (Prm.PreStabilize) P[i] = p;
        }

        /// <summary>The contacts of one position x (substep start p) with friction; with <paramref name="pre"/> a push that
        /// resolves a penetration p already had moves p by as much (up to that penetration). A body field's contact distance
        /// is <paramref name="bodyTarget"/> with the relative contact.</summary>
        float3 Collide(float3 x, ref float3 p, bool pre, float bodyTarget)
        {
            // fields
            float full = Prm.SkinOffset + Prm.ContactOffset;
            for (int k = 0; k < Fields.Length; k++)
            {
                var f = Fields[k];
                float target = f.Body != 0 && Prm.RelativeContact ? math.min(full, bodyTarget) : full;
                if (!ClothMath.SampleWorld(f, x, out float dist, out float3 grad) || dist >= target) continue;
                float gl = math.length(grad);
                if (gl < 1e-12f) continue;
                float3 n = grad / gl;
                float depth = target - dist;
                x += n * depth;
                if (pre && ClothMath.SampleWorld(f, p, out float dp, out _) && dp < target) p += n * math.min(depth, target - dp);
                x = ClothMath.Friction(x, p, n, depth, ClothMath.FieldMotion(f, x) * MotionScale, MuS, MuK);
            }
            // shapes
            for (int k = 0; k < Shapes.Length; k++)
            {
                var s = Shapes[k];
                float dist = ClothMath.ShapeDistance(s, x, out float3 n);
                if (dist >= Prm.ContactOffset) continue;
                float depth = Prm.ContactOffset - dist;
                x += n * depth;
                if (pre)
                {
                    float dp = ClothMath.ShapeDistance(s, p, out _);
                    if (dp < Prm.ContactOffset) p += n * math.min(depth, Prm.ContactOffset - dp);
                }
                x = ClothMath.Friction(x, p, n, depth, ClothMath.ShapeMotion(s, x) * MotionScale, s.StaticFriction, s.KineticFriction);
            }
            // floor
            if (Floor.On && FloorHeight(x, out float h))
            {
                float want = h + Prm.ContactOffset;
                if (x.y < want)
                {
                    float depth = want - x.y;
                    x.y = want;
                    if (pre && FloorHeight(p, out float hp) && p.y < hp + Prm.ContactOffset) p.y += math.min(depth, hp + Prm.ContactOffset - p.y);
                    x = ClothMath.Friction(x, p, new float3(0f, 1f, 0f), depth, float3.zero, MuS, MuK);
                }
            }
            // the lower layers' surface (one way)
            if (LayerTri.Length > 0) x = LayerContact(x, p);
            return x;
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

        float3 LayerContact(float3 x, float3 p)
        {
            float cell = LayerInfo[0];
            int mask = (int)LayerInfo[1];
            var start = LayerHash[0];
            var entry = LayerHash[1];
            var cells = LayerHashCell[0];
            float gap = Prm.LayerGap + Prm.Thickness;
            int3 c = (int3)math.floor(x / cell);
            int bk = ClothCollision.Bucket(c, mask);
            float best = 0f;
            float3 bn = float3.zero;
            for (int k = start[bk]; k < start[bk + 1]; k++)
            {
                if (math.any(cells[k] != c)) continue;
                int3 t = LayerTri[entry[k]];
                if (!ClothMath.PlaneProject(x, LayerPos[t.x], LayerPos[t.y], LayerPos[t.z], out float3 n, out float3 bary, out float dist)) continue;
                if (math.any(bary < 0f)) continue;
                if (math.dot(n, LayerOut[entry[k]]) < 0f) { n = -n; dist = -dist; }
                if (dist >= gap || dist <= -Prm.LayerDepth) continue;
                float push = gap - dist;
                if (push > best) { best = push; bn = n; }
            }
            if (best > 0f)
            {
                x += bn * best;
                x = ClothMath.Friction(x, p, bn, best, float3.zero, MuS, MuK);
            }
            return x;
        }

        // ------------------------------------------------------------ self-collision (one thread in both layouts)

        bool Neighbour(int a, int b)
        {
            int l = RingStart[a], h = RingStart[a + 1] - 1;
            while (l <= h)
            {
                int m = (l + h) >> 1;
                int v = Ring[m];
                if (v == b) return true;
                if (v < b) l = m + 1; else h = m - 1;
            }
            return false;
        }

        bool ShareNeighbour(int a, int b)
        {
            int i = RingStart[a], ie = RingStart[a + 1], j = RingStart[b], je = RingStart[b + 1];
            while (i < ie && j < je)
            {
                int va = Ring[i], vb = Ring[j];
                if (va == vb) return true;
                if (va < vb) i++; else j++;
            }
            return false;
        }

        /// <summary>True when triangle t is in particle q's rest-proximity exclusion.</summary>
        bool Excluded(int q, int t)
        {
            int l = ExclStart[q], h = ExclStart[q + 1] - 1;
            while (l <= h)
            {
                int m = (l + h) >> 1;
                int v = Excl[m];
                if (v == t) return true;
                if (v < t) l = m + 1; else h = m - 1;
            }
            return false;
        }

        /// <summary>True when particle t is within two edges of q.</summary>
        bool Near(int q, int t) => t == q || Neighbour(q, t) || ShareNeighbour(q, t);

        /// <summary>
        /// Every particle against the instance's triangles that are not within two edges of it and not in its rest-proximity
        /// exclusion (pairs already closer than 1.5 x the thickness in the reference shape): a point within the thickness
        /// of a triangle's plane over the triangle is pushed to the thickness on the side it was on at the substep's start,
        /// the triangle's particles taking the opposite share by inverse mass (Bridson et al. 2002, proximity). Corrections
        /// are summed per particle in (particle, triangle) order and applied averaged (Jacobi) times the relaxation (SOR,
        /// Macklin et al. 2014).
        /// </summary>
        public void SelfCollision()
        {
            int nt = Tris.Length;
            if (nt == 0) return;
            float cell = math.max(Prm.SelfCellFactor * MeanEdge, Prm.Thickness * 2f);
            var start = SelfHash[0]; var entry = SelfHash[1]; var cells = SelfHashCell[0];
            ClothCollision.BuildTriangleHash(X, Tris, cell, Prm.Thickness, ref start, ref entry, ref cells, out int mask);
            SelfHash[0] = start; SelfHash[1] = entry; SelfHashCell[0] = cells;
            for (int i = 0; i < Particles; i++) { Accum[i] = float3.zero; AccumCount[i] = 0; }
            float th = Prm.Thickness;
            for (int q = 0; q < Particles; q++)
            {
                float3 xq = X[q];
                int3 c = (int3)math.floor(xq / cell);
                int bk = ClothCollision.Bucket(c, mask);
                for (int k = start[bk]; k < start[bk + 1]; k++)
                {
                    if (math.any(cells[k] != c)) continue;
                    int3 t = Tris[entry[k]];
                    if (t.x == q || t.y == q || t.z == q) continue;
                    if (!ClothMath.PlaneProject(xq, X[t.x], X[t.y], X[t.z], out float3 n, out float3 b, out float s)) continue;
                    if (math.any(b < 0f) || math.abs(s) >= th) continue;
                    if (Near(q, t.x) || Near(q, t.y) || Near(q, t.z) || Excluded(q, entry[k])) continue;
                    float side;
                    if (ClothMath.PlaneProject(P[q], P[t.x], P[t.y], P[t.z], out _, out _, out float s0)) side = s0 >= 0f ? 1f : -1f;
                    else side = s >= 0f ? 1f : -1f;
                    float cval = side * s - th;
                    if (cval >= 0f) continue;
                    float wq = WEff(q), wa = WEff(t.x), wb = WEff(t.y), wc = WEff(t.z);
                    float denom = wq + b.x * b.x * wa + b.y * b.y * wb + b.z * b.z * wc;
                    if (denom <= 0f) continue;
                    float dl = -cval / denom;
                    float3 dir = side * n;
                    Accum[q] += wq * dl * dir; AccumCount[q] += 1;
                    Accum[t.x] -= wa * b.x * dl * dir; AccumCount[t.x] += 1;
                    Accum[t.y] -= wb * b.y * dl * dir; AccumCount[t.y] += 1;
                    Accum[t.z] -= wc * b.z * dl * dir; AccumCount[t.z] += 1;
                }
            }
            for (int i = 0; i < Particles; i++)
            {
                int cnt = AccumCount[i];
                if (cnt > 0) X[i] = X[i] + Accum[i] * (Prm.SelfRelaxation / cnt);
            }
        }

        // ------------------------------------------------------------ velocity and sleep

        public void Velocity(int i)
        {
            byte f = Flags[i];
            float3 x = X[i], p = P[i];
            if ((f & ClothFlags.Pinned) != 0 || InvMass[i] <= 0f) { V[i] = Prm.QuasiStatic ? float3.zero : (x - p) * InvH; return; }
            if ((f & ClothFlags.Frozen) != 0) { V[i] = float3.zero; return; }
            if ((f & ClothFlags.Asleep) != 0) { V[i] = float3.zero; return; }
            V[i] = Prm.QuasiStatic ? float3.zero : (x - p) * InvH;
            if ((f & ClothFlags.Grabbed) != 0) { Sleep[i] = 0; return; }
            Sleep[i] = math.distance(x, p) < Prm.SleepMove ? Sleep[i] + 1 : 0;
        }

        /// <summary>True when a shape or a field of the collision set moved more than the wake move since its previous pose.</summary>
        bool CollidersMoved()
        {
            for (int k = 0; k < Shapes.Length; k++)
            {
                var s = Shapes[k];
                float move = math.distance(s.Center, s.PrevCenter);
                if (!s.Rotation.Equals(s.PrevRotation))
                {
                    quaternion dq = math.mul(s.Rotation, math.conjugate(s.PrevRotation));
                    float angle = 2f * math.atan2(math.length(dq.value.xyz), math.abs(dq.value.w));
                    float extent = s.Kind == ClothShape.Box ? math.length(s.HalfExtents) : s.Radius + s.HalfLength;
                    move += angle * extent;
                }
                if (move > Prm.WakeMove) return true;
            }
            for (int k = 0; k < Fields.Length; k++)
            {
                var f = Fields[k];
                if (f.FieldToWorld.Equals(f.PrevFieldToWorld)) continue;
                float3 size = (float3)(f.Dims - 1) * f.Voxel;
                for (int c = 0; c < 8; c++)
                {
                    float3 corner = f.Origin + size * new float3(c & 1, (c >> 1) & 1, (c >> 2) & 1);
                    if (math.distance(math.transform(f.FieldToWorld, corner), math.transform(f.PrevFieldToWorld, corner)) > Prm.WakeMove) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// The instance's sleep: a wake asked through any particle (a tool, a pin or grab change, a moved anchor), a collider of
        /// the set that moved, or a free particle awake beside sleepers wakes every particle; else when every free particle's
        /// move over a substep stayed under the sleep move for the sleep substeps, the instance sleeps (every free particle
        /// kinematic where it is).
        /// </summary>
        public void InstanceSleep()
        {
            bool wake = false, allCalm = true, anyAsleep = false, anyAwakeFree = false;
            for (int i = 0; i < Particles; i++)
            {
                byte f = Flags[i];
                if ((f & ClothFlags.Wake) != 0) wake = true;
                if ((f & (ClothFlags.Pinned | ClothFlags.Frozen)) != 0 || InvMass[i] <= 0f) continue;
                if ((f & ClothFlags.Asleep) != 0) anyAsleep = true;
                else
                {
                    anyAwakeFree = true;
                    if (Sleep[i] < Prm.SleepSubsteps || (f & ClothFlags.Grabbed) != 0) allCalm = false;
                }
            }
            if (anyAsleep && !wake && CollidersMoved()) wake = true;
            if (wake || (anyAsleep && anyAwakeFree))
            {
                for (int i = 0; i < Particles; i++) { Flags[i] = (byte)(Flags[i] & ~(ClothFlags.Asleep | ClothFlags.Wake)); Sleep[i] = 0; }
                return;
            }
            if (!anyAsleep && anyAwakeFree && allCalm)
                for (int i = 0; i < Particles; i++)
                    if ((Flags[i] & (ClothFlags.Pinned | ClothFlags.Frozen)) == 0 && InvMass[i] > 0f) { Flags[i] = (byte)(Flags[i] | ClothFlags.Asleep); V[i] = float3.zero; }
        }

        // ------------------------------------------------------------ contacts-only passes (the drape tools' release)

        /// <summary>One contacts-only pass: every free particle (not pinned, frozen or kinematic) projected by the contacts alone (the
        /// fields with the relative contact, the shapes, the floor, the lower layers), from its position as it stands (p = x, so
        /// friction adds nothing); no other constraint, no velocity.</summary>
        public void ContactPass()
        {
            for (int i = 0; i < Particles; i++)
            {
                if ((Flags[i] & (ClothFlags.Pinned | ClothFlags.Frozen)) != 0 || InvMass[i] <= 0f) continue;
                float3 x = X[i];
                float3 p = x;
                X[i] = Collide(x, ref p, false, ContactTarget[i]);
            }
        }

        /// <summary>Free particles closer to a body field than their contact distance (the relative contact's when it is on) by more
        /// than <paramref name="tol"/>.</summary>
        public int InsideBody(float tol)
        {
            int n = 0;
            float full = Prm.SkinOffset + Prm.ContactOffset;
            for (int i = 0; i < Particles; i++)
            {
                if ((Flags[i] & (ClothFlags.Pinned | ClothFlags.Frozen)) != 0 || InvMass[i] <= 0f) continue;
                for (int k = 0; k < Fields.Length; k++)
                {
                    var f = Fields[k];
                    if (f.Body == 0) continue;
                    float target = Prm.RelativeContact ? math.min(full, ContactTarget[i]) : full;
                    if (ClothMath.SampleWorld(f, X[i], out float dist, out _) && dist < target - tol) { n++; break; }
                }
            }
            return n;
        }

        // ------------------------------------------------------------ the whole step on one thread

        public void Substep(int s, int n)
        {
            for (int i = 0; i < Particles; i++) Predict(i);
            Batches(EdgeOrder, EdgeStart, 0);
            if (StretchLimitOn) Batches(EdgeOrder, EdgeStart, 1);
            Batches(BendOrder, BendStart, 2);
            Batches(Dist2Order, Dist2Start, 5);
            if (LongRangeOn) for (int i = 0; i < Particles; i++) LongRange(i);
            Batches(SeamOrder, SeamStart, 3);
            Batches(AttachOrder, AttachStart, 4);
            float frac = (s + 1f) / n;
            for (int g = 0; g < GrabForce.Length; g++) Grab(g, frac);
            for (int i = 0; i < Particles; i++) Contacts(i);
            if (Prm.SelfCollision) SelfCollision();
            for (int i = 0; i < Particles; i++) Velocity(i);
            InstanceSleep();
        }

        void Batches(NativeArray<int> order, NativeArray<int> start, int kind)
        {
            for (int b = 0; b + 1 < start.Length; b++)
                for (int k = start[b]; k < start[b + 1]; k++) Constraint(kind, order[k]);
        }

        public void Constraint(int kind, int c)
        {
            switch (kind)
            {
                case 0: Stretch(c); break;
                case 1: StretchLimit(c); break;
                case 2: Bend(c); break;
                case 3: SeamC(c); break;
                case 4: AttachC(c); break;
                case 5: Dist2C(c); break;
            }
        }
    }

    // ------------------------------------------------------------ jobs

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ClothStepJob : IJob
    {
        public ClothSubstep D;
        public int Steps;
        public void Execute()
        {
            for (int st = 0; st < Steps; st++)
            {
                for (int i = 0; i < D.Particles; i++) D.Begin(i);
                int n = D.Prm.Substeps;
                for (int s = 0; s < n; s++) D.Substep(s, n);
                D.End();
            }
        }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ClothParticleJob : IJobParallelFor
    {
        public ClothSubstep D;
        /// <summary>0 begin, 1 predict, 2 long range, 3 contacts, 4 velocity.</summary>
        public int Pass;
        public void Execute(int i)
        {
            switch (Pass)
            {
                case 0: D.Begin(i); break;
                case 1: D.Predict(i); break;
                case 2: D.LongRange(i); break;
                case 3: D.Contacts(i); break;
                case 4: D.Velocity(i); break;
            }
        }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ClothBatchJob : IJobParallelFor
    {
        public ClothSubstep D;
        public int Kind;
        [ReadOnly] public NativeArray<int> Order;
        public int Offset;
        public void Execute(int k) => D.Constraint(Kind, Order[Offset + k]);
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ClothBatchRangeJob : IJob
    {
        public ClothSubstep D;
        public int Kind;
        [ReadOnly] public NativeArray<int> Order;
        public int From, To;
        public void Execute() { for (int k = From; k < To; k++) D.Constraint(Kind, Order[k]); }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ClothSerialJob : IJob
    {
        public ClothSubstep D;
        /// <summary>0 grabs, 1 self-collision, 2 step end, 3 the instance's sleep (InstanceSleep).</summary>
        public int Pass;
        public float Frac;
        public void Execute()
        {
            if (Pass == 0) { for (int g = 0; g < D.GrabForce.Length; g++) D.Grab(g, Frac); }
            else if (Pass == 1) D.SelfCollision();
            else if (Pass == 3) D.InstanceSleep();
            else D.End();
        }
    }

    [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
    struct ClothContactPassJob : IJob
    {
        public ClothSubstep D;
        public int Passes;
        public float Tol;
        public NativeArray<int> Out;
        public void Execute()
        {
            int before = D.InsideBody(Tol), now = before, passes = 0;
            while (now > 0 && passes < Passes) { D.ContactPass(); passes++; now = D.InsideBody(Tol); }
            Out[0] = before; Out[1] = passes; Out[2] = now;
        }
    }

    /// <summary>One instance's solve: its graph, state, seams and grabs.</summary>
    public static class ClothSolver
    {
        /// <summary>Up to this many particles the whole step runs as one job (Auto layout); above it, colour batches.</summary>
        public const int SingleJobLimit = 4000;
        /// <summary>The inner batch size of the parallel jobs.</summary>
        public const int InnerBatch = 64;

        /// <summary>The substep data of one instance against one collision set.</summary>
        public static ClothSubstep Data(ClothGraph g, ClothState s, ClothSeams seams, ClothGrabs grabs, ClothCollision c, in ClothParams prm, float motionScale = 1f)
        {
            float h = prm.H;
            var d = new ClothSubstep
            {
                Prm = prm,
                H = h, InvH = 1f / h, H2 = h * h,
                DampFactor = math.max(0f, 1f - prm.Damping * h),
                G = new float3(0f, prm.Gravity * prm.GravityScale, 0f),
                AlphaStretch = prm.StretchCompliance / (h * h),
                AlphaBend = prm.BendCompliance / (h * h),
                AlphaAttach = prm.AttachCompliance / (h * h),
                AlphaSeam = prm.SeamCompliance / (h * h),
                AlphaDist2 = prm.ChainBendCompliance / (h * h),
                MotionScale = motionScale,
                Particles = s.Count,
                StretchLimitOn = prm.StretchCompliance > 0f,
                LongRangeOn = s.LongRangeCount > 0,
                Edges = g.Edges, EdgeRest = g.EdgeRest, EdgeOrder = g.EdgeBatches.Order, EdgeStart = g.EdgeBatches.Start,
                Bends = g.Bends, BendRest = g.BendRest, BendOrder = g.BendBatches.Order, BendStart = g.BendBatches.Start,
                Attach = g.Attach, AttachRest = g.AttachRest, AttachOrder = g.AttachBatches.Order, AttachStart = g.AttachBatches.Start,
                Dist2 = g.Distance2, Dist2Rest = g.Distance2Rest, Dist2Order = g.Distance2Batches.Order, Dist2Start = g.Distance2Batches.Start,
                Tris = g.Triangles, RingStart = g.RingStart, Ring = g.Ring, ExclStart = g.ExclStart, Excl = g.Excl, MeanEdge = g.MeanEdge,
                X = s.X, P = s.P, V = s.V, X0 = s.X0, Anchor = s.Anchor, AnchorOut = s.AnchorOut, InvMass = s.InvMass, MaxDistance = s.MaxDistance,
                Flags = s.Flags, Sleep = s.Sleep, LraTarget = s.LraTarget, LraRest = s.LraRest, ContactTarget = s.ContactTarget, Accum = s.Accum, AccumCount = s.AccumCount,
                SelfHash = s.SelfHash, SelfHashCell = s.SelfHashCell, Stats = s.Stats,
                SeamPairs = seams.Pairs, SeamRest = seams.Rest, SeamBreak = seams.Break, SeamKind = seams.Kind, SeamBroken = seams.Broken, SeamOrder = seams.Batches.Order, SeamStart = seams.Batches.Start,
                GrabStart = grabs.Start.AsArray(), GrabParticle = grabs.Particle.AsArray(), GrabWeight = grabs.Weight.AsArray(), GrabCompliance = grabs.Compliance.AsArray(),
                GrabOffset = grabs.Offset.AsArray(), GrabTarget0 = grabs.Target0.AsArray(), GrabTarget1 = grabs.Target1.AsArray(), GrabForce = grabs.Force.AsArray(),
                Fields = c.Fields.AsArray(), Shapes = c.Shapes.AsArray(), Floor = c.Floor, FloorHeights = c.FloorHeights.AsArray(),
                LayerPos = c.LayerPositions.AsArray(), LayerOut = c.LayerOutward.AsArray(), LayerTri = c.LayerTriangles.AsArray(),
                LayerHash = c.LayerHash, LayerHashCell = c.LayerHashCell, LayerInfo = c.LayerInfo,
                Hold = s.Hold, EdgeTarget = s.EdgeTarget, BendTarget = s.BendTarget, AttachTarget = s.AttachTarget,
            };
            if (prm.UseAttachTarget && s.AttachTarget.Length != g.Attach.Length) throw new InvalidOperationException("an edit solve's island-attach targets are not set (ClothState.EnsureEdit, ClothEditSolve.Retake)");
            if (prm.UseEdgeTarget && s.EdgeTarget.Length != g.Edges.Length) throw new InvalidOperationException("an edit solve's stretch targets are not set (ClothState.EnsureEdit, ClothEditSolve.Targets)");
            if (prm.UseBendTarget && s.BendTarget.Length != g.Bends.Length) throw new InvalidOperationException("an edit solve's bending targets are not set (ClothState.EnsureEdit, ClothEditSolve.Targets)");
            return d;
        }

        /// <summary>The layout a step of this many particles takes.</summary>
        public static ClothLayout Resolve(ClothLayout l, int particles) => l != ClothLayout.Auto ? l : particles <= SingleJobLimit ? ClothLayout.Single : ClothLayout.Batches;

        /// <summary>Schedules <paramref name="steps"/> steps (each n substeps) after <paramref name="dependsOn"/>; the caller
        /// completes the handle before it reads or changes the instance.</summary>
        public static JobHandle Schedule(in ClothSubstep d, ClothLayout layout, int steps = 1, JobHandle dependsOn = default)
        {
            if (Resolve(layout, d.Particles) == ClothLayout.Single)
                return new ClothStepJob { D = d, Steps = steps }.Schedule(dependsOn);
            JobHandle h = dependsOn;
            int n = d.Prm.Substeps;
            for (int st = 0; st < steps; st++)
            {
                h = new ClothParticleJob { D = d, Pass = 0 }.Schedule(d.Particles, 256, h);
                for (int s = 0; s < n; s++)
                {
                    h = new ClothParticleJob { D = d, Pass = 1 }.Schedule(d.Particles, 256, h);
                    h = ScheduleBatches(d, d.EdgeOrder, d.EdgeStart, 0, h);
                    if (d.StretchLimitOn) h = ScheduleBatches(d, d.EdgeOrder, d.EdgeStart, 1, h);
                    h = ScheduleBatches(d, d.BendOrder, d.BendStart, 2, h);
                    h = ScheduleBatches(d, d.Dist2Order, d.Dist2Start, 5, h);
                    if (d.LongRangeOn) h = new ClothParticleJob { D = d, Pass = 2 }.Schedule(d.Particles, 256, h);
                    h = ScheduleBatches(d, d.SeamOrder, d.SeamStart, 3, h);
                    h = ScheduleBatches(d, d.AttachOrder, d.AttachStart, 4, h);
                    if (d.GrabForce.Length > 0) h = new ClothSerialJob { D = d, Pass = 0, Frac = (s + 1f) / n }.Schedule(h);
                    h = new ClothParticleJob { D = d, Pass = 3 }.Schedule(d.Particles, 256, h);
                    if (d.Prm.SelfCollision && d.Tris.Length > 0) h = new ClothSerialJob { D = d, Pass = 1 }.Schedule(h);
                    h = new ClothParticleJob { D = d, Pass = 4 }.Schedule(d.Particles, 256, h);
                    h = new ClothSerialJob { D = d, Pass = 3 }.Schedule(h);
                }
                h = new ClothSerialJob { D = d, Pass = 2 }.Schedule(h);
            }
            return h;
        }

        /// <summary>Consecutive batches smaller than this run as one serial job (in batch order, the same arithmetic).</summary>
        public const int SerialBatchLimit = 512;

        static JobHandle ScheduleBatches(in ClothSubstep d, NativeArray<int> order, NativeArray<int> start, int kind, JobHandle h)
        {
            int b = 0, nb = start.Length - 1;
            while (b < nb)
            {
                int len = start[b + 1] - start[b];
                if (len >= SerialBatchLimit)
                {
                    h = new ClothBatchJob { D = d, Kind = kind, Order = order, Offset = start[b] }.Schedule(len, InnerBatch, h);
                    b++;
                    continue;
                }
                int e = b;
                while (e < nb && start[e + 1] - start[e] < SerialBatchLimit) e++;
                if (start[e] > start[b]) h = new ClothBatchRangeJob { D = d, Kind = kind, Order = order, From = start[b], To = start[e] }.Schedule(h);
                b = e;
            }
            return h;
        }

        /// <summary>
        /// Contacts-only passes on the state as it stands (one Burst job): while a free particle is closer to a body field than its
        /// contact distance by more than <paramref name="tolerance"/>, one pass of the contacts alone (<see cref="ClothSubstep.ContactPass"/>),
        /// at most <paramref name="maxPasses"/>. Reads the particles, the anchors' relative-contact distances (set them first, as
        /// for a solve), the collision set and <paramref name="prm"/>'s contact values; writes the positions only.
        /// </summary>
        public static ClothContactPasses ContactPasses(ClothGraph g, ClothState s, ClothSeams seams, ClothGrabs grabs, ClothCollision c, in ClothParams prm,
                                                       int maxPasses = 8, float tolerance = 1e-5f)
        {
            var o = new NativeArray<int>(3, Allocator.TempJob);
            try
            {
                new ClothContactPassJob { D = Data(g, s, seams, grabs, c, prm), Passes = maxPasses, Tol = tolerance, Out = o }.Run();
                return new ClothContactPasses { Before = o[0], Passes = o[1], After = o[2] };
            }
            finally { o.Dispose(); }
        }

        /// <summary>Runs <paramref name="steps"/> steps and returns the last one's statistics. With <see cref="ClothParams.TearLimit"/>
        /// above 0 the step-end report of overstretched edges follows (<see cref="ClothTear.Report"/>, on the last step's end
        /// positions, into <see cref="ClothState.TearReport"/>); a caller that splits after every step runs one step a call.</summary>
        public static ClothStepStats Step(ClothGraph g, ClothState s, ClothSeams seams, ClothGrabs grabs, ClothCollision c, in ClothParams prm,
                                          ClothLayout layout = ClothLayout.Auto, int steps = 1, float motionScale = 1f)
        {
            long t0 = Stopwatch.GetTimestamp();
            var d = Data(g, s, seams, grabs, c, prm, motionScale);
            Schedule(d, layout, steps).Complete();
            // 7.3: the one branch after the step (off: the step is 7.2's; the report reads the particles and writes no particle)
            int over = 0;
            if (prm.TearLimit > 0f) over = ClothTear.Report(g, s, prm);
            else if (s.TearReport.IsCreated) { s.TearReport.Clear(); s.TearOver = 0; }
            return new ClothStepStats { MaxMove = s.Stats[0], Awake = (int)s.Stats[1], Free = (int)s.Stats[2], Overstretched = over, Ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency };
        }

        // ------------------------------------------------------------ anchors

        /// <summary>
        /// The anchors: each particle's bind position (the graph's, or a drape's per particle) skinned with the current
        /// matrices by its bind vertex's weights.
        /// </summary>
        public static void SkinAnchors(ClothGraph g, NativeArray<float3> bindPerParticle, NativeArray<float4x4> skinMatrices, NativeArray<float3> anchors)
        {
            new SkinParticlesJob { Bind = bindPerParticle, BoneIndex = g.BoneIndex, BoneWeight = g.BoneWeight, Skin = skinMatrices, Out = anchors }.Schedule(anchors.Length, 256).Complete();
        }

        /// <summary>The anchors of a state: each particle's bind position skinned now (as <see cref="SkinAnchors"/>); an anchor
        /// that moved more than the wake move wakes the instance.</summary>
        public static void SkinAnchors(ClothGraph g, NativeArray<float3> bindPerParticle, NativeArray<float4x4> skinMatrices, ClothState s, in ClothParams prm)
        {
            new SkinStateJob { Bind = bindPerParticle, BoneIndex = g.BoneIndex, BoneWeight = g.BoneWeight, Skin = skinMatrices, Anchor = s.Anchor, Flags = s.Flags, WakeMove = prm.WakeMove }.Schedule(s.Count, 256).Complete();
        }

        /// <summary>a': with <see cref="ClothParams.AnchorOut"/> each anchor moved out of the fields and shapes to
        /// <see cref="ClothParams.SkinOffset"/> (two steps of a ← a + (s - d(a)) ∇d / |∇d|); without it (the default) a' = a.
        /// Pinned particles keep their anchor.</summary>
        public static void AnchorsOut(ClothState s, ClothCollision c, in ClothParams prm)
        {
            new AnchorOutJob { Anchor = s.Anchor, Out = s.AnchorOut, Flags = s.Flags, Fields = c.Fields.AsArray(), Shapes = c.Shapes.AsArray(), Offset = prm.SkinOffset, On = prm.AnchorOut }.Schedule(s.Count, 256).Complete();
        }

        /// <summary>The relative contact's per-particle body contact distance: min(skinOffset + contactOffset, the body field at
        /// the anchor), floored at minus the band; the full distance where the anchor is off the grid (read with the anchors:
        /// at a settle's start, per frame live).</summary>
        public static void ContactTargets(ClothState s, ClothCollision c, in ClothParams prm)
        {
            new ContactTargetJob { Anchor = s.Anchor, Target = s.ContactTarget, Fields = c.Fields.AsArray(), Full = prm.SkinOffset + prm.ContactOffset }.Schedule(s.Count, 256).Complete();
        }

        /// <summary>One anchor moved out of the fields and the shapes (the rule of <see cref="AnchorsOut"/>).</summary>
        public static float3 AnchorOut(float3 a, NativeArray<ClothFieldDesc> fields, NativeArray<ClothShape> shapes, float s)
        {
            for (int k = 0; k < fields.Length; k++)
            {
                for (int it = 0; it < 2; it++)
                {
                    if (!ClothMath.SampleWorld(fields[k], a, out float d, out float3 g) || d >= s) break;
                    float gl = math.length(g);
                    if (gl < 1e-12f) break;
                    a += (s - d) * g / gl;
                }
            }
            for (int k = 0; k < shapes.Length; k++)
            {
                float d = ClothMath.ShapeDistance(shapes[k], a, out float3 n);
                if (d < s) a += (s - d) * n;
            }
            return a;
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SkinParticlesJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Bind;
            [ReadOnly] public NativeArray<int4> BoneIndex;
            [ReadOnly] public NativeArray<float4> BoneWeight;
            [ReadOnly] public NativeArray<float4x4> Skin;
            public NativeArray<float3> Out;
            public void Execute(int i) => Out[i] = ClothGraph.Skin(Skin, BoneIndex[i], BoneWeight[i], Bind[i]);
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct AnchorOutJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Anchor;
            public NativeArray<float3> Out;
            [ReadOnly] public NativeArray<byte> Flags;
            [ReadOnly] public NativeArray<ClothFieldDesc> Fields;
            [ReadOnly] public NativeArray<ClothShape> Shapes;
            public float Offset;
            public bool On;
            public void Execute(int i) => Out[i] = !On || (Flags[i] & ClothFlags.Pinned) != 0 ? Anchor[i] : AnchorOut(Anchor[i], Fields, Shapes, Offset);
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SkinStateJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Bind;
            [ReadOnly] public NativeArray<int4> BoneIndex;
            [ReadOnly] public NativeArray<float4> BoneWeight;
            [ReadOnly] public NativeArray<float4x4> Skin;
            public NativeArray<float3> Anchor;
            public NativeArray<byte> Flags;
            public float WakeMove;
            public void Execute(int i)
            {
                float3 a = ClothGraph.Skin(Skin, BoneIndex[i], BoneWeight[i], Bind[i]);
                if (math.distance(a, Anchor[i]) > WakeMove) Flags[i] = (byte)(Flags[i] | ClothFlags.Wake);
                Anchor[i] = a;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct ContactTargetJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> Anchor;
            public NativeArray<float> Target;
            [ReadOnly] public NativeArray<ClothFieldDesc> Fields;
            public float Full;
            public void Execute(int i)
            {
                float t = Full;
                for (int k = 0; k < Fields.Length; k++)
                {
                    var f = Fields[k];
                    if (f.Body == 0) continue;
                    if (ClothMath.SampleLocal(f, math.transform(f.WorldToField, Anchor[i]), out float d, out _)) t = math.min(t, math.max(d, -f.Band));
                }
                Target[i] = t;
            }
        }
    }
}
