using System;
using System.Collections.Generic;
using System.Linq;
using Cysharp.Threading.Tasks;
using Traits;
using UnityEngine;

public sealed class TraitService
{
    private readonly GameManager game;
    private readonly List<Action> pendingPresentations = new();
    private TraitProgress pendingAwards;
    private UserData slot;
    private bool invalidProgress;

    public TraitCatalog Catalog { get; private set; }
    public TraitProgress Progress { get; private set; }
    public TraitEffects Effects { get; private set; }
    public event Action Changed;
    public bool CanEdit => Catalog != null && Progress != null && !invalidProgress && Progress.Earned > 0;
    public bool HasPendingAwards => pendingAwards != null;
    public bool DeferAutomaticSaves { get; set; }
    internal bool IsSavingAction => afterCommit != null;

    public TraitService(GameManager game) => this.game = game;

    public void SetCatalog(TraitCatalog catalog) => Catalog = catalog;

    public void Load(UserData data)
    {
        slot = data;
        data.traitRuntime ??= new Traits.TraitRuntimeState();
        pendingAwards = null;
        DeferAutomaticSaves = false;
        pendingPresentations.Clear();
        invalidProgress = data.traitDataMalformed;
        Progress = null;
        Effects = default;
        try
        {
            if (invalidProgress)
                throw new ArgumentException("저장된 특성 레코드의 형식이 잘못되었습니다.");

            var saved = data.traitProgress ?? new TraitSaveData();
            var ranks = saved.ranks.ToDictionary(rank => rank.id, rank => rank.rank, StringComparer.Ordinal);
            var progress = new TraitProgress(saved.earned, ranks, saved.paidAchievementIds);
            if (ranks.Count > 0)
            {
                if (Catalog == null)
                    throw new ArgumentException("저장된 투자에 필요한 특성 정의를 읽지 못했습니다.");
                var invalid = TraitEditSession.FindInvalidInvestments(Catalog, progress.Ranks);
                if (invalid.Count > 0)
                    throw new ArgumentException($"유효하지 않은 저장 투자 ID: {string.Join(", ", invalid)}");
                Effects = TraitEffects.Calculate(Catalog, progress);
            }
            Progress = progress;
        }
        catch (Exception error) when (error is ArgumentException or OverflowException or NullReferenceException)
        {
            invalidProgress = true;
            Debug.LogError($"저장된 특성을 활성화할 수 없습니다. 원본 데이터를 보존합니다: {error.Message}");
        }
        Changed?.Invoke();
    }

    public bool BackfillAchievements(IReadOnlyDictionary<string, Achievement> definitions)
    {
        if (!slot.achievementHistoryKnown)
            Debug.LogWarning("저장된 업적 달성 기록을 확인할 수 없어 특성 포인트 소급 지급을 보류합니다.");
        if (!slot.achievementHistoryKnown || Catalog == null || invalidProgress)
            return true;

        try
        {
            TraitProgress candidate = Progress;
            foreach (string id in slot.myAchievementRefs)
            {
                if (definitions.TryGetValue(id, out var achievement))
                    candidate = candidate.WithAchievement(id, achievement.TraitPoints);
                else
                    Debug.LogWarning($"저장된 업적 ID의 정의가 없어 소급 지급할 수 없습니다: {id}");
            }

            return ReferenceEquals(candidate, Progress) ||
                Commit(candidate, game.gold.Value, Effects);
        }
        catch (OverflowException)
        {
            Debug.LogError("소급 특성 포인트가 저장 범위를 초과합니다.");
            return false;
        }
    }

    public int QueueAward(Achievement achievement)
    {
        if (Catalog == null || invalidProgress || Progress == null || slot != game.currentData)
            return 0;
        var previous = pendingAwards ?? Progress;
        try
        {
            var candidate = previous.WithAchievement(achievement.AchivementID, achievement.TraitPoints);
            if (ReferenceEquals(candidate, previous))
                return 0;
            pendingAwards = candidate;
            return achievement.TraitPoints;
        }
        catch (OverflowException)
        {
            Debug.LogError($"특성 포인트 저장 범위를 초과했습니다: {achievement.AchivementID}");
            return 0;
        }
    }

    public void PresentAfterSave(Action presentation) => pendingPresentations.Add(DeferPresentation(presentation));

#if UNITY_EDITOR
    internal bool TryGrantTestPoints(int amount)
    {
        if (amount <= 0 || slot == null || slot != game.currentData || Progress == null ||
            Catalog == null || invalidProgress || DeferAutomaticSaves || slot.pendingEnhancement != null)
            return false;

        var current = pendingAwards ?? Progress;
        if (amount > int.MaxValue - current.Earned) return false;

        var candidate = new TraitProgress(current.Earned + amount,
            new Dictionary<string, int>(current.Ranks), current.PaidIds);
        return Commit(candidate, game.gold.Value, Effects);
    }
#endif

    public bool SaveCurrentGame()
    {
        if (DeferAutomaticSaves)
            return false;
        if (game.currentData.traitDataMalformed)
        {
            Debug.LogError("잘못된 특성 저장 레코드를 덮어쓸 수 없습니다.");
            return false;
        }
        if (slot != game.currentData || pendingAwards == null)
        {
            if (!game.saveDataManager.TrySave(game.currentData.traitProgress, game.gold.Value))
                return false;
            if (slot == game.currentData) PublishSaved();
            return true;
        }
        return Commit(pendingAwards, game.gold.Value, Effects);
    }

    private List<Action> afterCommit;
    private ICollection<Action> deferredPresentations;

    private Action DeferPresentation(Action notify)
    {
        var target = deferredPresentations;
        return target == null ? notify : () => target.Add(notify);
    }

    public void PresentResult(Action notify)
    {
        if (afterCommit == null) notify();
        else afterCommit.Add(DeferPresentation(notify));
    }

    public int RankFor(TraitEffectKind kind)
    {
        return (int)Effects.Sum(kind);
    }

    public bool TryBind(Weapon target)
    {
        if (slot?.pendingEnhancement != null || target == null || !Effects.CanBindSoul || DeferAutomaticSaves ||
            slot != game.currentData || game.currentWeapon.Value != target) return false;
        if (HasPendingAwards && !SaveCurrentGame()) return false;
        var inventory = slot.myWeapons.ToList();
        int index = inventory.IndexOf(target);
        if (index < 0 || slot.soulWeapon?.IsBound(target.InstanceId) == true) return false;
        bool replaceWaiting = slot.soulWeapon?.waiting == true;
        inventory.RemoveAt(index);
        if (replaceWaiting) inventory.RemoveAt(0);
        inventory.Insert(0, target);
        if (!replaceWaiting && index > 0)
        {
            var previous = inventory[1];
            inventory.RemoveAt(1);
            inventory.Insert(index, previous);
        }

        var soul = new SoulWeaponState();
        soul.Bind(target.InstanceId);
        var runtime = slot.traitRuntime.Copy();
        runtime.SelectTarget(target.InstanceId);
        if (!game.saveDataManager.TrySave(slot.traitProgress, game.gold.Value, inventory, soul, target.InstanceId, true, runtime))
            return false;

        if (replaceWaiting) slot.myWeapons.RemoveAt(0);
        for (int i = 0; i < inventory.Count; i++)
            if (slot.myWeapons[i] != inventory[i]) slot.myWeapons[i] = inventory[i];
        game.selectWeaponIndex.Value = 0;
        game.currentWeapon.Value = target;
        Changed?.Invoke();
        return true;
    }

    // Group inventory, gold, counters, nested achievement rewards and soul changes into one slot write.
    public bool TrySaveAction(Action action, bool completingEnhancement = false) =>
        SaveAction(action, completingEnhancement, false).GetAwaiter().GetResult();

    internal bool TrySaveWithDeferredPresentation(Action action, ICollection<Action> presentations) =>
        SaveAction(action, false, false, presentations).GetAwaiter().GetResult();

    internal UniTask<bool> TrySaveMiniGameStart(Action action) => SaveAction(action, false, true);

    private async UniTask<bool> SaveAction(Action action, bool completingEnhancement, bool miniGameStart,
        ICollection<Action> presentations = null)
    {
        if (slot == null || slot != game.currentData || DeferAutomaticSaves || IsSavingAction ||
            game.saveDataManager.IsCommitUncertain(game.activeSaveSlotNum) || slot.traitDataMalformed ||
            slot.pendingEnhancement != null && !completingEnhancement) return false;
        var data = slot;
        var inventory = data.myWeapons.ToList();
        var protection = inventory.Select(w => w.IsAntiDestruction).ToArray();
        var achievements = data.myAchievementRefs.ToList();
        var achievementCompletions = new Dictionary<string, AchievementCompletion>(data.achievementCompletions, StringComparer.Ordinal);
        var materials = data.materials.ToList();
        var soul = data.soulWeapon?.Copy();
        var runtime = data.traitRuntime.Copy();
        var pending = data.pendingEnhancement;
        var codex = data.weaponCodex;
        int anvilLevel = data.shopData.anvilLevel, hammerLevel = data.shopData.hammerLevel;
        int dailyBoxCycle = data.shopData.lastDailyBoxCycle;
        long dailyBoxUtcTicks = data.shopData.lastDailyBoxUtcTicks;
        bool previewUsed = data.previewData.isUsed;
        var target = game.currentWeapon.Value;
        int selected = game.selectWeaponIndex.Value;
        int shippingSlot = game.shippingSlot.Value;
        long gold = game.gold.Value, total = data.totalGold;
        int attempts = data.enhanceCount, failures = data.failCount, queued = pendingPresentations.Count;
        float chance = data.chanceBonus, bonusGold = data.addtionalGold, discount = data.enhanceGold;
        var awards = pendingAwards;
        bool committed = false;
        DeferAutomaticSaves = true;
        afterCommit = new List<Action>();
        deferredPresentations = presentations;
        try
        {
            data.weaponCodex = codex?.Copy();
            action();
            if (miniGameStart && !HasPendingAwards)
            {
                committed = await game.saveDataManager.TrySaveBeforeMiniGame(data.traitProgress, game.gold.Value);
                DeferAutomaticSaves = false;
                if (committed) PublishSaved();
            }
            else
            {
                DeferAutomaticSaves = false;
                committed = SaveCurrentGame();
            }
            if (committed)
                foreach (var notify in afterCommit)
                    try { notify(); } catch (Exception error) { Debug.LogException(error); }
            return committed;
        }
        finally
        {
            DeferAutomaticSaves = false;
            afterCommit = null;
            deferredPresentations = null;
            if (!committed)
            {
                pendingAwards = awards;
                if (pendingPresentations.Count > queued)
                    pendingPresentations.RemoveRange(queued, pendingPresentations.Count - queued);
                data.myAchievementRefs = achievements;
                data.achievementCompletions = achievementCompletions;
                data.soulWeapon = soul;
                data.traitRuntime = runtime;
                data.pendingEnhancement = pending;
                data.weaponCodex = codex;
                data.shopData.anvilLevel = anvilLevel;
                data.shopData.hammerLevel = hammerLevel;
                data.shopData.lastDailyBoxCycle = dailyBoxCycle;
                data.shopData.lastDailyBoxUtcTicks = dailyBoxUtcTicks;
                data.previewData.isUsed = previewUsed;
                data.chanceBonus = chance;
                data.addtionalGold = bonusGold;
                data.enhanceGold = discount;
                data.totalGold = total;
                data.enhanceCount = attempts;
                data.failCount = failures;
                data.materials.Clear();
                data.materials.AddRange(materials);
                data.myWeapons.Clear();
                for (int i = 0; i < inventory.Count; i++)
                {
                    inventory[i].IsAntiDestruction = protection[i];
                    data.myWeapons.Add(inventory[i]);
                }
                game.selectWeaponIndex.Value = selected;
                game.currentWeapon.Value = target;
                game.shippingSlot.Value = shippingSlot;
                game.gold.Value = gold;
                Changed?.Invoke();
            }
        }
    }

    internal bool TryGrantCodexPoints(int amount, WeaponCodexSaveData codex)
    {
        if (amount <= 0 || !CanGrantCodexPoints || game.saveDataManager.IsCommitUncertain(game.activeSaveSlotNum)) return false;
        var current = pendingAwards ?? Progress;
        if (amount > int.MaxValue - current.Earned) return false;
        var candidate = new TraitProgress(current.Earned + amount, new Dictionary<string, int>(current.Ranks), current.PaidIds);
        return Commit(candidate, game.gold.Value, Effects, codex: codex);
    }

    internal bool CanGrantCodexPoints => slot != null && slot == game.currentData && Catalog != null && Progress != null &&
        !invalidProgress && !DeferAutomaticSaves && !IsSavingAction && slot.pendingEnhancement == null;

    public bool TryApply(TraitEditSession session, out string error)
    {
        error = null;
        if (slot != game.currentData || slot.pendingEnhancement != null || !CanEdit || !session.TryPrepare(pendingAwards ?? Progress, out var candidate, out long cost))
        {
            error = "특성 투자 조건이 달라졌습니다.";
            return false;
        }
        if (!session.IsDirty)
            return true;
        if (game.gold.Value < cost)
        {
            error = "초기화에 필요한 골드가 부족합니다.";
            return false;
        }
        TraitEffects effects;
        try { effects = TraitEffects.Calculate(Catalog, candidate); }
        catch (OverflowException)
        {
            error = "특성 효과 합계가 허용 범위를 넘었습니다.";
            return false;
        }
        var inventory = slot.myWeapons.ToList();
        var soul = slot.soulWeapon?.Copy();
        bool release = session.IsReset && soul?.weaponId != null;
        if (release && soul.waiting) inventory.RemoveAt(0);
        if (session.IsReset) soul?.Clear();
        var runtime = slot.traitRuntime.Copy();
        if (session.IsReset) runtime.Reset();
        int awakenRank = (int)effects.Sum(TraitEffectKind.MaintainAwakening);
        if (awakenRank > 0 && runtime.maintains >= 6 - awakenRank && game.currentWeapon.Value?.InstanceId == runtime.targetId)
            runtime.awakened = true;
        var target = game.currentWeapon.Value;
        if (Commit(candidate, game.gold.Value - cost, effects, inventory, soul, runtime))
        {
            if (release && slot.myWeapons.Count > 0 && inventory.Count != slot.myWeapons.Count)
            {
                slot.myWeapons.RemoveAt(0);
                game.selectWeaponIndex.Value = inventory.IndexOf(target);
                game.currentWeapon.Value = inventory.Contains(target) ? target : null;
            }
            return true;
        }
        error = "저장에 실패했습니다. 다시 적용해 주세요.";
        return false;
    }

    private bool Commit(TraitProgress progress, long gold, TraitEffects effects, List<Weapon> inventory = null, SoulWeaponState soul = null, TraitRuntimeState runtime = null, WeaponCodexSaveData codex = null)
    {
        var saved = new TraitSaveData
        {
            earned = progress.Earned,
            ranks = progress.Ranks.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new TraitRankData { id = pair.Key, rank = pair.Value }).ToList(),
            paidAchievementIds = progress.PaidIds.ToList()
        };
        var target = game.currentWeapon.Value;
        string selectedId = inventory == null || inventory.Contains(target) ? target?.InstanceId : null;
        if (!game.saveDataManager.TrySave(saved, gold, inventory, soul, selectedId, true, runtime, codex))
            return false;

        Progress = progress;
        Effects = effects;
        pendingAwards = null;
        game.gold.Value = gold;
        PublishSaved();
        return true;
    }

    private void PublishSaved()
    {
        var presentations = pendingPresentations.ToArray();
        pendingPresentations.Clear();
        try { Changed?.Invoke(); } catch (Exception error) { Debug.LogException(error); }
        try { game.weaponCodex?.OnSlotSaved(); } catch (Exception error) { Debug.LogException(error); }
        foreach (var present in presentations)
            try { present(); } catch (Exception error) { Debug.LogException(error); }
    }
}
