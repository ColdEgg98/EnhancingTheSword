using System.Collections.Generic;
using UnityEngine;

namespace Expedition
{
    public sealed partial class ImpactEffects
    {
        sealed class Arc
        {
            public LineRenderer glow, core;
            public float age, duration;
        }
        readonly List<Arc> electricity = new();
        static readonly Color Electric = new(.06f,.38f,1f);
        static readonly Color Ice = new(.48f,1,1);

        LineRenderer NewLine(int order)
        {
            var line=new GameObject("뇌천").AddComponent<LineRenderer>();
            line.transform.SetParent(transform,false);
            line.sharedMaterial=materials[6];
            line.sortingOrder=order;
            line.numCornerVertices=2;
            line.useWorldSpace=true;
            return line;
        }

        void DrawArc(Vector3 a,Vector3 b,float width,float duration,float jitter,int seed)
        {
            width*=FxScale;
            var arc=electricity.Find(x=>x.age>=x.duration);
            if(arc==null)
            {
                arc=new Arc { glow=NewLine(4),core=NewLine(5) };
                electricity.Add(arc);
            }
            arc.age=0;
            arc.duration=duration;
            var side=Vector3.Cross((b-a).normalized,Vector3.forward);
            int segments=jitter==0?1:10;
            arc.glow.enabled=arc.core.enabled=true;
            arc.glow.positionCount=arc.core.positionCount=segments+1;
            for(int i=0;i<=segments;i++)
            {
                var p=Vector3.Lerp(a,b,(float)i/segments);
                if(i>0 && i<segments) p+=side*jitter*Mathf.Sin(i*4.1f+seed);
                arc.glow.SetPosition(i,p);
                arc.core.SetPosition(i,p);
            }
            arc.glow.startWidth=width*3;
            arc.glow.endWidth=width*1.7f;
            arc.core.startWidth=width;
            arc.core.endWidth=width*.6f;
        }

        public void Thunder(AttackKind kind,Vector3 target,int index,bool enhanced)
        {
            bool thrust=kind==AttackKind.Thrust;
            bool storm=kind==AttackKind.Storm;
            Vector3 start=thrust ? captainBody.bounds.center :
                target+new Vector3((index%2==0?-.48f:.48f),storm?1.48f:2.55f)*FxScale;
            float width=enhanced?.046f:.03f;
            float life=storm?.39f:.29f;
            var dir=(target-start).normalized;
            DrawArc(start,target,width,life,thrust?.075f:.145f,index+2);
            if(thrust) DrawArc(start,target+dir*.43f,width*.65f,life,0,0);
            else DrawArc(start+Vector3.up*.16f,target,width*.46f,life,.25f,index+7);
            for(int i=0;i<5;i++)
            {
                var end=target+Quaternion.Euler(0,0,i*72+17)*Vector3.right*(.34f*FxScale);
                DrawArc(target,end,.018f,life*.7f,0,0);
            }
            if(storm)
            {
                var ground=target-Vector3.up*.23f;
                DrawArc(ground-Vector3.right*(.38f*FxScale),ground+Vector3.right*(.38f*FxScale),.02f,life,.06f,index);
            }
        }

        void AnimateArcs(bool clear=false)
        {
            foreach(var arc in electricity)
            {
                if(arc.age>=arc.duration)continue;
                arc.age+=clear?arc.duration:delta;
                float fade=Mathf.Clamp01((1-arc.age/arc.duration)*1.7f);
                arc.glow.enabled=arc.core.enabled=fade>0;
                arc.glow.startColor=BladeColor*(.7f*fade);
                arc.glow.endColor=(swordTier==7?BladeColor:Ice)*(.85f*fade);
                arc.core.startColor=swordTier==7?new Color(.93f,.74f,1,fade):new Color(.6f,.95f,1,fade);
                arc.core.endColor=new Color(1,1,1,fade);
            }
        }
    }
}
