using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SaveSlot : MonoBehaviour
{
    [Header("Text")]
    [SerializeField] private TextMeshProUGUI[] previewText;
    [SerializeField] private TextMeshProUGUI[] timeText;

    [Header("Buttons")]
    [SerializeField] private Button[] slotButtons;

    private WrapperForPreviewData wrapper;
    private string dataFormat;

    private void Awake()
    {
        dataFormat = "보유 금액\n{0}\n업적 클리어\n{1}개";
    }

    void Start()
    {
        // 씬 로드 다음에 UIManager를 Init. sceneLoaded는 씬의 오브젝트들 awake 후 호출
        SceneManager.sceneLoaded -= OnMainSceneLoaded;
        SceneManager.sceneLoaded += OnMainSceneLoaded;

        SetSlotButtons();
        SetPreviewText();
    }

    private static void OnMainSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.buildIndex != 3) return;
        SceneManager.sceneLoaded -= OnMainSceneLoaded;
        var game = GameManager.Instance;
        game.uiManager.Init();
        game.InitGameManager();
        game.weaponCodex.FlushDiscoveries();
        game.weaponCodex.RecheckHiddenAchievements();
        game.achievementManager.CheckToolUpgradeAchievement();
        game.achievementManager.GameStartAchieved().Forget();
    }

    /// <summary>슬롯버튼에 SelectSaveSlot를 연결합니다.</summary>
    private void SetSlotButtons()
    {
        slotButtons = GetComponentsInChildren<Button>();
        for (int i = 0; i < slotButtons.Length; i++)
        {
            int index = i;
            slotButtons[index].onClick.AddListener(() => SelectSaveSlot(index));
        }
        Debug.Log("SetSlotButtons is Run");
    }

    /// <summary>슬롯이 클릭됐을 떄 GameManager와 데이터를 주고받습니다.</summary>
    private void SelectSaveSlot(int num)
    {
        // User DataN 파일에서 데이터 로드해서 currentData에 넣어줘야함
        // 로드하는 코드를 SaveDataManager에 작성하고 호출
        var game = GameManager.Instance;
        if (!game.saveDataManager.StartLoad(num))
        {
            previewText[num].text = "저장 데이터를 불러올 수 없습니다";
            return;
        }

        // isUsed가 false면 true로 바꾸고 첫 처리
        // class 기본값 때문에 빈 세이브면 isUsed가 false임
        if (!GameManager.Instance.currentData.previewData.isUsed)
        {
            var data = game.currentData;
            if (!game.traitService.TrySaveAction(() =>
            {
                data.previewData.isUsed = true;
                data.myWeapons.Clear();
                var woodSword = game.allOfWeaponDictionary[1].CreateOwned();
                game.gold.Value = 0;
                data.myWeapons.Add(woodSword);
                game.shippingSlot.Value = 1;
                game.selectWeaponIndex.Value = 0;
                game.currentWeapon.Value = woodSword;
                game.weaponCodex.MarkNewSlot();
                game.weaponCodex.RegisterAcquired(woodSword);
            }))
            {
                previewText[num].text = "저장에 실패했습니다. 다시 눌러 주세요";
                return;
            }
            SceneManager.LoadScene(2); // OpeningScene
            return;
        }

        if (!game.weaponCodex.Migrate())
        {
            previewText[num].text = "무기 도감 기록을 저장하지 못했습니다. 다시 눌러 주세요";
            return;
        }

        if (!game.traitService.BackfillAchievements(game.allOfAchivementDictionary))
        {
            previewText[num].text = "특성 포인트 저장에 실패했습니다. 다시 눌러 주세요";
            return;
        }

        SceneManager.LoadScene(3); // MainScene
    }

    /// <summary>UI에 표시되는 데이터를 변경합니다</summary>
    private void SetPreviewText()
    {
        wrapper = GameManager.Instance.saveDataManager.wrapperPreviewData;
        int index = 0;
        foreach (PreviewData data in wrapper.slots)
        {
            if (!data.isUsed)
            {
                previewText[index].text = "눌러서\n게임 시작";
                timeText[index].text = "-";
            }
            else
            {
                previewText[index].text = string.Format(dataFormat, data.goldRef, data.achivementCount);
                timeText[index].text = data.time;
            }
            index++;
        }
    }
}
