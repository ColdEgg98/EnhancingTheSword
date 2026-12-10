using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class AchievementCodexView
{
    internal static readonly Color Cream = new Color32(242, 223, 192, 255);
    private static readonly Color Gold = new Color32(230, 196, 124, 255);
    private static readonly Color SelectedText = new Color32(51, 33, 14, 255);

    private readonly AchievementCodexSkin skin;
    private readonly GameManager game;
    private readonly RectTransform host, content;
    private readonly Image trophy;
    private readonly TextMeshProUGUI count, percentage, completedLabel, incompleteLabel, emptyLabel, emptyHint;
    private readonly Button completedTab, incompleteTab;
    private readonly AchievementCodexProgress progress;
    private readonly ScrollRect scroll;
    private readonly RectTransform empty;
    private readonly List<AchievementCodexCard> cards = new();
    private (UserData Slot, int Definitions, int Achieved, int Enhancements, int Failures, long Gold, float Width) last;
    private bool selectedCompleted, dirty, resetScroll;

    internal AchievementCodexView(RectTransform host, AchievementCodexSkin skin, GameManager game)
    {
        this.host = host;
        this.skin = skin;
        this.game = game;

        var body = TraitScreen.Box("Achievement Body", host);
        TraitScreen.Stretch(body);
        WeaponCodexLayout.Column(body, 7, 5);
        BuildHeader(body);

        var summary = MakeImage("Achievement Summary", body, skin.summaryPanel, 4);
        WeaponCodexLayout.Size(summary, 74);
        var summaryLine = WeaponCodexLayout.Row("Summary Content", summary.transform, 58, 12, 10);
        TraitScreen.Stretch(summaryLine, 0, 0, 8, 8);
        trophy = WeaponCodexSkin.Icon("Trophy", summaryLine, skin.trophy);
        var trophySize = WeaponCodexLayout.Size(trophy, 45, 52);
        trophySize.flexibleWidth = 0;
        trophySize.flexibleHeight = 0;
        var summaryLayout = summaryLine.GetComponent<HorizontalLayoutGroup>();
        summaryLayout.childForceExpandWidth = summaryLayout.childForceExpandHeight = false;
        var divider = WeaponCodexLayout.Surface("Summary Divider", summaryLine, new Color32(146, 121, 82, 255));
        WeaponCodexLayout.Size(divider, 40, 1);
        var totals = TraitScreen.Box("Achievement Totals", summaryLine);
        totals.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        WeaponCodexLayout.Column(totals, spacing: 5);
        var line = WeaponCodexLayout.Row("Counts", totals, 23, spacing: 5);
        count = Label("Count", line, skin.semiBold, "", 14, TextAlignmentOptions.Left, Gold);
        count.textWrappingMode = TextWrappingModes.NoWrap;
        percentage = Label("Percentage", line, skin.semiBold, "", 14, TextAlignmentOptions.Right, Gold);
        percentage.textWrappingMode = TextWrappingModes.NoWrap;
        progress = AchievementCodexProgress.Create(totals, skin, showValue: false);

        var tabs = WeaponCodexLayout.Row("Achievement Subtabs", body, 40, spacing: 4);
        completedTab = WeaponCodexLayout.Button("달성", tabs, skin.bold, () => Select(true), out completedLabel);
        incompleteTab = WeaponCodexLayout.Button("미달성", tabs, skin.bold, () => Select(false), out incompleteLabel);

        var frame = MakeImage("Achievement List Frame", body, skin.listFrame, 5);
        WeaponCodexLayout.Size(frame, 1, flexibleHeight: true);
        scroll = WeaponCodexLayout.Scroll("Achievement Scroll", frame.transform, out _, out content);
        TraitScreen.Stretch((RectTransform)scroll.transform, 8, 8, 8, 8);
        WeaponCodexLayout.Column(content, spacing: 4);
        empty = TraitScreen.Box("Empty Achievements", content);
        WeaponCodexLayout.Column(empty, 14, 5);
        var emptyBackdrop = empty.gameObject.AddComponent<Image>();
        emptyBackdrop.color = new Color32(41, 36, 28, 255);
        emptyBackdrop.raycastTarget = false;
        emptyLabel = Label("Empty Message", empty, skin.semiBold, "", 14, TextAlignmentOptions.Center, Gold);
        emptyHint = Label("Empty Hint", empty, skin.description, "", 12, TextAlignmentOptions.Center, Cream);
        WeaponCodexLayout.Size(emptyLabel, 25);
        WeaponCodexLayout.Size(emptyHint, 23);
    }

    internal void Show() => Select(true);
    internal void Invalidate() => dirty = true;

    internal void Refresh()
    {
        if (game.currentData == null || game.traitService.IsSavingAction) return;
        var slot = game.currentData;
        var state = (slot, game.allOfAchivementDictionary.Count, slot.myAchievementRefs.Count,
            slot.enhanceCount, slot.failCount, slot.totalGold, host.rect.width);
        if (!dirty && state == last) return;
        last = state;
        dirty = false;

        var model = AchievementCodexModel.Read(game.allOfAchivementDictionary.Values, slot);
        count.text = $"달성한 업적  {model.Completed.Count} / {model.Total}";
        percentage.text = $"달성률  {(model.Fraction * 100).ToString("0.#", CultureInfo.InvariantCulture)}%";
        trophy.color = model.AllCompleted ? Color.white : new Color32(160, 148, 132, 255);
        progress.Set(model.Fraction);
        StyleTab(completedTab, completedLabel, "달성", model.Completed.Count, selectedCompleted);
        StyleTab(incompleteTab, incompleteLabel, "미달성", model.Incomplete.Count, !selectedCompleted);

        var rows = selectedCompleted ? model.Completed : model.Incomplete;
        empty.gameObject.SetActive(rows.Count == 0);
        if (rows.Count == 0)
        {
            emptyLabel.text = selectedCompleted ? "아직 달성한 업적이 없습니다." :
                model.AllCompleted ? "모든 업적을 달성했습니다." : "표시할 업적이 없습니다.";
            emptyHint.gameObject.SetActive(selectedCompleted && model.Total > 0);
            emptyHint.text = "미달성 탭에서 달성 조건을 확인할 수 있습니다.";
        }
        for (int i = 0; i < rows.Count; i++)
        {
            if (i == cards.Count) cards.Add(Object.Instantiate(skin.cardPrefab, content, false));
            cards[i].gameObject.SetActive(true);
            cards[i].Bind(rows[i], skin, game, host.rect.width);
        }
        for (int i = rows.Count; i < cards.Count; i++) cards[i].gameObject.SetActive(false);

        if (resetScroll)
        {
            scroll.StopMovement();
            content.anchoredPosition = Vector2.zero;
            resetScroll = false;
        }
    }

    private void Select(bool completed)
    {
        selectedCompleted = completed;
        resetScroll = true;
        Invalidate();
        Refresh();
    }

    private void BuildHeader(RectTransform parent)
    {
        var header = TraitScreen.Box("Achievement Header", parent);
        WeaponCodexLayout.Size(header, 63);
        var decoration = WeaponCodexSkin.Icon("Header Decoration", header, skin.headerDecoration);
        TraitScreen.Stretch(decoration.rectTransform, 1, 1, 7, 0);
        var banner = WeaponCodexSkin.Icon("Title Banner", header, skin.titleBanner);
        banner.rectTransform.anchorMin = new Vector2(.23f, 0);
        banner.rectTransform.anchorMax = new Vector2(.77f, 1);
        banner.rectTransform.offsetMin = new Vector2(0, 14);
        banner.rectTransform.offsetMax = new Vector2(0, -1);
        var title = Label("Achievement Title", banner.transform, skin.bold, "업적", 25, TextAlignmentOptions.Center, Cream);
        TraitScreen.Stretch(title.rectTransform, 0, 0, 4, 1);
    }

    private void StyleTab(Button button, TextMeshProUGUI label, string name, int number, bool selected)
    {
        WeaponCodexSkin.Apply(button.image, selected ? skin.selectedTab : skin.unselectedTab);
        button.image.preserveAspect = true;
        label.richText = true;
        label.text = $"{name}  <size=70%>{number}</size>";
        label.fontSize = label.fontSizeMax = 17;
        label.color = selected ? SelectedText : Cream;
    }

    private static Image MakeImage(string name, Transform parent, Sprite sprite, float borderScale = 2)
    {
        var image = WeaponCodexLayout.Surface(name, parent, Color.white);
        WeaponCodexSkin.Apply(image, sprite, borderScale);
        return image;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, TMP_FontAsset font, string text, float size,
        TextAlignmentOptions alignment, Color color)
    {
        var label = WeaponCodexLayout.Label(name, parent, font, text, size, alignment);
        label.color = color;
        return label;
    }
}
