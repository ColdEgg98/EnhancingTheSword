using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Traits
{
    public sealed class TraitEditSession
    {
        private readonly TraitCatalog catalog;
        private readonly IReadOnlyDictionary<string, int> baseline;
        private readonly Dictionary<string, int> draft;
        private readonly int originalSpent;
        public bool IsReset { get; private set; }
        public IReadOnlyDictionary<string, int> Ranks { get; }
        public int Spent => draft.Values.Sum();
        public bool IsDirty => IsReset || !SameRanks(baseline, draft);

        public TraitEditSession(TraitCatalog catalog, TraitProgress progress)
        {
            this.catalog = catalog;
            baseline = progress.Ranks;
            originalSpent = progress.Spent;
            draft = new Dictionary<string, int>(baseline, StringComparer.Ordinal);
            Ranks = new ReadOnlyDictionary<string, int>(draft);
        }

        public int Rank(string id) => RankOf(draft, id);
        public int Available(TraitProgress progress) => progress.Earned - Spent;

        public IEnumerable<string> UnmetRequirements(TraitDefinition definition)
        {
            if (!string.IsNullOrEmpty(definition.PendingReason))
                yield return definition.PendingReason;
            if (Spent < definition.RequiredSpentPoints)
                yield return $"전체 투자 {definition.RequiredSpentPoints} PT 필요";
            foreach (string id in definition.PrerequisiteIds)
            {
                catalog.TryGet(id, out var prerequisite);
                if (Rank(id) < prerequisite.MaxRank)
                    yield return $"{prerequisite.Name} 마스터 필요";
            }
        }

        public bool TryInvest(string id, TraitProgress progress)
        {
            if (!catalog.TryGet(id, out var definition) || Rank(id) >= definition.MaxRank ||
                Available(progress) < 1 || UnmetRequirements(definition).Any())
                return false;
            draft[id] = Rank(id) + 1;
            return true;
        }

        public bool TryReturn(string id, out IReadOnlyList<string> blockedIds)
        {
            blockedIds = Array.Empty<string>();
            int rank = Rank(id);
            if (rank <= (IsReset ? 0 : RankOf(baseline, id)))
                return false;

            var candidate = new Dictionary<string, int>(draft, StringComparer.Ordinal);
            if (rank == 1)
                candidate.Remove(id);
            else
                candidate[id] = rank - 1;

            blockedIds = FindInvalidInvestments(catalog, candidate);
            if (blockedIds.Count > 0)
                return false;
            if (rank == 1)
                draft.Remove(id);
            else
                draft[id] = rank - 1;
            return true;
        }

        public bool TryGetResetCost(out long cost)
        {
            cost = 0;
            if (originalSpent == 0 || !catalog.ResetCostPerPoint.HasValue)
                return false;
            long rate = catalog.ResetCostPerPoint.Value;
            if (rate > long.MaxValue / originalSpent)
                return false;
            cost = rate * originalSpent;
            return true;
        }

        public bool BeginReset()
        {
            if (!TryGetResetCost(out _))
                return false;
            IsReset = true;
            draft.Clear();
            return true;
        }

        public bool TryPrepare(TraitProgress progress, out TraitProgress candidate, out long cost)
        {
            candidate = progress;
            cost = 0;
            if (!SameRanks(baseline, progress.Ranks) || Available(progress) < 0 ||
                FindInvalidInvestments(catalog, draft).Count > 0)
                return false;
            if (!IsDirty)
                return true;
            if (IsReset && !TryGetResetCost(out cost))
                return false;
            candidate = progress.WithRanks(draft);
            return true;
        }

        public static IReadOnlyList<string> FindInvalidInvestments(TraitCatalog catalog, IReadOnlyDictionary<string, int> ranks)
        {
            long spent = ranks.Values.Sum(rank => (long)rank);
            return ranks.Where(pair => !catalog.TryGet(pair.Key, out var definition) || pair.Value <= 0 ||
                pair.Value > definition.MaxRank || !string.IsNullOrEmpty(definition.PendingReason) || spent < definition.RequiredSpentPoints ||
                definition.PrerequisiteIds.Any(id => !catalog.TryGet(id, out var prerequisite) ||
                    RankOf(ranks, id) < prerequisite.MaxRank))
                .Select(pair => pair.Key).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        }

        private static int RankOf(IReadOnlyDictionary<string, int> ranks, string id) =>
            ranks.TryGetValue(id, out int rank) ? rank : 0;

        private static bool SameRanks(IReadOnlyDictionary<string, int> left, IReadOnlyDictionary<string, int> right) =>
            left.Count == right.Count && left.All(pair => RankOf(right, pair.Key) == pair.Value);
    }
}
