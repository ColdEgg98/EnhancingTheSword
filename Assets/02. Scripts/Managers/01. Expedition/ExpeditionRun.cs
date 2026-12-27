using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using static Expedition.EquipmentEffect;

namespace Expedition
{
    public enum Phase { Fighting, Defeated, ClosingGap, Walking, Appearing, Dying, Victory, Finished }

    // Store time in 60 Hz combat ticks. No Animator, scene objects or global random state.
    public sealed partial class ExpeditionRun
    {
        public const int Hz = 60, Capacity = 8 * 3600 * Hz;
        public const int WalkTicks = 97, GapTicks = 22, VictoryTicks = 91;
        public sealed class Fighter
        {
            public CharacterStatus stats;
            public bool attacked;
            public int period, contact, initial, gold;
            public string item;
            public int cooldown, strike, age;
            // Integer millimetres and 60 Hz ticks keep replay independent of frame rate.
            public int x, range, speed, stagger, preferredRange;
            public void Deploy(int position, int reach, int stride)
            {
                x = position;
                range = reach;
                speed = stride;
                stagger = 0;
            }
            public double fraction, carry;

            // Accumulate fractional ticks so equipment speeds do not drift over long runs.
            public void SetSpeed(double attacksPerSecond)
            {
                double exact = Math.Max(1,Hz / attacksPerSecond);
                period = (int)exact;
                fraction = exact - period;
            }

            internal int NextPeriod()
            {
                carry += fraction;
                if (carry < 1) return period;
                carry -= 1;
                return period + 1;
            }
            internal Fighter Copy() => (Fighter)MemberwiseClone();
            internal void Elapse(int ticks)
            {
                if (age >= 0) age += ticks;
                if (strike > 0) strike -= ticks;
                cooldown -= ticks;
            }
            public void Ready(int delay)
            {
                cooldown = delay;
                strike = 0;
                age = -1;
            }
            internal int Next(Fighter target)
            {
                // Movement and impact frames need tick precision. Skip idle frames between attacks.
                if (stagger > 0) return stagger;
                if (strike > 0) return strike;
                return Math.Abs(x - target.x) > range ? 1 : Math.Max(1,cooldown);
            }
        }

        public string level;
        public Fighter hero;
        public Fighter[] allies = Array.Empty<Fighter>();
        [JsonIgnore] public Action<int, double> SupportHit;
        [JsonIgnore] public Action<int,int> Guard;
        public Fighter[][] waves;
        public int entrance, death, heal, combatTicks;
        public int wave, front, remaining, elapsed, storedTicks, clears;
        public long pending, earned, played, utc;
        public long sampledTicks, sampledGold;
        [JsonIgnore] public long Hourly => sampledTicks > 0 ? (long)(sampledGold * 216000d / sampledTicks) : 0;

        private void FinishRound()
        {
            clears++;
            sampledTicks = played;
            sampledGold = earned;
            Restart(walking: true);
        }

        public void Deploy()
        {
            hero.Deploy(front * 510, 990, 12);
            for (int i = 0; i < allies.Length; i++) DeployAlly(i);
            for (int i = front; i < Members.Length; i++)
                Members[i].Deploy(1100 + (Boss ? 190 : i * 510), Members[i].preferredRange > 0 ? Members[i].preferredRange : Boss ? 1180 : 900, Boss ? 16 : 9);
        }

        internal void DeployAlly(int i)
        {
            int offset = 390 + 390 * (i/2) + 140 * (i%2);
            allies[i].Deploy(hero.x - offset, i switch { 0 => 1700, 1 => 800, 2 => 1950, _ => 720 }, 14);
        }
        public int stoneDrops;
        public uint seed;
        public Phase phase;
        public Dictionary<string,int> drops = new();
        [JsonIgnore] public Fighter[] Members => waves[wave];
        [JsonIgnore] public bool Boss => entrance > 0 && wave == waves.Length - 1;
        [JsonIgnore] public bool Full => storedTicks >= Capacity;
        [JsonIgnore] public bool GodMode;
        [JsonIgnore] public Action<int> Swing;
        [JsonIgnore] public Action<int,double,bool> Hit;
        [JsonIgnore] public Action<Fighter> Kill;
        [JsonIgnore] public Action<Phase> Transition;

        // Match the original 60 fps countdown rounding once when preparing the level.
        internal static int Countdown(float seconds)
        {
            int ticks = 0;
            do { seconds -= 1f / Hz; ticks++; } while (seconds > 0);
            return ticks;
        }

        public void Restart(bool walking = false)
        {
            hero.stats.Restore();
            foreach (var ally in allies) ally.stats.Restore();
            wave = 0;
            EnterWave(walking);
        }

        internal void EnterWave(bool walking)
        {
            front = 0;
            Deploy();
            artist.bombs.Clear();
            fallen.Clear();
            pulses.Clear();
            combatTicks = 0;
            hero.attacked = false;
            hero.Ready(24);
            foreach (var ally in allies)
            {
                ally.attacked = false;
                ally.Ready(ally.initial);
            }
            for(int i=0;i<Members.Length;i++)
            {
                var enemy=Members[i];
                enemy.attacked = false;
                enemy.stats.Restore();
                enemy.Ready(Boss && i==0 ? 33 : enemy.initial);
            }
            if (walking) Change(Phase.Walking, WalkTicks);
            else Engage();
        }

        private void Engage()
        {
            if (Boss) Change(Phase.Appearing, entrance);
            else Change(Phase.Fighting);
        }

        private void Change(Phase next, int duration = 0)
        {
            phase = next;
            elapsed = 0;
            remaining = duration;
            Transition?.Invoke(next);
        }

        public void Settle(long now)
        {
            if (utc <= 0) { utc = now; return; }
            if (now <= utc) return;
            long diff = now - utc;
            long ticks = Math.Min(diff, TimeSpan.TicksPerHour * 8) * Hz / TimeSpan.TicksPerSecond;
            if (ticks == 0) return;
            Advance((int)ticks);
            utc = Full || phase == Phase.Finished || diff >= TimeSpan.TicksPerHour * 8
                ? now : utc + ticks * TimeSpan.TicksPerSecond / Hz;
        }

        public void Advance(int ticks)
        {
            ticks = Math.Min(ticks, Capacity - storedTicks);
            while (ticks > 0 && phase != Phase.Finished)
            {
                int step = ticks;
                if (phase == Phase.Fighting)
                {
                    if (hero.range == 0) Deploy(); // pre-range save
                    var target = Members[front];
                    step = Math.Min(step,hero.Next(target));
                    foreach (var ally in allies)
                        if (ally.stats.CurrentHP > 0) step = Math.Min(step,ally.Next(target));
                    int guard = Defender();
                    for (int i=front;i<Members.Length;i++)
                        if (Members[i].stats.CurrentHP > 0) step = Math.Min(step,Members[i].Next(guard < 0 ? hero : allies[guard]));
                    if(artist.two!=0) step=ArtistStep(step);
                    if(swordsman.two!=0) step=Math.Min(step,swordsman.Next);
                    foreach (var pulse in pulses) step = Math.Min(step,pulse.remaining);
                    bool regen = hero.stats.bonuses?.Get(Regen) > 0;
                    foreach (var ally in allies)
                        if (ally.stats.CurrentHP > 0)
                        {
                            regen |= ally.stats.bonuses?.Get(Regen) > 0;
                        }
                    if (regen) step = Math.Min(step,Hz - combatTicks % Hz);
                }
                else step = Math.Min(step, remaining);
                if (step <= 0) throw new InvalidOperationException("Invalid expedition event time");
                // Resolve the last tick separately so a new stun or target swap
                // never applies retroactively to elapsed cooldowns.
                if (phase == Phase.Fighting && step > 1)
                {
                    SkipIdle(hero,step-1);
                    foreach (var ally in allies)
                        if (ally.stats.CurrentHP > 0) SkipIdle(ally,step-1);
                    for (int i=front;i<Members.Length;i++) SkipIdle(Members[i],step-1);
                }
                ticks -= step;
                played += step;
                storedTicks += step;
                elapsed += step;
                if (phase == Phase.Fighting) Fight(step);
                else if ((remaining -= step) == 0) CompletePhase();
            }
        }

        private static void SkipIdle(Fighter actor, int ticks)
        {
            if (actor.stagger > 0) actor.stagger -= ticks;
            else actor.Elapse(ticks);
        }

        private int Defender()
        {
            int guard = -1;
            for (int i=0;i<allies.Length;i++)
                if (allies[i].stats.CurrentHP > 0 && allies[i].x >= (guard < 0 ? hero.x : allies[guard].x)) guard = i;
            return guard;
        }

        private void Fight(int step)
        {
            combatTicks += step;
            fightingTicks += step;
            if (combatTicks % Hz == 0)
            {
                Recover(hero.stats,hero.stats.bonuses?.Get(Regen) ?? 0);
                foreach (var ally in allies) Recover(ally.stats,ally.stats.bonuses?.Get(Regen) ?? 0);
            }
            var enemy = Members[front];
            TickArtist();
            TickPulses(step);
            if (hero.stats.CurrentHP <= 0)
            {
                pulses.Clear();
                Change(Phase.Defeated,78);
                return;
            }
            TickSwordsman(step);
            if (enemy.stats.CurrentHP > 0) Act(hero, enemy, -1);
            for (int i = 0; i < allies.Length && enemy.stats.CurrentHP > 0; i++)
                if (allies[i].stats.CurrentHP > 0) Act(allies[i], enemy, -2 - i);
            if(fallen.Count>0) TickArtist();
            PrunePulses();
            if (enemy.stats.CurrentHP <= 0)
            {
                if (!AnyAlive(front+1)) pulses.Clear();
                bool finalFall=Boss && front==0 && !AnyAlive(front+1);
                Change(finalFall ? Phase.Dying : Phase.Defeated, finalFall ? death : 49);
                return;
            }
            for (int i = front; i < Members.Length; i++)
            {
                if (Members[i].stats.CurrentHP <= 0) continue;
                int guard = Defender();
                Act(Members[i], guard < 0 ? hero : allies[guard], i - front, guard);
                if (hero.stats.CurrentHP <= 0)
                {
                    pulses.Clear();
                    Change(Phase.Defeated, 78);
                    return;
                }
            }
        }

        private void Act(Fighter actor, Fighter target, int index, int guard = -1)
        {
            if (actor.stats.CurrentHP <= 0) return;
            if (actor.stagger > 0) { actor.stagger--; return; }
            bool contact = actor.strike == 1;
            actor.Elapse(1);
            int distance = Math.Abs(actor.x - target.x);
            if (distance > actor.range && actor.strike <= 0 && !contact)
            {
                actor.x += Math.Sign(target.x - actor.x) * Math.Min(actor.speed, distance - actor.range);
                actor.cooldown = Math.Max(0, actor.cooldown);
                return;
            }
            if (actor.cooldown <= 0 && actor.strike == 0 && !contact)
            {
                actor.cooldown = actor.NextPeriod();
                actor.age = 1;
                actor.strike = actor.contact - 1;
                contact |= actor.strike == 0;
                if (index >= -1) Swing?.Invoke(index);
            }
            if (!contact || distance > actor.range) return;
            if (actor.stats.bonuses == null && target.stats.bonuses == null || GodMode)
            {
                bool critical = NextRoll() < actor.stats.criticalChance;
                double before = target.stats.CurrentHP;
                if (!GodMode) target.stats.TakeDamage(actor.stats.attackPower * (critical ? actor.stats.criticalDamage : 1));
                else if (index < 0) target.stats.TakeFixedDamage(target.stats.maxHP);
                Report(index,guard,before-target.stats.CurrentHP,critical);
                if (index < 0 && target.stats.CurrentHP <= 0) Award(target);
                return;
            }

            BasicAttack(actor,index >= 0 ? front+index : index,index < 0 ? front : guard < 0 ? -1 : -2-guard);
        }

        void Report(int index, int guard, double damage, bool critical)
        {
            var target = index < 0 ? Members[front] : guard < 0 ? hero : allies[guard];
            if (critical && target.stats.CurrentHP > 0 && !GodMode)
            {
                int dir = index < 0 ? 1 : -1;
                target.x = Math.Max(front * 510 - 950, Math.Min(front * 510 + 2000, target.x + dir * 230));
                target.stagger = 10;
                target.strike = 0;
                target.age = -1;
                target.cooldown = Math.Max(1,target.cooldown);
            }
            if (index < -1) SupportHit?.Invoke(-2 - index,damage);
            else if (guard >= 0) Guard?.Invoke(guard,index);
            else Hit?.Invoke(index,damage,critical);
        }

        double NextRoll()
        {
            seed = unchecked(1664525u * seed + 1013904223u);
            return seed / 4294967296d;
        }

        bool Chance(EquipmentBonuses bonuses, EquipmentEffect effect) =>
            bonuses != null && bonuses.Get(effect) > 0 && NextRoll() * 100 < bonuses.Get(effect);

        static double Recover(CharacterStatus s, double amount)
        {
            double before = s.CurrentHP;
            if (before > 0 && amount > 0) s.Heal(amount);
            return s.CurrentHP-before;
        }

        private void CompletePhase()
        {
            switch (phase)
            {
                case Phase.Appearing:
                case Phase.ClosingGap: Change(Phase.Fighting); break;
                case Phase.Walking: Engage(); break;
                case Phase.Dying: Change(Phase.Victory, VictoryTicks); break;
                case Phase.Victory: FinishRound(); break;
                case Phase.Defeated:
                    if (hero.stats.CurrentHP <= 0) Change(Phase.Finished);
                    else if (AnyAlive(front+1))
                    {
                        do { front++; } while (Members[front].stats.CurrentHP <= 0);
                        // The original survivors finish lunges during the fall, then pause for the walk.
                        for (int i = front; i < Members.Length; i++)
                        {
                            var member = Members[i];
                            member.Ready(Math.Max(1, member.cooldown - 50));
                        }
                        Deploy();
                        hero.Ready(10);
                        foreach (var ally in allies) ally.Ready(ally.initial);
                        Change(Phase.ClosingGap, GapTicks);
                    }
                    else if (wave + 1 < waves.Length)
                    {
                        wave++;
                        hero.stats.Heal(heal);
                        foreach (var ally in allies) if (ally.stats.CurrentHP > 0) ally.stats.Heal(heal);
                        EnterWave(true);
                    }
                    else FinishRound();
                    break;
            }
        }
    }
}
