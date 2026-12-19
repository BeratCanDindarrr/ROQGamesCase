// Two-tone toon surface for the Buca scene: the base colour is shown as-is in light, tinted by _ShadeColor in shade,
// with a soft band edge instead of PBR falloff. Cast shadows are blurred here (the shared URP asset has soft shadows
// off, and it is not this case's to change).
Shader "RoqCase/Buca/Toon"
{
    Properties
    {
        _BaseMap ("Base Map", 2D) = "white" {}
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Tint", Color) = (0.7, 0.68, 0.86, 1)
        // Below zero on purpose: the level meshes have smoothed normals, a zero threshold shades their flat tops.
        _RampThreshold ("Ramp Threshold", Range(-1, 1)) = -0.2
        _RampSmooth ("Ramp Softness", Range(0.001, 1)) = 0.2
        [HDR] _RimColor ("Rim Color (A = strength)", Color) = (1, 1, 1, 0.1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 5
        _ShadowSoftness ("Cast Shadow Blur (world units)", Range(0, 1)) = 0.22
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor;
        half4 _ShadeColor;
        half _RampThreshold;
        half _RampSmooth;
        half4 _RimColor;
        half _RimPower;
        half _ShadowSoftness;
        half4 _EmissionColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_instancing

            #define SHADOW_TAPS 6

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return output;
            }

            // Vogel-disc blur in the surface's tangent plane: taps anywhere else dip under a flat receiver and shadow it.
            half SoftShadow(float3 positionWS, half3 normalWS)
            {
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                float3 right = normalize(cross(normalWS, float3(0.0, 0.001, 1.0)));
                float3 up = cross(right, normalWS);
                half sum = 0;
                for (int i = 0; i < SHADOW_TAPS; i++)
                {
                    float radius = sqrt((i + 0.5) / SHADOW_TAPS) * _ShadowSoftness;
                    float angle = i * 2.39996;
                    float3 tap = positionWS + (right * cos(angle) + up * sin(angle)) * radius;
                    sum += MainLightRealtimeShadow(TransformWorldToShadowCoord(tap));
                }
                return sum / SHADOW_TAPS;
                #else
                return 1;
                #endif
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normalWS = normalize(input.normalWS);
                Light light = GetMainLight();
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb;

                half ramp = smoothstep(_RampThreshold - _RampSmooth, _RampThreshold + _RampSmooth, dot(normalWS, light.direction));
                half lit = ramp * SoftShadow(input.positionWS, normalWS);
                half3 color = base * lerp(_ShadeColor.rgb, light.color, lit);

                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half rim = pow(1.0 - saturate(dot(normalWS, viewDirWS)), _RimPower) * _RimColor.a;
                color += _RimColor.rgb * rim * lit + _EmissionColor.rgb;
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return positionCS;
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 Vert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half4 Frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
