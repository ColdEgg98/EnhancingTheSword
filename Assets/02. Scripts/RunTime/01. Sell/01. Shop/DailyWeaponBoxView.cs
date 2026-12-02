using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class DailyWeaponBoxView : MonoBehaviour
{
    private GameManager game;
    private GameObject shopAlert;
    private Button claim;
    private TextMeshProUGUI status;
    private Image art;
    private float nextRefresh;
    private Func<DateTimeOffset> clock;

    internal void Initialize(GameManager manager, RectTransform content, RectTransform entry, Sprite alertSprite,
        Func<DateTimeOffset> now = null)
    {
        game = manager;
        clock = now ?? (() => DateTimeOffset.Now);
        var item = game.dailyWeaponBox.Item;
        if (item == null) return;

        shopAlert = WeaponCodexLayout.Badge(entry, alertSprite, 6);
        shopAlert.name = "Free Weapon Box Alert";
        ((RectTransform)shopAlert.transform).sizeDelta = new Vector2(32, 32);
        var font = content.GetComponentInChildren<TextMeshProUGUI>(true)?.font ?? TMP_Settings.defaultFontAsset;
        var row = WeaponCodexLayout.Surface("Daily Weapon Box", content, WeaponCodexLayout.Panel).rectTransform;
        row.sizeDelta = new Vector2(575, 125);
        row.SetAsFirstSibling();
        WeaponCodexLayout.Size(row, 125);
        art = WeaponCodexLayout.Surface("Box Icon", row, Color.clear);
        art.preserveAspect = true;
        art.rectTransform.anchorMin = art.rectTransform.anchorMax = new Vector2(0, 0.5f);
        art.rectTransform.sizeDelta = new Vector2(86, 86);
        art.rectTransform.anchoredPosition = new Vector2(56, 0);
        var name = WeaponCodexLayout.Label("Product Name", row, font, item.ItemName, 25);
        TraitScreen.Stretch(name.rectTransform, 108, 20, 7, 67);
        var quantity = WeaponCodexLayout.Label("Daily Quantity", row, font,
            $"일일 무료 · {DailyWeaponBoxService.Quantity}개", 22);
        TraitScreen.Stretch(quantity.rectTransform, 108, 177, 58, 10);
        claim = WeaponCodexLayout.Button("무료 수령", row, font, Claim, out status);
        status.fontSizeMax = 24;
        status.fontSizeMin = 19;
        var rect = (RectTransform)claim.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, 0);
        rect.sizeDelta = new Vector2(153, 49);
        rect.anchoredPosition = new Vector2(-12, 12);
        game.aAResourceManager.SetSpriteAsync(item, art).Forget();
        Refresh();
    }

    internal void Refresh()
    {
        if (claim == null) return;
        nextRefresh = Time.unscaledTime + 0.5f;
        var state = game.dailyWeaponBox.GetState(clock());
        bool available = state == DailyWeaponBoxState.Available;
        claim.interactable = available;
        status.text = state switch
        {
            DailyWeaponBoxState.Available => "무료 수령",
            DailyWeaponBoxState.Claimed => "수령 완료",
            DailyWeaponBoxState.ClockBehind => "시간 확인 필요",
            DailyWeaponBoxState.InventoryFull => "가방 공간 부족",
            _ => "수령 불가"
        };
        shopAlert.SetActive(available);
    }

    internal void EnterShop()
    {
        Refresh();
        if (art != null)
            game.aAResourceManager.SetSpriteAsync(game.dailyWeaponBox.Item, art).Forget();
    }

    private void Claim()
    {
        if (!game.dailyWeaponBox.TryClaim(clock()))
            game.uiManager?.UIFactory?.ShowNotice("무료 상품을 수령하지 못했습니다.", Color.white);
        Refresh();
    }

    private void Update()
    {
        if (Time.unscaledTime >= nextRefresh) Refresh();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused) Refresh();
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused) Refresh();
    }

    private void OnDestroy()
    {
        if (shopAlert != null) Destroy(shopAlert);
        game?.aAResourceManager.CancelSpriteLoad(art);
    }
}
