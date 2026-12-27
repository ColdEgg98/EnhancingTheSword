using UnityEngine;

public class NowRegion : MonoBehaviour
{
    private const int ShopUnlockWeapon = 4;
    private const int CodexUnlockWeapon = 5;
    private const int TraitUnlockPoints = 3;

    public Canvas nowCanvas;
    [SerializeField] private RectTransform dailyShopContent;
    [SerializeField] private Sprite dailyShopAlertSprite;

    private GameObject forgeIcon;
    private GameObject shopIcon;
    private GameObject traitIcon;
    private GameObject codexIcon;
    private Canvas shopCanvas;
    private GameManager game;
    private UserData shownSlot;
    private DailyWeaponBoxView dailyBox;

    private void Awake()
    {
        forgeIcon = HideChild("GoForge");
        shopIcon = HideChild("GoShop");
        traitIcon = HideChild("GoTrait");
        codexIcon = HideChild("GoAchieve");
        shopCanvas = shopIcon?.GetComponentInChildren<GoRegion>(true)?.Destination;
    }

    private GameObject HideChild(string childName)
    {
        var child = transform.Find(childName);
        if (child == null) return null;

        child.gameObject.SetActive(false);
        return child.gameObject;
    }

    private void Start()
    {
        game = GameManager.Instance;
        if (game == null) return;

        if (gameObject.scene.name == "MainScene" && transform.Find("GoForge"))
            gameObject.AddComponent<Expedition.GuildMenu>();
        game.traitService.Changed += RefreshIcons;
        RefreshIcons();
        var shopButton = shopIcon?.GetComponentInChildren<GoRegion>(true);
        if (dailyShopContent != null && shopButton != null)
        {
            if (gameObject.scene.name == "MainScene")
                gameObject.AddComponent<GuildShop>().Initialize(game,dailyShopContent);
            dailyBox = gameObject.AddComponent<DailyWeaponBoxView>();
            dailyBox.Initialize(game, dailyShopContent, (RectTransform)shopButton.transform, dailyShopAlertSprite);
        }
    }

    private void OnDestroy()
    {
        if (game != null) game.traitService.Changed -= RefreshIcons;
    }

    internal void RegionOpened(Canvas region)
    {
        nowCanvas = region;
        if (region == shopCanvas) dailyBox?.EnterShop();
        var shop = game?.currentData?.shopData;
        if (shopCanvas == null || region != shopCanvas || shop == null || shop.visitedShop) return;

        shop.visitedShop = true;
        SetUnlockIcon(forgeIcon, true);
        game.traitService.SaveCurrentGame();
    }

    private void RefreshIcons()
    {
        var slot = game.currentData;
        var shop = slot?.shopData;
        bool showForge = shop != null && (shop.visitedShop || shop.anvilLevel > 1 || shop.hammerLevel > 1);
        bool announce = slot != null && ReferenceEquals(shownSlot, slot);
        shownSlot = slot;
        var factory = announce ? game.uiManager?.UIFactory : null;

        SetUnlockIcon(forgeIcon, showForge);
        SetUnlockIcon(shopIcon, showForge || WeaponCodexProgress.Find(slot?.weaponCodex, ShopUnlockWeapon) != null,
            factory, "상점에 갈 수 있게 되었습니다.");
        SetUnlockIcon(traitIcon, game.traitService.Progress?.Earned >= TraitUnlockPoints,
            factory, "특성 기능을 해금하였습니다.");
        SetUnlockIcon(codexIcon, WeaponCodexProgress.Find(slot?.weaponCodex, CodexUnlockWeapon) != null,
            factory, "도감을 확인할 수 있게 되었습니다.");
        dailyBox?.Refresh();
    }

    private static void SetUnlockIcon(GameObject icon, bool unlocked, UIFactory factory = null, string message = null)
    {
        if (icon == null || icon.activeSelf == unlocked) return;
        icon.SetActive(unlocked);
        if (unlocked) factory?.ShowToast(message);
    }
}
