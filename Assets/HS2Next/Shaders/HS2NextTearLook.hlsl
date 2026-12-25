// The look of torn clothes (Phase 7.3a): a ragged edge, a fringe of loose threads that cross the edge
// along the weave, a lighter edge (fuzz) and a dark band that reads as the cloth's thickness, drawn on the garment replacement
// shaders from a per-vertex look stream. Only the passes of the 21 garment shaders and of HS2Next/Hidden/WetFilm include this file:
// each declares `#pragma dynamic_branch_local _HS2_TEAR` and `#define HS2_TEAR_LOOK` before its family include, and the family
// includes this file after its UnityPerMaterial buffer. A material without the keyword runs none of it.
//
// Inputs
//   look  (vertex TEXCOORD6, interpolated in TEXCOORD5) = (rest position xyz, distance d to the nearest tear edge; far = a value above
//         every reach, ClothLookDerive.Far), in
//         rest-space units of the garment's source mesh (1 unit = 10 cm); written by the runtime on the renderer's own copy mesh
//   uv    the garment's uv0 (the weave: its axes are the cloth's warp and weft)
//   _HS2TearFray = (fray width, thread pitch, threads (share kept), thread length spread)   \  hidden properties of the 21 and the
//   _HS2TearRag  = (raggedness, ragged size, edge colour -1..1, edge band)                   |  film, members of the family's
//   _HS2TearMisc = (seed offset, small-hole count, 0, 0)                                     /  UnityPerMaterial buffer
//   _HS2TearHoleTex = the small holes, a 64 x 1 RGBAFloat texture (rest centre xyz, radius), point and clamp, read with Load
//   (form 2: undeclared UnityPerMaterial members reach every pass but cost the shaders their SRP-Batcher compatibility,
//   QL0 2026-11-12; ModShaderTest M2, the snapshots and the material listings leave the prefix _HS2Tear out)
//
// The per-pixel function, lengths in rest-space units:
//   1. the nearest source by normalized distance (the hole scale, the lead's ruling of 2026-11-12 "small holes stay small"): a tear's
//      edge e* = d with scale 1; a small hole k < count e* = (|p - c_k| - r_k) / sigma_k with sigma_k = min(1, r_k / (2 raggedness +
//      fray)) (1 when that sum is 0); e0 = the smallest e* (the edge on a tie), sigma0 = its source's scale
//   2. screen derivatives of uv, p and d, taken before any divergent branch (a hole's distance gradient is analytic, (p - c) / |p - c|,
//      so a pixel where the edge and a hole meet takes its own source's direction: no seam from a 2 x 2 quad across the two)
//   3. reach R = 3 fray + 2 raggedness + band (the unscaled values); e0 > R: untouched (almost every pixel of a torn garment)
//   Steps 4-9 run with every length of the look multiplied by sigma0 (raggedness, ragged size, fray, band, thread pitch; the shares
//   and the tint are not lengths). They are written in the source's normalized space instead, which is the same function: the
//   distance is e0, the noise is sampled at p / sigma0 and the weave's lengths |P_u|, |P_v| are divided by sigma0, so that at a tear's
//   edge (sigma0 = 1) every value is the one of the unscaled function, bit for bit (the selects keep sigma0 out of that path).
//   4. ragged edge: n = fBm(p / size + seed offset) in [-1, 1] (three octaves of value noise: PCG3D lattice of Jarzynski and Olano
//      2020, Perlin's 2002 quintic fade, lacunarity 2.17 with a fixed offset per octave, gain 0.5, / 0.875); e = e0 - raggedness (1 + n);
//      e < 0 is cut (the drawn edge lies 0 to 2 raggedness inside the mesh's boundary, never outside)
//   5. fuzz w = 1 - smoothstep(fray, 3 fray, e); band b = 1 for fray <= e < fray + band
//   6. e >= fray: solid cloth, kept and tinted
//   7. the fringe 0 <= e < fray (Metaaphanon et al. 2009: the yarns along the edge are gone, those across it remain as loose ends):
//      the weave frame P_u, P_v from the derivatives; the threads cross the edge along the UV axis closer to the edge's normal and are
//      counted along the other one (s = v |P_v| / pitch or u |P_u| / pitch), wander sideways by up to 0.2 pitch, are present with the
//      share `threads`, end at fray x spread x h2 from the cut, taper over their last 0.35 fray and are 0.55 pitch wide
//   8. threads under two pixels (footprint of s over 0.5 pitch a pixel) or a degenerate UV: the fringe's expected cover against the
//      4 x 4 ordered dither; the cover is step 7's own expectation in closed form (the lead's ruling of 2026-11-12, beside SPEC 7.3's
//      threads x 0.55 x saturate(e / (fray spread)), which leaves out the tapered ends): threads x 0.55 x (G(x) - G(x - min(x, L))) / L with
//      x = e / fray, L = spread and G the integral of the width factor lerp(0.3, 1, saturate(t / 0.35)), so both paths draw the same share
//   9. tint (colour passes): edge colour t >= 0 lightens towards lerp(albedo, 1.15 L + 0.2, 0.6) by t w, t < 0 darkens by 0.7 t w;
//      then x (1 - 0.55 b)
#ifndef HS2NEXT_TEAR_LOOK_INCLUDED
#define HS2NEXT_TEAR_LOOK_INCLUDED

#define HS2_TEAR_MAX_HOLES 64
TEXTURE2D(_HS2TearHoleTex);
#define HS2_TEAR_HOLE(k) LOAD_TEXTURE2D(_HS2TearHoleTex, int2(k, 0))

// PCG3D (Jarzynski and Olano 2020).
uint3 HS2TearPcg3d(uint3 v)
{
    v = v * 1664525u + 1013904223u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    v ^= v >> 16u;
    v.x += v.y * v.z; v.y += v.z * v.x; v.z += v.x * v.y;
    return v;
}

// The top 24 bits of a hash as a number in [0, 1).
float HS2TearUnit(uint h) { return (h >> 8) * (1.0 / 16777216.0); }

float HS2TearLattice(int3 i) { return HS2TearUnit(HS2TearPcg3d(asuint(i)).x); }

// Value noise in [-1, 1]: lattice values in [0, 1) blended with Perlin's quintic fade.
float HS2TearValueNoise(float3 x)
{
    float3 fl = floor(x);
    int3 i = (int3)fl;
    float3 f = x - fl;
    float3 u = f * f * f * (f * (f * 6 - 15) + 10);
    float n000 = HS2TearLattice(i), n100 = HS2TearLattice(i + int3(1, 0, 0));
    float n010 = HS2TearLattice(i + int3(0, 1, 0)), n110 = HS2TearLattice(i + int3(1, 1, 0));
    float n001 = HS2TearLattice(i + int3(0, 0, 1)), n101 = HS2TearLattice(i + int3(1, 0, 1));
    float n011 = HS2TearLattice(i + int3(0, 1, 1)), n111 = HS2TearLattice(i + int3(1, 1, 1));
    float a = lerp(lerp(n000, n100, u.x), lerp(n010, n110, u.x), u.y);
    float b = lerp(lerp(n001, n101, u.x), lerp(n011, n111, u.x), u.y);
    return lerp(a, b, u.z) * 2 - 1;
}

// Three octaves, lacunarity 2.17 with a fixed offset per octave, gain 0.5, scaled to [-1, 1].
float HS2TearFbm(float3 x)
{
    float s = 0, a = 0.5;
    [unroll] for (int k = 0; k < 3; k++)
    {
        s += a * HS2TearValueNoise(x);
        x = x * 2.17 + float3(17.3, 5.1, 11.7);
        a *= 0.5;
    }
    return s / 0.875;
}

// 4 x 4 ordered dither threshold (k + 1) / 16 at this pixel, y counted from the bottom (the same matrix and convention as the
// AIT family's HS2Bayer4).
float HS2TearBayer4(float4 positionCS)
{
    uint2 q = (uint2)positionCS.xy;
    uint y = q.y;
#if UNITY_UV_STARTS_AT_TOP
    if (_ProjectionParams.x > 0) y = (uint)(_ScreenParams.y - 1 - positionCS.y + 0.5);
#endif
    const float m[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };
    return (m[(y & 3) * 4 + (q.x & 3)] + 1) / 16.0;
}

// The integral from 0 to t of a thread's width factor lerp(0.3, 1, saturate(s / 0.35)) (t in fray widths).
float HS2TearTaperIntegral(float t) { return t <= 0.35 ? 0.3 * t + t * t : t - 0.1225; }

// Step 8's cover: the share of the exact path's fringe kept at e (threads x 0.55 x the mean width factor over the loose ends, which lie
// uniformly in [0, fray x spread) from the cut).
float HS2TearCover(float e, float fw, float threads, float spread)
{
    float x = e / max(fw, 1e-6);
    if (spread < 1e-3) return threads * 0.55 * lerp(0.3, 1.0, saturate(x / 0.35));
    return threads * 0.55 * (HS2TearTaperIntegral(x) - HS2TearTaperIntegral(x - min(x, spread))) / spread;
}

struct HS2TearResult { float keep; float fuzz; float band; };

HS2TearResult HS2TearUntouched()
{
    HS2TearResult r;
    r.keep = 1; r.fuzz = 0; r.band = 0;
    return r;
}

// The hole scale of a small hole of radius r under the look's raggedness and fray width (the lead's ruling of 2026-11-12; the same
// formula as S's ClothLookValues.HoleScale and HoleDistance, which the reveal reads): min(1, r / (2 raggedness + fray)), 1 when that
// sum is 0, 0 for r <= 0 (such a hole's normalized distance is infinite: it is never the nearest source).
float HS2TearHoleScale(float r, float rag, float fw)
{
    float sum = 2 * rag + fw;
    return r <= 0 ? 0 : (sum > 0 ? min(1.0, r / sum) : 1.0);
}

struct HS2TearSource { float e; float scale; float3 centre; bool hole; };

// Step 1: the nearest tear edge or small hole by normalized distance (the loop runs over the count, not the cap).
HS2TearSource HS2TearNearest(float4 look, float rag, float fw)
{
    HS2TearSource s;
    s.e = look.w; s.scale = 1; s.centre = 0; s.hole = false;
    int n = (int)min(_HS2TearMisc.y, HS2_TEAR_MAX_HOLES);
    [loop] for (int k = 0; k < n; k++)
    {
        float4 h = HS2_TEAR_HOLE(k);
        float sc = HS2TearHoleScale(h.w, rag, fw);
        float ek = sc > 0 ? (length(look.xyz - h.xyz) - h.w) / sc : 3.402823e38;
        if (ek < s.e) { s.e = ek; s.scale = sc; s.centre = h.xyz; s.hole = true; }
    }
    return s;
}

// Steps 1-8: whether the pixel is kept, and its fuzz and band weights.
HS2TearResult HS2TearEval(float4 look, float2 uv, float4 positionCS)
{
    HS2TearResult r = HS2TearUntouched();
    float3 p = look.xyz;
    float fw = _HS2TearFray.x, pitch = max(_HS2TearFray.y, 1e-6), threads = _HS2TearFray.z, spread = _HS2TearFray.w;
    float rag = _HS2TearRag.x, size = max(_HS2TearRag.y, 1e-6), bandW = _HS2TearRag.w;
    HS2TearSource src = HS2TearNearest(look, rag, fw);
    float e0 = src.e;
    float2 duvx = ddx(uv), duvy = ddy(uv);
    float3 dpx = ddx(p), dpy = ddy(p);
    float dex = ddx(look.w), dey = ddy(look.w);
    float reach = 3 * fw + 2 * rag + bandW;
    [branch] if (e0 > reach) return r;
    // the source's normalized space (sigma0 = 1 at a tear's edge: the selects leave p as it is)
    float3 pn = src.hole ? p / src.scale : p;
    float e = e0 - rag * (1 + HS2TearFbm(pn / size + _HS2TearMisc.x));
    if (e < 0) { r.keep = 0; return r; }
    r.fuzz = fw > 0 ? 1 - smoothstep(fw, 3 * fw, e) : 0;
    r.band = (e >= fw && e < fw + bandW) ? 1 : 0;
    if (e >= fw) return r;
    // the fringe: the weave frame from the derivatives (P_u = dp/du, P_v = dp/dv; e_u, e_v the same solve for d at a tear's edge, the
    // analytic gradient's projections at a hole)
    float det = duvx.x * duvy.y - duvx.y * duvy.x;
    bool degenerate = abs(det) < 1e-20;
    float idet = degenerate ? 0 : 1 / det;
    float3 pu = (dpx * duvy.y - dpy * duvx.y) * idet, pv = (dpy * duvx.x - dpx * duvy.x) * idet;
    float3 radial = p - src.centre;
    radial *= rsqrt(max(dot(radial, radial), 1e-30));
    float eu = src.hole ? dot(pu, radial) : (dex * duvy.y - dey * duvx.y) * idet;
    float ev = src.hole ? dot(pv, radial) : (dey * duvx.x - dex * duvy.x) * idet;
    float lu = length(pu), lv = length(pv);
    bool alongU = abs(eu) * lv >= abs(ev) * lu;            // the edge's normal is closer to u: the threads run along u
    // the weave's lengths in the source's normalized space (thread pitch x sigma0)
    lu = src.hole ? lu / src.scale : lu;
    lv = src.hole ? lv / src.scale : lv;
    uint axis = alongU ? 1u : 2u;
    float s = alongU ? uv.y * lv / pitch : uv.x * lu / pitch;
    float footprint = alongU ? (abs(duvx.y) + abs(duvy.y)) * lv / pitch : (abs(duvx.x) + abs(duvy.x)) * lu / pitch;
    if (degenerate || footprint > 0.5)
    {
        float cover = HS2TearCover(e, fw, threads, spread);
        r.keep = cover >= HS2TearBayer4(positionCS) ? 1 : 0;
        return r;
    }
    uint seed = asuint(_HS2TearMisc.x);
    float id0 = floor(s);
    uint3 h0 = HS2TearPcg3d(uint3(asuint((int)id0), axis, seed));
    float sw = s + 0.2 * HS2TearValueNoise(float3(e / (0.35 * fw), id0 * 0.37, HS2TearUnit(h0.z)));
    float id = floor(sw), f = sw - id;
    uint3 h = HS2TearPcg3d(uint3(asuint((int)id), axis, seed));
    float tip = e - fw * spread * HS2TearUnit(h.y);           // from the thread's loose end, inwards
    float halfWidth = 0.275 * lerp(0.3, 1.0, saturate(tip / (0.35 * fw)));
    r.keep = (HS2TearUnit(h.x) < threads && tip >= 0 && abs(f - 0.5) < halfWidth) ? 1 : 0;
    return r;
}

// Step 9: the edge colour and the band on the albedo.
half3 HS2TearTint(half3 albedo, HS2TearResult r)
{
    float t = _HS2TearRag.z;
    float3 a = albedo;
    float lum = dot(a, float3(0.299, 0.587, 0.114));
    float3 light = lerp(a, (1.15 * lum + 0.2).xxx, 0.6);
    a = t >= 0 ? lerp(a, light, t * r.fuzz) : a * (1 + 0.7 * t * r.fuzz);
    return (half3)(a * (1 - 0.55 * r.band));
}

// Colour passes: clip by the look when the material carries the mark; the result feeds HS2TearTint.
HS2TearResult HS2TearApply(float4 look, float2 uv, float4 positionCS)
{
    HS2TearResult r = HS2TearUntouched();
    if (_HS2_TEAR)
    {
        r = HS2TearEval(look, uv, positionCS);
        clip(r.keep - 0.5);
    }
    return r;
}

// Shadow, depth, motion-vector and depth-normal passes: the same clip (steps 1-8).
void HS2TearClip(float4 look, float2 uv, float4 positionCS)
{
    if (_HS2_TEAR) clip(HS2TearEval(look, uv, positionCS).keep - 0.5);
}
#endif
