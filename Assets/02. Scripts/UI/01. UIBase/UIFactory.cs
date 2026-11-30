using UnityEngine;
using UnityEngine.Pool;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System;

public class UIFactory : MonoBehaviour
{
    [Header("Prefab Assets")]
    [SerializeField] private List<UIBase> UIBaseprefabs;
    private Dictionary<Type, UIBase> _prefabDict;
    private Dictionary<Type, IObjectPool<UIBase>> _poolDict;
    private readonly Queue<AchievementPresentation> achievements = new();
    private bool playingAchievements;

    private sealed class AchievementPresentation
    {
        internal Dictionary<EUIRole, string> Text;
        internal string Address;
        internal string Detail;
        internal int Points;
        internal readonly UniTaskCompletionSource Completion = new();
    }
    
    [Header("Monitoring")]
    public int poolDictCounter;

    private void Awake()
    {
        PopulatePrefabDict();
    }

    private void PopulatePrefabDict()
    {
        _poolDict = new();
        _prefabDict = new();

        foreach (var prefab in UIBaseprefabs)
        {
            Type type = prefab.GetType();
            _prefabDict[type] = prefab;

            _poolDict[type] = CreatePool(type);
        }
    }

    private IObjectPool<UIBase> CreatePool(Type type)
    {
        poolDictCounter++;
        Debug.Log($"{type.Name} 타입 pool 생성 및 반환 시도");
        return new ObjectPool<UIBase>(
            createFunc: () => 
            {
                var instance = Instantiate(_prefabDict[type]);
                instance.TryInitTarget();
                instance.gameObject.SetActive(false);
                return instance;
            },
            actionOnGet: ui => 
            {
                ui.gameObject.SetActive(true);
            },
            actionOnRelease: ui => ui.gameObject.SetActive(false),
            actionOnDestroy: ui => Destroy(ui.gameObject),
            defaultCapacity: 1,
            maxSize: 10
        );
    }

    public T Get<T>() where T : UIBase
    {
        var type = typeof(T);

        if (_poolDict.TryGetValue(type, out var pool))
        {
            // BasePopup으로 반환된 것을 T로 캐스팅
            return (T)pool.Get();
        }

        Debug.LogError($"[PopupFactory] Pool not found for type: {type}");
        return null;
    }

    public void Release(UIBase item)
    {
        if (item == null) return;

        var type = item.GetType();
        if (_poolDict.TryGetValue(type, out var pool))
        {
            pool.Release(item);
        }
    }

    public void ShowToast(string itemName)
    {
        // Fire and Forget (결과를 기다리지 않고 실행만 함)
        SpawnAndRelease<ToastPopupUI>(itemName).Forget();
    }

    public void ShowNotice(string itemName)
    {
        // Fire and Forget (결과를 기다리지 않고 실행만 함)
        SpawnAndRelease<NoticeUI>(itemName).Forget();
    }

    public void ShowNotice(string itemName, Color c)
    {
        // Fire and Forget (결과를 기다리지 않고 실행만 함)
        SpawnAndRelease<NoticeUI>(itemName, c).Forget();
    }

    public UniTask ShowAchievement(Dictionary<EUIRole, string> data, EUIRole imageRole, string addKey, int traitPoints = 0, string detail = null)
    {
        var presentation = new AchievementPresentation { Text = data, Address = addKey, Points = traitPoints, Detail = detail };
        achievements.Enqueue(presentation);
        if (!playingAchievements) PlayAchievements().Forget();
        return presentation.Completion.Task;
    }

    private async UniTask PlayAchievements()
    {
        playingAchievements = true;
        try
        {
            while (this != null && achievements.Count > 0)
            {
                var presentation = achievements.Dequeue();
                AchievementUI ui = null;
                try
                {
                    ui = Get<AchievementUI>();
                    if (ui != null)
                        await ui.ShowSequence(presentation.Text, presentation.Address, presentation.Points, presentation.Detail);
                    presentation.Completion.TrySetResult();
                }
                catch (Exception error) { presentation.Completion.TrySetException(error); }
                finally
                {
                    if (this != null && ui != null) Release(ui);
                }
            }
        }
        finally
        {
            playingAchievements = false;
            while (achievements.Count > 0) achievements.Dequeue().Completion.TrySetCanceled();
        }
    }

    private void OnDestroy()
    {
        while (achievements.Count > 0) achievements.Dequeue().Completion.TrySetCanceled();
    }

    // 생성 -> 애니메이션 -> 반납 과정을 담당하는 로직
    private async UniTask SpawnAndRelease<T>(string itemName) where T : UIBase
    {
        // Get
        var item = Get<T>();
        item.Init(itemName);

        // 애니메이션 실행 및 대기
        await item.PlayAnimation();

        // Release
        Release(item);
    }
    
    // 생성 -> 애니메이션 -> 반납 과정을 담당하는 로직
    private async UniTask SpawnAndRelease<T>(string itemName, Color textColor) where T : UIBase
    {
        // Get
        var item = Get<T>();
        item.SetContentTextColor(textColor);
        item.Init(itemName);

        // 애니메이션 실행 및 대기
        await item.PlayAnimation();

        // Release
        Release(item);
    }
}
