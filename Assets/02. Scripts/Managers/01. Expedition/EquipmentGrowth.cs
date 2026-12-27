using System;
using System.Linq;
using Newtonsoft.Json;

namespace Expedition
{
    public sealed class PendingRoll
    {
        [JsonProperty(Required = Required.Always)] public long uid;
        [JsonProperty(Required = Required.Always)] public int[] options;
        public PendingRoll Copy() => new PendingRoll { uid = uid, options = (int[])options.Clone() };
    }

    public sealed partial class GuildState
    {
        public int stones;
        public PendingRoll pendingRoll;
        public int[] failures = new int[24];

        public EquipmentItem Item(long uid) => items.FirstOrDefault(x => x.uid == uid);
        static int Key(EquipmentItem target) => (target.Definition.Rank-1)*4 + (int)target.Definition.Slot;
        static EquipmentBalance Rules => EquipmentBalance.Current;

        public static bool Transcending(EquipmentItem target) =>
            target.Definition.Rank < 7 && target.fusion == Rules.maxFusion[target.Definition.Rank-1];

        public decimal TranscendRate(EquipmentItem target)
        {
            if (target.Definition.Rank == 7) return 0;
            decimal chance = Rules.transcendChance[target.Definition.Rank-1];
            for (int n = failures[Key(target)]; n > 0 && chance < 100; n--)
                chance *= Rules.failureMultiplier;
            return Math.Min(100m,chance);
        }

        public decimal Essence(EquipmentItem target) =>
            (TranscendRate(target) - Rules.transcendChance[target.Definition.Rank-1]) * 10;

        public decimal Rate(EquipmentItem target) => Transcending(target)
            ? TranscendRate(target) : Rules.fusionChance[target.Definition.Rank-1];

        public bool Eligible(EquipmentItem target, EquipmentItem material) =>
            target != null && material != null && target.uid != material.uid && target.Definition.Rank < 7 &&
            target.uid != pendingRoll?.uid && material.uid != pendingRoll?.uid &&
            !material.locked && !equipped.Contains(material.uid) &&
            target.Definition.Slot == material.Definition.Slot && target.Definition.Rank == material.Definition.Rank &&
            (!Transcending(target) || target.fusion == material.fusion);

        public bool Refine(long uid, long materialUid) => Attempt(uid,materialUid,OptionRandom.NextDouble());

        internal bool Attempt(long uid, long materialUid, double roll)
        {
            var target = Find(uid);
            var material = Find(materialUid);
            if (!Eligible(target,material) || !(roll >= 0 && roll < 1))
                throw new InvalidOperationException("제련 재료를 확인하세요.");
            bool success = roll < (double)Rate(target)/100;
            if (Transcending(target))
            {
                int key = Key(target);
                if (success)
                {
                    var def = target.Definition;
                    int next = def.Rank + 1;
                    int variant = (int)def.Series;
                    // Untyped legacy pieces first acquire a series on a successful promotion.
                    if (variant == 0) variant = OptionRandom.Next(1,next < 4 ? 3 : 4);
                    target.definitionId = EquipmentCatalog.Get(next*100 + variant*10 + (int)def.Slot).id;
                    target.fusion = 0;
                    Rules.Fill(target,OptionRandom);
                    failures[key] = 0;
                }
                else failures[key]++;
            }
            else if (success) target.fusion++;
            items.Remove(material);
            return success;
        }

        public void BeginRoll(long uid)
        {
            var target = Find(uid);
            int cost = target.options.Length;
            if (pendingRoll != null || cost == 0 || cost > stones)
                throw new InvalidOperationException("재각인 조건을 확인하세요.");
            var result = new int[cost];
            for (int i=0; i<cost; i++) result[i] = Rules.Roll((int)target.Definition.Slot,OptionRandom);
            stones -= cost;
            pendingRoll = new PendingRoll { uid = uid, options = result };
        }

        public void FinishRoll(long uid, bool replace)
        {
            if (pendingRoll?.uid != uid) throw new InvalidOperationException("재각인 기록이 없습니다.");
            var target = Find(uid);
            if (replace) target.options = pendingRoll.options;
            pendingRoll = null;
        }

        // Only the selected item is mutable during a growth transaction.
        internal GuildState GrowthCopy(long uid)
        {
            var copy = (GuildState)MemberwiseClone();
            copy.failures = (int[])failures.Clone();
            copy.items = new System.Collections.Generic.List<EquipmentItem>(items);
            int index = items.FindIndex(x=>x.uid == uid);
            copy.items[index] = items[index].Copy();
            return copy;
        }

        void ValidateGrowth()
        {
            if (stones < 0 || failures?.Length != 24 || failures.Any(n => n < 0))
                throw new JsonSerializationException("장비 성장 데이터 오류");
            if (pendingRoll == null) return;
            if (pendingRoll.uid <= 0 || pendingRoll.options.Length is < 1 or > 5)
                throw new JsonSerializationException("재각인 기록 오류");
            foreach (int option in pendingRoll.options) Rules.Decode(option);
            var target = Item(pendingRoll.uid);
            if (target == null) return; // Keep the pending record for recovery.
            var check = target.Copy();
            check.options = pendingRoll.options;
            Rules.Check(check);
        }
    }
}
