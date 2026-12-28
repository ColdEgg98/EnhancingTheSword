using System.Linq;

namespace Expedition
{
    public sealed partial class GuildState
    {
        public int SetRank(int series, int pieces)
        {
            if (series<1 || series>3 || pieces is not (2 or 4)) return 0;
            return Enumerable.Range(0,4).Select(i=>Worn(i)?.Definition)
                .Where(d=>d!=null && (int)d.Series==series && d.Rank>=5)
                .Select(d=>d.Rank).OrderByDescending(rank=>rank).Skip(pieces-1).FirstOrDefault();
        }
    }

    public sealed class HeroSet
    {
        public int two, four, hits, charges;
        public long flashes, greatFlashes, nights, until;
        public double damage;
    }

    public sealed partial class ExpeditionRun
    {
        public HeroSet heroSet = new();
        public long fightingTicks;

        public void EquipSets(GuildState guild)
        {
            EquipSwordsman(guild);
            EquipArtist(guild);
            int two=guild.SetRank(1,2), four=guild.SetRank(1,4);
            if (heroSet==null || heroSet.two!=two || heroSet.four!=four)
                heroSet=new HeroSet { two=two, four=four };
        }

        void TriggerHero(int target)
        {
            var set=heroSet;
            if (set.two==0) return;
            var rules=EquipmentBalance.Current;
            bool night=set.until!=0 && fightingTicks<=set.until;
            bool great=night || (set.four!=0 && ++set.hits>=rules.heroHitCount);
            if (great && !night)
            {
                set.hits=0;
                if (set.four==7 && ++set.charges>=rules.heroChargeCount)
                {
                    set.charges=0;
                    set.nights++;
                    set.until=fightingTicks+rules.heroDuration*Hz;
                }
            }
            set.flashes++;
            set.damage+=Resolve(-1,target,AttackKind.Flash,rules.Damage.flash.ForRank(set.two),CriticalRule.Roll,false).damage;
            if (!great) return;
            set.greatFlashes++;
            set.damage+=Resolve(-1,target,AttackKind.GreatFlash,rules.Damage.greatFlash.ForRank(set.four),CriticalRule.Guaranteed,false).damage;
        }
    }
}
