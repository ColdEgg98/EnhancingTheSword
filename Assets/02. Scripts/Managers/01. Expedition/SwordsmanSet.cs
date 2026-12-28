using System;
using static Expedition.EquipmentEffect;

namespace Expedition
{
    public sealed class SwordsmanSet
    {
        public int two, four, rotation, remaining, boltsLeft, boltTimer;
        public long thrusts, storms, bolts;
        public double damage;

        public int Interval() => ExpeditionRun.Hz * (four==0 ? 2 : 1);

        public double Coefficient(bool storm)
        {
            var rules=EquipmentBalance.Current;
            var damage=rules.Damage;
            var table=storm ? damage.storm : damage.thrust;
            return table.ForRank(two) / (1+damage.mastery.ForRank(two)) * (four==0 ? 1 : 1+damage.mastery.ForRank(four));
        }

        internal int Next => boltsLeft>0 ? Math.Min(remaining,boltTimer) : remaining;
    }

    public sealed partial class ExpeditionRun
    {
        public SwordsmanSet swordsman = new();

        void EquipSwordsman(GuildState guild)
        {
            int two=guild.SetRank(3,2), four=guild.SetRank(3,4);
            if (swordsman!=null && swordsman.two==two && swordsman.four==four) return;
            swordsman=new SwordsmanSet {two=two,four=four};
            swordsman.remaining=swordsman.Interval();
        }

        int LivingTarget(bool random)
        {
            int count=0;
            for(int i=front;i<Members.Length;i++)
                if(Members[i].stats.CurrentHP>0)
                {
                    if(!random)return i;
                    count++;
                }
            if(count==0)return -1;
            int choice=(int)(NextRoll()*count);
            for(int i=front;i<Members.Length;i++)
                if(Members[i].stats.CurrentHP>0 && choice--==0)return i;
            return -1;
        }

        void TickSwordsman(int step)
        {
            var s=swordsman;
            if(s.two==0)return;
            var rules=EquipmentBalance.Current;
            // Resolve a previously scheduled bolt before a coincident new move.
            if(s.boltsLeft>0 && (s.boltTimer-=step)==0)
            {
                int victim=LivingTarget(true);
                s.boltTimer=rules.boltTicks;
                if(victim>=0)
                {
                    s.boltsLeft--;
                    s.bolts++;
                    s.damage+=Resolve(-1,victim,AttackKind.Lightning,rules.Damage.BoltPower,CriticalRule.Never,false).damage;
                }
            }
            if((s.remaining-=step)>0)return;
            int target=LivingTarget(false);
            if(target<0){s.remaining=1;return;}
            s.remaining=s.Interval();
            if(++s.rotation<3)
            {
                s.thrusts++;
                s.damage+=Resolve(-1,target,AttackKind.Thrust,s.Coefficient(false),CriticalRule.Never,false).damage;
                return;
            }
            s.rotation=0;
            s.storms++;
            double power=s.Coefficient(true)*(1+2*hero.stats.bonuses.Get(Penetration)/100);
            for(int i=target;i<Members.Length;i++)
                if(Members[i].stats.CurrentHP>0)
                    s.damage+=Resolve(-1,i,AttackKind.Storm,power,CriticalRule.Never,true).damage;
            if(s.four==7)
            {
                s.boltsLeft=rules.boltCount;
                s.boltTimer=rules.boltTicks;
            }
        }
    }
}
