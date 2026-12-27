Shader "Expedition/Impact"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _Whiteout ("Whiteout", Range(0,1)) = 0
        _Erode ("Erosion",Float)=0
        _Wave ("Wave",Vector)=(0,0,0,0)
        _Mode ("Mode", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vertex
            #pragma fragment frag
            #include "UnitySprites.cginc"
            float _Mode, _Whiteout, _Phase, _Erode;
            float4 _Wave;
            struct FxVertex {float4 vertex:SV_POSITION; half4 color:COLOR; float2 texcoord:TEXCOORD0;float2 world:TEXCOORD1;};
            FxVertex Vertex(appdata_t v){
                v2f baseVertex=SpriteVert(v);
                FxVertex o;
                o.vertex=baseVertex.vertex;o.color=baseVertex.color;o.texcoord=baseVertex.texcoord;
                o.world=mul(unity_ObjectToWorld,v.vertex).xy;
                return o;
            }
            half4 frag(FxVertex i) : SV_Target
            {
                if (_Mode > 8.5) {
                    float2 d=i.world-_Wave.xy;
                    float r=length(d);
                    float band=1-smoothstep(0,.24,abs(r-_Wave.z));
                    float2 uv=i.texcoord-d/max(.01,r)*band*_Wave.w*.018;
                    return tex2D(_MainTex,uv)*i.color;
                }
                if (_Mode > 6.5) {
                    half4 tex = tex2D(_MainTex,i.texcoord)*i.color;
                    if (_Mode < 7.5) {
                        if(_Erode>0) {
                            float2 cell=floor(i.texcoord*128);
                            float n=frac(52.982*frac(dot(cell,float2(.06711,.00583))));
                            clip(n-_Erode);
                            tex.rgb+=half3(.7,.4,.05)*(1-smoothstep(0,.12,n-_Erode));
                        }
                        float pulse = saturate((max(tex.r,tex.b)-.6)*2.5);
                        tex.rgb += pulse * tex.rgb * (.15+.14*sin(110*i.texcoord.y+_Phase*13));
                    }
                    return tex;
                }
                if (_Mode > 5.5) return i.color;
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
