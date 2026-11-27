using System;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class TraitNodeView : MonoBehaviour
{
    private static readonly Color Impact = new(0.71f, 0.28f, 0.25f);
    private RectTransform visuals;
    private Image border;
    private Image background;
    private Image icon;
    private TextMeshProUGUI caption;
    private Sequence feedback;
    private Color normalBorder;

    public void Bind(TMP_FontAsset font, string iconAddress, Action clicked)
    {
        visuals = TraitScreen.Box("Tile", transform);
        TraitScreen.Stretch(visuals);
        border = visuals.gameObject.AddComponent<Image>();
        var panel = TraitScreen.Box("Interior", visuals);
        TraitScreen.Stretch(panel, 2, 2, 2, 2);
        background = panel.gameObject.AddComponent<Image>();
        var button = visuals.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.onClick.AddListener(() => clicked());
        caption = TraitScreen.Text("Caption", panel, font, "", 15, TextAlignmentOptions.Center);
        TraitScreen.Stretch(caption.rectTransform, 6, 6, 4, 4);
        if (string.IsNullOrWhiteSpace(iconAddress))
            return;

        var iconRect = TraitScreen.Box("Trait icon", panel);
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0, 0.5f);
        iconRect.anchoredPosition = new Vector2(19, 0);
        iconRect.sizeDelta = new Vector2(26, 26);
        icon = iconRect.gameObject.AddComponent<Image>();
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        TraitScreen.Stretch(caption.rectTransform, 34, 6, 4, 4);
    }

    public void RefreshIcon(string address)
    {
        if (icon != null)
            GameManager.Instance.aAResourceManager.SetSpriteAsync(address, icon).Forget();
    }

    public void Show(string name, string state, int rank, int maximum, bool unlocked, bool selected)
    {
        caption.text = $"{name}\n{rank}/{maximum}  ·  {state}";
        normalBorder = selected ? TraitScreen.Accent : new Color(0.30f, 0.34f, 0.38f);
        if (feedback == null)
            border.color = normalBorder;
        background.color = unlocked ? new Color(0.16f, 0.22f, 0.25f) : new Color(0.12f, 0.15f, 0.18f);
        caption.color = unlocked ? TraitScreen.Ink : TraitScreen.Muted;
    }

    public void PlayBlocked()
    {
        ResetFeedback();
        feedback = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        border.color = Impact;
        feedback.Join(visuals.DOShakeAnchorPos(0.32f, new Vector2(6, 0), 12, 0, false, true));
        feedback.Join(DOTween.To(() => 0f, blend => border.color = Color.Lerp(Impact, normalBorder, blend), 1f, 0.32f));
        feedback.OnComplete(ResetFeedback);
    }

    private void OnDisable() => ResetFeedback();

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
}
