Shader "EnhancingTheSword/UI/Weapon Summon Beam"
{
    Properties
    {
        [PerRendererData] _MainTex ("Outer alpha", 2D) = "white" {}
        _CoreTex ("Core alpha", 2D) = "white" {}
        _BeamTint ("Beam color", Color) = (1,1,1,1)
        _BeamPower ("Intensity", Range(0,3)) = 1
        _BeamWidth ("Width", Range(0.3,1.2)) = 1
        _Reveal ("Reveal", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One One, Zero One

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Attributes { float4 position : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            sampler2D _MainTex, _CoreTex;
            half4 _BeamTint;
            half _BeamPower, _BeamWidth, _Reveal;

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.position);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                const float ground = 0.125;
                float2 uv = float2((i.uv.x - 0.5) / max(_BeamWidth, 0.05) + 0.5, i.uv.y);
                half edge = 1 - smoothstep(0.43, 0.5, abs(i.uv.x - 0.5));
                half visible = 1 - smoothstep(0, 0.10, i.uv.y - lerp(ground - 0.08, 1, _Reveal));
                half outer = tex2D(_MainTex, uv).a;
                half core = tex2D(_CoreTex, uv).a;
                half outerLight = outer * 0.67;
                half coreLight = core * 0.76;
                half intensity = _BeamPower * edge * visible * i.color.a;
                half3 color = outerLight * _BeamTint.rgb + coreLight * lerp(_BeamTint.rgb, 1, 0.20);
                // Scale brightness before any individual channel reaches the display limit.
                return half4(color * intensity / max(1.0, (outerLight + coreLight) * intensity), 0);
            }
            ENDCG
        }
    }
}
