#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class TestWeaponBoxMenu
{
    private readonly GameObject overlay;
    private readonly TMP_Dropdown dropdown;
    private readonly Button grant;
    private readonly List<MaterialItem> boxes = new();

    internal TestWeaponBoxMenu(Transform menu, TMP_FontAsset font)
    {
        var trigger = WeaponCodexLayout.Button("상자 지급", menu, font, Open, out var triggerLabel);
        triggerLabel.fontSize = 37;

        var backdrop = WeaponCodexLayout.Surface("Test Box Grant", menu.parent, new Color(0, 0, 0, 0.72f), true);
        TraitScreen.Stretch(backdrop.rectTransform);
        overlay = backdrop.gameObject;
        var panel = WeaponCodexLayout.Surface("Box Grant Panel", overlay.transform, WeaponCodexLayout.Background, true);
        panel.rectTransform.sizeDelta = new Vector2(800, 360);
        WeaponCodexLayout.Column(panel.rectTransform, 30, 16);

        var title = WeaponCodexLayout.Label("Title", panel.transform, font, "테스트 상자 지급", 40,
            TextAlignmentOptions.Center);
        WeaponCodexLayout.Size(title, 56);
        dropdown = CreateDropdown(panel.transform, font);
        var buttons = WeaponCodexLayout.Row("Actions", panel.transform, 90, spacing: 16);
        grant = WeaponCodexLayout.Button("1개 지급", buttons, font, GrantSelected, out var grantLabel);
        var close = WeaponCodexLayout.Button("닫기", buttons, font, Close, out var closeLabel);
        grantLabel.fontSize = closeLabel.fontSize = 34;
        overlay.SetActive(false);
    }

    private static TMP_Dropdown CreateDropdown(Transform parent, TMP_FontAsset font)
    {
        const float rowHeight = 80;
        var field = WeaponCodexLayout.Surface("Box Dropdown", parent, WeaponCodexLayout.Cream, true);
        WeaponCodexLayout.Size(field, 90);
        var caption = WeaponCodexLayout.Label("Selected Box", field.transform, font, "", 34,
            TextAlignmentOptions.MidlineLeft);
        TraitScreen.Stretch(caption.rectTransform, 20, 70, 0, 0);
        var arrow = WeaponCodexLayout.Label("Arrow", field.transform, font, "▾", 38, TextAlignmentOptions.Center);
        arrow.rectTransform.anchorMin = new Vector2(1f, 0f);
        arrow.rectTransform.anchorMax = Vector2.one;
        arrow.rectTransform.offsetMin = new Vector2(-64, 0);
        arrow.rectTransform.offsetMax = Vector2.zero;

        var dropdown = field.gameObject.AddComponent<TMP_Dropdown>();
        var scroll = WeaponCodexLayout.Scroll("Options", field.transform, out _, out var content);
        content.GetComponent<ContentSizeFitter>().enabled = false;
        var template = (RectTransform)scroll.transform;
        template.anchorMin = Vector2.zero;
        template.anchorMax = Vector2.right;
        template.pivot = new Vector2(0.5f, 1f);
        template.anchoredPosition = Vector2.zero;
        template.sizeDelta = new Vector2(0, 4 * rowHeight);
        content.sizeDelta = new Vector2(0, rowHeight);
        var option = WeaponCodexLayout.Surface("Option", content, WeaponCodexLayout.Panel, true);
        TraitScreen.Stretch(option.rectTransform);
        var toggle = option.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = option;
        var label = WeaponCodexLayout.Label("Box Name", option.transform, font, "", 34,
            TextAlignmentOptions.MidlineLeft);
        TraitScreen.Stretch(label.rectTransform, 20, 20, 0, 0);

        dropdown.targetGraphic = field;
        dropdown.captionText = caption;
        dropdown.itemText = label;
        dropdown.template = template;
        template.gameObject.SetActive(false);
        return dropdown;
    }

    private void Open()
    {
        boxes.Clear();
        boxes.AddRange(GameManager.Instance.allOfItemsDictionary.Values.OfType<MaterialItem>()
            .Where(item => item.WeaponBox != null));
        dropdown.ClearOptions();
        dropdown.AddOptions(boxes.Count == 0
            ? new List<string> { "등록된 상자가 없습니다." }
            : boxes.Select(item => item.ItemName).ToList());
        dropdown.SetValueWithoutNotify(0);
        dropdown.interactable = grant.interactable = boxes.Count > 0;
        overlay.SetActive(true);
    }

    internal void Close() => overlay.SetActive(false);

    private void GrantSelected()
    {
        if (dropdown.value >= boxes.Count) return;

        var game = GameManager.Instance;
        var box = boxes[dropdown.value];
        if (game.currentData == null || !ReferenceEquals(game.allOfItemsDictionary[box.AddressID], box))
        {
            game.ShowToast("현재 상자를 지급할 수 없습니다.");
            return;
        }
        if (!MaterialInventoryModel.CanReceiveBox(game.currentData.materials, box.AddressID))
        {
            game.ShowToast("소모품 인벤토리에 빈 슬롯이 부족합니다.");
            return;
        }
        if (!game.traitService.TrySaveAction(() => game.userDataManager.GetItem(box.AddressID)))
            game.ShowToast("상자 지급을 저장하지 못했습니다.");
    }
}
#endif
