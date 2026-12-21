Shader "RoqCase/BlockHole/MattePlastic"
{
    Properties
    {
        [MainColor] _BaseColor ("Body", Color) = (1,1,1,1)
        _Trim ("Lower trim", Color) = (0.51,0.54,0.82,0)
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
                half4 _BaseColor;
                half4 _Trim;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
            };

            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half top = smoothstep(0.35, 0.95, n.y);
                half bevel = saturate(1.0 - abs(n.y - 0.78) * 4.5);
                half key = saturate(dot(n, half3(-0.52, 0.65, 0.55)));
                half height = saturate(i.positionWS.y);
                half3 base = lerp(_BaseColor.rgb, _Trim.rgb, _Trim.a * (1.0 - smoothstep(0.46, 0.54, height)));
                half3 color = base * (0.36 + 0.19 * height + 0.32 * top + 0.21 * key);
                color *= lerp(0.89, 1.05, saturate(i.positionWS.z * 0.12));
                color = lerp(color, half3(1, 0.96, 1), bevel * key * 0.24 + top * key * 0.04);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
