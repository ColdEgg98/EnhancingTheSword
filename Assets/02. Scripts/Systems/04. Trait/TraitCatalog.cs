using System;
using System.Collections.Generic;
using System.Linq;

namespace Traits
{
    public enum TraitEffectKind
    {
        SuccessPoints, DestructionPoints, EnhancementCostRatio, SalePriceRatio, GuaranteeThroughRarity,
        HighRaritySuccessPoints, SoulBinding, EndureMiss, SoulDevour, BaseSuccessRatio, LowRaritySuccessPoints,
        MiniGameChancePoints, PerfectRatio, FocusMode, Warmup, Flow, MaintainAwakening,
        SoulBlessing, SoulDowngradeReduction, SoulBond, SoulWarning, SoulEcho, SoulWraith, SoulWill, SoulFull
    }

    [Serializable]
    public sealed class TraitEffect
    {
        public TraitEffectKind Kind;
        public double Amount;
    }

    [Serializable]
    public sealed class TraitDefinition
    {
        public string Id;
        public string Name;
        public string Description;
        public string Category;
        public string IconAddress;
        public int DisplayOrder;
        public string PendingReason;
        public List<string> RankDescriptions = new();
        public int MaxRank;
        public int RequiredSpentPoints;
        public List<string> PrerequisiteIds = new();
        public List<TraitEffect> Effects = new();
    }

    public sealed class TraitCatalog
    {
        private readonly Dictionary<string, TraitDefinition> definitions = new(StringComparer.Ordinal);
        public IEnumerable<TraitDefinition> Definitions => definitions.Values;
        public long? ResetCostPerPoint { get; }

        public TraitCatalog(IEnumerable<TraitDefinition> entries, long? resetCostPerPoint)
        {
            if (resetCostPerPoint < 0)
                throw new ArgumentException("특성 초기화 단가는 음수일 수 없습니다.");
            ResetCostPerPoint = resetCostPerPoint;

            foreach (var entry in entries)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Category) ||
                    entry.MaxRank <= 0 || entry.RequiredSpentPoints < 0 || !definitions.TryAdd(entry.Id, entry))
                    throw new ArgumentException($"유효하지 않거나 중복된 특성 정의: {entry?.Id}");

                if ((entry.RankDescriptions?.Count > 0 && entry.RankDescriptions.Count != entry.MaxRank) ||
                    entry.PrerequisiteIds == null || entry.Effects == null ||
                    entry.Effects.Any(effect => effect == null || !Enum.IsDefined(typeof(TraitEffectKind), effect.Kind) ||
                        double.IsNaN(effect.Amount) || double.IsInfinity(effect.Amount) ||
                        (effect.Kind == TraitEffectKind.GuaranteeThroughRarity &&
                            (effect.Amount < 0 || effect.Amount > int.MaxValue || effect.Amount != Math.Truncate(effect.Amount)))))
                    throw new ArgumentException($"유효하지 않은 특성 효과 또는 선행 목록: {entry.Id}");
            }

            var visiting = new HashSet<string>(StringComparer.Ordinal);
            var visited = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in definitions.Keys)
                ValidatePrerequisites(id, visiting, visited);
        }

        public bool TryGet(string id, out TraitDefinition definition) => definitions.TryGetValue(id, out definition);

        private void ValidatePrerequisites(string id, HashSet<string> visiting, HashSet<string> visited)
        {
            if (id == null || !definitions.TryGetValue(id, out var definition))
                throw new ArgumentException($"존재하지 않는 선행 특성: {id}");
            if (visited.Contains(id))
                return;
            if (!visiting.Add(id))
                throw new ArgumentException($"특성 선행 조건이 순환합니다: {id}");

            foreach (string prerequisite in definition.PrerequisiteIds)
                ValidatePrerequisites(prerequisite, visiting, visited);
            visiting.Remove(id);
            visited.Add(id);
        }
    }
}
