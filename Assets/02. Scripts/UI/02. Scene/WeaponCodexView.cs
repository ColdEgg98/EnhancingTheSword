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
    private readonly RectTransform host, viewport, content, layer;
    private readonly ScrollRect scroll;
    private readonly GridLayoutGroup grid;
    private readonly Action<int> openDetail;
    private readonly TextMeshProUGUI collection, rewardText, claimPoints, claimLabel, notice, empty, rarityLabel, sortLabel;
    private readonly GameObject segments;
    private readonly Image[] fills = new Image[10];
    private readonly Button[] discoveryButtons = new Button[3];
    private readonly LayoutElement claimHeight;
    private readonly CanvasGroup claimGroup;
    private readonly Button claim;
    private readonly List<Card> cards = new();
    private RectTransform menu;
    private Tween rewardTween, glow;
    private CodexDiscoveryFilter discovery;
    private CodexRarity? rarity;
    private CodexSort sort;
    private bool expanded, requesting;
    private int visit;
    private string rewardNotice = "";

    internal bool IsMenuOpen => menu != null;

    internal WeaponCodexView(WeaponCodexService service, RectTransform host, RectTransform layer, TMP_FontAsset font, Action<int> openDetail)
    {
        this.service = service;
        this.host = host;
        this.layer = layer;
        this.font = font;
        this.openDetail = openDetail;
        WeaponCodexLayout.Column(host, spacing: 4);

        var count = WeaponCodexLayout.Row("Collection", host, 25, 12);
        WeaponCodexLayout.Label("Heading", count, font, "수집 현황", 14).fontStyle = FontStyles.Bold;
        collection = WeaponCodexLayout.Label("Count", count, font, "", 14, TextAlignmentOptions.Right);

        var rewardMargin = TraitScreen.Box("Rewards Inset", host).gameObject.AddComponent<HorizontalLayoutGroup>();
        rewardMargin.padding = new RectOffset(10, 10, 0, 0);
        rewardMargin.childControlWidth = rewardMargin.childControlHeight = true;
        rewardMargin.childForceExpandWidth = true;
        rewardMargin.childForceExpandHeight = false;
        var box = WeaponCodexLayout.Surface("Collection Rewards", rewardMargin.transform, WeaponCodexLayout.Panel).rectTransform;
        WeaponCodexLayout.Column(box, 8, 2);
        var heading = WeaponCodexLayout.Row("Reward Progress", box, 20);
        WeaponCodexLayout.Label("Heading", heading, font, "수집 보상", 14).fontStyle = FontStyles.Bold;
        rewardText = WeaponCodexLayout.Label("Progress", heading, font, "", 13, TextAlignmentOptions.Right);
        var segmentRow = WeaponCodexLayout.Row("Ten Segments", box, 10, spacing: 3);
        segments = segmentRow.gameObject;
        for (int i = 0; i < fills.Length; i++)
        {
            var track = WeaponCodexLayout.Surface("Segment", segmentRow, WeaponCodexLayout.Border);
            fills[i] = WeaponCodexLayout.Surface("Fill", track.transform, WeaponCodexLayout.Accent);
            TraitScreen.Stretch(fills[i].rectTransform);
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
        claim = WeaponCodexLayout.Button("수령", claimRow, font, () => Claim().Forget(), out claimLabel);
        claim.image.color = Color.Lerp(WeaponCodexLayout.Panel, WeaponCodexLayout.Accent, 0.35f);
        WeaponCodexLayout.Size(claim, 44, 65);
        notice = WeaponCodexLayout.Label("Reward Notice", box, font, "", 12);
        notice.color = WeaponCodexLayout.Accent;
        WeaponCodexLayout.Size(notice, 31);
        notice.gameObject.SetActive(false);

        var states = WeaponCodexLayout.Row("Discovery Filter", host, 44, 10);
        var discoveryLabels = new[] { "전체", "발견", "미발견" };
        for (int i = 0; i < discoveryButtons.Length; i++)
        {
            var value = (CodexDiscoveryFilter)i;
            discoveryButtons[i] = WeaponCodexLayout.Button(discoveryLabels[i], states, font, () =>
            {
                discovery = value;
                FilterChanged();
            }, out _);
        }

        var filters = WeaponCodexLayout.Row("Rarity and Sort", host, 44, 10);
        WeaponCodexLayout.Button("모든 희귀도", filters, font, OpenRarityMenu, out rarityLabel);
        WeaponCodexLayout.Button("번호 ↑", filters, font, OpenSortMenu, out sortLabel);
        scroll = WeaponCodexLayout.Scroll("Weapon Scroll", host, out viewport, out content);
        WeaponCodexLayout.Size(scroll, 1, flexibleHeight: true);
        grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 4;
        grid.padding = new RectOffset(10, 10, 3, 8);
        grid.spacing = new Vector2(6, 6);
        empty = WeaponCodexLayout.Label("Empty", viewport, font, "조건에 해당하는 무기가 없습니다.", 13, TextAlignmentOptions.Center);
        TraitScreen.Stretch(empty.rectTransform, 8, 8);
        SetRevealHeight(0);
    }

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
        float width = Mathf.Max(1, (viewport.rect.width - grid.padding.horizontal - grid.spacing.x * 3) / 4);
        grid.cellSize = new Vector2(width, width * 1.25f);
    }

    internal void SetTabVisible(bool visible)
    {
        if (visible)
        {
            Render();
            Layout();
            return;
        }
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
        if (rarity == CodexRarity.Hidden && !visible.Any(entry => entry.Hidden)) rarity = null;
        var selected = Color.Lerp(WeaponCodexLayout.Panel, WeaponCodexLayout.Accent, 0.28f);
        for (int i = 0; i < discoveryButtons.Length; i++)
            discoveryButtons[i].image.color = i == (int)discovery ? selected : WeaponCodexLayout.Panel;
        rarityLabel.text = (rarity.HasValue ? WeaponCodexLayout.RarityNames[(int)rarity.Value] : "모든 희귀도") + "  ›";
        sortLabel.text = SortLabels[(int)sort] + "  ›";
        var entries = WeaponCodexProgress.Filter(visible, service.Data, discovery, rarity, sort);
        empty.gameObject.SetActive(entries.Count == 0);
        for (int i = 0; i < entries.Count; i++)
        {
            if (i == cards.Count) cards.Add(new Card(content, font, openDetail));
            var entry = entries[i];
            cards[i].Bind(entry, service.RecordFor(entry.Id) != null, service.IsNew(entry.Id));
        }
        for (int i = entries.Count; i < cards.Count; i++) cards[i].Hide();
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
            fills[i].rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio * fills.Length - i), 1);
            fills[i].color = ready ? WeaponCodexLayout.Accent : WeaponCodexLayout.RarityColors[2];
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
        foreach (var card in cards) card.Hide();
    }

    private void StopGlow()
    {
        glow?.Kill();
        glow = null;
    }

    private static readonly string[] SortLabels = { "번호 ↑", "번호 ↓", "희귀도 ↑", "희귀도 ↓" };

    private void OpenSortMenu() => OpenMenu("정렬", SortLabels.Select((label, index) =>
        (label, (Action)(() => sort = (CodexSort)index))));

    private void OpenRarityMenu()
    {
        int count = service.PublicEntries.Any(entry => entry.Hidden) ? 8 : 7;
        var options = new List<(string, Action)> { ("모든 희귀도", () => rarity = null) };
        options.AddRange(WeaponCodexLayout.RarityNames.Take(count).Select((label, index) =>
            (label, (Action)(() => rarity = (CodexRarity)index))));
        OpenMenu("희귀도", options);
    }

    private void OpenMenu(string title, IEnumerable<(string Label, Action Select)> options)
    {
        if (IsMenuOpen) return;
        menu = TraitScreen.Box("Filter Picker", layer);
        TraitScreen.Stretch(menu);
        var backdrop = WeaponCodexLayout.Surface("Filter Backdrop", menu, new Color(0, 0, 0, 0.65f), true);
        TraitScreen.Stretch(backdrop.rectTransform);
        backdrop.gameObject.AddComponent<Button>().onClick.AddListener(CloseMenu);
        var panel = WeaponCodexLayout.Surface("Options", menu, WeaponCodexLayout.Background, true).rectTransform;
        panel.anchorMin = new Vector2(0.17f, 0.2f);
        panel.anchorMax = new Vector2(0.83f, 0.8f);
        panel.offsetMin = panel.offsetMax = Vector2.zero;
        var menuLayout = WeaponCodexLayout.Column(panel, 10, 6);
        menuLayout.childForceExpandHeight = true;
        var caption = WeaponCodexLayout.Label("Title", panel, font, title, 24, TextAlignmentOptions.Center);
        WeaponCodexLayout.Size(caption, 24);
        var choices = options.ToArray();
        for (int i = 0; i < choices.Length; i += 2)
        {
            var row = WeaponCodexLayout.Row("Options Row", panel, 30);
            foreach (var choice in choices.Skip(i).Take(2))
            {
                WeaponCodexLayout.Button(choice.Label, row, font, () =>
                {
                    choice.Select();
                    CloseMenu();
                    FilterChanged();
                }, out var label);
                label.fontSize = 21;
            }
        }
    }

    internal void CloseMenu()
    {
        if (menu == null) return;
        menu.gameObject.SetActive(false);
        UnityEngine.Object.Destroy(menu.gameObject);
        menu = null;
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
            var art = WeaponCodexLayout.Surface("Square Art", inner.transform, new Color(0, 0, 0, 0.18f));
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
            title.transform.SetAsLastSibling();
            title.rectTransform.anchorMin = Vector2.zero;
            title.rectTransform.anchorMax = new Vector2(1, 0.2f);
            title.rectTransform.offsetMin = new Vector2(3, 0);
            title.rectTransform.offsetMax = new Vector2(-3, 0);
            title.fontSize = 11;
            var badgeLabel = WeaponCodexLayout.Label("NEW", root, font, "NEW", 9, TextAlignmentOptions.Center);
            var badgeRect = badgeLabel.rectTransform;
            badgeRect.anchorMin = badgeRect.anchorMax = badgeRect.pivot = Vector2.one;
            badgeRect.anchoredPosition = new Vector2(-3, -2);
            badgeRect.sizeDelta = new Vector2(25, 13);
            badgeLabel.color = WeaponCodexLayout.Accent;
            badgeLabel.fontStyle = FontStyles.Bold;
            badge = badgeLabel.gameObject;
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
            button.image.color = tint;
            inner.color = Color.Lerp(WeaponCodexLayout.Panel, tint, 0.13f);
            title.text = found ? entry.Weapon.WeaponName : "???";
            WeaponCodexLayout.LoadArt(image, entry.Weapon, !found, preserveAspect: false);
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
