using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal readonly struct WeaponBoxGridMode
{
    internal readonly int Columns;
    internal readonly float HeightRatio, RevealInterval;
    internal readonly bool ShowNames, RevealRows;

    private WeaponBoxGridMode(int columns, float heightRatio, bool showNames, bool revealRows, float interval)
    {
        Columns = columns;
        HeightRatio = heightRatio;
        ShowNames = showNames;
        RevealRows = revealRows;
        RevealInterval = interval;
    }

    internal static WeaponBoxGridMode ForCount(int count) => count >= 20
        ? new WeaponBoxGridMode(5, 1f, false, true, 0.16f)
        : new WeaponBoxGridMode(3, 4f / 3f, true, false, 0.05f);
}

internal sealed class WeaponBoxResults
{
    private const float RevealDuration = 0.15f;
    private const float PlaybackSpeed = 1.3f;
    private static readonly int EffectTime = Shader.PropertyToID("_EffectTime");
    private readonly GameManager game;
    private readonly TMP_FontAsset font;
    private readonly RectTransform panel;
    private readonly WeaponCodexDetailView detail;
    private readonly WeaponBoxStage visuals;
    private readonly Dictionary<ERarity, Material> glowMaterials = new();
    private readonly List<(RectTransform Rect, CanvasGroup Reveal, Image Art)> cards = new();
    private WeaponBoxGridMode mode = WeaponBoxGridMode.ForCount(0);
    private float elapsed;
    private bool revealing;

    internal ScrollRect Scroll { get; }
    internal GridLayoutGroup Grid { get; }
    internal bool DetailOpen => detail?.IsOpen == true;

    internal WeaponBoxResults(GameManager game, TMP_FontAsset font, RectTransform panel,
        RectTransform modalHost, WeaponBoxStage visuals, Action confirm)
    {
        this.game = game;
        this.font = font;
        this.panel = panel;
        this.visuals = visuals;
        if (game.weaponCodex != null)
            detail = new WeaponCodexDetailView(game.weaponCodex, modalHost, font);

        WeaponCodexLayout.Column(panel, 8, 6);
        Scroll = WeaponCodexLayout.Scroll("Result Cards", panel, out var viewport, out var content);
        viewport.gameObject.AddComponent<WeaponBoxGridTap>().Clicked = RevealAll;
        WeaponCodexLayout.Size(Scroll, 1, flexibleHeight: true);
        Grid = content.gameObject.AddComponent<GridLayoutGroup>();
        Grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        Grid.childAlignment = TextAnchor.UpperCenter;
        var close = WeaponCodexLayout.Button("확인", panel, font, confirm, out _);
        WeaponCodexLayout.Size(close, 44);
    }

    internal void Resize(RectTransform safe)
    {
        float width = Mathf.Min(420, safe.sizeDelta.x - 16);
        panel.sizeDelta = new Vector2(width, safe.sizeDelta.y - 16);
        float available = width - 16 - Grid.padding.horizontal - Grid.spacing.x * (mode.Columns - 1);
        float cell = Mathf.Max(1, available / mode.Columns);
        Grid.cellSize = new Vector2(cell, cell * mode.HeightRatio);
        detail?.SetSafeArea(safe.localScale, safe.sizeDelta, safe.anchorMin);
    }

    internal void Show(WeaponBoxResult result, RectTransform safe)
    {
        Clear();
        mode = WeaponBoxGridMode.ForCount(result.Cards.Count);
        Grid.constraintCount = mode.Columns;
        int edge = mode.RevealRows ? 6 : 10;
        Grid.padding = new RectOffset(edge, edge, edge, edge);
        Grid.spacing = mode.RevealRows ? new Vector2(10, 11) : new Vector2(20, 21);
        Resize(safe);
        elapsed = 0;
        foreach (var card in result.Cards) Add(card);
        UpdateGlowTime();
        revealing = true;
        RenderReveal();
        Canvas.ForceUpdateCanvases();
        Scroll.StopMovement();
        Scroll.verticalNormalizedPosition = 1;
    }

    private void Add(WeaponBoxResult.Card card)
    {
        var rarity = card.Rarity;
        var tint = WeaponBoxPresentation.BeamColor(rarity);
        var border = WeaponCodexLayout.Surface("Weapon Card", Grid.transform, tint, true);
        var frame = border.rectTransform;
        var button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = border;
        if (card.Weapon != null) button.onClick.AddListener(() => OpenDetail(card.Weapon));
        else button.onClick.AddListener(RevealAll);
        var reveal = frame.gameObject.AddComponent<CanvasGroup>();
        cards.Add((frame, reveal, null));

        var inside = WeaponCodexLayout.Surface("Card Background", frame, WeaponCodexLayout.Cream).rectTransform;
        TraitScreen.Stretch(inside, 2, 2, 2, 2);
        var image = WeaponCodexLayout.Surface("Weapon Image", inside, Color.clear);
        if (mode.ShowNames)
        {
            image.rectTransform.anchorMin = new Vector2(0, 1);
            image.rectTransform.anchorMax = Vector2.one;
            image.rectTransform.pivot = new Vector2(0.5f, 1);
            image.rectTransform.sizeDelta = new Vector2(-8, 0);
            image.rectTransform.anchoredPosition = new Vector2(0, -4);
            var square = image.gameObject.AddComponent<AspectRatioFitter>();
            square.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;

            var name = WeaponCodexLayout.Label("Weapon Name", inside, font, card.Name, 13,
                TextAlignmentOptions.Center);
            name.rectTransform.anchorMin = Vector2.zero;
            name.rectTransform.anchorMax = new Vector2(1, 0.24f);
            name.rectTransform.offsetMin = new Vector2(3, 1);
            name.rectTransform.offsetMax = new Vector2(-3, 0);
            name.enableAutoSizing = true;
            name.fontSizeMin = 9;
            name.fontSizeMax = 13;
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;
        }
        else
            TraitScreen.Stretch(image.rectTransform, 3, 3, 3, 3);

        image.preserveAspect = true;
        if (card.Weapon != null) game.aAResourceManager.SetSpriteAsync(card.Weapon, image).Forget();
        else { image.sprite = GuildShop.Art(card.Part); image.color = Color.white; image.preserveAspect = true; }
        cards[cards.Count - 1] = (frame, reveal, image);

        if (card.IsNew)
        {
            var tag = WeaponCodexLayout.Label("First Discovery", inside, font, "NEW", mode.ShowNames ? 13 : 9);
            tag.fontStyle = FontStyles.Bold;
            var rect = tag.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1);
            rect.sizeDelta = new Vector2(mode.ShowNames ? 44 : 31, mode.ShowNames ? 19 : 14);
            rect.anchoredPosition = new Vector2(3, -2);
        }

        if (visuals != null && visuals.BorderShader != null && WeaponBoxPresentation.IsSpecial(rarity))
        {
            var rim = TraitScreen.Box("SDF Outer Glow", frame).gameObject.AddComponent<WeaponBoxCardGlow>();
            TraitScreen.Stretch(rim.rectTransform);
            float glowWidth = rarity switch
            {
                ERarity.유니크 => 5.5f,
                ERarity.크로니클 => 8.5f,
                ERarity.신화 => 9f,
                _ => 8f
            };
            rim.SetAppearance(GetGlowMaterial(rarity), tint, glowWidth * (mode.RevealRows ? 0.5f : 1f));
        }
    }

    private Material GetGlowMaterial(ERarity rarity)
    {
        if (glowMaterials.TryGetValue(rarity, out var material)) return material;
        material = new Material(visuals.BorderShader);
        string keyword = rarity switch
        {
            ERarity.크로니클 => "CARD_GLOW_CHRONICLE",
            ERarity.신화 => "CARD_GLOW_MYTH_FLAME",
            ERarity.마스터 => "CARD_GLOW_MASTER",
            _ => null
        };
        if (keyword != null)
        {
            material.EnableKeyword(keyword);
            material.SetTexture("_NoiseTex", rarity == ERarity.마스터 ? visuals.GlowNoise : visuals.SmoothGlowNoise);
        }
        glowMaterials.Add(rarity, material);
        return material;
    }

    private void OpenDetail(Weapon weapon)
    {
        if (DetailOpen) return;
        Scroll.StopMovement();
        detail?.Open(weapon.Index);
    }

    internal void CloseDetail() => detail?.Close();

    internal void Update(float delta)
    {
        if (cards.Count == 0 || DetailOpen) return;
        elapsed += delta * PlaybackSpeed;
        UpdateGlowTime();
        if (revealing) RenderReveal();
    }

    private void UpdateGlowTime()
    {
        foreach (var material in glowMaterials.Values)
            material.SetFloat(EffectTime, elapsed);
    }

    private void RenderReveal(bool immediate = false)
    {
        bool pending = false;
        bool startedReveal = false;
        for (int i = 0; i < cards.Count; i++)
        {
            int order = mode.RevealRows ? i / mode.Columns : i;
            float fraction = immediate ? 1f : WeaponBoxPresentation.Smooth(elapsed, order * mode.RevealInterval,
                order * mode.RevealInterval + RevealDuration);
            var card = cards[i];
            startedReveal |= fraction > 0 && card.Reveal.alpha == 0;
            card.Reveal.alpha = fraction;
            card.Reveal.blocksRaycasts = fraction > 0.05f;
            card.Rect.localScale = Vector3.one * Mathf.Lerp(0.87f, 1f, fraction);
            pending |= fraction < 1;
        }
        revealing = pending;
        if (!immediate && startedReveal)
            game.soundManager?.PlayFixedPitchSFX("PickupCard");
    }

    private void RevealAll()
    {
        if (!mode.RevealRows || !revealing || DetailOpen) return;
        RenderReveal(immediate: true);
    }

    internal void Clear()
    {
        if (DetailOpen) detail.Close();
        revealing = false;
        foreach (var card in cards)
        {
            game.aAResourceManager.CancelSpriteLoad(card.Art);
            card.Rect.gameObject.SetActive(false);
            card.Rect.SetParent(null, false);
            UnityEngine.Object.Destroy(card.Rect.gameObject);
        }
        cards.Clear();
    }

    internal void Dispose()
    {
        Clear();
        foreach (var material in glowMaterials.Values)
            UnityEngine.Object.Destroy(material);
        glowMaterials.Clear();
    }
}
