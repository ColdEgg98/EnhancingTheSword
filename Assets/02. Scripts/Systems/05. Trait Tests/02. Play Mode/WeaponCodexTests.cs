using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class WeaponCodexTests : TraitGameFixture
{
    protected object Codex => Field(Game, "weaponCodex");
    protected IDictionary Weapons => (IDictionary)Field(Game, "allOfWeaponDictionary");
    protected object Data => Property(Codex, "Data");

    protected void ConfigureCatalog(int count, bool hidden = false, string configText = null)
    {
        var grades = new[] { 0, 0, 0, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 5, 5, 6 };
        for (int i = 0; i < count; i++)
            AddDefinition(i + 1, grades[i], false);
        if (hidden) AddDefinition(23, 0, true);
        var catalog = Activator.CreateInstance(Type("WeaponCodexCatalog"), BindingFlags.Instance | BindingFlags.NonPublic,
            null, new[] { Property(Weapons, "Values") }, null);
        var config = (configText ?? Resources.Load<TextAsset>("Data/WeaponCollectionConfig").text);
        var parse = Type("WeaponCollectionConfig").GetMethod("Parse", BindingFlags.NonPublic | BindingFlags.Static);
        Call(Codex, "Configure", catalog, parse.Invoke(null, new object[] { config }));
    }

    private void AddDefinition(int id, int rarity, bool hidden)
    {
        var weapon = Activator.CreateInstance(Type("Weapon"));
        SetProperty(weapon, "Index", id);
        SetProperty(weapon, "WeaponName", $"검 {id}");
        SetProperty(weapon, "WeaponPrice", 20000L);
        SetProperty(weapon, "Probability", 75f);
        SetProperty(weapon, "Rarity", Enum.ToObject(Type("ERarity"), rarity));
        SetProperty(weapon, "AddressID", "Wooden Sword");
        SetProperty(weapon, "CodexHidden", hidden);
        Weapons.Add(id, weapon);
    }

    protected bool Acquire(params int[] ids) => (bool)Call(Service, "TrySaveAction", (Action)(() =>
    {
        foreach (int id in ids) Call(Field(Game, "userDataManager"), "AddOwnedWeapon", Weapons[id]);
    }), false);

    [Test]
    public void RegistrationIsUniqueAndPersistsAlongsideInventory()
    {
        ConfigureCatalog(20);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Acquire(1, 4, 4), Is.True);
        var date = Field(Call(Codex, "RecordFor", 4), "firstAcquiredAtUtc");
        Assert.That(date, Is.TypeOf<long>());
        Assert.That(Property(Codex, "CollectionScore"), Is.EqualTo(1));
        Assert.That((IList)Field(Data, "registeredWeapons"), Has.Count.EqualTo(2));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Field(Call(Codex, "RecordFor", 4), "firstAcquiredAtUtc"), Is.EqualTo(date));
        Assert.That(Property(Field(Field(Game, "currentData"), "myWeapons"), "Count"), Is.EqualTo(3));
        Assert.That(Property(Codex, "HasAlert"), Is.EqualTo(true));
        Call(Codex, "BeginVisit");
        Assert.That(Call(Codex, "IsNew", 4), Is.EqualTo(true));
        Assert.That(Property(Codex, "HasAlert"), Is.EqualTo(false));
        Call(Codex, "EndVisit");
        Assert.That(Call(Codex, "IsNew", 4), Is.EqualTo(false));
    }

    [Test]
    public void FailedAcquisitionRollsBackTheInventoryAndRegistration()
    {
        ConfigureCatalog(20);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Acquire(1), Is.True);
        ReplaceSaveWriter((_, _) => throw new IOException("acquisition"));
        LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
        Assert.That(Acquire(4), Is.False);
        Assert.That(Call(Codex, "RecordFor", 4), Is.Null);
        Assert.That(Property(Field(Field(Game, "currentData"), "myWeapons"), "Count"), Is.EqualTo(1));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Call(Codex, "RecordFor", 4), Is.Null);
    }

    [Test]
    public void FailedClaimCanRetryAndPostReplaceFailureDoesNotDoublePay()
    {
        ConfigureCatalog(20);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Acquire(Enumerable.Range(1, 17).ToArray()), Is.True);
        Assert.That(Property(Codex, "CollectionScore"), Is.EqualTo(21));
        ReplaceSaveWriter((_, _) => throw new IOException("before replace"));
        LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
        Assert.That(Call(Codex, "Claim"), Is.Zero);
        Assert.That(Progress.Earned, Is.Zero);
        Assert.That((IList)Field(Data, "claimedMilestoneIds"), Is.Empty);

        ReplaceSaveWriter((path, json) =>
        {
            Write(path, json);
            if (Path.GetFileName(path) == "User Data0.json") throw new IOException("after replace");
        });
        LogAssert.Expect(LogType.Warning, new Regex("본문 커밋을 확인했습니다"));
        Assert.That(Call(Codex, "Claim"), Is.EqualTo(7));
        Assert.That(Progress.Earned, Is.EqualTo(7));
        Assert.That(Property(Service, "CanEdit"), Is.EqualTo(true));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Call(Codex, "Claim"), Is.Zero);
        Assert.That(Progress.Earned, Is.EqualTo(7));
        Assert.That((IList)Field(Data, "claimedMilestoneIds"), Has.Count.EqualTo(6));
    }

    [Test]
    public void UnreadableCommitLocksSlotUntilThePrimaryCanBeIdentified()
    {
        ConfigureCatalog(20);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Acquire(4, 5), Is.True);
        string committed = null;
        ReplaceSaveWriter((path, json) =>
        {
            committed = json;
            File.WriteAllText(path, "unreadable");
            throw new IOException("unconfirmed");
        });
        LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
        Assert.That(Call(Codex, "Claim"), Is.Zero);
        Assert.That(Progress.Earned, Is.Zero);
        Assert.That(Property(Codex, "CommitUncertain"), Is.EqualTo(true));
        Assert.That(Call(Codex, "Claim"), Is.Zero);
        Assert.That(Call(Service, "SaveCurrentGame"), Is.EqualTo(false));
        LogAssert.Expect(LogType.Error, new Regex("이전 슬롯 커밋을 확인할 수 없습니다"));
        Assert.That(LoadSlot(), Is.False);
        Write(Path.Combine(DirectoryPath, "User Data0.json"), committed);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Progress.Earned, Is.EqualTo(1));
        Assert.That(Call(Codex, "Claim"), Is.Zero);
    }

    [Test]
    public void LegacySlotRestoresOnlyTheConfirmedWeaponWithoutNewAlert()
    {
        ConfigureCatalog(20, true);
        File.WriteAllText(Path.Combine(DirectoryPath, "User Data0.json"),
            "{\"previewData\":{\"isUsed\":true,\"goldRef\":1000},\"myWeaponRefs\":[20],\"myAchievementRefs\":[]}");
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Call(Codex, "Migrate"), Is.EqualTo(true));
        Assert.That((IList)Field(Data, "registeredWeapons"), Has.Count.EqualTo(1));
        Assert.That(Call(Codex, "RecordFor", 10), Is.Null);
        var record = Call(Codex, "RecordFor", 20);
        Assert.That(Field(record, "firstAcquiredAtUtc"), Is.Null);
        Assert.That(Field(record, "attemptCount"), Is.Zero);
        Assert.That((IList)Field(Data, "unseenWeaponIds"), Is.Empty);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Call(Codex, "Migrate"), Is.EqualTo(true));
        Assert.That((IList)Field(Data, "registeredWeapons"), Has.Count.EqualTo(1));
    }

    [Test]
    public void HiddenDisclosureAndNavigationUseAdjacentPublicEntries()
    {
        ConfigureCatalog(11, true);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Acquire(10), Is.True);
        Assert.That(((IEnumerable)Property(Codex, "PublicEntries")).Cast<object>().Count(), Is.EqualTo(11));
        Assert.That(Acquire(23), Is.True);
        var entries = Property(Codex, "PublicEntries");
        Assert.That(((IEnumerable)entries).Cast<object>().Count(), Is.EqualTo(12));
        Assert.That(Property(Codex, "CollectionScore"), Is.EqualTo(1));
        var neighbor = Type("WeaponCodexProgress").GetMethod("Neighbor", BindingFlags.NonPublic | BindingFlags.Static);
        object FindNeighbor(int id) => neighbor.Invoke(null, new[] { Property(Codex, "PublicEntries"), Data, (object)id, 1 });
        Assert.That(FindNeighbor(10), Is.Null);
        Assert.That(Acquire(11), Is.True);
        Assert.That(Property(FindNeighbor(11), "Id"), Is.EqualTo(23));
        Assert.That(FindNeighbor(23), Is.Null);
    }

    [Test]
    public void HiddenAchievementPaysThroughTheExistingServiceExactlyOnce()
    {
        ConfigureCatalog(20, true);
        Assert.That(LoadSlot(), Is.True);
        var condition = Enum.Parse(Type("ConditionType"), "HiddenWeaponDiscovered");
        var matching = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("Achievement")));
        foreach (int id in new[] { 22, 23 })
        {
            var achievement = Achievement($"hidden-{id}", 1);
            SetProperty(achievement, "ConditionType", condition);
            SetProperty(achievement, "ConditionValue", (long)id);
            SetProperty(achievement, "RewardType", Enum.Parse(Type("RewardType"), "TraitPointsOnly"));
            matching.Add(achievement);
        }
        ((IDictionary)Field(Game, "AchieveByCondition")).Add(condition, matching);

        Assert.That(Acquire(23), Is.True);
        Assert.That(Progress.PaidIds, Is.EqualTo(new[] { "hidden-23" }));
        Assert.That(Progress.Earned, Is.EqualTo(1));
        Assert.That(Property(Codex, "CollectionScore"), Is.Zero);
        Assert.That(LoadSlot(), Is.True);
        Call(Codex, "RecheckHiddenAchievements");
        Assert.That(Acquire(23), Is.True);
        Assert.That(Progress.Earned, Is.EqualTo(1));
    }

    [Test]
    public void BaseOddsNormalizeProtectionAndRespectTheFinalWeapon()
    {
        ConfigureCatalog(20);
        var calculate = Type("EnhancementRoutes").GetMethod("DisplayBasePercentages", BindingFlags.NonPublic | BindingFlags.Static);
        var baseOdds = (int[])calculate.Invoke(null, new[] { Weapons[1], Weapons });
        Assert.That(baseOdds, Is.EqualTo(new[] { 75, 15, 0, 10 }));
        Assert.That(((int[])calculate.Invoke(null, new[] { Weapons[2], Weapons })).Sum(), Is.EqualTo(100));
        Assert.That(calculate.Invoke(null, new[] { Weapons[20], Weapons }), Is.Null);
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator ScreenKeepsFourColumnsAndOpensOnlyRegisteredCards()
    {
        ConfigureCatalog(20, true);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Acquire(1, 4, 5), Is.True);
        var canvasObject = new GameObject("Codex test canvas", typeof(Canvas), typeof(GraphicRaycaster));
        canvasObject.SetActive(false);
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var screen = canvasObject.AddComponent(Type("CodexScreen"));
        var button = new GameObject("GoAchieve Icon", typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<Button>();
        button.transform.SetParent(canvasObject.transform, false);
        SetField(screen, "entry", button);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/05. Weapon Codex/CodexScreen.prefab");
        SetField(screen, "screenPrefab", prefab.GetComponent<RectTransform>());
        try
        {
            canvasObject.SetActive(true);
            yield return null;
            button.onClick.Invoke();
            yield return null;
            var grid = canvasObject.GetComponentInChildren<GridLayoutGroup>();
            Assert.That(grid.constraintCount, Is.EqualTo(4));
            Assert.That(grid.cellSize.y / grid.cellSize.x, Is.EqualTo(1.25f).Within(0.001));
            Assert.That(grid.transform.childCount, Is.EqualTo(20));
            Assert.That(grid.GetComponentsInChildren<Image>().Where(image => image.name == "Weapon Image")
                .All(image => !image.preserveAspect), Is.True);
            Assert.That(grid.transform.GetChild(1).GetComponent<Button>().interactable, Is.False);
            grid.transform.GetChild(0).GetComponent<Button>().onClick.Invoke();
            yield return null;
            var modal = (RectTransform)Field(Field(screen, "detail"), "panel");
            Assert.That(modal.gameObject.activeInHierarchy, Is.True);
            Assert.That(((Image)Field(Field(screen, "detail"), "weaponArt")).preserveAspect, Is.True);
            Assert.That(modal.rect.height, Is.LessThanOrEqualTo(modal.rect.width * 4 / 3 + 0.01));
            Assert.That(((Button)Field(Field(screen, "detail"), "next")).interactable, Is.False);
            modal.parent.parent.Find("Detail Backdrop").GetComponent<Button>().onClick.Invoke();
            Assert.That(modal.gameObject.activeInHierarchy, Is.False);
            Assert.That(Property(Codex, "HasReward"), Is.EqualTo(true));
            Assert.That(Property(Codex, "HasAlert"), Is.EqualTo(true));
        }
        finally { UnityEngine.Object.DestroyImmediate(canvasObject); }
    }
#endif
}
