// Punches a hole into the ground: drawn right after the ground and before everything else, it resets the depth inside
// the hole mouth so the shaft and whatever falls into it stay visible below ground level.
// The ground material must use an earlier queue than this (1990).
Shader "RoqCase/Buca/HoleCut"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-5" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZTest Always
            ZWrite On
            ColorMask 0
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            float4 Vert(float4 positionOS : POSITION) : SV_POSITION
            {
                float4 positionCS = TransformObjectToHClip(positionOS.xyz);
                #if UNITY_REVERSED_Z
                positionCS.z = 1e-6 * positionCS.w;
                #else
                positionCS.z = (1.0 - 1e-6) * positionCS.w;
                #endif
                return positionCS;
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
