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
        float miniGameBonus, TraitEffects effects, double runtimeBonus = 0, bool awakened = false, bool bound = false, bool echo = false)
    {
        float baseChance = weapon.Probability;
        float bonus = focus ? chanceBonus + baseChance * 0.1f : chanceBonus;
        float legacy = (baseChance + baseChance * miniGameBonus) + bonus;
        if (awakened || effects.GuaranteedRarity.HasValue && EnhancementFailureRules.Supports(weapon.Rarity) &&
            (int)weapon.Rarity <= effects.GuaranteedRarity.Value)
            return new EnhancementOdds(100, 0, 0, legacy, true, false);

        var weights = EnhancementFailureRules.Supports(weapon.Rarity)
            ? EnhancementFailureRules.GetWeights(weapon.Rarity) : (Maintain: 0, Downgrade: 0);
        double baseSuccess = Math.Clamp((double)legacy, 0d, 100d);
        double failure = 100d - baseSuccess;
        double baseDestruction = failure * (100 - weights.Maintain - weights.Downgrade) / 100d;
        double rarityBonus = weapon.Rarity <= ERarity.언커먼 ? effects.Sum(TraitEffectKind.LowRaritySuccessPoints) :
            weapon.Rarity >= ERarity.유니크 ? effects.HighRaritySuccessPoints : 0;
        double successPoints = effects.SuccessPoints + runtimeBonus + rarityBonus +
            Math.Max(0, baseChance) * effects.Sum(TraitEffectKind.BaseSuccessRatio);
        double success = Math.Clamp(legacy + successPoints, 0d, 100d);
        double destroyPoints = effects.DestructionPoints;
        double soulReduction = -effects.Sum(TraitEffectKind.SoulBlessing) + (echo ? 3 : 0);
        double destruction = Math.Clamp(baseDestruction + destroyPoints, 0d, 100d - success);
        int survivingWeight = weights.Maintain + weights.Downgrade;
        double downgrade = survivingWeight == 0 ? 0 : (100d - success - destruction) * weights.Downgrade / survivingWeight;
        destruction = Math.Max(0, destruction - soulReduction);
        double bond = effects.Sum(TraitEffectKind.SoulBond);
        double reduction = effects.Sum(TraitEffectKind.SoulDowngradeReduction) + 2 * bond + (bound && bond > 0 ? 1 : 0);
        downgrade = Math.Max(0, downgrade - reduction);
        bool useLegacy = successPoints == 0 && destroyPoints == 0 && reduction == 0 && soulReduction == 0;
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
