using System.Collections.Generic;

public enum EnhancementFailureOutcome
{
    Maintain,
    Downgrade,
    Destroy
}

public static class EnhancementFailureRules
{
    private const int RollCount = 100;

    private static readonly Dictionary<ERarity, (int Maintain, int Downgrade)> Weights = new()
    {
        { ERarity.커먼, (40, 20) },
        { ERarity.언커먼, (35, 20) },
        { ERarity.레어, (30, 20) },
        { ERarity.유니크, (25, 20) },
        { ERarity.크로니클, (20, 15) },
        { ERarity.신화, (15, 10) },
        { ERarity.마스터, (10, 5) }
    };

    public static bool Supports(ERarity rarity) => Weights.ContainsKey(rarity);

    public static (int Maintain, int Downgrade) GetWeights(ERarity rarity) => Weights[rarity];

    public static EnhancementFailureOutcome Resolve(ERarity rarity, int roll)
    {
        if (roll < 0 || roll >= RollCount)
            throw new System.ArgumentOutOfRangeException(nameof(roll));

        var weights = Weights[rarity];
        if (roll < weights.Maintain)
            return EnhancementFailureOutcome.Maintain;
        if (roll < weights.Maintain + weights.Downgrade)
            return EnhancementFailureOutcome.Downgrade;

        return EnhancementFailureOutcome.Destroy;
    }
}
