using System;
using System.Collections.Generic;
using System.Linq;

internal enum CodexEnhancementResult { Success, Keep, Downgrade, Destroy }
internal enum CodexDiscoveryFilter { All, Found, Unfound }
internal enum CodexSort { NumberAscending, NumberDescending, RarityAscending, RarityDescending }

internal static class WeaponCodexProgress
{
    internal static bool Register(WeaponCodexSaveData data, int id, long? utc)
    {
        if (Find(data, id) != null) return false;
        data.registeredWeapons.Add(new WeaponCodexRecord { weaponId = id, firstAcquiredAtUtc = utc });
        if (utc.HasValue) data.unseenWeaponIds.Add(id);
        return true;
    }

    internal static WeaponCodexRecord Find(WeaponCodexSaveData data, int id) =>
        data?.registeredWeapons.Find(record => record.weaponId == id);

    internal static void Record(WeaponCodexRecord record, CodexEnhancementResult result)
    {
        if (record == null || record.attemptCount == long.MaxValue) return;
        record.attemptCount++;
        switch (result)
        {
            case CodexEnhancementResult.Success: record.successCount++; break;
            case CodexEnhancementResult.Keep: record.keepCount++; break;
            case CodexEnhancementResult.Downgrade: record.downgradeCount++; break;
            case CodexEnhancementResult.Destroy: record.destroyCount++; break;
        }
    }

    internal static IReadOnlyList<WeaponCodexCatalog.Entry> PublicEntries(WeaponCodexCatalog catalog, WeaponCodexSaveData data) =>
        catalog.Ordered.Where(entry => !entry.Hidden || Find(data, entry.Id) != null).ToArray();

    internal static IReadOnlyList<WeaponCodexCatalog.Entry> Filter(IReadOnlyList<WeaponCodexCatalog.Entry> entries,
        WeaponCodexSaveData data, CodexDiscoveryFilter discovery, CodexRarity? rarity, CodexSort sort)
    {
        var filtered = entries.Where(entry => (!rarity.HasValue || entry.Rarity == rarity) &&
            (discovery == CodexDiscoveryFilter.All || (Find(data, entry.Id) != null) == (discovery == CodexDiscoveryFilter.Found)));
        return (sort switch
        {
            CodexSort.NumberDescending => filtered.OrderByDescending(entry => entry.Number),
            CodexSort.RarityAscending => filtered.OrderBy(entry => entry.Rarity).ThenBy(entry => entry.Number),
            CodexSort.RarityDescending => filtered.OrderByDescending(entry => entry.Rarity).ThenBy(entry => entry.Number),
            _ => filtered.OrderBy(entry => entry.Number)
        }).ToArray();
    }

    internal static WeaponCodexCatalog.Entry Neighbor(IReadOnlyList<WeaponCodexCatalog.Entry> entries,
        WeaponCodexSaveData data, int currentId, int direction)
    {
        for (int index = 0; index < entries.Count; index++)
        {
            if (entries[index].Id != currentId) continue;
            int target = index + direction;
            return target >= 0 && target < entries.Count && Find(data, entries[target].Id) != null ? entries[target] : null;
        }
        return null;
    }

    internal static int Score(WeaponCodexCatalog catalog, WeaponCollectionConfig config, WeaponCodexSaveData data)
    {
        if (data == null) return 0;
        return data.registeredWeapons.Select(record => catalog.Find(record.weaponId))
            .Where(entry => entry != null && !entry.Hidden).Sum(entry => config.Score(entry.Rarity));
    }

    internal static (WeaponCollectionConfig.Milestone Target, int Progress, int Gap, int Points, int[] Ids) Rewards(
        WeaponCollectionConfig config, WeaponCodexSaveData data, int score)
    {
        WeaponCollectionConfig.Milestone target = null;
        int previous = 0, baseline = 0;
        var pending = new List<int>();
        int points = 0;
        foreach (var milestone in config.Milestones)
        {
            if (data?.claimedMilestoneIds.Contains(milestone.Id) != true)
            {
                if (target == null)
                {
                    target = milestone;
                    baseline = previous;
                }
                if (score >= milestone.RequiredScore)
                {
                    pending.Add(milestone.Id);
                    points += milestone.TraitPoints;
                }
            }
            previous = milestone.RequiredScore;
        }
        int gap = target == null ? 0 : target.RequiredScore - baseline;
        return (target, Math.Clamp(score - baseline, 0, gap), gap, points, pending.ToArray());
    }
}
