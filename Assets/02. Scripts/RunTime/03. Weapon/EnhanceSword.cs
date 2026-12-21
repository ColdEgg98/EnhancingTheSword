using Cysharp.Threading.Tasks;
using DG.Tweening;
using Traits;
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
    internal event System.Action<Weapon, EnhancementProbability> ProbabilityReady;
    internal event System.Action ProbabilityFinished;

    // Shader
    private Material _materialInstance;
    private int _flashID;

    // flag
    public bool isEnhancing { get; private set; }

    private EnhancingEffect EffectHandler;
    private SceneHandler scene;

    private void Awake()
    {
        // 프로퍼티 아이디 캐싱
        _flashID = Shader.PropertyToID("_FlashAmount");

        _materialInstance = targetImage.material;

        EffectHandler = GetComponent<EnhancingEffect>();
        scene = FindAnyObjectByType<SceneHandler>();
    }

    void Start()
    {
        // 버튼 이벤트 설정
        if (enhanceButton == null) enhanceButton = GetComponentInChildren<Button>();
        enhanceButton.onClick.AddListener(() => RunEnhancing().Forget());
        if (GameManager.Instance.currentData?.pendingEnhancement != null)
            RunEnhancing().Forget();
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
            if (data.guild?.Equipped(weapon) == true)
            {
                game.ShowNotice("모험단 장비창에서 무기를 먼저 해제하세요.");
                return;
            }
            var pending = data.pendingEnhancement;
            if (!IsValid(weapon, slot, out long price, out Weapon nextWeapon, out Weapon previousWeapon))
                return;

            var runtime = data.traitRuntime.Copy();
            runtime.SelectTarget(weapon.InstanceId);
            long now = pending?.startedAt ?? System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (pending != null && pending.weaponId != weapon.InstanceId) return;
            var preview = game.GetAttemptOdds(weapon, 0, now);
            var odds = preview;
            bool endured = false;
            MiniGameGrade? effectiveGrade = null;
            if (pending == null && !preview.IsGuaranteed && ShouldPlayMiniGame())
            {
                pending = new PendingEnhancement
                {
                    weaponId = weapon.InstanceId, cost = price, startedAt = now, seed = Random.Range(1, int.MaxValue),
                    focus = game.FocusEnabled, chanceBonus = data.chanceBonus
                };
                if (!await game.traitService.TrySaveMiniGameStart(() =>
                {
                    data.pendingEnhancement = pending;
                    game.gold.Value -= price;
                }))
                {
                    game.ShowNotice("강화 시도를 저장하지 못했습니다.");
                    return;
                }
                if (this == null || game.currentData != data) return;
            }
            System.Random attemptRandom = pending == null ? null : new System.Random(pending.seed);
            double NextRoll() => attemptRandom?.NextDouble() ?? Roll();
            if (pending != null)
            {
                MiniGameGrade grade;
                if (pending.hasGrade) grade = pending.grade;
                else
                {
                    grade = (await strikePoint.Play(pending)).grade;
                    if (data != game.currentData) return;
                    pending.grade = grade;
                    pending.hasGrade = true;
                    if (!game.traitService.SaveCurrentGame())
                    {
                        game.ShowNotice("타격 결과를 저장하지 못했습니다. 다시 강화해 주세요.");
                        return;
                    }
                }
                var miniGameResult = new MiniGameResult { isPlayed = true, grade = grade };
                int endure = game.traitService.RankFor(TraitEffectKind.EndureMiss);
                if (grade == MiniGameGrade.Miss && endure > 0 && NextRoll() < 0.2 * endure)
                {
                    miniGameResult.grade = MiniGameGrade.Good;
                    endured = true;
                }
                odds = game.GetAttemptOdds(weapon,
                    miniGameResult.GetBonusChance(game.traitService.Effects.Sum(TraitEffectKind.PerfectRatio)), now);
                effectiveGrade = miniGameResult.grade;
            }

            OddsReady?.Invoke(weapon, odds);
            PresentProbability(game, weapon, odds, now, effectiveGrade, endured);
            EnhancementFailureOutcome? failure = ResolveAttempt(weapon, odds, attemptRandom);

            if (game.currentData != data || game.selectWeaponIndex.Value != slot ||
                slot >= data.myWeapons.Count || !ReferenceEquals(data.myWeapons[slot], weapon))
            {
                Debug.LogError("강화 도중 대상 무기 슬롯이 변경되었습니다.");
                ResetAttemptEffect();
                return;
            }

            await EnhanceAnimation();
            if (this == null) return;
            if (game.currentData != data || game.currentWeapon.Value != weapon ||
                game.selectWeaponIndex.Value != slot || pending == null && game.gold.Value < price)
            {
                ResetAttemptEffect();
                return;
            }

            bool wasProtected = weapon.IsAntiDestruction;
            bool saved = game.traitService.TrySaveAction(() =>
            {
                if (pending == null) game.gold.Value -= price;
                data.pendingEnhancement = null;
                weapon.IsAntiDestruction = false;
                data.enhanceCount++;
                game.achievementManager.CheckAchievement(ConditionType.ShotEnhance, data.enhanceCount);
                ApplyAttempt(slot, weapon, nextWeapon, previousWeapon, failure, wasProtected, runtime, NextRoll);
            }, completingEnhancement: true);
            if (!saved)
            {
                ResetAttemptEffect();
                game.ShowNotice("강화 결과를 저장하지 못했습니다.");
                return;
            }
            if (pending != null) game.weaponCodex?.RecheckHiddenAchievements();
            if (endured)
            {
                EffectHandler.ShowEndureGrade(targetImage);
                game.ShowToast("버티기 발동!");
            }
        }
        finally
        {
            isEnhancing = false;
            try { ProbabilityFinished?.Invoke(); }
            catch (System.Exception error) { Debug.LogException(error); }
        }
    }

    private void PresentProbability(GameManager game, Weapon weapon, EnhancementOdds odds, long now,
        MiniGameGrade? grade, bool endured)
    {
        if (ProbabilityReady == null) return;
        try
        {
            ProbabilityReady.Invoke(weapon, EnhancementProbability.Capture(game, weapon, odds, now, true, grade, endured));
        }
        catch (System.Exception error)
        {
            Debug.LogException(error);
        }
    }

    private void ApplyAttempt(int slot, Weapon weapon, Weapon nextWeapon, Weapon previousWeapon,
        EnhancementFailureOutcome? failure, bool wasProtected, TraitRuntimeState runtime, System.Func<double> roll)
    {
        var game = GameManager.Instance;
        var data = game.currentData;
        bool hadEcho = runtime.echoes > 0;
        var soul = data.soulWeapon;
        bool bound = soul?.IsBound(weapon.InstanceId) == true;
        var service = game.traitService;
        var outcome = EnhancementAttemptResolver.Protect(failure, wasProtected, bound, soul,
            service.RankFor(TraitEffectKind.SoulWarning), service.RankFor(TraitEffectKind.SoulWill), roll);
        bool success = !failure.HasValue;
        bool maintain = outcome.Failure == EnhancementFailureOutcome.Maintain ||
            (outcome.Failure == EnhancementFailureOutcome.Downgrade && weapon.Index == 1);
        bool destroyed = outcome.Failure == EnhancementFailureOutcome.Destroy;
        int wraith = service.RankFor(TraitEffectKind.SoulWraith);
        bool preserve = hadEcho && success && wraith > 0 && roll() < 0.2 * wraith;
        bool earnEcho = destroyed && service.RankFor(TraitEffectKind.SoulEcho) > 0;
        runtime.Resolve(System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), service.RankFor(TraitEffectKind.Warmup), service.RankFor(TraitEffectKind.Flow),
            service.RankFor(TraitEffectKind.MaintainAwakening), success, maintain, earnEcho,
            outcome.Cancelled, hadEcho, preserve, roll);
        data.traitRuntime = runtime;
        if (!outcome.Cancelled)
        {
            int resultIndex = outcome.Regenerated
                ? EnhancementAttemptResolver.RegeneratedIndex(weapon.Index, service.RankFor(TraitEffectKind.SoulWill))
                : previousWeapon?.Index ?? weapon.Index;
            var result = success ? CodexEnhancementResult.Success :
                outcome.Failure == EnhancementFailureOutcome.Destroy ? CodexEnhancementResult.Destroy :
                resultIndex != weapon.Index && (outcome.Regenerated || outcome.Failure == EnhancementFailureOutcome.Downgrade)
                    ? CodexEnhancementResult.Downgrade : CodexEnhancementResult.Keep;
            game.weaponCodex?.RecordEnhancement(weapon, result);
        }
        if (outcome.Cancelled)
        {
            ResetAttemptEffect();
            service.PresentResult(() => game.ShowNotice("혼의 경고로 강화를 중단했습니다."));
        }
        else if (outcome.Protected)
        {
            ResetAttemptEffect();
            service.PresentResult(() =>
            {
                game.soundManager.PlaySFX("Success");
                game.ShowNotice("파괴 방지 물약으로 무기를 보호했습니다.");
            });
        }
        else if (outcome.Failure.HasValue)
        {
            Weapon lower = previousWeapon;
            if (outcome.Regenerated)
                lower = game.allOfWeaponDictionary[EnhancementAttemptResolver.RegeneratedIndex(
                    weapon.Index, service.RankFor(TraitEffectKind.SoulWill))];
            if (outcome.Regenerated)
            {
                if (lower.Index != weapon.Index) ReplaceWeapon(slot, lower);
                ResetAttemptEffect();
                service.PresentResult(() => EffectHandler.PlaySoulRegen(targetImage, weapon.Index - lower.Index));
            }
            else ApplyFailure(slot, weapon, lower, outcome.Failure.Value);
        }
        else ApplySuccess(slot, nextWeapon);
    }

    private static double Roll() => Random.Range(0, 16777216) / 16777216d;
    private bool ShouldPlayMiniGame()
    {
        double chance = System.Math.Clamp(miniGameChance + GameManager.Instance.traitService.Effects.Sum(TraitEffectKind.MiniGameChancePoints), 0, 100);
        return strikePoint != null && chance > 0 && Roll() * 100 < chance;
    }

    private bool IsValid(Weapon weapon, int slot, out long price, out Weapon nextWeapon, out Weapon previousWeapon)
    {
        var game = GameManager.Instance;
        var weapons = game.currentData.myWeapons;
        price = 0;
        nextWeapon = null;
        previousWeapon = null;

        // 무기 유무 체크
        if (game.currentData.soulWeapon?.waiting == true && slot == 0) return false;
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
        if (game.currentData.pendingEnhancement == null && GameManager.Instance.gold.Value < price)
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

        if (!EnhancementRoutes.TryGetNormal(weapon, game.allOfWeaponDictionary, out nextWeapon, out previousWeapon))
        {
            Debug.LogError($"강화 규칙 또는 인접 무기 데이터가 없습니다. Index={weapon.Index}, Rarity={weapon.Rarity}");
            game.ShowNotice("무기 데이터를 확인할 수 없어 강화할 수 없습니다.");
            return false;
        }

        return true;
    }

    private static EnhancementFailureOutcome? ResolveAttempt(Weapon weapon, EnhancementOdds odds, System.Random random)
    {
        if (odds.IsGuaranteed)
            return null;
        if (random != null)
        {
            if (!odds.UseLegacyRoll) return odds.Resolve(random.NextDouble() * 100, weapon.Index > 1);
            return odds.LegacySuccess((float)(random.NextDouble() * 100)) ? null :
                EnhancementFailureRules.Resolve(weapon.Rarity, random.Next(100));
        }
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
        var replacement = weapon.CreateOwned(game.currentData.myWeapons[slot].InstanceId);
        game.currentData.myWeapons[slot] = replacement;
        game.currentWeapon.Value = replacement;
        game.weaponCodex?.RegisterAcquired(replacement);
    }

    private void ApplySuccess(int slot, Weapon newWeapon)
    {
        ReplaceWeapon(slot, newWeapon);
        GameManager.Instance.traitService.PresentResult(() =>
        {
            GameManager.Instance.soundManager.PlaySFX("WellDone");
            EffectHandler.EndEffect();
            _materialInstance.DOKill();
            _materialInstance.DOFloat(0f, _flashID, 2.5f);
        });

        if (newWeapon.Index >= 10)
            GameManager.Instance.achievementManager.CheckAchievement(ConditionType.WeaponLevel, newWeapon.Index);

        Debug.Log($"강화 성공: {newWeapon.WeaponName}");
    }

    private void ApplyFailure(int slot, Weapon weapon, Weapon previousWeapon,
        EnhancementFailureOutcome outcome)
    {
        ResetAttemptEffect();
        var game = GameManager.Instance;

        switch (outcome)
        {
            case EnhancementFailureOutcome.Destroy:
                DestroyWeapon(slot, weapon);
                break;
            case EnhancementFailureOutcome.Downgrade when previousWeapon != null:
                ReplaceWeapon(slot, previousWeapon);
                game.traitService.PresentResult(() =>
                {
                    EnhancementAudio.PlayDowngrade(game.soundManager);
                    game.ShowNotice($"강화에 실패해 등급이 {weapon.Index}에서 {previousWeapon.Index}(으)로 하락했습니다.");
                });
                break;
            default:
                game.traitService.PresentResult(() =>
                {
                    EnhancementAudio.PlayMaintain(game.soundManager);
                    game.ShowNotice("강화에 실패해 무기 등급이 유지되었습니다.");
                });
                break;
        }
    }

    private void ResetAttemptEffect()
    {
        _materialInstance.SetFloat(_flashID, 0);
        EffectHandler.StopStartEffect();
    }

    private static int SelectAfterRemoval(int count, int slot, bool waiting) =>
        count == 0 || waiting && count == 1 ? -1 : Mathf.Clamp(slot, waiting ? 1 : 0, count - 1);

    private void DestroyWeapon(int slot, Weapon weapon)
    {
        var game = GameManager.Instance;
        Debug.Log($"{weapon.WeaponName} 파괴됨.");
#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR
        game.traitService.PresentResult(Handheld.Vibrate);
#endif

        var weapons = game.currentData.myWeapons;
        var soul = game.currentData.soulWeapon;
        bool bound = soul?.IsBound(weapon.InstanceId) == true;
        if (bound)
        {
            soul.waiting = true;
            soul.units = 0;
            soul.protection = 0;
        }
        else
        {
            weapons.RemoveAt(slot);
        }
        int next = SelectAfterRemoval(weapons.Count, slot, soul?.waiting == true);
        game.selectWeaponIndex.Value = next;
        game.currentWeapon.Value = next < 0 ? null : weapons[next];
        game.currentData.traitRuntime.SelectTarget(game.currentWeapon.Value?.InstanceId);
        if (!bound && soul?.waiting == true)
            soul.Absorb(weapon.InstanceId, (int)weapon.Rarity, (int)weapons[0].Rarity,
                game.traitService.RankFor(TraitEffectKind.SoulDevour), game.traitService.RankFor(TraitEffectKind.SoulFull));
        game.traitService.PresentResult(() => game.soundManager.PlaySFX("Break"));
        game.traitService.PresentResult(() => game.ShowNotice("무기가 파괴되었습니다", Color.red));
        game.currentData.failCount++;
        game.achievementManager.CheckAchievement(ConditionType.FailEnhance, game.currentData.failCount);
    }
}
