using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Cysharp.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UniRx;
using UnityEngine;

public class SaveDataManager
{
    private const int SlotCount = 3;
    private readonly string directory;
    private readonly Action<string, string> writeSnapshot;
    private readonly Dictionary<int, (string Candidate, string Previous, bool HadPrimary)> uncertain = new();
    private bool writingInBackground;
    public WrapperForPreviewData wrapperPreviewData;

    public SaveDataManager() : this(DefaultDirectory(), WriteAtomically) { }

    internal SaveDataManager(string directory, Action<string, string> writeSnapshot)
    {
        this.directory = directory;
        this.writeSnapshot = writeSnapshot;
    }

    private static string DefaultDirectory()
    {
#if UNITY_EDITOR
        return Directory.GetParent(Application.dataPath).FullName;
#else
        return Application.persistentDataPath;
#endif
    }

    public void Init()
    {
        WrapperForPreviewData previews = ReadIndex();
        for (int index = 0; index < SlotCount; index++)
        {
            try
            {
                var slot = ReadSlot(index);
                if (slot != null)
                    previews.slots[index] = slot.previewData;
            }
            catch (Exception error) when (IsSaveError(error))
            {
                Debug.LogError($"슬롯 {index} 미리보기 복구 실패: {error.Message}");
            }
        }
        wrapperPreviewData = previews;
    }

    public void StartSave()
    {
        var game = GameManager.Instance;
        if (game.traitService != null)
        {
            game.traitService.SaveCurrentGame();
            return;
        }

        TrySave(game.currentData.traitProgress, game.gold.Value);
    }

    public void StartSave(int index)
    {
        GameManager.Instance.activeSaveSlotNum = index;
        StartSave();
    }

    internal bool TrySave(TraitSaveData traitData, long gold, List<Weapon> inventory = null, Traits.SoulWeaponState soul = null, string selectedId = null, bool overrideSelection = false, Traits.TraitRuntimeState runtime = null, WeaponCodexSaveData codex = null)
    {
        if (writingInBackground) return false;
        return SaveSnapshot(traitData, gold, inventory, soul, selectedId, overrideSelection, runtime, codex, false).GetAwaiter().GetResult();
    }

    internal async UniTask<bool> TrySaveBeforeMiniGame(TraitSaveData traitData, long gold)
    {
        if (writingInBackground) return false;
        writingInBackground = true;
        try { return await SaveSnapshot(traitData, gold, null, null, null, false, null, null, true); }
        finally { writingInBackground = false; }
    }

    private async UniTask<bool> SaveSnapshot(TraitSaveData traitData, long gold, List<Weapon> inventory,
        Traits.SoulWeaponState soul, string selectedId, bool overrideSelection, Traits.TraitRuntimeState runtime,
        WeaponCodexSaveData codex, bool background)
    {
        var game = GameManager.Instance;
        var current = game.currentData;
        int index = game.activeSaveSlotNum;
        if (uncertain.ContainsKey(index)) return false;
        string path = SlotPath(index);
        bool hadPrimary = File.Exists(path);
        var preview = new PreviewData
        {
            isUsed = current.previewData.isUsed,
            slotNumber = current.previewData.slotNumber,
            goldRef = gold,
            achivementCount = current.myAchievementRefs.Count,
            time = DateTime.Now.ToString("yyyy.MM.dd\ntt hh시 mm분")
        };

        var weapons = inventory ?? current.myWeapons.ToList();
        var snapshot = new UserData
        {
            previewData = preview,
            expedition = current.expedition,
            guild = current.guild,
            chanceBonus = current.chanceBonus,
            addtionalGold = current.addtionalGold,
            enhanceGold = current.enhanceGold,
            totalGold = current.totalGold,
            enhanceCount = current.enhanceCount,
            failCount = current.failCount,
            myWeaponRefs = weapons.Select(weapon => weapon.Index).ToList(),
            ownedWeapons = weapons.Select(weapon => new OwnedWeaponRecord
            {
                id = weapon.InstanceId, index = weapon.Index, protectedFromDestruction = weapon.IsAntiDestruction
            }).ToList(),
            soulWeapon = soul ?? current.soulWeapon,
            traitRuntime = runtime ?? current.traitRuntime,
            pendingEnhancement = current.pendingEnhancement,
            selectedWeaponId = overrideSelection ? selectedId : game.currentWeapon.Value?.InstanceId,
            materialRefs = current.materials.Select(item => item.AddressID).ToList(),
            myAchievementRefs = current.myAchievementRefs.ToList(),
            achievementCompletions = current.achievementCompletions,
            shippingSlotRef = game.shippingSlot.Value,
            shopData = current.shopData,
            traitProgress = traitData,
            weaponCodex = codex ?? current.weaponCodex,
            commitId = Guid.NewGuid().ToString("N"),
            achievementHistoryIncomplete = current.achievementHistoryIncomplete || !current.achievementHistoryKnown
        };

        try
        {
            string json = JsonConvert.SerializeObject(snapshot, Formatting.Indented);
            if (background) await WriteInBackground(path, json);
            else writeSnapshot(path, json);
        }
        catch (Exception error) when (IsSaveError(error))
        {
            var outcome = InspectCommit(path, snapshot.commitId, current.commitId, hadPrimary);
            if (outcome != CommitOutcome.Committed)
            {
                if (outcome == CommitOutcome.Unknown)
                    uncertain[index] = (snapshot.commitId, current.commitId, hadPrimary);
                Debug.LogError($"슬롯 {index} 저장 실패: {error.Message}");
                return false;
            }
            Debug.LogWarning($"슬롯 {index} 저장 예외 후 본문 커밋을 확인했습니다: {error.Message}");
        }

        current.previewData = preview;
        current.myWeaponRefs = snapshot.myWeaponRefs;
        current.ownedWeapons = snapshot.ownedWeapons;
        current.selectedWeaponId = snapshot.selectedWeaponId;
        current.soulWeapon = snapshot.soulWeapon;
        current.traitRuntime = snapshot.traitRuntime;
        current.materialRefs = snapshot.materialRefs;
        current.traitProgress = traitData;
        current.weaponCodex = snapshot.weaponCodex;
        current.commitId = snapshot.commitId;
        wrapperPreviewData ??= ReadIndex();
        wrapperPreviewData.slots[index] = preview;
        try
        {
            string indexJson = JsonUtility.ToJson(wrapperPreviewData, true);
            if (background) await WriteInBackground(GetIndexPath(), indexJson);
            else writeSnapshot(GetIndexPath(), indexJson);
        }
        catch (Exception error) when (IsSaveError(error))
        {
            Debug.LogWarning($"슬롯 본문은 저장되었습니다. 미리보기 갱신 실패: {error.Message}");
        }
        return true;
    }

    private async UniTask WriteInBackground(string path, string json)
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        writeSnapshot(path, json);
        await UniTask.CompletedTask;
#else
        await UniTask.SwitchToThreadPool();
        try { writeSnapshot(path, json); }
        finally { await UniTask.SwitchToMainThread(); }
#endif
    }

    internal bool IsCommitUncertain(int slot) => uncertain.ContainsKey(slot);

    private enum CommitOutcome { NotCommitted, Committed, Unknown }

    private static CommitOutcome InspectCommit(string path, string candidate, string previous, bool hadPrimary)
    {
        try
        {
            string saved = ReadSlotFile(path).commitId;
            if (saved == candidate) return CommitOutcome.Committed;
            return saved == previous ? CommitOutcome.NotCommitted : CommitOutcome.Unknown;
        }
        catch (FileNotFoundException) when (!hadPrimary && previous == null) { return CommitOutcome.NotCommitted; }
        catch (Exception error) when (IsSaveError(error)) { return CommitOutcome.Unknown; }
    }

    internal static void WriteAtomically(string path, string json)
    {
        string temporary = path + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                using var writer = new StreamWriter(stream);
                writer.Write(json);
                writer.Flush();
                stream.Flush(true);
            }
            // Validate bytes read from disk before publishing the snapshot.
            JObject.Parse(File.ReadAllText(temporary));
            if (File.Exists(path))
                File.Replace(temporary, path, path + ".bak");
            else
                File.Move(temporary, path);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public bool StartLoad(int index)
    {
        if (writingInBackground) return false;
        var game = GameManager.Instance;
        UserData data;
        try
        {
            if (uncertain.TryGetValue(index, out var commit) &&
                InspectCommit(SlotPath(index), commit.Candidate, commit.Previous, commit.HadPrimary) == CommitOutcome.Unknown)
                throw new IOException("이전 슬롯 커밋을 확인할 수 없습니다.");
            data = ReadSlot(index);
            if (data == null)
            {
                var preview = PreviewDataLoad(index);
                data = new UserData(preview) { achievementHistoryKnown = !preview.isUsed };
            }

            data.myWeapons = ResolveWeaponReferences(data, game.allOfWeaponDictionary);
            data.materials = ResolveMaterialReferences(data);
        }
        catch (Exception error) when (IsSaveError(error))
        {
            Debug.LogError($"슬롯 {index}을 불러올 수 없습니다. 저장 원본을 보존합니다: {error.Message}");
            return false;
        }

        game.activeSaveSlotNum = index;
        uncertain.Remove(index);
        game.currentData = data;
        data.expedition?.Settle(DateTime.UtcNow.Ticks);
        game.gold.Value = data.previewData.goldRef;
        game.shippingSlot.Value = data.shippingSlotRef;
        if (game.currentWeapon != null)
        {
            var selected = data.ownedWeapons == null ? data.myWeapons.FirstOrDefault() :
                data.myWeapons.FirstOrDefault(w => w.InstanceId == data.selectedWeaponId);
            if (selected != null && data.soulWeapon?.waiting == true && data.soulWeapon.IsBound(selected.InstanceId))
                selected = null;
            game.selectWeaponIndex.Value = selected == null ? -2 : data.myWeapons.IndexOf(selected);
            game.currentWeapon.Value = selected;
        }
        game.traitService?.Load(data);
        game.weaponCodex?.Load(data);
        return true;
    }

    public PreviewData PreviewDataLoad(int index) =>
        (wrapperPreviewData ?? ReadIndex()).slots[index];

    private WrapperForPreviewData ReadIndex()
    {
        WrapperForPreviewData source = null;
        try
        {
            if (File.Exists(GetIndexPath()))
                source = JsonUtility.FromJson<WrapperForPreviewData>(File.ReadAllText(GetIndexPath()));
        }
        catch (Exception error) when (IsSaveError(error))
        {
            Debug.LogWarning($"슬롯 미리보기를 읽을 수 없습니다: {error.Message}");
        }
        return new WrapperForPreviewData
        {
            slots = Enumerable.Range(0, SlotCount)
                .Select(index => source?.slots != null && index < source.slots.Length
                    ? source.slots[index] ?? new PreviewData() : new PreviewData()).ToArray()
        };
    }

    private UserData ReadSlot(int index)
    {
        string path = SlotPath(index);
        string backup = path + ".bak";
        if (File.Exists(path))
        {
            try { return ReadSlotFile(path); }
            catch (Exception error) when (error is not UnsupportedWeaponCodexSaveException && IsSaveError(error) && File.Exists(backup))
            {
                Debug.LogWarning($"슬롯 {index} 본문에 오류가 있어 백업을 복구합니다: {error.Message}");
            }
        }
        if (!File.Exists(backup))
            return null;

        string json = File.ReadAllText(backup);
        var data = ParseSlot(json);
        // Keep the known-good backup. Restore the primary before accepting another save.
        string recovery = path + ".recover";
        using (var stream = new FileStream(recovery, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            using var writer = new StreamWriter(stream);
            writer.Write(json);
            writer.Flush();
            stream.Flush(true);
        }
        if (File.Exists(path))
            File.Replace(recovery, path, path + ".corrupt-" + Guid.NewGuid().ToString("N"));
        else
            File.Move(recovery, path);
        return data;
    }

    private static UserData ReadSlotFile(string path) => ParseSlot(File.ReadAllText(path));

    private static UserData ParseSlot(string json)
    {
        var document = JObject.Parse(json, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (document["previewData"] is not JObject)
            throw new JsonSerializationException("슬롯 미리보기 필드가 없습니다.");
        var codex = WeaponCodexSaveData.Read(document["weaponCodex"]);
        var data = JsonUtility.FromJson<UserData>(json);
        data.weaponCodex = codex;
        // JsonUtility cannot restore jagged waves, dictionaries or private HP setters.
        data.guild = document["guild"]?.ToObject<Expedition.GuildState>() ?? new Expedition.GuildState();
        data.expedition = document["expedition"]?.ToObject<Expedition.ExpeditionRun>();
        data.guild.Validate(data.expedition);
        var commit = document["commitId"];
        if (commit != null && commit.Type != JTokenType.Null &&
            (commit.Type != JTokenType.String || !Guid.TryParseExact((string)commit, "N", out _)))
            throw new JsonSerializationException("슬롯 커밋 ID가 유효하지 않습니다.");
        data.commitId = (string)commit;
        if (document.TryGetValue("ownedWeapons", out var owned) && owned.Type != JTokenType.Null &&
            (owned is not JArray entries || entries.Any(entry => entry is not JObject ||
                entry["id"]?.Type != JTokenType.String || entry["index"]?.Type != JTokenType.Integer ||
                entry["protectedFromDestruction"]?.Type != JTokenType.Boolean)))
            throw new JsonSerializationException("소유 무기 레코드 형식이 잘못되었습니다.");
        // JsonUtility reads explicit JSON null strings as empty strings.
        data.selectedWeaponId = (string)document["selectedWeaponId"];
        var soul = document["soulWeapon"];
        if (soul == null || soul.Type == JTokenType.Null)
            data.soulWeapon = null;
        else if (soul is JObject soulRecord && data.soulWeapon != null)
            data.soulWeapon.weaponId = (string)soulRecord["weaponId"];
        else
            throw new JsonSerializationException("영혼 귀속 레코드 형식이 잘못되었습니다.");

        var attempt = document["pendingEnhancement"];
        if (attempt == null || attempt.Type == JTokenType.Null)
            data.pendingEnhancement = null;
        else if (attempt is not JObject || attempt["weaponId"]?.Type != JTokenType.String ||
            attempt["startedAt"]?.Type != JTokenType.Integer || attempt["cost"]?.Type != JTokenType.Integer ||
            attempt["seed"]?.Type != JTokenType.Integer || attempt["hasGrade"]?.Type != JTokenType.Boolean ||
            attempt["grade"]?.Type != JTokenType.Integer || data.pendingEnhancement.cost < 1 ||
            data.pendingEnhancement.startedAt < 0 || data.pendingEnhancement.startedAt > long.MaxValue - 5000 || !Enum.IsDefined(typeof(MiniGameGrade), data.pendingEnhancement.grade))
            throw new JsonSerializationException("진행 중 강화 기록 형식이 잘못되었습니다.");
        if (document["traitRuntime"] != null && document["traitRuntime"].Type != JTokenType.Null &&
            document["traitRuntime"] is not JObject)
            throw new JsonSerializationException("특성 발동 레코드 형식이 잘못되었습니다.");
        if (document["traitRuntime"] is JObject runtime)
        {
            data.traitRuntime.targetId = (string)runtime["targetId"];
            foreach (string key in new[] { "warmUntil", "warmReadyAt", "flow", "maintains", "echoes" })
                if (runtime[key]?.Type != JTokenType.Integer || (long)runtime[key] < 0)
                    throw new JsonSerializationException("특성 발동 상태가 유효하지 않습니다.");
            if ((int)runtime["echoes"] > 3 || runtime["awakened"]?.Type != JTokenType.Boolean)
                throw new JsonSerializationException("특성 중첩 또는 각성 기록이 유효하지 않습니다.");
        }
        else
            data.traitRuntime = null;
        if (owned == null || owned.Type == JTokenType.Null) data.ownedWeapons = null;
        var history = document["myAchievementRefs"] as JArray;
        data.achievementHistoryKnown = !data.achievementHistoryIncomplete && history != null && history.All(id =>
            id.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)id));
        data.myAchievementRefs ??= new List<string>();
        data.achievementCompletions = ReadAchievementCompletions(document["achievementCompletions"], data.myAchievementRefs);
        data.myWeaponRefs ??= new List<int>();
        data.materialRefs ??= new List<string>();
        data.shopData ??= new ShopSaveData();
        // A null or omitted trait record is the legacy format.
        var traitToken = document["traitProgress"];
        if (traitToken != null && traitToken.Type != JTokenType.Null)
        {
            data.traitDataMalformed = traitToken is not JObject traits ||
                traits["earned"]?.Type != JTokenType.Integer ||
                traits["ranks"] is not JArray ranks || ranks.Any(rank => rank is not JObject ||
                    rank["id"]?.Type != JTokenType.String || rank["rank"]?.Type != JTokenType.Integer) ||
                traits["paidAchievementIds"] is not JArray paid || paid.Any(id => id.Type != JTokenType.String);
        }
        return data;
    }

    private static Dictionary<string, AchievementCompletion> ReadAchievementCompletions(JToken token, List<string> achieved)
    {
        var records = new Dictionary<string, AchievementCompletion>(StringComparer.Ordinal);
        if (token is not JObject entries) return records;
        foreach (string id in achieved)
        {
            if (string.IsNullOrEmpty(id) || entries[id] is not JObject entry ||
                entry["utcTicks"]?.Type != JTokenType.Integer ||
                !long.TryParse(entry["utcTicks"].ToString(), out long ticks) ||
                ticks <= 0 || ticks > DateTime.MaxValue.Ticks ||
                entry["awardedTraitPoints"]?.Type != JTokenType.Integer ||
                !int.TryParse(entry["awardedTraitPoints"].ToString(), out int points) || points < 0)
                continue;
            records[id] = new AchievementCompletion { utcTicks = ticks, awardedTraitPoints = points };
        }
        return records;
    }

    private static bool IsSaveError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or ArgumentException or OverflowException or
        PlatformNotSupportedException or System.Security.SecurityException;

    private static List<MaterialItem> ResolveMaterialReferences(UserData data)
    {
        var list = new List<MaterialItem>();
        foreach (string id in data.materialRefs)
        {
            if (GameManager.Instance.allOfItemsDictionary[id] is MaterialItem item)
                list.Add(item);
            else
                Debug.LogError($"로딩중 확인되지 않는 레퍼런스 : {id}");
        }
        return list;
    }

    private static ReactiveCollection<Weapon> ResolveWeaponReferences(UserData data, IReadOnlyDictionary<int, Weapon> definitions)
    {
        var list = new ReactiveCollection<Weapon>();
        if (data.ownedWeapons == null)
        {
            if (data.pendingEnhancement != null || data.soulWeapon?.weaponId != null)
                throw new JsonSerializationException("무기 식별 정보 없는 슬롯에 귀속 또는 진행 중 강화 기록이 있습니다.");
            foreach (int index in data.myWeaponRefs)
            {
                if (!definitions.TryGetValue(index, out var definition))
                    throw new JsonSerializationException($"무기 정의가 없습니다: {index}");
                list.Add(definition.CreateOwned());
            }
            return list;
        }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var record in data.ownedWeapons)
        {
            if (record == null || string.IsNullOrWhiteSpace(record.id) || !ids.Add(record.id) ||
                !definitions.TryGetValue(record.index, out var definition))
                throw new JsonSerializationException("소유 무기 레코드를 복원할 수 없습니다.");
            var weapon = definition.CreateOwned(record.id);
            weapon.IsAntiDestruction = record.protectedFromDestruction;
            list.Add(weapon);
        }
        if (data.pendingEnhancement != null && (!ids.Contains(data.pendingEnhancement.weaponId) ||
            data.selectedWeaponId != data.pendingEnhancement.weaponId))
            throw new JsonSerializationException("진행 중 강화 대상과 슬롯의 무기 기록이 다릅니다.");
        if (data.traitRuntime?.targetId != null && !ids.Contains(data.traitRuntime.targetId))
            throw new JsonSerializationException("대상 무기 기록이 인벤토리와 일치하지 않습니다.");
        var soul = data.soulWeapon;
        if (soul != null && (soul.units < 0 || soul.revivals < 0 || soul.protection < 0 ||
            (soul.weaponId == null ? soul.waiting || soul.units != 0 || soul.revivals != 0 || soul.protection != 0 :
            list.Count == 0 || list[0].InstanceId != soul.weaponId ||
            soul.units >= Traits.SoulWeaponState.RequiredUnits((int)list[0].Rarity) ||
            (!soul.waiting && soul.units != 0))))
            throw new JsonSerializationException("영혼 귀속 기록이 인벤토리와 일치하지 않습니다.");
        return list;
    }

    private string SlotPath(int index) => Path.Combine(directory, $"User Data{index}.json");
    public string GetPath() => SlotPath(GameManager.Instance.activeSaveSlotNum);
    public string GetIndexPath() => Path.Combine(directory, "MetaData.json");
}
