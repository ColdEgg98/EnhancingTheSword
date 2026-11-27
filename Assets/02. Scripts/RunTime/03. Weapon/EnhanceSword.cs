using Cysharp.Threading.Tasks;
using DG.Tweening;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public class EnhanceSword : MonoBehaviour
{
    [Header("UI Components")]
    [SerializeField] private Button enhanceButton;    // 강화 버튼
    [SerializeField] private Image targetImage;

    [Header("Minigame")]
    [SerializeField] private StrikePoint strikePoint;
    [Range(0f, 100f)]
    [SerializeField] private float miniGameChance;
    public bool CanTriggerMiniGame => miniGameChance > 0 && strikePoint != null;
    public static float BonusWithoutMiniGame => new MiniGameResult { isPlayed = false }.GetBonusChance();
    public event System.Action<Weapon, EnhancementOdds> OddsReady;

    // Shader
    private Material _materialInstance;
    private int _flashID;

    // flag
    public bool isEnhancing { get; private set; }

    private EnhancingEffect EffectHandler;

    private void Awake()
    {
        // 프로퍼티 아이디 캐싱
        _flashID = Shader.PropertyToID("_FlashAmount");

        _materialInstance = targetImage.material;

        EffectHandler = GetComponent<EnhancingEffect>();
    }

    void Start()
    {
        // 버튼 이벤트 설정
        if (enhanceButton == null) enhanceButton = GetComponentInChildren<Button>();
        enhanceButton.onClick.AddListener(() => RunEnhancing().Forget());
    }

    public async UniTask RunEnhancing()
    {
        if (isEnhancing)
            return;

        isEnhancing = true;
        var game = GameManager.Instance;
        try
        {
            game.soundManager.PlaySFX("AnvilHit");
            var data = game.currentData;
            int slot = game.selectWeaponIndex.Value;
            Weapon weapon = game.currentWeapon.Value;
            if (!IsValid(weapon, slot, out long price, out Weapon nextWeapon, out Weapon previousWeapon))
                return;

            game.traitService.DeferAutomaticSaves = true;
            game.gold.Value -= price;
            Debug.Log($"{StrUtiity.ToWonFormat(price)} 만큼 재화 소모");

            var preview = game.GetEnhancementOdds(weapon);
            var odds = preview;
            if (!preview.IsGuaranteed)
            {
                MiniGameResult miniGameResult = await TryTriggerMiniGame();
                odds = game.GetEnhancementOdds(weapon, miniGameResult.GetBonusChance());
            }
            OddsReady?.Invoke(weapon, odds);
            EnhancementFailureOutcome? failure = ResolveAttempt(weapon, odds);
            await EnhanceAnimation();

            if (game.currentData != data || game.selectWeaponIndex.Value != slot ||
                slot >= data.myWeapons.Count || !ReferenceEquals(data.myWeapons[slot], weapon))
            {
                Debug.LogError("강화 도중 대상 무기 슬롯이 변경되었습니다.");
                ResetAttemptEffect();
                return;
            }

            bool wasProtected = weapon.IsAntiDestruction;
            weapon.IsAntiDestruction = false;
            data.enhanceCount++;
            game.achievementManager.CheckAchievement(ConditionType.ShotEnhance, data.enhanceCount);
            if (failure.HasValue)
                ApplyFailure(slot, weapon, previousWeapon, failure.Value, wasProtected);
            else
                ApplySuccess(slot, nextWeapon);

            game.traitService.DeferAutomaticSaves = false;
            game.saveDataManager.StartSave();
        }
        finally
        {
            game.traitService.DeferAutomaticSaves = false;
            isEnhancing = false;
        }
    }

    private async Task<MiniGameResult> TryTriggerMiniGame()
    {
        bool triggered = Random.value * 100f <= miniGameChance;

        if (triggered && strikePoint != null)
            return await strikePoint.Play();

        return new MiniGameResult { isPlayed = false };
    }

    private bool IsValid(Weapon weapon, int slot, out long price, out Weapon nextWeapon, out Weapon previousWeapon)
    {
        var game = GameManager.Instance;
        var weapons = game.currentData.myWeapons;
        price = 0;
        nextWeapon = null;
        previousWeapon = null;

        // 무기 유무 체크
        if (weapon == null || slot < 0 || slot >= weapons.Count || !ReferenceEquals(weapons[slot], weapon))
        {
            GameManager.Instance.uiManager.UIFactory.ShowNotice("선택된 무기가 없습니다", Color.white);
            return false;
        }

        // 레벨 상한 체크
        if (weapon.Index >= 20)
        {
            GameManager.Instance.uiManager.UIFactory.ShowNotice("이미 최대 레벨에 도달했습니다", Color.white);
            return false;
        }

        // 재화 체크
        price = game.GetEnhancingPrice();
        if (GameManager.Instance.gold.Value < price)
        {
            GameManager.Instance.ShowNotice("골드가 부족합니다");
            return false;
        }

        // 모루 레벨 체크 (모루 렙 *4 까지)
        if (GameManager.Instance.currentData.shopData.anvilLevel * 4 <= weapon.Index)
        {
            GameManager.Instance.ShowNotice("모루 레벨이 부족합니다.");
            return false;
        }

        if (!EnhancementFailureRules.Supports(weapon.Rarity) || weapon.Index < 1 ||
            !game.allOfWeaponDictionary.TryGetValue(weapon.Index + 1, out nextWeapon) ||
            (weapon.Index > 1 && !game.allOfWeaponDictionary.TryGetValue(weapon.Index - 1, out previousWeapon)))
        {
            Debug.LogError($"강화 규칙 또는 인접 무기 데이터가 없습니다. Index={weapon.Index}, Rarity={weapon.Rarity}");
            game.ShowNotice("무기 데이터를 확인할 수 없어 강화할 수 없습니다.");
            return false;
        }

        return true;
    }

    private static EnhancementFailureOutcome? ResolveAttempt(Weapon weapon, EnhancementOdds odds)
    {
        if (odds.IsGuaranteed)
            return null;
        if (!odds.UseLegacyRoll)
            return odds.Resolve(Random.Range(0, 16777216) * (100d / 16777216), weapon.Index > 1);
        if (odds.LegacySuccess(Random.value * 100f))
            return null;
        return EnhancementFailureRules.Resolve(weapon.Rarity, Random.Range(0, 100));
    }

    private async UniTask EnhanceAnimation()
    {
        _materialInstance.DOKill();
        _materialInstance.SetFloat(_flashID, 0);

        // Paticle
        EffectHandler.StopAllCoroutines();
        EffectHandler.StartEffect();

        await _materialInstance.DOFloat(1f, _flashID, 1f).AsyncWaitForCompletion();
    }

    private void ReplaceWeapon(int slot, Weapon weapon)
    {
        var game = GameManager.Instance;
        game.currentData.myWeapons[slot] = weapon;
        game.currentWeapon.Value = weapon;
    }

    private void ApplySuccess(int slot, Weapon newWeapon)
    {
        ReplaceWeapon(slot, newWeapon);
        GameManager.Instance.soundManager.PlaySFX("WellDone");
        EffectHandler.EndEffect();

        if (newWeapon.Index >= 10)
            GameManager.Instance.achievementManager.CheckAchievement(ConditionType.WeaponLevel, newWeapon.Index);

        Debug.Log($"강화 성공: {newWeapon.WeaponName}");

        _materialInstance.DOKill();
        _materialInstance.DOFloat(0f, _flashID, 2.5f);
    }

    private void ApplyFailure(int slot, Weapon weapon, Weapon previousWeapon,
        EnhancementFailureOutcome outcome, bool wasProtected)
    {
        ResetAttemptEffect();
        var game = GameManager.Instance;

        switch (outcome)
        {
            case EnhancementFailureOutcome.Destroy when wasProtected:
                game.soundManager.PlaySFX("Success");
                game.ShowNotice("파괴 방지 물약으로 인해\n무기가 파괴되지 않았습니다.");
                break;
            case EnhancementFailureOutcome.Destroy:
                DestroyWeapon(slot, weapon);
                break;
            case EnhancementFailureOutcome.Downgrade when previousWeapon != null:
                ReplaceWeapon(slot, previousWeapon);
                EnhancementAudio.PlayDowngrade(game.soundManager);
                game.ShowNotice($"강화에 실패해 등급이 {weapon.Index}에서 {previousWeapon.Index}(으)로 하락했습니다.");
                break;
            default:
                EnhancementAudio.PlayMaintain(game.soundManager);
                game.ShowNotice("강화에 실패해 무기 등급이 유지되었습니다.");
                break;
        }
    }

    private void ResetAttemptEffect()
    {
        _materialInstance.SetFloat(_flashID, 0);
        EffectHandler.StopStartEffect();
    }

    private void DestroyWeapon(int slot, Weapon weapon)
    {
        Debug.Log($"{weapon.WeaponName} 파괴됨.");
#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR
        Handheld.Vibrate();
#endif

        var game = GameManager.Instance;
        var weapons = game.currentData.myWeapons;
        weapons.RemoveAt(slot);
        game.selectWeaponIndex.Value = -1;
        if (weapons.Count > 0)
            game.selectWeaponIndex.Value = Mathf.Min(slot, weapons.Count - 1);

        game.soundManager.PlaySFX("Break");
        game.currentData.failCount++;
        game.achievementManager.CheckAchievement(ConditionType.FailEnhance, game.currentData.failCount);
    }
}
