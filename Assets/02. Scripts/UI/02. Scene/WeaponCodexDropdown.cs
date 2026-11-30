using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class WeaponCodexDropdown
{
    private const float RowHeight = 46;
    private const float Inset = 15;
    private const float Gap = 3;
    private readonly WeaponCodexSkin skin;
    private readonly TMP_FontAsset font;
    private readonly RectTransform overlay, safe, panel, content;
    private readonly ScrollRect scroll;
    private readonly Image pointer;
    private readonly Button[] anchors;
    private readonly Image[] chevrons;
    private readonly Action<int> toggle;
    private readonly List<Button> rows = new();
    private readonly Vector3[] corners = new Vector3[4];
    private GameObject previousFocus;
    private int current = -1;
    internal bool IsOpen => current >= 0;

    internal WeaponCodexDropdown(RectTransform layer, WeaponCodexSkin skin, TMP_FontAsset font,
        Button[] anchors, Image[] chevrons, Action<int> toggle)
    {
        this.skin = skin;
        this.font = font;
        this.anchors = anchors;
        this.chevrons = chevrons;
        this.toggle = toggle;
        overlay = TraitScreen.Box("Dropdown Overlay", layer);
        TraitScreen.Stretch(overlay);
        var ownerCanvas = layer.GetComponentInParent<Canvas>(true);
        var overlayCanvas = overlay.gameObject.AddComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingLayerID = ownerCanvas.sortingLayerID;
        overlayCanvas.sortingOrder = ownerCanvas.sortingOrder + 1;
        overlay.gameObject.AddComponent<GraphicRaycaster>();
        var blocker = WeaponCodexLayout.Surface("Outside Click Blocker", overlay, Color.clear, true);
        blocker.canvasRenderer.cullTransparentMesh = false;
        TraitScreen.Stretch(blocker.rectTransform);
        var trigger = blocker.gameObject.AddComponent<EventTrigger>();
        var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        click.callback.AddListener(data => OnOutsideClick((PointerEventData)data));
        trigger.triggers.Add(click);

        safe = TraitScreen.Box("Dropdown Safe Area", overlay);
        panel = UnityEngine.Object.Instantiate(skin.dropdownPanel, safe, false).rectTransform;
        panel.name = "Anchored Dropdown Panel";
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0, 1);
        scroll = WeaponCodexLayout.Scroll("Option Scroll", panel, out _, out content);
        TraitScreen.Stretch((RectTransform)scroll.transform, Inset, Inset, Inset + 2, Inset);
        WeaponCodexLayout.Column(content);
        pointer = WeaponCodexSkin.Icon("Pointer", safe, skin.pointer);
        pointer.preserveAspect = false;
        pointer.rectTransform.anchorMin = pointer.rectTransform.anchorMax = new Vector2(0, 1);
        pointer.rectTransform.sizeDelta = new Vector2(19, 11);
        overlay.gameObject.SetActive(false);
    }

    internal void SetSafeArea(RectTransform frame)
    {
        Close();
        safe.anchorMin = safe.anchorMax = frame.anchorMin;
        safe.sizeDelta = frame.sizeDelta;
        safe.localScale = frame.localScale;
        safe.anchoredPosition = Vector2.zero;
    }

    private void OnOutsideClick(PointerEventData data)
    {
        for (int index = 0; index < anchors.Length; index++)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)anchors[index].transform,
                    data.position, data.pressEventCamera)) continue;
            toggle(index);
            return;
        }
        Close();
    }

    internal void Open(int index, IReadOnlyList<(string Label, Sprite Gem)> options, int selected, Action<int> select)
    {
        bool wasOpen = IsOpen;
        int previous = current;
        Close();
        if (previous == index) return;
        current = index;
        previousFocus = wasOpen ? anchors[index].gameObject : EventSystem.current?.currentSelectedGameObject;
        skin.Style(anchors[index], true, anchor: true);
        chevrons[index].sprite = skin.up;
        overlay.gameObject.SetActive(true);
        var widest = 0f;
        for (int i = 0; i < options.Count; i++)
        {
            var option = options[i];
            int choice = i;
            var row = AddRow(option.Label, option.Gem, i == selected, i < options.Count - 1, () =>
            {
                Close();
                if (choice != selected) select(choice);
            }, out float preferredWidth);
            widest = Mathf.Max(widest, preferredWidth);
            rows.Add(row);
        }
        for (int i = 0; i < rows.Count; i++)
        {
            rows[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = i > 0 ? rows[i - 1] : null,
                selectOnDown = i < rows.Count - 1 ? rows[i + 1] : null
            };
        }

        Canvas.ForceUpdateCanvases();
        ((RectTransform)anchors[index].transform).GetWorldCorners(corners);
        var topLeft = (Vector2)safe.InverseTransformPoint(corners[1]) - new Vector2(safe.rect.xMin, safe.rect.yMax);
        var bottomRight = (Vector2)safe.InverseTransformPoint(corners[3]) - new Vector2(safe.rect.xMin, safe.rect.yMax);
        float minimum = index == 0 ? 176 : 205;
        float margin = Mathf.Min(6, safe.rect.width * 0.05f);
        float width = Mathf.Min(safe.rect.width - 2 * margin,
            Mathf.Max(minimum, bottomRight.x - topLeft.x, widest + 2 * Inset + 58));
        float desiredHeight = options.Count * RowHeight + 2 * Inset + 2;
        float below = Mathf.Max(0, safe.rect.height + bottomRight.y - Gap);
        float above = Mathf.Max(0, -topLeft.y - Gap);
        bool upward = below < desiredHeight && above > below;
        float height = Mathf.Min(desiredHeight, upward ? above : below);
        float left = Mathf.Clamp(topLeft.x, margin, safe.rect.width - width - margin);
        float top = upward ? topLeft.y + Gap + height : bottomRight.y - Gap;
        panel.sizeDelta = new Vector2(width, height);
        panel.anchoredPosition = new Vector2(left, top);

        var connector = pointer.rectTransform;
        connector.pivot = new Vector2(0.5f, 0);
        float inset = Mathf.Min(13, width / 2);
        float center = Mathf.Clamp((topLeft.x + bottomRight.x) / 2, left + inset, left + width - inset);
        connector.anchoredPosition = new Vector2(center, upward ? top - height + 5 : top - 5);
        connector.localScale = new Vector3(1, upward ? -1 : 1, 1);

        Canvas.ForceUpdateCanvases();
        scroll.StopMovement();
        float overflow = content.rect.height - scroll.viewport.rect.height;
        scroll.verticalNormalizedPosition = overflow > 0 ? 1 - Mathf.Clamp01(selected * RowHeight / overflow) : 1;
        EventSystem.current?.SetSelectedGameObject(rows[selected].gameObject);
    }

    private Button AddRow(string text, Sprite gem, bool selected, bool hasSeparator, Action onClick, out float width)
    {
        var button = WeaponCodexLayout.Button(text, content, font, onClick, out var label);
        if (selected) WeaponCodexSkin.Apply(button.image, skin.selected);
        else button.image.color = Color.clear;
        button.transition = Selectable.Transition.None;
        WeaponCodexLayout.Size(button, RowHeight);
        label.alignment = TextAlignmentOptions.Left;
        label.fontSize = 16;
        label.fontSizeMin = 15;
        label.fontSizeMax = 16;
        label.fontStyle = FontStyles.Bold;
        TraitScreen.Stretch(label.rectTransform, gem != null ? 31 : 7, 24, 0, 0);
        width = label.preferredWidth;
        if (gem != null) PlaceIcon("Rarity Gem", gem, button.transform, 0, 5, 23);
        if (selected) PlaceIcon("Selection Check", skin.check, button.transform, 1, -4, 17);
        if (hasSeparator)
        {
            var line = WeaponCodexSkin.Icon("Row Separator", button.transform, skin.separator);
            line.preserveAspect = false;
            line.rectTransform.anchorMin = Vector2.zero;
            line.rectTransform.anchorMax = Vector2.right;
            line.rectTransform.offsetMin = new Vector2(3, 0);
            line.rectTransform.offsetMax = new Vector2(-3, 1);
        }
        return button;
    }

    private static void PlaceIcon(string name, Sprite sprite, Transform parent, float x, float offset, float size)
    {
        var icon = WeaponCodexSkin.Icon(name, parent, sprite).rectTransform;
        icon.anchorMin = icon.anchorMax = new Vector2(x, 0.5f);
        icon.pivot = new Vector2(x, 0.5f);
        icon.sizeDelta = new Vector2(size, size);
        icon.anchoredPosition = new Vector2(offset, 0);
    }

    internal void Close()
    {
        if (!IsOpen) return;
        skin.Style(anchors[current], false, anchor: true);
        chevrons[current].sprite = skin.down;
        current = -1;
        overlay.gameObject.SetActive(false);
        foreach (var row in rows)
        {
            row.gameObject.SetActive(false);
            UnityEngine.Object.Destroy(row.gameObject);
        }
        rows.Clear();
        EventSystem.current?.SetSelectedGameObject(
            previousFocus != null && previousFocus.activeInHierarchy ? previousFocus : null);
        previousFocus = null;
    }
}
