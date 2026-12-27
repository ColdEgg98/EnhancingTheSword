using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace Expedition
{
    public enum EquipmentSlot { Hat, Gloves, Armor, Shoes }
    public enum EquipmentSeries { None, Hero, Artist, Swordsman }

    // Stable three-digit key: rank (1..7), variant, zero-based slot.
    // Variant zero preserves items acquired before their type was specified.
    public sealed class EquipmentDefinition
    {
        public readonly int id;
        public readonly string name;
        public int Rank => id / 100;
        public EquipmentSlot Slot => (EquipmentSlot)(id % 10);
        public int Variant => id / 10 % 10;
        public EquipmentSeries Series => Rank < 4 ? EquipmentSeries.None : (EquipmentSeries)Variant;

        [JsonConstructor]
        public EquipmentDefinition(int id, string name)
        {
            this.id = id;
            this.name = name;
        }
    }

    public static class EquipmentCatalog
    {
        static Dictionary<int, EquipmentDefinition> definitions;

        static Dictionary<int, EquipmentDefinition> Load()
        {
            var source = Resources.Load<TextAsset>("Data/EquipmentCatalog");
            if (!source) throw new InvalidOperationException("장비 목록 누락");
            var result = new Dictionary<int, EquipmentDefinition>();
            var names = new HashSet<string>();
            foreach (var item in JsonConvert.DeserializeObject<EquipmentDefinition[]>(source.text))
            {
                if (item == null || item.Rank < 1 || item.Rank > 7 || (int)item.Slot > 3 ||
                    item.Variant < 1 || item.Variant > (item.Rank < 4 ? 2 : 3) ||
                    string.IsNullOrWhiteSpace(item.name) || !names.Add(item.name) || !result.TryAdd(item.id,item))
                    throw new InvalidOperationException("장비 정의 오류: " + item?.id);
            }
            if (result.Count != 72) throw new InvalidOperationException("장비 목록이 불완전합니다.");
            for (int rank = 1; rank <= 7; rank++)
                for (int slot = 0; slot < 4; slot++)
                {
                    int id = rank * 100 + slot;
                    result.Add(id, new EquipmentDefinition(id, GuildState.Slots[slot] + " (미지정)"));
                }
            return result;
        }

        public static EquipmentDefinition Get(int id)
        {
            definitions ??= Load();
            return definitions.TryGetValue(id, out var value) ? value :
                throw new JsonSerializationException("알 수 없는 장비 ID: " + id);
        }
    }

    [Serializable]
    public sealed class EquipmentItem
    {
        [JsonProperty(Required = Required.Always)] public long uid;
        [JsonProperty(Required = Required.Always)] public int definitionId;
        [JsonProperty(Required = Required.Always)] public bool locked;
        [JsonIgnore] public EquipmentDefinition Definition => EquipmentCatalog.Get(definitionId);
        public int fusion;
        public int[] options = Array.Empty<int>();
        public EquipmentItem Copy()
        {
            var copy = (EquipmentItem)MemberwiseClone();
            copy.options = (int[])options.Clone();
            return copy;
        }

        public double Primary(double[] table) =>
            EquipmentBalance.Current.Primary(table, Definition.Rank, fusion);
    }
}
