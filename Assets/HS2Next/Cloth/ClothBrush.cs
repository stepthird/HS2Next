// The drape tools' brushes. The falloff is the grab's smoothstep (1 at the centre to 0 at the radius), or a hard sphere for
// freezing. Front only: a particle counts when the segment from the eye to it meets none of the garment's triangles more
// than 0.003 units before it and the body field along it is nowhere below minus half a voxel (marched at steps of the
// field's distance over 1.733, at least half a voxel, at most 128 samples inside the field's grid); the answer is cached
// per stroke and particle. The strokes: freeze and thaw, the pin multipliers, push out to the contact distance and on
// along the body field's gradient (and in, down to a floor), smoothing by the umbrella Laplacian with one lambda step
// (Taubin 1995) and restoring towards the source garment. Every float runs in a Burst job; a brush never moves a pinned,
// stray or frozen particle.
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    public static class ClothBrush
    {
        /// <summary>Front only: a triangle hit nearer to the particle than this (units) does not hide it.</summary>
        public const float FrontSkip = 0.003f;
        /// <summary>Front only: the body field hides a particle where it reads below minus this many voxels.</summary>
        public const float FrontFieldVoxels = 0.5f;
        /// <summary>Front only: the march's step is the field's distance over this, at least half a voxel.</summary>
        public const float MarchDivisor = 1.733f;
        /// <summary>Front only: at most this many field samples per particle.</summary>
        public const int MarchSamples = 128;
        /// <summary>Front only: a hit's barycentric coordinates may be this far below 0 (a ray through a shared edge hits).</summary>
        public const float BaryTolerance = 1e-5f;
        /// <summary>The front-only cache's values per particle.</summary>
        public const byte Unknown = 0, Visible = 1, Hidden = 2;
        /// <summary>Push: units per second at weight and strength 1 (a frame's amount is this times its time). 0.3 since the owner's trial of 7.2:
        /// 0.06 moved the brush's centre about 2 mm a second at the default strength, too little to see; 0.3 is about 1 cm a second.</summary>
        public const float PushRate = 0.3f;
        /// <summary>Push: the default amount per point of a command (units at weight and strength 1): the rate over a command point's 1/60 s.</summary>
        public const float PushAmount = 0.005f;
        /// <summary>Push in: the default floor of the field distance (the relative contact's floor).</summary>
        public const float PushFloor = -0.3f;
        /// <summary>A push out's projections to the contact distance per particle and call, at most (the field's distance does not grow 1:1 along its
        /// gradient, so one step falls short; spec 8.3: the push reaches the contact distance).</summary>
        public const int PushPasses = 8;
        /// <summary>A frame's time is taken as at most this (seconds); a command point counts <see cref="CommandDt"/>.</summary>
        public const float MaxFrameDt = 1f / 30f, CommandDt = 1f / 60f;
        /// <summary>Restore: the share of the way to the source per step of rate 1.</summary>
        public const float RestoreShare = 0.5f;

        /// <summary>The brush falloff: 1 - t²(3 - 2t), t = d / r (the grab's smoothstep); 0 at and beyond the radius.</summary>
        public static float Falloff(float d, float r)
        {
            if (!(r > 0f) || !(d < r)) return 0f;
            float t = math.saturate(d / r);
            return 1f - t * t * (3f - 2f * t);
        }

        /// <summary>The freeze brush: 1 inside the radius, 0 at and beyond it.</summary>
        public static float HardFalloff(float d, float r) => r > 0f && d < r ? 1f : 0f;

        /// <summary>The rate of a stroke frame of <paramref name="dt"/> seconds: min(1, 10 dt).</summary>
        public static float Rate(float dt) => math.min(1f, 10f * dt);

        // ------------------------------------------------------------ weights and front only

        /// <summary>
        /// Each particle's brush weight around <paramref name="centre"/> (positions <paramref name="x"/>): the falloff, or the
        /// hard sphere; with a front-only <paramref name="cache"/> (created) only particles cached <see cref="Visible"/> get one.
        /// Returns the number of particles with a weight above 0.
        /// </summary>
        public static int Weights(NativeArray<float3> x, float3 centre, float radius, bool hard, NativeArray<byte> cache, NativeArray<float> weights)
        {
            if (weights.Length != x.Length) throw new ArgumentException("weights: " + weights.Length + " for " + x.Length + " particles");
            bool useCache = cache.IsCreated;
            if (useCache && cache.Length != x.Length) throw new ArgumentException("front-only cache: " + cache.Length + " for " + x.Length + " particles");
            var dummy = useCache ? default : new NativeArray<byte>(0, Allocator.TempJob);
            try
            {
                new WeightsJob { X = x, Centre = centre, Radius = radius, Hard = hard, UseCache = useCache, Cache = useCache ? cache : dummy, Weights = weights }.Schedule(x.Length, 256).Complete();
            }
            finally { if (dummy.IsCreated) dummy.Dispose(); }
            int n = 0;
            for (int i = 0; i < weights.Length; i++) if (weights[i] > 0f) n++;
            return n;
        }

        /// <summary>
        /// Front only: every particle within <paramref name="radius"/> of <paramref name="centre"/> whose <paramref name="cache"/>
        /// entry is <see cref="Unknown"/> is judged from the eye kept at the stroke's start: <see cref="Hidden"/> when the
        /// segment from <paramref name="eye"/> meets a triangle of the garment (positions <paramref name="x"/>, triangles of
        /// <paramref name="graph"/>; the particle's own triangles excepted) more than <see cref="FrontSkip"/> before it, or a
        /// body field of <paramref name="collision"/> (may be null) reads below -<see cref="FrontFieldVoxels"/> voxels along it;
        /// else <see cref="Visible"/>. Returns the number judged now.
        /// </summary>
        public static int FrontOnly(ClothGraph graph, NativeArray<float3> x, ClothCollision collision, float3 eye, float3 centre, float radius, NativeArray<byte> cache)
        {
            if (cache.Length != x.Length || x.Length != graph.ParticleCount) throw new ArgumentException("front only: cache " + cache.Length + ", positions " + x.Length + ", particles " + graph.ParticleCount);
            var judged = new NativeArray<byte>(x.Length, Allocator.TempJob);
            var noFields = collision == null ? new NativeArray<ClothFieldDesc>(0, Allocator.TempJob) : default;
            try
            {
                new FrontJob
                {
                    X = x, Tris = graph.Triangles, Fields = collision != null ? collision.Fields.AsArray() : noFields,
                    Eye = eye, Centre = centre, Radius = radius, Cache = cache, Judged = judged,
                }.Schedule(x.Length, 16).Complete();
                int n = 0;
                for (int i = 0; i < judged.Length; i++) n += judged[i];
                return n;
            }
            finally { judged.Dispose(); if (noFields.IsCreated) noFields.Dispose(); }
        }

        // ------------------------------------------------------------ strokes

        /// <summary>Freezes (or thaws) every particle with a weight above 0 (the hard sphere); pinned, stray and kinematic
        /// particles are not frozen. Returns the number changed.</summary>
        public static int Freeze(ClothState s, NativeArray<float> weights, bool freeze)
        {
            int n = 0;
            for (int i = 0; i < s.Count; i++)
            {
                if (!(weights[i] > 0f)) continue;
                if (freeze ? (!s.IsFrozen(i) && s.Freeze(i)) : s.Thaw(i)) n++;
            }
            return n;
        }

        /// <summary>
        /// The pin multipliers of a stroke point (per render vertex, 0-255 as floats, 100 = 1.0; each render vertex takes its
        /// particle's weight w): pin m ← m - m w s min(1, 10 dt), set to 0 under 1; unpin m ← m + (100 - m) w s min(1, 10 dt).
        /// Returns the number of render vertices touched.
        /// </summary>
        public static int Pin(ClothGraph graph, NativeArray<float> weights, NativeArray<float> multipliers, float strength, float dt, bool pin)
        {
            if (multipliers.Length != graph.RenderVertexCount || weights.Length != graph.ParticleCount) throw new ArgumentException("pin: " + multipliers.Length + " multipliers, " + weights.Length + " weights");
            var touched = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                new PinJob { RenderToParticle = graph.RenderToParticle, Weights = weights, M = multipliers, Strength = strength, Dt = dt, Pinning = pin, Touched = touched }.Run();
                return touched[0];
            }
            finally { touched.Dispose(); }
        }

        /// <summary>The definition's multiplier bytes from a stroke's floats: rounded to the nearest (halves up), 0-255.</summary>
        public static void MultiplierBytes(NativeArray<float> multipliers, NativeArray<byte> bytes)
        {
            if (bytes.Length != multipliers.Length) throw new ArgumentException("multiplier bytes: " + bytes.Length + " for " + multipliers.Length);
            new BytesJob { M = multipliers, B = bytes }.Run();
        }

        /// <summary>A stroke's floats from the definition's multiplier bytes.</summary>
        public static void MultiplierFloats(NativeArray<byte> bytes, NativeArray<float> multipliers)
        {
            if (bytes.Length != multipliers.Length) throw new ArgumentException("multiplier floats: " + bytes.Length + " for " + multipliers.Length);
            for (int i = 0; i < bytes.Length; i++) multipliers[i] = bytes[i];
        }

        /// <summary>
        /// Push out (<paramref name="outward"/>): each weighted particle inside the contact distance <paramref name="contact"/>
        /// of the body field moves along the field's gradient to it (the projection repeated along the re-sampled gradient until
        /// the field reads at least <paramref name="contact"/>, at most <see cref="PushPasses"/> times), then every weighted
        /// particle moves on by <paramref name="amount"/> w s. Push in: back along the gradient by <paramref name="amount"/> w s,
        /// not below the field distance <paramref name="floor"/>. A particle off the field's band is not moved. No solve; the
        /// instance is woken. Returns the number of particles moved.
        /// </summary>
        public static int Push(ClothState s, in ClothFieldDesc field, NativeArray<float> weights, float strength, float amount, bool outward, float contact, float floor) =>
            Push(s, field, weights, strength, amount, outward, contact, floor, out _);

        /// <summary><see cref="Push(ClothState, in ClothFieldDesc, NativeArray{float}, float, float, bool, float, float)"/>; <paramref name="shortOfContact"/>:
        /// the pushed-out particles the field still read inside the contact distance after the projections' bound.</summary>
        public static int Push(ClothState s, in ClothFieldDesc field, NativeArray<float> weights, float strength, float amount, bool outward, float contact, float floor,
                               out int shortOfContact) => Push(s, field, weights, strength, amount, outward, contact, floor, out shortOfContact, default);

        /// <summary>... with <paramref name="crease"/> (per particle, or not created): set to 1 for a particle whose field gradient turned by more
        /// than 90 degrees between two of its projections (DN7: a crease of the body field, two near surfaces; the push cannot reach the contact
        /// distance there).</summary>
        public static int Push(ClothState s, in ClothFieldDesc field, NativeArray<float> weights, float strength, float amount, bool outward, float contact, float floor,
                               out int shortOfContact, NativeArray<byte> crease)
        {
            var counts = new NativeArray<int>(2, Allocator.TempJob);
            var none = crease.IsCreated ? default : new NativeArray<byte>(0, Allocator.TempJob);
            try
            {
                new PushJob
                {
                    Weights = weights, X = s.X, Flags = s.Flags, InvMass = s.InvMass, Field = field,
                    Strength = strength, Amount = amount, Outward = outward, Contact = contact, Floor = floor, Touched = counts,
                    Crease = crease.IsCreated ? crease : none,
                }.Run();
                if (counts[0] > 0) s.WakeAll();
                shortOfContact = counts[1];
                return counts[0];
            }
            finally { counts.Dispose(); if (none.IsCreated) none.Dispose(); }
        }

        /// <summary>
        /// Smoothing (Taubin 1995, one lambda step, Jacobi): each weighted particle x ← x + λ (mean of its edge neighbours - x),
        /// λ = w s min(1, 10 dt), every new position from the positions before the call. The instance is woken. Returns the
        /// number of particles moved.
        /// </summary>
        public static int Smooth(ClothGraph graph, ClothState s, NativeArray<float> weights, float strength, float dt)
        {
            var touched = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                new SmoothJob
                {
                    Weights = weights, RingStart = graph.RingStart, Ring = graph.Ring, X = s.X, Flags = s.Flags, InvMass = s.InvMass,
                    Strength = strength, Dt = dt, Touched = touched,
                }.Run();
                if (touched[0] > 0) s.WakeAll();
                return touched[0];
            }
            finally { touched.Dispose(); }
        }

        /// <summary>
        /// Restore: each weighted particle x ← x + 0.5 w s min(1, 10 dt) (source - x), towards its position in the source
        /// garment (<paramref name="sourceWorld"/>, per particle, world). The instance is woken. Returns the number moved.
        /// </summary>
        public static int Restore(ClothState s, NativeArray<float3> sourceWorld, NativeArray<float> weights, float strength, float dt)
        {
            if (sourceWorld.Length != s.Count) throw new ArgumentException("restore: " + sourceWorld.Length + " source positions for " + s.Count + " particles");
            var touched = new NativeArray<int>(1, Allocator.TempJob);
            try
            {
                new RestoreJob { Weights = weights, Source = sourceWorld, X = s.X, Flags = s.Flags, InvMass = s.InvMass, Strength = strength, Dt = dt, Touched = touched }.Run();
                if (touched[0] > 0) s.WakeAll();
                return touched[0];
            }
            finally { touched.Dispose(); }
        }

        // ------------------------------------------------------------ the front-only rule (shared with the tests' jobs)

        /// <summary>True when particle <paramref name="i"/> is seen from <paramref name="eye"/> (the rule of <see cref="FrontOnly"/>).</summary>
        public static bool Seen(int i, NativeArray<float3> x, NativeArray<int3> tris, NativeArray<ClothFieldDesc> fields, float3 eye)
        {
            float3 p = x[i];
            float3 seg = p - eye;
            float len = math.length(seg);
            if (!(len > 1e-6f)) return true;
            float3 u = seg / len;
            float far = len - FrontSkip;
            for (int t = 0; t < tris.Length; t++)
            {
                int3 f = tris[t];
                if (f.x == i || f.y == i || f.z == i) continue;
                float3 a = x[f.x], b = x[f.y], c = x[f.z];
                float3 n = math.cross(b - a, c - a);
                float den = math.dot(n, u);
                if (math.abs(den) < 1e-20f) continue;
                float s = math.dot(n, a - eye) / den;
                if (!(s > 0f) || !(s < far)) continue;
                if (!ClothMath.PlaneProject(eye + u * s, a, b, c, out _, out float3 bary, out _)) continue;
                if (math.all(bary >= -BaryTolerance)) return false;
            }
            for (int k = 0; k < fields.Length; k++)
                if (fields[k].Body != 0 && FieldHides(fields[k], eye, p)) return false;
            return true;
        }

        /// <summary>True when the field reads below -<see cref="FrontFieldVoxels"/> voxels somewhere on the segment from
        /// <paramref name="eye"/> to <paramref name="p"/> (world), marched inside the field's grid.</summary>
        public static bool FieldHides(in ClothFieldDesc f, float3 eye, float3 p)
        {
            float3 o = math.transform(f.WorldToField, eye), e = math.transform(f.WorldToField, p);
            float3 seg = e - o;
            float len = math.length(seg);
            if (!(len > 1e-9f)) return false;
            float3 u = seg / len;
            float3 lo = f.Origin, hi = f.Origin + (float3)(f.Dims - 1) * f.Voxel;
            float t0 = 0f, t1 = len;
            for (int k = 0; k < 3; k++)
            {
                if (math.abs(u[k]) < 1e-12f)
                {
                    if (o[k] < lo[k] || o[k] > hi[k]) return false;
                    continue;
                }
                float ta = (lo[k] - o[k]) / u[k], tb = (hi[k] - o[k]) / u[k];
                if (ta > tb) { float tt = ta; ta = tb; tb = tt; }
                t0 = math.max(t0, ta);
                t1 = math.min(t1, tb);
            }
            if (t0 > t1) return false;
            float limit = -FrontFieldVoxels * f.Voxel, minStep = 0.5f * f.Voxel;
            float t = t0;
            for (int k = 0; k < MarchSamples && t <= t1; k++)
            {
                float d = ClothMath.SampleLocal(f, o + u * t, out float dd, out _) ? dd : f.Band;
                if (d < limit) return true;
                t += math.max(d / MarchDivisor, minStep);
            }
            return false;
        }

        static bool Movable(byte f, float invMass) => (f & (ClothFlags.Pinned | ClothFlags.Stray | ClothFlags.Frozen)) == 0 && invMass > 0f;

        // ------------------------------------------------------------ jobs

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct WeightsJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> X;
            public float3 Centre;
            public float Radius;
            public bool Hard, UseCache;
            [ReadOnly] public NativeArray<byte> Cache;
            public NativeArray<float> Weights;
            public void Execute(int i)
            {
                float d = math.distance(X[i], Centre);
                float w = Hard ? HardFalloff(d, Radius) : Falloff(d, Radius);
                if (UseCache && Cache[i] != Visible) w = 0f;
                Weights[i] = w;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct FrontJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<float3> X;
            [ReadOnly] public NativeArray<int3> Tris;
            [ReadOnly] public NativeArray<ClothFieldDesc> Fields;
            public float3 Eye, Centre;
            public float Radius;
            public NativeArray<byte> Cache;
            public NativeArray<byte> Judged;
            public void Execute(int i)
            {
                if (Cache[i] != Unknown || !(math.distance(X[i], Centre) < Radius)) return;
                Cache[i] = Seen(i, X, Tris, Fields, Eye) ? Visible : Hidden;
                Judged[i] = 1;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct PinJob : IJob
        {
            [ReadOnly] public NativeArray<int> RenderToParticle;
            [ReadOnly] public NativeArray<float> Weights;
            public NativeArray<float> M;
            public float Strength, Dt;
            public bool Pinning;
            public NativeArray<int> Touched;
            public void Execute()
            {
                float rate = Rate(Dt);
                int n = 0;
                for (int v = 0; v < M.Length; v++)
                {
                    float w = Weights[RenderToParticle[v]];
                    if (!(w > 0f)) continue;
                    float k = w * Strength * rate;
                    float m = M[v];
                    if (Pinning) { m = m - m * k; if (m < 1f) m = 0f; }
                    else m = m + (100f - m) * k;
                    M[v] = m;
                    n++;
                }
                Touched[0] = n;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct BytesJob : IJob
        {
            [ReadOnly] public NativeArray<float> M;
            public NativeArray<byte> B;
            public void Execute()
            {
                for (int v = 0; v < M.Length; v++) B[v] = (byte)math.clamp((int)math.floor(M[v] + 0.5f), 0, 255);
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct PushJob : IJob
        {
            [ReadOnly] public NativeArray<float> Weights;
            public NativeArray<float3> X;
            [ReadOnly] public NativeArray<byte> Flags;
            [ReadOnly] public NativeArray<float> InvMass;
            public ClothFieldDesc Field;
            public float Strength, Amount, Contact, Floor;
            public bool Outward;
            public NativeArray<int> Touched;
            public NativeArray<byte> Crease;
            public void Execute()
            {
                int n = 0, shortOf = 0;
                for (int i = 0; i < X.Length; i++)
                {
                    float w = Weights[i];
                    if (!(w > 0f) || !Movable(Flags[i], InvMass[i])) continue;
                    float3 x = X[i];
                    if (!ClothMath.SampleWorld(Field, x, out float d, out float3 g)) continue;
                    float gl = math.length(g);
                    if (gl < 1e-12f) continue;
                    float3 nrm = g / gl;
                    float step = Amount * w * Strength;
                    if (Outward)
                    {
                        // to the contact distance: one projection along the gradient falls short where the field's distance grows slower than 1:1,
                        // so it is repeated along the gradient sampled again, at most PushPasses times
                        bool inside = d < Contact;
                        for (int k = 0; k < PushPasses && d < Contact; k++)
                        {
                            x += nrm * (Contact - d);
                            if (!ClothMath.SampleWorld(Field, x, out float d2, out float3 g2)) break;
                            float gl2 = math.length(g2);
                            d = d2;
                            if (gl2 < 1e-12f) break;
                            float3 n2 = g2 / gl2;
                            if (Crease.Length == X.Length && math.dot(n2, nrm) < 0f) Crease[i] = 1;
                            nrm = n2;
                        }
                        if (inside && d < Contact) shortOf++;
                        x += nrm * step;
                    }
                    else
                    {
                        float s = math.min(step, d - Floor);
                        if (!(s > 0f)) continue;
                        x -= nrm * s;
                    }
                    X[i] = x;
                    n++;
                }
                Touched[0] = n;
                Touched[1] = shortOf;
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SmoothJob : IJob
        {
            [ReadOnly] public NativeArray<float> Weights;
            [ReadOnly] public NativeArray<int> RingStart, Ring;
            public NativeArray<float3> X;
            [ReadOnly] public NativeArray<byte> Flags;
            [ReadOnly] public NativeArray<float> InvMass;
            public float Strength, Dt;
            public NativeArray<int> Touched;
            public void Execute()
            {
                float rate = Rate(Dt);
                int np = X.Length;
                var next = new NativeArray<float3>(np, Allocator.Temp);
                var moved = new NativeArray<byte>(np, Allocator.Temp);
                int n = 0;
                for (int i = 0; i < np; i++)
                {
                    float3 x = X[i];
                    next[i] = x;
                    float w = Weights[i];
                    if (!(w > 0f) || !Movable(Flags[i], InvMass[i])) continue;
                    int a = RingStart[i], b = RingStart[i + 1];
                    if (b <= a) continue;
                    float3 sum = float3.zero;
                    for (int k = a; k < b; k++) sum += X[Ring[k]];
                    float3 mean = sum / (b - a);
                    float lambda = w * Strength * rate;
                    next[i] = x + lambda * (mean - x);
                    moved[i] = 1;
                    n++;
                }
                for (int i = 0; i < np; i++) if (moved[i] != 0) X[i] = next[i];
                Touched[0] = n;
                next.Dispose(); moved.Dispose();
            }
        }

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct RestoreJob : IJob
        {
            [ReadOnly] public NativeArray<float> Weights;
            [ReadOnly] public NativeArray<float3> Source;
            public NativeArray<float3> X;
            [ReadOnly] public NativeArray<byte> Flags;
            [ReadOnly] public NativeArray<float> InvMass;
            public float Strength, Dt;
            public NativeArray<int> Touched;
            public void Execute()
            {
                float rate = Rate(Dt);
                int n = 0;
                for (int i = 0; i < X.Length; i++)
                {
                    float w = Weights[i];
                    if (!(w > 0f) || !Movable(Flags[i], InvMass[i])) continue;
                    float3 x = X[i];
                    float k = RestoreShare * w * Strength * rate;
                    X[i] = x + k * (Source[i] - x);
                    n++;
                }
                Touched[0] = n;
            }
        }
    }
}
