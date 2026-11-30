using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class WeaponCodexRulesTests
{
    private static Type GameType(string name) => AppDomain.CurrentDomain.GetAssemblies()
        .Single(assembly => assembly.GetName().Name == "Assembly-CSharp").GetType(name, throwOnError: true);

    private static object Parse(string json) => GameType("WeaponCollectionConfig")
        .GetMethod("Parse", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { json });

    private static string Config => Resources.Load<TextAsset>("Data/WeaponCollectionConfig").text;

    [Test]
    public void PublishedConfigHasEightMilestonesAndTenPoints()
    {
        var config = Parse(Config);
        var milestones = ((IEnumerable)config.GetType().GetProperty("Milestones", BindingFlags.Instance | BindingFlags.NonPublic)
            .GetValue(config)).Cast<object>().ToArray();
        Assert.That(milestones.Select(m => (int)m.GetType().GetField("RequiredScore").GetValue(m)),
            Is.EqualTo(new[] { 2, 5, 9, 13, 17, 21, 25, 28 }));
        Assert.That(milestones.Sum(m => (int)m.GetType().GetField("TraitPoints").GetValue(m)), Is.EqualTo(10));
    }

    [TestCase("\"Hidden\": 0", "\"Hidden\": 1")]
    [TestCase("\"Common\": 0", "\"Common\": -1")]
    [TestCase("\"Rare\": 1", "\"Rare\": 1.0")]
    [TestCase("\"Rare\": 1", "\"Rare\": 1, \"Rare\": 1")]
    [TestCase("\"Master\": 3", "\"Unused\": 3")]
    [TestCase("\"Id\": 3", "\"Id\": 2")]
    [TestCase("\"RequiredScore\": 9", "\"RequiredScore\": 5")]
    [TestCase("\"TraitPoints\": 1", "\"TraitPoints\": 2147483647")]
    public void InvalidSettingsAreRejected(string original, string replacement)
    {
        Assert.That(Config, Does.Contain(original));
        Assert.Throws<TargetInvocationException>(() => Parse(Config.Replace(original, replacement)));
    }

    [Test]
    public void AnEmptyMilestoneListIsValid()
    {
        int start = Config.IndexOf('[');
        Assert.That(start, Is.GreaterThan(0));
        Assert.That(Parse(Config.Substring(0, start) + "[] }"), Is.Not.Null);
    }
}
