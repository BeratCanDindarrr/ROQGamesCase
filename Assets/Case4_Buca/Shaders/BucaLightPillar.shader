// Light standing on the hole: a Unity cylinder, brightest at its foot and fading out towards the top.
Shader "RoqCase/Buca/LightPillar"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.95, 0.7, 1)
        _Falloff ("Falloff towards the top", Range(0.5, 6)) = 1.8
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
                half _Falloff;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float height01 : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.height01 = positionOS.y * 0.5 + 0.5; // the cylinder mesh spans y -1..1
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 color = _Color;
                color.a *= pow(saturate(1.0 - i.height01), _Falloff);
                return color;
            }
            ENDHLSL
        }
    }
}
