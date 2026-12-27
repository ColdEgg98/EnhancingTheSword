using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;
using Random = System.Random;

namespace Expedition
{
    public enum EquipmentEffect
    {
        Toughness, ToughnessPct, Health, HealthPct, Regen, HitHeal, DotReduction,
        Attack, AttackPct, CritChance, CritDamage, Penetration, FinalDamage, CritHeal,
        Defense, DefensePct, Reduction, CritResist, CritReduction, Speed, Dodge, ExtraAttack,
        AttackHeal, Drain, IgnoreDefense, DodgeHeal, KillHeal, KillHealPct, ClearHeal,
        ClearHealPct, StartDefense, StartAttack, LowDefense, LowAttack, HighAttack,
        FirstDamage, BossDamage, NormalDamage, AllDamage, AllStats, AllStatsPct
    }

    public sealed class EquipmentOption
    {
        public int id, slot; // slot 4 is the shared pool. IDs must survive catalog reordering.
        public string name, unit;
        public EquipmentEffect effect;
        public decimal[][] ranges;

        public decimal Value(int rank, int quality)
        {
            var range = ranges[rank - 3];
            decimal raw = range[0] + (range[1] - range[0]) * quality / 10000m;
            return Math.Round(raw, unit == "고정" ? 0 : 2, MidpointRounding.AwayFromZero);
        }
    }

    public sealed class EquipmentBalance
    {
        public sealed class CaptainBase { public double hp, attack, speed, critChance, critDamage; }
        public CaptainBase captain;
        public int[] maxFusion, lines, qualityStarts, qualityWeights, buffSeconds, buffMaxSeconds;
        public string[] qualityColors;
        public double[] critChance, critDamage, speed, provisionalToughness, provisionalDefense;
        public double fusionShare, share;
        public double[] thrust, storm, mastery;
        public int boltTicks, boltCount;
        public double boltPower;
        public double[] explosion, corpse;
        public double masterpiece;
        public int fuseTicks, artThreshold;
        public double[] flash, greatFlash;
        public int heroHitCount, heroChargeCount, heroDuration;
        public int exclusiveChance;
        public int[] fusionChance, transcendChance;
        public decimal failureMultiplier;
        public int bossStoneChance, bossStoneCount;
        public EquipmentOption[] options;
        const int Radix = 10001;
        static EquipmentBalance current;
        public static EquipmentBalance Current => current ??= Load();
        readonly Dictionary<int, EquipmentOption> byId = new();
        readonly EquipmentOption[][] pools = new EquipmentOption[5][];

        static EquipmentBalance Load()
        {
            var source = Resources.Load<TextAsset>("Data/EquipmentBalance");
            if (!source) throw new InvalidOperationException("장비 밸런스 데이터 누락");
            var b = JsonConvert.DeserializeObject<EquipmentBalance>(source.text);
            b.Validate();
            return b;
        }

        void Validate()
        {
            if (new Array[] { maxFusion, lines, critChance, critDamage, speed, provisionalToughness,
                    provisionalDefense, qualityStarts, qualityWeights, qualityColors }.Any(a => a?.Length != 7)
                || !lines.SequenceEqual(new[]{0,0,1,2,2,4,5}) || buffSeconds.Length != 5 || buffMaxSeconds.Length != 5 ||
                qualityStarts[0] != 0 || qualityStarts[6] != 10000 ||
                Enumerable.Range(1,6).Any(i => qualityStarts[i] <= qualityStarts[i-1]) ||
                qualityWeights.Any(w => w < 0) || qualityWeights.Sum() != 100 ||
                exclusiveChance < 0 || exclusiveChance > 100 || options.Length != 43)
                throw new InvalidOperationException("장비 성장표 오류");
            if (explosion?.Length!=3 || corpse?.Length!=3 || explosion.Concat(corpse).Any(x=>!(x>0)) ||
                !(masterpiece>0) || fuseTicks<1 || artThreshold<1)
                throw new InvalidOperationException("예술가 세트 설정 오류");
            if (thrust?.Length!=3 || storm?.Length!=3 || mastery?.Length!=3 || boltTicks<1 || boltCount<1 || boltPower<=0 ||
                flash?.Length != 3 || greatFlash?.Length != 3 || heroHitCount < 1 || heroChargeCount < 1 || heroDuration < 1 ||
                fusionChance?.Length != 7 || transcendChance?.Length != 7 || failureMultiplier <= 1 ||
                transcendChance.Take(6).Any(v => v <= 0 || v > 100) ||
                fusionChance.Any(v => v < 0 || v > 100) || bossStoneChance < 0 || bossStoneChance > 100 ||
                bossStoneCount < 0 || (bossStoneChance > 0 && bossStoneCount == 0))
                throw new InvalidOperationException("제련 확률 설정 오류");
            foreach (var option in options)
            {
                if (option.id <= 0 || option.id > (int.MaxValue - 10000) / Radix ||
                    !byId.TryAdd(option.id,option) || option.ranges.Length != 5 ||
                    option.ranges.Any(r => r.Length != 2 || r[0] > r[1]) ||
                    option.unit is not ("고정" or "%" or "%p"))
                    throw new InvalidOperationException("장비 옵션 오류: " + option.id);
            }
            for (int i=0; i<5; i++)
            {
                pools[i] = options.Where(o => o.slot == i).OrderBy(o => o.id).ToArray();
                if (pools[i].Length != (i == 4 ? 15 : 7))
                    throw new InvalidOperationException("장비 옵션 후보 수 오류");
            }
        }

        public double Primary(double[] table, int rank, int fusion)
        {
            int i = rank - 1;
            if (fusion < 0 || fusion > maxFusion[i]) throw new JsonSerializationException("융합 단계 오류");
            return fusion == 0 ? table[i] :
                table[i] + (table[i+1] - table[i]) * fusionShare * fusion / maxFusion[i];
        }

        public EquipmentOption Decode(int packed)
        {
            if (packed < Radix || !byId.TryGetValue(packed / Radix, out var option))
                throw new JsonSerializationException("장비 옵션 ID 오류");
            return option;
        }

        public static int Quality(int packed) => packed % Radix;
        public string Color(int quality) => qualityColors[Array.FindLastIndex(qualityStarts, start => quality >= start)];
        public double Duration(int rank, int quality) =>
            buffSeconds[rank-3] + (buffMaxSeconds[rank-3] - buffSeconds[rank-3]) * quality / 10000d;

        public int Roll(int slot, Random random)
        {
            var pool = pools[random.Next(100) < exclusiveChance ? slot : 4];
            int id = pool[random.Next(pool.Length)].id;
            int roll = random.Next(100);
            int band = 0;
            while (roll >= qualityWeights[band]) roll -= qualityWeights[band++];
            int quality = band == 6 ? 10000 : random.Next(qualityStarts[band], qualityStarts[band+1]);
            return id * Radix + quality;
        }

        public void Fill(EquipmentItem item, Random random)
        {
            int count = lines[item.Definition.Rank-1];
            int old = item.options.Length;
            if (old >= count) return;
            Array.Resize(ref item.options, count);
            for (int i=old; i<count; i++) item.options[i] = Roll((int)item.Definition.Slot,random);
        }

        public void Check(EquipmentItem item)
        {
            int i = item.Definition.Rank-1;
            if (item.fusion < 0 || item.fusion > maxFusion[i] || item.options?.Length != lines[i])
                throw new JsonSerializationException("장비 융합 단계 또는 옵션 수 오류");
            foreach (int packed in item.options)
            {
                int slot = Decode(packed).slot;
                if (slot != 4 && slot != (int)item.Definition.Slot)
                    throw new JsonSerializationException("장비 부위와 옵션 불일치");
            }
        }
    }
}
