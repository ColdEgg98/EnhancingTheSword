using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using UnityEngine;

internal sealed class WeaponCodexService
{
    private readonly GameManager game;
    private readonly HashSet<int> visitNew = new();
    private readonly Queue<(WeaponCodexCatalog.Entry Entry, int? Score)> discoveries = new();
    private UserData slot;
    private bool visiting;
    private bool claiming;

    internal event Action Changed;
    internal WeaponCodexCatalog Catalog { get; private set; }
    internal WeaponCollectionConfig Config { get; private set; }
    internal WeaponCodexSaveData Data => slot?.weaponCodex;
    internal bool Available => Catalog != null && slot != null && slot == game.currentData;
    internal bool Claiming => claiming;
    internal bool CommitUncertain => game != null && game.saveDataManager.IsCommitUncertain(game.activeSaveSlotNum);
    internal bool CanClaim => !claiming && !CommitUncertain && game.traitService.CanGrantCodexPoints;
    internal IReadOnlyList<WeaponCodexCatalog.Entry> PublicEntries => WeaponCodexProgress.PublicEntries(Catalog, Data);
    internal int CollectionScore => Config == null || !Available ? 0 : WeaponCodexProgress.Score(Catalog, Config, Data);
    internal bool HasReward => Available && Config != null && RewardState().Points > 0;
    internal bool HasAlert => Available && (HasReward || Data?.unseenWeaponIds.Any(id => Catalog.Find(id) != null) == true);

    internal WeaponCodexService(GameManager game) => this.game = game;

    internal void Configure(WeaponCodexCatalog catalog, WeaponCollectionConfig config)
    {
        Catalog = catalog;
        if (catalog != null && config != null)
            _ = catalog.Ordered.Where(entry => !entry.Hidden).Sum(entry => config.Score(entry.Rarity));
        Config = config;
    }

    internal void Load(UserData data)
    {
        slot = data;
        visiting = false;
        claiming = false;
        discoveries.Clear();
        visitNew.Clear();
        if (Catalog != null && Data != null)
            foreach (var record in Data.registeredWeapons)
                if (Catalog.Find(record.weaponId) == null)
                    Debug.LogWarning($"무기 도감에서 현재 정의를 찾을 수 없는 ID를 보존합니다: {record.weaponId}");
        Changed?.Invoke();
    }

    internal bool IsNew(int id) => visitNew.Contains(id);
    internal WeaponCodexRecord RecordFor(int id) => WeaponCodexProgress.Find(Data, id);
    internal IEnumerable<int> RegisteredHiddenIds() => !Available || Data == null
        ? Array.Empty<int>()
        : Data.registeredWeapons.Where(record => Catalog.Find(record.weaponId)?.Hidden == true).Select(record => record.weaponId);

    internal void BeginVisit()
    {
        visiting = true;
        visitNew.Clear();
        OnSlotSaved();
    }

    internal void EndVisit()
    {
        visiting = false;
        visitNew.Clear();
    }

    internal void OnSlotSaved()
    {
        if (visiting && Data != null)
        {
            visitNew.UnionWith(Data.unseenWeaponIds.Where(id => Catalog.Find(id) != null));
            Data.unseenWeaponIds.RemoveAll(id => Catalog.Find(id) != null);
        }
        Changed?.Invoke();
    }

    internal bool RegisterAcquired(Weapon weapon, bool presentDiscovery = true)
    {
        if (!Available || !game.traitService.IsSavingAction || weapon == null) return false;
        var entry = Catalog.Find(weapon.Index);
        if (entry == null)
        {
            Debug.LogWarning($"무기 도감에 정의되지 않은 획득 무기 ID: {weapon.Index}");
            return false;
        }
        slot.weaponCodex ??= new WeaponCodexSaveData();
        if (!WeaponCodexProgress.Register(Data, entry.Id, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())) return false;
        if (presentDiscovery)
        {
            int? score = entry.Hidden ? 0 : Config?.Score(entry.Rarity);
            game.traitService.PresentAfterSave(() =>
            {
                discoveries.Enqueue((entry, score));
                FlushDiscoveries();
            });
        }
        if (entry.Hidden)
            game.achievementManager.CheckAchievement(ConditionType.HiddenWeaponDiscovered, entry.Id);
        return true;
    }

    internal void RecordEnhancement(Weapon weapon, CodexEnhancementResult result)
    {
        if (!Available || !game.traitService.IsSavingAction) return;
        var record = RecordFor(weapon.Index);
        if (record?.attemptCount == long.MaxValue)
            Debug.LogWarning($"무기 도감 강화 통계가 저장 한도에 도달했습니다: {weapon.Index}");
        WeaponCodexProgress.Record(record, result);
    }

    internal void MarkNewSlot()
    {
        if (!Available) return;
        slot.weaponCodex ??= new WeaponCodexSaveData();
        Data.migrationVersion = WeaponCodexSaveData.CurrentVersion;
    }

    internal bool Migrate()
    {
        if (!Available || Data?.migrationVersion == WeaponCodexSaveData.CurrentVersion) return true;
        // Pending enhancement is already durable and must remain resumable across migration.
        return game.traitService.TrySaveAction(() =>
        {
            slot.weaponCodex ??= new WeaponCodexSaveData();
            foreach (var weapon in slot.myWeapons)
                RegisterHistorical(weapon.Index);
            if (slot.achievementHistoryKnown)
            {
                foreach (string id in slot.myAchievementRefs.ToArray())
                {
                    if (!game.allOfAchivementDictionary.TryGetValue(id, out var achievement)) continue;
                    // This is the shipped achievement's fixed weapon reward. Other current reward
                    // definitions may differ from their historical versions.
                    if (id == "500Enhance" && achievement.RewardType == RewardType.Weapon && achievement.Value == 10)
                        RegisterHistorical(10);
                    // Threshold conditions changed across builds. Their IDs alone do not prove a weapon.
                }
            }
            Data.migrationVersion = WeaponCodexSaveData.CurrentVersion;
        }, completingEnhancement: true);
    }

    private void RegisterHistorical(int id)
    {
        var entry = Catalog.Find(id);
        if (entry != null && (!entry.Hidden || slot.myWeapons.Any(weapon => weapon.Index == id)))
            WeaponCodexProgress.Register(Data, id, null);
    }

    internal void RecheckHiddenAchievements()
    {
        if (slot?.achievementHistoryKnown != true || !game.AchieveByCondition.ContainsKey(ConditionType.HiddenWeaponDiscovered))
            return;
        foreach (int id in RegisteredHiddenIds().ToArray())
            game.achievementManager.CheckAchievement(ConditionType.HiddenWeaponDiscovered, id);
    }

    internal void FlushDiscoveries()
    {
        var factory = game.uiManager?.UIFactory;
        if (factory == null || GameObject.FindWithTag("AchievementTarget") == null) return;
        while (discoveries.Count > 0)
        {
            var (entry, score) = discoveries.Dequeue();
            var text = new Dictionary<EUIRole, string>
            {
                { EUIRole.Title, "신규 무기 발견!" },
                { EUIRole.Description, entry.Weapon.WeaponName }
            };
            factory.ShowAchievement(text, EUIRole.MainImage, entry.Weapon.AddressID,
                detail: score.HasValue ? $"수집 점수 +{score.Value}" : "수집 점수 확인 불가").Forget();
        }
    }

    internal (WeaponCollectionConfig.Milestone Target, int Progress, int Gap, int Points, int[] Ids) RewardState() =>
        Config == null ? default : WeaponCodexProgress.Rewards(Config, Data, CollectionScore);

    internal int Claim()
    {
        if (!Available || !CanClaim || Config == null || Data == null) return 0;
        claiming = true;
        try
        {
            var reward = RewardState();
            if (reward.Points == 0) return 0;
            var candidate = Data.Copy();
            candidate.claimedMilestoneIds.AddRange(reward.Ids);
            return game.traitService.TryGrantCodexPoints(reward.Points, candidate) ? reward.Points : 0;
        }
        finally { claiming = false; }
    }
}
