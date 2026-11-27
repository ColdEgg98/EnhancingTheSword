using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class AchievementLoadingTests
{
    private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static Assembly GameAssembly => AppDomain.CurrentDomain.GetAssemblies().Single(assembly =>
        assembly.GetName().Name == "Assembly-CSharp");

    [TestCase("null")]
    [TestCase("{\"AchivementID\":null,\"TraitPoints\":0}")]
    [TestCase("{\"AchivementID\":\"  \",\"TraitPoints\":1}")]
    public void LoaderIndexesValidAchievementsOnEitherSideOfInvalidRow(string row)
    {
        string json = "{\"items\":[{\"AchivementID\":\"first\",\"TraitPoints\":2}," + row +
            ",{\"AchivementID\":\"last\",\"TraitPoints\":3}]}";
        var owner = new GameObject("Achievement loading test");
        owner.SetActive(false);
        try
        {
            var type = GameAssembly.GetType("LoadingHandler", throwOnError: true);
            var loader = owner.AddComponent(type);
            LogAssert.Expect(LogType.Warning, new Regex("업적 데이터 2번째 항목.*AchivementID"));
            type.GetMethod("LoadAchievements", InstanceMembers).Invoke(loader, new object[] { json });
            var byId = (IDictionary)type.GetField("allOfAchivementDictionary").GetValue(loader);
            var byCondition = (IDictionary)type.GetField("AchieveByCondition").GetValue(loader);
            Assert.That(byId.Keys.Cast<string>(), Is.EquivalentTo(new[] { "first", "last" }));
            Assert.That(byCondition.Values.Cast<IList>().Single().Count, Is.EqualTo(2));
            var points = GameAssembly.GetType("Achievement").GetProperty("TraitPoints");
            Assert.That(points.GetValue(byId["first"]), Is.EqualTo(2));
            Assert.That(points.GetValue(byId["last"]), Is.EqualTo(3));
        }
        finally { UnityEngine.Object.DestroyImmediate(owner); }
    }
}
