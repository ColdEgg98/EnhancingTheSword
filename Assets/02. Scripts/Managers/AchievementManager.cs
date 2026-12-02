using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Linq;
using UniRx;
using UnityEngine;

// 업적 체크 및 보상 프로세스 가동
// 멀티맵 구성의 AchieveByCondition 딕셔너리 사용
// 체크 항목은 게임 시작, 강화, 강화를 통한 무기 20단계 도달, 강화 실패 등

public class AchievementManager
{
    private int checkingDepth;
    private readonly HashSet<string> processing = new(StringComparer.Ordinal);

    internal void CheckToolUpgradeAchievement()
    {
        var shop = GameManager.Instance.currentData.shopData;
        if (shop.anvilLevel >= ShopSaveData.MaxAnvilLevel && shop.hammerLevel >= ShopSaveData.MaxHammerLevel)
            CheckAchievement(ConditionType.AchieveCode, 19);
    }

    public void CheckAchievement(ConditionType cType, long value)
    {
        var game = GameManager.Instance;
        var traits = game.traitService;
        if (!traits.IsSavingAction && game.AchieveByCondition.TryGetValue(cType, out var candidates) &&
            candidates.Any(a => !game.currentData.myAchievementRefs.Contains(a.AchivementID) &&
                (a.RewardType == RewardType.Weapon && a.ConditionValue <= value ||
                 cType == ConditionType.HiddenWeaponDiscovered && a.ConditionValue == value)))
        {
            traits.TrySaveAction(() => CheckAchievement(cType, value));
            return;
        }
        checkingDepth++;
        try
        {
            CheckConditions(cType, value);
        }
        finally
        {
            checkingDepth--;
            if (checkingDepth == 0 && traits.HasPendingAwards && !traits.DeferAutomaticSaves)
                traits.SaveCurrentGame();
        }
    }

    private void CheckConditions(ConditionType cType, long value)
    {
        Debug.Log($"CheckAchievement Run: {cType}, Value: {value}");

        // 업적 조건 신호가 오면 모든 업적 조건에서 같은 조건 신호만 추려서 리스트 생성
        if (GameManager.Instance.AchieveByCondition.TryGetValue(cType, out List<Achievement> targetList))
        {
            foreach (Achievement a in targetList)
            {
                // 이미 업적을 달성했으면 넘김
                if (processing.Contains(a.AchivementID) ||
                    GameManager.Instance.currentData.myAchievementRefs.Contains(a.AchivementID))
                {
                    continue;
                }

                if (cType == ConditionType.HiddenWeaponDiscovered)
                {
                    if (a.ConditionValue == value && a.TraitPoints == 1 && a.RewardType == RewardType.TraitPointsOnly &&
                        value > 0 && value <= int.MaxValue &&
                        GameManager.Instance.weaponCodex?.RegisteredHiddenIds().Contains((int)value) == true)
                        Complete(a);
                }
                else if (cType == ConditionType.HasItem)
                {
                    if (HasItemCheck(a)) Complete(a, a.RewardType == RewardType.UnlockFeature);
                }
                // 기능 해금 업적
                else if (a.ConditionValue == value && a.RewardType == RewardType.UnlockFeature)
                {
                    Complete(a, unlockFeature: true);
                }

                // 낮을 업적 조건 확인
                else if (a.ConditionValue >= value && a.ConditionType == ConditionType.Below)
                {
                    Complete(a);
                }

                // 업적 코드 조건
                else if (a.ConditionType == ConditionType.AchieveCode)
                {
                    if (a.ConditionValue == value) Complete(a);
                }

                // 일반 업적 조건 확인
                else if (a.ConditionValue <= value && a.RewardType != RewardType.UnlockFeature)
                {
                    Complete(a);
                }
            }
        }
    }

    private void Complete(Achievement achievement, bool unlockFeature = false)
    {
        var game = GameManager.Instance;
        if (!game.traitService.IsSavingAction && achievement.RewardType == RewardType.Item &&
            !string.IsNullOrEmpty(achievement.ItemRewardAddress) &&
            game.allOfItemsDictionary[achievement.ItemRewardAddress] is MaterialItem { WeaponBox: not null })
        {
            game.traitService.TrySaveAction(() => Complete(achievement));
            return;
        }
        if (!processing.Add(achievement.AchivementID))
            return;

        try
        {
            if (unlockFeature)
            {
                game.SetFeautureCode((int)achievement.ConditionValue);
                game.currentData.myAchievementRefs.Add(achievement.AchivementID);
            }
            else
                ProcessReward(achievement);

            int awarded = game.traitService.QueueAward(achievement);
            void Present()
            {
                var factory = game.uiManager?.UIFactory;
                if (factory != null)
                    factory.ShowAchievement(achievement.GetTextData(), EUIRole.MainImage,
                        achievement.AchivementID, awarded).Forget();
            }
            if (awarded > 0 || game.traitService.DeferAutomaticSaves)
                game.traitService.PresentAfterSave(Present);
            else
                Present();
        }
        finally
        {
            processing.Remove(achievement.AchivementID);
        }
    }

    // 아이템 종류가 갯수만큼 있는지 비교
    private bool HasItemCheck(Achievement a)
    {
        ReactiveCollection<Weapon> weapons = GameManager.Instance.GetMyWeapons();
        var materialItems = GameManager.Instance.currentData.materials;
        if (a.ItemIndexes == null || a.HasItemAmount == null || a.ItemIndexes.Count == 0 ||
            a.HasItemAmount.Count != a.ItemIndexes.Count) return false;
        int condition;

        for (int i = 0; i < a.ItemIndexes.Count; i++)
        {
            condition = 0;

            if (int.TryParse(a.ItemIndexes[i], out int index))
            {
                condition = weapons.Count(w => w.Index == index);
            }

            else
            {
                condition = materialItems.Count(m => m.AddressID == a.ItemIndexes[i] || m.ItemName == a.ItemIndexes[i]);
            }

            if (condition < a.HasItemAmount[i])
                return false;
        }

        return true;
    }

    private void ProcessReward(Achievement a)
    {
        GameManager.Instance.currentData.myAchievementRefs.Add(a.AchivementID);
        RewardType type = a.RewardType;
        float value = a.Value;

        switch (type)
        {
            case RewardType.Gold:
                GameManager.Instance.userDataManager.GetGold((long)value);
                GameManager.Instance.traitService.PresentResult(() => GameManager.Instance.ShowToast($"업적 보상 : {StrUtiity.ToWonFormat((long)value)}"));
                break;
            case RewardType.Weapon:
                GameManager.Instance.userDataManager.GetWeapon((int)value);
                Weapon newWeapon = GameManager.Instance.allOfWeaponDictionary[(int)value];
                GameManager.Instance.traitService.PresentResult(() => GameManager.Instance.ShowToast($"업적 보상 : {StrUtiity.ColorText(newWeapon.WeaponName, "<color=#FFD700>")}"));
                break;
            case RewardType.ProbabilityBonus:
                GameManager.Instance.currentData.chanceBonus += value;
                GameManager.Instance.traitService.PresentResult(() => GameManager.Instance.ShowToast($"업적 보상 : 강화 확률 {StrUtiity.ColorText(value.ToString() + "%p")} 상승"));
                break;
            case RewardType.AdditionalGold:
                GameManager.Instance.currentData.addtionalGold += value;
                GameManager.Instance.traitService.PresentResult(() => GameManager.Instance.ShowToast($"업적 보상 : 골드 획득량 {StrUtiity.ColorText(value.ToString() + "%")} 증가"));
                break;
            case RewardType.Item:
                GameManager.Instance.userDataManager.GetItems(a.ItemRewardAddress, Math.Max(1, a.ItemRewardQuantity));
                break;
            case RewardType.EnhanceGold:
                GameManager.Instance.currentData.enhanceGold += value;
                GameManager.Instance.traitService.PresentResult(() => GameManager.Instance.ShowToast($"업적 보상 : 강화 골드 {StrUtiity.ColorText(value.ToString() + "%")} 감소"));
                break;
            case RewardType.TraitPointsOnly:
                break;
            default:
                Debug.LogError("예외가 발생했습니다.");
                break;
        }
    }

    // SaveSlot에서 호출
    public async UniTask GameStartAchieved()
    {
        await UniTask.WaitForSeconds(2.0f);
        GameManager.Instance.achievementManager.CheckAchievement(ConditionType.GameStart, 0);
    }
}
