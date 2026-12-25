// The wide screen-space mosaic (method (b), option render.mosaicWide). Drawn by
// MosaicWideFeature / MosaicWidePass (Runtime/Rendering/Passes) after post-processing and the depth of field. Every
// coordinate below is a render-target pixel as SV_Position gives it (the mask is drawn with UNITY_MATRIX_VP as
// cmd.SetViewProjectionMatrices sets it for a bound render texture, so the mask, the camera colour and the CPU's anchors share
// one pixel grid). Up to four groups (characters), group g in channel g of the mask, each with its block B (pixels) and its grid
// anchor (pixels):
//   Seeds (73f, the owner's decision of 2026-11-11: the wide mosaic follows what is visible): the 3D members (the genital meshes)
//                 are drawn into _HS2MWMask, the members on the body's surface (o_mnpa, o_mnpb) into _HS2MWMaskS: passes 13-16 write
//                 0.5 on every pixel of the member (no depth test), the visible passes 1 (every mask pass blends by max); every visible-pixel
//                 fragment is dropped where _HS2MWLayer (the opacity of the character's blended layers over it, MosaicLayerPass) is at
//                 least _HS2MWLayerTheta (0.75)
//   9-12 Mask     DrawRenderer of a member with the camera's view-projection UNITY_MATRIX_VP (the pass sets it with
//                 cmd.SetViewProjectionMatrices from the inputs URP's camera setup uses; jitter included) and the member's depth
//                 placement (HS2NextMosaicDepth.hlsl: the same position and constant offset), depth-tested
//                 LEqual against the camera's depth buffer (ZWrite off): writes 1 into channel g (pass 9 + g) exactly
//                 where the member won the depth test in the frame - nothing under clothes, an arm or the body
//   0-3 Mask      the same for a multisampled camera (its depth buffer cannot be attached here): the member's eye depth
//                 against the camera depth texture with a 0.002 % + 0.0005 tolerance
//   13-16 Foot    a surface member's every pixel (ZTest Always, both faces as the masks) into _HS2MWMaskS, channel g, value 0.5
//   4 Quarter     _HS2MWMask and _HS2MWMaskS reduced 4 x 4 -> 1 by max (RGBA8, two targets; the pass draws only the groups' rectangles)
//   5 Occupancy   per group at block resolution (R8): 1 when a quarter texel overlapping the block's pixel rectangle holds a
//                 3D member of the group; else, when one holds a surface member, 1 when the block's visible surface-member
//                 pixels are at least _HS2MWSeedK (0.25) of its surface-member pixels (counted over the block's own pixels).
//                 The scan covers at most 128 x 128 quarter texels (512 x 512 px) for the 3D members and 256 x 256 px for
//                 the surface-member count, from the block's low corner; a larger block (only at extreme close-ups or large
//                 captures) is judged from that part and relies on the two-block dilation from its neighbours
//   17 Layer      the opacity of the blended layers: 1 - the largest channel of (_HS2MWLayerW - _HS2MWLayerB), the same layers
//                 drawn over white and over black (MosaicLayerPass)
//   6 Dilate      per group at block resolution: the occupancy grown by two blocks (every block within 1.5 blocks of a
//                 covered pixel is covered; conservative)
//   7 Mean        per group at block resolution (RGBA16F): the mean of 4 x 4 bilinear samples of the camera colour over the
//                 block (the part inside the frame)
//   8 Composite   full resolution: the first group (sorted by B, largest first: the larger block wins) whose dilated block
//                 covers the pixel gives the block's mean; other pixels keep the camera colour. _HS2MWDebug = 1 (Editor tests; the pass sets it per draw)
//                 writes the coverage instead: (1, (g + 1) / 8, B / 256) on covered pixels, black elsewhere.
Shader "HS2Next/Hidden/HS2MosaicWide"
{
    Properties { }
    HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        #include "HS2NextMosaicDepth.hlsl"

        // mask (globals set by the pass for DrawRenderer; the clip position from UNITY_MATRIX_VP)
        float4x4 _HS2MWView;
        TEXTURE2D(_HS2MWDepth);
        float4 _HS2MWSize;          // render width, height, 1 / width, 1 / height
        float4 _HS2MWDepthParams;   // 1 = orthographic, near, far, unused
        // reductions and composite (property blocks)
        TEXTURE2D(_HS2MWMask);
        TEXTURE2D(_HS2MWQuarter);
        TEXTURE2D(_HS2MWOcc);
        TEXTURE2D(_HS2MWMaskS);
        TEXTURE2D(_HS2MWQuarterF);
        TEXTURE2D(_HS2MWLayer);
        TEXTURE2D(_HS2MWLayerB);
        TEXTURE2D(_HS2MWLayerW);
        float _HS2MWSeedK, _HS2MWLayerTheta;
        float4 _HS2MWGroup;         // B, anchor x, anchor y, channel
        float4 _HS2MWGrid;          // first block index x, y, blocks x, y
        float _HS2MWCount, _HS2MWDebug;
        TEXTURE2D(_HS2MWDil0); TEXTURE2D(_HS2MWDil1); TEXTURE2D(_HS2MWDil2); TEXTURE2D(_HS2MWDil3);
        TEXTURE2D(_HS2MWMean0); TEXTURE2D(_HS2MWMean1); TEXTURE2D(_HS2MWMean2); TEXTURE2D(_HS2MWMean3);
        float4 _HS2MWGroup0, _HS2MWGroup1, _HS2MWGroup2, _HS2MWGroup3;
        float4 _HS2MWGrid0, _HS2MWGrid1, _HS2MWGrid2, _HS2MWGrid3;

        // ---------------------------------------------------------------- mask
        struct MaskA { float4 pos : POSITION; float3 n : NORMAL; };
        struct MaskV { float4 pos : SV_POSITION; float eye : TEXCOORD0; };

        MaskV MaskVert(MaskA a)
        {
            MaskV o;
            float4 w = float4(HS2MosaicPositionWS(a.pos.xyz, a.n), 1.0);
            o.pos = TransformWorldToHClip(w.xyz);
            o.eye = -mul(_HS2MWView, w).z;
            return o;
        }

        float SceneEye(float raw)
        {
            if (_HS2MWDepthParams.x > 0.5)
            {
            #if UNITY_REVERSED_Z
                raw = 1.0 - raw;
            #endif
                return lerp(_HS2MWDepthParams.y, _HS2MWDepthParams.z, raw);
            }
            return LinearEyeDepth(raw, _ZBufferParams);
        }

        float MaskVisible(MaskV i)
        {
            int2 p = clamp((int2)i.pos.xy, int2(0, 0), (int2)_HS2MWSize.xy - 1);
            float scene = SceneEye(LOAD_TEXTURE2D(_HS2MWDepth, p).r);
            return i.eye <= scene * 1.00002 + 0.0005 ? 1.0 : 0.0;
        }

        // 1 where the character's blended layers over the pixel are opaque enough to hide it (no seed there)
        float LayerOpaque(MaskV i)
        {
            int2 p = (int2)i.pos.xy;
            return LOAD_TEXTURE2D(_HS2MWLayer, p).r >= _HS2MWLayerTheta ? 1.0 : 0.0;
        }

        half4 MaskFragR(MaskV i) : SV_Target { clip(MaskVisible(i) - 0.5); clip(0.5 - LayerOpaque(i)); return half4(1, 0, 0, 0); }
        half4 MaskFragG(MaskV i) : SV_Target { clip(MaskVisible(i) - 0.5); clip(0.5 - LayerOpaque(i)); return half4(0, 1, 0, 0); }
        half4 MaskFragB(MaskV i) : SV_Target { clip(MaskVisible(i) - 0.5); clip(0.5 - LayerOpaque(i)); return half4(0, 0, 1, 0); }
        half4 MaskFragA(MaskV i) : SV_Target { clip(MaskVisible(i) - 0.5); clip(0.5 - LayerOpaque(i)); return half4(0, 0, 0, 1); }
        half4 MaskDepthFragR(MaskV i) : SV_Target { clip(0.5 - LayerOpaque(i)); return half4(1, 0, 0, 0); }
        half4 MaskDepthFragG(MaskV i) : SV_Target { clip(0.5 - LayerOpaque(i)); return half4(0, 1, 0, 0); }
        half4 MaskDepthFragB(MaskV i) : SV_Target { clip(0.5 - LayerOpaque(i)); return half4(0, 0, 1, 0); }
        half4 MaskDepthFragA(MaskV i) : SV_Target { clip(0.5 - LayerOpaque(i)); return half4(0, 0, 0, 1); }
        half4 FootFragR(MaskV i) : SV_Target { return half4(0.5, 0, 0, 0); }
        half4 FootFragG(MaskV i) : SV_Target { return half4(0, 0.5, 0, 0); }
        half4 FootFragB(MaskV i) : SV_Target { return half4(0, 0, 0.5, 0); }
        half4 FootFragA(MaskV i) : SV_Target { return half4(0, 0, 0, 0.5); }

        // ---------------------------------------------------------------- reductions
        struct QuarterOut { half4 m : SV_Target0; half4 f : SV_Target1; };

        QuarterOut FragQuarter(Varyings i)
        {
            int2 q = (int2)i.positionCS.xy;
            int2 maxP = (int2)_HS2MWSize.xy - 1;
            QuarterOut o;
            o.m = 0; o.f = 0;
            [unroll] for (int y = 0; y < 4; y++)
                [unroll] for (int x = 0; x < 4; x++)
                {
                    int2 p = min(q * 4 + int2(x, y), maxP);
                    o.m = max(o.m, LOAD_TEXTURE2D(_HS2MWMask, p));
                    o.f = max(o.f, LOAD_TEXTURE2D(_HS2MWMaskS, p));
                }
            return o;
        }

        half Channel(half4 m, int c) { return c == 0 ? m.r : c == 1 ? m.g : c == 2 ? m.b : m.a; }

        // The pixel rectangle [lo, hi) of block texel t of a group (clamped to the frame).
        void BlockRect(int2 t, float4 group, float4 grid, out float2 lo, out float2 hi)
        {
            float2 k = float2(t) + grid.xy;
            lo = group.yz + k * group.x;
            hi = lo + group.x;
            lo = clamp(lo, 0, _HS2MWSize.xy);
            hi = clamp(hi, 0, _HS2MWSize.xy);
        }

        half4 FragOccupancy(Varyings i) : SV_Target
        {
            float2 lo, hi;
            BlockRect((int2)i.positionCS.xy, _HS2MWGroup, _HS2MWGrid, lo, hi);
            if (any(hi <= lo)) return 0;
            int2 q0 = (int2)floor(lo / 4.0), q1 = (int2)floor((hi - 1.0) / 4.0);
            q1 = min(q1, q0 + 127);   // scan cap 512 x 512 px (header)
            int c = (int)_HS2MWGroup.w;
            bool surface = false;
            [loop] for (int y = q0.y; y <= q1.y; y++)
                [loop] for (int x = q0.x; x <= q1.x; x++)
                {
                    if (Channel(LOAD_TEXTURE2D(_HS2MWQuarter, int2(x, y)), c) > 0.5) return 1;
                    if (Channel(LOAD_TEXTURE2D(_HS2MWQuarterF, int2(x, y)), c) > 0.25) surface = true;
                }
            if (!surface) return 0;
            // the surface members: the block's own pixels (centres in [lo, hi)), visible against all
            int2 p0 = (int2)ceil(lo - 0.5), p1 = min((int2)ceil(hi - 0.5) - 1, p0 + 255);   // count cap 256 x 256 px (header)
            float seen = 0, all = 0;
            [loop] for (int py = p0.y; py <= p1.y; py++)
                [loop] for (int px = p0.x; px <= p1.x; px++)
                {
                    half v = Channel(LOAD_TEXTURE2D(_HS2MWMaskS, int2(px, py)), c);
                    seen += v > 0.75 ? 1 : 0;
                    all += v > 0.25 ? 1 : 0;
                }
            return seen > 0.5 && seen >= _HS2MWSeedK * all ? 1 : 0;
        }

        half4 FragLayer(Varyings i) : SV_Target
        {
            int2 p = (int2)i.positionCS.xy;
            half3 d = LOAD_TEXTURE2D(_HS2MWLayerW, p).rgb - LOAD_TEXTURE2D(_HS2MWLayerB, p).rgb;
            return half4(saturate(1.0 - max(d.r, max(d.g, d.b))), 0, 0, 1);
        }

        half4 FragDilate(Varyings i) : SV_Target
        {
            int2 t = (int2)i.positionCS.xy;
            int2 n = (int2)_HS2MWGrid.zw - 1;
            half o = 0;
            [unroll] for (int y = -2; y <= 2; y++)
                [unroll] for (int x = -2; x <= 2; x++)
                    o = max(o, LOAD_TEXTURE2D(_HS2MWOcc, clamp(t + int2(x, y), int2(0, 0), n)).r);
            return o;
        }

        half4 FragMean(Varyings i) : SV_Target
        {
            float2 lo, hi;
            BlockRect((int2)i.positionCS.xy, _HS2MWGroup, _HS2MWGrid, lo, hi);
            if (any(hi <= lo)) return 0;
            float2 step = (hi - lo) / 4.0;
            half3 sum = 0;
            [unroll] for (int y = 0; y < 4; y++)
                [unroll] for (int x = 0; x < 4; x++)
                {
                    float2 uv = (lo + (float2(x, y) + 0.5) * step) * _HS2MWSize.zw;
                    sum += SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;
                }
            return half4(sum / 16.0, 1);
        }

        // ---------------------------------------------------------------- composite
        bool Covered(TEXTURE2D_PARAM(dil, s0), TEXTURE2D_PARAM(mean, s1), float4 group, float4 grid, float2 px, out half3 c)
        {
            c = 0;
            float2 k = floor((px - group.yz) / group.x);
            int2 t = (int2)(k - grid.xy);
            if (any(t < 0) || any(t >= (int2)grid.zw)) return false;
            if (LOAD_TEXTURE2D(dil, t).r < 0.5) return false;
            c = LOAD_TEXTURE2D(mean, t).rgb;
            return true;
        }

        half4 Covering(int g, float4 group, half3 c)
        {
            return _HS2MWDebug > 0.5 ? half4(1, (g + 1) / 8.0, group.x / 256.0, 1) : half4(c, 1);
        }

        half4 FragComposite(Varyings i) : SV_Target
        {
            float2 px = floor(i.positionCS.xy) + 0.5;
            half3 c;
            if (_HS2MWCount > 0.5 && Covered(TEXTURE2D_ARGS(_HS2MWDil0, sampler_PointClamp), TEXTURE2D_ARGS(_HS2MWMean0, sampler_PointClamp), _HS2MWGroup0, _HS2MWGrid0, px, c)) return Covering(0, _HS2MWGroup0, c);
            if (_HS2MWCount > 1.5 && Covered(TEXTURE2D_ARGS(_HS2MWDil1, sampler_PointClamp), TEXTURE2D_ARGS(_HS2MWMean1, sampler_PointClamp), _HS2MWGroup1, _HS2MWGrid1, px, c)) return Covering(1, _HS2MWGroup1, c);
            if (_HS2MWCount > 2.5 && Covered(TEXTURE2D_ARGS(_HS2MWDil2, sampler_PointClamp), TEXTURE2D_ARGS(_HS2MWMean2, sampler_PointClamp), _HS2MWGroup2, _HS2MWGrid2, px, c)) return Covering(2, _HS2MWGroup2, c);
            if (_HS2MWCount > 3.5 && Covered(TEXTURE2D_ARGS(_HS2MWDil3, sampler_PointClamp), TEXTURE2D_ARGS(_HS2MWMean3, sampler_PointClamp), _HS2MWGroup3, _HS2MWGrid3, px, c)) return Covering(3, _HS2MWGroup3, c);
            if (_HS2MWDebug > 0.5) return half4(0, 0, 0, 1);
            return LOAD_TEXTURE2D_X(_BlitTexture, (int2)i.positionCS.xy);
        }
    ENDHLSL

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off

        Pass { Name "MaskR" Tags { "LightMode"="HS2NextFullscreen" } ColorMask R BlendOp Max Blend One One Cull Off HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskFragR
            ENDHLSL }
        Pass { Name "MaskG" Tags { "LightMode"="HS2NextFullscreen" } ColorMask G BlendOp Max Blend One One Cull Off HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskFragG
            ENDHLSL }
        Pass { Name "MaskB" Tags { "LightMode"="HS2NextFullscreen" } ColorMask B BlendOp Max Blend One One Cull Off HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskFragB
            ENDHLSL }
        Pass { Name "MaskA" Tags { "LightMode"="HS2NextFullscreen" } ColorMask A BlendOp Max Blend One One Cull Off HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskFragA
            ENDHLSL }
        Pass { Name "Quarter" Tags { "LightMode"="HS2NextFullscreen" } HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragQuarter
            ENDHLSL }
        Pass { Name "Occupancy" Tags { "LightMode"="HS2NextFullscreen" } HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragOccupancy
            ENDHLSL }
        Pass { Name "Dilate" Tags { "LightMode"="HS2NextFullscreen" } HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDilate
            ENDHLSL }
        Pass { Name "Mean" Tags { "LightMode"="HS2NextFullscreen" } HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragMean
            ENDHLSL }
        Pass { Name "Composite" Tags { "LightMode"="HS2NextFullscreen" } HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragComposite
            ENDHLSL }
        Pass { Name "MaskDepthR" Tags { "LightMode"="HS2NextFullscreen" } ColorMask R BlendOp Max Blend One One Cull Off ZTest LEqual ZWrite Off Offset 0, -1 HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskDepthFragR
            ENDHLSL }
        Pass { Name "MaskDepthG" Tags { "LightMode"="HS2NextFullscreen" } ColorMask G BlendOp Max Blend One One Cull Off ZTest LEqual ZWrite Off Offset 0, -1 HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskDepthFragG
            ENDHLSL }
        Pass { Name "MaskDepthB" Tags { "LightMode"="HS2NextFullscreen" } ColorMask B BlendOp Max Blend One One Cull Off ZTest LEqual ZWrite Off Offset 0, -1 HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskDepthFragB
            ENDHLSL }
        Pass { Name "MaskDepthA" Tags { "LightMode"="HS2NextFullscreen" } ColorMask A BlendOp Max Blend One One Cull Off ZTest LEqual ZWrite Off Offset 0, -1 HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment MaskDepthFragA
            ENDHLSL }
        Pass { Name "FootR" Tags { "LightMode"="HS2NextFullscreen" } ColorMask R BlendOp Max Blend One One Cull Off ZTest Always ZWrite Off HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment FootFragR
            ENDHLSL }
        Pass { Name "FootG" Tags { "LightMode"="HS2NextFullscreen" } ColorMask G BlendOp Max Blend One One Cull Off ZTest Always ZWrite Off HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment FootFragG
            ENDHLSL }
        Pass { Name "FootB" Tags { "LightMode"="HS2NextFullscreen" } ColorMask B BlendOp Max Blend One One Cull Off ZTest Always ZWrite Off HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment FootFragB
            ENDHLSL }
        Pass { Name "FootA" Tags { "LightMode"="HS2NextFullscreen" } ColorMask A BlendOp Max Blend One One Cull Off ZTest Always ZWrite Off HLSLPROGRAM
            #pragma vertex MaskVert
            #pragma fragment FootFragA
            ENDHLSL }
        Pass { Name "Layer" Tags { "LightMode"="HS2NextFullscreen" } HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragLayer
            ENDHLSL }
    }
}
