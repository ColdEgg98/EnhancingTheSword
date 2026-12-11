using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using Traits;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class TraitScreen : MonoBehaviour
{
    internal static readonly Color Ink = new(0.95f, 0.94f, 0.89f);
    internal static readonly Color Muted = new(0.72f, 0.77f, 0.79f);
    internal static readonly Color Accent = new(0.84f, 0.69f, 0.42f);
    internal static readonly Color Surface = new(0.10f, 0.13f, 0.16f);
    internal static readonly Color Panel = new(0.16f, 0.21f, 0.24f);

    [SerializeField] private RectTransform screenPrefab;
    [SerializeField] private TraitNodeView nodePrefab;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Button entry;
    [SerializeField] private TextMeshProUGUI entryLabel;
    [SerializeField] private Sprite entryBadgeSprite;

    private readonly Dictionary<string, float> scrollPositions = new(StringComparer.Ordinal);
    private TraitTreeView tree;
    private TraitCategoryTabs tabs;
    private string[] categories;
    private string category;
    private TraitService service;
    private InputActions forgeInput;
    private EnhanceSword enhanceSword;
    private InputAction cancel;
    private Button apply;
    private Button reset;
    private RectTransform entryBadge;
    private TextMeshProUGUI entryBadgeCount;
    private TextMeshProUGUI summary;
    private TextMeshProUGUI status;
    private TMP_Text dirtyNotice;
    private RectTransform screen;
    private RectTransform safeFrame;
    private RectTransform details;
    private RectTransform viewport;
    private RectTransform modal;
    private RectTransform modalFrame;
    private TraitDetailsView detailsView;
    private TextMeshProUGUI modalMessage;
    private TraitTreeScroll treeScroll;
    private RectTransform modalButtons;
    private Button[] choices;
    private TextMeshProUGUI[] choiceLabels;
    private TraitEditSession session;
    private string selected;
    private Rect lastSafe;
    private Vector2 lastScreenSize;
    private int cancelFrame = -1;

    private void Start()
    {
        service = GameManager.Instance.traitService;
        forgeInput = FindAnyObjectByType<InputActions>();
        enhanceSword = FindAnyObjectByType<EnhanceSword>();
        cancel = FindAnyObjectByType<InputSystemUIInputModule>()?.cancel?.action;
        if (cancel != null)
            cancel.performed += CancelInput;

        entryLabel.text = "특성";
        BuildEntryBadge();
        service.Changed += Refresh;
        Refresh();
    }

    private void BuildEntryBadge()
    {
        entryBadge = Box("Trait points badge", entry.transform);
        entryBadge.anchorMin = entryBadge.anchorMax = Vector2.one;
        entryBadge.pivot = new Vector2(1, 0.5f);
        entryBadge.anchoredPosition = new Vector2(-8, -14);

        var background = entryBadge.gameObject.AddComponent<Image>();
        background.sprite = entryBadgeSprite;
        background.type = Image.Type.Sliced;
        background.pixelsPerUnitMultiplier = 0.4f;
        background.color = new Color32(190, 30, 53, 255);
        background.raycastTarget = false;

        entryBadgeCount = Text("Count", entryBadge, font, "", 26, TextAlignmentOptions.Center);
        entryBadgeCount.color = Color.white;
        entryBadgeCount.fontStyle = FontStyles.Bold;
        entryBadgeCount.fontSizeMin = 16;
        entryBadgeCount.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(entryBadgeCount.rectTransform, 6, 6, 2, 2);
    }

    private void Update()
    {
        if (safeFrame == null)
            return;
        Rect safe = PhoneLayout.ContentArea(Screen.safeArea);
        var size = new Vector2(Screen.width, Screen.height);
        if (safe != lastSafe || size != lastScreenSize)
        {
            LayoutSafeFrame(safeFrame, safe, size);
            LayoutSafeFrame(modalFrame, safe, size);
            lastSafe = safe;
            lastScreenSize = size;
            if (session != null && selected != null)
            {
                RefreshDetails();
                RevealSelection();
            }
        }
    }

    private static void LayoutSafeFrame(RectTransform frame, Rect safe, Vector2 screenSize)
    {
        if (screenSize.x <= 0 || screenSize.y <= 0 || safe.width <= 0 || safe.height <= 0)
            return;
        float scale = Mathf.Max(0.25f, Mathf.Min(safe.width / 390f, safe.height / 480f));
        frame.anchorMin = frame.anchorMax = new Vector2(safe.center.x / screenSize.x, safe.center.y / screenSize.y);
        frame.sizeDelta = safe.size / scale;
        frame.anchoredPosition = Vector2.zero;
        Canvas.ForceUpdateCanvases();
        var parent = (RectTransform)frame.parent;
        frame.localScale = new Vector3(scale * parent.rect.width / screenSize.x, scale * parent.rect.height / screenSize.y, 1);
    }

    public void Open()
    {
        if (session != null || service == null || !service.CanEdit || GameManager.Instance.currentData?.pendingEnhancement != null || (enhanceSword != null && enhanceSword.isEnhancing))
            return;

        if (screen == null)
            BuildScreen();

        session = new TraitEditSession(service.Catalog, service.Progress);
        selected = null;
        scrollPositions.Clear();
        details.gameObject.SetActive(false);
        modal.gameObject.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(null);
        screen.gameObject.SetActive(true);
        ShowCategory(categories.FirstOrDefault());
        forgeInput?.SetTraitScreenOpen(true);
        SetStatus("");
        Refresh();
    }

    private void BuildScreen()
    {
        screen = Instantiate(screenPrefab, transform, false);
        Stretch(screen);
        var overlay = screen.gameObject.AddComponent<Canvas>();
        overlay.overrideSorting = true;
        overlay.sortingOrder = 200;
        screen.gameObject.AddComponent<GraphicRaycaster>();
        screen.gameObject.AddComponent<Image>().color = Surface;
        safeFrame = (RectTransform)screen.Find("Safe Area");
        LayoutSafeFrame(safeFrame, PhoneLayout.ContentArea(Screen.safeArea), new Vector2(Screen.width, Screen.height));

        var header = (RectTransform)safeFrame.Find("Header");
        Band(header, top: true, 0, 60);
        var back = MakeButton(header, "‹  뒤로", RequestBack, out _).GetComponent<RectTransform>();
        back.anchorMin = back.anchorMax = new Vector2(0, 0.5f);
        back.sizeDelta = new Vector2(80, 42);
        back.anchoredPosition = new Vector2(55, 0);
        var title = Text("Title", header, font, "특성", 25, TextAlignmentOptions.Left);
        Stretch(title.rectTransform, 108, 12);
        summary = Text("Points", header, font, "", 15, TextAlignmentOptions.Right);
        summary.color = Accent;
        Stretch(summary.rectTransform, 182, 16);

        var tabBar = (RectTransform)safeFrame.Find("Category Tabs");
        Band(tabBar, true, 60, 55);
        tabBar.offsetMin += new Vector2(8, 0);
        tabBar.offsetMax -= new Vector2(8, 0);
        categories = service.Catalog.Definitions.OrderBy(item => item.DisplayOrder)
            .ThenBy(item => item.Id, StringComparer.Ordinal).Select(item => item.Category).Distinct().ToArray();
        tabs = new TraitCategoryTabs(tabBar, font, categories, SelectCategory);

        var treeArea = (RectTransform)safeFrame.Find("Tree Area");
        Stretch(treeArea, 11, 11, 121, 90);
        var scroll = (RectTransform)treeArea.Find("Scroll View");
        treeScroll = scroll.gameObject.AddComponent<TraitTreeScroll>();
        treeScroll.scrollSensitivity = 24;
        treeScroll.BackgroundTapped = HideDetails;
        viewport = (RectTransform)scroll.Find("Viewport");
        viewport.gameObject.AddComponent<Image>().color = Surface;
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = (RectTransform)viewport.Find("Content");
        Band(content, true, 0, 0);
        treeScroll.viewport = viewport;
        treeScroll.content = content;
        var treeBody = (RectTransform)content.Find("Tree");
        treeScroll.Bind((RectTransform)content.Find("Dynamic Top Spacer"), treeBody);
        tree = new TraitTreeView(treeBody, font, screen.GetComponent<TraitTreePresentation>());

        details = (RectTransform)treeArea.Find("Detail Overlay");
        Band(details, true, 0, 150);
        detailsView = TraitDetailsView.Build(details, font, HideDetails, InvestSelected, ReturnSelected);

        var footer = (RectTransform)safeFrame.Find("Footer");
        Band(footer, top: false, 0, 89);
        status = Text("Editing status", footer, font, "", 13, TextAlignmentOptions.Center);
        status.color = Muted;
        Band(status.rectTransform, true, 0, 19);
        dirtyNotice = Text("Unapplied changes", footer, font, "적용되지 않은 변경 사항이 있습니다.", 14, TextAlignmentOptions.Center);
        dirtyNotice.color = Accent;
        Band(dirtyNotice.rectTransform, true, 19, 21);
        reset = MakeButton(footer, "전체 초기화", AskReset, out _);
        apply = MakeButton(footer, "적용", () => Apply(close: false), out _);
        BottomAction(reset.GetComponent<RectTransform>(), false);
        BottomAction(apply.GetComponent<RectTransform>(), true);

        modal = BuildModal();
    }

    internal static void Band(RectTransform target, bool top, float offset, float height)
    {
        float y = top ? 1f : 0f;
        target.anchorMin = new Vector2(0, y);
        target.anchorMax = new Vector2(1, y);
        target.pivot = new Vector2(0.5f, y);
        target.sizeDelta = new Vector2(0, height);
        target.anchoredPosition = new Vector2(0, top ? -offset : offset);
    }

    private static void BottomAction(RectTransform target, bool right)
    {
        target.anchorMin = new Vector2(right ? 0.5f : 0f, 0f);
        target.anchorMax = new Vector2(right ? 1f : 0.5f, 0f);
        target.offsetMin = new Vector2(right ? 5 : 14, 6);
        target.offsetMax = new Vector2(right ? -14 : -5, 46);
    }

    private void SelectCategory(string next)
    {
        if (session == null || modal.gameObject.activeSelf || next == category)
            return;
        ClearSelection(false);
        if (category != null)
            scrollPositions[category] = treeScroll.NormalPosition;
        SetStatus("");
        ShowCategory(next);
        Refresh();
    }

    private void ShowCategory(string next)
    {
        category = next;
        tabs.Show(next);
        float height = tree.Build(service.Catalog, next, nodePrefab, Pick);
        Canvas.ForceUpdateCanvases();
        float? position = next != null && scrollPositions.TryGetValue(next, out float saved) ? saved : null;
        treeScroll.Show(height, position);
    }

    private RectTransform BuildModal()
    {
        var root = (RectTransform)screen.Find("Confirmation");
        Stretch(root);
        root.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.07f, 0.8f);
        modalFrame = Box("Safe confirmation area", root);
        LayoutSafeFrame(modalFrame, PhoneLayout.ContentArea(Screen.safeArea), new Vector2(Screen.width, Screen.height));
        var card = Box("Confirmation card", modalFrame);
        card.sizeDelta = new Vector2(366, 152);
        card.gameObject.AddComponent<Image>().color = Panel;
        modalMessage = Text("Confirmation message", card, font, "", 17, TextAlignmentOptions.Center);
        Stretch(modalMessage.rectTransform, 12, 12, 12, 62);
        modalButtons = Box("Choices", card);
        Band(modalButtons, top: false, 8, 46);
        choices = new Button[3];
        choiceLabels = new TextMeshProUGUI[choices.Length];
        for (int i = 0; i < choices.Length; i++)
            choices[i] = MakeButton(modalButtons, "", null, out choiceLabels[i]);
        var modalCanvas = root.gameObject.AddComponent<Canvas>();
        modalCanvas.overrideSorting = true;
        modalCanvas.sortingOrder = 201;
        root.gameObject.AddComponent<GraphicRaycaster>();
        return root;
    }

    private void Pick(string id)
    {
        if (session == null || modal.gameObject.activeSelf || tree.FindNode(id) == null)
            return;
        if (selected == id)
            InvestSelected();
        else
        {
            selected = id;
            SetStatus("");
            details.gameObject.SetActive(true);
            tree.Select(id);
            Refresh();
        }
    }

    private void InvestSelected()
    {
        if (selected == null || modal.gameObject.activeSelf)
            return;
        if (session.TryInvest(selected, service.Progress))
        {
            SetStatus("");
            RefreshDraft(true);
        }
        else
            SetStatus("이 특성에 투자할 수 없습니다.");
    }

    private void ReturnSelected()
    {
        if (selected == null || modal.gameObject.activeSelf)
            return;
        if (session.TryReturn(selected, out var blocked))
        {
            SetStatus("");
            RefreshDraft(true);
            return;
        }

        tree.PlayBlocked(selected, blocked);
        if (blocked.Contains(selected))
            detailsView.PlayBlocked();
        var otherCategories = blocked.Select(id => service.Catalog.TryGet(id, out var trait) ? trait : null)
            .Where(trait => trait != null && trait.Category != category).Select(trait => trait.Name).ToArray();
        if (otherCategories.Length != 0)
            SetStatus($"해금 조건을 잃는 특성: {string.Join(", ", otherCategories)}");
        else
            SetStatus(blocked.Count > 0 ? "반환하면 투자한 특성의 해금 조건을 잃습니다." : "이번 편집에서 투자한 포인트만 반환할 수 있습니다.");
    }

    private void HideDetails()
    {
        if (selected != null && !modal.gameObject.activeSelf)
            ClearSelection(true);
    }

    private void ClearSelection(bool animate)
    {
        selected = null;
        tree.Select(null);
        details.gameObject.SetActive(false);
        treeScroll.RemoveSpacer(animate);
    }

    private void RevealSelection()
    {
        var node = tree.FindNode(selected);
        if (node != null)
            treeScroll.Reveal((RectTransform)node.transform, detailsView.Height);
    }

    public void RequestBack()
    {
        if (session == null || cancelFrame == Time.frameCount)
            return;
        cancelFrame = Time.frameCount;
        if (modal.gameObject.activeSelf)
            modal.gameObject.SetActive(false);
        else if (selected != null)
            HideDetails();
        else if (session.IsDirty)
            Ask("변경 사항을 적용하고 닫을까요?",
                ("적용", () => Apply(close: true)), ("폐기", Close), ("계속 편집", () => { }));
        else
            Close();
    }

    private void CancelInput(InputAction.CallbackContext context) => RequestBack();

    private void AskReset()
    {
        if (!session.TryGetResetCost(out long cost))
            return;
        Ask($"{service.Progress.Spent} PT를 반환합니다.\n새 빌드를 적용하면 {StrUtiity.ToWonFormat(cost)}가 차감됩니다.",
            ("초기화", () =>
            {
                session.BeginReset();
                ClearSelection(true);
                SetStatus("초기화 편집 중");
                RefreshDraft(true);
            }),
            ("취소", () => { }));
    }

    private void Ask(string message, params (string Label, Action Click)[] options)
    {
        modalMessage.text = message;
        for (int i = 0; i < choices.Length; i++)
        {
            var button = choices[i];
            button.gameObject.SetActive(i < options.Length);
            button.onClick.RemoveAllListeners();
            if (i >= options.Length)
                continue;
            var option = options[i];
            choiceLabels[i].text = option.Label;
            var bounds = button.GetComponent<RectTransform>();
            bounds.anchorMin = new Vector2((float)i / options.Length, 0);
            bounds.anchorMax = new Vector2((float)(i + 1) / options.Length, 1);
            bounds.offsetMin = new Vector2(4, 0);
            bounds.offsetMax = new Vector2(-4, 0);
            button.onClick.AddListener(() => { modal.gameObject.SetActive(false); option.Click(); });
        }
        EventSystem.current?.SetSelectedGameObject(null);
        modal.gameObject.SetActive(true);
    }

    private void Apply(bool close)
    {
        if (!session.IsDirty)
            return;
        if (!service.TryApply(session, out string error))
        {
            SetStatus(error);
            return;
        }
        if (close)
            Close();
        else
        {
            session = new TraitEditSession(service.Catalog, service.Progress);
            SetStatus("특성을 적용했습니다.");
            Refresh();
        }
    }

    private void Close()
    {
        ClearSelection(false);
        tree.StopEffects();
        session = null;
        screen.gameObject.SetActive(false);
        forgeInput?.SetTraitScreenOpen(false);
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private void Refresh()
    {
        entry.interactable = service.CanEdit;
        int available = service.Progress?.Available ?? 0;
        entryBadge.gameObject.SetActive(available > 0);
        if (available > 0)
        {
            string count = available.ToString();
            entryBadgeCount.text = count;
            entryBadge.sizeDelta = new Vector2(Mathf.Clamp(count.Length * 16 + 18, 42, 142), 40);
        }
        if (session != null)
            RefreshDraft(false);
    }

    private void RefreshDraft(bool animate)
    {
        summary.text = $"미사용 {session.Available(service.Progress)} PT";
        bool dirty = session.IsDirty;
        apply.interactable = dirty;
        apply.image.color = dirty ? new Color(0.39f, 0.30f, 0.18f) : Panel;
        dirtyNotice.gameObject.SetActive(dirty);
        reset.interactable = session.TryGetResetCost(out _);
        if (tree.Refresh(session, animate))
            GameManager.Instance.soundManager?.PlayFixedPitchSFX("WellDone");
        if (RefreshDetails())
            RevealSelection();
    }

    private bool RefreshDetails()
    {
        if (selected == null || !service.Catalog.TryGet(selected, out var trait))
            return false;
        int rank = session.Rank(selected);
        int floor = session.IsReset ? 0 : service.Progress.Ranks.TryGetValue(selected, out int saved) ? saved : 0;
        float maxHeight = Mathf.Min(safeFrame.rect.height * 0.40f, viewport.rect.height - TraitTreeView.CardHeight - TraitTreeScroll.SelectionClearance - 8);
        return detailsView.Show(trait, tree.StageName(trait), rank, rank > floor, session.Available(service.Progress),
            session.UnmetRequirements(trait).ToArray(), maxHeight);
    }

    private void SetStatus(string message) => status.text = message;

    private void OnDisable()
    {
        if (session != null)
            Close();
    }

    private void OnDestroy()
    {
        if (service != null)
            service.Changed -= Refresh;
        if (cancel != null)
            cancel.performed -= CancelInput;
        if (session != null)
            forgeInput?.SetTraitScreenOpen(false);
    }

    private Button MakeButton(Transform parent, string name, Action clicked, out TextMeshProUGUI label) =>
        MakeButton(parent, font, name, clicked, out label);

    internal static Button MakeButton(Transform parent, TMP_FontAsset font, string name, Action clicked, out TextMeshProUGUI label)
    {
        var frame = Box(name, parent);
        var image = frame.gameObject.AddComponent<Image>();
        image.color = Panel;
        var button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.disabledColor = new Color(0.57f, 0.58f, 0.59f, 0.76f);
        button.colors = colors;
        if (clicked != null)
            button.onClick.AddListener(() => clicked());
        label = Text("Label", frame, font, name, 16, TextAlignmentOptions.Center);
        Stretch(label.rectTransform, 3, 3);
        return button;
    }

    internal static RectTransform Box(string name, Transform parent)
    {
        var box = new GameObject(name, typeof(RectTransform));
        box.layer = parent.gameObject.layer;
        var rect = box.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    internal static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, string value,
        float fontSize, TextAlignmentOptions alignment)
    {
        var label = Box(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font;
        label.fontSize = fontSize;
        label.fontSizeMin = fontSize - 3;
        label.fontSizeMax = fontSize;
        label.enableAutoSizing = true;
        label.alignment = alignment;
        label.text = value;
        label.color = Ink;
        label.raycastTarget = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        return label;
    }

    internal static void Stretch(RectTransform rect, float left = 0, float right = 0, float top = 0, float bottom = 0)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

}
