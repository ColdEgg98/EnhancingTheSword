Shader "Expedition/Impact"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _Whiteout ("Whiteout", Range(0,1)) = 0
        _Mode ("Mode", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment frag
            #include "UnitySprites.cginc"
            float _Mode, _Whiteout;
            half4 frag(v2f i) : SV_Target
            {
                if (_Mode > 4.5) {
                    half4 body = tex2D(_MainTex,i.texcoord);
                    body.rgb = lerp(body.rgb,1,_Whiteout);
                    return body;
                }
                if (_Mode < 0.5) return half4(1,1,1,tex2D(_MainTex,i.texcoord).a);
                float2 p = abs(i.texcoord * 2 - 1);
                float r = length(p);
                half4 c = i.color;
                if (_Mode < 1.5) {
                    float rim = 1 - smoothstep(0.015,0.065,abs(r-0.92));
                    float halo = smoothstep(0.45,0.9,r)*(1-smoothstep(0.9,1,r));
                    c.rgb = lerp(c.rgb,1.0,rim);
                    c.a *= saturate(rim + 0.42*halo);
                }
                else if (_Mode < 2.5) c.a *= 1-smoothstep(0.35,1,r);
                else if (_Mode > 3.5) c.a *= 1-smoothstep(0.65,0.85,r) + 0.25*(1-smoothstep(0.75,1,r));
                else c.a *= 1-smoothstep(0.8,1,p.x+p.y);
                return c;
            }
            ENDCG
        }
    }
}
