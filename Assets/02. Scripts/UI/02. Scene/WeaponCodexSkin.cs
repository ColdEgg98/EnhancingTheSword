using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class WeaponCodexSkin : MonoBehaviour
{
    [SerializeField] internal Sprite parchment, book, chest, idle, pressed, active, selected, divider, separator;
    [SerializeField] internal Sprite pointer, down, up, check;
    [SerializeField] internal Sprite[] gems;
    [SerializeField] internal Image dropdownPanel;

    internal Button Button(string text, Transform parent, TMP_FontAsset font, Action action, out TextMeshProUGUI label)
    {
        var button = WeaponCodexLayout.Button(text, parent, font, action, out label);
        label.fontSize = 15;
        label.fontSizeMin = 14;
        label.fontSizeMax = 15;
        label.fontStyle = FontStyles.Bold;
        Style(button, false);
        return button;
    }

    internal void Style(Button button, bool isSelected, bool anchor = false)
    {
        var normal = isSelected ? (anchor ? active : selected) : idle;
        Apply(button.image, normal);
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            pressedSprite = pressed,
            highlightedSprite = normal,
            selectedSprite = normal,
            disabledSprite = normal
        };
        button.GetComponentInChildren<TextMeshProUGUI>().color =
            isSelected && !anchor ? WeaponCodexLayout.Ink : WeaponCodexLayout.Cream;
    }

    internal static void Apply(Image image, Sprite sprite, float borderScale = 2f)
    {
        image.color = Color.white;
        image.sprite = sprite;
        image.type = sprite != null && sprite.border.sqrMagnitude > 0 ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = borderScale;
    }

    internal static Image Icon(string name, Transform parent, Sprite sprite)
    {
        var image = WeaponCodexLayout.Surface(name, parent, Color.white);
        image.sprite = sprite;
        image.preserveAspect = true;
        return image;
    }
}
