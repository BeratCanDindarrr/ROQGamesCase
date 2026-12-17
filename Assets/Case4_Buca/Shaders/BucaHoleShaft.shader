// Inside of the hole: a Unity cylinder seen from within, fading from the lip colour into the dark.
Shader "RoqCase/Buca/HoleShaft"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.35, 0.2, 0.6, 1)
        _BottomColor ("Bottom", Color) = (0.03, 0.02, 0.08, 1)
        _Fade ("Depth where it is fully dark (0..1)", Range(0.05, 1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopColor;
                half4 _BottomColor;
                half _Fade;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float depth01 : TEXCOORD0;
            };

            Varyings Vert(float4 positionOS : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(positionOS.xyz);
                o.depth01 = 0.5 - positionOS.y * 0.5; // the cylinder mesh spans y -1..1
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                return lerp(_TopColor, _BottomColor, smoothstep(0.0, _Fade, i.depth01));
            }
            ENDHLSL
        }
    }
}
