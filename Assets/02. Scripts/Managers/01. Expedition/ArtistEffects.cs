using System.Collections.Generic;
using UnityEngine;

namespace Expedition
{
    public sealed partial class ImpactEffects
    {
        readonly List<SpriteRenderer> artParts=new();
        readonly List<(Vector3 point,float start,bool corpse,bool cloud)> fires=new();
        readonly HashSet<long> warnings=new();
        int used;
        public bool ArtActive => fires.Count>0 || artParts.Count>0 && artParts[0].enabled;
        float nextCorpse;
        AudioSource artAudio;

        static readonly Color Coal=new(.16f,.085f,.16f), Ember=new(1,.22f,.035f), FlameGold=new(1,.83f,.19f);

        public void Fuse(){Cue(19);Cue(9);}

        public void Fire(Vector3 p,bool corpse=false,bool cloud=false)
        {
            float start=clock;
            if(corpse)
            {
                start=Mathf.Max(start,nextCorpse);
                nextCorpse=start+.15f;
            }
            fires.Add((p,start,corpse,cloud));
            Scatter(p,Ember,cloud?85:22);
            if(cloud){Cue(11);Cue(23);waveCenter=p;waveEnd=clock+.54f;}
            else if(!corpse)Cue(5);
        }

        void Part(Vector3 p,float w,float h,Color color,int mode=4,float angle=0,int order=6)
        {
            if(used==artParts.Count) artParts.Add(MakeSprite("예술가",mode));
            var s=artParts[used++];
            s.enabled=true;
            s.sharedMaterial=materials[mode];
            s.sortingOrder=order;
            s.color=color;
            s.transform.position=p;
            s.transform.localScale=new Vector3(w*FxScale,h*FxScale,1);
            s.transform.rotation=Quaternion.Euler(0,0,angle);
        }

        void EndArt()
        {
            for(int i=used;i<artParts.Count;i++)artParts[i].enabled=false;
            used=0;
        }

        void ClearArt()
        {
            artRun=null;fires.Clear();
            warnings.Clear();
            nextCorpse=0;
            EndArt();
            if(artAudio)artAudio.Stop();
        }

        static Vector3 Radial(float angle)=>Quaternion.Euler(0,0,angle)*Vector3.right;

        void DrawArtist(ExpeditionRun run,Vector3 center,Vector3 target)
        {
            var art=run.artist;
            int n=0;
            foreach(var b in art.bombs)
            {
                float left=(b.due-run.fightingTicks)/(float)ExpeditionRun.Hz;
                var p=target+new Vector3((n-(art.bombs.Count-1)*.5f)*.18f*FxScale,.41f*FxScale);
                n++;
                float size=artTier==7?.32f:.27f;
                Stamp(3,p,size,size,left<.25f?new Color(1,.35f,.25f):artTier==6?new Color(1,.7f,.5f):Color.white,7);
            }
            if(art.missiles.Count==0)warnings.Clear();
            foreach(long due in art.missiles)
            {
                float t=1-(due-run.fightingTicks)/60f;
                if(t<.2f){if(warnings.Add(-due))Cue(21);}
                else if(warnings.Add(due)){Cue(10);Cue(22);}
                DrawMissile(center,t);
            }
            if(previewMissile>0)
            {
                float left=previewMissile-clock;
                if(left<=0){Fire(center,cloud:true);previewMissile=0;}
                else DrawMissile(center,1-left);
            }
            DrawFires();
        }

        void DrawMissile(Vector3 center,float t)
        {
            Part(center,2.4f,.57f,Ember,1);
            Part(center,1.8f,.43f,FlameGold,1);
            for(int i=0;i<12;i++)
            {
                Vector3 r=Radial(i*30+t*100);
                Part(center+new Vector3(r.x,r.y*.24f)*FxScale,.13f,.08f,FlameGold,3,45);
            }
            if(t<.2f)return;
            float h=(1-t)/.8f;
            Vector3 p=center+Vector3.up*((.33f+2.5f*h*(2-h))*FxScale);
            Stamp(4,p,1.12f,1.12f,Color.white,8);
            if(delta>0)Scatter(p+Vector3.up*(.35f*FxScale),Color.cyan,4);
            if(t>=.8f)Part(center,12,10,new Color(1,1,.8f,(t-.8f)*1.6f),6);
        }

        void DrawFires()
        {
            for(int i=fires.Count-1;i>=0;i--)
            {
                var f=fires[i];
                float age=clock-f.start;
                if(age<0)continue;
                if(f.corpse && age<=delta)Cue(20);
                if(age>=(f.cloud?1.5f:.42f)){fires.RemoveAt(i);continue;}
                if(f.cloud) Cloud(f.point,age);
                else BurstFire(f.point,age/.42f,f.corpse);
            }
            EndArt();
        }

        void BurstFire(Vector3 p,float t,bool corpse)
        {
            float r=.22f+Mathf.Sqrt(t)*(corpse?1.1f:.82f);
            Color red=corpse?new Color(.97f,.05f,.26f):Ember;
            red.a=1-t;
            Part(p,r*2,r*2,red,1);
            float size=(corpse?1.55f:1.25f)*(.65f+Mathf.Sqrt(t)*.65f);
            int frame=t<.10f?0:t<.32f?1:t<.69f?2:3;
            size*=artTier==7?1.18f:artTier==6?1.05f:.92f;
            Stamp(13+frame,p,size,size,new Color(1,corpse?.48f:1,corpse?.65f:1,1-t*t),7,t*20);
            if(artTier>=6)Part(p,r*2.5f,r*1.25f,new Color(1,.76f,.3f,(1-t)*.8f),1);
        }

        void Cloud(Vector3 p,float t)
        {
            if(t<.2f)BurstFire(p,t*2,false);
            if(t>=.1f && t<.55f)
            {
                float r=(t-.1f)*14;
                Part(p,r,r*.29f,new Color(1,.78f,.32f,1-r/7),1);
                Part(p,12,10,new Color(1,.97f,.8f,Mathf.Max(0,.7f-r)),6);
            }
            if(t<.2f)return;
            float u=(t-.2f)/1.3f, h=.35f+1.31f*Mathf.Sqrt(u), fade=Mathf.Clamp01((1-u)*3);
            float size=1.15f+h;
            Stamp(6,p+Vector3.up*(size*.46f*FxScale),size,size,new Color(1,1,1,fade),-3);
            Erode(1-fade);
        }
    }
}
