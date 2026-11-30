using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

[Serializable]
public sealed class WeaponCodexSaveData
{
    public const int CurrentVersion = 1;
    [JsonProperty(Required = Required.Always)] public int schemaVersion = CurrentVersion;
    [JsonProperty(Required = Required.Always)] public int migrationVersion;
    [JsonProperty(Required = Required.Always)] public List<WeaponCodexRecord> registeredWeapons = new();
    [JsonProperty(Required = Required.Always)] public List<int> claimedMilestoneIds = new();
    [JsonProperty(Required = Required.Always)] public List<int> unseenWeaponIds = new();

    internal WeaponCodexSaveData Copy() => new()
    {
        schemaVersion = schemaVersion,
        migrationVersion = migrationVersion,
        registeredWeapons = registeredWeapons.Select(record => record.Copy()).ToList(),
        claimedMilestoneIds = new List<int>(claimedMilestoneIds),
        unseenWeaponIds = new List<int>(unseenWeaponIds)
    };

    internal static WeaponCodexSaveData Read(JToken token)
    {
        if (token == null || token.Type == JTokenType.Null) return null;
        if (token is not JObject data || data["schemaVersion"]?.Type != JTokenType.Integer ||
            data["migrationVersion"]?.Type != JTokenType.Integer)
            throw new JsonSerializationException("무기 도감 저장 형식이 유효하지 않습니다.");
        long schema = (long)data["schemaVersion"], migration = (long)data["migrationVersion"];
        if (schema > CurrentVersion || migration > CurrentVersion)
            throw new UnsupportedWeaponCodexSaveException();
        if (schema != CurrentVersion || migration < 0)
            throw new JsonSerializationException("무기 도감 저장 버전이 유효하지 않습니다.");

        if (data["registeredWeapons"] is not JArray records ||
            data["claimedMilestoneIds"] is not JArray claimed || data["unseenWeaponIds"] is not JArray unseen ||
            claimed.Concat(unseen).Any(id => id.Type != JTokenType.Integer))
            throw new JsonSerializationException("무기 도감 저장 목록이 유효하지 않습니다.");
        foreach (var record in records)
        {
            if (record is not JObject item || new[] { "weaponId", "attemptCount", "successCount", "keepCount", "downgradeCount", "destroyCount" }
                    .Any(key => item[key]?.Type != JTokenType.Integer) ||
                item["firstAcquiredAtUtc"]?.Type is not (JTokenType.Integer or JTokenType.Null))
                throw new JsonSerializationException("무기 도감 등록 레코드 형식이 유효하지 않습니다.");
        }

        var saved = data.ToObject<WeaponCodexSaveData>();
        var ids = new HashSet<int>();
        foreach (var record in saved.registeredWeapons)
        {
            if (record.weaponId <= 0 || !ids.Add(record.weaponId) ||
                record.firstAcquiredAtUtc is < 0 or > 253402300799999L || record.attemptCount < 0 ||
                record.successCount < 0 || record.keepCount < 0 || record.downgradeCount < 0 || record.destroyCount < 0 ||
                record.attemptCount != checked(record.successCount + record.keepCount + record.downgradeCount + record.destroyCount))
                throw new JsonSerializationException("무기 도감 등록 ID 또는 통계가 유효하지 않습니다.");
        }
        if (saved.claimedMilestoneIds.Any(id => id <= 0) ||
            saved.claimedMilestoneIds.Distinct().Count() != saved.claimedMilestoneIds.Count ||
            saved.unseenWeaponIds.Any(id => !ids.Contains(id)) ||
            saved.unseenWeaponIds.Distinct().Count() != saved.unseenWeaponIds.Count)
            throw new JsonSerializationException("무기 도감 수령 또는 알림 기록이 유효하지 않습니다.");
        return saved;
    }
}

[Serializable]
public sealed class WeaponCodexRecord
{
    public int weaponId;
    public long? firstAcquiredAtUtc;
    public long attemptCount, successCount, keepCount, downgradeCount, destroyCount;

    internal WeaponCodexRecord Copy() => (WeaponCodexRecord)MemberwiseClone();
}

internal sealed class UnsupportedWeaponCodexSaveException : JsonSerializationException
{
    internal UnsupportedWeaponCodexSaveException() : base("이 버전에서 더 최신 무기 도감 저장을 열 수 없습니다.") { }
}
