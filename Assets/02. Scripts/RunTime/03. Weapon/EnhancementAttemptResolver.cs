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
            if (warningRank > 0 && roll() < 0.08) return new(null, cancelled: true);
            if (bound && willRank > 0 && roll() < 0.05 * willRank)
            {
                ConsumeOne(true, soul);
                return new(willRank == 3 ? EnhancementFailureOutcome.Maintain : EnhancementFailureOutcome.Downgrade, regenerated: true);
            }
            if (bound && soul.protection >= 3)
            {
                soul.protection = 0;
                return new(EnhancementFailureOutcome.Downgrade, savedByStacks: true);
            }
        }
        if (bound && soul.protection > 0 && rolled == EnhancementFailureOutcome.Downgrade)
        {
            soul.protection = Math.Max(0, soul.protection - 3);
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
