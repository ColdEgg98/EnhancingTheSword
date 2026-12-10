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
        if (!game.AchieveByCondition.TryGetValue(cType, out var candidates)) return;

        if (traits.IsSavingAction || traits.DeferAutomaticSaves)
            CheckConditions(candidates, cType, value);
        else if (candidates.Any(a => CanComplete(a, cType, value)))
            traits.TrySaveAction(() => CheckConditions(candidates, cType, value));
    }

    private void CheckConditions(List<Achievement> candidates, ConditionType cType, long value)
    {
        foreach (var achievement in candidates)
        {
            if (CanComplete(achievement, cType, value))
                Complete(achievement, achievement.RewardType == RewardType.UnlockFeature &&
                    (cType == ConditionType.HasItem || achievement.ConditionValue == value));
        }
    }

    private bool CanComplete(Achievement achievement, ConditionType condition, long value)
    {
        var game = GameManager.Instance;
        if (processing.Contains(achievement.AchivementID) ||
            game.currentData.myAchievementRefs.Contains(achievement.AchivementID)) return false;

        if (condition == ConditionType.HiddenWeaponDiscovered)
            return achievement.ConditionValue == value && achievement.TraitPoints == 1 &&
                achievement.RewardType == RewardType.TraitPointsOnly && value > 0 && value <= int.MaxValue &&
                game.weaponCodex?.RegisteredHiddenIds().Contains((int)value) == true;
        if (condition == ConditionType.HasItem) return HasItemCheck(achievement);
        if (achievement.RewardType == RewardType.UnlockFeature && achievement.ConditionValue == value) return true;
        if (achievement.ConditionType == ConditionType.Below && achievement.ConditionValue >= value) return true;
        if (achievement.ConditionType == ConditionType.AchieveCode) return achievement.ConditionValue == value;
        return achievement.RewardType != RewardType.UnlockFeature && achievement.ConditionValue <= value;
    }

    private void Complete(Achievement achievement, bool unlockFeature = false)
    {
        var game = GameManager.Instance;
        if (!processing.Add(achievement.AchivementID))
            return;

        try
        {
            var data = game.currentData;
            data.myAchievementRefs.Add(achievement.AchivementID);
            var completion = new AchievementCompletion { utcTicks = DateTime.UtcNow.Ticks };
            data.achievementCompletions[achievement.AchivementID] = completion;
            if (unlockFeature)
                game.SetFeautureCode((int)achievement.ConditionValue);
            else
                ProcessReward(achievement);

            int awarded = game.traitService.QueueAward(achievement);
            completion.awardedTraitPoints = awarded;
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
