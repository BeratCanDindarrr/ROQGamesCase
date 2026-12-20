Shader "RoqCase/FitTheShape/Socket"
{
    Properties
    {
        [MainColor] _BaseColor ("Cavity", Color) = (0.15,0.1,0.24,1)
        _RimColor ("Rim", Color) = (0.6,0.5,1,1)
        _RoundRadius ("Circular rim radius (0 for other shapes)", Range(0, 0.35)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry+10" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor, _RimColor;
                float _RoundRadius;
            CBUFFER_END
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 normalOS : TEXCOORD0;
                float3 local : TEXCOORD1;
            };
            Varyings Vert(float3 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings o;
                // Sink the insert as its tile turns away so it never sticks above the drum silhouette.
                float3 center = TransformObjectToWorld(float3(0, 1.39, 0));
                half facing = dot(TransformObjectToWorldDir(float3(0, 1, 0)), GetWorldSpaceNormalizeViewDir(center));
                float3 p = positionOS;
                p.xz *= 1.035;
                p.y -= 0.7 * (1.0 - smoothstep(0.02, 0.32, facing));
                o.positionCS = TransformObjectToHClip(p);
                o.normalOS = normalOS;
                o.local = positionOS;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                // The four inserts share the same floor and rim heights in mesh space.
                float height = (i.local.y - 1.15) / 0.482;
                // The round mesh has only 18 sides. Measure its edge from the center instead.
                float edge = _RoundRadius > 0 ? _RoundRadius - length(i.local.xz) : 1.0 - height;
                // Feather only the outer lip over the tile, with a width measured in screen pixels.
                float pixel = max(length(float2(ddx(edge), ddy(edge))), 0.0001);
                half coverage = smoothstep(0.0, pixel * 1.65, edge);
                half3 n = normalize(i.normalOS);
                half wall = 1.0 - smoothstep(0.35, 0.95, n.y);
                half light = saturate(0.54 + 0.46 * n.z - 0.15 * n.x);
                half3 floorColor = _BaseColor.rgb * saturate(0.95 - i.local.z * 2.8);
                half3 side = lerp(_BaseColor.rgb * 0.34, _RimColor.rgb, light * (0.18 + 0.66 * height));
                return half4(lerp(floorColor, side, wall), coverage);
            }
            ENDHLSL
        }
    }
}
