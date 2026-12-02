Shader "EnhancingTheSword/UI/Weapon Box Card Glow"
{
    Properties
    {
        _NoiseTex ("Cellular noise", 2D) = "gray" {}
        _NoiseStrength ("Noise strength", Range(0,1)) = 0
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha One, Zero One
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ CARD_GLOW_NOISE
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Attributes
            {
                float4 position : POSITION;
                half4 color : COLOR;
                float4 shape : TEXCOORD0;
                float4 style : TEXCOORD1;
            };
            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float4 shape : TEXCOORD0;
                float4 style : TEXCOORD1;
                float2 local : TEXCOORD2;
            };
            sampler2D _NoiseTex;
            half _NoiseStrength;
            float4 _ClipRect;

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.position);
                o.color = v.color;
                o.shape = v.shape;
                o.style = v.style;
                o.local = v.position.xy;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                #ifdef UNITY_UI_CLIP_RECT
                    clip(UnityGet2DClipping(i.local, _ClipRect) - 0.5);
                #endif
                float2 q = abs(i.shape.xy) - i.shape.zw + i.style.x;
                float d = length(max(q, 0)) + min(max(q.x, q.y), 0) - i.style.x;
                clip(d);
                half edge = 1 - smoothstep(i.style.y, i.style.z, d);
                half strength = edge * edge;
                #ifdef CARD_GLOW_NOISE
                    half noise = tex2D(_NoiseTex, i.shape.xy * 0.026 + _Time.y * float2(0.12, -0.07)).r;
                    strength *= lerp(1, 0.32 + 0.93 * noise, _NoiseStrength);
                #endif
                return half4(i.color.rgb, i.color.a * strength * i.style.w);
            }
            ENDCG
        }
    }
}
