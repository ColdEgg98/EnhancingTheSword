using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Traits;

public class TraitGameIntegrationTests : TraitGameFixture
{
    [TestCase(-2, 1, 3, 0, false, 1)]
    [TestCase(0, 1, 3, 0, false, 1)]
    [TestCase(1, -1, 3, 0, true, -1)]
    [TestCase(0, 1, 3, 1, true, 2)]
    [TestCase(2, -1, 3, 1, false, 0)]
    [TestCase(-2, 1, 1, 0, true, -1)]
    [TestCase(0, 1, 1, 0, false, -1)]
    [TestCase(-2, 1, 0, -1, false, -1)]
    [TestCase(-2, 1, 1, -1, false, 0)]
    public void WeaponArrowsSkipTheSoulWeapon(int selected, int direction, int count, int soulIndex,
        bool waiting, int expected)
    {
        var data = Activator.CreateInstance(Type("UserData"));
        var weapons = (IList)Field(data, "myWeapons");
        var prototype = Activator.CreateInstance(Type("Weapon"));
        for (int i = 0; i < count; i++)
            weapons.Add(Call(prototype, "CreateOwned", $"weapon-{i}"));
        if (soulIndex >= 0)
            SetField(data, "soulWeapon", new SoulWeaponState { weaponId = $"weapon-{soulIndex}", waiting = waiting });

        var findTarget = Type("LRArrowBehavior").GetMethod("FindTargetIndex", BindingFlags.Static | BindingFlags.NonPublic);
        Assert.That(findTarget.Invoke(null, new[] { data, (object)selected, direction }), Is.EqualTo(expected));
    }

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

    [TestCase(3, true, 3, 1, 3, 70, 0, 0)]
    [TestCase(3, false, 3, 1, 3, 48.104, 21.896, 0)]
    [TestCase(3, false, 0, 1, 2, 30.24, 16.576, 23.184)]
    [TestCase(1, false, 0, 0, 2, 44.8, 0, 25.2)]
    public void DisplayedOutcomesUseProtectionOrderAndSumToOneHundred(int index, bool potion, int stacks,
        int warning, int will, double maintain, double downgrade, double destruction)
    {
        LoadAndFund();
        var weapon = Weapon(30, 0);
        var odds = Call(Game, "GetEnhancementOdds", weapon, 0f);
        const BindingFlags members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        var chancesType = Type("EnhancementResultChances");
        var chances = Activator.CreateInstance(chancesType, members, null,
            new[] { odds, (object)index, potion, true, stacks, warning, will }, null);
        var item = chancesType.GetProperty("Item", members);
        double Chance(int column) => (double)item.GetValue(chances, new object[] { column });
        Assert.That(Chance(0), Is.EqualTo(30d));
        Assert.That(Chance(1), Is.EqualTo(maintain).Within(1e-8));
        Assert.That(Chance(2), Is.EqualTo(downgrade).Within(1e-8));
        Assert.That(Chance(3), Is.EqualTo(destruction).Within(1e-8));
        Assert.That(Chance(0) + Chance(1) + Chance(2) + Chance(3), Is.EqualTo(100d).Within(1e-8));
    }
}
