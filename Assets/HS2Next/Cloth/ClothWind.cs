// (7.4) The scene's wind as a field of position and scene time:
//   w(x, t) = speed (1 + gust G(t / gustPeriod)) d + speed turbulence T(x / scale, t / 2) [+ the map's wind zones when on]
// d from yaw (degrees about the world's up, 0 = toward +z) and pitch (degrees, up positive); G a 1-D gradient noise in [-1, 1]; T a
// vector of three 4-D gradient noises (Perlin, "Improving Noise", 2002: the quintic fade, hashed gradients; the 4-D gradient set
// of the classic extension). The permutation comes from the seed by the repository's integer hash (the function of WetMath.Rng,
// never UnityEngine.Random), so the wind is a pure function of (values, seed, position, time). A directional zone adds
// main x 10 units/s along its forward and turbulence x 10 x T; a spherical zone the same outward from its centre, fading linearly
// to its radius. The chains (and 7.5's cloth) read the same value; each applies its own response.
using System;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace HS2Next.ClothKernel
{
    /// <summary>The scene's wind values (defaults: off).</summary>
    [Serializable]
    public struct ClothWindValues
    {
        /// <summary>Units/s (0-200); 0 = off.</summary>
        public float Speed;
        /// <summary>Degrees about the world's up (0 = toward +z) and up and down (-90-90).</summary>
        public float Yaw, Pitch;
        /// <summary>Gusts (0-1) and their period in seconds (0.5-20).</summary>
        public float Gust, GustPeriod;
        /// <summary>Turbulence (0-1) and the size of its swirls in units (1-50).</summary>
        public float Turbulence, Scale;
        /// <summary>The noise's seed (0-65535).</summary>
        public int Seed;
        /// <summary>The map's wind zones join.</summary>
        public bool Map;

        public static ClothWindValues Defaults => new ClothWindValues { Speed = 0f, Yaw = 0f, Pitch = 0f, Gust = 0.3f, GustPeriod = 4f, Turbulence = 0.3f, Scale = 5f, Seed = 1, Map = false };
    }

    /// <summary>A map wind zone (Unity's WindZone as read on the main thread).</summary>
    [Serializable]
    public struct ClothWindZone
    {
        public const int Directional = 0, Spherical = 1;
        public int Kind;
        public float3 Position, Forward;
        public float Radius, Main, Turbulence;
    }

    /// <summary>The scene's wind: its values, the permutation of its seed and the map's zones.</summary>
    public sealed class ClothWind : IDisposable
    {
        NativeArray<int> perm;
        int permSeed = int.MinValue;
        ClothWindValues values = ClothWindValues.Defaults;
        public NativeList<ClothWindZone> Zones;

        public ClothWind()
        {
            perm = new NativeArray<int>(512, Allocator.Persistent);
            Zones = new NativeList<ClothWindZone>(2, Allocator.Persistent);
            Set(ClothWindValues.Defaults);
        }

        public ClothWindValues Values => values;

        /// <summary>Sets the values (a new seed makes a new permutation).</summary>
        public void Set(in ClothWindValues v)
        {
            values = v;
            if (v.Seed != permSeed) { Permutation(v.Seed, perm); permSeed = v.Seed; }
        }

        /// <summary>The permutation table of the jobs (512 entries: 256 and their repeat).</summary>
        public NativeArray<int> Perm => perm;

        /// <summary>True when the wind acts: a speed above 0, or the map's zones switched on with at least one zone.</summary>
        public bool On => values.Speed > 0f || (values.Map && Zones.Length > 0);

        /// <summary>The wind at world points at scene time t (a Burst job, completed before it returns).</summary>
        public void Sample(NativeArray<float3> points, float t, NativeArray<float3> into)
        {
            new SampleJob { V = values, Perm = perm, Zones = Zones.AsArray(), X = points, T = t, Out = into }.Schedule(points.Length, 64).Complete();
        }

        public void Dispose()
        {
            if (perm.IsCreated) perm.Dispose();
            if (Zones.IsCreated) Zones.Dispose();
        }

        /// <summary>The repository's integer hash of (seed, index) (the function of WetMath.Rng before its scaling).</summary>
        public static ulong Hash(int seed, long index)
        {
            unchecked
            {
                ulong z = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (ulong)index * 0xD1342543DE82EF95UL + 0x9E3779B97F4A7C15UL;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                z ^= z >> 31;
                return z;
            }
        }

        /// <summary>The seed's permutation of 0-255 (Fisher-Yates by the hash, integers only), repeated once.</summary>
        public static void Permutation(int seed, NativeArray<int> into)
        {
            for (int i = 0; i < 256; i++) into[i] = i;
            for (int i = 255; i > 0; i--)
            {
                int j = (int)((Hash(seed, i) >> 11) % (ulong)(i + 1));
                int tmp = into[i]; into[i] = into[j]; into[j] = tmp;
            }
            for (int i = 0; i < 256; i++) into[256 + i] = into[i];
        }

        // ------------------------------------------------------------ the field (Burst)

        static float Fade(float t) => t * t * t * (t * (t * 6f - 15f) + 10f);

        static float Grad4(int h, float x, float y, float z, float w)
        {
            h &= 31;
            float u = h < 24 ? x : y;
            float v = h < 16 ? y : z;
            float s = h < 8 ? z : w;
            return ((h & 1) != 0 ? -u : u) + ((h & 2) != 0 ? -v : v) + ((h & 4) != 0 ? -s : s);
        }

        /// <summary>A 4-D gradient noise (about -1 to 1): the 16 lattice corners' hashed gradients, lerped along x, y, z, w by the fade.</summary>
        public static float Noise4(NativeArray<int> p, float4 q)
        {
            float4 f = math.floor(q);
            int4 c = (int4)f & 255;
            float4 r = q - f;
            float ux = Fade(r.x), uy = Fade(r.y), uz = Fade(r.z), uw = Fade(r.w);
            float vw0 = 0f, vw1 = 0f;
            for (int dw = 0; dw <= 1; dw++)
            {
                float vz0 = 0f, vz1 = 0f;
                for (int dz = 0; dz <= 1; dz++)
                {
                    float vy0 = 0f, vy1 = 0f;
                    for (int dy = 0; dy <= 1; dy++)
                    {
                        int h0 = p[p[p[p[c.x] + c.y + dy] + c.z + dz] + c.w + dw];
                        int h1 = p[p[p[p[c.x + 1] + c.y + dy] + c.z + dz] + c.w + dw];
                        float g0 = Grad4(h0, r.x, r.y - dy, r.z - dz, r.w - dw);
                        float g1 = Grad4(h1, r.x - 1f, r.y - dy, r.z - dz, r.w - dw);
                        float vx = math.lerp(g0, g1, ux);
                        if (dy == 0) vy0 = vx; else vy1 = vx;
                    }
                    float vy = math.lerp(vy0, vy1, uy);
                    if (dz == 0) vz0 = vy; else vz1 = vy;
                }
                float vz = math.lerp(vz0, vz1, uz);
                if (dw == 0) vw0 = vz; else vw1 = vz;
            }
            return math.lerp(vw0, vw1, uw);
        }

        /// <summary>A 1-D gradient noise in [-1, 1].</summary>
        public static float Noise1(NativeArray<int> p, float x)
        {
            float f = math.floor(x);
            int c = (int)f & 255;
            float r = x - f;
            float g0 = (p[c] & 15) / 7.5f - 1f, g1 = (p[c + 1] & 15) / 7.5f - 1f;
            float v = math.lerp(g0 * r, g1 * (r - 1f), Fade(r));
            return math.clamp(2f * v, -1f, 1f);
        }

        /// <summary>The turbulence vector T at (position / scale, time / 2): three 4-D noises at offset lattices.</summary>
        public static float3 Turbulence(NativeArray<int> p, float3 x, float t, float scale)
        {
            float4 q = new float4(x / math.max(scale, 1e-3f), t * 0.5f);
            return new float3(Noise4(p, q), Noise4(p, q + new float4(31.416f, 47.853f, 12.791f, 5.209f)), Noise4(p, q + new float4(-17.329f, 5.137f, 63.851f, 29.573f)));
        }

        /// <summary>The wind's main direction from yaw and pitch (degrees).</summary>
        public static float3 Direction(float yaw, float pitch)
        {
            float y = math.radians(yaw), pt = math.radians(pitch);
            return new float3(math.sin(y) * math.cos(pt), math.sin(pt), math.cos(y) * math.cos(pt));
        }

        /// <summary>The scene's wind at x and scene time t without the map's zones, and its turbulence part separately (Burst).</summary>
        public static float3 Base(in ClothWindValues v, NativeArray<int> p, float3 x, float t, bool turbulence = true)
        {
            if (!(v.Speed > 0f)) return float3.zero;
            float g = v.Gust > 0f ? Noise1(p, t / math.max(v.GustPeriod, 1e-3f)) : 0f;
            float3 w = v.Speed * (1f + v.Gust * g) * Direction(v.Yaw, v.Pitch);
            if (turbulence && v.Turbulence > 0f) w += v.Speed * v.Turbulence * Turbulence(p, x, t, v.Scale);
            return w;
        }

        /// <summary>The map's zones at x and t (when <see cref="ClothWindValues.Map"/> is on).</summary>
        public static float3 ZonesAt(in ClothWindValues v, NativeArray<int> p, NativeArray<ClothWindZone> zones, float3 x, float t)
        {
            float3 w = float3.zero;
            if (!v.Map) return w;
            for (int k = 0; k < zones.Length; k++)
            {
                var z = zones[k];
                float share = 1f;
                float3 dir = z.Forward;
                if (z.Kind == ClothWindZone.Spherical)
                {
                    float3 d = x - z.Position;
                    float l = math.length(d);
                    if (!(z.Radius > 0f) || l >= z.Radius) continue;
                    share = 1f - l / z.Radius;
                    dir = l > 1e-6f ? d / l : float3.zero;
                }
                w += share * 10f * z.Main * dir;
                if (z.Turbulence > 0f) w += share * 10f * z.Turbulence * Turbulence(p, x, t, v.Scale);
            }
            return w;
        }

        /// <summary>The whole wind at x and t (Burst).</summary>
        public static float3 At(in ClothWindValues v, NativeArray<int> p, NativeArray<ClothWindZone> zones, float3 x, float t) =>
            Base(v, p, x, t) + ZonesAt(v, p, zones, x, t);

        [BurstCompile(CompileSynchronously = true, FloatMode = FloatMode.Strict, FloatPrecision = FloatPrecision.Standard)]
        struct SampleJob : IJobParallelFor
        {
            public ClothWindValues V;
            [ReadOnly] public NativeArray<int> Perm;
            [ReadOnly] public NativeArray<ClothWindZone> Zones;
            [ReadOnly] public NativeArray<float3> X;
            public float T;
            public NativeArray<float3> Out;
            public void Execute(int i) => Out[i] = At(V, Perm, Zones, X[i], T);
        }
    }
}
