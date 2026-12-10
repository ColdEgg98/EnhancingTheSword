using System;
using System.Collections.Generic;
using System.Globalization;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class AchievementCodexCard : MonoBehaviour
{
    private const int RewardSize = 34;
    private const int RewardGap = 4;

    [SerializeField] private Image icon, iconBackground, iconFrame;
    [SerializeField] private TextMeshProUGUI title, condition, date;
    [SerializeField] private LayoutElement rewardSize;
    [SerializeField] private GridLayoutGroup rewards;
    [SerializeField] private AchievementCodexProgress progress;

    private Achievement boundDefinition;
    private int boundTraitPoints = -1;
    private readonly List<Image> rewardImages = new();
    private AAResourceManager resources;

    internal void Bind(AchievementCodexModel.Card card, AchievementCodexSkin skin, GameManager game, float width)
    {
        var definition = card.Definition;
        resources = game.aAResourceManager;
        icon.sprite = card.Secret ? skin.hidden : skin.Icon(definition.AchivementID);
        var material = card.Completed ? null : skin.grayscale;
        icon.material = iconBackground.material = iconFrame.material = material;
        title.text = card.Secret ? "숨겨진 업적" : definition.Name;
        condition.text = card.Secret ? "달성 시 공개됩니다." : AchievementCodexModel.ConditionText(definition);
        date.gameObject.SetActive(card.Completed);
        date.text = card.Completed ? card.Date : "";
        progress.Root.SetActive(card.Progress.HasValue);
        if (card.Progress.HasValue)
            progress.Set(card.Fraction, $"{AchievementCodexModel.Number(card.Progress.Value)} / {AchievementCodexModel.Number(definition.ConditionValue)}");

        if (boundDefinition != definition || boundTraitPoints != card.TraitPoints)
        {
            ClearRewards();
            boundDefinition = definition;
            boundTraitPoints = card.TraitPoints;
            if (!card.Secret)
            {
                AddPrimaryReward(definition, skin, game);
                if (card.TraitPoints > 0)
                    AddReward("특성 포인트", "◆", $"{card.TraitPoints} PT", new Color32(173, 138, 201, 255), skin);
            }
        }
        int count = rewardImages.Count;
        rewards.gameObject.SetActive(count > 0);
        if (count > 0)
        {
            int columns = Mathf.Clamp(Mathf.FloorToInt(width * 0.38f / (RewardSize + RewardGap)), 1, count);
            int rows = (count + columns - 1) / columns;
            rewards.constraintCount = columns;
            rewardSize.minWidth = rewardSize.preferredWidth = columns * (RewardSize + RewardGap) - RewardGap;
            rewardSize.minHeight = rewardSize.preferredHeight = rows * (RewardSize + RewardGap) - RewardGap;
        }
    }

    private void AddPrimaryReward(Achievement definition, AchievementCodexSkin skin, GameManager game)
    {
        var gold = new Color32(185, 155, 108, 255);
        var itemColor = new Color32(164, 176, 182, 255);
        string bonus = definition.Value.ToString("0.##", CultureInfo.InvariantCulture);
        switch (definition.RewardType)
        {
            case RewardType.Gold:
                AddReward("골드", "", $"×{AchievementCodexModel.Number((long)definition.Value)}", gold, skin, skin.gold);
                break;
            case RewardType.Weapon:
                if (game.allOfWeaponDictionary.TryGetValue((int)definition.Value, out var weapon))
                    AddReward(weapon.WeaponName, "", "×1", WeaponCodexLayout.RarityColors[(int)weapon.Rarity], skin, item: weapon);
                break;
            case RewardType.Item:
                if (!string.IsNullOrEmpty(definition.ItemRewardAddress) &&
                    game.allOfItemsDictionary[definition.ItemRewardAddress] is MaterialItem item)
                    AddReward(item.ItemName, "", $"×{Math.Max(1, definition.ItemRewardQuantity)}", itemColor, skin, item: item);
                break;
            case RewardType.ProbabilityBonus:
                AddReward("강화 성공 확률", "강화 확률", $"+{bonus}%p", gold, skin);
                break;
            case RewardType.AdditionalGold:
                AddReward("골드 획득량", "골드 획득", $"+{bonus}%", gold, skin);
                break;
            case RewardType.EnhanceGold:
                AddReward("강화 비용 감소", "강화 비용", $"-{bonus}%", gold, skin);
                break;
            case RewardType.UnlockFeature:
                AddReward("기능 해금", "해금", "", gold, skin);
                break;
        }
    }

    private void AddReward(string name, string symbol, string quantity, Color border, AchievementCodexSkin skin,
        Sprite sprite = null, IViewable item = null)
    {
        var edge = WeaponCodexLayout.Surface(name, rewards.transform, border);
        var well = WeaponCodexLayout.Surface("Slot Background", edge.transform, new Color32(34, 26, 21, 255));
        TraitScreen.Stretch(well.rectTransform, 1, 1, 1, 1);
        var art = WeaponCodexSkin.Icon("Reward Artwork", well.transform, sprite);
        TraitScreen.Stretch(art.rectTransform, 2, 2, 2, 2);
        art.enabled = sprite != null || item != null;
        rewardImages.Add(art);
        if (item != null)
            resources.SetSpriteAsync(item, art).Forget();
        bool hasQuantity = !string.IsNullOrEmpty(quantity);
        if (symbol == "◆")
        {
            var gem = WeaponCodexLayout.Surface("Trait Point Icon", well.transform, border);
            gem.rectTransform.sizeDelta = new Vector2(10, 10);
            gem.rectTransform.anchoredPosition = new Vector2(0, 4);
            gem.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
        }
        else if (symbol.Length > 0)
        {
            var mark = WeaponCodexLayout.Label("Reward", well.transform, skin.medium, symbol, 9, TextAlignmentOptions.Center);
            mark.color = border;
            TraitScreen.Stretch(mark.rectTransform, 1, 1, 1, hasQuantity ? 10 : 1);
        }
        if (hasQuantity)
        {
            var strip = WeaponCodexLayout.Surface("Quantity Backing", well.transform, new Color32(20, 14, 11, 235));
            strip.rectTransform.anchorMin = Vector2.zero;
            strip.rectTransform.anchorMax = Vector2.right;
            strip.rectTransform.offsetMin = Vector2.zero;
            strip.rectTransform.offsetMax = new Vector2(0, 11);
            var amount = WeaponCodexLayout.Label("Quantity", strip.transform, skin.medium, quantity, 9,
                item != null || sprite != null ? TextAlignmentOptions.Right : TextAlignmentOptions.Center);
            amount.fontSizeMin = 4;
            amount.textWrappingMode = TextWrappingModes.NoWrap;
            amount.color = AchievementCodexView.Cream;
            TraitScreen.Stretch(amount.rectTransform, 1, 1);
        }
    }

    private void ClearRewards()
    {
        foreach (var image in rewardImages)
        {
            resources?.CancelSpriteLoad(image);
            var slot = image.transform.parent.parent.gameObject;
            slot.SetActive(false);
            Destroy(slot);
        }
        rewardImages.Clear();
    }

    private void OnDestroy()
    {
        foreach (var image in rewardImages)
            if (image != null) resources?.CancelSpriteLoad(image);
    }
}
