using System;
using System.Collections.Generic;
using NUnit.Framework;
using Traits;

public class TraitRulesTests
{
    private static TraitCatalog Catalog() => new(new[]
    {
        new TraitDefinition { Id = "base", Name = "정밀 공정", Category = "강화", MaxRank = 3 },
        new TraitDefinition { Id = "spare", Category = "경제", MaxRank = 3 },
        new TraitDefinition { Id = "locked", Category = "강화", MaxRank = 2, RequiredSpentPoints = 5,
            PrerequisiteIds = new List<string> { "base" } },
        new TraitDefinition { Id = "dependent", Category = "경제", MaxRank = 1, RequiredSpentPoints = 5,
            PrerequisiteIds = new List<string> { "base" } }
    }, 100);

    private static TraitProgress Progress(int earned, Dictionary<string, int> ranks = null) =>
        new(earned, ranks ?? new Dictionary<string, int>(), Array.Empty<string>());

    [Test]
    public void EligibilityUsesPointsAlreadyInvestedAcrossCategories()
    {
        var progress = Progress(9);
        var session = new TraitEditSession(Catalog(), progress);
        for (int i = 0; i < 3; i++)
            Assert.That(session.TryInvest("base", progress), Is.True);
        Assert.That(session.TryInvest("base", progress), Is.False);
        Assert.That(session.TryInvest("spare", progress), Is.True);
        Assert.That(session.TryInvest("locked", progress), Is.False);
        Assert.That(session.TryInvest("spare", progress), Is.True);
        Assert.That(session.TryInvest("locked", progress), Is.True);
        Assert.That(session.Rank("locked"), Is.EqualTo(1));
        Assert.That(session.Spent, Is.EqualTo(6));
        Assert.That(session.Available(progress), Is.EqualTo(3));
        Assert.That(progress.Spent, Is.Zero);
    }

    [Test]
    public void ReturningPrerequisiteReportsEveryBlockedInvestment()
    {
        var progress = Progress(9);
        var session = new TraitEditSession(Catalog(), progress);
        for (int i = 0; i < 3; i++)
            session.TryInvest("base", progress);
        session.TryInvest("spare", progress);
        session.TryInvest("spare", progress);
        session.TryInvest("locked", progress);
        session.TryInvest("dependent", progress);

        Assert.That(session.TryReturn("base", out var blocked), Is.False);
        Assert.That(blocked, Is.EquivalentTo(new[] { "locked", "dependent" }));
        Assert.That(session.Rank("base"), Is.EqualTo(3));
        Assert.That(session.Spent, Is.EqualTo(7));
    }

    [Test]
    public void AwardDuringEditingUpdatesBudgetWithoutChangingMinimumRank()
    {
        var baseline = Progress(1, new() { { "base", 1 } });
        var session = new TraitEditSession(Catalog(), baseline);
        Assert.That(session.TryInvest("base", baseline), Is.False);
        var awarded = baseline.WithAchievement("achievement", 2);
        Assert.That(awarded.WithAchievement("achievement", 100), Is.SameAs(awarded));
        Assert.That(session.TryInvest("base", awarded), Is.True);
        Assert.That(session.TryReturn("base", out _), Is.True);
        Assert.That(session.TryReturn("base", out _), Is.False);
        Assert.That(session.Available(awarded), Is.EqualTo(2));
        Assert.That(session.IsDirty, Is.False);
    }

    [Test]
    public void ResetCostsUseConfirmedPointsAndRepeatedResetClearsCurrentDraft()
    {
        var progress = Progress(7, new() { { "base", 2 } });
        var session = new TraitEditSession(Catalog(), progress);
        Assert.That(session.TryInvest("spare", progress), Is.True);
        Assert.That(session.TryGetResetCost(out long quote), Is.True);
        Assert.That(quote, Is.EqualTo(200));
        Assert.That(session.BeginReset(), Is.True);
        Assert.That(session.TryInvest("spare", progress), Is.True);
        Assert.That(session.BeginReset(), Is.True);
        Assert.That(session.Available(progress), Is.EqualTo(7));
        Assert.That(session.TryPrepare(progress, out var saved, out long cost), Is.True);
        Assert.That(cost, Is.EqualTo(200));
        Assert.That(saved.Available, Is.EqualTo(progress.Earned));
        session.TryInvest("base", progress);
        session.TryInvest("base", progress);
        Assert.That(session.TryPrepare(progress, out _, out cost), Is.True);
        Assert.That(session.IsDirty, Is.True);
        Assert.That(cost, Is.EqualTo(200));
    }

    [Test]
    public void CatalogAndStoredRanksRejectUnknownsAndPrerequisiteCycles()
    {
        Assert.That(TraitEditSession.FindInvalidInvestments(Catalog(), new Dictionary<string, int> { { "missing", 1 } }),
            Is.EquivalentTo(new[] { "missing" }));
        var first = new TraitDefinition { Id = "a", Category = "test", MaxRank = 1, PrerequisiteIds = new() { "b" } };
        var second = new TraitDefinition { Id = "b", Category = "test", MaxRank = 1, PrerequisiteIds = new() { "a" } };
        Assert.Throws<ArgumentException>(() => new TraitCatalog(new[] { first, second }, 1));
        Assert.Throws<ArgumentException>(() => new TraitCatalog(new[] { first }, 1));
        Assert.Throws<ArgumentException>(() => new TraitCatalog(new[] { first, first }, 1));
        Assert.Throws<ArgumentException>(() => Progress(0, new() { { "base", 1 } }));
    }

    [Test]
    public void DraftValidationFailureAndDiscardPreserveConfirmedEffects()
    {
        var trait = new TraitDefinition { Id = "base", Name = "기존", Category = "강화", MaxRank = 2,
            Effects = new() { new TraitEffect { Kind = TraitEffectKind.SuccessPoints, Amount = 5 } } };
        var catalog = new TraitCatalog(new[] { trait }, 100);
        var progress = Progress(2, new() { { "base", 1 } });
        var session = new TraitEditSession(catalog, progress);
        Assert.That(session.TryInvest("base", progress), Is.True);
        Assert.That(TraitEffects.Calculate(catalog, progress).SuccessPoints, Is.EqualTo(5));
        var reducedBudget = Progress(1, new() { { "base", 1 } });
        Assert.That(session.TryPrepare(reducedBudget, out var unchanged, out _), Is.False);
        Assert.That(unchanged, Is.SameAs(reducedBudget));
        Assert.That(session.Rank("base"), Is.EqualTo(2));
        trait.Name = "변경";
        trait.Category = "영혼";
        var reopened = new TraitEditSession(new TraitCatalog(new[] { trait }, 100), progress);
        Assert.That(reopened.Rank("base"), Is.EqualTo(1));
        Assert.That(reopened.Available(progress), Is.EqualTo(1));
        Assert.That(reopened.TryInvest("base", progress), Is.True);
    }

    [Test]
    public void CatalogRejectsInvalidRanksAndEffects()
    {
        var trait = new TraitDefinition { Id = "a", Category = "강화", MaxRank = 0 };
        Assert.Throws<ArgumentException>(() => new TraitCatalog(new[] { trait }, 1));
        trait.MaxRank = 1;
        trait.Effects.Add(new TraitEffect { Kind = (TraitEffectKind)999, Amount = 1 });
        Assert.Throws<ArgumentException>(() => new TraitCatalog(new[] { trait }, 1));
        trait.Effects[0].Kind = TraitEffectKind.SuccessPoints;
        trait.Effects[0].Amount = double.NaN;
        Assert.Throws<ArgumentException>(() => new TraitCatalog(new[] { trait }, 1));
    }

    [Test]
    public void LockedPrerequisiteExplainsAndRejectsInvestment()
    {
        var catalog = Catalog();
        var progress = Progress(9, new() { { "base", 2 }, { "spare", 3 } });
        var session = new TraitEditSession(catalog, progress);
        Assert.That(catalog.TryGet("locked", out var node), Is.True);
        Assert.That(session.UnmetRequirements(node), Is.Not.Empty);
        Assert.That(session.TryInvest(node.Id, progress), Is.False);
    }
}
