using UnityEngine;

namespace Expedition
{
    public sealed partial class ImpactEffects
    {
        SpriteRenderer[] rays;
        SpriteRenderer aura;
        SpriteRenderer[] halo;
        Vector3 endpoint;
        float remaining;
        bool large;
        static readonly Color Amber = new(1,.58f,.08f,.86f);
        static readonly Color Sun = new(1,.92f,.44f,.94f);

        public void Beam(Vector3 point,bool great)
        {
            if (rays==null)
            {
                rays=new SpriteRenderer[13];
                for(int i=0;i<rays.Length;i++)
                {
                    rays[i]=MakeSprite("Hero light",i==0 || i==5 ? 2 : 3);
                    rays[i].sortingOrder=4;
                }
            }
            if(!great && large && remaining>.26f)return;
            large=great;
            endpoint=point;
            remaining=great?.36f:.22f;
        }

        public void WhiteNight(bool active)
        {
            if(active && !night){wingStart=clock;wingEnd=0;Cue(4);Cue(16);Scatter(captainBody.bounds.center,Sun,38);}
            if(!active && night){wingEnd=clock+.25f;Cue(18);}
            night=active;
            if (!active && !aura) return;
            if (!aura)
            {
                aura=MakeSprite("White night",2);
                aura.sortingOrder=captainBody.sortingOrder-3;
                halo=new SpriteRenderer[12];
                for(int i=0;i<halo.Length;i++)
                {
                    halo[i]=MakeSprite("Corona",3);
                    halo[i].sortingOrder=aura.sortingOrder;
                }
            }
            aura.enabled=active;
            for(int i=0;i<halo.Length;i++)
            {
                var ray=halo[i];
                ray.enabled=active;
                if(!active)continue;
                var angle=Quaternion.Euler(0,0,i*30+clock*28);
                ray.transform.rotation=angle;
                ray.transform.position=captainBody.bounds.center+angle*Vector3.right*(.49f*FxScale);
                ray.transform.localScale=new Vector3(i%2==0?.62f:.38f,.058f,1)*FxScale;
                ray.color=i%2==0?Color.white:Sun;
            }
            if(!active)return;
            aura.transform.position=captainBody.bounds.center;
            aura.transform.localScale=Vector3.one*FxScale*(1.85f+.14f*Mathf.Sin(clock*14));
            aura.color=Sun;
        }

        void RenderBeam()
        {
            if (rays==null || !rays[0].enabled && remaining<=0) return;
            if (remaining<=0) {foreach(var r in rays)r.enabled=false;return;}
            float fade=remaining/(large?.36f:.22f);
            remaining-=this.delta;
            float size=(large?1f:.52f)*(.8f+.1f*(heroTier-5))*Mathf.Sqrt(fade)*FxScale;
            Vector3 origin=captainBody.bounds.center+new Vector3(.08f,.02f);
            Vector3 delta=endpoint-origin;
            float angle=Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg;
            float length=delta.magnitude+(large?.86f:.36f)*FxScale;
            var mid=origin+delta.normalized*(length*.5f);
            void Ray(int i,Vector3 pos,float degrees,float width,float height,Color tint)
            {
                var r=rays[i];
                r.enabled=true;
                r.transform.position=pos;
                r.transform.rotation=Quaternion.Euler(0,0,degrees);
                r.transform.localScale=new Vector3(width,height,1);
                tint.a*=Mathf.Min(1,fade*3);
                r.color=tint;
            }
            var gold=heroTier==7?new Color(.29f,.86f,1):heroTier==6?new Color(1,.36f,.055f):Amber;
            Ray(0,mid,angle,length*1.5f,size*.76f,gold);
            Ray(1,mid,angle,length,size*.17f,gold);
            Ray(2,mid,angle,length*.98f,size*.08f,Color.white);
            Ray(3,mid+Vector3.up*size*.14f,angle,length*.84f,heroTier>=6?size*.024f:0,gold);
            Ray(4,mid-Vector3.up*size*.14f,angle,length*.84f,heroTier>=6?size*.024f:0,gold);
            Ray(5,endpoint,0,size,size,Sun);
            for(int i=0;i<3;i++) Ray(6+i,endpoint,70+i*45,size*(i==0?1.3f:.65f),size*.036f,Color.white);
            for(int i=0;i<4;i++)
            {
                var pos=endpoint+Quaternion.Euler(0,0,45+90*i)*Vector3.right*(.8f*FxScale-size*.42f);
                Ray(9+i,pos,45,size*.084f,size*.084f,Sun);
            }
        }
    }
}
