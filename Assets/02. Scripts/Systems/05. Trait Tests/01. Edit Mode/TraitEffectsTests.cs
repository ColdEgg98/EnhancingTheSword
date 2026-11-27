using System.Collections.Generic;
using NUnit.Framework;
using Traits;

public class TraitEffectsTests
{
    [Test]
    public void EffectsAddLinearlyAndUseConfirmedRanksOnly()
    {
        var a = new TraitDefinition { Id = "a", Category = "test", MaxRank = 2,
            Effects = new() { new TraitEffect { Kind = TraitEffectKind.EnhancementCostRatio, Amount = -0.05 },
                new TraitEffect { Kind = TraitEffectKind.SuccessPoints, Amount = 5 },
                new TraitEffect { Kind = TraitEffectKind.DestructionPoints, Amount = 2 } } };
        var b = new TraitDefinition { Id = "b", Category = "test", MaxRank = 1,
            Effects = new() { new TraitEffect { Kind = TraitEffectKind.EnhancementCostRatio, Amount = -0.05 },
                new TraitEffect { Kind = TraitEffectKind.SuccessPoints, Amount = -3 },
                new TraitEffect { Kind = TraitEffectKind.SalePriceRatio, Amount = 0.1 } } };
        var catalog = new TraitCatalog(new[] { a, b }, null);
        var confirmed = new TraitProgress(4, new Dictionary<string, int> { { "a", 2 }, { "b", 1 } },
            new[] { "award" });
        var session = new TraitEditSession(catalog, confirmed);
        var effects = TraitEffects.Calculate(catalog, confirmed);
        Assert.That(effects.SuccessPoints, Is.EqualTo(7));
        Assert.That(effects.DestructionPoints, Is.EqualTo(4));
        Assert.That(TraitEffects.AdjustPrice(1000, effects.EnhancementCostRatio, 1), Is.EqualTo(850));
        Assert.That(TraitEffects.AdjustPrice(1000, effects.SalePriceRatio, 0), Is.EqualTo(1100));
        Assert.That(session.IsDirty, Is.False);
        Assert.That(TraitEffects.Calculate(catalog, confirmed).SuccessPoints, Is.EqualTo(7));
    }

    [TestCase(45, -1.2, 1, 1)]
    [TestCase(45, -1.2, 0, 0)]
    [TestCase(45, 0.15, 0, 51)]
    [TestCase(0, 0, 1, 0)]
    public void AdjustedPriceUsesTruncationAndMinimum(long price, double ratio, long minimum, long result)
    {
        Assert.That(TraitEffects.AdjustPrice(price, ratio, minimum), Is.EqualTo(result));
    }
}
