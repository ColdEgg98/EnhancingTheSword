using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;

namespace Expedition
{
    [Serializable]
    public sealed partial class GuildState
    {
        public string sword;
        public int equipmentVersion = 2;
        public long nextUid = 1;
        public List<EquipmentItem> items = new();
        public long[] equipped = new long[4];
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
        static readonly Random OptionRandom = new();
        public static int Fame(int attempts) => FameGoals.Count(n => attempts >= n);
        public static long Day => DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 86400;
        public static long Training(int level) => 10000L * level * level;
        [JsonIgnore] public long HireCost => 1000000L << levels.Length;
        public bool Equipped(Weapon w) => !string.IsNullOrEmpty(sword) && w?.InstanceId == sword;
        public static int Power(Weapon w) => w == null ? 0 :
            2 + (int)(Math.Log10(1d + Math.Max(0L, w.WeaponPrice)) * (2 + (int)w.Rarity));
        public EquipmentItem Grant(int definitionId) => AddItem(definitionId, OptionRandom);

        EquipmentItem AddItem(int definitionId, Random random)
        {
            EquipmentCatalog.Get(definitionId);
            var item = new EquipmentItem { uid = nextUid, definitionId = definitionId };
            EquipmentBalance.Current.Fill(item,random);
            nextUid = checked(nextUid + 1);
            items.Add(item);
            return item;
        }

        EquipmentItem Find(long uid) => items.FirstOrDefault(x => x.uid == uid)
            ?? throw new InvalidOperationException("보유하지 않은 장비입니다.");

        public EquipmentItem Worn(int slot) => equipped[slot] == 0 ? null : Find(equipped[slot]);
        public int RankAt(int slot) => Worn(slot)?.Definition.Rank ?? 0;
        public void Equip(long uid) => equipped[(int)Find(uid).Definition.Slot] = uid;
        public void Unequip(int slot) => equipped[slot] = 0;
        public void SetLocked(long uid, bool value) => Find(uid).locked = value;

        public int Count(int slot, int rank) =>
            items.Count(x => (int)x.Definition.Slot == slot && x.Definition.Rank == rank);

        internal static GuildState Read(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null) return new GuildState();
            if (token is not JObject obj) throw new JsonSerializationException("모험단 데이터 형식 오류");
            var state = obj.ToObject<GuildState>();
            // Slot previews and actual loads must agree before the next successful save.
            var migration = new Random(1729);
            if (obj["equipmentVersion"] != null)
            {
                if (state.equipmentVersion is not (1 or 2) || obj["owned"] != null || obj["worn"] != null ||
                    obj["items"] is not JArray || obj["equipped"] is not JArray || obj["nextUid"] == null)
                    throw new JsonSerializationException("장비 저장 버전 또는 필드 오류");
                foreach (var row in (JArray)obj["items"])
                {
                    if (row is not JObject record ||
                        (state.equipmentVersion == 2
                            ? record["fusion"]?.Type != JTokenType.Integer || record["options"] is not JArray values ||
                              values.Any(x => x.Type != JTokenType.Integer)
                            : record["fusion"] != null || record["options"] != null))
                        throw new JsonSerializationException("장비 옵션 저장 형식 오류");
                }
                if (state.equipmentVersion == 1)
                {
                    foreach (var item in state.items) EquipmentBalance.Current.Fill(item,migration);
                    state.equipmentVersion = 2;
                }
                return state;
            }

            var owned = obj["owned"]?.ToObject<int[]>();
            var worn = obj["worn"]?.ToObject<int[]>();
            if (obj["items"] != null || obj["equipped"] != null || obj["nextUid"] != null ||
                owned?.Length != 28 || worn?.Length != 4 || owned.Any(n => n < 0) ||
                worn.Any(rank => rank < 0 || rank > 7))
                throw new JsonSerializationException("이전 장비 데이터 오류");

            // Legacy counts include the equipped copy. Keep its first UID, never grant an extra item.
            for (int slot = 0; slot < 4; slot++)
                for (int rank = 1; rank <= 7; rank++)
                {
                    int count = owned[slot * 7 + rank - 1];
                    if (worn[slot] == rank)
                    {
                        if (count == 0) throw new JsonSerializationException("장착한 장비가 없습니다.");
                        state.equipped[slot] = state.nextUid;
                    }
                    for (int i = 0; i < count; i++) state.AddItem(rank * 100 + slot,migration);
                }
            return state;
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
            Grant(rank * 100 + slot);
            return rank;
        }

        internal void Validate(ExpeditionRun run)
        {
            if (equipped?.Length != 4 || items == null || nextUid < 1 || levels == null ||
                levels.Length > MaxMembers || levels.Any(l => l < 1 || l > MaxLevel) ||
                pity < 0 || pity > 9 || unlocked < 0 || unlocked > 2)
                throw new JsonSerializationException("모험단 저장 정보가 유효하지 않습니다.");
            var ids = new HashSet<long>();
            foreach (var item in items)
            {
                if (item == null || item.uid <= 0 || item.uid >= nextUid || !ids.Add(item.uid))
                    throw new JsonSerializationException("장비 UID 오류");
                EquipmentBalance.Current.Check(item);
            }
            for (int i = 0; i < equipped.Length; i++)
                if (equipped[i] != 0 && (!ids.Contains(equipped[i]) || (int)Worn(i).Definition.Slot != i))
                    throw new JsonSerializationException("장착한 장비가 없습니다.");
            ValidateGrowth();
            if (run == null) return;
            run.EquipSets(this);
            var sword=run.swordsman;
            if (sword.two!=0 && (sword.remaining<=0 || sword.rotation is <0 or >2 || sword.boltsLeft<0 ||
                sword.boltsLeft>0 && sword.boltTimer<=0))
                throw new JsonSerializationException("검수 전투 상태 오류");
            if (run.allies?.Length != levels.Length || run.waves == null ||
                run.wave < 0 || run.wave >= run.waves.Length ||
                run.waves.Any(w => w == null || w.Length == 0) ||
                !run.artist.Valid(run.fightingTicks,run.Members.Length) ||
                run.front < 0 || run.front >= run.Members.Length || run.combatTicks < 0 ||
                run.pulses == null || run.pulses.Any(p => p == null || !p.Valid(run.Members.Length)) || run.pending < 0 || run.stoneDrops < 0 ||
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
            value.failures = (int[])failures.Clone();
            value.pendingRoll = pendingRoll?.Copy();
            value.equipped = (long[])equipped.Clone();
            value.items = items.Select(item => item.Copy()).ToList();
            value.levels = (int[])levels.Clone();
            return value;
        }

        public CharacterStatus Stats(CharacterStatus original, Weapon weapon, int level = 0)
        {
            var bonuses = new EquipmentBonuses(level > 0);
            for (int i = 0; i < 4; i++)
                if (Worn(i) is EquipmentItem item) bonuses.Add(item);
            return bonuses.Apply(original, Power(weapon), level);
        }

        public static double Rating(CharacterStatus s) =>
            s.attackPower * s.attackSpeed * (1 + s.criticalChance * (s.criticalDamage - 1)) * 10
            + s.maxHP * (1 + Math.Log(1 + s.defense / 100)) + s.toughness * 5;
    }
}
