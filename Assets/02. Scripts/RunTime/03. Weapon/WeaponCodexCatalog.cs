using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

internal enum CodexRarity { Common, Uncommon, Rare, Unique, Chronicle, Mythic, Master, Hidden }

internal sealed class WeaponCodexCatalog
{
    internal sealed class Entry
    {
        internal Weapon Weapon { get; }
        internal int Id => Weapon.Index;
        internal int Number => Weapon.CodexNumber ?? Id;
        internal CodexRarity Rarity { get; }
        internal bool Hidden => Rarity == CodexRarity.Hidden;

        internal Entry(Weapon weapon)
        {
            Weapon = weapon;
            Rarity = weapon.CodexHidden ? CodexRarity.Hidden : weapon.Rarity switch
            {
                ERarity.커먼 => CodexRarity.Common,
                ERarity.언커먼 => CodexRarity.Uncommon,
                ERarity.레어 => CodexRarity.Rare,
                ERarity.유니크 => CodexRarity.Unique,
                ERarity.크로니클 => CodexRarity.Chronicle,
                ERarity.신화 => CodexRarity.Mythic,
                ERarity.마스터 => CodexRarity.Master,
                ERarity.히든 => CodexRarity.Hidden,
                _ => throw new ArgumentException($"지원하지 않는 무기 희귀도: {weapon.Index}")
            };
        }
    }

    private readonly Dictionary<int, Entry> entries;
    internal IReadOnlyDictionary<int, Weapon> Weapons { get; }
    internal IReadOnlyList<Entry> Ordered { get; }

    internal WeaponCodexCatalog(IEnumerable<Weapon> weapons)
    {
        var definitions = weapons.ToArray();
        if (definitions.Length == 0 || definitions.Any(weapon => weapon == null || weapon.Index <= 0))
            throw new ArgumentException("무기 도감에 양의 무기 ID가 필요합니다.");
        entries = definitions.Select(weapon => new Entry(weapon)).ToDictionary(entry => entry.Id);
        Ordered = entries.Values.OrderBy(entry => entry.Number).ToArray();
        if (Ordered.Any(entry => entry.Number <= 0) || Ordered.Select(entry => entry.Number).Distinct().Count() != entries.Count)
            throw new ArgumentException("도감 번호는 양의 고유 정수여야 합니다.");
        Weapons = definitions.ToDictionary(weapon => weapon.Index);
        foreach (var entry in Ordered)
            if (entry.Weapon.CodexHiddenRoutes?.Any(id => !entries.TryGetValue(id, out var route) || !route.Hidden) == true)
                throw new ArgumentException($"히든 경로 대상이 유효하지 않습니다: {entry.Id}");
    }

    internal Entry Find(int id) => entries.TryGetValue(id, out var entry) ? entry : null;
}

internal sealed class WeaponCollectionConfig
{
    internal sealed class Milestone
    {
        [JsonProperty(Required = Required.Always)] public int Id;
        [JsonProperty(Required = Required.Always)] public int RequiredScore;
        [JsonProperty(Required = Required.Always)] public int TraitPoints;
    }

    private readonly Dictionary<CodexRarity, int> scores;
    internal IReadOnlyList<Milestone> Milestones { get; }

    private WeaponCollectionConfig(Dictionary<CodexRarity, int> scores, Milestone[] milestones)
    {
        this.scores = scores;
        Milestones = milestones;
    }

    internal int Score(CodexRarity rarity) => scores[rarity];

    internal static WeaponCollectionConfig Parse(string json)
    {
        var root = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (root["SchemaVersion"]?.Type != JTokenType.Integer || (long)root["SchemaVersion"] != 1 ||
            root["RarityScores"] is not JObject rarityScores || root["Milestones"] is not JArray rows)
            throw new JsonSerializationException("무기 수집 보상 설정 형식이 유효하지 않습니다.");
        var keys = (CodexRarity[])Enum.GetValues(typeof(CodexRarity));
        if (rarityScores.Count != keys.Length || keys.Any(key => rarityScores[key.ToString()]?.Type != JTokenType.Integer))
            throw new JsonSerializationException("모든 희귀도의 정수 수집 점수가 필요합니다.");
        var scores = keys.ToDictionary(key => key, key => (int)rarityScores[key.ToString()]);
        if (scores.Values.Any(score => score < 0) || scores[CodexRarity.Hidden] != 0)
            throw new JsonSerializationException("희귀도 점수가 유효하지 않습니다.");
        var milestones = new List<Milestone>();
        var ids = new HashSet<int>();
        int previous = 0;
        long total = 0;
        foreach (var row in rows)
        {
            if (row is not JObject || new[] { "Id", "RequiredScore", "TraitPoints" }.Any(key => row[key]?.Type != JTokenType.Integer))
                throw new JsonSerializationException("마일스톤 필드는 정수여야 합니다.");
            var milestone = row.ToObject<Milestone>();
            if (milestone.Id <= 0 || !ids.Add(milestone.Id) || milestone.RequiredScore <= previous || milestone.TraitPoints <= 0)
                throw new JsonSerializationException("마일스톤 ID, 요구 점수 또는 지급량이 유효하지 않습니다.");
            total += milestone.TraitPoints;
            if (total > int.MaxValue)
                throw new JsonSerializationException("마일스톤 보상 합계가 저장 가능한 범위를 넘었습니다.");
            previous = milestone.RequiredScore;
            milestones.Add(milestone);
        }
        return new WeaponCollectionConfig(scores, milestones.ToArray());
    }
}
