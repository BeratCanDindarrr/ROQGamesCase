Shader "RoqCase/StickerPeel"
{
    // Double-sided sticker: front shows the sprite, back shows paper colour through the sprite's alpha.
    // Vertex colour carries the curl shading computed by StickerPeel.cs.
    // _Fill = 1 turns the whole mesh into a flat _Tint silhouette (used for the drop shadow).
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Tint ("Tint", Color) = (1,1,1,1)
        _BackColor ("Back (paper) Colour", Color) = (0.9,0.88,0.81,1)
        _Fill ("Fill With Tint", Range(0,1)) = 0
        [Enum(Off,0,On,1)] _ZWrite ("ZWrite", Float) = 1
        // The shadow sets these so a fold lying over the flat part shades each pixel once, not twice as dark.
        [IntRange] _StencilRef ("Stencil Ref", Range(0,255)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Stencil Comp", Float) = 8
        [Enum(UnityEngine.Rendering.StencilOp)] _StencilOp ("Stencil Op", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Cull Off
        Lighting Off
        ZWrite [_ZWrite]
        Blend SrcAlpha OneMinusSrcAlpha
        Stencil { Ref [_StencilRef] Comp [_StencilComp] Pass [_StencilOp] }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                fixed4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Tint;
            fixed4 _BackColor;
            float _Fill;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color;
                return OUT;
            }

            fixed4 frag(v2f IN, fixed facing : VFACE) : SV_Target
            {
                fixed4 tex = tex2D(_MainTex, IN.texcoord);
                clip(tex.a - 0.02); // keeps transparent margins out of the depth buffer
                fixed3 rgb = facing > 0 ? tex.rgb : _BackColor.rgb;
                rgb *= IN.color.rgb;
                rgb = lerp(rgb * _Tint.rgb, _Tint.rgb, _Fill);
                return fixed4(rgb, tex.a * _Tint.a);
            }
            ENDCG
        }
    }
}
