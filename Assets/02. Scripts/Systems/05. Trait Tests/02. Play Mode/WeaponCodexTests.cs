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
using UnityEngine.EventSystems;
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
    public IEnumerator BottomIconsUnlockInFixedOrderAndRestoreWithoutRepeatingToasts()
    {
        const string shopToast = "상점에 갈 수 있게 되었습니다.";
        const string traitToast = "특성 기능을 해금하였습니다.";
        const string codexToast = "도감을 확인할 수 있게 되었습니다.";
        ConfigureCatalog(5);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Acquire(1), Is.True);

        var root = new GameObject("Bottom icons test", typeof(Canvas));
        root.SetActive(false);
        var toastTarget = AddChild("Toast target");
        toastTarget.tag = "ToastPopupTarget";
        var factory = root.AddComponent(Type("UIFactory"));
        var toastPrefabs = (IList)Activator.CreateInstance(factory.GetType()
            .GetField("UIBaseprefabs", BindingFlags.Instance | BindingFlags.NonPublic).FieldType);
        var toastPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/01. MessageUI/ToastUI.prefab");
        toastPrefabs.Add(toastPrefab.GetComponent(Type("ToastPopupUI")));
        SetField(factory, "UIBaseprefabs", toastPrefabs);
        var uiManager = Owner.AddComponent(Type("UIManager"));
        SetField(uiManager, "UIFactory", factory);
        SetField(Game, "uiManager", uiManager);

        var forgeCanvas = AddChild("Forge", typeof(Canvas)).GetComponent<Canvas>();
        var shopCanvas = AddChild("Shop", typeof(Canvas)).GetComponent<Canvas>();
        shopCanvas.gameObject.SetActive(false);
        var wipe = AddChild("Wipe", typeof(RawImage), Type("PlayPatternWipe"));
        var grid = AddChild("Button grid", typeof(GridLayoutGroup));
        ((RectTransform)grid.transform).sizeDelta = new Vector2(600, 100);
        var layout = grid.GetComponent<GridLayoutGroup>();
        layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        layout.constraintCount = 4;
        layout.childAlignment = TextAnchor.MiddleCenter;
        var regions = grid.AddComponent(Type("NowRegion"));
        SetField(regions, "nowCanvas", forgeCanvas);
        var icons = new[] { "GoForge", "GoShop", "GoTrait", "GoAchieve" }.Select(name =>
        {
            var icon = new GameObject(name, typeof(RectTransform));
            icon.transform.SetParent(grid.transform, false);
            return icon;
        }).ToArray();
        var forgeButton = AddRegionButton(icons[0], forgeCanvas);
        var shopButton = AddRegionButton(icons[1], shopCanvas);

        try
        {
            Assert.That(icons.All(icon => icon.activeSelf), Is.True);
            root.SetActive(true);
            Assert.That(icons.All(icon => !icon.activeSelf), Is.True);
            yield return null;
            CheckVisible();
            Assert.That(Toasts(), Is.Empty);

            Assert.That(Call(Service, "TryGrantTestPoints", 2), Is.EqualTo(true));
            CheckVisible();
            Assert.That(Call(Service, "TryGrantTestPoints", 1), Is.EqualTo(true));
            CheckVisible(2);
            CheckCentered(2);
            Assert.That(Toasts(), Is.EqualTo(new[] { traitToast }));

            ReplaceSaveWriter((_, _) => throw new IOException("unlock write failed"));
            LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
            Assert.That(Acquire(4), Is.False);
            CheckVisible(2);
            Assert.That(Toasts(), Is.EqualTo(new[] { traitToast }));
            ReplaceSaveWriter(Write);

            Assert.That(Acquire(4), Is.True);
            CheckVisible(1, 2);
            CheckCentered(1, 2);
            Assert.That(Toasts(), Is.EquivalentTo(new[] { traitToast, shopToast }));
            yield return null;
            shopButton.onClick.Invoke();
            Assert.That(shopCanvas.isActiveAndEnabled, Is.True);
            Assert.That(forgeCanvas.isActiveAndEnabled, Is.False);
            CheckVisible(0, 1, 2);
            CheckCentered(0, 1, 2);
            yield return null;
            forgeButton.onClick.Invoke();
            Assert.That(forgeCanvas.isActiveAndEnabled, Is.True);
            Assert.That(shopCanvas.isActiveAndEnabled, Is.False);

            Assert.That(Acquire(5), Is.True);
            CheckVisible(0, 1, 2, 3);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)grid.transform);
            var positions = icons.Select(icon => ((RectTransform)icon.transform).anchoredPosition).ToArray();
            Assert.That(positions.Select(position => position.x), Is.Ordered);
            Assert.That(positions.Select(position => position.y).Distinct().Count(), Is.EqualTo(1));

            Assert.That(Acquire(4, 5), Is.True);
            Assert.That(LoadSlot(1), Is.True);
            CheckVisible();
            Assert.That(LoadSlot(), Is.True);
            CheckVisible(0, 1, 2, 3);
            Assert.That(Toasts(), Is.EquivalentTo(new[] { traitToast, shopToast, codexToast }));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }

        GameObject AddChild(string name, params Type[] components)
        {
            var child = new GameObject(name, new[] { typeof(RectTransform) }.Concat(components).ToArray());
            child.transform.SetParent(root.transform, false);
            return child;
        }

        Button AddRegionButton(GameObject icon, Canvas destination)
        {
            var button = icon.AddComponent<Button>();
            var navigation = icon.AddComponent(Type("GoRegion"));
            SetField(navigation, "targetCanva", destination);
            SetField(navigation, "playPatternWipe", wipe.GetComponent(Type("PlayPatternWipe")));
            return button;
        }

        void CheckVisible(params int[] expected) => Assert.That(
            Enumerable.Range(0, icons.Length).Where(index => icons[index].activeInHierarchy), Is.EqualTo(expected));

        void CheckCentered(params int[] visible)
        {
            var rect = (RectTransform)grid.transform;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rect);
            Assert.That(visible.Average(index => ((RectTransform)icons[index].transform).anchoredPosition.x),
                Is.EqualTo(rect.rect.width / 2f).Within(0.01f));
        }

        string[] Toasts() => toastTarget.GetComponentsInChildren<TextMeshProUGUI>().Select(label => label.text).ToArray();
    }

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
        SetField(screen, "font", AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath("49e186a941c41234f9f5a0b3fbefcb8b")));
        try
        {
            canvasObject.SetActive(true);
            yield return null;
            button.onClick.Invoke();
            yield return null;
            var grids = canvasObject.GetComponentsInChildren<GridLayoutGroup>();
            var grid = grids[0];
            Assert.That(grids.Select(section => section.transform.childCount), Is.EqualTo(new[] { 3, 3, 4, 4, 3, 2, 1 }));
            Assert.That(grids.All(section => section.constraintCount == 4), Is.True);
            Assert.That(grid.cellSize.y / grid.cellSize.x, Is.EqualTo(1.25f).Within(0.001));
            Assert.That(grids.SelectMany(section => section.GetComponentsInChildren<Image>()).Where(image => image.name == "Weapon Image")
                .All(image => image.preserveAspect), Is.True);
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

    [UnityTest]
    public IEnumerator AnchorsKeepTheListStableAndApplySectionFiltersAndSorts()
    {
        ConfigureCatalog(20, true);
        Assert.That(LoadSlot(), Is.True);
        Assert.That(Acquire(1, 4, 5), Is.True);
        var canvasObject = new GameObject("Codex test canvas", typeof(Canvas), typeof(GraphicRaycaster));
        canvasObject.SetActive(false);
        canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var events = new GameObject("Codex test events", typeof(EventSystem));
        var screen = canvasObject.AddComponent(Type("CodexScreen"));
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/05. Weapon Codex/CodexScreen.prefab");
        SetField(screen, "screenPrefab", prefab.GetComponent<RectTransform>());
        SetField(screen, "font", AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GUIDToAssetPath("49e186a941c41234f9f5a0b3fbefcb8b")));
        try
        {
            canvasObject.SetActive(true);
            yield return null;
            Call(screen, "Open");
            yield return new WaitForSecondsRealtime(0.25f);
            var weapons = Field(screen, "weapons");
            var safe = (RectTransform)Field(screen, "safeFrame");
            safe.localScale *= Mathf.Min(safe.rect.width / 390, safe.rect.height / 844);
            safe.sizeDelta = new Vector2(390, 844);
            Call(weapons, "SetSafeArea", safe);
            yield return null;
            LayoutRebuilder.ForceRebuildLayoutImmediate(safe);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)Field(weapons, "host"));
            Call(weapons, "Layout");
            var list = (ScrollRect)Field(weapons, "scroll");
            var dropdown = Field(weapons, "dropdown");
            var overlay = (RectTransform)Field(dropdown, "overlay");
            var panel = (RectTransform)Field(dropdown, "panel");
            var optionScroll = (ScrollRect)Field(dropdown, "scroll");
            var rarity = safe.GetComponentsInChildren<Button>().Single(item => item.name == "모든 희귀도");
            var sort = safe.GetComponentsInChildren<Button>().Single(item => item.name == "번호 ↑");
            var blocker = overlay.Find("Outside Click Blocker");
            var book = safe.GetComponentsInChildren<Image>().Single(item => item.name == "수집 현황 Icon");
            var chest = safe.GetComponentsInChildren<Image>().Single(item => item.name == "수집 보상 Icon");
            Assert.That(AssetDatabase.GetAssetPath(book.sprite), Does.EndWith("T_Icon_Book.png.png"));
            Assert.That(AssetDatabase.GetAssetPath(chest.sprite), Does.EndWith("T_Icon_TreasureChest.png.png"));
            Assert.That(book.preserveAspect && chest.preserveAspect, Is.True);
            Assert.That(book.rectTransform.rect.size, Is.EqualTo(chest.rectTransform.rect.size));
            Assert.That(blocker.GetComponent<Image>().color.a, Is.Zero);
            Assert.That(overlay.GetComponentsInChildren<Image>(true).Where(item => item.sprite != null)
                .All(item => item.sprite.texture.width > 0), Is.True);
            Assert.That(panel.GetComponent<Image>().sprite.border.x, Is.EqualTo(39));
            Assert.That(rarity.spriteState.pressedSprite.name, Does.Contain("Pressed"));
            Assert.That(rarity.GetComponent<RectTransform>().rect.height, Is.EqualTo(44));
            Assert.That(list.content.GetComponentsInChildren<TMP_Text>().Where(label => label.name == "Label")
                .All(label => label.overflowMode == TextOverflowModes.Ellipsis), Is.True);

            Button[] Options() => optionScroll.content.GetComponentsInChildren<Button>();
            void Choose(Button anchor, int index)
            {
                anchor.onClick.Invoke();
                Options()[index].onClick.Invoke();
                Canvas.ForceUpdateCanvases();
            }
            void Click(Vector2 point, string expectedTarget = null)
            {
                var pointer = new PointerEventData(events.GetComponent<EventSystem>()) { position = point };
                var hits = new List<RaycastResult>();
                events.GetComponent<EventSystem>().RaycastAll(pointer, hits);
                Assert.That(hits, Is.Not.Empty);
                if (expectedTarget != null)
                    Assert.That(hits[0].gameObject.name, Is.EqualTo(expectedTarget),
                        string.Join(", ", hits.Select(hit => $"{hit.gameObject.name} (depth {hit.depth}, order {hit.sortingOrder})")));
                pointer.pointerPressRaycast = hits[0];
                Assert.That(ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler), Is.Not.Null);
            }
            Vector2 Center(Component component)
            {
                var rect = (RectTransform)component.transform;
                return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            }

            Canvas.ForceUpdateCanvases();
            yield return null;
            Assert.That(list.viewport.rect.width, Is.EqualTo(390).Within(0.01f));
            list.verticalNormalizedPosition = 0.73f;
            var initialRect = list.viewport.rect;
            var initialPosition = list.viewport.position;
            var initialScroll = list.verticalNormalizedPosition;
            rarity.onClick.Invoke();
            Assert.That(Options().Select(button => button.name), Is.EqualTo(new[]
                { "전체", "커먼", "언커먼", "레어", "유니크", "크로니클", "신화", "마스터" }));
            Assert.That(Options()[0].transform.Find("Selection Check").GetComponent<Image>().sprite, Is.Not.Null);
            Assert.That(Options()[0].image.sprite.name, Does.Contain("Selected"));
            Assert.That(Options()[0].GetComponentInChildren<TMP_Text>().fontSizeMin, Is.EqualTo(15));
            Assert.That(rarity.transform.Find("Chevron").GetComponent<Image>().sprite.name, Does.Contain("Up"));
            yield return null;
            Click(Center(sort), blocker.name);
            Assert.That(Options().Length, Is.EqualTo(4));
            yield return null;
            Click(Center(sort), blocker.name);
            Assert.That(overlay.gameObject.activeSelf, Is.False);
            rarity.onClick.Invoke();
            yield return null;
            Click(Center(safe.GetComponentsInChildren<Button>().Single(item => item.name == "미발견")), blocker.name);
            Assert.That(overlay.gameObject.activeSelf, Is.False);
            Assert.That(Convert.ToInt32(Field(weapons, "discovery")), Is.Zero);
            Assert.That(list.viewport.rect, Is.EqualTo(initialRect));
            Assert.That(list.viewport.position, Is.EqualTo(initialPosition));
            Assert.That(list.verticalNormalizedPosition, Is.EqualTo(initialScroll).Within(0.001));
            Assert.That(list.content.GetComponentsInChildren<GridLayoutGroup>(), Has.Length.EqualTo(7));
            list.verticalNormalizedPosition = 1;
            Canvas.ForceUpdateCanvases();
            var firstCard = list.content.GetComponentInChildren<GridLayoutGroup>().GetComponentInChildren<Button>();
            sort.onClick.Invoke();
            yield return null;
            Click(Center(firstCard), blocker.name);
            Assert.That(overlay.gameObject.activeSelf, Is.False);
            Assert.That(Property(Field(screen, "detail"), "IsOpen"), Is.False);
            rarity.onClick.Invoke();
            Call(screen, "RequestBack");
            Assert.That(overlay.gameObject.activeSelf, Is.False);
            Assert.That(list.gameObject.activeInHierarchy, Is.True);

            Choose(rarity, 3);
            Assert.That(rarity.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("레어"));
            Assert.That(list.content.GetComponentsInChildren<GridLayoutGroup>().Single().transform.parent.name, Is.EqualTo("레어 Section"));
            safe.GetComponentsInChildren<Button>().Single(item => item.name == "발견").onClick.Invoke();
            Assert.That(list.content.GetComponentsInChildren<GridLayoutGroup>(), Is.Empty);
            Assert.That(list.viewport.Find("Empty").gameObject.activeInHierarchy, Is.True);
            safe.GetComponentsInChildren<Button>().Single(item => item.name == "전체").onClick.Invoke();
            Choose(rarity, 0);
            for (int index = 0; index < 4; index++)
            {
                Choose(sort, index);
                var sections = list.content.GetComponentsInChildren<GridLayoutGroup>();
                bool descending = index == 1 || index == 3;
                Assert.That(sections[0].transform.parent.name, Is.EqualTo(descending ? "마스터 Section" : "커먼 Section"));
                var uncommon = sections.Single(item => item.transform.parent.name == "언커먼 Section").transform;
                Assert.That(uncommon.GetComponentsInChildren<TMP_Text>().Select(label => label.text).Where(name => name.StartsWith("검")),
                    Is.EqualTo(index == 1 ? new[] { "검 5", "검 4" } : new[] { "검 4", "검 5" }));
            }
            Assert.That(Acquire(23), Is.True);
            Canvas.ForceUpdateCanvases();
            Assert.That(list.content.GetComponentsInChildren<GridLayoutGroup>()[0].transform.parent.name, Is.EqualTo("히든 Section"));
            Assert.That(safe.GetComponentsInChildren<TMP_Text>().Single(item => item.name == "Count").text, Is.EqualTo("4 / 21"));

            safe.sizeDelta = new Vector2(390, 390);
            Call(weapons, "SetSafeArea", safe);
            yield return null;
            LayoutRebuilder.ForceRebuildLayoutImmediate(safe);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)Field(weapons, "host"));
            Call(weapons, "Layout");
            rarity.onClick.Invoke();
            Assert.That(Options().Last().name, Is.EqualTo("히든"));
            Assert.That(((Image)Field(dropdown, "pointer")).rectTransform.localScale.y, Is.EqualTo(-1));
            var dropdownSafe = (RectTransform)panel.parent;
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            Assert.That(corners.Select(corner => dropdownSafe.InverseTransformPoint(corner).y),
                Is.All.InRange(dropdownSafe.rect.yMin - 0.01f, dropdownSafe.rect.yMax + 0.01f));
            Assert.That(optionScroll.content.rect.height, Is.GreaterThan(optionScroll.viewport.rect.height));
            optionScroll.verticalNormalizedPosition = 0;
            Canvas.ForceUpdateCanvases();
            yield return null;
            Click(Center(Options().Last()));
            Assert.That(rarity.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("히든"));

            sort.onClick.Invoke();
            Call(screen, "OpenTab", true);
            Assert.That(overlay.gameObject.activeSelf, Is.False);
            Assert.That(safe.Find("Content Host/Achievement Tab Host").gameObject.activeInHierarchy, Is.True);
            Call(screen, "OpenTab", false);
            var claim = (Button)Field(weapons, "claim");
            var claimHeight = (LayoutElement)Field(weapons, "claimHeight");
            Assert.That(claimHeight.preferredHeight, Is.EqualTo(56));
            ReplaceSaveWriter((_, _) => throw new IOException("codex UI claim"));
            LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
            claim.onClick.Invoke();
            yield return null;
            yield return null;
            Assert.That(Progress.Earned, Is.Zero);
            Assert.That(Property(Codex, "HasAlert"), Is.EqualTo(true));
            Assert.That(claimHeight.preferredHeight, Is.EqualTo(56));
            ReplaceSaveWriter(Write);
            claim.onClick.Invoke();
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(Progress.Earned, Is.EqualTo(1));
            Assert.That(claimHeight.preferredHeight, Is.Zero);
            sort.onClick.Invoke();
            ((Behaviour)screen).enabled = false;
            Assert.That(overlay.gameObject.activeSelf, Is.False);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(canvasObject);
            UnityEngine.Object.DestroyImmediate(events);
        }
    }
#endif
}
