using UnityEngine;
using UnityEngine.UI;
using System.Diagnostics;
using System.Collections.Generic;
using Debug = UnityEngine.Debug;
using DG.Tweening;
using UnityEngine.SceneManagement;
using System;
using Newtonsoft.Json;
using Cysharp.Threading.Tasks;
using System.Collections.Specialized;
using System.Linq;
using Traits;

public class LoadingHandler : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] Slider slider;

    public Dictionary<int, Weapon> allOfWeaponDictionary = new();
    public Dictionary<string, Achievement> allOfAchivementDictionary = new();
    public OrderedDictionary allOfItemsDictionary = new();
    public Dictionary<ConditionType, List<Achievement>> AchieveByCondition = new();

    private string weaponXlsxFileName;
    private string achivementXlsxFileName;
    private string itemXlsxFileName;

    private int totalTasks;
    private int completedTasks;
    private TraitCatalog traitCatalog;
    private WeaponCodexCatalog weaponCodexCatalog;

    private sealed class TraitCatalogData
    {
        public List<TraitDefinition> items;
        public long? resetCostPerPoint;
    }

    void Awake()
    {
        weaponXlsxFileName = "WeaponsData";
        achivementXlsxFileName = "AchivementsData";
        itemXlsxFileName = "ItemData";
        slider.value = 0;
        totalTasks = 0;
        completedTasks = 0;
    }

    void Start()
    {
        // Init
        GameManager.Instance.saveDataManager.Init();
        GameManager.Instance.soundManager.Init();

        SaveEssentialDictionarys().Forget();
    }

    public async UniTask SaveEssentialDictionarys()
    {
        // 시간 측정 시작
        Stopwatch sw = Stopwatch.StartNew();

        // 추가시 변경 해줄것
        totalTasks = 4;

        // 1. 데이터들 로드
        List<UniTask> tasks = new List<UniTask>
        {
            ProcessTasks($"Data/{weaponXlsxFileName}", LoadWeapons),
            ProcessTasks($"Data/{achivementXlsxFileName}", LoadAchievements),
            ProcessTasks($"Data/{itemXlsxFileName}", Loaditems),
            ProcessTasks("Data/TraitCatalog", LoadTraits)
        };

        await UniTask.WhenAll(tasks.ToArray());

        // 2. GameaManager 인스턴스에 복사
        SetGameManagerDatas();

        // 스탑워치 종료
        sw.Stop();
        Debug.Log($"⏱️ [SaveEssentialDictionarys] 로드 시간 : {sw.ElapsedMilliseconds}ms, ({sw.Elapsed.TotalSeconds}초)");

        // 씬 로드
        SceneManager.LoadScene(1);
    }

    private UniTask ProcessTasks(string path, Action<string> parseAction)
    {
        // Resources에서 텍스트 파일 로드
        TextAsset jsonFile = Resources.Load<TextAsset>(path);
        if (!jsonFile)
        {
            Debug.LogError($"❌ [LoadingHandler] : 파일을 찾을 수 없습니다 → {path}");
            return UniTask.CompletedTask;
        }

        // 파싱
        parseAction(jsonFile.text);

        // UI
        completedTasks++;
        float progress = (float)completedTasks / totalTasks;

        // 슬라이더 애니메이션
        SliderAnimation(progress).Forget();

        Debug.Log($"🔨 작업 완료 : ({completedTasks}/{totalTasks})");
        return UniTask.CompletedTask;
    }

    private async UniTask SliderAnimation(float progress)
    {
        Sequence seq = DOTween.Sequence();
        _ = seq.Append(slider.DOValue(progress, 0.05f));
        await seq.AsyncWaitForCompletion();
    }

    private void LoadWeapons(string json)
    {
        // Wrapper를 통해 리스트 복원
        var wrapper = JsonConvert.DeserializeObject<DataWrapper<Weapon>>(json);
        try { weaponCodexCatalog = new WeaponCodexCatalog(wrapper.items); }
        catch (ArgumentException error) { Debug.LogError($"무기 도감 카탈로그 로드 실패: {error.Message}"); }
        foreach (var w in wrapper.items)
        {
            if (!allOfWeaponDictionary.ContainsKey(w.Index))
                allOfWeaponDictionary.Add(w.Index, w);
        }
        Debug.Log($"⚔️ 무기 로드 완료: {wrapper.items.Count}개");
    }

    private void LoadAchievements(string json)
    {
        var wrapper = JsonConvert.DeserializeObject<DataWrapper<Achievement>>(json);
        for (int i = 0; i < wrapper.items.Count; i++)
        {
            var a = wrapper.items[i];
            if (string.IsNullOrWhiteSpace(a?.AchivementID))
            {
                Debug.LogWarning($"업적 데이터 {i + 1}번째 항목을 건너뜁니다. AchivementID가 비어 있습니다.");
                continue;
            }

            if (a.TraitPoints < 0)
                Debug.LogError($"음수 특성 포인트 지급량: {a.AchivementID}");
            a.DesignOrder = i;
            if (!allOfAchivementDictionary.ContainsKey(a.AchivementID))
                allOfAchivementDictionary.Add(a.AchivementID, a);

            if (!AchieveByCondition.ContainsKey(a.ConditionType))
                AchieveByCondition[a.ConditionType] = new List<Achievement>();

            AchieveByCondition[a.ConditionType].Add(a);
        }
        Debug.Log($"🏆 업적 로드 완료: {allOfAchivementDictionary.Count}개");
    }

    private void LoadTraits(string json)
    {
        try
        {
            var data = JsonConvert.DeserializeObject<TraitCatalogData>(json);
            traitCatalog = new TraitCatalog(data.items, data.resetCostPerPoint);
            if (traitCatalog.Definitions.SelectMany(trait => trait.Effects).Any(effect =>
                effect.Kind == TraitEffectKind.GuaranteeThroughRarity &&
                !Enum.IsDefined(typeof(ERarity), (int)effect.Amount)))
                throw new ArgumentException("성공 보장 특성에 정의되지 않은 레어리티가 있습니다.");
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NullReferenceException)
        {
            traitCatalog = null;
            Debug.LogError($"특성 정의 로드 실패: {error.Message}");
        }
    }
    private void Loaditems(string json)
    {
        var wrapper = JsonConvert.DeserializeObject<DataWrapper<MaterialItem>>(json);
        foreach (var item in wrapper.items)
        {
            allOfItemsDictionary.Add(item.AddressID, item);
        }
        Debug.Log($"🎁 아이템 로드 완료: {wrapper.items.Count}개");
    }

    private void SetGameManagerDatas()
    {
        GameManager.Instance.allOfAchivementDictionary = allOfAchivementDictionary;
        GameManager.Instance.allOfWeaponDictionary = allOfWeaponDictionary;
        GameManager.Instance.AchieveByCondition = AchieveByCondition;
        GameManager.Instance.allOfItemsDictionary = allOfItemsDictionary;
        LoadWeaponBoxes();
        GameManager.Instance.traitService.SetCatalog(traitCatalog);
        LoadWeaponCollection();
    }

    private void LoadWeaponBoxes()
    {
        var game = GameManager.Instance;
        var resource = Resources.Load<TextAsset>("Data/WeaponRandomBoxes");
        if (resource == null) return;
        try
        {
            var catalog = JsonConvert.DeserializeObject<WeaponBoxCatalogData>(resource.text);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            if (catalog?.Items == null || catalog.Items.Any(item => item?.WeaponBox == null || !item.IsConsumable ||
                string.IsNullOrWhiteSpace(item.AddressID) || allOfItemsDictionary.Contains(item.AddressID) ||
                !ids.Add(item.AddressID)) || !ids.Contains(catalog.DailyItemId))
                throw new ArgumentException("상자 아이템 또는 일일 상품 ID가 유효하지 않습니다.");

            foreach (var box in catalog.Items)
                allOfItemsDictionary.Add(box.AddressID, box);
            game.weaponBoxes.Configure(catalog.DefaultWeights);
            game.dailyWeaponBox.Configure(catalog.DailyItemId);
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            Debug.LogError($"무기 랜덤 박스 카탈로그 로드 실패: {error.Message}");
        }
    }

    private void LoadWeaponCollection()
    {
        var codex = GameManager.Instance.weaponCodex;
        try
        {
            var resource = Resources.Load<TextAsset>("Data/WeaponCollectionConfig");
            if (resource == null) throw new ArgumentException("무기 수집 보상 설정을 찾을 수 없습니다.");
            codex.Configure(weaponCodexCatalog, WeaponCollectionConfig.Parse(resource.text));
        }
        catch (Exception error) when (error is JsonException or ArgumentException or OverflowException)
        {
            codex.Configure(weaponCodexCatalog, null);
            Debug.LogError($"무기 수집 보상 로드 실패: {error.Message}");
        }
        if (weaponCodexCatalog == null) return;
        var missing = weaponCodexCatalog.Ordered.Where(entry =>
            string.IsNullOrWhiteSpace(entry.Weapon.Description) || !entry.Weapon.HasCodexPrice)
            .Select(entry => entry.Id).ToArray();
        if (missing.Length > 0)
            Debug.LogWarning($"무기 도감 설명 또는 가격 누락 ID: {string.Join(", ", missing)}");
    }
}
