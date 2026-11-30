#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Traits;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public class TraitUITests : TraitGameFixture
{
    [UnityTest]
    public IEnumerator FirstPointUnlocksEntryAndDraftSurvivesDetailDismissal()
    {
        var canvas = new GameObject("Trait test canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        try
        {
            var host = Mount(canvas, out var entry, out var label, out var goTrait);

            Assert.That(LoadSlot(), Is.True);
            yield return null;
            var click = new PointerEventData(null) { button = PointerEventData.InputButton.Left };
            var badge = (RectTransform)Field(host, "entryBadge");
            var badgeCount = (TextMeshProUGUI)Field(host, "entryBadgeCount");
            Assert.That(entry.interactable, Is.False);
            Assert.That(label.text, Is.EqualTo("특성"));
            Assert.That(badge.parent, Is.EqualTo(entry.transform));
            Assert.That(badge.anchorMax, Is.EqualTo(Vector2.one));
            Assert.That(badge.gameObject.activeSelf, Is.False);
            entry.OnPointerClick(click);
            Assert.That(Field(host, "screen"), Is.Null);
            Assert.That(canvas.transform.Find("Trait entry placement"), Is.Null);

            Assert.That(Call(Service, "QueueAward", Achievement("no points", 0)), Is.EqualTo(0));
            Assert.That(entry.interactable, Is.False);

            var data = Field(Game, "currentData");
            SetField(Field(data, "previewData"), "isUsed", true);
            ((IList)Field(data, "myAchievementRefs")).Add("fund");
            Assert.That(Call(Service, "QueueAward", Achievement("fund", 1)), Is.EqualTo(1));
            ReplaceSaveWriter((_, _) => throw new IOException("triggered"));
            LogAssert.Expect(LogType.Error, new Regex("슬롯 0 저장 실패"));
            Assert.That(Call(Service, "SaveCurrentGame"), Is.EqualTo(false));
            Assert.That(entry.interactable, Is.False);
            Assert.That(label.text, Is.EqualTo("특성"));
            Assert.That(badge.gameObject.activeSelf, Is.False);

            ReplaceSaveWriter(Write);
            Assert.That(Call(Service, "SaveCurrentGame"), Is.EqualTo(true));
            Assert.That(entry.interactable, Is.True);
            Assert.That(label.text, Is.EqualTo("특성"));
            Assert.That(badge.gameObject.activeSelf, Is.True);
            Assert.That(badgeCount.text, Is.EqualTo("1"));
            Assert.That(LoadSlot(1), Is.True);
            Assert.That(entry.interactable, Is.False);
            Assert.That(badge.gameObject.activeSelf, Is.False);
            Assert.That(LoadSlot(), Is.True);
            Assert.That(entry.interactable, Is.True);
            Assert.That(badge.gameObject.activeSelf, Is.True);
            Assert.That(badgeCount.text, Is.EqualTo("1"));
            entry.OnPointerClick(click);
            Assert.That(((RectTransform)Field(host, "screen")).gameObject.activeSelf, Is.True);

            Click(canvas, "강화");
            var firstNode = canvas.GetComponentsInChildren<Button>(true).Single(button =>
                button.name == "Trait precision");
            var treeScroll = (ScrollRect)Field(host, "treeScroll");
            Assert.That(treeScroll.horizontal, Is.False);
            Assert.That(treeScroll.verticalNormalizedPosition, Is.LessThan(0.01f));
            var viewportSize = treeScroll.viewport.rect.size;
            firstNode.onClick.Invoke();
            Assert.That(((RectTransform)Field(host, "details")).gameObject.activeSelf, Is.True);
            Assert.That(treeScroll.viewport.rect.size, Is.EqualTo(viewportSize));
            firstNode.onClick.Invoke();
            Assert.That(Progress.Spent, Is.Zero);
            Assert.That(badgeCount.text, Is.EqualTo("1"));

            var drag = ((Component)Field(host, "detailsView")).gameObject;
            var pointer = new PointerEventData(null) { pointerId = 2, position = new Vector2(50, 50) };
            ExecuteEvents.Execute(drag, pointer, ExecuteEvents.beginDragHandler);
            pointer.position = new Vector2(50, 250);
            ExecuteEvents.Execute(drag, pointer, ExecuteEvents.endDragHandler);
            Assert.That(((RectTransform)Field(host, "details")).gameObject.activeSelf, Is.False);
            Assert.That(((Button)Field(host, "apply")).interactable, Is.True);
            Assert.That(((TMP_Text)Field(host, "dirtyNotice")).gameObject.activeSelf, Is.True);

            treeScroll.verticalNormalizedPosition = 0.45f;
            Click(canvas, "경제");
            Assert.That(canvas.GetComponentsInChildren<Button>().Any(button => button.name == "Trait cost"), Is.True);
            Assert.That(treeScroll.verticalNormalizedPosition, Is.LessThan(0.01f));
            Click(canvas, "강화");
            Assert.That(treeScroll.verticalNormalizedPosition, Is.EqualTo(0.45f).Within(0.02f));
            Assert.That(((Button)Field(host, "apply")).interactable, Is.True);

            treeScroll.verticalNormalizedPosition = 1;
            Click(canvas, "Trait guarantee");
            var spacer = treeScroll.content.Find("Dynamic Top Spacer").GetComponent<RectTransform>();
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(spacer.rect.height, Is.GreaterThan(0));
            var panel = (RectTransform)Field(host, "details");
            Vector3[] panelCorners = new Vector3[4];
            Vector3[] cardCorners = new Vector3[4];
            panel.GetWorldCorners(panelCorners);
            canvas.GetComponentsInChildren<Button>().Single(button => button.name == "Trait guarantee")
                .GetComponent<RectTransform>().GetWorldCorners(cardCorners);
            Assert.That(cardCorners[1].y, Is.LessThanOrEqualTo(panelCorners[0].y + 0.01f));
            Call(host, "RequestBack");
            Assert.That(panel.gameObject.activeSelf, Is.False);
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(spacer.rect.height, Is.Zero.Within(0.001f));

            Call(host, "RequestBack");
            Assert.That(((RectTransform)Field(host, "modal")).gameObject.activeSelf, Is.True);
            var choices = (Button[])Field(host, "choices");
            choices[2].onClick.Invoke();
            ((Button)Field(host, "apply")).onClick.Invoke();
            Assert.That(Progress.Spent, Is.EqualTo(1));
            Assert.That(((TMP_Text)Field(host, "dirtyNotice")).gameObject.activeSelf, Is.False);
            Assert.That(label.text, Is.EqualTo("특성"));
            Assert.That(badge.gameObject.activeSelf, Is.False);
            Assert.That(entry.interactable, Is.True);
            yield return null;
            Call(host, "RequestBack");
            Assert.That(((RectTransform)Field(host, "screen")).gameObject.activeSelf, Is.False);
            Assert.That(goTrait.activeInHierarchy, Is.True);
        }
        finally
        {
            canvas.SetActive(false);
            Object.DestroyImmediate(canvas);
        }
    }

    [UnityTest]
    public IEnumerator CatalogRendersFiveTiersAndAllSoulUltimateDependencies()
    {
        var loader = new GameObject("Trait catalog test");
        loader.SetActive(false);
        var canvas = new GameObject("Trait test canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        try
        {
            var loading = loader.AddComponent(Type("LoadingHandler"));
            Call(loading, "LoadTraits", Resources.Load<TextAsset>("Data/TraitCatalog").text);
            var catalog = (TraitCatalog)Field(loading, "traitCatalog");
            var extra = Enumerable.Range(0, 6).Select(i => new TraitDefinition
            {
                Id = $"layout-{i}", Name = $"테스트 {i}", Category = i < 5 ? "테스트 A" : "테스트 B",
                MaxRank = 1, DisplayOrder = 1000 + i
            });
            Call(Service, "SetCatalog", new TraitCatalog(catalog.Definitions.Concat(extra), catalog.ResetCostPerPoint));
            LoadAndFund(22);
            var host = Mount(canvas, out _, out _, out _);

            yield return null;
            Call(host, "Open");
            CollectionAssert.AreEqual(new[] { "궁극  •  0/20 PT", "심화  •  0/12 PT", "전문  •  0/7 PT",
                "숙련  •  0/3 PT", "기초  •  해금 완료" }, StageLabels(canvas));
            Assert.That(canvas.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("Trait ")), Is.EqualTo(12));
            Assert.That(canvas.GetComponentsInChildren<Transform>().Count(item => item.name.EndsWith(" → enh_flow")), Is.Zero);

            Click(canvas, "영혼");
            CollectionAssert.AreEqual(new[] { "궁극  •  0/16 PT", "심화  •  0/10 PT", "전문  •  0/7 PT",
                "숙련  •  0/3 PT", "기초  •  해금 완료" }, StageLabels(canvas));
            Assert.That(canvas.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("Trait ")), Is.EqualTo(13));
            var edges = canvas.GetComponentsInChildren<Graphic>().Where(graphic =>
                graphic.name.StartsWith("soul_eternal → ")).ToArray();
            Assert.That(edges.Length, Is.EqualTo(3));
            Assert.That(edges.All(graphic => !graphic.raycastTarget), Is.True);

            var ultimate = canvas.GetComponentsInChildren<Button>().Single(button => button.name == "Trait soul_devour");
            var card = (RectTransform)ultimate.transform;
            Assert.That(card.rect.width / card.rect.height, Is.EqualTo(0.75f).Within(0.001f));
            Assert.That(ultimate.transform.Find("Visuals/Interior/Lock").gameObject.activeSelf, Is.True);
            ultimate.onClick.Invoke();
            var details = (RectTransform)Field(host, "details");
            Assert.That(details.GetComponentsInChildren<TMP_Text>().Any(label =>
                label.text.Contains("전체 투자 16 PT 필요") && label.text.Contains("영겁의 영혼 마스터 필요")), Is.True);
            var draft = (TraitEditSession)Field(host, "session");
            foreach (string id in new[] { "enh_basic", "enh_practice", "enh_concentration", "soul_blessing", "soul_fortitude" })
                for (int rank = 0; rank < 3; rank++)
                    Assert.That(draft.TryInvest(id, Progress), Is.True);
            Call(host, "RefreshDraft", false);
            Assert.That(StageLabels(canvas)[0], Is.EqualTo("궁극  •  15/16 PT"));

            Assert.That(draft.TryInvest("soul_endure", Progress), Is.True);
            Call(host, "RefreshDraft", true);
            Assert.That(StageLabels(canvas)[0], Is.EqualTo("궁극  •  해금 완료"));
            Assert.That(ultimate.transform.Find("Visuals/Interior/Lock").gameObject.activeSelf, Is.True);
            Assert.That(draft.TryInvest("soul_eternal", Progress), Is.True);
            Call(host, "RefreshDraft", true);
            Assert.That(ultimate.transform.Find("Visuals/Interior/Lock").gameObject.activeSelf, Is.False);
            Assert.That(Progress.Spent, Is.Zero);

            var screen = (RectTransform)Field(host, "screen");
            Assert.That(screen.Find("Safe Area/Category Tabs").GetComponentsInChildren<Button>().Length, Is.EqualTo(4));
            Click(canvas, "테스트 A");
            var wrapped = canvas.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Trait layout-"))
                .Select(button => (RectTransform)button.transform).ToArray();
            Assert.That(wrapped.Length, Is.EqualTo(5));
            Assert.That(wrapped.Count(rect => rect.anchoredPosition.y == wrapped[0].anchoredPosition.y), Is.EqualTo(4));
            Assert.That(wrapped.All(rect => rect.rect.size == wrapped[0].rect.size), Is.True);
        }
        finally
        {
            canvas.SetActive(false);
            Object.DestroyImmediate(canvas);
            Object.DestroyImmediate(loader);
        }
    }

    [UnityTest]
    public IEnumerator ProbabilityPanelOpensExistingEffectCardAndUpdatesAfterWarmup()
    {
        var canvas = new GameObject("Probability test canvas", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        try
        {
            Call(Service, "SetCatalog", new TraitCatalog(new[]
            {
                new TraitDefinition
                {
                    Id = "enh_warmup", Name = "예열", Description = "유지 결과로 예열 발동", Category = "강화", MaxRank = 1,
                    Effects = new() { new TraitEffect { Kind = TraitEffectKind.Warmup, Amount = 1 } }
                }
            }, 100));
            LoadAndFund();
            var edit = Edit();
            Assert.That(edit.TryInvest("enh_warmup", Progress), Is.True);
            Assert.That(Apply(edit), Is.True);
            var weapon = System.Activator.CreateInstance(Type("Weapon"));
            SetProperty(weapon, "Index", 2);
            SetProperty(weapon, "Probability", 30f);
            var runtime = (TraitRuntimeState)Field(Field(Game, "currentData"), "traitRuntime");
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            runtime.warmUntil = now + 8000;
            runtime.warmReadyAt = now + 38000;

            var panel = new GameObject("Probability Box", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvas.transform, false);
            ((RectTransform)panel.transform).sizeDelta = new Vector2(512, 106);
            var legacyLabel = new GameObject("Legacy Probability", typeof(RectTransform), typeof(TextMeshProUGUI))
                .GetComponent<TextMeshProUGUI>();
            legacyLabel.transform.SetParent(panel.transform, false);
            legacyLabel.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/03. Font/NanumSquareNeoOTF-Hv SDF.asset");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/04. Trait UI/TraitNode.prefab");
            var view = canvas.AddComponent(Type("EnhancementProbabilityView"));
            Call(view, "Initialize", legacyLabel, prefab.GetComponent(Type("TraitNodeView")));
            var capture = Type("EnhancementProbability").GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic);
            void Display()
            {
                var odds = Call(Game, "GetAttemptOdds", weapon, 0f, now);
                var snapshot = capture.Invoke(null, new[] { Game, weapon, odds, (object)now, false, null, false });
                Call(view, "Show", snapshot, snapshot);
            }
            Display();
            yield return null;

            Assert.That(legacyLabel.enabled, Is.False);
            var success = panel.transform.Find("Enhancement Probability/성공");
            Assert.That(success.Find("Percentage/Text").GetComponent<TMP_Text>().text, Is.EqualTo("33.3%"));
            Assert.That(success.Find("Trait Icons/Trait").gameObject.activeSelf, Is.True);
            panel.GetComponent<Button>().OnPointerClick(new PointerEventData(null) { button = PointerEventData.InputButton.Left });
            yield return null;

            var overlay = canvas.transform.Find("Enhancement Trait Details");
            Assert.That(overlay.gameObject.activeSelf, Is.True);
            var card = overlay.GetComponentInChildren(Type("TraitNodeView"));
            Assert.That(card, Is.Not.Null);
            var cardSize = ((RectTransform)card.transform).rect.size;
            Assert.That(cardSize.x / cardSize.y, Is.EqualTo(0.75).Within(1e-4));
            var cardText = card.GetComponentsInChildren<TMP_Text>().Select(label => label.text).ToArray();
            Assert.That(cardText, Does.Contain("예열"));
            Assert.That(cardText.Any(line => line.Contains("성공 +3.3%p")), Is.True);

            runtime.warmUntil = now;
            Display();
            Assert.That(success.Find("Percentage/Text").GetComponent<TMP_Text>().text, Is.EqualTo("30%"));
            Assert.That(success.Find("Trait Icons/Trait").gameObject.activeSelf, Is.False);
            Assert.That(card.GetComponentsInChildren<TMP_Text>().Any(label => label.text.Contains("대기")), Is.True);
            Click(canvas, "Close");
            Assert.That(overlay.gameObject.activeSelf, Is.False);

            var panelRect = (RectTransform)panel.transform;
            panelRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 260);
            Call(view, "ShowUnavailable", "모루 레벨이 부족합니다!\n상점에서 모루를 강화하세요.");
            Canvas.ForceUpdateCanvases();
            var warning = (TMP_Text)Field(view, "unavailable");
            warning.ForceMeshUpdate();
            Assert.That(warning.rectTransform.rect.width, Is.EqualTo(232).Within(0.01));
            Assert.That(warning.isTextTruncated, Is.False);
        }
        finally
        {
            canvas.SetActive(false);
            Object.DestroyImmediate(canvas);
        }
    }

    private static string[] StageLabels(GameObject canvas) => canvas.GetComponentsInChildren<TMP_Text>()
        .Where(label => label.name == "Stage status").Select(label => label.text).ToArray();

    private static Component Mount(GameObject canvas, out Button entry, out TextMeshProUGUI label, out GameObject goTrait)
    {
        var host = canvas.AddComponent(Type("TraitScreen"));
        var screenPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/04. Trait UI/TraitScreen.prefab");
        var nodePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/06. Prefab/04. Trait UI/TraitNode.prefab");
        Assert.That(screenPrefab, Is.Not.Null);
        Assert.That(nodePrefab, Is.Not.Null);
        SetField(host, "screenPrefab", screenPrefab.GetComponent<RectTransform>());
        SetField(host, "nodePrefab", nodePrefab.GetComponent(Type("TraitNodeView")));
        string path = AssetDatabase.GUIDToAssetPath("49e186a941c41234f9f5a0b3fbefcb8b");
        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        SetField(host, "font", font);

        goTrait = new GameObject("GoTrait", typeof(RectTransform));
        goTrait.transform.SetParent(canvas.transform, false);
        var icon = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(Button));
        icon.transform.SetParent(goTrait.transform, false);
        entry = icon.GetComponent<Button>();
        entry.interactable = false;
        entry.onClick.AddListener(() => Call(host, "Open"));
        label = new GameObject("Text (TMP)", typeof(RectTransform), typeof(TextMeshProUGUI))
            .GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(goTrait.transform, false);
        label.font = font;
        SetField(host, "entry", entry);
        SetField(host, "entryLabel", label);
        return host;
    }

    private static void Click(GameObject canvas, string objectName) =>
        canvas.GetComponentsInChildren<Button>().Single(button => button.name == objectName).onClick.Invoke();
}
#endif
