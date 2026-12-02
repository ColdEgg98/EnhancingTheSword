using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

public class WeaponBoxPoolTests
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static Assembly Game => AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "Assembly-CSharp");
    private static Type Type(string name) => Game.GetType(name, true);
    private static object Rarity(int value) => Enum.ToObject(Type("ERarity"), value);
    private static object Get(object value, string name) => value.GetType().GetProperty(name, Instance).GetValue(value);
    private static void Set(object value, string name, object field) => value.GetType().GetProperty(name, Instance).SetValue(value, field);

    private static IDictionary Weights(params double[] values)
    {
        var weights = (IDictionary)Activator.CreateInstance(typeof(System.Collections.Generic.Dictionary<,>)
            .MakeGenericType(Type("ERarity"), typeof(double)));
        for (int i = 0; i < values.Length; i++) weights.Add(Rarity(i), values[i]);
        return weights;
    }

    private static object Parse(string path, Type type)
    {
        var json = AppDomain.CurrentDomain.GetAssemblies().Single(a => a.GetName().Name == "Newtonsoft.Json")
            .GetType("Newtonsoft.Json.JsonConvert", true);
        return json.GetMethod("DeserializeObject", new[] { typeof(string), typeof(Type) })
            .Invoke(null, new object[] { Resources.Load<TextAsset>(path).text, type });
    }

    private static IList Weapons() => (IList)GetField(Parse("Data/WeaponsData",
        Type("DataWrapper`1").MakeGenericType(Type("Weapon"))), "items");

    private static object GetField(object value, string name) => value.GetType().GetField(name, Instance).GetValue(value);

    private static object Definition(int min, int max, int? fixedRarity = null, double? probability = null)
    {
        var definition = Activator.CreateInstance(Type("WeaponBoxDefinition"));
        Set(definition, "MinRarity", Rarity(min));
        Set(definition, "MaxRarity", Rarity(max));
        if (fixedRarity.HasValue) Set(definition, "FixedRarity", Rarity(fixedRarity.Value));
        Set(definition, "FixedProbability", probability);
        return definition;
    }

    private static object Pool(object definition, object weights = null, IList weapons = null) =>
        Activator.CreateInstance(Type("WeaponBoxPool"), Instance, null, new[] { definition, weapons ?? Weapons(), weights }, null);

    private static double Chance(object pool, int rarity) =>
        (double)pool.GetType().GetMethod("ProbabilityOf", Instance).Invoke(pool, new[] { Rarity(rarity) });

    private static int Draw(object pool, double rarityRoll, double weaponRoll) =>
        (int)Get(pool.GetType().GetMethod("Draw", Instance).Invoke(pool, new object[] { rarityRoll, weaponRoll }), "Index");

    [Test]
    public void PublishedBoxUsesTheBakedRosterAndNoDraftWeights()
    {
        var catalog = Parse("Data/WeaponRandomBoxes", Type("WeaponBoxCatalogData"));
        var item = ((IEnumerable)Get(catalog, "Items")).Cast<object>()
            .Single(box => Equals(Get(box, "AddressID"), Get(catalog, "DailyItemId")));
        Assert.That(Get(item, "AddressID"), Is.EqualTo(Get(catalog, "DailyItemId")));
        Assert.That(Get(item, "ItemName"), Is.EqualTo("커먼~레어 무기 랜덤 박스"));
        Assert.That(Get(item, "Description"), Does.Contain("커먼~레어"));
        Assert.That(Get(catalog, "DefaultWeights"), Is.Null);
        var pool = Pool(Get(item, "WeaponBox"));
        AssertUniform(pool, 1, 10);
        Assert.That(Chance(pool, 3), Is.Zero);
    }

    [TestCase("WeaponBox.CommonUnique", "UniqueBox", 0, 3, 110, 30, 30, 40, 10, 0)]
    [TestCase("WeaponBox.RareChronicle", "ChronicleBox", 2, 4, 55, 0, 0, 40, 10, 5)]
    public void RegisteredUpperTierBoxesUseTheirOwnWeights(
        string id, string sprite, int minimum, int maximum, double total,
        double common, double uncommon, double rare, double unique, double chronicle)
    {
        var catalog = Parse("Data/WeaponRandomBoxes", Type("WeaponBoxCatalogData"));
        var item = ((IEnumerable)Get(catalog, "Items")).Cast<object>()
            .Single(box => Equals(Get(box, "AddressID"), id));
        Assert.That(Get(item, "SpriteAddress"), Is.EqualTo(sprite));
        var pool = Pool(Get(item, "WeaponBox"));
        var weights = new[] { common, uncommon, rare, unique, chronicle, 0d, 0d };
        for (int grade = 0; grade < weights.Length; grade++)
            Assert.That(Chance(pool, grade), Is.EqualTo(weights[grade] / total).Within(1e-12));

        var definitions = Weapons().Cast<object>().ToDictionary(w => (int)Get(w, "Index"));
        Assert.That(Get(definitions[Draw(pool, 0, 0)], "Rarity"), Is.EqualTo(Rarity(minimum)));
        Assert.That(Get(definitions[Draw(pool, 0.999999, 0.999999)], "Rarity"), Is.EqualTo(Rarity(maximum)));
    }

    [TestCase(0, 0, 1, 3)]
    [TestCase(0, 1, 1, 6)]
    [TestCase(0, 2, 1, 10)]
    [TestCase(1, 2, 4, 7)]
    public void LowTierBoxesAreUniformOverWeapons(int min, int max, int first, int count)
    {
        AssertUniform(Pool(Definition(min, max), Weights(900, 10, 0, 0)), first, count);
    }

    private static void AssertUniform(object pool, int first, int count)
    {
        var candidates = Weapons().Cast<object>().Where(w =>
            (int)Get(w, "Index") >= first && (int)Get(w, "Index") < first + count).ToArray();
        foreach (var group in candidates.GroupBy(w => Convert.ToInt32(Get(w, "Rarity"))))
            Assert.That(Chance(pool, group.Key) / group.Count(), Is.EqualTo(1d / count).Within(1e-12));
        var drawn = Enumerable.Range(0, 100).SelectMany(i => Enumerable.Range(0, 100)
            .Select(j => Draw(pool, i / 100d, j / 100d))).Distinct().OrderBy(id => id);
        Assert.That(drawn, Is.EqualTo(Enumerable.Range(first, count)));
    }

    [Test]
    public void WeightedAndOverrideUseGradeMassIndependently()
    {
        var defaults = Weights(30, 30, 40, 10);
        var definition = Definition(0, 3);
        var original = Pool(definition, defaults);
        Assert.That(Enumerable.Range(0, 4).Select(r => Chance(original, r)),
            Is.EqualTo(new[] { 3d / 11, 3d / 11, 4d / 11, 1d / 11 }).Within(1e-12));
        Assert.That(Draw(original, 3d / 11, 0), Is.EqualTo(4));
        Assert.That(Draw(original, 0.99, 0.75), Is.EqualTo(14));
        var overrides = Weights();
        overrides.Add(Rarity(3), 100d);
        Set(definition, "OverrideWeights", overrides);
        Assert.That(Chance(Pool(definition, defaults), 3), Is.EqualTo(0.5).Within(1e-12));
        Assert.That(Chance(Pool(Definition(0, 3), defaults), 3), Is.EqualTo(1d / 11).Within(1e-12));
    }

    [Test]
    public void FixedTargetIsExcludedFromTheRemainingMass()
    {
        var pool = Pool(Definition(0, 5, 5, 0.15), Weights(30, 30, 40, 10, 5, 1000));
        Assert.That(Chance(pool, 5) / 2, Is.EqualTo(0.075).Within(1e-12));
        Assert.That(Chance(pool, 0), Is.EqualTo(0.85 * 30 / 115).Within(1e-12));
        Assert.That(Chance(pool, 3), Is.LessThan(0.15));
        Assert.That(Chance(pool, 4), Is.LessThan(0.15));
        Assert.That(Draw(pool, 0.9, 0), Is.EqualTo(18));
        Assert.That(Draw(pool, 0.9, 0.5), Is.EqualTo(19));
        Assert.That(Chance(Pool(Definition(0, 2, 2, 0.25)), 0), Is.EqualTo(0.375).Within(1e-12));
    }

    [Test]
    public void ZeroAndCertainProbabilitiesAndSingleCandidateAreValid()
    {
        Assert.That(Chance(Pool(Definition(0, 2, 2, 0), null), 2), Is.Zero);
        Assert.That(Chance(Pool(Definition(6, 6, 6, 1)), 6), Is.EqualTo(1d));
        Assert.That(Draw(Pool(Definition(6, 6, 6, 1)), 0.999999, 0.999999), Is.EqualTo(20));
    }

    [Test]
    public void InvalidDefinitionsHaveNoFallbackReward()
    {
        void Invalid(object definition, object weights = null, IList candidates = null)
        {
            var error = Assert.Throws<TargetInvocationException>(() => Pool(definition, weights, candidates));
            Assert.That(error.InnerException, Is.TypeOf<ArgumentException>());
        }
        Invalid(Definition(2, 0));
        Invalid(Definition(0, 9));
        Invalid(Definition(0, 2), null, Array.CreateInstance(Type("Weapon"), 0));
        Invalid(Definition(0, 3), Weights(1, 1, -1, 1));
        Invalid(Definition(0, 3), Weights(1, 1, double.PositiveInfinity, 1));
        Invalid(Definition(0, 3), Weights(1, 1, double.NaN, 1));
        Invalid(Definition(0, 3), Weights(1, 1, 1));
        Invalid(Definition(0, 3, 3, 0.15), Weights(0, 0, 0, 1));
        Invalid(Definition(0, 2, 3, 0.5));
        Invalid(Definition(0, 2, 2, -0.5));
        Invalid(Definition(0, 2, 2, double.NaN));
        Invalid(Definition(2, 2, 2, 0.5));
    }

    [Test]
    public void MainSceneWiresDailyProductIntoTheExistingShopScrollContent()
    {
        var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        Assert.That(knob, Is.Not.Null);
        Assert.That(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(knob, out string guid, out long id), Is.True);
        var scene = File.ReadAllText("Assets/01. Scenes/MainScene.unity");
        Assert.That(scene, Does.Contain("dailyShopContent: {fileID: 1828269816}"));
        Assert.That(scene, Does.Contain("m_Content: {fileID: 1828269816}"));
        Assert.That(scene.Contains($"dailyShopAlertSprite: {{fileID: {id}, guid: {guid}, type: 0}}"), Is.True,
            $"Expected the built-in circular Knob (file ID {id}).");
    }
}
