using System;
using System.Linq;
using Newtonsoft.Json;

namespace Expedition
{
    [Serializable]
    public sealed class GuildState
    {
        public string sword;
        // 0 = empty. Equipped pieces stay in the owned count.
        public int[] worn = new int[4];
        public int[] owned = new int[28];
        public int[] levels = Array.Empty<int>();
        public long daily;
        public int pity;
        public int unlocked;
        public const int MaxMembers = 4;
        public const int MaxLevel = 50;
        public const int BoxCost = 25000;
        public const int DailyCost = 1000;
        public static readonly string[] Slots = { "모자", "장갑", "갑옷", "신발", "무기" };
        public static readonly string[] Names = { "루나", "테오", "아이린", "카이" };
        public static readonly int[] FameGoals = { 10, 50, 150, 350 };
        public static readonly int[] Quality = { 0, 1, 2, 4, 7, 11, 16, 22 };
        public static int Fame(int attempts) => FameGoals.Count(n => attempts >= n);
        public static long Day => DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400;
        public static long Training(int level) => 10000L * level * level;
        [JsonIgnore] public long HireCost => 1000000L << levels.Length;
        public bool Equipped(Weapon w) => !string.IsNullOrEmpty(sword) && w?.InstanceId == sword;
        public static int Power(Weapon w) => w == null ? 0 :
            2 + (int)(Math.Log10(1d + Math.Max(0L, w.WeaponPrice)) * (2 + (int)w.Rarity));
        public static int Key(int slot, int rank) => slot * 7 + rank - 1;
        public int Count(int slot, int rank) => owned[Key(slot, rank)];
        public bool CanFuse(int slot, int rank) => rank > 0 && rank < 7 && Count(slot, rank) >= 3;
        public void Fuse(int slot, int rank)
        {
            if (!CanFuse(slot, rank)) throw new InvalidOperationException();
            int k = Key(slot, rank);
            owned[k] -= 3;
            owned[k + 1]++;
            if (worn[slot] == rank) worn[slot]++;
        }

        public int Draw(bool shop, int slot, int roll)
        {
            int rank = shop ? (roll < 8000 ? 1 : 2)
                : roll < 5500 ? 1 : roll < 8500 ? 2 : roll < 9700 ? 3 : roll < 9970 ? 4 : 5;
            if (shop) daily = Day;
            else
            {
                if (pity >= 9) rank = Math.Max(3, rank);
                pity = rank >= 3 ? 0 : pity + 1;
            }
            owned[Key(slot, rank)]++;
            return rank;
        }

        internal void Validate(ExpeditionRun run)
        {
            if (worn?.Length != 4 || owned?.Length != 28 || levels == null ||
                levels.Length > MaxMembers || levels.Any(l => l < 1 || l > MaxLevel) ||
                owned.Any(n => n < 0) || pity < 0 || pity > 9 || unlocked < 0 || unlocked > 2)
                throw new JsonSerializationException("모험단 저장 정보가 유효하지 않습니다.");
            for (int i = 0; i < worn.Length; i++)
                if (worn[i] < 0 || worn[i] > 7 || worn[i] != 0 && Count(i,worn[i]) < 1)
                    throw new JsonSerializationException("장착한 장비가 없습니다.");
            if (run == null) return;
            if (run.allies?.Length != levels.Length || run.waves == null ||
                run.wave < 0 || run.wave >= run.waves.Length ||
                run.waves.Any(w => w == null || w.Length == 0) ||
                run.front < 0 || run.front >= run.Members.Length || run.pending < 0 ||
                run.storedTicks < 0 || run.storedTicks > ExpeditionRun.Capacity ||
                run.drops == null || run.drops.Values.Any(n => n < 0 || n > ExpeditionRun.Capacity) ||
                !Enum.IsDefined(typeof(Phase),run.phase) ||
                run.waves.SelectMany(w=>w).Concat(run.allies).Append(run.hero)
                   .Any(a=>a?.stats == null || a.period <= 0 || a.contact <= 0))
                throw new JsonSerializationException("원정 전투 기록이 유효하지 않습니다.");
        }

        public GuildState Copy()
        {
            var value = (GuildState)MemberwiseClone();
            value.worn = (int[])worn.Clone();
            value.owned = (int[])owned.Clone();
            value.levels = (int[])levels.Clone();
            return value;
        }

        public CharacterStatus Stats(CharacterStatus original, Weapon weapon, int level = 0)
        {
            var s = original.Copy();
            if (level > 0)
            {
                s.maxHP = 35 + level * 5;
                s.attackPower = 3 + level * 2;
            }
            s.attackPower += Power(weapon);
            s.toughness += Quality[worn[0]];
            s.criticalChance = Math.Min(1f, s.criticalChance + Quality[worn[1]] * .015f);
            s.criticalDamage += Quality[worn[1]] * .05f;
            s.defense += Quality[worn[2]] * 12;
            s.attackSpeed += Quality[worn[3]] * .05;
            s.Restore();
            return s;
        }

        public static double Rating(CharacterStatus s) =>
            s.attackPower * s.attackSpeed * (1 + s.criticalChance * (s.criticalDamage - 1)) * 10
            + s.maxHP * (1 + Math.Log(1 + s.defense / 100)) + s.toughness * 5;
    }
}
