using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Traits;
using UniRx;
using UnityEngine;
using Object = UnityEngine.Object;

public abstract class TraitGameFixture
{
    private static Assembly GameAssembly => AppDomain.CurrentDomain.GetAssemblies().Single(assembly =>
        assembly.GetName().Name == "Assembly-CSharp");
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    protected GameObject Owner { get; private set; }
    protected string DirectoryPath { get; private set; }
    protected object Game { get; private set; }
    protected object Save { get; private set; }
    protected object Service => Field(Game, "traitService");
    protected ReactiveProperty<long> Gold => (ReactiveProperty<long>)Field(Game, "gold");
    protected TraitProgress Progress => (TraitProgress)Property(Service, "Progress");

    [SetUp]
    public void SetUpGame()
    {
        DirectoryPath = Path.Combine(Application.temporaryCachePath, "TraitTests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(DirectoryPath);
        Owner = new GameObject("Trait test GameManager");
        Owner.SetActive(false);
        Game = Owner.AddComponent(Type("GameManager"));
        SetField(Game, "gold", new ReactiveProperty<long>());
        SetField(Game, "shippingSlot", new IntReactiveProperty());
        SetField(Game, "selectWeaponIndex", new ReactiveProperty<int>());
        SetField(Game, "isFocusOn", new BoolReactiveProperty());
        Owner.SetActive(true);
        ReplaceSaveWriter(Write);
        Call(Service, "SetCatalog", Catalog());
    }

    [TearDown]
    public void TearDownGame()
    {
        Object.DestroyImmediate(Owner);
        foreach (string file in Directory.EnumerateFiles(DirectoryPath))
            File.Delete(file);
        Directory.Delete(DirectoryPath);
    }

    internal static TraitCatalog Catalog() => new(new[]
    {
        new TraitDefinition { Id = "precision", Name = "정밀 공정", Description = "성공 +5%p, 파괴 +2%p",
            Category = "강화", MaxRank = 3, Effects = new()
            {
                new TraitEffect { Kind = TraitEffectKind.SuccessPoints, Amount = 5 },
                new TraitEffect { Kind = TraitEffectKind.DestructionPoints, Amount = 2 }
            } },
        new TraitDefinition { Id = "safe", Name = "안전 공정", Description = "파괴 −12%p",
            Category = "강화", MaxRank = 2, Effects = new()
            { new TraitEffect { Kind = TraitEffectKind.DestructionPoints, Amount = -12 } } },
        new TraitDefinition { Id = "cost", Name = "절약", Description = "강화 비용 −10%",
            Category = "경제", MaxRank = 2, Effects = new()
            { new TraitEffect { Kind = TraitEffectKind.EnhancementCostRatio, Amount = -0.10 } } },
        new TraitDefinition { Id = "sell", Name = "감정", Description = "판매 가격 +10%",
            Category = "경제", MaxRank = 2, Effects = new()
            { new TraitEffect { Kind = TraitEffectKind.SalePriceRatio, Amount = 0.10 } } },
        new TraitDefinition { Id = "guarantee", Name = "식은 죽 먹기", Description = "언커먼 이하 성공 보장",
            Category = "강화", MaxRank = 1, RequiredSpentPoints = 5, PrerequisiteIds = new() { "precision" },
            Effects = new() { new TraitEffect { Kind = TraitEffectKind.GuaranteeThroughRarity, Amount = 1 } } },
        new TraitDefinition { Id = "threshold", Name = "대량 거래", Description = "판매 가격 +5%",
            Category = "경제", MaxRank = 1, RequiredSpentPoints = 5,
            Effects = new() { new TraitEffect { Kind = TraitEffectKind.SalePriceRatio, Amount = 0.05 } } }
    }, 100);

    protected void ReplaceSaveWriter(Action<string, string> writer)
    {
        Save = Activator.CreateInstance(Type("SaveDataManager"), Members, null,
            new object[] { DirectoryPath, writer }, null);
        SetField(Game, "saveDataManager", Save);
        Call(Save, "Init");
    }

    protected void Write(string path, string json)
    {
        var method = Type("SaveDataManager").GetMethod("WriteAtomically", BindingFlags.NonPublic | BindingFlags.Static);
        ((Action<string, string>)method.CreateDelegate(typeof(Action<string, string>)))(path, json);
    }

    protected object Achievement(string id, int points)
    {
        var achievement = Activator.CreateInstance(Type("Achievement"));
        SetProperty(achievement, "AchivementID", id);
        SetProperty(achievement, "TraitPoints", points);
        ((IDictionary)Field(Game, "allOfAchivementDictionary")).Add(id, achievement);
        return achievement;
    }

    protected TraitEditSession Edit() => new((TraitCatalog)Property(Service, "Catalog"), Progress);

    protected bool Apply(TraitEditSession edit)
    {
        var parameters = new object[] { edit, null };
        return (bool)Service.GetType().GetMethod("TryApply").Invoke(Service, parameters);
    }

    protected bool LoadSlot(int index = 0) => (bool)Call(Save, "StartLoad", index);

    protected void LoadAndFund(int points = 7)
    {
        Assert.That(LoadSlot(), Is.True);
        var data = Field(Game, "currentData");
        SetField(Field(data, "previewData"), "isUsed", true);
        Gold.Value = 1000;
        var achievement = Achievement("fund", points);
        ((IList)Field(data, "myAchievementRefs")).Add("fund");
        Assert.That(Call(Service, "QueueAward", achievement), Is.EqualTo(points));
        Assert.That(Call(Service, "SaveCurrentGame"), Is.EqualTo(true));
    }

    protected static Type Type(string name) => GameAssembly.GetType(name, throwOnError: true);
    protected static object Field(object target, string name) => target.GetType().GetField(name, Members).GetValue(target);
    protected static object Property(object target, string name) => target.GetType().GetProperty(name, Members).GetValue(target);
    protected static void SetField(object target, string name, object value) => target.GetType().GetField(name, Members).SetValue(target, value);
    protected static void SetProperty(object target, string name, object value) =>
        target.GetType().GetProperty(name, Members).SetValue(target, value);
    protected static object Call(object target, string name, params object[] values) =>
        target.GetType().GetMethods(Members).Single(method => method.Name == name && method.GetParameters().Length == values.Length)
            .Invoke(target, values);
}
