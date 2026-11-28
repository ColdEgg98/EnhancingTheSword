using System;
using System.Reflection;
using NUnit.Framework;
using Traits;

public class TraitOutcomeTests : TraitGameFixture
{
    private object Protect(string rolled, bool potion, SoulWeaponState soul, int warning, int will, double sample)
    {
        var outcomeType = Type("EnhancementFailureOutcome");
        return Type("EnhancementAttemptResolver").GetMethod("Protect", BindingFlags.Public | BindingFlags.Static)
            .Invoke(null, new object[] { Enum.Parse(outcomeType, rolled), potion, soul != null, soul,
                warning, will, (Func<double>)(() => sample) });
    }

    [Test]
    public void PotionPrecedesWarningAndWill()
    {
        var soul = new SoulWeaponState { protection = 6 };
        var result = Protect("Destroy", true, soul, 1, 3, 0);
        Assert.That(Field(result, "Protected"), Is.True);
        Assert.That(Field(result, "Regenerated"), Is.False);
        Assert.That(Field(result, "Cancelled"), Is.False);
        Assert.That(soul.protection, Is.EqualTo(5));
    }

    [TestCase(1, "Destroy", 0)]
    [TestCase(2, "Destroy", 1)]
    [TestCase(3, "Downgrade", 0)]
    [TestCase(9, "Downgrade", 0)]
    public void DestructionUsesStackCountBeforeAttempt(int stacks, string final, int remaining)
    {
        var soul = new SoulWeaponState { protection = stacks };
        var result = Protect("Destroy", false, soul, 0, 0, 1);
        Assert.That(Field(result, "Failure").ToString(), Is.EqualTo(final));
        Assert.That(soul.protection, Is.EqualTo(remaining));
    }

    [Test]
    public void RegisteredSoulCatalogHasTwoRoutesAndOnlyPlannedLocks()
    {
        var catalog = UnityEngine.Resources.Load<UnityEngine.TextAsset>("Data/TraitCatalog");
        var loader = new UnityEngine.GameObject("catalog test");
        loader.SetActive(false);
        try
        {
            var type = Type("LoadingHandler");
            var component = loader.AddComponent(type);
            type.GetMethod("LoadTraits", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(component, new object[] { catalog.text });
            var definitions = (TraitCatalog)Field(component, "traitCatalog");
            var items = System.Linq.Enumerable.ToList(definitions.Definitions);
            Assert.That(items.Count, Is.EqualTo(25));
            Assert.That(definitions.ResetCostPerPoint, Is.EqualTo(10000));
            Assert.That(items.FindAll(x => !string.IsNullOrEmpty(x.PendingReason)).Count, Is.EqualTo(2));
        }
        finally { UnityEngine.Object.DestroyImmediate(loader); }
    }
}
