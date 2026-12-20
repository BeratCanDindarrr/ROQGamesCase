// Matte toy shading with painted bevels and no view-dependent shine.
Shader "RoqCase/FitTheShape/ToyToon"
{
    Properties
    {
        [MainColor] _BaseColor ("Face Colour", Color) = (1, 1, 1, 1)
        _HighlightColor ("Upper Edge Colour", Color) = (1, 1, 1, 1)
        _ShadowColor ("Lower Edge / Side Colour", Color) = (0.5, 0.5, 0.5, 1)
        [Toggle] _Tile ("Drum Tile (edges from the mesh's own axes)", Float) = 0
        _UpAxisOS ("Tile: local axis toward the upper edge", Vector) = (0, 1, 0, 0)
        _RightAxisOS ("Tile: local axis toward the side edges", Vector) = (1, 0, 0, 0)
        _DrumShade ("Tile: how far the rows turning away darken", Range(0, 1)) = 0.35
        _TileHalfSize ("Tile: half size of the face along the side and upper axes", Vector) = (0.807, 0.4215, 0, 0)
        _CapHighlight ("Piece: light on the far side of the top face", Range(0, 1)) = 0.48
        _CapRadius ("Piece: radius of the top face (mesh units)", Float) = 0.43
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _HighlightColor;
            half4 _ShadowColor;
            half _Tile;
            half4 _UpAxisOS;
            half4 _RightAxisOS;
            half _DrumShade;
            half4 _TileHalfSize;
            half _CapHighlight;
            half _CapRadius;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalWS : TEXCOORD0;
                half3 normalOS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.normalOS = input.normalOS;
                output.positionOS = input.positionOS.xyz;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half3 normalWS = normalize(input.normalWS);
                half3 normalOS = normalize(input.normalOS);
                half3 light = GetMainLight().direction;
                half3 color;

                if (_Tile > 0.5)
                {
                    // The mesh's own axes, so every row of the drum gets the same bevels whichever way it has turned.
                    half up = dot(normalOS, _UpAxisOS.xyz);
                    half side = abs(dot(normalOS, _RightAxisOS.xyz));
                    half upper = smoothstep(0.28, 0.52, up);
                    half lower = 1.0 - smoothstep(-0.52, -0.28, up);
                    half sides = smoothstep(0.35, 0.65, side);
                    color = lerp(_BaseColor.rgb, _ShadowColor.rgb, saturate(lower * 0.95 + sides * 0.35));
                    color = lerp(color, _HighlightColor.rgb, upper * 0.8);
                    // The bevel is only a pixel or two wide, so the face itself carries a plump light lip along its
                    // upper edge and a dark groove along the other three.
                    half face = smoothstep(0.5, 0.8, abs(dot(normalOS, cross(_RightAxisOS.xyz, _UpAxisOS.xyz))));
                    half along = dot(input.positionOS, _UpAxisOS.xyz) / _TileHalfSize.y;
                    half across = abs(dot(input.positionOS, _RightAxisOS.xyz)) / _TileHalfSize.x;
                    half groove = smoothstep(0.86, 1.0, max(across, -along)) * 0.45;
                    half lip = smoothstep(0.74, 0.96, along) * 0.48;
                    color = lerp(color, _ShadowColor.rgb * 0.82, groove * face);
                    half edgeShade = smoothstep(0.55, 1.0, max(across, -along));
                    color = lerp(color, _ShadowColor.rgb, 0.19 * edgeShade * face);
                    color = lerp(color, _HighlightColor.rgb, lip * face);
                    // Rows curving away dim a little instead of dropping into full shadow.
                    half wrap = smoothstep(-0.65, 0.25, dot(normalWS, light));
                    color = lerp(lerp(color, _ShadowColor.rgb, _DrumShade), color, wrap);
                }
                else
                {
                    // Lit from above in the world, not by which face of the mesh it is, and over a wide soft ramp: a
                    // piece tipping over turns from light to dark smoothly instead of flashing a wall or an edge.
                    half topMask = smoothstep(0.15, 0.85, normalWS.y);
                    // The bevel is tiny, so the light edge is faked on the face: the side of it that is further up
                    // the screen brightens, measured from the object's origin.
                    half3 cameraUp = UNITY_MATRIX_V[1].xyz;
                    float3 origin = UNITY_MATRIX_M._m03_m13_m23;
                    float radius = _CapRadius * length(UNITY_MATRIX_M._m00_m10_m20);
                    half3 awayOnGround = normalize(half3(cameraUp.x, 0.0, cameraUp.z));
                    half far = saturate(dot(input.positionWS - origin, awayOnGround) / radius * 0.5 + 0.5);
                    half capLight = topMask * smoothstep(0.56, 1.0, far) * _CapHighlight;
                    half capDark = topMask * (1.0 - smoothstep(0.0, 0.22, far)) * _CapHighlight * 0.375;
                    half sideForm = smoothstep(0.10, 0.60, dot(normalWS, light)) * 0.18;
                    color = lerp(_ShadowColor.rgb, _BaseColor.rgb, saturate(topMask + (1.0 - topMask) * sideForm));
                    color = lerp(color, _ShadowColor.rgb, capDark);
                    color = lerp(color, _HighlightColor.rgb, capLight);
                    // A broad diffuse gradient keeps the top readable as the piece rolls.
                    half sideShade = saturate(0.5 + normalWS.x * 0.5);
                    color *= 1.0 - 0.16 * sideShade * (1.0 - topMask);
                    color = lerp(color, _ShadowColor.rgb, topMask * 0.32 * (1.0 - far));
                    color = lerp(color, _HighlightColor.rgb, topMask * 0.15 * far * far);
                }

                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct DepthAttributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct DepthVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFrag(DepthVaryings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }
    }
}
