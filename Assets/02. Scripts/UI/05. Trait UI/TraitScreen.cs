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
    private static readonly Color Surface = new(0.10f, 0.13f, 0.16f);
    private static readonly Color Panel = new(0.16f, 0.21f, 0.24f);
    private const float NodeWidth = 138;
    private const float ColumnPitch = 155;
    private const float RowPitch = 88;

    [SerializeField] private RectTransform screenPrefab;
    [SerializeField] private TraitNodeView nodePrefab;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Button entry;
    [SerializeField] private TextMeshProUGUI entryLabel;
    [SerializeField] private Sprite entryBadgeSprite;

    private readonly Dictionary<string, TraitNodeView> nodes = new(StringComparer.Ordinal);
    private TraitService service;
    private InputActions forgeInput;
    private EnhanceSword enhanceSword;
    private InputAction cancel;
    private Button apply;
    private Button reset;
    private Button minus;
    private Button plus;
    private RectTransform entryBadge;
    private TextMeshProUGUI entryBadgeCount;
    private TextMeshProUGUI summary;
    private TextMeshProUGUI status;
    private TextMeshProUGUI detailText;
    private RectTransform screen;
    private RectTransform safeFrame;
    private RectTransform details;
    private RectTransform viewport;
    private RectTransform grid;
    private RectTransform modal;
    private RectTransform modalFrame;
    private TraitDetailsView detailsView;
    private TextMeshProUGUI modalMessage;
    private ScrollRect treeScroll;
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
        Rect safe = Screen.safeArea;
        var size = new Vector2(Screen.width, Screen.height);
        if (safe != lastSafe || size != lastScreenSize)
        {
            LayoutSafeFrame(safeFrame, safe, size);
            LayoutSafeFrame(modalFrame, safe, size);
            lastSafe = safe;
            lastScreenSize = size;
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
        frame.localScale = new Vector3(scale, scale, 1);
    }

    public void Open()
    {
        if (session != null || GameManager.Instance.currentData?.pendingEnhancement != null || service == null || !service.CanEdit || (enhanceSword != null && enhanceSword.isEnhancing))
            return;

        if (screen == null)
            BuildScreen();

        session = new TraitEditSession(service.Catalog, service.Progress);
        selected = null;
        details.gameObject.SetActive(false);
        modal.gameObject.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(null);
        screen.gameObject.SetActive(true);
        foreach (var trait in service.Catalog.Definitions)
            nodes[trait.Id].RefreshIcon(trait.IconAddress);
        Canvas.ForceUpdateCanvases();
        treeScroll.verticalNormalizedPosition = 0f;
        forgeInput?.SetTraitScreenOpen(true);
        UpdateDetailsVisibility();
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
        safeFrame = Box("Safe area", screen);
        LayoutSafeFrame(safeFrame, Screen.safeArea, new Vector2(Screen.width, Screen.height));

        var header = Box("Header", safeFrame);
        Band(header, top: true, 0, 64);
        var back = MakeButton(header, "‹  뒤로", RequestBack, out _).GetComponent<RectTransform>();
        back.anchorMin = back.anchorMax = new Vector2(0, 0.5f);
        back.sizeDelta = new Vector2(80, 42);
        back.anchoredPosition = new Vector2(55, 0);
        var title = Text("Title", header, font, "특성", 25, TextAlignmentOptions.Left);
        Stretch(title.rectTransform, 108, 12);
        summary = Text("Points", header, font, "", 15, TextAlignmentOptions.Right);
        summary.color = Accent;
        Stretch(summary.rectTransform, 182, 16);

        var scroll = Box("Trait tree", safeFrame);
        Stretch(scroll, 14, 14, 72, 84);
        var scrollRect = treeScroll = scroll.gameObject.AddComponent<ScrollRect>();
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 22;
        viewport = Box("Viewport", scroll);
        Stretch(viewport);
        viewport.gameObject.AddComponent<Image>().color = new Color(0.08f, 0.11f, 0.13f);
        viewport.gameObject.AddComponent<RectMask2D>();
        grid = Box("Grid", viewport);
        grid.anchorMin = grid.anchorMax = new Vector2(0, 1);
        grid.pivot = new Vector2(0, 1);
        scrollRect.viewport = viewport;
        scrollRect.content = grid;
        BuildTree();
        scrollRect.normalizedPosition = new Vector2(0, 1);

        details = Box("Details", safeFrame);
        Band(details, top: true, 68, 151);
        details.gameObject.AddComponent<Image>().color = Panel;
        detailText = Text("Trait details", details, font, "", 16, TextAlignmentOptions.TopLeft);
        Stretch(detailText.rectTransform, 18, 112, 9, 21);
        plus = MakeButton(details, "+", InvestSelected, out _);
        PositionOnRight(plus.GetComponent<RectTransform>(), 33, 48);
        minus = MakeButton(details, "−", ReturnSelected, out _);
        PositionOnRight(minus.GetComponent<RectTransform>(), 83, 48);
        var handle = Text("Dismiss details", details, font, "⌃", 16, TextAlignmentOptions.Center).rectTransform;
        Band(handle, top: false, 0, 24);
        handle.GetComponent<TMP_Text>().raycastTarget = true;
        detailsView = handle.gameObject.AddComponent<TraitDetailsView>();
        detailsView.Dismiss = HideDetails;
        detailsView.BindFeedback(details);

        var footer = Box("Editing actions", safeFrame);
        Band(footer, top: false, 0, 74);
        status = Text("Editing status", footer, font, "", 14, TextAlignmentOptions.Center);
        status.color = Accent;
        Band(status.rectTransform, top: true, 0, 24);
        reset = MakeButton(footer, "전체 초기화", AskReset, out _);
        apply = MakeButton(footer, "적용", () => Apply(close: false), out _);
        BottomAction(reset.GetComponent<RectTransform>(), false);
        BottomAction(apply.GetComponent<RectTransform>(), true);
        apply.image.color = new Color(0.31f, 0.26f, 0.17f);

        modal = BuildModal();
    }

    private static void Band(RectTransform target, bool top, float offset, float height)
    {
        float y = top ? 1f : 0f;
        target.anchorMin = new Vector2(0, y);
        target.anchorMax = new Vector2(1, y);
        target.pivot = new Vector2(0.5f, y);
        target.sizeDelta = new Vector2(0, height);
        target.anchoredPosition = new Vector2(0, top ? -offset : offset);
    }

    private static void PositionOnRight(RectTransform target, float x, float y)
    {
        target.anchorMin = target.anchorMax = Vector2.one;
        target.sizeDelta = new Vector2(44, 44);
        target.anchoredPosition = new Vector2(-x, -y);
    }

    private static void BottomAction(RectTransform target, bool right)
    {
        target.anchorMin = new Vector2(right ? 0.5f : 0f, 0f);
        target.anchorMax = new Vector2(right ? 1f : 0.5f, 0f);
        target.offsetMin = new Vector2(right ? 5 : 14, 6);
        target.offsetMax = new Vector2(right ? -14 : -5, 46);
    }

    private void BuildTree()
    {
        var ordered = service.Catalog.Definitions
            .OrderBy(item => item.DisplayOrder).ThenBy(item => item.Id, StringComparer.Ordinal).ToArray();
        var categories = ordered.Select(item => item.Category).Distinct().ToArray();
        var thresholds = ordered.Select(item => item.RequiredSpentPoints).Distinct().OrderByDescending(value => value).ToArray();
        var positions = new Dictionary<string, Vector2>(StringComparer.Ordinal);
        const float left = 64;
        const float firstRow = 85;
        float nextRow = firstRow;
        foreach (int threshold in thresholds)
        {
            int extraRows = 1;
            Place(Text("Threshold", grid, font, $"{threshold} PT", 14, TextAlignmentOptions.Center).rectTransform,
                new Vector2(33, -nextRow), 54, 34);

            for (int column = 0; column < categories.Length; column++)
            {
                var group = ordered.Where(item => item.RequiredSpentPoints == threshold &&
                    item.Category == categories[column]).ToArray();
                extraRows = Mathf.Max(extraRows, group.Length);
                for (int i = 0; i < group.Length; i++)
                    positions[group[i].Id] = new Vector2(left + NodeWidth / 2 + column * ColumnPitch, -nextRow - i * RowPitch);
            }
            nextRow += extraRows * RowPitch;
        }

        for (int column = 0; column < categories.Length; column++)
            Place(Text("Category", grid, font, categories[column], 16, TextAlignmentOptions.Center).rectTransform,
                new Vector2(left + NodeWidth / 2 + column * ColumnPitch, -24), NodeWidth, 34);
        grid.sizeDelta = new Vector2(Mathf.Max(360, left + categories.Length * ColumnPitch), nextRow - 32);

        foreach (var trait in ordered)
        {
            foreach (string prerequisite in trait.PrerequisiteIds)
                Connect(positions[prerequisite], positions[trait.Id]);
        }
        foreach (var trait in ordered)
        {
            var node = Instantiate(nodePrefab, grid, false);
            node.name = $"Trait {trait.Id}";
            Place((RectTransform)node.transform, positions[trait.Id], NodeWidth, 62);
            node.Bind(font, trait.IconAddress, () => Pick(trait.Id));
            nodes.Add(trait.Id, node);
        }
    }

    private void Connect(Vector2 from, Vector2 to)
    {
        var connector = Box("Prerequisite", grid);
        Vector2 delta = to - from;
        Place(connector, (from + to) / 2, delta.magnitude, 2);
        connector.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        var line = connector.gameObject.AddComponent<Image>();
        line.color = new Color(0.63f, 0.53f, 0.37f);
        line.raycastTarget = false;
    }

    private RectTransform BuildModal()
    {
        var root = Box("Confirmation", screen);
        Stretch(root);
        root.gameObject.AddComponent<Image>().color = new Color(0.03f, 0.05f, 0.07f, 0.8f);
        modalFrame = Box("Safe confirmation area", root);
        LayoutSafeFrame(modalFrame, Screen.safeArea, new Vector2(Screen.width, Screen.height));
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
        if (modal.gameObject.activeSelf)
            return;
        if (selected == id)
            InvestSelected();
        else
        {
            selected = id;
            SetStatus("");
            UpdateDetailsVisibility();
            Refresh();
        }
    }

    private void InvestSelected()
    {
        if (selected == null || modal.gameObject.activeSelf)
            return;
        SetStatus(session.TryInvest(selected, service.Progress) ? "" : "이 특성에 투자할 수 없습니다.");
        Refresh();
    }

    private void ReturnSelected()
    {
        if (selected == null || modal.gameObject.activeSelf)
            return;
        if (session.TryReturn(selected, out var blocked))
            SetStatus("");
        else
        {
            foreach (string id in blocked)
                nodes[id].PlayBlocked();
            if (blocked.Contains(selected))
                detailsView.PlayBlocked();
            SetStatus(blocked.Count > 0 ? "반환하면 투자한 특성의 해금 조건을 잃습니다." : "이번 편집에서 투자한 포인트만 반환할 수 있습니다.");
        }
        Refresh();
    }

    private void HideDetails()
    {
        selected = null;
        UpdateDetailsVisibility();
        Refresh();
    }

    private void UpdateDetailsVisibility()
    {
        details.gameObject.SetActive(selected != null);
        Stretch((RectTransform)viewport.parent, 14, 14, selected == null ? 72 : 226, 84);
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
                HideDetails();
                SetStatus("초기화 편집 중");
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
        session = null;
        selected = null;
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
        if (session == null)
            return;

        summary.text = $"미사용 {session.Available(service.Progress)} PT\n전체 투자 {session.Spent} PT";
        apply.interactable = session.IsDirty;
        reset.interactable = session.TryGetResetCost(out _);
        foreach (var trait in service.Catalog.Definitions)
        {
            int rank = session.Rank(trait.Id);
            var requirements = session.UnmetRequirements(trait).ToArray();
            bool unlocked = requirements.Length == 0;
            string state = !string.IsNullOrEmpty(trait.PendingReason) ? "준비 중" : !unlocked ? "잠금" : rank == trait.MaxRank ? "마스터" : rank > 0 ? "투자됨" :
                session.Available(service.Progress) > 0 ? "투자 가능" : "포인트 부족";
            nodes[trait.Id].Show(trait.Name, state, rank, trait.MaxRank, unlocked, selected == trait.Id);
            if (selected != trait.Id)
                continue;

            detailText.text = $"<b>{trait.Name}</b>  {rank}/{trait.MaxRank}\n{trait.Description}";
            if (trait.RankDescriptions?.Count == trait.MaxRank)
            {
                int shownRank = Mathf.Min(rank + 1, trait.MaxRank);
                detailText.text += $"\n{(rank == trait.MaxRank ? "마스터" : "다음 단계")} · {trait.RankDescriptions[shownRank - 1]}";
            }
            if (!unlocked)
                detailText.text += "\n" + string.Join("\n", requirements);
            plus.interactable = unlocked && rank < trait.MaxRank && session.Available(service.Progress) > 0;
            int floor = session.IsReset ? 0 : service.Progress.Ranks.TryGetValue(trait.Id, out int saved) ? saved : 0;
            minus.interactable = rank > floor;
        }
    }

    private void SetStatus(string message) => status.text = message;

    private void OnDestroy()
    {
        if (service != null)
            service.Changed -= Refresh;
        if (cancel != null)
            cancel.performed -= CancelInput;
        if (session != null)
            forgeInput?.SetTraitScreenOpen(false);
    }

    private Button MakeButton(Transform parent, string name, Action clicked, out TextMeshProUGUI label)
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

    private static void Place(RectTransform rect, Vector2 position, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(width, height);
    }
}
