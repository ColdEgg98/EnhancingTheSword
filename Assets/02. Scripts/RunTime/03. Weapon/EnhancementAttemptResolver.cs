using System;
using Traits;

internal readonly struct EnhancementAttemptResult
{
    public readonly EnhancementFailureOutcome? Failure;
    public readonly bool Cancelled, Regenerated, Protected, SavedByStacks;

    public EnhancementAttemptResult(EnhancementFailureOutcome? failure, bool cancelled = false,
        bool regenerated = false, bool protectedByPotion = false, bool savedByStacks = false)
    {
        Failure = failure;
        Cancelled = cancelled;
        Regenerated = regenerated;
        Protected = protectedByPotion;
        SavedByStacks = savedByStacks;
    }
}

internal static class EnhancementAttemptResolver
{
    internal static double WarningChance(int rank) => rank > 0 ? 0.08 : 0;
    internal static double RegenerationChance(bool bound, int rank) => bound ? 0.05 * rank : 0;
    internal static int RegeneratedIndex(int index, int rank) => Math.Max(1, index - (3 - rank));
    private const int DestructionProtectionCost = 3;

    internal static bool SavesDestruction(bool bound, int stacks) => bound && stacks >= DestructionProtectionCost;
    internal static bool SavesDowngrade(bool bound, int stacks) => bound && stacks > 0;

    // Each branch consumes its own roll only when the previous protection left destruction pending.
    public static EnhancementAttemptResult Protect(EnhancementFailureOutcome? rolled, bool potion,
        bool bound, SoulWeaponState soul, int warningRank, int willRank, Func<double> roll)
    {
        if (rolled == EnhancementFailureOutcome.Destroy)
        {
            if (potion)
            {
                ConsumeOne(bound, soul);
                return new(null, protectedByPotion: true);
            }
            if (warningRank > 0 && roll() < WarningChance(warningRank)) return new(null, cancelled: true);
            if (bound && willRank > 0 && roll() < RegenerationChance(bound, willRank))
            {
                ConsumeOne(true, soul);
                return new(willRank == 3 ? EnhancementFailureOutcome.Maintain : EnhancementFailureOutcome.Downgrade, regenerated: true);
            }
            if (SavesDestruction(bound, soul?.protection ?? 0))
            {
                soul.protection = 0;
                return new(EnhancementFailureOutcome.Downgrade, savedByStacks: true);
            }
        }
        if (rolled == EnhancementFailureOutcome.Downgrade && SavesDowngrade(bound, soul?.protection ?? 0))
        {
            soul.protection = Math.Max(0, soul.protection - DestructionProtectionCost);
            return new(EnhancementFailureOutcome.Maintain, savedByStacks: true);
        }
        ConsumeOne(bound, soul);
        return new(rolled);
    }

    private static void ConsumeOne(bool bound, SoulWeaponState soul)
    {
        if (bound && soul.protection > 0) soul.protection--;
    }
}
