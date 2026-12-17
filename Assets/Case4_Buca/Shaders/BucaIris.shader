// Covers the screen except for a round opening in the middle: the far end of the hole as the camera falls through it.
// Use on a quad in front of the camera; the vertex stage stretches it over the whole screen.
Shader "RoqCase/Buca/Iris"
{
    Properties
    {
        _Color ("Colour", Color) = (0.03, 0.02, 0.08, 1)
        _Radius ("Opening, in screen heights", Float) = 0
        _Softness ("Edge softness", Float) = 0.006
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Overlay" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            // Without this the editor flashes a cyan placeholder the first time it is drawn.
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Radius;
                float _Softness;
            CBUFFER_END

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return float4(positionOS.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
            }

            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 fromCentre = (positionCS.xy - _ScaledScreenParams.xy * 0.5) / _ScaledScreenParams.y;
                half4 color = _Color;
                color.a *= smoothstep(_Radius - _Softness, _Radius, length(fromCentre));
                return color;
            }
            ENDHLSL
        }
    }
}
