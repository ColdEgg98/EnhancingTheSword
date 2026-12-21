using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputActions : MonoBehaviour
{
    public GameControls Actions { get; private set; }

    private EnhanceSword enhanceSword;
    private SellWeapon sellWeapon;
    private InventoryPresenter invenPresenter;
    private bool traitScreenOpen;
    private bool probabilityDetailsOpen;
    private bool codexOpen;
    private bool weaponBoxOpen;
    private bool guildOpen;
    internal void SetGuildOpen(bool open)
    {
        guildOpen = open;
        UpdateForgeInput();
    }
    internal bool CanOpenCodex => !guildOpen && !traitScreenOpen && !probabilityDetailsOpen && !weaponBoxOpen && !Actions.MiniGame.enabled;

    void Awake()
    {
        Actions = new GameControls();

        enhanceSword = FindAnyObjectByType<EnhanceSword>();
        sellWeapon = FindAnyObjectByType<SellWeapon>();
        invenPresenter = FindAnyObjectByType<InventoryPresenter>();
    }

    void OnEnable()
    {
        // 🚨 중요: 전체를 Enable() 하지 마시고, 시작할 때 필요한 맵만 켭니다.
        SwitchToForgeMap();

        // Forge 액션 이벤트 구독
        Actions.Forge.Enhance.performed += OnEnhance;
        Actions.Forge.Sell.performed += OnSell;
        Actions.Forge.Inventory.performed += OnInventory;
    }

    // ==========================================
    // 맵 스위칭(전환) 메서드
    // ==========================================
    public void SwitchToMiniGameMap()
    {
        Actions.Forge.Disable();    // 대장간 조작 비활성화 (미니게임 중 UI 조작 방지)
        Actions.MiniGame.Enable();  // 미니게임 조작 활성화
        Debug.Log("🎮 조작계 전환: MiniGame");
    }

    public void SwitchToForgeMap()
    {
        Actions.MiniGame.Disable(); // 미니게임 조작 비활성화
        if (!guildOpen && !traitScreenOpen && !probabilityDetailsOpen && !codexOpen && !weaponBoxOpen)
            Actions.Forge.Enable();
        Debug.Log("🔨 조작계 전환: Forge");
    }

    public void SetTraitScreenOpen(bool open)
    {
        traitScreenOpen = open;
        UpdateForgeInput();
    }

    internal void SetProbabilityDetailsOpen(bool open)
    {
        probabilityDetailsOpen = open;
        UpdateForgeInput();
    }

    internal void SetCodexOpen(bool open)
    {
        codexOpen = open;
        UpdateForgeInput();
    }

    internal void SetWeaponBoxOpen(bool open)
    {
        weaponBoxOpen = open;
        UpdateForgeInput();
    }

    private void UpdateForgeInput()
    {
        if (guildOpen || traitScreenOpen || probabilityDetailsOpen || codexOpen || weaponBoxOpen)
            Actions.Forge.Disable();
        else if (isActiveAndEnabled && !Actions.MiniGame.enabled)
            Actions.Forge.Enable();
    }
    // ==========================================

    private void OnEnhance(InputAction.CallbackContext context)
    {
        if (!enhanceSword.isEnhancing)
            enhanceSword.RunEnhancing().Forget();
        else
            Debug.Log("❌ 현재 강화중입니다.");
    }

    private void OnSell(InputAction.CallbackContext context)
    {
        sellWeapon.SetPanel();
    }

    private void OnInventory(InputAction.CallbackContext context)
    {
        invenPresenter.ToggleInventoryPanel();
    }

    void OnDisable()
    {
        // 구독 해제
        Actions.Forge.Enhance.performed -= OnEnhance;
        Actions.Forge.Sell.performed -= OnSell;
        Actions.Forge.Inventory.performed -= OnInventory;

        Actions.Disable();
    }
}
