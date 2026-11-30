using System;
using DG.Tweening;
using TMPro;
using Traits;
using UnityEngine;
using UnityEngine.UI;

public sealed class TraitNodeView : MonoBehaviour
{
    internal static readonly Color Impact = new(0.71f, 0.28f, 0.25f);
    private static readonly Color Selected = new(0.49f, 0.84f, 0.94f);
    private readonly RectTransform[] corners = new RectTransform[4];
    private RectTransform visuals;
    private Image border;
    private Image background;
    private TraitLineGraphic icon;
    private TraitLineGraphic lockIcon;
    private TMP_Text caption;
    private TMP_Text rankLabel;
    private Tween feedback;
    private Tween lockFade;
    private Tween pulse;
    private Color normalBorder;

    internal static string IconKey(TraitDefinition trait) => trait.Id switch
    {
        "enh_concentration" or "enh_focus_unlock" or "soul_warning" => "focus",
        "enh_precision" or "enh_uncommon_mastery" => "target",
        "enh_practice" or "soul_echo" or "soul_devour" => "echo",
        "enh_warmup" or "soul_phoenix" => "flame",
        "enh_flow" or "soul_awaken" => "spark",
        "soul_blessing" or "soul_full" => "shield",
        "soul_fortitude" => "guard",
        "soul_endure" => "hourglass",
        "soul_bond" or "soul_eternal" => "bond",
        "soul_will" => "sword",
        _ => trait.Category
    };

    internal void Bind(TMP_FontAsset font, TraitDefinition trait, Action clicked)
    {
        visuals = (RectTransform)transform.Find("Visuals");
        border = visuals.gameObject.AddComponent<Image>();
        border.raycastTarget = false;
        var panel = (RectTransform)visuals.Find("Interior");
        TraitScreen.Stretch(panel, 1.5f, 1.5f, 1.5f, 1.5f);
        background = panel.gameObject.AddComponent<Image>();
        background.raycastTarget = false;
        if (clicked != null)
        {
            var target = gameObject.AddComponent<Image>();
            target.color = Color.clear;
            var button = gameObject.AddComponent<Button>();
            button.targetGraphic = target;
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => clicked());
        }

        var iconRect = (RectTransform)panel.Find("Icon");
        Anchor(iconRect, new Vector2(0.5f, 1), new Vector2(0, -34), new Vector2(61, 61));
        var iconBackground = iconRect.gameObject.AddComponent<Image>();
        iconBackground.color = TraitScreen.Surface;
        iconBackground.raycastTarget = false;
        icon = TraitScreen.Box("Line icon", iconRect).gameObject.AddComponent<TraitLineGraphic>();
        TraitScreen.Stretch(icon.rectTransform, 7, 7, 7, 7);
        icon.raycastTarget = false;
        icon.SetTraitIcon(trait);

        var nameArea = (RectTransform)panel.Find("Name");
        TraitScreen.Stretch(nameArea, 2, 2, 66, 2);
        caption = TraitScreen.Text("Caption", nameArea, font, trait.Name, 12, TextAlignmentOptions.Center);
        caption.fontSizeMin = 10;
        caption.maxVisibleLines = 2;
        TraitScreen.Stretch(caption.rectTransform);

        var rankArea = (RectTransform)panel.Find("Rank");
        Anchor(rankArea, Vector2.one, new Vector2(-20, -56), new Vector2(28, 16));
        var badge = rankArea.gameObject.AddComponent<Image>();
        badge.color = TraitScreen.Panel;
        badge.raycastTarget = false;
        rankLabel = TraitScreen.Text("Value", rankArea, font, "", 11, TextAlignmentOptions.Center);
        TraitScreen.Stretch(rankLabel.rectTransform);

        var lockArea = (RectTransform)panel.Find("Lock");
        Anchor(lockArea, Vector2.one, new Vector2(-15, -13), new Vector2(14, 14));
        lockIcon = lockArea.gameObject.AddComponent<TraitLineGraphic>();
        lockIcon.raycastTarget = false;
        lockIcon.SetIcon("lock");
        lockIcon.color = TraitScreen.Muted;
    }

    internal TMP_Text BindEffectCard(TMP_FontAsset font, TraitDefinition trait, Color categoryColor)
    {
        Bind(font, trait, null);
        normalBorder = border.color = categoryColor;
        background.color = Color.Lerp(TraitScreen.Panel, categoryColor, 0.15f);
        icon.Tint(TraitScreen.Ink);
        lockIcon.gameObject.SetActive(false);
        rankLabel.transform.parent.gameObject.SetActive(false);

        var nameArea = (RectTransform)caption.rectTransform.parent;
        Anchor(nameArea, new Vector2(0.5f, 1), new Vector2(0, -82), new Vector2(126, 34));
        caption.fontSizeMax = caption.fontSize = 16;
        caption.fontSizeMin = 13;
        var summary = TraitScreen.Text("Effect", background.transform, font, "", 15, TextAlignmentOptions.Center);
        summary.fontSizeMin = 12;
        TraitScreen.Stretch(summary.rectTransform, 7, 7, 100, 8);
        return summary;
    }

    internal void Show(int rank, int maximum, bool unlocked, bool playUnlock)
    {
        bool master = rank == maximum && unlocked;
        normalBorder = master ? TraitScreen.Accent : unlocked ? new Color(0.44f, 0.55f, 0.61f) : new Color(0.27f, 0.34f, 0.39f);
        if (feedback == null)
            border.color = normalBorder;
        background.color = master ? new Color(0.28f, 0.22f, 0.14f) : unlocked ? TraitScreen.Panel : new Color(0.12f, 0.16f, 0.19f);
        caption.color = rankLabel.color = master ? TraitScreen.Accent : unlocked ? TraitScreen.Ink : TraitScreen.Muted;
        icon.Tint(caption.color);
        rankLabel.text = $"{rank}/{maximum}";
        if (playUnlock)
        {
            lockFade?.Kill();
            lockIcon.gameObject.SetActive(true);
            lockFade = lockIcon.DOFade(0, 0.38f).SetUpdate(true).OnComplete(() =>
            {
                lockIcon.gameObject.SetActive(false);
                lockFade = null;
            });
            PlayBorder(TraitScreen.Accent, false);
        }
        else if (!unlocked || lockFade == null)
        {
            lockFade?.Kill();
            lockFade = null;
            lockIcon.color = TraitScreen.Muted;
            lockIcon.gameObject.SetActive(!unlocked);
        }
    }

    internal void Select(RectTransform selection)
    {
        Deselect();
        for (int i = 0; i < corners.Length; i++)
        {
            var corner = corners[i] = TraitScreen.Box("Bracket", selection);
            float x = i % 2 == 0 ? 1 : -1;
            float y = i < 2 ? 1 : -1;
            var horizontal = TraitScreen.Box("Horizontal", corner);
            Anchor(horizontal, new Vector2(0.5f, 0.5f), new Vector2(5 * x, 0), new Vector2(12, 2));
            var vertical = TraitScreen.Box("Vertical", corner);
            Anchor(vertical, new Vector2(0.5f, 0.5f), new Vector2(0, 5 * y), new Vector2(2, 12));
            foreach (var stroke in new[] { horizontal, vertical })
            {
                var mark = stroke.gameObject.AddComponent<Image>();
                mark.color = Selected;
                mark.raycastTarget = false;
            }
        }

        float gap = 5;
        PositionCorners(gap);
        pulse = DOTween.To(() => gap, value => { gap = value; PositionCorners(gap); }, 9, 0.6f)
            .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
    }

    internal void Deselect()
    {
        pulse?.Kill();
        pulse = null;
        for (int i = 0; i < corners.Length; i++)
        {
            if (corners[i] == null)
                continue;
            corners[i].gameObject.SetActive(false);
            Destroy(corners[i].gameObject);
            corners[i] = null;
        }
    }

    private void PositionCorners(float gap)
    {
        var card = (RectTransform)transform;
        for (int i = 0; i < corners.Length; i++)
        {
            float x = i % 2 == 0 ? -1 : 1;
            float y = i < 2 ? -1 : 1;
            var position = card.anchoredPosition + new Vector2(x * (card.rect.width / 2 + gap), y * (card.rect.height / 2 + gap));
            Anchor(corners[i], new Vector2(0.5f, 1), position, Vector2.zero);
        }
    }

    public void PlayBlocked() => PlayBorder(Impact, true);

    private void PlayBorder(Color highlight, bool shake)
    {
        ResetFeedback();
        border.color = highlight;
        var effect = DOTween.Sequence().SetUpdate(true);
        float duration = shake ? 0.32f : 0.38f;
        effect.Join(DOTween.To(() => 0f, blend => border.color = Color.Lerp(highlight, normalBorder, blend), 1f, duration));
        if (shake)
            effect.Join(visuals.DOShakeAnchorPos(duration, new Vector2(6, 0), 12, 0, false, true));
        feedback = effect.OnComplete(ResetFeedback);
    }

    private void OnDisable()
    {
        Deselect();
        ResetFeedback();
        lockFade?.Kill();
        lockFade = null;
    }

    private void ResetFeedback()
    {
        var previous = feedback;
        feedback = null;
        previous?.Kill();
        if (visuals == null)
            return;
        visuals.anchoredPosition = Vector2.zero;
        border.color = normalBorder;
    }

    internal static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }
}
