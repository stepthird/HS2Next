// Draws nothing (M8): a material slot that must draw nothing, today the
// submeshes of a wet film renderer other than the film (Runtime/Scene/Runtime/Wet/WetFilm.cs). Until Phase 3.3 it was the
// ShaderMap target of KriptoFX's grab-pass distortion. Its only pass has a light mode no URP renderer draws.
Shader "HS2Next/Hidden/NoDraw"
{
    Properties { }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "NoDraw"
            Tags { "LightMode"="HS2NextNoDraw" }
            ColorMask 0
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 Vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
