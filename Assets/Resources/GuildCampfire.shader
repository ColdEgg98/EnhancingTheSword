Shader "Guild/Campfire"
{
    Properties
    {
        [PerRendererData] _MainTex ("Flame atlas", 2D) = "white" {}
        _NoiseTex ("Seamless noise", 2D) = "gray" {}
        _Region ("Atlas UV", Vector) = (0,0,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex, _NoiseTex;
            float4 _Region, _MainTex_TexelSize;
            struct Varyings { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            Varyings vert(appdata_full v)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=(v.texcoord.xy-_Region.xy)/_Region.zw;
                o.color=v.color;
                return o;
            }
            fixed4 frag(Varyings i):SV_Target
            {
                // Leave room above the source flame for rising tips.
                float2 uv=i.uv*float2(1.25,1.27)-float2(.125,0);
                float t=_Time.y;
                float2 flow=uv*float2(.82,.63)-float2(.07,.83)*t;
                float wide=tex2D(_NoiseTex,flow).r-.5;
                float fine=tex2D(_NoiseTex,uv*float2(1.91,1.17)+float2(.18,-1.53)*t+wide*.19).r-.5;
                float rise=smoothstep(.02,1.1,uv.y);
                float2 q=uv+rise*float2(.34*wide+.19*fine,.29*fine-.46*wide);
                float2 inset=.5*_MainTex_TexelSize.xy/_Region.zw;
                fixed4 fire=tex2D(_MainTex,_Region.xy+clamp(q,inset,1-inset)*_Region.zw);
                fire.a*=step(0,min(q.x,q.y))*step(max(q.x,q.y),1);
                fire.a*=smoothstep(0,.16,1.15-uv.y+fine*.34+wide*.27);
                fire.gb*=1+(.65*wide+.4*fine)*smoothstep(.02,.5,uv.y);
                return fire*i.color;
            }
            ENDCG
        }
    }
}
