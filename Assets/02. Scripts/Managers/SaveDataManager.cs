using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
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

    internal bool TrySave(TraitSaveData traitData, long gold)
    {
        var game = GameManager.Instance;
        var current = game.currentData;
        int index = game.activeSaveSlotNum;
        string path = SlotPath(index);
        var preview = new PreviewData
        {
            isUsed = current.previewData.isUsed,
            slotNumber = current.previewData.slotNumber,
            goldRef = gold,
            achivementCount = current.myAchievementRefs.Count,
            time = DateTime.Now.ToString("yyyy.MM.dd\ntt hh시 mm분")
        };

        var snapshot = new UserData
        {
            previewData = preview,
            chanceBonus = current.chanceBonus,
            addtionalGold = current.addtionalGold,
            enhanceGold = current.enhanceGold,
            totalGold = current.totalGold,
            enhanceCount = current.enhanceCount,
            failCount = current.failCount,
            myWeaponRefs = current.myWeapons.Select(weapon => weapon.Index).ToList(),
            materialRefs = current.materials.Select(item => item.AddressID).ToList(),
            myAchievementRefs = current.myAchievementRefs.ToList(),
            shippingSlotRef = game.shippingSlot.Value,
            shopData = current.shopData,
            traitProgress = traitData,
            achievementHistoryIncomplete = current.achievementHistoryIncomplete || !current.achievementHistoryKnown
        };

        try
        {
            string json = JsonConvert.SerializeObject(snapshot, Formatting.Indented);
            writeSnapshot(path, json);
        }
        catch (Exception error) when (IsSaveError(error))
        {
            Debug.LogError($"슬롯 {index} 저장 실패: {error.Message}");
            return false;
        }

        current.previewData = preview;
        current.myWeaponRefs = snapshot.myWeaponRefs;
        current.materialRefs = snapshot.materialRefs;
        current.traitProgress = traitData;
        wrapperPreviewData ??= ReadIndex();
        wrapperPreviewData.slots[index] = preview;
        try
        {
            writeSnapshot(GetIndexPath(), JsonUtility.ToJson(wrapperPreviewData, true));
        }
        catch (Exception error) when (IsSaveError(error))
        {
            Debug.LogWarning($"슬롯 본문은 저장되었습니다. 미리보기 갱신 실패: {error.Message}");
        }
        return true;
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
        var game = GameManager.Instance;
        UserData data;
        try
        {
            data = ReadSlot(index);
            if (data == null)
            {
                var preview = PreviewDataLoad(index);
                data = new UserData(preview) { achievementHistoryKnown = !preview.isUsed };
            }

            data.myWeapons = ResolveWeaponReferences(data);
            data.materials = ResolveMaterialReferences(data);
        }
        catch (Exception error) when (IsSaveError(error))
        {
            Debug.LogError($"슬롯 {index}을 불러올 수 없습니다. 저장 원본을 보존합니다: {error.Message}");
            return false;
        }

        game.activeSaveSlotNum = index;
        game.currentData = data;
        game.gold.Value = data.previewData.goldRef;
        game.traitService?.Load(data);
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
            catch (Exception error) when (IsSaveError(error) && File.Exists(backup))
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
            File.Replace(recovery, path, null);
        else
            File.Move(recovery, path);
        return data;
    }

    private static UserData ReadSlotFile(string path) => ParseSlot(File.ReadAllText(path));

    private static UserData ParseSlot(string json)
    {
        var document = JObject.Parse(json);
        if (document["previewData"] is not JObject)
            throw new JsonSerializationException("슬롯 미리보기 필드가 없습니다.");
        var data = JsonUtility.FromJson<UserData>(json);
        var history = document["myAchievementRefs"] as JArray;
        data.achievementHistoryKnown = !data.achievementHistoryIncomplete && history != null && history.All(id =>
            id.Type == JTokenType.String && !string.IsNullOrWhiteSpace((string)id));
        data.myAchievementRefs ??= new List<string>();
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

    private static bool IsSaveError(Exception error) =>
        error is IOException or UnauthorizedAccessException or JsonException or ArgumentException or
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

    private static ReactiveCollection<Weapon> ResolveWeaponReferences(UserData data)
    {
        var list = new ReactiveCollection<Weapon>();
        foreach (int id in data.myWeaponRefs)
        {
            if (GameManager.Instance.allOfWeaponDictionary.TryGetValue(id, out var weapon))
                list.Add(weapon);
            else
                Debug.LogError($"로딩중 확인되지 않는 레퍼런스 : {id}");
        }
        return list;
    }

    private string SlotPath(int index) => Path.Combine(directory, $"User Data{index}.json");
    public string GetPath() => SlotPath(GameManager.Instance.activeSaveSlotNum);
    public string GetIndexPath() => Path.Combine(directory, "MetaData.json");
}
