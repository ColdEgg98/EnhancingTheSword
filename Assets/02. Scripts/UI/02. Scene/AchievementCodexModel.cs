using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

internal sealed class AchievementCodexModel
{
    internal sealed class Card
    {
        internal Achievement Definition;
        internal bool Completed;
        internal long UtcTicks;
        internal int TraitPoints;
        internal long? Progress;
        internal bool Secret => Definition == null;
        internal string Date => UtcTicks == 0 ? "달성 일시 미기록" :
            new DateTime(UtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy.MM.dd HH:mm", CultureInfo.InvariantCulture) + " 달성";
        internal float Fraction => Progress.HasValue ? (float)((double)Progress.Value / Definition.ConditionValue) : 0;
    }

    internal readonly List<Card> Completed = new();
    internal readonly List<Card> Incomplete = new();
    internal int Total => Completed.Count + Incomplete.Count;
    internal float Fraction => Total == 0 ? 0 : (float)Completed.Count / Total;
    internal bool AllCompleted => Total > 0 && Incomplete.Count == 0;

    internal static AchievementCodexModel Read(IEnumerable<Achievement> definitions, UserData data)
    {
        var model = new AchievementCodexModel();
        var achieved = new HashSet<string>(data.myAchievementRefs, StringComparer.Ordinal);
        var paid = new HashSet<string>(data.traitProgress?.paidAchievementIds ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        foreach (var definition in definitions.OrderBy(achievement => achievement.DesignOrder))
        {
            string id = definition.AchivementID;
            if (achieved.Contains(id))
            {
                data.achievementCompletions.TryGetValue(id, out var record);
                model.Completed.Add(new Card
                {
                    Definition = definition,
                    Completed = true,
                    UtcTicks = record?.utcTicks ?? 0,
                    TraitPoints = record?.awardedTraitPoints ?? (paid.Contains(id) ? definition.TraitPoints : 0)
                });
                continue;
            }
            if (definition.ConditionType == ConditionType.HiddenWeaponDiscovered)
            {
                model.Incomplete.Add(new Card());
                continue;
            }
            model.Incomplete.Add(new Card
            {
                Definition = definition,
                TraitPoints = definition.TraitPoints,
                Progress = ReadProgress(definition, data)
            });
        }
        var sorted = model.Completed.OrderByDescending(card => card.UtcTicks).ToArray();
        model.Completed.Clear();
        model.Completed.AddRange(sorted);
        return model;
    }

    private static long? ReadProgress(Achievement definition, UserData data)
    {
        if (definition.ConditionValue <= 1) return null;
        long? current = definition.ConditionType switch
        {
            ConditionType.ShotEnhance => data.enhanceCount,
            ConditionType.FailEnhance => data.failCount,
            ConditionType.TotalGold => data.totalGold,
            _ => null
        };
        return current.HasValue ? Math.Clamp(current.Value, 0, definition.ConditionValue) : null;
    }

    internal static string ConditionText(Achievement definition)
    {
        string target = Number(definition.ConditionValue);
        return definition.ConditionType switch
        {
            ConditionType.ShotEnhance when definition.ConditionValue == 1 => "첫 무기 강화 시도",
            ConditionType.ShotEnhance => $"무기 강화 {target}회 시도",
            ConditionType.FailEnhance when definition.ConditionValue == 1 => "첫 무기 파괴",
            ConditionType.FailEnhance => $"무기 {target}회 파괴",
            ConditionType.TotalGold => $"누적 골드 {target} 획득",
            ConditionType.GoldAmount => $"골드 {target} 이상 보유",
            ConditionType.Below => $"보유 골드 {target} 이하",
            _ => definition.Description
        };
    }

    internal static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
