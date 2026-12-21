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
        [Enum(Plastic,0,Ice,1,Base,2,Hub,3,Bumper,4)] _Finish ("Surface", Float) = 0
        _Rink ("Rink centre XZ, radius, half length", Vector) = (-31.1,-8.2,6,9.05)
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
        float _Finish;
        float4 _Rink;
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

            half3 Ice(half3 color, float2 p)
            {
                // Distance to the curved rail, straight end and centre divider.
                float arc = length(float2(p.x, max(0, p.y - (_Rink.w - _Rink.z))));
                float rail = min(_Rink.z - arc, p.y + _Rink.w);
                float divider = length(float2(p.x, max(0, p.y + 3.55))) - 0.56;
                float edge = min(rail, divider);
                float hub = length(p - float2(0, 3.65));
                half ao = smoothstep(-0.12, 0.94, min(edge, hub - 1.06));
                color *= lerp(half3(0.43,0.62,0.87), 1, ao);
                float grain = dot(p, float2(0.85, -0.53));
                // Broken skylight reflections and a cool strip along the inner rail.
                float ripple = sin(8.5 * grain + p.y) * 0.032 + sin(p.y * 3.7) * 0.04;
                float pane = grain + ripple;
                half light = 1 - smoothstep(0.37, 1.46, abs(pane + 2.7));
                light += 0.64 * (1 - smoothstep(0.08, 0.46, abs(pane + 1.17)));
                light += 0.84 * (1 - smoothstep(0.32, 1.85, abs(pane - 3.15)));
                half railGlow = 1 - smoothstep(0, 0.64, abs(rail - 0.92));
                color = lerp(color * (0.935 + ripple * 0.16), half3(0.78,0.96,1),
                    ao * (light * 0.14 + railGlow * 0.09));
                float stripe = min(abs(hub - 3.95), abs(rail - 0.54));
                stripe = min(stripe, abs(p.y + 1.45));
                float width = max(fwidth(stripe), 0.01);
                half paint = 1 - smoothstep(0.025, 0.025 + width, stripe);
                return lerp(color, half3(0.77,0.96,1), paint * 0.31 * smoothstep(0, 0.4, divider));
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
                float2 p = input.positionWS.xz - _Rink.xy;
                if (_Finish == 1) return half4(Ice(color, p), 1);
                if (_Finish == 2)
                {
                    float2 q = float2(p.x, max(0, p.y - (_Rink.w - _Rink.z)));
                    float2 d = float2(length(q) - _Rink.z, -p.y - _Rink.w) + 0.42;
                    float edge = length(max(d, 0)) + min(max(d.x,d.y),0) - 0.42;
                    color *= lerp(0.46, 1.0, smoothstep(0.15, 1.3, edge));
                    return half4(color, 1);
                }

                // The top cap and the yellow rails share a material.
                if (_Finish == 4 && normalWS.y > 0.9)
                {
                    float2 uv = TransformWorldToObject(input.positionWS).xz;
                    float stripe = abs(abs(uv.x - uv.y * 0.18) - 0.21);
                    color = lerp(color, half3(0.82,1,0.9), 1 - smoothstep(0.045,0.075,stripe));
                }
                if (_Finish == 3 && input.positionWS.y > 3.4)
                {
                    float2 local = TransformWorldToObject(input.positionWS).xz;
                    float radius = length(local);
                    half inset = 1 - smoothstep(0.73, 0.78, radius);
                    color = lerp(color, half3(0.035,0.105,0.28), inset);
                    float hex = max(abs(local.x), dot(abs(local), float2(0.5,0.866)));
                    color = lerp(color, half3(0.82,0.91,1), 1 - smoothstep(0.39,0.43,hex));
                    color *= 0.44 + 0.56 * smoothstep(0.16,0.22,hex);
                }
                half top = smoothstep(0.18,0.96,normalWS.y);
                half edge = saturate(1 - abs(normalWS.y - 0.76) * 4);
                half key = saturate(dot(normalWS, half3(-0.52,0.7,0.48)));
                color *= 0.58 + 0.26 * top + 0.22 * key;
                color = lerp(color, half3(1,0.98,0.92), edge * key * 0.23);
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
