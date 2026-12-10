using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif
using Object = UnityEngine.Object;

public class AchievementCodexTests : TraitGameFixture
{
    private object Slot => Field(Game, "currentData");
    private IDictionary Records => (IDictionary)Field(Slot, "achievementCompletions");
    private IList Achieved => (IList)Field(Slot, "myAchievementRefs");

    [Test]
    public void NewDateCommitsAndRollsBackWithTheRewardWhileLegacyHasNoDate()
    {
        Add("legacy", "기존 기록", "GameStart", 0, 2, 0);
        Add("new", "새 기록", "AchieveCode", 19, 3, 1);
        File.WriteAllText(Path.Combine(DirectoryPath, "User Data0.json"),
            "{\"previewData\":{\"isUsed\":true},\"myAchievementRefs\":[\"legacy\"]}");
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Records, Is.Empty);
        Assert.That(Call(Service, "BackfillAchievements", Field(Game, "allOfAchivementDictionary")), Is.True);

        ReplaceSaveWriter((_, _) => throw new IOException("achievement transaction"));
        LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
        Complete("AchieveCode", 19);
        Assert.That(Achieved, Is.EqualTo(new[] { "legacy" }));
        Assert.That(Records, Is.Empty);
        Assert.That(Progress.Earned, Is.EqualTo(2));

        ReplaceSaveWriter(Write);
        long before = DateTime.UtcNow.Ticks;
        Complete("AchieveCode", 19);
        var record = Records["new"];
        long ticks = (long)Field(record, "utcTicks");
        Assert.That(ticks, Is.InRange(before, DateTime.UtcNow.Ticks));
        Assert.That(Field(record, "awardedTraitPoints"), Is.EqualTo(3));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Records.Contains("legacy"), Is.False);
        Assert.That(Field(Records["new"], "utcTicks"), Is.EqualTo(ticks));
        Complete("AchieveCode", 19);
        Assert.That(Progress.Earned, Is.EqualTo(5));
        Assert.That(Field(Records["new"], "utcTicks"), Is.EqualTo(ticks));
    }

    [Test]
    public void DisplayOrdersDatesStablyAndExcludesSecretDetailsFromTheModel()
    {
        Assert.That(LoadSlot(), Is.True);
        Add("legacy", "기존 기록", "GameStart", 0, 0, 0);
        Add("second", "두 번째", "GameStart", 0, 0, 2);
        Add("first", "첫 번째", "GameStart", 0, 0, 1);
        Add("recent", "최신 기록", "GameStart", 0, 0, 3);
        Add("secret", "비공개 제목", "HiddenWeaponDiscovered", 29, 1, 4);
        Add("attempts", "강화", "ShotEnhance", 50, 0, 5);
        Add("gold", "보유", "GoldAmount", 50, 0, 6);
        foreach (string id in new[] { "second", "legacy", "first", "recent" }) Achieved.Add(id);
        AddRecord("second", 100);
        AddRecord("first", 100);
        AddRecord("recent", 101);
        SetField(Slot, "enhanceCount", 99);

        object model = Type("AchievementCodexModel").GetMethod("Read", BindingFlags.NonPublic | BindingFlags.Static)
            .Invoke(null, new[] { Property(Field(Game, "allOfAchivementDictionary"), "Values"), Slot });
        var completed = ((IList)Field(model, "Completed")).Cast<object>().ToArray();
        Assert.That(completed.Select(card => Property(Field(card, "Definition"), "AchivementID")),
            Is.EqualTo(new[] { "recent", "first", "second", "legacy" }));
        Assert.That(Property(completed.Last(), "Date"), Is.EqualTo("달성 일시 미기록"));
        var incomplete = ((IList)Field(model, "Incomplete")).Cast<object>().ToArray();
        Assert.That(Field(incomplete[0], "Definition"), Is.Null);
        Assert.That(Field(incomplete[0], "TraitPoints"), Is.Zero);
        Assert.That(Field(incomplete[0], "Progress"), Is.Null);
        Assert.That(Field(incomplete[1], "Progress"), Is.EqualTo(50L));
        Assert.That(Field(incomplete[2], "Progress"), Is.Null);
        Assert.That(Property(model, "Total"), Is.EqualTo(7));
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator AchievementTabKeepsSelectionAndUsesTheExistingPopupAndSave()
    {
        ConfigureCodex();
        Assert.That(LoadSlot(), Is.True);
        var start = Add("Game Start", "게임 시작!", "GameStart", 0, 1, 0);
        Add("cumulative", "강화의 기록", "ShotEnhance", 100, 0, 1);
        var condition = Add("conditional", "길게 작성한 조건형 업적 이름의 줄바꿈 확인", "AchieveCode", 49, 2, 2);
        SetProperty(condition, "Description", "길게 작성한 달성 조건도 읽을 수 있도록 카드가 여유 있게 커지고 보상 슬롯과 겹치지 않아야 합니다.");
        SetProperty(condition, "RewardType", Enum.Parse(Type("RewardType"), "ProbabilityBonus"));
        SetProperty(condition, "Value", 1.5f);
        Add("secret", "공개할 무기 이름", "HiddenWeaponDiscovered", 23, 1, 3);
        SetField(Slot, "enhanceCount", 22);

        var canvas = new GameObject("Achievement Codex test", typeof(Canvas), typeof(GraphicRaycaster));
        canvas.SetActive(false);
        var popupTarget = new GameObject("Achievement Popup Target", typeof(RectTransform)) { tag = "AchievementTarget" };
        popupTarget.transform.SetParent(canvas.transform, false);
        var factory = canvas.AddComponent(Type("UIFactory"));
        var prefabList = (IList)Activator.CreateInstance(factory.GetType()
            .GetField("UIBaseprefabs", BindingFlags.NonPublic | BindingFlags.Instance).FieldType);
        var popupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/AchivementUI.prefab");
        prefabList.Add(popupPrefab.GetComponent(Type("AchievementUI")));
        SetField(factory, "UIBaseprefabs", prefabList);
        var uiManager = Owner.AddComponent(Type("UIManager"));
        SetField(uiManager, "UIFactory", factory);
        SetField(Game, "uiManager", uiManager);

        var screen = canvas.AddComponent(Type("CodexScreen"));
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/05. Weapon Codex/CodexScreen.prefab");
        SetField(screen, "screenPrefab", prefab.GetComponent<RectTransform>());
        SetField(screen, "font", AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/03. Font/Hahmlet-SemiBold SDF.asset"));
        try
        {
            canvas.SetActive(true);
            yield return null;
            Call(screen, "Open");
            ((Button)Field(screen, "achievementTab")).onClick.Invoke();
            var root = (RectTransform)Field(screen, "achievementHost");
            var safe = (RectTransform)Field(screen, "safeFrame");
            safe.sizeDelta = new Vector2(320, 735);
            Canvas.ForceUpdateCanvases();
            yield return null;
            var scroll = root.GetComponentInChildren<ScrollRect>();
            string ReadText(Transform parent, string name) => parent.GetComponentsInChildren<TMP_Text>()
                .Single(text => text.name == name).text;
            Transform[] Rows() => scroll.content.Cast<Transform>()
                .Where(row => row.GetComponent(Type("AchievementCodexCard")) != null && row.gameObject.activeInHierarchy).ToArray();
            Button Subtab(string name) => root.GetComponentsInChildren<Button>().Single(button => button.name == name);

            Assert.That(Subtab("달성").image.sprite.name, Does.Contain("Selected"));
            Assert.That(ReadText(root, "Percentage"), Does.EndWith("0%"));
            Assert.That(ReadText(root, "Empty Message"), Is.EqualTo("아직 달성한 업적이 없습니다."));
            Subtab("미달성").onClick.Invoke();
            Canvas.ForceUpdateCanvases();
            Assert.That(Rows(), Has.Length.EqualTo(4));
            Assert.That(Rows()[3].GetComponentsInChildren<TMP_Text>().Select(text => text.text),
                Is.EqualTo(new[] { "숨겨진 업적", "달성 시 공개됩니다." }));
            Assert.That(ReadText(Rows()[1], "Current / Target"), Is.EqualTo("22 / 100"));
            SetField(Slot, "enhanceCount", 31);
            yield return null;
            Assert.That(ReadText(Rows()[1], "Current / Target"), Is.EqualTo("31 / 100"));

            var row = Rows()[2];
            var details = (RectTransform)row.Find("Card Row/Details");
            var rewardHost = (RectTransform)row.Find("Card Row/Rewards");
            Assert.That(rewardHost.childCount, Is.EqualTo(2));
            Assert.That(row.GetComponentsInChildren<Graphic>().All(graphic => !graphic.raycastTarget), Is.True);
            Assert.That(row.GetComponentsInChildren<Button>(), Is.Empty);
            Assert.That(details.position.x, Is.LessThan(rewardHost.position.x));
            Assert.That(row.Find("Progress").gameObject.activeSelf, Is.False);
            Assert.That(scroll.viewport.GetComponent<RectMask2D>(), Is.Not.Null);

            Complete("GameStart", 0);
            yield return null;
            Assert.That(Subtab("미달성").image.sprite.name, Does.Contain("Selected"));
            Assert.That(ReadText(root, "Percentage"), Does.EndWith("25%"));
            Assert.That(Rows(), Has.Length.EqualTo(3));
            Assert.That(popupTarget.GetComponentsInChildren<TMP_Text>().Any(text => text.text == "게임 시작!"), Is.True);
            Subtab("달성").onClick.Invoke();
            Assert.That(ReadText(Rows().Single(), "Name"), Is.EqualTo(Property(start, "Name")));
            Assert.That(ReadText(Rows().Single(), "Date"), Does.Match(@"^\d{4}\.\d{2}\.\d{2} \d{2}:\d{2} 달성$"));
            Assert.That(Rows().Single().Find("Progress").gameObject.activeSelf, Is.False);
            Call(screen, "Close");
            Call(screen, "Open");
            ((Button)Field(screen, "achievementTab")).onClick.Invoke();
            Assert.That(Subtab("달성").image.sprite.name, Does.Contain("Selected"));
            Assert.That(Progress.Earned, Is.EqualTo(1));

            // The existing hidden discovery path records a reveal and awards one point.
            Assert.That(Call(Service, "TrySaveAction", (Action)(() =>
                Call(Field(Game, "userDataManager"), "AddOwnedWeapon", ((IDictionary)Field(Game, "allOfWeaponDictionary"))[23])), false), Is.True);
            yield return null;
            Assert.That(Rows().Select(item => ReadText(item, "Name")), Does.Contain("공개할 무기 이름"));
            Assert.That(Progress.Earned, Is.EqualTo(2));
        }
        finally { Object.DestroyImmediate(canvas); }
    }

    private void ConfigureCodex()
    {
        var weapons = (IDictionary)Field(Game, "allOfWeaponDictionary");
        var hidden = Activator.CreateInstance(Type("Weapon"));
        SetProperty(hidden, "Index", 23);
        SetProperty(hidden, "WeaponName", "숨겨진 검");
        SetProperty(hidden, "WeaponPrice", 100L);
        SetProperty(hidden, "CodexHidden", true);
        SetProperty(hidden, "AddressID", "Wooden Sword");
        weapons.Add(23, hidden);
        var catalog = Activator.CreateInstance(Type("WeaponCodexCatalog"), BindingFlags.Instance | BindingFlags.NonPublic,
            null, new[] { Property(weapons, "Values") }, null);
        var parse = Type("WeaponCollectionConfig").GetMethod("Parse", BindingFlags.NonPublic | BindingFlags.Static);
        var config = parse.Invoke(null, new object[] { Resources.Load<TextAsset>("Data/WeaponCollectionConfig").text });
        Call(Field(Game, "weaponCodex"), "Configure", catalog, config);
    }
#endif

    private object Add(string id, string name, string type, long target, int points, int order)
    {
        var definition = Achievement(id, points);
        SetProperty(definition, "Name", name);
        SetProperty(definition, "Description", "달성 조건");
        var conditionType = Enum.Parse(Type("ConditionType"), type);
        SetProperty(definition, "ConditionType", conditionType);
        SetProperty(definition, "ConditionValue", target);
        SetProperty(definition, "RewardType", Enum.Parse(Type("RewardType"), "TraitPointsOnly"));
        SetProperty(definition, "DesignOrder", order);
        var index = (IDictionary)Field(Game, "AchieveByCondition");
        if (!index.Contains(conditionType))
            index.Add(conditionType, Activator.CreateInstance(typeof(System.Collections.Generic.List<>).MakeGenericType(Type("Achievement"))));
        ((IList)index[conditionType]).Add(definition);
        return definition;
    }

    private void Complete(string condition, long target) =>
        Call(Field(Game, "achievementManager"), "CheckAchievement", Enum.Parse(Type("ConditionType"), condition), target);

    private void AddRecord(string id, long timestamp)
    {
        var record = Activator.CreateInstance(Type("AchievementCompletion"));
        SetField(record, "utcTicks", timestamp);
        Records.Add(id, record);
    }
}
