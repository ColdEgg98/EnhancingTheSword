using System.Collections.Generic;
using UnityEngine;

namespace Expedition
{
    public sealed partial class ImpactEffects
    {
        public bool sparksOn=true, shaderOn=true, numbers=true, shakeOn=true, soundOn=true;
        public int quality=2, heroTier=5, swordTier=5, artTier=5;
        public float speed=1, stepTime;
        float clock, delta, previewNight, previewStorm, previewMissile;
        bool night, storm;
        readonly Sprite[] art=new Sprite[17];
        readonly List<SpriteRenderer> pool=new();
        int cursor;
        ParticleSystem sparks;
        readonly AudioClip[] cues=new AudioClip[31];
        readonly float[] lastSound=new float[31];
        readonly List<(int tile,Vector3 center,float start,float life,float size,Color color)> clips=new();
        int ActiveArcs(){int count=0;foreach(var a in electricity)if(a.age<a.duration)count++;return count;}
        public int Live => cursor+ActiveArcs();
        readonly List<(TMPro.TextMeshPro text,Vector3 point,float time)> notices=new();
        public void Notice(Vector3 p,double amount,bool dodge)
        {
            if(!numbers)return;
            int i=0;
            while(i<notices.Count && clock-notices[i].time<.55f)i++;
            if(i==notices.Count)
            {
                var label=new GameObject("회복").AddComponent<TMPro.TextMeshPro>();
                label.transform.SetParent(transform,false);
                label.rectTransform.sizeDelta=new Vector2(1.8f,.46f);
                label.alignment=TMPro.TextAlignmentOptions.Center;
                label.sortingOrder=12;label.fontSize=2.4f;label.fontStyle=TMPro.FontStyles.Bold;
                notices.Add((label,p,clock));
            }
            var text=notices[i].text;
            text.text=dodge?"MISS":"+"+amount.ToString("0.##");
            text.color=dodge?Color.white:new Color(.14f,1,.52f);
            notices[i]=(text,p+new Vector3(-.19f,.48f+i%3*.21f),clock);
        }
        public int SparkCount=>sparks?sparks.particleCount:0;

        void PrepareVfx()
        {
            erodeBlock=new MaterialPropertyBlock();
            var atlas=Resources.Load<Texture2D>("Sprite/GuildVfx");
            for(int i=0;i<9;i++)
                art[i]=Sprite.Create(atlas,new Rect(i%3*256,(2-i/3)*256,256,256),Vector2.one*.5f,256,0,SpriteMeshType.FullRect);
            var frames=Resources.Load<Texture2D>("Sprite/GuildFrames");
            for(int i=0;i<8;i++)
                art[9+i]=Sprite.Create(frames,new Rect(i%4*256,(1-i/4)*256,256,256),Vector2.one*.5f,256,0,SpriteMeshType.FullRect);
            for(int i=0;i<cues.Length;i++)cues[i]=Resources.Load<AudioClip>("01. Battle Audio/"+SoundNames[i]);
            var go=new GameObject("전투 입자");
            go.transform.SetParent(transform,false);
            sparks=go.AddComponent<ParticleSystem>();
            sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var m=sparks.main;
            m.playOnAwake=false;m.loop=false;m.maxParticles=300;m.simulationSpace=ParticleSystemSimulationSpace.World;
            var emission=sparks.emission;emission.enabled=false;
            var shape=sparks.shape;shape.enabled=false;
            var size=sparks.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
            var renderer=go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=materials[6];renderer.sortingOrder=8;
            artAudio=gameObject.AddComponent<AudioSource>();artAudio.playOnAwake=false;
        }

        void Scatter(Vector3 p,Color tint,int count)
        {
            if(!sparksOn)return;
            int total=count*(quality+1)/3;
            for(int i=0;i<total;i++)
            {
                var d=Radial(137.5f*i+clock*73);
                sparks.Emit(new ParticleSystem.EmitParams{position=p,velocity=(d*(.9f+i%7*.31f)+Vector3.up*.48f)*FxScale,
                    startColor=i%4==0?Color.white:tint,startSize=(.035f+.015f*(i%4))*FxScale,startLifetime=.21f+i%8*.055f},1);
            }
        }

        void Stamp(int index,Vector3 p,float width,float height,Color color,int order=5,float angle=0)
        {
            if(cursor==pool.Count)pool.Add(MakeSprite("전투 연출",7));
            var s=pool[cursor++];
            s.SetPropertyBlock(null);
            s.sprite=art[index];s.enabled=true;s.sortingOrder=order;s.color=color;
            s.sharedMaterial=materials[shaderOn && quality>0?7:8];
            s.transform.SetPositionAndRotation(p,Quaternion.Euler(0,0,angle));
            s.transform.localScale=new Vector3(width*FxScale,height*FxScale,1);
        }

        public void StrikeFx(AttackKind kind,Vector3 p,bool critical)
        {
            bool blade=kind is AttackKind.Thrust or AttackKind.Storm or AttackKind.Lightning;
            bool light=kind is AttackKind.Flash or AttackKind.GreatFlash;
            var tint=blade?BladeColor:light?Sun:critical?Amber:Color.white;
            if(blade||light||kind is AttackKind.Normal or AttackKind.Additional)
            {
                Scatter(p,tint,blade||light?18:critical?14:6);
                Cue(kind switch{AttackKind.Flash=>2,AttackKind.GreatFlash=>3,AttackKind.Thrust=>6,
                    AttackKind.Additional=>12,AttackKind.Storm=>7,AttackKind.Lightning=>8,_=>critical?1:0});
            }
            if(kind==AttackKind.Storm)Cue(25);
            if(kind==AttackKind.Lightning)Cue(27);
            if(kind==AttackKind.Thrust)Cue(24);
            if(kind==AttackKind.GreatFlash && heroTier>=6)Cue(17);
            if(kind==AttackKind.Normal)
                clips.Add((2,p,clock,.18f,critical?1.1f:.8f,tint));
            if(kind==AttackKind.GreatFlash)
                clips.Add((1,p,clock,.32f,heroTier==7?1.12f:.92f,Color.white));
        }

        Color BladeColor=>swordTier==7?new Color(.69f,.22f,1):swordTier==6?Color.cyan:Electric;
        public void SetStorm(bool value)
        {
            if(value && !storm)Cue(26);
            if(!value && storm)Cue(28);
            storm=value;
        }
        ExpeditionRun artRun;
        internal float FxScale { get; set; } = 1.1f;
        Vector3 targetGround, targetCenter;
        public void TargetFrame(ExpeditionRun run,Vector3 ground,Vector3 target)
        {
            artRun=run;targetGround=ground;targetCenter=target;
        }
        void RenderVfx()
        {
            materials[7].SetFloat("_Phase",clock);
            cursor=0;
            if(artRun!=null)DrawArtist(artRun,targetGround,targetCenter);
            else if(fires.Count>0)DrawFires();
            var p=captainBody.bounds.center;
            ShockFrame();
            if(night||previewNight>clock||wingEnd>clock)
            {
                int frame=(int)((clock-wingStart)*9)%6;
                if(frame>3)frame=6-frame;
                Stamp(9+frame,p+new Vector3(-.07f,.43f-.041f*frame),2.05f,1.75f,Color.white,captainBody.sortingOrder-1,0);
                Erode(Mathf.Max(1-(clock-wingStart)*5,wingEnd>clock?1-(wingEnd-clock)*4:0));
                Stamp(1,p-Vector3.up*.28f,1.48f,.38f,Color.white,3);
                if(delta>0 && (int)(clock*10)!=(int)((clock-delta)*10))Scatter(p,Sun,5);
            }
            if(storm||previewStorm>clock)
            {
                Stamp(7,targetCenter+Vector3.up*(1.48f*FxScale),2.45f,.95f,Color.white,2);
                Stamp(8,p-Vector3.up*.26f,1.54f,.41f,Color.white,3);
                for(int i=0;i<5;i++){
                    var v=Radial(i*72+clock*165);
                    Stamp(8,p+new Vector3(v.x*.57f,v.y*.38f)*FxScale,.15f,.15f,Color.white,6);
                }
            }
            for(int i=clips.Count-1;i>=0;i--){
                var c=clips[i];float t=(clock-c.start)/c.life;
                if(t>=1){clips.RemoveAt(i);continue;}
                var color=c.color;color.a=(1-t*t)*(c.tile==1?.62f:1);
                Stamp(c.tile,c.center,c.size,c.size,color,c.tile==1?-2:5,c.tile==2?45-t*110:t*60);
            }
            for(int i=cursor;i<pool.Count;i++)pool[i].enabled=false;
            foreach(var note in notices){
                float t=clock-note.time;
                note.text.enabled=numbers && t<.55f;
                if(note.text.enabled){
                    note.text.transform.position=note.point+Vector3.up*t;
                    note.text.alpha=Mathf.Clamp01((.55f-t)*6);
                }
            }
            if(!sparksOn)sparks.Clear();
            else if(delta>0)sparks.Simulate(delta,false,false,false);
            clock+=delta;
        }
        public void Preview(int id)
        {
            var p=targetCenter;
            if(id==0){wingStart=clock;previewNight=clock+3;Cue(4);}
            else if(id==1)Fire(p);
            else if(id==2){previewMissile=clock+1;Cue(10);Cue(22);}
            else if(id==3){previewStorm=clock+2;Thunder(AttackKind.Storm,p,0,true);Cue(7);}
            else if(id==4){Beam(p,true);StrikeFx(AttackKind.GreatFlash,p,true);}
            else if(id==5)StrikeFx(AttackKind.Normal,p,true);
            else if(id==6)Fire(p,true);
            else if(id==7){Beam(p,false);StrikeFx(AttackKind.Flash,p,false);}
            else {var k=id==8?AttackKind.Thrust:AttackKind.Lightning;Thunder(k,p,0,true);StrikeFx(k,p,false);}
        }
    }
}
