using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TraitCategoryTabs
{
    private readonly Dictionary<string, (Image Surface, TraitLineGraphic Icon, TMP_Text Label)> tabs = new();

    public TraitCategoryTabs(RectTransform root, TMP_FontAsset font, string[] categories, Action<string> select)
    {
        for (int i = 0; i < categories.Length; i++)
        {
            string category = categories[i];
            var tab = TraitScreen.Box(category, root);
            tab.anchorMin = new Vector2(i / (float)categories.Length, 0);
            tab.anchorMax = new Vector2((i + 1f) / categories.Length, 1);
            tab.offsetMin = new Vector2(3, 0);
            tab.offsetMax = new Vector2(-3, 0);
            var surface = tab.gameObject.AddComponent<Image>();
            var button = tab.gameObject.AddComponent<Button>();
            button.targetGraphic = surface;
            button.onClick.AddListener(() => select(category));
            var iconRect = TraitScreen.Box("Icon", tab);
            iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 1);
            iconRect.anchoredPosition = new Vector2(0, -17);
            iconRect.sizeDelta = new Vector2(26, 26);
            var icon = iconRect.gameObject.AddComponent<TraitLineGraphic>();
            icon.raycastTarget = false;
            icon.SetIcon(category);
            var label = TraitScreen.Text("Name", tab, font, category, 14, TextAlignmentOptions.Center);
            TraitScreen.Stretch(label.rectTransform, 2, 2, 29, 0);
            tabs.Add(category, (surface, icon, label));
        }
    }

    public void Show(string selected)
    {
        foreach (var (category, tab) in tabs)
        {
            bool active = category == selected;
            tab.Surface.color = active ? new Color(0.30f, 0.24f, 0.15f) : TraitScreen.Panel;
            tab.Icon.color = tab.Label.color = active ? TraitScreen.Accent : TraitScreen.Muted;
        }
    }
}
