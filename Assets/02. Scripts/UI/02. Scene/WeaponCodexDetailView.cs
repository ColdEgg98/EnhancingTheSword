using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class WeaponCodexDetailView
{
    private readonly WeaponCodexService service;
    private readonly TMP_FontAsset font;
    private readonly RectTransform overlay, safeFrame, panel, routeList;
    private readonly ScrollRect scroll;
    private readonly Button previous, next;
    private readonly TextMeshProUGUI number, title, rarity, description, price, unavailable, first, attempts;
    private readonly TextMeshProUGUI[] odds = new TextMeshProUGUI[4], statistics = new TextMeshProUGUI[4];
    private readonly RectTransform[] probabilityFills = new RectTransform[4];
    private readonly Image weaponArt;
    private readonly Image panelTop, panelBottom;
    private readonly List<Image> routeArt = new();
    private GameObject previousFocus;
    private int current;

    internal bool IsOpen => current != 0;

    internal WeaponCodexDetailView(WeaponCodexService service, Transform parent, TMP_FontAsset font)
    {
        this.service = service;
        this.font = font;
        overlay = TraitScreen.Box("Weapon Details Overlay", parent);
        TraitScreen.Stretch(overlay);
        var backdrop = WeaponCodexLayout.Surface("Detail Backdrop", overlay, new Color(0, 0, 0, 0.65f), true);
        TraitScreen.Stretch(backdrop.rectTransform);
        backdrop.gameObject.AddComponent<Button>().onClick.AddListener(Close);
        safeFrame = TraitScreen.Box("Detail Safe Area", overlay);
        panel = WeaponCodexLayout.Surface("Weapon Details", safeFrame, WeaponCodexLayout.Background, true).rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        WeaponCodexLayout.Column(panel, spacing: 2);
        panelTop = MakePanelBorder(true);
        panelBottom = MakePanelBorder(false);

        var header = WeaponCodexLayout.Row("Detail Header", panel, 46, 8);
        header.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        number = WeaponCodexLayout.Label("Number", header, font, "", 13);
        number.color = WeaponCodexLayout.Muted;
        WeaponCodexLayout.Size(number, 44).flexibleWidth = 1;
        var close = WeaponCodexLayout.Button("×", header, font, Close, out var closeLabel);
        closeLabel.fontSize = 23;
        WeaponCodexLayout.Size(close, 44, 48);

        scroll = WeaponCodexLayout.Scroll("Detail Scroll", panel, out _, out var content);
        WeaponCodexLayout.Size(scroll, 1, flexibleHeight: true);
        WeaponCodexLayout.Column(content, 10, 6);
        var hero = WeaponCodexLayout.Row("Weapon and Arrows", content, 100, spacing: 2);
        hero.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        previous = Arrow(hero, "‹", -1);
        var art = TraitScreen.Box("Hero Art", hero);
        WeaponCodexLayout.Size(art, 100).flexibleWidth = 1;
        weaponArt = WeaponCodexLayout.Surface("Sprite", art, Color.clear);
        TraitScreen.Stretch(weaponArt.rectTransform, 4, 4, 3, 3);
        next = Arrow(hero, "›", 1);

        title = WeaponCodexLayout.Label("Weapon Name", content, font, "", 21, TextAlignmentOptions.Center);
        title.fontStyle = FontStyles.Bold;
        title.overflowMode = TextOverflowModes.Overflow;
        rarity = WeaponCodexLayout.Label("Rarity", content, font, "", 13, TextAlignmentOptions.Center);
        description = WeaponCodexLayout.Label("Description", content, font, "", 13, TextAlignmentOptions.Center);
        description.color = WeaponCodexLayout.Muted;
        description.overflowMode = TextOverflowModes.Overflow;
        price = ValueLine(content, "판매 가격");
        price.richText = true;
        Heading(content, "기본 강화 결과 확률");
        var bar = WeaponCodexLayout.Surface("Odds Bar", content, WeaponCodexLayout.Panel).rectTransform;
        WeaponCodexLayout.Size(bar, 8);
        for (int i = 0; i < probabilityFills.Length; i++)
            probabilityFills[i] = WeaponCodexLayout.Surface("Outcome Fill", bar, WeaponCodexLayout.OutcomeColors[i]).rectTransform;
        BuildOutcomeRow(content, odds);
        unavailable = WeaponCodexLayout.Label("Unavailable Odds", content, font, "강화 불가", 12);
        Heading(content, "다음 무기");
        routeList = TraitScreen.Box("Next Routes", content);
        WeaponCodexLayout.Column(routeList, spacing: 4);
        first = ValueLine(content, "최초 획득");
        attempts = ValueLine(content, "강화 시도");
        BuildOutcomeRow(content, statistics);
        overlay.gameObject.SetActive(false);
    }

    private Image MakePanelBorder(bool top)
    {
        var line = WeaponCodexLayout.Surface("Rarity Border", panel, Color.white);
        line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var rect = line.rectTransform;
        float y = top ? 1 : 0;
        rect.anchorMin = new Vector2(0, y);
        rect.anchorMax = new Vector2(1, y);
        rect.pivot = new Vector2(0.5f, y);
        rect.sizeDelta = new Vector2(0, 1);
        rect.anchoredPosition = Vector2.zero;
        return line;
    }

    private Button Arrow(Transform parent, string text, int direction)
    {
        var button = WeaponCodexLayout.Button(text, parent, font, () => Navigate(direction), out var label);
        label.fontSize = 28;
        WeaponCodexLayout.Size(button, 44, 48);
        button.gameObject.AddComponent<CanvasGroup>();
        return button;
    }

    private TextMeshProUGUI ValueLine(Transform parent, string text)
    {
        var row = WeaponCodexLayout.Row(text, parent, 25);
        WeaponCodexLayout.Label("Label", row, font, text, 13).color = WeaponCodexLayout.Muted;
        return WeaponCodexLayout.Label("Value", row, font, "", 13, TextAlignmentOptions.Right);
    }

    private void Heading(Transform parent, string text)
    {
        var line = WeaponCodexLayout.Surface("Divider", parent, WeaponCodexLayout.Border);
        WeaponCodexLayout.Size(line, 1);
        var heading = WeaponCodexLayout.Label("Heading", parent, font, text, 13);
        heading.fontStyle = FontStyles.Bold;
        heading.color = WeaponCodexLayout.Muted;
        WeaponCodexLayout.Size(heading, 20);
    }

    private void BuildOutcomeRow(Transform parent, TextMeshProUGUI[] values)
    {
        var row = WeaponCodexLayout.Row("Outcome Values", parent, 39, spacing: 4);
        for (int i = 0; i < values.Length; i++)
        {
            var box = WeaponCodexLayout.Surface("Outcome", row, WeaponCodexLayout.Panel).rectTransform;
            WeaponCodexLayout.Column(box, 2);
            var heading = WeaponCodexLayout.Label("Label", box, font, WeaponCodexLayout.OutcomeNames[i], 11, TextAlignmentOptions.Center);
            heading.color = Color.Lerp(WeaponCodexLayout.OutcomeColors[i], WeaponCodexLayout.Ink, 0.7f);
            WeaponCodexLayout.Size(heading, 15);
            values[i] = WeaponCodexLayout.Label("Value", box, font, "", 13, TextAlignmentOptions.Center);
            values[i].enableAutoSizing = true;
            values[i].fontSizeMin = 8;
            values[i].fontSizeMax = 13;
            values[i].textWrappingMode = TextWrappingModes.NoWrap;
            values[i].overflowMode = TextOverflowModes.Ellipsis;
            WeaponCodexLayout.Size(values[i], 19);
        }
    }

    internal void SetSafeArea(Vector3 scale, Vector2 size, Vector2 anchor)
    {
        safeFrame.anchorMin = safeFrame.anchorMax = anchor;
        safeFrame.sizeDelta = size;
        safeFrame.localScale = scale;
        safeFrame.anchoredPosition = Vector2.zero;
        panel.sizeDelta = new Vector2(size.x, Mathf.Min(size.y, size.x * 4f / 3f));
    }

    internal void Open(int id)
    {
        if (IsOpen || service.RecordFor(id) == null || service.Catalog.Find(id) == null) return;
        previousFocus = EventSystem.current?.currentSelectedGameObject;
        EventSystem.current?.SetSelectedGameObject(null);
        overlay.gameObject.SetActive(true);
        SetWeapon(id);
    }

    private void SetWeapon(int id)
    {
        current = id;
        var entry = service.Catalog.Find(id);
        number.text = $"NO. {entry.Number:000}";
        title.text = entry.Weapon.WeaponName;
        rarity.text = WeaponCodexLayout.RarityNames[(int)entry.Rarity];
        rarity.color = Color.Lerp(WeaponCodexLayout.RarityColors[(int)entry.Rarity], WeaponCodexLayout.Ink, 0.65f);
        panelTop.color = panelBottom.color = rarity.color;
        description.text = string.IsNullOrWhiteSpace(entry.Weapon.Description) ? "—" : entry.Weapon.Description;
        price.text = entry.Weapon.HasCodexPrice ? StrUtiity.ToWonFormat(entry.Weapon.WeaponPrice) : "—";
        WeaponCodexLayout.LoadArt(weaponArt, entry.Weapon, false);
        ShowOdds(EnhancementRoutes.DisplayBasePercentages(entry.Weapon, service.Catalog.Weapons));
        Refresh();
        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        scroll.verticalNormalizedPosition = 1;
    }

    private void ShowOdds(int[] percentages)
    {
        unavailable.gameObject.SetActive(percentages == null);
        float start = 0;
        for (int i = 0; i < odds.Length; i++)
        {
            odds[i].text = percentages == null ? "—" : $"{percentages[i]}%";
            float width = percentages == null ? 0 : percentages[i] / 100f;
            var fill = probabilityFills[i];
            fill.anchorMin = new Vector2(start, 0);
            fill.anchorMax = new Vector2(start + width, 1);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.gameObject.SetActive(width > 0);
            start += width;
        }
    }

    internal void Refresh()
    {
        if (!IsOpen) return;
        var entry = service.Catalog.Find(current);
        var record = service.RecordFor(current);
        if (entry == null || record == null)
        {
            Close();
            return;
        }
        var visible = service.PublicEntries;
        SetArrow(previous, WeaponCodexProgress.Neighbor(visible, service.Data, current, -1) != null);
        SetArrow(next, WeaponCodexProgress.Neighbor(visible, service.Data, current, 1) != null);
        first.text = record.firstAcquiredAtUtc.HasValue
            ? DateTimeOffset.FromUnixTimeMilliseconds(record.firstAcquiredAtUtc.Value).ToLocalTime().ToString("yyyy.MM.dd HH:mm")
            : "기록 없음";
        attempts.text = $"{record.attemptCount:N0}회";
        var counts = new[] { record.successCount, record.keepCount, record.downgradeCount, record.destroyCount };
        for (int i = 0; i < statistics.Length; i++) statistics[i].text = $"{counts[i]:N0}";
        RefreshRoutes(entry);
    }

    private static void SetArrow(Button button, bool visible)
    {
        var group = button.GetComponent<CanvasGroup>();
        group.alpha = visible ? 1 : 0;
        group.blocksRaycasts = visible;
        button.interactable = visible;
    }

    private void Navigate(int direction)
    {
        if (!IsOpen) return;
        var target = WeaponCodexProgress.Neighbor(service.PublicEntries, service.Data, current, direction);
        if (target != null) SetWeapon(target.Id);
    }

    private void RefreshRoutes(WeaponCodexCatalog.Entry entry)
    {
        var ids = new List<int>();
        if (EnhancementRoutes.TryGetNormal(entry.Weapon, service.Catalog.Weapons, out var normal, out _))
            ids.Add(normal.Index);
        if (entry.Weapon.CodexHiddenRoutes != null) ids.AddRange(entry.Weapon.CodexHiddenRoutes);
        var entries = ids.Distinct().Select(service.Catalog.Find).Where(route => route != null).ToArray();
        ClearRoutes();
        var shown = entries.Where(route => !route.Hidden || service.RecordFor(route.Id) != null).ToList();
        if (entries.Any(route => route.Hidden && service.RecordFor(route.Id) == null)) shown.Add(null);
        if (shown.Count == 0)
        {
            WeaponCodexLayout.Label("No Route", routeList, font, "다음 무기 없음", 12).color = WeaponCodexLayout.Muted;
            return;
        }
        for (int i = 0; i < shown.Count; i += 2)
        {
            var row = WeaponCodexLayout.Row("Routes", routeList, 48);
            foreach (var route in shown.Skip(i).Take(2)) BuildRoute(row, route);
            if (i + 1 == shown.Count) TraitScreen.Box("Spacer", row);
        }
    }

    private void BuildRoute(Transform parent, WeaponCodexCatalog.Entry entry)
    {
        var tile = WeaponCodexLayout.Surface("Route Card", parent, WeaponCodexLayout.Panel).rectTransform;
        var row = tile.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset(4, 4, 4, 4);
        row.spacing = 5;
        row.childControlHeight = row.childControlWidth = row.childForceExpandHeight = true;
        row.childForceExpandWidth = false;
        bool found = entry != null && service.RecordFor(entry.Id) != null;
        if (entry != null)
        {
            var art = WeaponCodexLayout.Surface("Route Art", tile, Color.clear);
            WeaponCodexLayout.Size(art, 32, 32);
            routeArt.Add(art);
            WeaponCodexLayout.LoadArt(art, entry.Weapon, !found);
        }
        var text = WeaponCodexLayout.Label("Route Information", tile, font,
            entry == null ? "???": $"{(found ? entry.Weapon.WeaponName : "???")}\n{WeaponCodexLayout.RarityNames[(int)entry.Rarity]}", 11);
        text.enableAutoSizing = true;
        text.fontSizeMin = 8;
        text.fontSizeMax = 11;
        WeaponCodexLayout.Size(text, 32).flexibleWidth = 1;
    }

    private void ClearRoutes()
    {
        foreach (var image in routeArt) GameManager.Instance.aAResourceManager.CancelSpriteLoad(image);
        routeArt.Clear();
        foreach (Transform child in routeList)
        {
            child.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(child.gameObject);
        }
    }

    internal void Close()
    {
        if (!IsOpen) return;
        current = 0;
        GameManager.Instance.aAResourceManager.CancelSpriteLoad(weaponArt);
        ClearRoutes();
        overlay.gameObject.SetActive(false);
        if (previousFocus != null && previousFocus.activeInHierarchy)
            EventSystem.current?.SetSelectedGameObject(previousFocus);
        previousFocus = null;
    }
}
