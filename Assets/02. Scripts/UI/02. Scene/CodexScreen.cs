using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed class CodexScreen : MonoBehaviour
{
    [SerializeField] private RectTransform screenPrefab;
    [SerializeField] private Button entry;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Sprite badgeSprite;

    private WeaponCodexSkin skin;
    private WeaponCodexService service;
    private InputActions input;
    private EnhanceSword enhance;
    private InputAction cancel;
    private RectTransform screen, safeFrame;
    private Button weaponTab, achievementTab;
    private GameObject entryAlert, weaponAlert, achievementAlert, achievementBackground;
    private RectTransform weaponHost, achievementHost;
    private WeaponCodexView weapons;
    private AchievementCodexView achievements;
    private WeaponCodexDetailView detail;
    private bool opened, achievementUnread;
    private int backFrame = -1;
    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;

    private void Start()
    {
        service = GameManager.Instance.weaponCodex;
        input = FindAnyObjectByType<InputActions>();
        enhance = FindAnyObjectByType<EnhanceSword>();
        cancel = FindAnyObjectByType<InputSystemUIInputModule>()?.cancel?.action;
        if (cancel != null) cancel.performed += CancelInput;
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (entry != null)
        {
            entry.onClick.AddListener(Open);
            entryAlert = WeaponCodexLayout.Badge(entry.transform, badgeSprite, 8);
            ((RectTransform)entryAlert.transform).sizeDelta = new Vector2(16, 16);
        }
        service.Changed += Refresh;
        Refresh();
        service.FlushDiscoveries();
    }

    internal void SetAchievementAlert(bool unread)
    {
        achievementUnread = unread;
        Refresh();
    }

    public void Open()
    {
        if (opened || service?.Available != true || input?.CanOpenCodex == false ||
            enhance != null && enhance.isEnhancing || screenPrefab == null) return;
        if (screen == null) BuildScreen();

        opened = true;
        screen.gameObject.SetActive(true);
        PositionSafeArea();
        OpenTab(false);
        weapons.ResetFilters();
        input?.SetCodexOpen(true);
        EventSystem.current?.SetSelectedGameObject(null);
        service.BeginVisit();
    }

    private void BuildScreen()
    {
        screen = Instantiate(screenPrefab, transform, false);
        TraitScreen.Stretch(screen);
        var canvas = screen.gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 205;
        screen.gameObject.AddComponent<GraphicRaycaster>();
        var background = screen.gameObject.AddComponent<Image>();
        background.color = WeaponCodexLayout.Ink;
        skin = screen.GetComponent<WeaponCodexSkin>();
        var parchment = WeaponCodexLayout.Surface("Parchment", screen, Color.white);
        parchment.transform.SetAsFirstSibling();
        TraitScreen.Stretch(parchment.rectTransform);
        WeaponCodexSkin.Apply(parchment, skin.parchment, 2);
        var achievementSkin = screen.GetComponent<AchievementCodexSkin>();
        var backdrop = WeaponCodexLayout.Surface("Achievement Background", screen, Color.white);
        WeaponCodexSkin.Apply(backdrop, achievementSkin.background);
        TraitScreen.Stretch(backdrop.rectTransform);
        backdrop.transform.SetSiblingIndex(1);
        achievementBackground = backdrop.gameObject;
        achievementBackground.SetActive(false);
        safeFrame = (RectTransform)screen.Find("Safe Area");
        WeaponCodexLayout.Column(safeFrame, spacing: 4);

        var header = TraitScreen.Box("Header", safeFrame);
        WeaponCodexLayout.Size(header, 50);
        var title = WeaponCodexLayout.Label("Title", header, font, "도감", 24, TextAlignmentOptions.Center);
        title.fontStyle = FontStyles.Bold;
        TraitScreen.Stretch(title.rectTransform, 52, 52, 7);
        var back = skin.Button("‹", header, font, RequestBack, out var backLabel);
        backLabel.enableAutoSizing = false;
        backLabel.fontSize = 30;
        var backRect = (RectTransform)back.transform;
        backRect.anchorMin = new Vector2(0, 0);
        backRect.anchorMax = new Vector2(0, 1);
        backRect.pivot = new Vector2(0, 0.5f);
        backRect.sizeDelta = new Vector2(48, -6);
        backRect.anchoredPosition = new Vector2(9, -2);

        var tabs = WeaponCodexLayout.Row("Tabs", safeFrame, 44, 10);
        weaponTab = skin.Button("무기", tabs, font, () => OpenTab(false), out _);
        achievementTab = skin.Button("업적", tabs, font, () => OpenTab(true), out _);
        weaponAlert = WeaponCodexLayout.Badge(weaponTab.transform, badgeSprite, 6);
        achievementAlert = WeaponCodexLayout.Badge(achievementTab.transform, badgeSprite, 6);

        var content = TraitScreen.Box("Content Host", safeFrame);
        WeaponCodexLayout.Size(content, 1, flexibleHeight: true);
        weaponHost = TraitScreen.Box("Weapon Tab", content);
        achievementHost = TraitScreen.Box("Achievement Tab Host", content);
        TraitScreen.Stretch(weaponHost);
        TraitScreen.Stretch(achievementHost);
        achievements = new AchievementCodexView(achievementHost, achievementSkin, GameManager.Instance);
        var modalLayer = TraitScreen.Box("Modal Layer", screen);
        TraitScreen.Stretch(modalLayer);
        detail = new WeaponCodexDetailView(service, modalLayer, font);
        weapons = new WeaponCodexView(service, weaponHost, modalLayer, font, skin, detail.Open);
    }

    private void OpenTab(bool achievement)
    {
        if (detail.IsOpen) return;
        weapons.CloseMenu();
        weaponHost.gameObject.SetActive(!achievement);
        achievementHost.gameObject.SetActive(achievement);
        achievementBackground.SetActive(achievement);
        skin.Style(weaponTab, !achievement);
        skin.Style(achievementTab, achievement);
        weapons.SetTabVisible(!achievement);
        if (achievement) achievements.Show();
    }

    private void Refresh()
    {
        if (entry != null) entry.interactable = service.Available;
        if (entryAlert != null) entryAlert.SetActive(service.HasAlert || achievementUnread);
        if (!opened) return;
        if (!service.Available)
        {
            Close();
            return;
        }
        weaponAlert.SetActive(service.HasAlert);
        achievementAlert.SetActive(achievementUnread);
        weapons.Render();
        detail.Refresh();
        achievements.Invalidate();
    }

    private void Update()
    {
        if (opened && (lastSafeArea != PhoneLayout.ContentArea(Screen.safeArea) || lastScreenSize.x != Screen.width || lastScreenSize.y != Screen.height))
            PositionSafeArea();
        if (opened && achievementHost.gameObject.activeSelf) achievements.Refresh();
    }

    private void PositionSafeArea()
    {
        var safe = PhoneLayout.ContentArea(Screen.safeArea);
        var size = new Vector2Int(Screen.width, Screen.height);
        if (size.x <= 0 || size.y <= 0 || safe.width <= 0 || safe.height <= 0) return;
        Canvas.ForceUpdateCanvases();
        float scale = Mathf.Max(0.25f, Mathf.Min(safe.width / 390f, safe.height / 360f));
        safeFrame.anchorMin = safeFrame.anchorMax = new Vector2(safe.center.x / size.x, safe.center.y / size.y);
        safeFrame.sizeDelta = safe.size / scale;
        safeFrame.anchoredPosition = Vector2.zero;
        // CanvasScaler uses Canvas units, while the Safe Area is in screen pixels.
        safeFrame.localScale = new Vector3(scale * screen.rect.width / size.x, scale * screen.rect.height / size.y, 1);
        detail.SetSafeArea(safeFrame.localScale, safeFrame.sizeDelta, safeFrame.anchorMin);
        weapons.SetSafeArea(safeFrame);
        weapons.Layout();
        lastSafeArea = safe;
        lastScreenSize = size;
    }

    private void CancelInput(InputAction.CallbackContext _) => RequestBack();

    private void RequestBack()
    {
        if (!opened || backFrame == Time.frameCount) return;
        backFrame = Time.frameCount;
        if (weapons.IsMenuOpen) weapons.CloseMenu();
        else if (detail.IsOpen) detail.Close();
        else Close();
    }

    private void Close()
    {
        opened = false;
        weapons.CloseMenu();
        detail.Close();
        weapons.Suspend();
        screen.gameObject.SetActive(false);
        input?.SetCodexOpen(false);
        service.EndVisit();
    }

    private void OnDisable()
    {
        if (opened) Close();
    }

    private void OnDestroy()
    {
        if (opened) Close();
        if (service != null) service.Changed -= Refresh;
        if (cancel != null) cancel.performed -= CancelInput;
        if (entry != null) entry.onClick.RemoveListener(Open);
        if (entryAlert != null) Destroy(entryAlert);
    }
}
