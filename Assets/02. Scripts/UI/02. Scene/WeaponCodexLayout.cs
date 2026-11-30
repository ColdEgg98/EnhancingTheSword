using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal static class WeaponCodexLayout
{
    internal static readonly Color Background = new Color32(244, 225, 185, 255);
    internal static readonly Color Panel = new Color32(222, 195, 148, 255);
    internal static readonly Color Border = new Color32(137, 106, 69, 255);
    internal static readonly Color Accent = new Color32(228, 190, 116, 255);
    internal static readonly Color Ink = new Color32(59, 36, 20, 255);
    internal static readonly Color Cream = new Color32(255, 241, 207, 255);
    internal static readonly Color Muted = new Color32(111, 79, 50, 255);
    internal static readonly Color Dot = new Color32(226, 78, 90, 255);
    internal static readonly Color[] RarityColors =
    {
        new Color32(164, 176, 182, 255), new Color32(125, 191, 145, 255),
        new Color32(121, 170, 226, 255), new Color32(234, 198, 113, 255),
        new Color32(191, 154, 231, 255), new Color32(237, 156, 112, 255),
        new Color32(249, 216, 146, 255), new Color32(235, 159, 208, 255)
    };
    internal static readonly string[] RarityNames = { "커먼", "언커먼", "레어", "유니크", "크로니클", "신화", "마스터", "히든" };
    internal static readonly string[] OutcomeNames = { "성공", "유지", "하락", "파괴" };
    internal static readonly Color[] OutcomeColors =
    {
        new Color32(138, 210, 162, 255), new Color32(190, 197, 211, 255),
        Accent, new Color32(241, 140, 145, 255)
    };

    internal static Image Surface(string name, Transform parent, Color color, bool raycast = false)
    {
        var image = TraitScreen.Box(name, parent).gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    internal static TextMeshProUGUI Label(string name, Transform parent, TMP_FontAsset font, string text,
        float size, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        var label = TraitScreen.Text(name, parent, font, text, size, alignment);
        label.raycastTarget = false;
        label.richText = false;
        label.color = Ink;
        return label;
    }

    internal static Button Button(string text, Transform parent, TMP_FontAsset font, Action onClick, out TextMeshProUGUI label)
    {
        var surface = Surface(text, parent, Panel, true);
        var button = surface.gameObject.AddComponent<Button>();
        button.targetGraphic = surface;
        button.onClick.AddListener(() => onClick());
        label = Label("Label", button.transform, font, text, 14, TextAlignmentOptions.Center);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.overflowMode = TextOverflowModes.Ellipsis;
        TraitScreen.Stretch(label.rectTransform, 4, 4, 1, 1);
        return button;
    }

    internal static LayoutElement Size(Component item, float height, float width = -1, bool flexibleHeight = false)
    {
        var layout = item.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;
        layout.preferredWidth = width;
        layout.flexibleHeight = flexibleHeight ? 1 : 0;
        return layout;
    }

    internal static VerticalLayoutGroup Column(RectTransform rect, int margin = 0, float spacing = 0)
    {
        var group = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        group.padding = new RectOffset(margin, margin, margin, margin);
        group.spacing = spacing;
        group.childControlWidth = group.childControlHeight = true;
        group.childForceExpandWidth = true;
        group.childForceExpandHeight = false;
        return group;
    }

    internal static RectTransform Row(string name, Transform parent, float height, int margin = 0, float spacing = 5)
    {
        var rect = TraitScreen.Box(name, parent);
        Size(rect, height);
        var row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset(margin, margin, 0, 0);
        row.spacing = spacing;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = true;
        return rect;
    }

    internal static ScrollRect Scroll(string name, Transform parent, out RectTransform viewport, out RectTransform content)
    {
        var rect = TraitScreen.Box(name, parent);
        var scroll = rect.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28;
        viewport = Surface("Viewport", rect, Color.clear, true).rectTransform;
        viewport.gameObject.AddComponent<RectMask2D>();
        TraitScreen.Stretch(viewport);
        content = TraitScreen.Box("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        content.anchoredPosition = Vector2.zero;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = content;
        return scroll;
    }

    internal static GameObject Badge(Transform target, Sprite sprite, float inset = 4)
    {
        var image = Surface("Unread", target, Dot);
        image.sprite = sprite;
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(9, 9);
        rect.anchoredPosition = new Vector2(-inset, -inset);
        rect.gameObject.SetActive(false);
        return rect.gameObject;
    }

    internal static void LoadArt(Image image, Weapon weapon, bool silhouette, bool preserveAspect = true)
    {
        image.sprite = null;
        image.color = Color.clear;
        image.preserveAspect = preserveAspect;
        GameManager.Instance.aAResourceManager.SetSpriteAsync(weapon, image,
            silhouette ? new Color32(18, 22, 27, 255) : Color.white).Forget();
    }
}
