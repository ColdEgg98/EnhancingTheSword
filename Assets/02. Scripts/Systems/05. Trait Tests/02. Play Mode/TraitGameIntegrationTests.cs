using System;
using NUnit.Framework;
using Traits;

public class TraitGameIntegrationTests : TraitGameFixture
{
    private object Weapon(double chance, int rarity)
    {
        var weapon = Activator.CreateInstance(Type("Weapon"));
        SetProperty(weapon, "Index", 3);
        SetProperty(weapon, "Probability", (float)chance);
        SetProperty(weapon, "WeaponPrice", 1000L);
        SetProperty(weapon, "EnhancingPrice", 1000L);
        SetProperty(weapon, "Rarity", Enum.ToObject(Type("ERarity"), rarity));
        SetProperty(Field(Game, "currentWeapon"), "Value", weapon);
        return weapon;
    }

    [Test]
    public void ConfirmedModifiersFeedRuntimePricesAndActualRarityWeights()
    {
        LoadAndFund();
        var weapon = Weapon(30, 0);
        var baseline = Call(Game, "GetEnhancementOdds", weapon, 0f);
        Assert.That(Field(baseline, "UseLegacyRoll"), Is.EqualTo(true));
        Assert.That(Field(baseline, "Destruction"), Is.EqualTo(28d));
        var edit = Edit();
        edit.TryInvest("precision", Progress);
        edit.TryInvest("safe", Progress);
        edit.TryInvest("cost", Progress);
        edit.TryInvest("sell", Progress);
        Assert.That(Call(Game, "GetEnhancingPrice"), Is.EqualTo(1000L));
        Assert.That(Call(Game, "GetSalePrice", weapon), Is.EqualTo(1000L));
        Assert.That(Apply(edit), Is.True);
        Assert.That(Call(Game, "GetEnhancingPrice"), Is.EqualTo(900L));
        Assert.That(Call(Game, "GetSalePrice", weapon), Is.EqualTo(1100L));
        Assert.That(Property(weapon, "WeaponPrice"), Is.EqualTo(1000L));

        var odds = Call(Game, "GetEnhancementOdds", weapon, 0f);
        Assert.That(Field(odds, "Success"), Is.EqualTo(35d));
        Assert.That(Field(odds, "Destruction"), Is.EqualTo(18d));
        Assert.That(Call(odds, "Resolve", 0d, true), Is.Null);
        Assert.That(Call(odds, "Resolve", 40d, true).ToString(), Is.EqualTo("Destroy"));
        Assert.That(Call(odds, "Resolve", 54d, true).ToString(), Is.EqualTo("Downgrade"));
        Assert.That(Call(odds, "Resolve", 99d, true).ToString(), Is.EqualTo("Maintain"));
    }

    [Test]
    public void GuaranteedEffectUsesActualRarityAndHonorsPrerequisites()
    {
        LoadAndFund();
        var edit = Edit();
        Assert.That(edit.TryInvest("guarantee", Progress), Is.False);
        for (int i = 0; i < 3; i++) edit.TryInvest("precision", Progress);
        for (int i = 0; i < 2; i++) edit.TryInvest("cost", Progress);
        Assert.That(edit.TryInvest("guarantee", Progress), Is.True);
        Assert.That(Apply(edit), Is.True);

        var targeted = Weapon(30, 1);
        var other = Weapon(30, 2);
        var guaranteed = Call(Game, "GetEnhancementOdds", targeted, -0.05f);
        var ordinary = Call(Game, "GetEnhancementOdds", other, -0.05f);
        Assert.That(Field(guaranteed, "IsGuaranteed"), Is.EqualTo(true));
        Assert.That(Field(guaranteed, "Success"), Is.EqualTo(100d));
        Assert.That(Field(guaranteed, "Destruction"), Is.EqualTo(0d));
        Assert.That(Field(ordinary, "Success"), Is.EqualTo(43.5d));
    }

    [Test]
    public void OverlappingOddsAndMinimumsAreClamped()
    {
        LoadAndFund();
        var weapon = Weapon(99, 0);
        var edit = Edit();
        Assert.That(edit.TryInvest("precision", Progress), Is.True);
        Assert.That(Apply(edit), Is.True);
        var odds = Call(Game, "GetEnhancementOdds", weapon, 0f);
        Assert.That(Field(odds, "Success"), Is.EqualTo(100d));
        Assert.That(Field(odds, "Destruction"), Is.EqualTo(0d));
        Assert.That(Property(odds, "Maintain"), Is.EqualTo(0d));
    }
}
