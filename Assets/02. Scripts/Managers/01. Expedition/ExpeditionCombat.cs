using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using static Expedition.EquipmentEffect;

namespace Expedition
{
    public enum AttackKind { Normal, Additional, Special, Area, Periodic, Flash, GreatFlash, Thrust, Storm, Lightning, Explosion, Corpse, Masterpiece }
    public enum CriticalRule { Never, Roll, Guaranteed }

    public struct CombatHit
    {
        // Actor indices: captain -1, allies -2 and below, enemies use their wave index.
        public int source, target, wave, tick;
        public AttackKind kind;
        public double damage, recovered;
        public bool critical, dodged, killed, cleared, first;
        public bool CaptainHit => source == -1 && kind == AttackKind.Normal && !dodged;
    }

    // Stored in combat ticks. A pulse belongs to exactly one encounter.
    public sealed class CombatPulse
    {
        public int target, remaining, interval, count;
        public AttackKind kind;
        public CriticalRule critical;
        public double coefficient;
        public bool bypassDefense;

        internal bool Valid(int size) =>
            target >= -1 && target < size && remaining > 0 && interval > 0 && count > 0 &&
            coefficient > 0 && !double.IsInfinity(coefficient) &&
            kind is AttackKind.Special or AttackKind.Area or AttackKind.Periodic &&
            (target != -1 || kind == AttackKind.Periodic) &&
            (kind == AttackKind.Special || critical == CriticalRule.Never) &&
            Enum.IsDefined(typeof(CriticalRule),critical);
    }

    public sealed partial class ExpeditionRun
    {
        public List<CombatPulse> pulses = new();
        [JsonIgnore] public Action<CombatHit> Resolved;

        // Special coefficients use the captain's attack. Periodic damage uses fixed power per tick.
        public void Schedule(CombatPulse pulse)
        {
            if (phase != Phase.Fighting || pulse == null || !pulse.Valid(Members.Length) ||
                pulse.kind != AttackKind.Area && pulse.target >= 0 &&
                (pulse.target < front || Members[pulse.target].stats.CurrentHP <= 0))
                throw new InvalidOperationException("유효하지 않은 전투 효과입니다.");
            pulses.Add(pulse);
        }

        void TickPulses(int step)
        {
            for (int i=0; i<pulses.Count; i++)
            {
                var p = pulses[i];
                p.remaining -= step;
                if (p.remaining > 0) continue;
                p.remaining = p.interval;
                p.count--;
                if (p.kind == AttackKind.Area)
                {
                    for (int n=front; n<Members.Length; n++)
                        Resolve(-1,n,p.kind,p.coefficient,p.critical,p.bypassDefense);
                }
                else if (p.target < 0)
                    Resolve(front,-1,p.kind,p.coefficient,p.critical,p.bypassDefense);
                else
                    Resolve(-1,p.target,p.kind,p.coefficient,p.critical,p.bypassDefense);
                if (hero.stats.CurrentHP <= 0) break;
            }
        }

        void PrunePulses()
        {
            for (int i=pulses.Count-1;i>=0;i--)
            {
                var p = pulses[i];
                if (p.count == 0 || (p.kind != AttackKind.Area && p.target >= 0 &&
                    Members[p.target].stats.CurrentHP <= 0)) pulses.RemoveAt(i);
            }
        }

        CharacterStatus Status(int index) => index >= 0 ? Members[index].stats :
            index == -1 ? hero.stats : allies[-index-2].stats;

        bool AnyAlive(int start)
        {
            for (int i=start;i<Members.Length;i++)
                if (Members[i].stats.CurrentHP > 0) return true;
            return false;
        }

        void BasicAttack(Fighter actor, int source, int target)
        {
            bool first = !actor.attacked;
            actor.attacked = true;
            var hit = Resolve(source,target,AttackKind.Normal,1,CriticalRule.Roll,false,first);
            if (hit.CaptainHit) { Plant(target); TriggerHero(target); }
            if (!hit.dodged && Status(target).CurrentHP > 0 && Chance(actor.stats.bonuses,ExtraAttack))
                Resolve(source,target,AttackKind.Additional,1,CriticalRule.Roll,false);
        }

        CombatHit Resolve(int from, int to, AttackKind kind, double coefficient,
            CriticalRule critical, bool bypassDefense, bool first = false)
        {
            var source = Status(from);
            var target = Status(to);
            var hit = new CombatHit { source=from, target=to, kind=kind, wave=wave, tick=combatTicks, first=first };
            // Both beams belong to the same impact, including overkill. Only one hit can earn a kill.
            bool alive = target.CurrentHP > 0;
            bool beam = kind is AttackKind.Flash or AttackKind.GreatFlash;
            if ((!alive && !beam) || source.CurrentHP <= 0) return hit;
            var a = source.bonuses;
            var d = target.bonuses;
            bool periodic = kind == AttackKind.Periodic;
            bool physical = kind is AttackKind.Normal or AttackKind.Additional;
            if (!beam && !periodic && Chance(d,Dodge))
            {
                hit.dodged = true;
                hit.recovered = Recover(target,d.Get(DodgeHeal));
                Resolved?.Invoke(hit);
                return hit;
            }
            double seconds = combatTicks / (double)Hz;
            hit.critical = !periodic && (critical == CriticalRule.Guaranteed ||
                critical == CriticalRule.Roll && NextRoll() < source.criticalChance - (d?.Get(CritResist) ?? 0)/100);
            double power = coefficient;
            if (!periodic)
            {
                power *= source.attackPower + (a?.Conditional(true,source.CurrentHP/source.maxHP,seconds) ?? 0);
                power *= a?.DamageMultiplier(Boss && to==0,first) ?? 1;
                if (hit.critical) power *= source.criticalDamage * (1 - (d?.Get(CritReduction) ?? 0)/100);
            }
            double defense = target.defense + (d?.Conditional(false,target.CurrentHP/target.maxHP,seconds) ?? 0);
            if (bypassDefense || physical && Chance(a,IgnoreDefense)) defense = 0;
            else if (!periodic) defense *= Math.Max(0,1 - (a?.Get(Penetration) ?? 0)/100);
            if (periodic) power *= 1 - (d?.Get(DotReduction) ?? 0)/100;
            hit.damage = CharacterStatus.EquipmentDamage(power,defense,target.toughness,d?.Get(Reduction) ?? 0);
            target.TakeFixedDamage(hit.damage);
            hit.killed = alive && target.CurrentHP <= 0;
            hit.cleared = hit.killed && to >= 0 && !AnyAlive(front);
            if (d != null && !periodic) Recover(target,d.Get(HitHeal));
            if (a != null)
            {
                double heal = physical ? a.Get(AttackHeal) : 0;
                if (hit.critical) heal += a.Get(CritHeal);
                if (!periodic) heal += hit.damage * a.Get(Drain) / (kind is AttackKind.Area or AttackKind.Storm or AttackKind.Explosion or AttackKind.Corpse or AttackKind.Masterpiece ? 300 : 100);
                if (hit.killed && to >= 0)
                {
                    heal += a.Get(KillHeal) + source.maxHP * a.Get(KillHealPct)/100;
                    if (hit.cleared) heal += a.Get(ClearHeal) + source.maxHP * a.Get(ClearHealPct)/100;
                }
                hit.recovered = Recover(source,heal);
            }
            if (physical) Report(from >= 0 ? from-front : from,to < -1 ? -to-2 : -1,hit.damage,hit.critical);
            Resolved?.Invoke(hit);
            if (hit.killed && to >= 0)
            {
                if(artist.two!=0) fallen.Enqueue(to);
                Award(Members[to]);
            }
            return hit;
        }

        void Award(Fighter enemy)
        {
            pending += enemy.gold;
            earned += enemy.gold;
            if (!string.IsNullOrEmpty(enemy.item))
            {
                drops.TryGetValue(enemy.item, out int count);
                drops[enemy.item] = count + 1;
            }
            if (Boss && enemy==Members[0] && hero.stats.bonuses != null)
            {
                var rules = EquipmentBalance.Current;
                if (rules.bossStoneChance > 0 && NextRoll()*100 < rules.bossStoneChance)
                    stoneDrops = checked(stoneDrops + rules.bossStoneCount);
            }
            Kill?.Invoke(enemy);
        }
    }
}
