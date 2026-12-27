using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class WeaponBoxIntegrationTests : TraitGameFixture
{
    private const string BoxId = "WeaponBox.CommonRare";
    private object Data => Field(Game, "currentData");
    private object Boxes => Field(Game, "weaponBoxes");
    private object Daily => Field(Game, "dailyWeaponBox");
    private IDictionary Items => (IDictionary)Field(Game, "allOfItemsDictionary");
    private IDictionary Roster => (IDictionary)Field(Game, "allOfWeaponDictionary");
    private IList Weapons => (IList)Field(Data, "myWeapons");
    private IList Materials => (IList)Field(Data, "materials");
    private IList AchievementIds => (IList)Field(Data, "myAchievementRefs");
    private object Box => Items[BoxId];
    private static DateTimeOffset BeforeReset => new(2026, 12, 2, 5, 59, 0, TimeSpan.FromHours(9));

    [SetUp]
    public void LoadGameData()
    {
        var loader = new GameObject("Data loader");
        loader.SetActive(false);
        try
        {
            var handler = loader.AddComponent(Type("LoadingHandler"));
            Call(handler, "LoadWeapons", Resources.Load<TextAsset>("Data/WeaponsData").text);
            Call(handler, "Loaditems", Resources.Load<TextAsset>("Data/ItemData").text);
            Call(handler, "SetGameManagerDatas");
        }
        finally { Object.DestroyImmediate(loader); }
        Call(Service, "SetCatalog", Catalog());
        Assert.That(LoadSlot(), Is.True);
    }

    private void Give(int boxes) => Call(Field(Game, "userDataManager"), "GetItems", BoxId, boxes);

    private void FillWeapons(int count, int id = 20)
    {
        for (int i = 0; i < count; i++) Weapons.Add(Call(Roster[id], "CreateOwned", (object)null));
    }

    private object Prepare() => Call(Boxes, "Prepare", Box);
    private int Maximum(object request)
    {
        var counts = Call(Boxes, "Counts", request);
        return (int)counts.GetType().GetField("Item3").GetValue(counts);
    }

    private object Open(object request, int quantity, bool succeeds = true)
    {
        object[] args = { request, quantity, null, null };
        Assert.That(Call(Boxes, "TryOpen", args), Is.EqualTo(succeeds), args[3]?.ToString());
        return args[2];
    }

    private void SetRolls(params double[] rolls)
    {
        var sequence = new Queue<double>(rolls);
        var service = Activator.CreateInstance(Type("WeaponBoxService"), BindingFlags.Instance | BindingFlags.NonPublic,
            null, new object[] { Game, (Func<double>)sequence.Dequeue }, null);
        SetField(Game, "weaponBoxes", service);
    }

    private object AddAchievement(string id, string condition, string reward, int points, long value = 0)
    {
        var definition = Achievement(id, points);
        var conditionType = Enum.Parse(Type("ConditionType"), condition);
        SetProperty(definition, "ConditionType", conditionType);
        SetProperty(definition, "ConditionValue", value);
        SetProperty(definition, "RewardType", Enum.Parse(Type("RewardType"), reward));
        var index = (IDictionary)Field(Game, "AchieveByCondition");
        if (!index.Contains(conditionType))
            index[conditionType] = Activator.CreateInstance(typeof(List<>).MakeGenericType(Type("Achievement")));
        ((IList)index[conditionType]).Add(definition);
        return definition;
    }

    private void Possession(string id, string weapon, int quantity, int points)
    {
        var achievement = AddAchievement(id, "HasItem", "TraitPointsOnly", points);
        SetProperty(achievement, "ItemIndexes", new List<string> { weapon });
        SetProperty(achievement, "HasItemAmount", new List<int> { quantity });
    }

    private static object[] Cards(object result) => ((IEnumerable)Property(result, "Cards")).Cast<object>().ToArray();
    private static int Id(object card) => (int)Property(Field(card, "Weapon"), "Index");
    private static bool New(object card) => (bool)Field(card, "IsNew");

    [Test]
    public void BoxStacksPersistAndBatchUsesAllFourRemainingWeaponSlots()
    {
        Give(10);
        var materialModel = Activator.CreateInstance(Type("MaterialInventoryModel"));
        Call(materialModel, "RefreshItems");
        Assert.That((IList)Property(materialModel, "CurrentItems"), Has.Count.EqualTo(1));
        Assert.That(Call(materialModel, "StackQuantity", 0), Is.EqualTo(10));
        FillWeapons(16);
        var request = Prepare();
        Assert.That(Maximum(request), Is.EqualTo(4));
        Assert.That(Cards(Open(request, 4)), Has.Length.EqualTo(4));
        Assert.That(Weapons, Has.Count.EqualTo(20));
        Assert.That(Materials, Has.Count.EqualTo(6));
        Assert.That(Maximum(Prepare()), Is.Zero);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Materials, Has.Count.EqualTo(6));
        Assert.That(Weapons, Has.Count.EqualTo(20));
    }

    [Test]
    public void ExecutionRevalidatesBothLimitsAndACommittedRequestCannotBeReplayed()
    {
        FillWeapons(10);
        Give(3);
        var request = Prepare();
        Assert.That(Maximum(request), Is.EqualTo(3));
        Materials.RemoveAt(0);
        Open(request, 3, false);
        Assert.That(Weapons, Has.Count.EqualTo(10));
        Give(2);
        FillWeapons(8);
        Open(request, 3, false);
        Assert.That(Materials, Has.Count.EqualTo(4));
        Open(request, 1);
        Open(request, 1, false);
        Assert.That(Weapons, Has.Count.EqualTo(19));
        Assert.That(Materials, Has.Count.EqualTo(3));
    }

    [Test]
    public void CommitPrecedesPresentationAndDuplicateDiscoveriesAreOnlyNewOnce()
    {
        Give(3);
        Possession("missing", "20", 1, 1);
        Possession("collection", "10", 1, 2);
        AddAchievement("enhancement-only", "WeaponLevel", "TraitPointsOnly", 3, 4);
        SetRolls(0, 0, 0.9, 0.9, 0, 0);
        var result = Open(Prepare(), 3);
        Assert.That(Cards(result).Select(Id), Is.EqualTo(new[] { 1, 10, 1 }));
        Assert.That(Cards(result).Select(New), Is.EqualTo(new[] { true, true, false }));
        Assert.That(Convert.ToInt32(Property(result, "HighestRarity")), Is.EqualTo(2));
        Assert.That(Progress.Earned, Is.EqualTo(2));
        Assert.That(AchievementIds.Cast<string>(), Is.EqualTo(new[] { "collection" }));
        Assert.That((IList)Field(result, "presentations"), Has.Count.EqualTo(1));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Materials, Is.Empty);
        Assert.That(AchievementIds.Cast<string>(), Is.EqualTo(new[] { "collection" }));
        var codex = Field(Game, "weaponCodex");
        Assert.That(Call(codex, "RecordFor", 1), Is.Not.Null);
        Assert.That(Call(codex, "RecordFor", 10), Is.Not.Null);
        Give(1);
        SetRolls(0.9, 0.9);
        Assert.That(New(Cards(Open(Prepare(), 1)).Single()), Is.False);
        Assert.That(Field(Data, "enhanceCount"), Is.Zero);
    }

    [Test]
    public void SaveFailureRevertsStockWeaponsCodexAndAchievementProgress()
    {
        Give(2);
        Possession("collection", "1", 1, 2);
        Assert.That(Call(Service, "SaveCurrentGame"), Is.True);
        string path = Path.Combine(DirectoryPath, "User Data0.json");
        string previous = File.ReadAllText(path);
        ReplaceSaveWriter((_, __) => throw new IOException("injected"));
        LogAssert.Expect(LogType.Error, new Regex("저장 실패: injected"));
        SetRolls(0, 0);
        Assert.That(Open(Prepare(), 1, false), Is.Null);
        Assert.That(File.ReadAllText(path), Is.EqualTo(previous));
        Assert.That(Materials, Has.Count.EqualTo(2));
        Assert.That(Weapons, Is.Empty);
        Assert.That(AchievementIds, Is.Empty);
        Assert.That(Progress.Earned, Is.Zero);
        Assert.That(Call(Field(Game, "weaponCodex"), "RecordFor", 1), Is.Null);
    }

    [Test]
    public void InvalidBoxIsRejectedBeforeRollingOrWriting()
    {
        Give(1);
        var def = Property(Box, "WeaponBox");
        SetProperty(def, "MinRarity", Enum.ToObject(Type("ERarity"), 3));
        SetRolls();
        Assert.That(Open(Prepare(), 1, false), Is.Null);
        Assert.That(Weapons, Is.Empty);
        Assert.That(Materials, Has.Count.EqualTo(1));
        Assert.That(File.Exists(Path.Combine(DirectoryPath, "User Data0.json")), Is.False);
    }

    [Test]
    public void AchievementCanGrantConfiguredBoxQuantityAndSaveIt()
    {
        var achievement = AddAchievement("box-reward", "GameStart", "Item", 0);
        SetProperty(achievement, "ItemRewardAddress", BoxId);
        SetProperty(achievement, "ItemRewardQuantity", 3);
        Call(Field(Game, "achievementManager"), "CheckAchievement", Enum.Parse(Type("ConditionType"), "GameStart"), 0L);
        Assert.That(Materials, Has.Count.EqualTo(3));
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Materials, Has.Count.EqualTo(3));
        Assert.That(AchievementIds, Does.Contain("box-reward"));
        Assert.That(Weapons, Is.Empty);
    }

    [Test]
    public void DailyClaimIsOfflineAndSurvivesRestartAcrossSixAmWithFullWeaponBag()
    {
        FillWeapons(20);
        var before = BeforeReset;
        var after = before.AddMinutes(1);
        Assert.That(Call(Daily, "TryClaim", before), Is.True);
        Assert.That(Call(Daily, "TryClaim", before), Is.False);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Call(Daily, "GetState", before).ToString(), Is.EqualTo("Claimed"));
        Assert.That(Call(Daily, "TryClaim", after), Is.True);
        Assert.That(Call(Daily, "TryClaim", before), Is.False);
        Assert.That(Materials, Has.Count.EqualTo(2));
        Assert.That(Weapons, Has.Count.EqualTo(20));
        Assert.That(Gold.Value, Is.Zero);
        Assert.That(Maximum(Prepare()), Is.Zero);
        Assert.That(Call(Daily, "TryClaim", after.AddDays(5)), Is.True);
        Assert.That(Materials, Has.Count.EqualTo(3));
    }

    [Test]
    public void DailyRollbackAndTimeZoneChangesProtectClaimsAndPermitRetry()
    {
        var now = BeforeReset.AddMinutes(1);
        ReplaceSaveWriter((_, __) => throw new IOException("injected"));
        LogAssert.Expect(LogType.Error, new Regex("저장 실패: injected"));
        Assert.That(Call(Daily, "TryClaim", now), Is.False);
        Assert.That(Materials, Is.Empty);
        Assert.That(Field(Field(Data, "shopData"), "lastDailyBoxCycle"), Is.Zero);
        Assert.That(Call(Daily, "GetState", now).ToString(), Is.EqualTo("Available"));
        ReplaceSaveWriter(Write);
        Assert.That(Call(Daily, "TryClaim", now), Is.True);
        Assert.That(Call(Daily, "TryClaim", now.ToOffset(TimeSpan.Zero)), Is.False);
        Assert.That(Call(Daily, "GetState", now.AddDays(2)).ToString(), Is.EqualTo("Available"));
        Assert.That(Call(Daily, "TryClaim", now.AddDays(1)), Is.False);
        Assert.That(Call(Daily, "TryClaim", now.AddDays(2)), Is.True);
        Assert.That(Materials, Has.Count.EqualTo(2));
    }

    [Test]
    public void MaterialsSplitAfter999()
    {
        for (int i = 0; i < 1000; i++) Materials.Add(Items["LowGrade AD"]);
        var model = Activator.CreateInstance(Type("MaterialInventoryModel"));
        Call(model, "RefreshItems");
        Assert.That(Call(model, "StackQuantity", 0), Is.EqualTo(999));
        Assert.That(Call(model, "StackQuantity", 1), Is.EqualTo(1));
        Assert.That(Call(Daily, "GetState", BeforeReset).ToString(), Is.EqualTo("Available"));
    }

    [Test]
    public void DailyReusesExistingStackAndOnlyRemovesItsOwnAlert()
    {
        for (int i = 0; i < 20 * 999; i++) Materials.Add(Items["LowGrade AD"]);
        Assert.That(Call(Daily, "GetState", BeforeReset).ToString(), Is.EqualTo("InventoryFull"));
        Give(1);
        Assert.That(Call(Daily, "TryClaim", BeforeReset), Is.True);
        var entry = new GameObject("Shop Entry", typeof(RectTransform));
        try
        {
            var target = (RectTransform)entry.transform;
            var dots = Field(Game, "redSquareManager");
            Call(dots, "SetReason", target, "another shop item", true, null, 0f);
            Call(dots, "SetReason", target, "DailyWeaponBox", true, null, 0f);
            Call(dots, "SetReason", target, "DailyWeaponBox", false, null, 0f);
            Assert.That(((IDictionary)Field(dots, "activeRedSquares")).Contains(target), Is.True);
        }
        finally { Object.Destroy(entry); }
    }

    [UnityTest]
    public IEnumerator ShopButtonAndRedDotTrackTheSameDailyClaimState()
    {
        var canvas = new GameObject("Shop Canvas", typeof(Canvas));
        var content = new GameObject("Shop Content", typeof(RectTransform));
        content.transform.SetParent(canvas.transform, false);
        var entry = new GameObject("Shop Entry", typeof(RectTransform));
        entry.transform.SetParent(canvas.transform, false);
        var target = (RectTransform)entry.transform;
        var dots = (IDictionary)Field(Field(Game, "redSquareManager"), "activeRedSquares");
        var view = canvas.AddComponent(Type("DailyWeaponBoxView"));
        var now = BeforeReset;
        var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f));
        try
        {
            Call(view, "Initialize", Game, content.transform, target, sprite, (Func<DateTimeOffset>)(() => now));
            var claim = (Button)Field(view, "claim");
            var status = (TMP_Text)Field(view, "status");
            var alert = target.Find("Free Weapon Box Alert").GetComponent<Image>();
            Assert.That(alert.sprite, Is.SameAs(sprite));
            Assert.That(alert.raycastTarget, Is.False);
            Assert.That(alert.color.r, Is.GreaterThan(alert.color.g));
            Assert.That(claim.interactable, Is.True);
            Assert.That(status.text, Is.EqualTo("무료 수령"));
            Assert.That(alert.isActiveAndEnabled, Is.True);
            Call(Field(Game, "redSquareManager"), "SetReason", target, "another shop item", true, null, 0f);
            claim.onClick.Invoke();
            Assert.That(claim.interactable, Is.False);
            Assert.That(status.text, Is.EqualTo("수령 완료"));
            Assert.That(alert.isActiveAndEnabled, Is.False);
            Assert.That(dots.Contains(target), Is.True);
            Assert.That(Materials, Has.Count.EqualTo(1));
            Assert.That(Weapons, Is.Empty);
            now = now.AddMinutes(1);
            Call(view, "EnterShop");
            Assert.That(claim.interactable, Is.True);
            Assert.That(alert.isActiveAndEnabled, Is.True);
            yield return null;
        }
        finally { Object.Destroy(canvas); Object.Destroy(sprite); }
    }

    [UnityTest]
    public IEnumerator ResultUsesOrderedCardsSkipIsIdempotentAndConfirmReleasesPresentation()
    {
        Give(3);
        Possession("collection", "10", 1, 2);
        SetRolls(0, 0, 0.9, 0.9, 0, 0);
        var canvas = new GameObject("Box Canvas", typeof(Canvas));
        var view = canvas.AddComponent(Type("WeaponBoxView"));
        int inventoryRefreshes = 0;
        try
        {
            Call(view, "Initialize", Game, canvas.transform, TMP_Settings.defaultFontAsset,
                (Action)(() => inventoryRefreshes++), null);
            Call(view, "Open", Box);
            Call(view, "SetQuantity", 3);
            Call(view, "Submit");
            Assert.That(Weapons, Has.Count.EqualTo(3));
            var result = Field(view, "result");
            var overlay = (RectTransform)Field(view, "overlay");
            var summoning = overlay.Find("Safe Area/Summoning");
            Assert.That(summoning.gameObject.activeSelf, Is.True);
            summoning.Find("SKIP").GetComponent<Button>().onClick.Invoke();
            Call(view, "CompleteSummon", result);
            var grid = (GridLayoutGroup)Property(Field(view, "resultView"), "Grid");
            Assert.That(grid.transform.childCount, Is.EqualTo(3));
            Assert.That(grid.constraintCount, Is.EqualTo(3));
            Assert.That(grid.cellSize.x / grid.cellSize.y, Is.EqualTo(0.75).Within(1e-5));
            Assert.That(grid.transform.Cast<Transform>().Select(card => card.Find("Card Background/Weapon Name")
                .GetComponent<TMP_Text>().text), Is.EqualTo(Cards(result).Select(card => Property(Field(card, "Weapon"), "WeaponName"))));
            Assert.That(grid.transform.GetChild(0).Find("Card Background/First Discovery"), Is.Not.Null);
            Assert.That(grid.transform.GetChild(2).Find("Card Background/First Discovery"), Is.Null);
            Canvas.ForceUpdateCanvases();
            var art = (RectTransform)grid.transform.GetChild(0).Find("Card Background/Weapon Image");
            Assert.That(art.rect.width, Is.EqualTo(art.rect.height).Within(0.01));
            Assert.That((IList)Field(result, "presentations"), Has.Count.EqualTo(1));
            overlay.Find("Safe Area/Weapon Box Results/확인").GetComponent<Button>().onClick.Invoke();
            Assert.That(Property(view, "IsOpen"), Is.False);
            Assert.That(inventoryRefreshes, Is.EqualTo(1));
            Assert.That((IList)Field(result, "presentations"), Is.Empty);
            yield return null;
        }
        finally { Object.Destroy(canvas); }
    }

    [UnityTest]
    public IEnumerator SpecialBatchPlaysOnceForHighestRarityAndNormallyReachesResults()
    {
        var item = Activator.CreateInstance(Type("MaterialItem"));
        var definition = Activator.CreateInstance(Type("WeaponBoxDefinition"));
        var rarity = Type("ERarity");
        SetProperty(item, "AddressID", "Test.FixedMythic");
        SetProperty(item, "SpriteAddress", "Placeholder");
        SetProperty(item, "ItemName", "15% 신화 무기 랜덤 박스");
        SetProperty(item, "IsConsumable", true);
        SetProperty(item, "WeaponBox", definition);
        SetProperty(definition, "MaxRarity", Enum.ToObject(rarity, 5));
        SetProperty(definition, "FixedRarity", Enum.ToObject(rarity, 5));
        SetProperty(definition, "FixedProbability", 0.15);
        var weights = (IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(rarity, typeof(double)));
        for (int i = 0; i < 5; i++) weights.Add(Enum.ToObject(rarity, i), 1d);
        Items.Add("Test.FixedMythic", item);
        Call(Field(Game, "userDataManager"), "GetItems", "Test.FixedMythic", 4);
        SetRolls(0.55, 0, 0.75, 0, 0.90, 0, 0.99, 0.5);
        Call(Boxes, "Configure", weights);

        var canvas = new GameObject("Box Canvas", typeof(Canvas));
        var view = canvas.AddComponent(Type("WeaponBoxView"));
        try
        {
#if UNITY_EDITOR
            var stagePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/06. Prefab/Weapon Box Summon Stage.prefab");
            Call(view, "ConfigureStage", stagePrefab.GetComponent(Type("WeaponBoxStage")));
#endif
            Call(view, "Initialize", Game, canvas.transform, TMP_Settings.defaultFontAsset, (Action)(() => { }), null);
            Call(view, "Open", item);
            Assert.That(((TMP_Text)Field(view, "title")).text, Is.EqualTo("15% 신화 무기 랜덤 박스"));
            Call(view, "SetQuantity", 4);
            Call(view, "Submit");
            var result = Field(view, "result");
            var presentation = Field(view, "summon");
            var playback = Field(presentation, "playing");
            Assert.That(playback, Is.Not.Null);
            Call(view, "Submit");
            Assert.That(Field(presentation, "playing"), Is.SameAs(playback));
            Assert.That(Cards(result).Select(Id), Is.EqualTo(new[] { 11, 15, 18, 19 }));
            Assert.That(Convert.ToInt32(Property(result, "HighestRarity")), Is.EqualTo(5));
            var presentationRules = Type("WeaponBoxPresentation");
            var representatives = presentationRules.GetMethod("Representative", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(Property(representatives.Invoke(null, new[] { result }), "Index"), Is.EqualTo(18));
            var clock = System.Diagnostics.Stopwatch.StartNew();
            yield return new WaitUntil(() => Field(presentation, "playing") == null || clock.Elapsed.TotalSeconds > 2.5);
            Assert.That(clock.Elapsed.TotalSeconds, Is.InRange(1.8, 2.5));
            var grid = (GridLayoutGroup)Property(Field(view, "resultView"), "Grid");
            Assert.That(grid.transform.childCount, Is.EqualTo(4));
#if UNITY_EDITOR
            var mythGlow = grid.transform.GetChild(2).Find("SDF Outer Glow").GetComponent<Graphic>().material;
            Assert.That(mythGlow.IsKeywordEnabled("CARD_GLOW_MYTH_FLAME"), Is.True);
            Assert.That(mythGlow.GetTexture("_NoiseTex").name, Is.EqualTo("T_Summon_ChronicleFlowNoise"));
            Assert.That(grid.transform.GetChild(3).Find("SDF Outer Glow").GetComponent<Graphic>().material, Is.SameAs(mythGlow));
#endif
            Assert.That(Field(presentation, "playing"), Is.Null);
            Assert.That(Materials, Is.Empty);
            Assert.That(Weapons, Has.Count.EqualTo(4));
            Call(view, "Close");
        }
        finally { Object.Destroy(canvas); }
    }

    [UnityTest]
    public IEnumerator FullBatchCanScrollToTheLastCardAndOnlyOffersConfirmation()
    {
        Give(20);
        SetRolls(Enumerable.Repeat(0.5, 40).ToArray());
        var canvas = new GameObject("Box Canvas", typeof(Canvas));
        var view = canvas.AddComponent(Type("WeaponBoxView"));
        try
        {
            Call(view, "Initialize", Game, canvas.transform, TMP_Settings.defaultFontAsset, (Action)(() => { }), null);
            Call(view, "Open", Box);
            Call(view, "SetQuantity", 20);
            Call(view, "Submit");
            Call(view, "CompleteSummon", Field(view, "result"));
            var resultView = Field(view, "resultView");
            var grid = (GridLayoutGroup)Property(resultView, "Grid");
            Call(resultView, "Update", 0.125f);
            Assert.That(grid.transform.GetChild(0).GetComponent<CanvasGroup>().alpha, Is.EqualTo(1));
            Assert.That(grid.transform.GetChild(5).GetComponent<CanvasGroup>().alpha, Is.GreaterThan(0));
            yield return null;
            var scroll = (ScrollRect)Property(Field(view, "resultView"), "Scroll");
            Assert.That(scroll.content.childCount, Is.EqualTo(20));
            Assert.That(grid.constraintCount, Is.EqualTo(5));
            Assert.That(grid.cellSize.x, Is.EqualTo(grid.cellSize.y).Within(0.001));
            Assert.That(grid.transform.GetChild(0).Find("Card Background/Weapon Name"), Is.Null);
            Assert.That(grid.transform.GetChild(19).GetComponent<CanvasGroup>().alpha, Is.Zero);
            var blank = scroll.viewport.GetComponent<UnityEngine.EventSystems.IPointerClickHandler>();
            var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
            {
                pointerPress = scroll.viewport.gameObject,
                dragging = true
            };
            blank.OnPointerClick(pointer);
            Assert.That(grid.transform.GetChild(19).GetComponent<CanvasGroup>().alpha, Is.Zero);
            pointer.dragging = false;
            pointer.pointerPress = grid.transform.GetChild(0).gameObject;
            blank.OnPointerClick(pointer);
            Assert.That(grid.transform.GetChild(19).GetComponent<CanvasGroup>().alpha, Is.Zero);
            pointer.pointerPress = scroll.viewport.gameObject;
            var animationTime = Field(resultView, "elapsed");
            blank.OnPointerClick(pointer);
            Assert.That(grid.transform.GetChild(19).GetComponent<CanvasGroup>().alpha, Is.EqualTo(1));
            Assert.That(Field(resultView, "elapsed"), Is.EqualTo(animationTime));
            scroll.verticalNormalizedPosition = 0;
            Canvas.ForceUpdateCanvases();
            var lastCard = scroll.content.GetChild(19);
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, lastCard);
            Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin - 0.1f));
            Assert.That(bounds.max.y, Is.LessThanOrEqualTo(scroll.viewport.rect.yMax + 0.1f));
            var results = (RectTransform)Field(view, "results");
            Assert.That(results.GetComponentsInChildren<Button>().Count(button => button.name == "확인"), Is.EqualTo(1));
            float position = scroll.verticalNormalizedPosition;
            lastCard.GetComponent<Button>().onClick.Invoke();
            Assert.That(Property(resultView, "DetailOpen"), Is.True);
            Call(resultView, "CloseDetail");
            Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(position).Within(0.001));
        }
        finally { Object.Destroy(canvas); }
    }

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator SummonPrefabConnectsBeamAndAudioAndSkipClearsThem()
    {
        const string prefabPath = "Assets/06. Prefab/Weapon Box Summon Stage.prefab";
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        var library = UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/08. Sound/SoundLibrary.asset");
        var sound = Owner.AddComponent(Type("SoundManager"));
        SetField(sound, "soundList", library);
        SetField(Game, "soundManager", sound);
        Call(sound, "Init");
        Give(1);
        SetRolls(0.5, 0.5);
        var canvas = new GameObject("Summon Canvas", typeof(Canvas));
        try
        {
            var view = canvas.AddComponent(Type("WeaponBoxView"));
            Call(view, "ConfigureStage", prefab.GetComponent(Type("WeaponBoxStage")));
            Call(view, "Initialize", Game, canvas.transform, TMP_Settings.defaultFontAsset, (Action)(() => { }), null);
            Call(view, "Open", Box);
            Call(view, "Submit");
            var audio = (AudioSource)Field(view, "summonAudio");
            Assert.That(audio.clip?.name, Is.EqualTo("WeaponSummon"));
            Assert.That(audio.clip.length, Is.EqualTo(2).Within(0.01));
            var visuals = (Component)Field(view, "visuals");
            var world = visuals.transform.Find("Summon World");
            var beam = world.Find("Beam Quad").GetComponent<RawImage>();
            Call(visuals, "Render", 0.95f);
            Assert.That(beam.enabled, Is.True);
            Assert.That(beam.material.GetColor("_BeamTint"), Is.EqualTo(Color.white));
            Assert.That(world.localScale.x, Is.EqualTo(1.1f).Within(0.001f));
            var art = world.Find("Reward Silhouette").GetComponent<Image>();
            Call(visuals, "Render", 1.22f);
            float dropStart = art.rectTransform.anchoredPosition.y;
            Call(visuals, "Render", 1.34f);
            Assert.That(art.rectTransform.anchoredPosition.y, Is.LessThan(dropStart));

            var overlay = (RectTransform)Field(view, "overlay");
            overlay.Find("Safe Area/Summoning/SKIP").GetComponent<Button>().onClick.Invoke();
            Assert.That(audio.clip, Is.Null);
            Assert.That(audio.isPlaying, Is.False);
            Assert.That(beam.enabled, Is.False);
            Assert.That(world.localScale, Is.EqualTo(Vector3.one));
            Assert.That(overlay.Find("Safe Area/Weapon Box Results").gameObject.activeSelf, Is.True);
            Assert.That(Weapons, Has.Count.EqualTo(1));
            yield return null;
        }
        finally { Object.Destroy(canvas); }
    }

    [UnityTest]
    public IEnumerator TenBoxResultsRevealUnderTheScrollMaskWithHighRarityGlow()
    {
        const string boxId = "WeaponBox.RareChronicle";
        const string prefabPath = "Assets/06. Prefab/Weapon Box Summon Stage.prefab";
        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        Call(Field(Game, "userDataManager"), "GetItems", boxId, 10);
        SetRolls(0, 0, 0.8, 0, 0.95, 0, 0, 0, 0.8, 0, 0.95, 0, 0, 0, 0.8, 0, 0.95, 0, 0, 0);

        var canvas = new GameObject("High Rarity Result Canvas", typeof(Canvas));
        try
        {
            var view = canvas.AddComponent(Type("WeaponBoxView"));
            Call(view, "ConfigureStage", prefab.GetComponent(Type("WeaponBoxStage")));
            Call(view, "Initialize", Game, canvas.transform, TMP_Settings.defaultFontAsset, (Action)(() => { }), null);
            Call(view, "Open", Items[boxId]);
            Call(view, "SetQuantity", 10);
            Call(view, "Submit");

            var result = Field(view, "result");
            Assert.That(Convert.ToInt32(Property(result, "HighestRarity")), Is.EqualTo(4));
            var visuals = (Component)Field(view, "visuals");
            var world = visuals.transform.Find("Summon World");
            var beam = world.Find("Beam Quad").GetComponent<RawImage>();
            var ground = world.Find("Ground Glow").GetComponent<RawImage>();
            var runes = world.Find("Summoning Circle/Outer Runes").GetComponent<RawImage>();
            var chronicle = new Color32(255, 196, 119, 255);

            Call(visuals, "Render", 1.19f);
            Assert.That((Color32)beam.material.GetColor("_BeamTint"), Is.EqualTo((Color32)Color.white));
            foreach (float phase in new[] { 1.20f, 1.35f })
            {
                Call(visuals, "Render", phase);
                Assert.That((Color32)beam.material.GetColor("_BeamTint"), Is.EqualTo(chronicle));
                Assert.That((Color32)ground.color, Is.EqualTo(new Color32(255, 196, 119, (byte)Mathf.RoundToInt(0.62f * 255))));
                Assert.That(runes.color.g, Is.GreaterThan(runes.color.b));
            }

            yield return new WaitForSecondsRealtime(2.9f);

            var resultView = Field(view, "resultView");
            var grid = (GridLayoutGroup)Property(resultView, "Grid");
            var scroll = (ScrollRect)Property(resultView, "Scroll");
            Assert.That(scroll.viewport.GetComponent<RectMask2D>().isActiveAndEnabled, Is.True);
            Assert.That(grid.constraintCount, Is.EqualTo(3));
            Assert.That(grid.transform.childCount, Is.EqualTo(10));
            var glows = grid.GetComponentsInChildren<MaskableGraphic>().Where(g => g.name == "SDF Outer Glow").ToArray();
            Assert.That(glows, Has.Length.EqualTo(6));
            Assert.That(glows.All(glow => glow.TryGetComponent<CanvasRenderer>(out _)), Is.True);
            var uniqueCard = grid.transform.GetChild(1);
            var chronicleCard = grid.transform.GetChild(2);
            var unique = new Color32(208, 164, 255, 255);
            Assert.That((Color32)uniqueCard.GetComponent<Image>().color, Is.EqualTo(unique));
            Assert.That((Color32)uniqueCard.Find("SDF Outer Glow").GetComponent<Graphic>().color, Is.EqualTo(unique));
            Assert.That((Color32)chronicleCard.GetComponent<Image>().color, Is.EqualTo(chronicle));
            Assert.That((Color32)chronicleCard.Find("SDF Outer Glow").GetComponent<Graphic>().color, Is.EqualTo(chronicle));
            Assert.That(grid.transform.Cast<Transform>().All(card => card.GetComponent<CanvasGroup>().alpha == 1f), Is.True);
            var uniqueGlow = uniqueCard.Find("SDF Outer Glow").GetComponent<Graphic>().material;
            var chronicleGlow = chronicleCard.Find("SDF Outer Glow").GetComponent<Graphic>().material;
            Assert.That(uniqueGlow.IsKeywordEnabled("CARD_GLOW_CHRONICLE"), Is.False);
            Assert.That(chronicleGlow.IsKeywordEnabled("CARD_GLOW_CHRONICLE"), Is.True);
            float glowTime = chronicleGlow.GetFloat("_EffectTime");
            Call(resultView, "Update", 0.1f);
            Assert.That(chronicleGlow.GetFloat("_EffectTime"), Is.EqualTo(glowTime + 0.13f).Within(0.0001f));
            Assert.That(uniqueGlow.GetFloat("_EffectTime"), Is.EqualTo(chronicleGlow.GetFloat("_EffectTime")));

            ((RectTransform)Field(view, "results")).Find("확인").GetComponent<Button>().onClick.Invoke();
            Assert.That(Property(view, "IsOpen"), Is.False);
            Assert.That(Weapons, Has.Count.EqualTo(10));
        }
        finally { Object.Destroy(canvas); }
    }

#endif

#if UNITY_EDITOR
    [UnityTest]
    public IEnumerator TestMenuGrantsTheSelectedRegisteredBox()
    {
        const string selectedId = "WeaponBox.TestUniqueMaster";
        const string selectedName = "[테스트] 유니크~마스터 무기 랜덤 박스";
        var selectedBox = Items[selectedId];

        var canvas = new GameObject("Test Canvas", typeof(Canvas));
        try
        {
            var host = new GameObject("Test Overlay", typeof(RectTransform));
            host.transform.SetParent(canvas.transform, false);
            host.SetActive(false);
            var menu = new GameObject("Test Menu", typeof(RectTransform));
            menu.transform.SetParent(host.transform, false);
            var boxMenu = Activator.CreateInstance(Type("TestWeaponBoxMenu"), BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { menu.transform, TMP_Settings.defaultFontAsset }, null);
            host.SetActive(true);

            menu.transform.Find("상자 지급").GetComponent<Button>().onClick.Invoke();
            var dropdown = (TMP_Dropdown)Field(boxMenu, "dropdown");
            int selected = dropdown.options.FindIndex(option => option.text == selectedName);
            Assert.That(selected, Is.GreaterThanOrEqualTo(0));
            Assert.That(dropdown.options.Select(option => option.text), Is.EquivalentTo(new[]
            {
                "커먼~레어 무기 랜덤 박스", "커먼~유니크 무기 랜덤 박스", "레어~크로니클 무기 랜덤 박스", selectedName
            }));
            yield return null;
            Canvas.ForceUpdateCanvases();
            dropdown.Show();
            var list = dropdown.transform.Find("Dropdown List");
            Assert.That(list, Is.Not.Null);
            var option = list.GetComponentsInChildren<Toggle>()
                .Single(toggle => toggle.GetComponentInChildren<TMP_Text>().text == selectedName);
            option.isOn = true;
            Assert.That(dropdown.value, Is.EqualTo(selected));
            ((Button)Field(boxMenu, "grant")).onClick.Invoke();

            Assert.That(Materials.Cast<object>(), Is.EqualTo(new[] { selectedBox }));
            Assert.That(File.ReadAllText(Path.Combine(DirectoryPath, "User Data0.json")), Does.Contain(selectedId));
            Assert.That(Weapons, Is.Empty);
            Call(Field(Game, "userDataManager"), "GetItems", selectedId, 3);
            SetRolls(0, 0, 0.25, 0, 0.5, 0, 0.75, 0);
            var result = Open(Call(Boxes, "Prepare", selectedBox), 4);
            Assert.That(Cards(result).Select(card => Convert.ToInt32(Property(Field(card, "Weapon"), "Rarity"))),
                Is.EqualTo(new[] { 3, 4, 5, 6 }));
            yield return null;
        }
        finally { Object.Destroy(canvas); }
    }
#endif
}
