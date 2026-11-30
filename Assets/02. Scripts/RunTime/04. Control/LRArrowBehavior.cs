using UniRx;
using UnityEngine;
using UnityEngine.UI;

public class LRArrowBehavior : MonoBehaviour
{
    [SerializeField] private Button rightButton;
    [SerializeField] private Button leftButton;

    private EnhanceSword enhanceSword;
    private TraitService traitService;

    private void Awake()
    {
        enhanceSword = FindAnyObjectByType<EnhanceSword>();
        rightButton.onClick.AddListener(() => ArrowBehavior(1));
        leftButton.onClick.AddListener(() => ArrowBehavior(-1));
        traitService = GameManager.Instance.traitService;
        traitService.Changed += UpdateButtons;
        Subscribe();
    }

    private void OnDestroy()
    {
        if (traitService != null)
            traitService.Changed -= UpdateButtons;
    }

    private void ArrowBehavior(int direction)
    {
        if (enhanceSword != null && enhanceSword.isEnhancing)
            return;

        var game = GameManager.Instance;
        int target = FindTargetIndex(game.currentData, game.selectWeaponIndex.Value, direction);
        if (target < 0)
            return;

        game.soundManager.PlaySFX("Click");
        game.selectWeaponIndex.Value = target;
    }

    private void Subscribe()
    {
        GameManager.Instance.selectWeaponIndex
            .CombineLatest(
                GameManager.Instance.currentData.myWeapons.ObserveCountChanged(notifyCurrentCount: true),
                (_, _) => Unit.Default)
            .Subscribe(_ => UpdateButtons())
            .AddTo(this);
    }

    private void UpdateButtons()
    {
        var game = GameManager.Instance;
        int index = game.selectWeaponIndex.Value;
        rightButton.interactable = FindTargetIndex(game.currentData, index, 1) >= 0;
        leftButton.interactable = FindTargetIndex(game.currentData, index, -1) >= 0;
    }

    private static int FindTargetIndex(UserData data, int index, int direction)
    {
        var weapons = data.myWeapons;
        int start = Mathf.Clamp(index, -1, weapons.Count);
        for (int next = start + direction; next >= 0 && next < weapons.Count; next += direction)
        {
            var weapon = weapons[next];
            if (weapon != null && data.soulWeapon?.IsBound(weapon.InstanceId) != true)
                return next;
        }
        return -1;
    }
}
