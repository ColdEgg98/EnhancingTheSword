using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using UniRx;

[Serializable]
public class UserData
{
    public Expedition.ExpeditionRun expedition;
    public Expedition.GuildState guild = new();
    public UserData()
    {
        SetNew();
    }

    public UserData(PreviewData data)
    {
        SetNew();
        previewData = data;
    }

    private void SetNew()
    {
        previewData = new();
        myWeapons = new();
        myWeaponRefs = new();
        myAchievementRefs = new();
        materials = new();
        materialRefs = new();
        deliverySlots = new();
        shopData = new();
    }

    // Stat
    public PreviewData previewData;
    public long totalGold;
    public int enhanceCount;
    public int failCount;

    // Weapon
    public ReactiveCollection<Weapon> myWeapons;
    public List<int> myWeaponRefs;
    public List<OwnedWeaponRecord> ownedWeapons;
    public string selectedWeaponId;
    public Traits.SoulWeaponState soulWeapon;
    public Traits.TraitRuntimeState traitRuntime;
    public PendingEnhancement pendingEnhancement;
    public WeaponCodexSaveData weaponCodex;
    public string commitId;

    // Achievement
    public List<string> myAchievementRefs;
    public Dictionary<string, AchievementCompletion> achievementCompletions = new(StringComparer.Ordinal);
    public float chanceBonus; // %p로 적용
    public float addtionalGold;
    public float enhanceGold; // 강화 금액
    public bool achievementHistoryIncomplete;
    public TraitSaveData traitProgress;
    [NonSerialized] public bool achievementHistoryKnown = true;
    [NonSerialized] public bool traitDataMalformed;

    // Material
    public List<MaterialItem> materials;
    public List<string> materialRefs;

    // War
    public int shippingSlotRef; // 저장 & 불러오기에만 호출
    public int stage;
    public List<DeliverySlot> deliverySlots;

    // Shop
    public ShopSaveData shopData;
}

[Serializable]
public sealed class AchievementCompletion
{
    public long utcTicks;
    public int awardedTraitPoints;
}

[Serializable]
public sealed class PendingEnhancement
{
    public string weaponId;
    public long startedAt;
    public long cost;
    public int seed;
    // An absent result identifies a live five-second input window.
    public bool focus;
    public float chanceBonus;
    public bool hasGrade;
    public MiniGameGrade grade;
}

[Serializable]
public sealed class OwnedWeaponRecord
{
    public string id;
    public int index;
    public bool protectedFromDestruction;
}

[Serializable]
public sealed class TraitSaveData
{
    public int earned;
    public List<TraitRankData> ranks = new();
    public List<string> paidAchievementIds = new();
}

[Serializable]
public sealed class TraitRankData
{
    public string id;
    public int rank;
}

[Serializable]
public class PreviewData
{
    public bool isUsed;
    public int slotNumber;
    public int achivementCount;
    public string time;
    public long goldRef;
}

[Serializable]
public class WrapperForPreviewData
{
    public PreviewData[] slots;
}

[Serializable]
public class Weapon : IViewable
{
    [JsonIgnore] public string InstanceId { get; private set; }

    public Weapon CreateOwned(string id = null)
    {
        var copy = (Weapon)MemberwiseClone();
        copy.InstanceId = id ?? Guid.NewGuid().ToString("N");
        copy.IsAntiDestruction = false;
        return copy;
    }

    public int Index { get; set; }
    public string WeaponName { get; set; }
    private long weaponPrice;
    [JsonIgnore] internal bool HasCodexPrice { get; private set; }
    public long WeaponPrice
    {
        get => weaponPrice;
        set
        {
            weaponPrice = value;
            HasCodexPrice = true;
        }
    }
    public float Probability { get; set; }
    public long EnhancingPrice { get; set; }
    public string AddressID { get; set; }
    public float WarInfluence { get; set; }
    public float InfluenceDuration { get; set; }
    public float DeliveryTime { get; set; }
    public List<int> NeedItems { get; set; }
    public ERarity Rarity { get; set; }
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public string Description { get; set; }
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public int? CodexNumber { get; set; }
    [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)] public bool CodexHidden { get; set; }
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)] public List<int> CodexHiddenRoutes { get; set; }

    private bool _isAntiDestruction;

    public bool IsAntiDestruction
    {
        get { return _isAntiDestruction; }
        set { _isAntiDestruction = value; }
    }

    public string AddressableKey => AddressID;

    public string IViewableName => WeaponName;

    public long IViewablePrice => WeaponPrice;
}

public class MaterialItem : IViewable
{
    public string ItemName { get; set; }
    public string Description { get; set; }
    public bool IsConsumable { get; set; }
    [JsonIgnore] public IItemAction action;
    public string AddressID { get; set; }
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public string SpriteAddress { get; set; }
    [JsonProperty(NullValueHandling = NullValueHandling.Ignore)]
    public WeaponBoxDefinition WeaponBox { get; set; }
    public long ItemPrice { get; set; }
    private string _actionString;
    public string ActionString
    {
        get => _actionString;
        set
        {
            _actionString = value;
            action = string.IsNullOrEmpty(value) ? null : ItemActionFactory.ItemFactory(value);
        }
    }

    public string AddressableKey => SpriteAddress ?? AddressID;

    public string IViewableName => ItemName;

    public long IViewablePrice => ItemPrice;
}

public interface IViewable
{
    string AddressableKey { get; }
    string IViewableName { get; }
    long IViewablePrice { get; }
}

public enum ERarity
{
    커먼,
    언커먼,
    레어,
    유니크,
    크로니클,
    신화,
    마스터,
    히든
}
