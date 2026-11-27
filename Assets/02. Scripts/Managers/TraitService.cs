using System;
using System.Collections.Generic;
using System.Linq;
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

    public TraitService(GameManager game) => this.game = game;

    public void SetCatalog(TraitCatalog catalog) => Catalog = catalog;

    public void Load(UserData data)
    {
        slot = data;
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

    public void PresentAfterSave(Action presentation) => pendingPresentations.Add(presentation);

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
            return game.saveDataManager.TrySave(game.currentData.traitProgress, game.gold.Value);
        return Commit(pendingAwards, game.gold.Value, Effects);
    }

    public bool TryApply(TraitEditSession session, out string error)
    {
        error = null;
        if (slot != game.currentData || !CanEdit || !session.TryPrepare(pendingAwards ?? Progress, out var candidate, out long cost))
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
        if (Commit(candidate, game.gold.Value - cost, effects))
            return true;
        error = "저장에 실패했습니다. 다시 적용해 주세요.";
        return false;
    }

    private bool Commit(TraitProgress progress, long gold, TraitEffects effects)
    {
        var saved = new TraitSaveData
        {
            earned = progress.Earned,
            ranks = progress.Ranks.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new TraitRankData { id = pair.Key, rank = pair.Value }).ToList(),
            paidAchievementIds = progress.PaidIds.ToList()
        };
        if (!game.saveDataManager.TrySave(saved, gold))
            return false;

        Progress = progress;
        Effects = effects;
        var presentations = pendingPresentations.ToArray();
        pendingPresentations.Clear();
        pendingAwards = null;
        game.gold.Value = gold;
        Changed?.Invoke();
        foreach (var present in presentations)
            present();
        return true;
    }
}
