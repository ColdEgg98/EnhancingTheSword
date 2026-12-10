using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;
using Debug = UnityEngine.Debug;

/// <summary>
/// Runtime Test용 클래스
/// </summary>
// 추가 방법
// ButtonsTarget 아래에 기존 버튼 하나 복사 'Save'
// 하위 UI 기존 버튼 복사하고 인스펙터에서 등록 'Save UI'
// 하위 UI에 스크립트 구현
// InputFiled일 경우 인스펙터에 등록 + InputFieldsInit에서 AddListener

public class TestHelper : MonoBehaviour
{
    [Header("테스터 버튼")]
    [SerializeField] private GameObject TesterUI;
    [SerializeField] private GameObject Panel;
    private Button btn;

    [Header("버튼 타겟 오브젝트")]
    [SerializeField] private GameObject ButtonsTarget;

    [Header("하위 UI")]
    [SerializeField] private List<GameObject> gameObjects;
    [SerializeField] private List<Button> activeSetter;

    [Header("InputFields")]
    [SerializeField] private TMP_InputField goldAmountInput;
    [SerializeField] private TMP_InputField weaponIndexInput;
    [SerializeField] private TMP_InputField toastInput;
    [SerializeField] private TMP_InputField noticeInput;
    [SerializeField] private TMP_InputField itemInput;
    [SerializeField] private TMP_InputField priceInput;
    [SerializeField] private TMP_InputField traitPointsInput;

    [Header("Toggle")]
    [SerializeField] private Toggle colorToggle;
    private Color c;
#if UNITY_EDITOR
    private TestWeaponBoxMenu boxMenu;
#endif


    private void Awake()
    {
        TestAwake();
    }

    [Conditional("UNITY_EDITOR")]
    private void TestAwake()
    {

        btn = GetComponentInChildren<Button>();
        btn.onClick.AddListener(CallTesterUI);

        c = Color.white;

        activeSetter = ButtonsTarget.GetComponentsInChildren<Button>(includeInactive: true).ToList();
        
        // 버튼들에 각각의 오브젝트들을 제어하는 함수 부여
        SetGameObjectsActive();
        
        // 인풋 필드 이벤트 연결
        InputFieldsInit();
#if UNITY_EDITOR
        boxMenu = new TestWeaponBoxMenu(ButtonsTarget.transform, goldAmountInput.textComponent.font);
        WeaponCodexLayout.Button("무기 전체 삭제", ButtonsTarget.transform, goldAmountInput.textComponent.font,
            ClearWeaponInventory, out var clearLabel);
        clearLabel.fontSize = 37;
#endif
    }

    private void CallTesterUI()
    {
        TesterUI.SetActive(!TesterUI.activeSelf);
        Panel.SetActive(TesterUI.activeSelf);
#if UNITY_EDITOR
        if (!TesterUI.activeSelf) boxMenu?.Close();
#endif
    }

    private void SetGameObjectsActive()
    {
        Debug.Log("[TestHelper] : SetGameObjectsActive 실행");
        int index = 0;
        StringBuilder sb = new();
        foreach (Button b in activeSetter)
        {
            int currentIndex = index;
            sb.Append($"현재 index에 저장된 오브젝트 : {currentIndex}번 : {gameObjects[currentIndex].name}\n");
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() =>
            {
                if (gameObjects[currentIndex] != null)
                {
                    gameObjects[currentIndex].SetActive(true);
                }
                else
                    Debug.LogWarning($"{gameObjects[currentIndex].name}이 비어있음.");
            });
            index++;
        }
        Debug.Log(sb);
    }

    private void InputFieldsInit()
    {
        goldAmountInput.onSubmit.AddListener(OnSubmitGoldInput);
        weaponIndexInput.onSubmit.AddListener(OnSubmitWeaponIndexInput);
        toastInput.onSubmit.AddListener(OnSubmitToastMesage);
        noticeInput.onSubmit.AddListener(OnSubmitNoticeMesage);
        itemInput.onSubmit.AddListener(OnSubmitItemID);
        priceInput.onSubmit.AddListener(OnSubmitPricePercent);
#if UNITY_EDITOR
        traitPointsInput.onSubmit.AddListener(OnSubmitTraitPoints);
#endif

        colorToggle.onValueChanged.AddListener(colorChange);
    }

#if UNITY_EDITOR
    private void ClearWeaponInventory()
    {
        var game = GameManager.Instance;
        var data = game.currentData;
        int count = data?.myWeapons.Count ?? 0;
        if (count == 0)
        {
            game.ShowToast("삭제할 무기가 없습니다.");
            return;
        }

        if (!game.traitService.TrySaveAction(() =>
        {
            data.soulWeapon?.Clear();
            data.myWeapons.Clear();
            game.selectWeaponIndex.Value = -2;
            game.currentWeapon.Value = null;
            data.traitRuntime.SelectTarget(null);
        }))
        {
            game.ShowToast("무기 인벤토리 삭제를 저장하지 못했습니다.");
            return;
        }

        XButton();
        game.ShowToast($"무기 {count}개를 삭제했습니다.");
    }

    private void OnSubmitTraitPoints(string input)
    {
        var game = GameManager.Instance;
        if (!int.TryParse(input, out int amount) || amount <= 0)
        {
            game.ShowToast("지급할 특성 포인트를 양의 정수로 입력하세요.");
            return;
        }

        if (!game.traitService.TryGrantTestPoints(amount))
        {
            game.ShowToast("특성 포인트를 지급하지 못했습니다.");
            return;
        }

        traitPointsInput.text = string.Empty;
        XButton();
        game.ShowToast($"특성 포인트 +{amount} PT");
    }
#endif

    private void colorChange(bool arg0)
    {
        c = (arg0) ? Color.white : Color.red;
    }

    private void OnSubmitPricePercent(string arg0)
    {
        if (!float.TryParse(arg0, out float amount)) return;
        GameManager.Instance.currentData.enhanceGold += amount;
        FindAnyObjectByType<SceneHandler>().UpdateWeaponInfo(GameManager.Instance.currentWeapon.Value);
        priceInput.text = string.Empty;
        XButton();
    }

    public void OnSubmitGoldInput(string amount)
    {
        GameManager.Instance.userDataManager.GetGold(amount);
        goldAmountInput.text = string.Empty;
        XButton();
    }

    public void OnSubmitWeaponIndexInput(string amount)
    {
        GameManager.Instance.userDataManager.GetWeapon(amount);
        weaponIndexInput.text = string.Empty;
        XButton();
    }

    public void OnSubmitToastMesage(string message)
    {
        GameManager.Instance.uiManager.UIFactory.ShowToast(message);
        toastInput.text = string.Empty;
        XButton();
    }

    public void OnSubmitNoticeMesage(string message)
    {
        GameManager.Instance.uiManager.UIFactory.ShowNotice(message, c);
        noticeInput.text = string.Empty;
        XButton();
    }

    public void OnSubmitItemID(string message)
    {
        GameManager.Instance.userDataManager.GetItem(message);
        noticeInput.text = string.Empty;
        XButton();
    }

    /// <summary>각각 X버튼 유니티 이벤트에다 할당. 따로 부여할 수도있지만 귀찮음</summary>
    public void XButton()
    {
        TesterUI.SetActive(false);
#if UNITY_EDITOR
        boxMenu?.Close();
#endif
        Panel.SetActive(false);
        foreach (GameObject g in gameObjects)
        {
            if (g == null)
            {
                Debug.LogWarning("리스트 할당이 되지않은 오브젝트가 있습니다.");
            }
            else
                g.SetActive(false);
        }
    }
}
