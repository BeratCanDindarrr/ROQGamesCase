Shader "RoqCase/FitTheShape/Backdrop"
{
    Properties
    {
        _Top ("Top", Color) = (0.25,0.22,0.62,1)
        _Bottom ("Bottom", Color) = (0.29,0.33,0.71,1)
        _Glow ("Center glow", Color) = (0.60,0.62,0.96,1)
        _Pattern ("Dot opacity", Range(0,0.1)) = 0.025
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Top, _Bottom, _Glow;
                half _Pattern;
            CBUFFER_END
            float4 Vert(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            half4 Frag(float4 positionCS : SV_POSITION) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(positionCS);
                float2 p = uv - 0.5;
                half glow = saturate(1.0 - dot(p * float2(1.65, 2.4), p));
                half3 color = lerp(_Top.rgb, _Bottom.rgb, uv.y);
                color = lerp(color, _Glow.rgb, glow * glow * 0.52);
                float2 grid = positionCS.xy * (12.0 / _ScaledScreenParams.x);
                float2 dotUV = frac(float2(grid.x + grid.y, grid.x - grid.y)) - 0.5;
                half dots = 1.0 - smoothstep(0.05, 0.09, length(dotUV));
                return half4(color + dots * _Pattern * (1.0 - glow), 1);
            }
            ENDHLSL
        }
    }
}
