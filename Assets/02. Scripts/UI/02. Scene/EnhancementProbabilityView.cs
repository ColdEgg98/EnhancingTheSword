using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

internal sealed class EnhancementProbabilityView : MonoBehaviour
{
    private static readonly string[] ResultNames = { "성공", "유지", "하락", "파괴" };
    private static readonly Color[] ResultColors =
    {
        new Color32(144, 233, 164, 255), new Color32(169, 222, 255, 255),
        new Color32(255, 196, 119, 255), new Color32(255, 98, 98, 255)
    };
    private const float CardWidth = 138;
    private const float CardHeight = CardWidth * 4 / 3;

    private readonly RectTransform[] segments = new RectTransform[4];
    private readonly TMP_Text[] percentages = new TMP_Text[4];
    private readonly TMP_Text[] outcomes = new TMP_Text[4];
    private readonly IconChip[,] chips = new IconChip[4, 2];
    private readonly Button[] more = new Button[4];
    private readonly TMP_Text[] moreLabels = new TMP_Text[4];
    private readonly List<(string Id, RectTransform Card, TMP_Text Summary)> cards = new();
    private readonly List<EnhancementProbability.Effect> detailEffects = new();
    private EnhancementProbability shown, live;
    private TMP_FontAsset font;
    private TMP_Text note, status, unavailable, empty;
    private RectTransform panel, layout, overlay, safeFrame, cardViewport, cardContent;
    private Canvas canvas;
    private GridLayoutGroup grid;
    private ScrollRect scroll;
    private Button panelButton;
    private TraitNodeView cardPrefab;
    private InputActions input;
    private long displayedSecond = long.MinValue;
    private float panelWidth, panelBottom, lastScale;
    private bool compact;
    private Rect lastSafeArea;
    private Vector2 lastScreenSize;

    internal void Initialize(TextMeshProUGUI oldLabel, TraitNodeView prefab)
    {
        font = oldLabel.font;
        cardPrefab = prefab;
        oldLabel.enabled = false;
        panel = (RectTransform)oldLabel.transform.parent;
        panelWidth = panel.sizeDelta.x;
        panelBottom = panel.anchoredPosition.y - panel.sizeDelta.y * panel.pivot.y;
        panel.anchoredPosition += Vector2.up * (144 - panel.sizeDelta.y) / 2;
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 144);
        canvas = panel.GetComponentInParent<Canvas>();
        panelButton = panel.gameObject.AddComponent<Button>();
        panelButton.targetGraphic = panel.GetComponent<Image>();
        panelButton.transition = Selectable.Transition.None;
        panelButton.onClick.AddListener(OpenDetails);

        layout = TraitScreen.Box("Enhancement Probability", panel);
        TraitScreen.Stretch(layout, 12, 12, 8, 8);
        var bar = Row(layout, "Segmented Bar", 2, 9);
        for (int i = 0; i < ResultNames.Length; i++)
        {
            segments[i] = TraitScreen.Box(ResultNames[i], bar);
            Surface(segments[i], ResultColors[i], false);

            var column = TraitScreen.Box(ResultNames[i], layout);
            column.anchorMin = new Vector2(i / 4f, 0);
            column.anchorMax = new Vector2((i + 1) / 4f, 1);
            column.offsetMin = column.offsetMax = Vector2.zero;
            var iconRow = Row(column, "Trait Icons", 15, 30);
            for (int j = 0; j < 2; j++)
                chips[i, j] = new IconChip(iconRow, font, j);
            more[i] = MakeButton(iconRow, "More Effects", "+", OpenDetails, out moreLabels[i]);
            Place(more[i].GetComponent<RectTransform>(), 0.79f, 0, 29, 28);
            var name = Label(Row(column, "Outcome Label", 47, 21), ResultNames[i], 17);
            outcomes[i] = name;
            name.color = ResultColors[i];
            percentages[i] = Label(Row(column, "Percentage", 68, 24), "", 17);
            percentages[i].color = ResultColors[i];
            percentages[i].fontStyle = FontStyles.Bold;
        }

        note = Label(Row(layout, "Attempt Note", 93, 16), "", 13);
        status = Label(Row(layout, "Trait State", 110, 16), "", 13);
        status.color = TraitScreen.Muted;
        unavailable = TraitScreen.Text("Unavailable", panel, font, "", 19, TextAlignmentOptions.Center);
        unavailable.textWrappingMode = TextWrappingModes.Normal;
        unavailable.richText = false;
        TraitScreen.Stretch(unavailable.rectTransform, 14, 14, 8, 8);
    }

    internal void Show(EnhancementProbability probability, EnhancementProbability livePreview)
    {
        panel.gameObject.SetActive(true);
        layout.gameObject.SetActive(true);
        unavailable.gameObject.SetActive(false);
        panelButton.interactable = true;
        live = livePreview;
        if (!ReferenceEquals(shown, probability))
        {
            shown = probability;
            double boundary = 0;
            for (int i = 0; i < segments.Length; i++)
            {
                double value = probability.Chances[i];
                var segment = segments[i];
                segment.anchorMin = new Vector2((float)boundary, 0);
                boundary = System.Math.Clamp(boundary + value / 100, 0, 1);
                segment.anchorMax = new Vector2((float)boundary, 1);
                segment.offsetMin = segment.offsetMax = Vector2.zero;
                segment.gameObject.SetActive(value > 0);
                percentages[i].text = FormatPercentage(value);
            }
            note.text = string.Join("  ·  ", new[]
            {
                probability.Guaranteed ? "성공 보장" : "",
                probability.MaintainIncludesProtection ? "유지에 보호·취소 포함" : ""
            }.Where(message => message.Length > 0));
        }
        RefreshLabels(System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    internal void ShowUnavailable(string message)
    {
        shown = live = null;
        CloseDetails();
        panel.gameObject.SetActive(message != null);
        layout.gameObject.SetActive(false);
        unavailable.gameObject.SetActive(true);
        unavailable.text = message ?? "";
        panelButton.interactable = false;
    }

    private void Update()
    {
        if (overlay != null && overlay.gameObject.activeSelf && Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            CloseDetails();

        Rect safe = PhoneLayout.ContentArea(Screen.safeArea);
        var size = new Vector2(Screen.width, Screen.height);
        float scale = canvas.rootCanvas.scaleFactor;
        if ((lastSafeArea != safe || lastScreenSize != size || !Mathf.Approximately(lastScale, scale))
            && safe.width > 0 && safe.height > 0 && scale > 0)
        {
            lastScale = scale;
            lastSafeArea = safe;
            lastScreenSize = size;
            bool small = PhoneLayout.CompactText;
            if (compact != small)
            {
                compact = small;
                float height = small ? 174 : 144;
                panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                panel.anchoredPosition = new Vector2(panel.anchoredPosition.x, panelBottom + height * panel.pivot.y);
                for (int i = 0; i < outcomes.Length; i++)
                {
                    ResizeRow(outcomes[i], 47, small ? 29 : 21, small ? 26 : 17);
                    ResizeRow(percentages[i], small ? 76 : 68, small ? 32 : 24, small ? 26 : 17);
                }
                ResizeRow(note, small ? 109 : 93, small ? 24 : 16, small ? 20 : 13);
                ResizeRow(status, small ? 133 : 110, small ? 24 : 16, small ? 20 : 13);
                unavailable.fontSizeMax = small ? 28 : 19;
            }
            panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Clamp(safe.width / scale - 16, 1, panelWidth));
            LayoutDetails();
            if (shown != null)
                displayedSecond = long.MinValue;
        }
        if (shown == null) return;
        long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (displayedSecond != now / 1000)
            RefreshLabels(now);
    }

    private static void ResizeRow(TMP_Text text, float top, float height, float size)
    {
        var row = (RectTransform)text.transform.parent;
        row.offsetMin = new Vector2(0, -top - height);
        row.offsetMax = new Vector2(0, -top);
        text.fontSize = size;
    }

    private void RefreshLabels(long now)
    {
        displayedSecond = now / 1000;
        long shownTime = shown.Attempt ? shown.Time : now;
        int capacity = panel.rect.width < 496 ? 1 : 2;
        for (int i = 0; i < segments.Length; i++)
        {
            var column = (EnhancementResultColumn)(1 << i);
            var effects = shown.Effects.Where(effect => (effect.Columns & column) != 0).ToArray();
            for (int j = 0; j < 2; j++)
                chips[i, j].Show(j < capacity && j < effects.Length ? effects[j] : null, shownTime);
            int hidden = effects.Length - capacity;
            more[i].gameObject.SetActive(hidden > 0);
            if (hidden > 0) moreLabels[i].text = $"+{hidden}";
        }

        var states = (live ?? shown).Effects.Where(effect => effect.Columns == EnhancementResultColumn.None)
            .Select(effect => $"{effect.Trait.Name} {effect.Status(now)}".TrimEnd()).ToArray();
        status.text = string.Join("  ·  ", states.Take(2));
        if (states.Length > 2) status.text += $"  +{states.Length - 2}";
        if (overlay != null && overlay.gameObject.activeSelf) RefreshCards(now);
    }

    private void OpenDetails()
    {
        if (shown == null || cardPrefab == null) return;
        if (overlay == null) BuildDetails();
        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
        input?.SetProbabilityDetailsOpen(true);
        LayoutDetails();
        RefreshCards(System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        scroll.verticalNormalizedPosition = 1;
    }

    private void CloseDetails()
    {
        if (overlay == null || !overlay.gameObject.activeSelf) return;
        overlay.gameObject.SetActive(false);
        input?.SetProbabilityDetailsOpen(false);
    }

    private void OnDisable() => CloseDetails();

    private void OnDestroy()
    {
        if (overlay != null) Destroy(overlay.gameObject);
    }

    private void BuildDetails()
    {
        input = FindAnyObjectByType<InputActions>();
        overlay = TraitScreen.Box("Enhancement Trait Details", canvas.transform);
        TraitScreen.Stretch(overlay);
        var backdropRect = TraitScreen.Box("Backdrop", overlay);
        TraitScreen.Stretch(backdropRect);
        var backdrop = Surface(backdropRect, new Color(0, 0, 0, 0.76f), true);
        var dismiss = backdropRect.gameObject.AddComponent<Button>();
        dismiss.targetGraphic = backdrop;
        dismiss.transition = Selectable.Transition.None;
        dismiss.onClick.AddListener(CloseDetails);

        safeFrame = TraitScreen.Box("Safe Area", overlay);
        var dialog = TraitScreen.Box("Trait Cards Dialog", safeFrame);
        dialog.anchorMin = new Vector2(0.5f, 0.5f);
        dialog.anchorMax = dialog.anchorMin;
        Surface(dialog, TraitScreen.Surface, true);
        LayoutDialog(dialog);
        Label(Row(dialog, "Title", 8, 42), "조건부 특성", 21);
        var close = MakeButton(dialog, "Close", "닫기", CloseDetails, out _);
        var closeRect = (RectTransform)close.transform;
        closeRect.anchorMin = closeRect.anchorMax = Vector2.one;
        closeRect.anchoredPosition = new Vector2(-37, -28);
        closeRect.sizeDelta = new Vector2(56, 36);

        cardViewport = TraitScreen.Box("Scroll View", dialog);
        TraitScreen.Stretch(cardViewport, 10, 10, 54, 12);
        Surface(cardViewport, Color.clear, true);
        cardViewport.gameObject.AddComponent<RectMask2D>();
        scroll = cardViewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = cardViewport;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        cardContent = TraitScreen.Box("3x4 Trait Cards", cardViewport);
        cardContent.anchorMin = new Vector2(0, 1);
        cardContent.anchorMax = Vector2.one;
        cardContent.pivot = new Vector2(0.5f, 1);
        cardContent.anchoredPosition = Vector2.zero;
        cardContent.sizeDelta = Vector2.zero;
        grid = cardContent.gameObject.AddComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 1;
        grid.cellSize = new Vector2(CardWidth, CardHeight);
        grid.spacing = new Vector2(8, 8);
        grid.childAlignment = TextAnchor.UpperCenter;
        var fitter = cardContent.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = cardContent;
        empty = Label(TraitScreen.Box("Empty State", cardViewport), "현재 적용 중인 조건부 특성이 없습니다.", 17);
        empty.textWrappingMode = TextWrappingModes.Normal;
        TraitScreen.Stretch(empty.rectTransform, 8, 8);
    }

    private void LayoutDialog(RectTransform dialog)
    {
        float scale = canvas.rootCanvas.scaleFactor;
        dialog.sizeDelta = lastSafeArea.width > 0 && lastSafeArea.height > 0
            ? new Vector2(Mathf.Clamp(lastSafeArea.width / scale - 20, 1, 462), Mathf.Clamp(lastSafeArea.height / scale - 24, 1, 510))
            : new Vector2(462, 510);
    }

    private void LayoutDetails()
    {
        if (safeFrame == null || Screen.width <= 0 || Screen.height <= 0) return;
        safeFrame.anchorMin = new Vector2(lastSafeArea.xMin / Screen.width, lastSafeArea.yMin / Screen.height);
        safeFrame.anchorMax = new Vector2(lastSafeArea.xMax / Screen.width, lastSafeArea.yMax / Screen.height);
        safeFrame.offsetMin = safeFrame.offsetMax = Vector2.zero;
        var dialog = (RectTransform)cardViewport.parent;
        LayoutDialog(dialog);
        float width = dialog.sizeDelta.x - 20;
        grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((width + 8) / (CardWidth + 8)));
    }

    private void RefreshCards(long now)
    {
        detailEffects.Clear();
        detailEffects.AddRange(shown.Effects);
        if (shown.Attempt && live != null)
            foreach (var effect in live.Effects)
                if (!detailEffects.Any(row => row.Trait.Id == effect.Trait.Id))
                    detailEffects.Add(effect);
        empty.gameObject.SetActive(detailEffects.Count == 0);

        bool rebuild = cards.Count != detailEffects.Count;
        for (int i = 0; !rebuild && i < cards.Count; i++)
            rebuild = cards[i].Id != detailEffects[i].Trait.Id;
        if (rebuild)
        {
            foreach (var card in cards)
            {
                card.Card.gameObject.SetActive(false);
                Destroy(card.Card.gameObject);
            }
            cards.Clear();
            foreach (var effect in detailEffects)
            {
                var card = Instantiate(cardPrefab, cardContent);
                var summary = card.BindEffectCard(font, effect.Trait, CategoryColor(effect.Trait.Category));
                cards.Add((effect.Trait.Id, (RectTransform)card.transform, summary));
            }
        }
        for (int i = 0; i < cards.Count; i++)
        {
            var effect = detailEffects[i];
            long time = shown.Attempt && i < shown.Effects.Count ? shown.Time : now;
            string state = effect.Status(time);
            var lines = new List<string>(4) { effect.Text };
            if (state.Length > 0) lines.Add(state);
            var changes = ResultNames.Select((name, column) => (name, column))
                .Where(result => (effect.Columns & (EnhancementResultColumn)(1 << result.column)) != 0)
                .Select(result => $"{result.name} {effect.Changes[result.column]:+0.##;-0.##}%p");
            string change = string.Join("  ", changes);
            if (change.Length > 0 && change != effect.Text) lines.Add(change);
            if (!string.IsNullOrEmpty(effect.Note)) lines.Add(effect.Note);
            cards[i].Summary.text = string.Join("\n", lines);
        }
    }

    internal static string FormatPercentage(double value) =>
        value > 0 && value < 0.01 ? "<0.01%" : $"{value:0.##}%";

    private static Color CategoryColor(string category) => category switch
    {
        "강화" => new Color32(215, 91, 91, 255),
        "영혼" => new Color32(187, 133, 247, 255),
        _ => TraitScreen.Muted
    };

    private TMP_Text Label(RectTransform parent, string title, float size)
    {
        var label = TraitScreen.Text("Text", parent, font, title, size, TextAlignmentOptions.Center);
        TraitScreen.Stretch(label.rectTransform);
        label.enableAutoSizing = false;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.richText = false;
        return label;
    }

    private Button MakeButton(RectTransform parent, string name, string text, UnityEngine.Events.UnityAction onClick,
        out TMP_Text label)
    {
        var rect = TraitScreen.Box(name, parent);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = Surface(rect, TraitScreen.Panel, true);
        button.onClick.AddListener(onClick);
        label = Label(rect, text, 13);
        return button;
    }

    private static Image Surface(RectTransform rect, Color color, bool raycast)
    {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static RectTransform Row(RectTransform parent, string name, float top, float height)
    {
        var row = TraitScreen.Box(name, parent);
        row.anchorMin = new Vector2(0, 1);
        row.anchorMax = Vector2.one;
        row.offsetMin = new Vector2(0, -top - height);
        row.offsetMax = new Vector2(0, -top);
        return row;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height) =>
        TraitNodeView.Anchor(rect, new Vector2(x, 0.5f), new Vector2(0, y), new Vector2(width, height));

    private sealed class IconChip
    {
        private readonly RectTransform frame;
        private readonly Image border;
        private readonly TraitLineGraphic icon;
        private readonly TMP_Text badge;
        private string boundTrait;

        internal IconChip(Transform parent, TMP_FontAsset font, int index)
        {
            frame = TraitScreen.Box("Trait", parent);
            Place(frame, 0.25f + index * 0.29f, 0, 34, 30);
            border = Surface(frame, Color.white, false);
            var inner = TraitScreen.Box("Interior", frame);
            TraitScreen.Stretch(inner, 1, 1, 1, 1);
            Surface(inner, TraitScreen.Surface, false);
            icon = TraitScreen.Box("Icon", inner).gameObject.AddComponent<TraitLineGraphic>();
            Place(icon.rectTransform, 0.5f, 5, 15, 15);
            icon.raycastTarget = false;
            icon.color = TraitScreen.Ink;
            badge = TraitScreen.Text("State", inner, font, "", 10, TextAlignmentOptions.Center);
            Place(badge.rectTransform, 0.5f, -7, 32, 13);
        }

        internal void Show(EnhancementProbability.Effect? value, long now)
        {
            frame.gameObject.SetActive(value.HasValue);
            if (!value.HasValue) return;
            var effect = value.Value;
            if (boundTrait != effect.Trait.Id)
            {
                boundTrait = effect.Trait.Id;
                border.color = CategoryColor(effect.Trait.Category);
                icon.SetTraitIcon(effect.Trait);
            }
            badge.text = effect.Status(now);
            Place(icon.rectTransform, 0.5f, badge.text.Length > 0 ? 5 : 0, 15, 15);
        }
    }
}
