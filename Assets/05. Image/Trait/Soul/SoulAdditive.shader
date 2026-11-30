Shader "EnhancingTheSword/UI/Soul Additive"
{
    Properties
    {
        [PerRendererData] _MainTex ("Particle Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (0.722, 0.510, 0.937, 1)
        [HDR] _CoreColor ("Bright Core", Color) = (1, 0.96, 1, 1)
        _WhiteCore ("Bright Core Strength", Range(0, 1)) = 0.85
        _Brightness ("Brightness", Range(0, 3)) = 1
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha Clip", Float) = 0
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
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct Attributes
            {
                float4 position : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                half4 mask : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            float4 _MainTex_ST, _ClipRect;
            half4 _Color, _CoreColor;
            half _WhiteCore, _Brightness, _UIMaskSoftnessX, _UIMaskSoftnessY;

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.position);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                float4 rect = clamp(_ClipRect, -2e10, 2e10);
                float2 pixelSize = o.position.w / abs(mul((float2x2)UNITY_MATRIX_P, _ScreenParams.xy));
                half2 softness = half2(_UIMaskSoftnessX, _UIMaskSoftnessY);
                o.mask = half4(v.position.xy * 2 - rect.xy - rect.zw,
                    0.25 / (0.25 * softness + abs(pixelSize)));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 sample = tex2D(_MainTex, i.uv);
                half alpha = sample.a * i.color.a * _Color.a;
                #ifdef UNITY_UI_CLIP_RECT
                    half2 mask = saturate((_ClipRect.zw - _ClipRect.xy - abs(i.mask.xy)) * i.mask.zw);
                    alpha *= mask.x * mask.y;
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(alpha - 0.001);
                #endif
                half core = smoothstep(0.55, 1.0, sample.a) * _WhiteCore;
                half3 tint = lerp(_Color.rgb, _CoreColor.rgb, core);
                return half4(sample.rgb * i.color.rgb * tint * _Brightness, alpha);
            }
            ENDCG
        }
    }
}
