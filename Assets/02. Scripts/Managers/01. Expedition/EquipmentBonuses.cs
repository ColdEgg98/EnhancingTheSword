using System;
using System.Collections.Generic;
using static Expedition.EquipmentEffect;

namespace Expedition
{
    // Applied values are rounded per line before sharing. Rates here are percentage points.
    public sealed class EquipmentBonuses
    {
        public sealed class Buff
        {
            public EquipmentEffect effect;
            public double value, seconds;
        }

        public Dictionary<EquipmentEffect,double> totals = new();
        public List<Buff> buffs = new();
        public double attackBase, defenseBase;
        readonly double share;

        public EquipmentBonuses() : this(false) { }
        public EquipmentBonuses(bool member) => share = member ? EquipmentBalance.Current.share : 1;

        public double Get(EquipmentEffect effect) => totals.TryGetValue(effect,out var value) ? value : 0;

        void Sum(EquipmentEffect effect, double amount)
        {
            double previous = Get(effect);
            totals[effect] = effect is Reduction or DotReduction or CritReduction
                ? 100 - (100 - previous) * (1 - amount / 100)
                : previous + amount;
        }

        public void Add(EquipmentItem item)
        {
            var b = EquipmentBalance.Current;
            switch (item.Definition.Slot)
            {
                case EquipmentSlot.Hat: toughnessMain += item.Primary(b.provisionalToughness) * share; break;
                case EquipmentSlot.Gloves:
                    Sum(CritChance,item.Primary(b.critChance)*share);
                    Sum(CritDamage,item.Primary(b.critDamage)*share);
                    break;
                case EquipmentSlot.Armor: defenseMain += item.Primary(b.provisionalDefense) * share; break;
                case EquipmentSlot.Shoes: Sum(Speed,item.Primary(b.speed)*share); break;
            }
            int rank = item.Definition.Rank;
            foreach (int packed in item.options)
            {
                var option = b.Decode(packed);
                int q = EquipmentBalance.Quality(packed);
                double value = (double)option.Value(rank,q) * share;
                if (option.effect is StartAttack or StartDefense)
                    buffs.Add(new Buff { effect = option.effect, value = value, seconds = b.Duration(rank,q) });
                else Sum(option.effect,value);
            }
        }

        double toughnessMain, defenseMain;
        double Stat(double basis, EquipmentEffect pct, EquipmentEffect flat) =>
            basis * (1 + (Get(pct) + Get(AllStatsPct)) / 100) + Get(flat) + Get(AllStats);

        public CharacterStatus Apply(CharacterStatus original, int weapon, int level)
        {
            var b = EquipmentBalance.Current.captain;
            var s = original.Copy();
            attackBase = (level > 0 ? 3 + level * 2 : b.attack) + weapon * share;
            defenseBase = original.defense + defenseMain;
            s.maxHP = Stat(level > 0 ? 35 + level * 5 : b.hp,HealthPct,Health);
            s.attackPower = Stat(attackBase,AttackPct,Attack);
            s.defense = Stat(defenseBase,DefensePct,Defense);
            s.toughness = Stat(original.toughness + toughnessMain,ToughnessPct,Toughness);
            s.criticalChance = (float)Math.Min(1,(b.critChance + Get(CritChance))/100);
            s.criticalDamage = (b.critDamage + Get(CritDamage))/100;
            s.attackSpeed = b.speed * (1 + Get(Speed)/100);
            s.bonuses = this;
            s.Restore();
            return s;
        }

        public double Conditional(bool attack, double healthRatio, double seconds)
        {
            double pct = healthRatio <= .3 ? Get(attack ? LowAttack : LowDefense)
                : attack && healthRatio >= .9 ? Get(HighAttack) : 0;
            foreach (var buff in buffs)
                if (buff.effect == (attack ? StartAttack : StartDefense) && seconds >= 0 && seconds < buff.seconds)
                    pct += buff.value;
            return (attack ? attackBase : defenseBase) * pct / 100;
        }

        public double DamageMultiplier(bool boss, bool first) =>
            (1 + Get(AllDamage)/100) * (1 + Get(boss ? BossDamage : NormalDamage)/100) *
            (1 + Get(FinalDamage)/100) * (first ? 1 + Get(FirstDamage)/100 : 1);
    }
}
