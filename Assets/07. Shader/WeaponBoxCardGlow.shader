Shader "EnhancingTheSword/UI/Weapon Box Card Glow"
{
    Properties
    {
        _NoiseTex ("Cellular noise", 2D) = "gray" {}
        _EffectTime ("Result animation time", Float) = 0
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
            #pragma multi_compile_local _ CARD_GLOW_CHRONICLE CARD_GLOW_MYTH_FLAME CARD_GLOW_MASTER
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
            float _EffectTime;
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
                float outward = d / i.style.z;
                half fade = 1 - smoothstep(0.68, 1.0, outward);
                half rim = 1 - smoothstep(0.25, 1.35, d);
                half glow;
                half highlight;
                half3 glowColor = i.color.rgb;

                #if defined(CARD_GLOW_CHRONICLE)
                    // A drifting field gives the rim broad connected waves without a corner seam.
                    float2 uv = i.shape.xy * 0.018 - _EffectTime * float2(0.10, 0.045);
                    half noise = tex2D(_NoiseTex, uv).r;
                    half flow = pow(saturate(noise * 1.25), 2.6);
                    glow = exp2(-2.2 * outward) * (0.20 + 1.08 * flow);
                    highlight = rim * (0.15 + 0.52 * flow);
                    glowColor *= half3(1.0, 0.79, 0.47);
                #elif defined(CARD_GLOW_MYTH_FLAME)
                    // Shift the vertically stretched noise down so the flame rises on screen.
                    float2 flameUV = i.shape.xy * float2(0.035, 0.016) - float2(0, _EffectTime * 0.22);
                    half flame = tex2D(_NoiseTex, flameUV).r;
                    float2 detailUV = i.shape.xy * 0.042 + _EffectTime * float2(0.15, 0.12);
                    half flicker = tex2D(_NoiseTex, detailUV).r;
                    // Modulate the decay length rather than drawing a narrow displaced filament.
                    half decayLength = 0.14 + 0.68 * flame * flame;
                    glow = exp(-outward / decayLength) * (0.25 + 0.95 * flame) * (0.65 + 0.60 * flicker);
                    highlight = rim * (0.20 + 0.46 * flame);
                    half heat = exp2(-4.2 * outward) * flame;
                    glowColor = lerp(i.color.rgb * half3(1, 0.72, 0.55), half3(1, 0.46, 0.16), heat);
                #elif defined(CARD_GLOW_MASTER)
                    float perimeter = i.style.y;
                    half noise = tex2D(_NoiseTex, float2(perimeter - _EffectTime * 0.11, 0.64)).r;
                    half resonance = 0.82 + 0.18 * sin(_EffectTime * 2.0 + perimeter * 12.56637);
                    half secondRing = 1 - smoothstep(0.035, 0.16, abs(outward - 0.57));
                    float phase = frac(perimeter - _EffectTime * 0.20);
                    half tail = saturate(1 - phase / 0.24);
                    half meteor = 1 - smoothstep(0.007, 0.034, min(phase, 1 - phase));
                    glow = (exp2(-4.4 * outward) * 0.36 + secondRing * 0.51) * resonance;
                    glow += exp2(-3.6 * outward) * (tail * tail * 0.45 + meteor * 0.57) * (0.76 + 0.24 * noise);
                    highlight = rim * (0.23 + meteor * 0.64) + secondRing * 0.10;
                #else
                    half pulse = 0.70 + 0.24 * sin(_EffectTime * 2.4);
                    glow = exp2(-4.4 * outward) * 0.74 * pulse;
                    highlight = rim * 0.22 * pulse;
                #endif

                half strength = glow + highlight;
                half3 tint = lerp(glowColor, 1, 0.42 * highlight / max(strength, 0.001));
                return half4(tint, i.color.a * saturate(strength) * fade);
            }
            ENDCG
        }
    }
}
