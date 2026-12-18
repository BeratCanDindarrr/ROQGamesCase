// A soft rounded-square ring of light for one grid cell, drawn on a flat quad lying on the floor.
// The colour's alpha is the overall brightness, so fading it fades the whole cell.
Shader "RoqCase/BlockHole/CellGlow"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.95, 0.85, 0.5)
        _Size ("Half size of the ring (1 = the quad's edge)", Range(0, 1)) = 0.84
        _Corner ("Corner radius", Range(0, 1)) = 0.3
        _Thickness ("Ring half thickness", Range(0, 0.3)) = 0.035
        _Softness ("Edge softness", Range(0.001, 0.3)) = 0.06
        _Fill ("Brightness inside the ring", Range(0, 1)) = 0.15
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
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
                float _Size;
                float _Corner;
                float _Thickness;
                float _Softness;
                float _Fill;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.uv = uv;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Signed distance to a rounded box centred on the quad: negative inside.
                float2 p = abs(i.uv - 0.5) * 2.0;
                float2 q = p - (_Size - _Corner);
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _Corner;

                float ring = 1.0 - smoothstep(_Thickness, _Thickness + _Softness, abs(d));
                float fill = (1.0 - smoothstep(-_Softness, 0.0, d)) * _Fill;
                half4 color = _Color;
                color.a *= max(ring, fill);
                return color;
            }
            ENDHLSL
        }
    }
}
