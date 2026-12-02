using System;
using System.Collections.Generic;
using System.Linq;

[Serializable]
public sealed class WeaponBoxDefinition
{
    [Newtonsoft.Json.JsonProperty(Required = Newtonsoft.Json.Required.Always)]
    public ERarity MinRarity { get; set; }
    [Newtonsoft.Json.JsonProperty(Required = Newtonsoft.Json.Required.Always)]
    public ERarity MaxRarity { get; set; }
    public ERarity? FixedRarity { get; set; }
    public double? FixedProbability { get; set; }
    public Dictionary<ERarity, double> OverrideWeights { get; set; }
}

internal sealed class WeaponBoxPool
{
    private sealed class Group
    {
        internal Weapon[] Weapons;
        internal double Weight;
        internal double Probability;
    }

    private readonly Group[] groups;

    internal WeaponBoxPool(WeaponBoxDefinition definition, IEnumerable<Weapon> weapons,
        IReadOnlyDictionary<ERarity, double> defaults)
    {
        if (definition == null || !ValidRarity(definition.MinRarity) || !ValidRarity(definition.MaxRarity) ||
            definition.MinRarity > definition.MaxRarity)
            throw new ArgumentException("상자 등급 범위가 유효하지 않습니다.");

        var target = definition.FixedRarity;
        double fixedProbability = definition.FixedProbability ?? 0;
        if (target.HasValue != definition.FixedProbability.HasValue ||
            !(fixedProbability >= 0 && fixedProbability <= 1) ||
            target.HasValue && (!ValidRarity(target.Value) || target < definition.MinRarity || target > definition.MaxRarity))
            throw new ArgumentException("상자 고정 확률이 유효하지 않습니다.");

        ValidateWeights(defaults);
        ValidateWeights(definition.OverrideWeights);

        var candidates = weapons.Where(weapon => weapon != null && ValidRarity(weapon.Rarity) &&
                weapon.Rarity >= definition.MinRarity && weapon.Rarity <= definition.MaxRarity)
            .GroupBy(weapon => weapon.Rarity)
            .ToDictionary(group => group.Key, group => new Group { Weapons = group.OrderBy(weapon => weapon.Index).ToArray() });

        if (candidates.Count == 0 || fixedProbability > 0 && !candidates.ContainsKey(target.Value))
            throw new ArgumentException("획득 가능한 무기가 없습니다.");

        double remainder = 1 - fixedProbability;
        if (remainder > 0)
        {
            var remaining = candidates.Where(pair => pair.Key != target).ToArray();
            foreach (var (rarity, group) in remaining)
            {
                if (definition.MaxRarity <= ERarity.레어) group.Weight = group.Weapons.Length;
                else if (definition.OverrideWeights?.TryGetValue(rarity, out double weight) == true ||
                         defaults?.TryGetValue(rarity, out weight) == true) group.Weight = weight;
                else throw new ArgumentException($"상자에 {rarity} 가중치가 필요합니다.");
            }

            double scale = remaining.Select(pair => pair.Value.Weight).DefaultIfEmpty().Max();
            if (scale <= 0) throw new ArgumentException("잔여 확률을 분배할 등급이 없습니다.");
            double total = remaining.Sum(pair => pair.Value.Weight / scale);
            foreach (var pair in remaining)
                pair.Value.Probability = (pair.Value.Weight / scale) / total * remainder;
        }
        if (target.HasValue && candidates.TryGetValue(target.Value, out var fixedGroup))
            fixedGroup.Probability = fixedProbability;

        groups = candidates.OrderBy(pair => pair.Key).Select(pair => pair.Value)
            .Where(group => group.Probability > 0).ToArray();
    }

    internal double ProbabilityOf(ERarity rarity) =>
        groups.FirstOrDefault(group => group.Weapons[0].Rarity == rarity)?.Probability ?? 0;

    internal Weapon Draw(double rarityRoll, double weaponRoll)
    {
        if (!(rarityRoll >= 0 && rarityRoll < 1) || !(weaponRoll >= 0 && weaponRoll < 1))
            throw new ArgumentOutOfRangeException(nameof(rarityRoll), "난수는 [0, 1) 범위여야 합니다.");

        double upper = 0;
        foreach (var group in groups)
        {
            upper += group.Probability;
            if (rarityRoll < upper) return Select(group, weaponRoll);
        }
        // The final edge can round below 1 when normalized weights are summed.
        return Select(groups[^1], weaponRoll);
    }

    private static Weapon Select(Group group, double roll) =>
        group.Weapons[Math.Min((int)(roll * group.Weapons.Length), group.Weapons.Length - 1)];

    private static bool ValidRarity(ERarity rarity) => Enum.IsDefined(typeof(ERarity), rarity);

    private static void ValidateWeights(IReadOnlyDictionary<ERarity, double> weights)
    {
        if (weights == null) return;
        foreach (var (rarity, weight) in weights)
            if (!ValidRarity(rarity) || !(weight >= 0) || double.IsInfinity(weight))
                throw new ArgumentException("상자 등급 가중치가 유효하지 않습니다.");
    }
}
