using System;
using Traits;

public readonly struct EnhancementOdds
{
    public readonly double Success;
    public readonly double Destruction;
    public readonly double Downgrade;
    public double Maintain => Math.Max(0, 100d - Success - Destruction - Downgrade);

    private readonly float legacySuccess;
    public readonly bool IsGuaranteed;
    public readonly bool UseLegacyRoll;

    private EnhancementOdds(double success, double destruction, double downgrade, float legacy,
        bool guaranteed, bool useLegacy)
    {
        Success = success;
        Destruction = destruction;
        Downgrade = downgrade;
        legacySuccess = legacy;
        IsGuaranteed = guaranteed;
        UseLegacyRoll = useLegacy;
    }

    public static EnhancementOdds Calculate(Weapon weapon, float chanceBonus, bool focus,
        float miniGameBonus, TraitEffects effects)
    {
        float baseChance = weapon.Probability;
        float bonus = focus ? chanceBonus + baseChance * 0.1f : chanceBonus;
        float legacy = (baseChance + baseChance * miniGameBonus) + bonus;
        if (effects.GuaranteedRarity.HasValue && EnhancementFailureRules.Supports(weapon.Rarity) &&
            (int)weapon.Rarity <= effects.GuaranteedRarity.Value)
            return new EnhancementOdds(100, 0, 0, legacy, true, false);

        var weights = EnhancementFailureRules.Supports(weapon.Rarity)
            ? EnhancementFailureRules.GetWeights(weapon.Rarity) : (Maintain: 0, Downgrade: 0);
        double baseSuccess = Math.Clamp((double)legacy, 0d, 100d);
        double failure = 100d - baseSuccess;
        double baseDestruction = failure * (100 - weights.Maintain - weights.Downgrade) / 100d;
        double success = Math.Clamp(legacy + effects.SuccessPoints, 0d, 100d);
        double destruction = Math.Clamp(baseDestruction + effects.DestructionPoints, 0d, 100d - success);
        int survivingWeight = weights.Maintain + weights.Downgrade;
        double downgrade = survivingWeight == 0 ? 0 : (100d - success - destruction) * weights.Downgrade / survivingWeight;
        bool useLegacy = effects.SuccessPoints == 0d && effects.DestructionPoints == 0d;
        return new EnhancementOdds(success, destruction, downgrade, legacy, false, useLegacy);
    }

    public bool LegacySuccess(float roll) => roll <= legacySuccess;

    public EnhancementFailureOutcome? Resolve(double roll, bool canDowngrade)
    {
        if (IsGuaranteed || Success >= 100 || roll < Success)
            return null;
        if (Destruction >= 100 || roll < Success + Destruction)
            return EnhancementFailureOutcome.Destroy;
        if (canDowngrade && roll < Success + Destruction + Downgrade)
            return EnhancementFailureOutcome.Downgrade;
        return EnhancementFailureOutcome.Maintain;
    }
}
