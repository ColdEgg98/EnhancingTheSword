using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class WeaponCodexView
{
    private readonly WeaponCodexService service;
    private readonly TMP_FontAsset font;
    private readonly RectTransform host, viewport, content;
    private readonly ScrollRect scroll;
    private readonly WeaponCodexSkin skin;
    private readonly Action<int> openDetail;
    private readonly TextMeshProUGUI collection, rewardText, claimPoints, claimLabel, notice, empty, rarityLabel, sortLabel;
    private readonly GameObject segments;
    private readonly Image[] fills = new Image[10];
    private readonly Button[] discoveryButtons = new Button[3];
    private readonly LayoutElement claimHeight;
    private readonly CanvasGroup claimGroup;
    private readonly Button claim;
    private readonly Dictionary<CodexRarity, Section> sections = new();
    private readonly WeaponCodexDropdown dropdown;
    private Tween rewardTween, glow;
    private CodexDiscoveryFilter discovery;
    private CodexRarity? rarity;
    private CodexSort sort;
    private bool expanded, requesting, hiddenVisible;
    private int visit;
    private string rewardNotice = "";

    internal bool IsMenuOpen => dropdown.IsOpen;

    internal WeaponCodexView(WeaponCodexService service, RectTransform host, RectTransform layer, TMP_FontAsset font, WeaponCodexSkin skin, Action<int> openDetail)
    {
        this.service = service;
        this.host = host;
        this.skin = skin;
        this.font = font;
        this.openDetail = openDetail;
        WeaponCodexLayout.Column(host, spacing: 4);

        var count = WeaponCodexLayout.Row("Collection", host, 31, 14, 7);
        AddStatHeading(count, "수집 현황", skin.book);
        collection = WeaponCodexLayout.Label("Count", count, font, "", 15, TextAlignmentOptions.Right);
        collection.fontStyle = FontStyles.Bold;

        var rewardMargin = TraitScreen.Box("Rewards Inset", host).gameObject.AddComponent<HorizontalLayoutGroup>();
        rewardMargin.padding = new RectOffset(10, 10, 0, 0);
        rewardMargin.childControlWidth = rewardMargin.childControlHeight = true;
        rewardMargin.childForceExpandWidth = true;
        rewardMargin.childForceExpandHeight = false;
        var box = TraitScreen.Box("Collection Rewards", rewardMargin.transform);
        var rewardPaper = WeaponCodexLayout.Surface("Reward Parchment", box, Color.white);
        rewardPaper.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        TraitScreen.Stretch(rewardPaper.rectTransform);
        WeaponCodexSkin.Apply(rewardPaper, skin.parchment, 4);
        WeaponCodexLayout.Column(box, spacing: 2).padding = new RectOffset(10, 10, 3, 7);
        var heading = WeaponCodexLayout.Row("Reward Progress", box, 29, spacing: 7);
        AddStatHeading(heading, "수집 보상", skin.chest);
        rewardText = WeaponCodexLayout.Label("Progress", heading, font, "", 14, TextAlignmentOptions.Right);
        rewardText.fontStyle = FontStyles.Bold;
        var segmentRow = WeaponCodexLayout.Row("Ten Segments", box, 10, spacing: 3);
        segments = segmentRow.gameObject;
        for (int i = 0; i < fills.Length; i++)
        {
            var track = WeaponCodexLayout.Surface("Segment", segmentRow, WeaponCodexLayout.Border);
            fills[i] = WeaponCodexLayout.Surface("Fill", track.transform, WeaponCodexLayout.Accent);
            TraitScreen.Stretch(fills[i].rectTransform, 1, 1, 1, 1);
        }

        var reveal = TraitScreen.Box("Claim Area", box);
        reveal.gameObject.AddComponent<RectMask2D>();
        claimGroup = reveal.gameObject.AddComponent<CanvasGroup>();
        claimHeight = WeaponCodexLayout.Size(reveal, 0);
        var claimRow = WeaponCodexLayout.Row("Claim Row", reveal, 52);
        claimRow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        TraitScreen.Stretch(claimRow, 0, 0, 4, 0);
        var labels = TraitScreen.Box("Claim Text", claimRow);
        WeaponCodexLayout.Column(labels);
        WeaponCodexLayout.Size(labels, 42).flexibleWidth = 1;
        var ready = WeaponCodexLayout.Label("Ready", labels, font, "수집 보상 달성!", 13);
        ready.fontStyle = FontStyles.Bold;
        WeaponCodexLayout.Size(ready, 21);
        claimPoints = WeaponCodexLayout.Label("Points", labels, font, "", 12);
        WeaponCodexLayout.Size(claimPoints, 19);
        claim = skin.Button("수령", claimRow, font, () => Claim().Forget(), out claimLabel);
        skin.Style(claim, true);
        WeaponCodexLayout.Size(claim, 44, 65);
        notice = WeaponCodexLayout.Label("Reward Notice", box, font, "", 12);
        notice.color = WeaponCodexLayout.Ink;
        WeaponCodexLayout.Size(notice, 31);
        notice.gameObject.SetActive(false);

        var states = WeaponCodexLayout.Row("Discovery Filter", host, 44, 10);
        var discoveryLabels = new[] { "전체", "발견", "미발견" };
        for (int i = 0; i < discoveryButtons.Length; i++)
        {
            var value = (CodexDiscoveryFilter)i;
            discoveryButtons[i] = skin.Button(discoveryLabels[i], states, font, () =>
            {
                if (discovery == value) return;
                discovery = value;
                FilterChanged();
            }, out _);
        }

        var filters = WeaponCodexLayout.Row("Rarity and Sort", host, 44, 10);
        var rarityButton = skin.Button("모든 희귀도", filters, font, () => ToggleMenu(0), out rarityLabel);
        var sortButton = skin.Button("번호 ↑", filters, font, () => ToggleMenu(1), out sortLabel);
        dropdown = new WeaponCodexDropdown(layer, skin, font, new[] { rarityButton, sortButton },
            new[] { AddChevron(rarityButton, rarityLabel), AddChevron(sortButton, sortLabel) }, ToggleMenu);

        scroll = WeaponCodexLayout.Scroll("Weapon Scroll", host, out viewport, out content);
        WeaponCodexLayout.Size(scroll, 1, flexibleHeight: true);
        WeaponCodexLayout.Column(content, spacing: 12).padding = new RectOffset(10, 10, 4, 14);
        empty = WeaponCodexLayout.Label("Empty", viewport, font, "해당 조건의 무기가 없습니다.", 15, TextAlignmentOptions.Center);
        TraitScreen.Stretch(empty.rectTransform, 8, 8);
        SetRevealHeight(0);
    }

    private void AddStatHeading(Transform row, string text, Sprite sprite)
    {
        row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        var iconSlot = TraitScreen.Box("Icon Slot", row);
        WeaponCodexLayout.Size(iconSlot, 26, 26);
        var icon = WeaponCodexSkin.Icon(text + " Icon", iconSlot, sprite).rectTransform;
        icon.sizeDelta = new Vector2(26, 26);
        var heading = WeaponCodexLayout.Label("Heading", row, font, text, 15);
        heading.fontStyle = FontStyles.Bold;
        WeaponCodexLayout.Size(heading, 26).flexibleWidth = 1;
    }

    private Image AddChevron(Button button, TextMeshProUGUI label)
    {
        label.alignment = TextAlignmentOptions.Left;
        TraitScreen.Stretch(label.rectTransform, 14, 34, 1, 1);
        var image = WeaponCodexSkin.Icon("Chevron", button.transform, skin.down);
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(1, 0.5f);
        rect.sizeDelta = new Vector2(15, 15);
        rect.anchoredPosition = new Vector2(-19, 0);
        return image;
    }

    internal void SetSafeArea(RectTransform frame) => dropdown.SetSafeArea(frame);

    internal void ResetFilters()
    {
        visit++;
        rewardNotice = "";
        discovery = CodexDiscoveryFilter.All;
        rarity = null;
        sort = CodexSort.NumberAscending;
        expanded = false;
        SetRevealHeight(0);
        FilterChanged();
    }

    private void FilterChanged()
    {
        Render();
        scroll.StopMovement();
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1;
    }

    internal void Layout()
    {
        if (!host.gameObject.activeInHierarchy) return;
        Canvas.ForceUpdateCanvases();
        float width = Mathf.Max(1, (viewport.rect.width - 20 - Section.Spacing * 3) / 4);
        foreach (var section in sections.Values) section.Layout(width);
    }

    internal void SetTabVisible(bool visible)
    {
        if (visible)
        {
            Render();
            Layout();
            return;
        }
        CloseMenu();
        rewardTween?.Kill();
        SetRevealHeight(expanded ? 56 : 0);
        CompleteRewardAnimation();
        StopGlow();
    }

    internal void Render()
    {
        if (!service.Available) return;
        var visible = service.PublicEntries;
        int found = visible.Count(entry => service.RecordFor(entry.Id) != null);
        collection.text = $"{found} / {visible.Count}";
        bool showHidden = visible.Any(entry => entry.Hidden);
        if (showHidden != hiddenVisible) CloseMenu();
        hiddenVisible = showHidden;
        if (rarity == CodexRarity.Hidden && !hiddenVisible) rarity = null;
        for (int i = 0; i < discoveryButtons.Length; i++)
            skin.Style(discoveryButtons[i], i == (int)discovery);
        rarityLabel.text = rarity.HasValue ? WeaponCodexLayout.RarityNames[(int)rarity.Value] : "모든 희귀도";
        sortLabel.text = SortLabels[(int)sort];

        var entries = WeaponCodexProgress.Filter(visible, service.Data, discovery, rarity, sort);
        empty.gameObject.SetActive(entries.Count == 0);
        var groups = entries.GroupBy(entry => entry.Rarity);
        var ordered = sort == CodexSort.NumberDescending || sort == CodexSort.RarityDescending
            ? groups.OrderByDescending(group => group.Key) : groups.OrderBy(group => group.Key);
        foreach (var section in sections.Values) section.MarkUnused();
        foreach (var group in ordered)
        {
            if (!sections.TryGetValue(group.Key, out var section))
            {
                section = new Section(content, group.Key, skin, font, openDetail);
                sections.Add(group.Key, section);
                section.Layout(Mathf.Max(1, (viewport.rect.width - 20 - Section.Spacing * 3) / 4));
            }
            section.Bind(group, service);
        }
        foreach (var section in sections.Values) section.HideIfUnused();
        if (!requesting) RenderRewards();
    }

    private void RenderRewards()
    {
        var reward = service.RewardState();
        bool ready = reward.Points > 0;
        var config = service.Config;
        rewardText.text = config == null ? "확인 불가" : config.Milestones.Count == 0 ? "보상 없음" :
            reward.Target == null ? "보상 완료" : $"{reward.Progress} / {reward.Gap}  ·  +{reward.Target.TraitPoints} PT";
        float ratio = reward.Gap == 0 ? (config?.Milestones.Count > 0 ? 1 : 0) : (float)reward.Progress / reward.Gap;
        for (int i = 0; i < fills.Length; i++)
        {
            float fraction = Mathf.Clamp01(ratio * fills.Length - i);
            fills[i].rectTransform.anchorMax = new Vector2(fraction, 1);
            fills[i].enabled = fraction > 0;
            fills[i].color = ready ? WeaponCodexLayout.Accent : new Color32(85, 151, 196, 255);
        }
        if (ready && glow == null && host.gameObject.activeInHierarchy)
        {
            float brightness = 1;
            glow = DOTween.To(() => brightness, value =>
            {
                brightness = value;
                foreach (var fill in fills) fill.color = WeaponCodexLayout.Accent * new Color(value, value, value, 1);
            }, 0.76f, 0.9f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(segments);
        }
        else if (!ready) StopGlow();
        claimPoints.text = $"특성 포인트 {reward.Points} PT";
        claimLabel.text = "수령";
        notice.text = service.CommitUncertain ? "저장 여부를 확인할 수 없습니다. 슬롯을 다시 불러오세요." : rewardNotice;
        notice.gameObject.SetActive(notice.text.Length != 0);
        if (expanded != ready) AnimateReward(ready);
        else claim.interactable = ready && rewardTween == null && service.CanClaim;
    }

    private void AnimateReward(bool show)
    {
        expanded = show;
        rewardTween?.Kill();
        claim.interactable = false;
        claimGroup.blocksRaycasts = false;
        if (!host.gameObject.activeInHierarchy)
        {
            rewardTween = null;
            SetRevealHeight(show ? 56 : 0);
            CompleteRewardAnimation();
            return;
        }
        rewardTween = DOTween.To(() => claimHeight.preferredHeight, SetRevealHeight, show ? 56 : 0, 0.2f)
            .SetEase(Ease.OutCubic).SetUpdate(true).SetLink(host.gameObject).OnComplete(CompleteRewardAnimation);
    }

    private void CompleteRewardAnimation()
    {
        rewardTween = null;
        if (claimGroup == null || claim == null) return;
        claimGroup.blocksRaycasts = expanded;
        claim.interactable = expanded && !requesting && service.CanClaim;
    }

    private void SetRevealHeight(float height)
    {
        if (!Mathf.Approximately(claimHeight.preferredHeight, height)) CloseMenu();
        claimHeight.preferredHeight = claimHeight.minHeight = height;
        claimGroup.alpha = height / 56f;
        if (height == 0) claimGroup.blocksRaycasts = false;
        LayoutRebuilder.MarkLayoutForRebuild(host);
    }

    private async UniTask Claim()
    {
        if (requesting || !service.CanClaim || !service.HasReward) return;
        requesting = true;
        int currentVisit = visit;
        claim.interactable = false;
        claimLabel.text = "처리 중";
        rewardNotice = "";
        await UniTask.NextFrame();
        try
        {
            if (host == null || currentVisit != visit) return;
            int points = service.Claim();
            if (points > 0)
                PresentReward(points, currentVisit);
            else if (!service.CommitUncertain)
                rewardNotice = "보상을 저장하지 못했습니다. 다시 시도해 주세요.";
        }
        finally
        {
            requesting = false;
            if (host != null && currentVisit == visit) Render();
        }
    }

    private void PresentReward(int points, int currentVisit)
    {
        var factory = GameManager.Instance.uiManager?.UIFactory;
        if (factory != null)
        {
            factory.ShowAchievement(new Dictionary<EUIRole, string>
            {
                { EUIRole.Title, "수집 보상" },
                { EUIRole.Description, "수집 보상 달성!" }
            }, EUIRole.MainImage, null, points).Forget();
            return;
        }
        rewardNotice = $"특성 포인트 +{points} PT";
        ClearRewardNotice(currentVisit, rewardNotice).Forget();
    }

    private async UniTask ClearRewardNotice(int currentVisit, string message)
    {
        await UniTask.Delay(TimeSpan.FromSeconds(2.4), ignoreTimeScale: true);
        if (host == null || visit != currentVisit || rewardNotice != message) return;
        rewardNotice = "";
        Render();
    }

    internal void Suspend()
    {
        visit++;
        rewardTween?.Kill();
        rewardTween = null;
        StopGlow();
        CloseMenu();
        foreach (var section in sections.Values) section.Hide();
    }

    private void StopGlow()
    {
        glow?.Kill();
        glow = null;
    }

    private static readonly string[] SortLabels = { "번호 ↑", "번호 ↓", "희귀도 ↑", "희귀도 ↓" };

    private static readonly string[] SortOptions = { "번호 오름차순", "번호 내림차순", "희귀도 오름차순", "희귀도 내림차순" };

    private void ToggleMenu(int index)
    {
        scroll.StopMovement();
        if (index == 1)
        {
            dropdown.Open(index, SortOptions.Select(label => (label, (Sprite)null)).ToArray(), (int)sort, choice =>
            {
                sort = (CodexSort)choice;
                FilterChanged();
            });
            return;
        }

        int count = hiddenVisible ? skin.gems.Length : skin.gems.Length - 1;
        var options = new List<(string, Sprite)> { ("전체", null) };
        for (int i = 0; i < count; i++)
            options.Add((WeaponCodexLayout.RarityNames[i], skin.gems[i]));
        dropdown.Open(index, options, rarity.HasValue ? (int)rarity.Value + 1 : 0, choice =>
        {
            rarity = choice == 0 ? null : (CodexRarity)(choice - 1);
            FilterChanged();
        });
    }

    internal void CloseMenu() => dropdown.Close();

    private sealed class Section
    {
        internal const float Spacing = 6;
        private readonly RectTransform root;
        private readonly GridLayoutGroup grid;
        private readonly List<Card> cards = new();
        private readonly TMP_FontAsset font;
        private readonly Action<int> open;
        private bool used;

        internal Section(RectTransform parent, CodexRarity rarity, WeaponCodexSkin skin, TMP_FontAsset font, Action<int> open)
        {
            this.font = font;
            this.open = open;
            int index = (int)rarity;
            string name = WeaponCodexLayout.RarityNames[index];
            var tint = WeaponCodexLayout.RarityColors[index];
            root = TraitScreen.Box(name + " Section", parent);
            WeaponCodexLayout.Column(root, spacing: 4);
            var header = WeaponCodexLayout.Row("Rarity Header", root, 25, spacing: 5);
            header.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            AddDivider(header, skin.divider);
            WeaponCodexLayout.Size(WeaponCodexSkin.Icon("Rarity Gem", header, skin.gems[index]), 19, 19);
            var title = WeaponCodexLayout.Label("Rarity", header, font, name, 16, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.enableAutoSizing = false;
            title.color = Color.Lerp(tint, WeaponCodexLayout.Ink, 0.63f);
            float titleWidth = title.GetPreferredValues(name).x + 8;
            WeaponCodexLayout.Size(title, 25, titleWidth).minWidth = titleWidth;
            AddDivider(header, skin.divider);
            grid = TraitScreen.Box("Weapon Grid", root).gameObject.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.spacing = new Vector2(Spacing, Spacing);
        }

        private static void AddDivider(Transform parent, Sprite sprite)
        {
            var line = WeaponCodexSkin.Icon("Ornate Divider", parent, sprite);
            line.preserveAspect = false;
            WeaponCodexLayout.Size(line, 6, 0).flexibleWidth = 1;
        }

        internal void Layout(float width) => grid.cellSize = new Vector2(width, width * 1.25f);

        internal void MarkUnused() => used = false;

        internal void Bind(IEnumerable<WeaponCodexCatalog.Entry> entries, WeaponCodexService service)
        {
            used = true;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            int i = 0;
            foreach (var entry in entries)
            {
                if (i == cards.Count) cards.Add(new Card((RectTransform)grid.transform, font, open));
                cards[i++].Bind(entry, service.RecordFor(entry.Id) != null, service.IsNew(entry.Id));
            }
            for (; i < cards.Count; i++) cards[i].Hide();
        }

        internal void HideIfUnused()
        {
            if (!used) Hide();
        }

        internal void Hide()
        {
            foreach (var card in cards) card.Hide();
            root.gameObject.SetActive(false);
        }
    }

    private sealed class Card
    {
        private readonly Button button;
        private readonly Image inner, image;
        private readonly TextMeshProUGUI title;
        private readonly GameObject badge;
        private int id;
        private bool registered;

        internal Card(RectTransform parent, TMP_FontAsset font, Action<int> open)
        {
            button = WeaponCodexLayout.Button("", parent, font, () => { if (registered) open(id); }, out title);
            button.transition = Selectable.Transition.None;
            var root = (RectTransform)button.transform;
            root.gameObject.name = "Weapon Card";
            inner = WeaponCodexLayout.Surface("Card Surface", root, WeaponCodexLayout.Panel);
            TraitScreen.Stretch(inner.rectTransform, 1, 1, 1, 1);
            var art = WeaponCodexLayout.Surface("Square Art", inner.transform, new Color32(122, 88, 53, 32));
            art.rectTransform.anchorMin = new Vector2(0, 1);
            art.rectTransform.anchorMax = Vector2.one;
            art.rectTransform.pivot = new Vector2(0.5f, 1);
            art.rectTransform.offsetMin = new Vector2(2, -2);
            art.rectTransform.offsetMax = new Vector2(-2, -2);
            var aspect = art.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
            aspect.aspectRatio = 1;
            image = WeaponCodexLayout.Surface("Weapon Image", art.transform, Color.clear);
            TraitScreen.Stretch(image.rectTransform, 3, 3, 3, 3);
            var labelPlate = WeaponCodexLayout.Surface("Name Plate", root, new Color32(239, 216, 171, 255));
            labelPlate.rectTransform.anchorMin = Vector2.zero;
            labelPlate.rectTransform.anchorMax = new Vector2(1, 0.21f);
            labelPlate.rectTransform.offsetMin = new Vector2(2, 2);
            labelPlate.rectTransform.offsetMax = new Vector2(-2, -1);
            title.transform.SetAsLastSibling();
            title.rectTransform.anchorMin = Vector2.zero;
            title.rectTransform.anchorMax = new Vector2(1, 0.2f);
            title.rectTransform.offsetMin = new Vector2(3, 0);
            title.rectTransform.offsetMax = new Vector2(-3, 0);
            title.enableAutoSizing = false;
            title.fontSize = 11;
            var badgePlate = WeaponCodexLayout.Surface("New Badge", root, new Color32(100, 60, 26, 255));
            var badgeRect = badgePlate.rectTransform;
            var badgeLabel = WeaponCodexLayout.Label("NEW", badgeRect, font, "NEW", 9, TextAlignmentOptions.Center);
            TraitScreen.Stretch(badgeLabel.rectTransform);
            badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = Vector2.one;
            badgeRect.anchoredPosition = new Vector2(-3, -2);
            badgeRect.sizeDelta = new Vector2(25, 13);
            badgeLabel.color = WeaponCodexLayout.Accent;
            badgeLabel.fontStyle = FontStyles.Bold;
            badge = badgePlate.gameObject;
        }

        internal void Bind(WeaponCodexCatalog.Entry entry, bool found, bool isNew)
        {
            bool same = button.gameObject.activeSelf && id == entry.Id && registered == found;
            id = entry.Id;
            registered = found;
            button.gameObject.SetActive(true);
            button.interactable = found;
            badge.SetActive(found && isNew);
            if (same) return;
            var tint = WeaponCodexLayout.RarityColors[(int)entry.Rarity];
            button.image.color = Color.Lerp(tint, WeaponCodexLayout.Ink, 0.33f);
            inner.color = Color.Lerp(WeaponCodexLayout.Panel, tint, 0.14f);
            title.text = found ? entry.Weapon.WeaponName : "???";
            WeaponCodexLayout.LoadArt(image, entry.Weapon, !found);
        }

        internal void Hide()
        {
            if (!button.gameObject.activeSelf) return;
            GameManager.Instance.aAResourceManager.CancelSpriteLoad(image);
            image.sprite = null;
            registered = false;
            button.gameObject.SetActive(false);
        }
    }
}
