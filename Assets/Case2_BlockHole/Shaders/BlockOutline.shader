// Border around a held block: the mesh drawn again, pushed out along its normals. It draws over whatever is
// near the block (a neighbour's top would otherwise hide it), so a first pass marks the block's own pixels in the
// stencil and the border skips them. Add it as an extra material on the block's renderer.
Shader "RoqCase/BlockHole/Outline"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _Width ("Width, in object units", Float) = 0
    }
    SubShader
    {
        // After the opaque blocks, so the border lands on top of them.
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" "RenderType"="Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _Width;
        CBUFFER_END

        // Closed (width 0) the block draws nothing here, so a resting block never masks a held one's border.
        float4 Extruded(float4 positionOS, float3 normalOS, float width)
        {
            return TransformObjectToHClip(positionOS.xyz + normalOS * width) * step(1e-5, _Width);
        }
        ENDHLSL

        // URP draws SRPDefaultUnlit before UniversalForward, which puts the mask ahead of the border.
        Pass
        {
            Name "Mask"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ColorMask 0
            ZTest Always
            ZWrite Off
            Stencil { Ref 64 ReadMask 64 WriteMask 64 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma editor_sync_compilation

            float4 Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                return Extruded(positionOS, normalOS, 0);
            }

            half4 Frag() : SV_Target
            {
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Border"
            Tags { "LightMode"="UniversalForward" }
            Cull Front
            ZTest Always
            ZWrite Off
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            // Without this the editor flashes a cyan placeholder the first time it is drawn.
            #pragma editor_sync_compilation

            float4 Vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                return Extruded(positionOS, normalOS, _Width);
            }

            half4 Frag() : SV_Target
            {
                return _Color;
            }
            ENDHLSL
        }
    }
}
