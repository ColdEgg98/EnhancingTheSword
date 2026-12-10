using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
internal sealed class AchievementCodexProgress
{
    [SerializeField] private RectTransform track, crop, art;
    [SerializeField] private TextMeshProUGUI value;
    internal GameObject Root => track.gameObject;

    internal static AchievementCodexProgress Create(Transform parent, AchievementCodexSkin skin, bool showValue)
    {
        var track = WeaponCodexLayout.Surface("Progress", parent, Color.white);
        WeaponCodexSkin.Apply(track, skin.progressTrack, 5);
        WeaponCodexLayout.Size(track, 15);
        var inside = TraitScreen.Box("Track Interior", track.transform);
        TraitScreen.Stretch(inside, 3, 3, 3, 3);
        var mask = TraitScreen.Box("Fill Mask", inside);
        mask.gameObject.AddComponent<RectMask2D>();
        var fill = WeaponCodexLayout.Surface("Fill", mask, Color.white);
        fill.sprite = skin.progressFill;
        TextMeshProUGUI label = null;
        if (showValue)
        {
            label = WeaponCodexLayout.Label("Current / Target", track.transform, skin.medium, "",
                10, TextAlignmentOptions.Center);
            label.color = AchievementCodexView.Cream;
            TraitScreen.Stretch(label.rectTransform);
        }
        return new AchievementCodexProgress { track = track.rectTransform, crop = mask, art = fill.rectTransform, value = label };
    }

    internal void Set(float fraction, string label = null)
    {
        fraction = Mathf.Clamp01(fraction);
        crop.gameObject.SetActive(fraction > 0);
        if (fraction > 0)
        {
            crop.anchorMin = Vector2.zero;
            crop.anchorMax = new Vector2(fraction, 1);
            crop.offsetMin = crop.offsetMax = Vector2.zero;
            art.anchorMin = Vector2.zero;
            art.anchorMax = new Vector2(1 / fraction, 1);
            art.offsetMin = art.offsetMax = Vector2.zero;
        }
        if (value != null) value.text = label;
    }
}
