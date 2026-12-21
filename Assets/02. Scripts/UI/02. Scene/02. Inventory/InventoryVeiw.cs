using System;
using System.Collections.Generic;
using TMPro;
using UniRx;
using UniRx.Triggers;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class InventoryView : MonoBehaviour
{
    [Header("UIElements")]
    [SerializeField] private GameObject inventoryPanel;
    [SerializeField] private Image[] contents;
    [SerializeField] private TMP_FontAsset soulSlotFont;

    [Header("Ghost (드래그 미리보기)")]
    [SerializeField] private Image ghostSprite; // 🔧 인스펙터 연결 필수 (원본은 null이라 Awake에서 NRE)

    [Header("Buttons")]
    [SerializeField] private Button xButton;
    [SerializeField] private Button switchCategoryButton;

    private int onClickItemIndex = -1;

    public event Action OnCloseClicked;
    public event Action OnSwitchCategoryClicked;
    public event Action<int> OnSlotClicked;
    public event Action<int, int> OnItemSwapped; // originIndex, targetIndex

    public bool IsPanelActive => inventoryPanel.activeSelf;
    internal int SlotCount => contents.Length;
    internal TMP_FontAsset InventoryFont => soulSlotFont;
    internal Transform OverlayHost => inventoryPanel.GetComponentInParent<Canvas>().rootCanvas.transform;
    public Image GetSlotImage(int index) => contents[index];

    private void Awake()
    {
        xButton.onClick.AddListener(() => OnCloseClicked?.Invoke());
        switchCategoryButton.onClick.AddListener(() => OnSwitchCategoryClicked?.Invoke());

        if (ghostSprite != null)
        {
            ghostSprite.color = new Color(1, 1, 1, 0.75f);
            ghostSprite.raycastTarget = false;
            ghostSprite.enabled = false;
        }
    }

    private void Start()
    {
        RightDragAndDropSub();
    }

    // ── 활성/비활성 ───────────────────────────────
    // 팁 텍스트까지 세팅하는 "정식 열기" — 인벤토리를 처음 열 때만 호출
    public void ShowInventory()
    {
        inventoryPanel.SetActive(true);

        GameManager.Instance.uiManager.TipTextAppend("가방 닫기 (E)");
        GameManager.Instance.uiManager.TipTextAppend("현재 무기 변경 (무기 이미지 클릭)");
        GameManager.Instance.uiManager.TipTextSub("가방 열기 (E)");
    }

    // 팁은 건드리지 않고 패널만 토글 — 카테고리 전환용
    public void SetPanelActive(bool value) => inventoryPanel.SetActive(value);

    // 슬롯 시각 초기화만 (전환/재로딩 직전 재사용)
    public void ClearSlots()
    {
        if (soulSlotLabel != null) soulSlotLabel.gameObject.SetActive(false);
        foreach (var label in stackLabels.Values) label.gameObject.SetActive(false);
        foreach (var content in contents)
        {
            if (content == null) continue;
            content.color = Color.clear;
            content.raycastTarget = false;
        }
    }

    private readonly Dictionary<int, TextMeshProUGUI> stackLabels = new();
    private RectTransform pager;
    private Button previousPage, nextPage;
    private TextMeshProUGUI pageLabel;

    private Button guildButton;
    internal void ShowGuildButton(Action open)
    {
        if (guildButton) return;
        guildButton = WeaponCodexLayout.Button("모험단 무기 장착",inventoryPanel.transform,
            soulSlotFont,open,out var text);
        var rect = (RectTransform)guildButton.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f);
        rect.anchoredPosition = new Vector2(0,-490);
        rect.sizeDelta = new Vector2(380,76);
        text.fontSizeMax = 31;
    }

    internal void SetBoxCount(int index, int quantity)
    {
        if (!stackLabels.TryGetValue(index, out var label))
        {
            label = TraitScreen.Text("Box Quantity", contents[index].transform, TMP_Settings.defaultFontAsset,
                "", 24, TextAlignmentOptions.BottomRight);
            label.color = Color.white;
            var outline = label.gameObject.AddComponent<Outline>();
            outline.effectColor = Color.black;
            TraitScreen.Stretch(label.rectTransform, 3, 5, 3, 4);
            stackLabels.Add(index, label);
        }
        label.text = quantity.ToString();
        label.gameObject.SetActive(true);
    }

    internal void SetPage(int page, int pageCount, Action<int> change, TMP_FontAsset font)
    {
        if (pager == null)
        {
            if (pageCount <= 1) return;
            var layout = TraitScreen.Box("Inventory Pages", inventoryPanel.transform);
            pager = WeaponCodexLayout.Row("Page Controls", layout, 62, 4);
            layout.sizeDelta = new Vector2(380, 62);
            layout.anchoredPosition = new Vector2(0, -490);
            TraitScreen.Stretch(pager);
            previousPage = WeaponCodexLayout.Button("‹", pager, font, () => change(-1), out var left);
            pageLabel = WeaponCodexLayout.Label("Page", pager, font, "", 24, TextAlignmentOptions.Center);
            nextPage = WeaponCodexLayout.Button("›", pager, font, () => change(1), out var right);
            left.fontSizeMax = right.fontSizeMax = 28;
        }
        pager.gameObject.SetActive(pageCount > 1);
        pageLabel.text = $"{page + 1} / {pageCount}";
        previousPage.interactable = page > 0;
        nextPage.interactable = page + 1 < pageCount;
    }

    // 팁 정리 + 슬롯 정리 + 패널 끄기 — 인벤토리를 완전히 닫을 때만 호출
    public void HideInventory()
    {
        ClearSlots();
        inventoryPanel.SetActive(false);

        GameManager.Instance.uiManager.TipTextAppend("가방 열기 (E)");
        GameManager.Instance.uiManager.TipTextSub("현재 무기 변경 (무기 이미지 클릭)");
        GameManager.Instance.uiManager.TipTextSub("가방 닫기 (E)");
    }

    // ── 슬롯 세팅 ───────────────────────────────
    private TextMeshProUGUI soulSlotLabel;

    public void SetSoulSlot(bool bound, bool waiting)
    {
        if (bound && soulSlotLabel == null && soulSlotFont != null)
        {
            soulSlotLabel = TraitScreen.Text("귀속 표시", contents[0].transform, soulSlotFont,
                "", 13, TextAlignmentOptions.Bottom);
            TraitScreen.Stretch(soulSlotLabel.rectTransform);
        }
        if (soulSlotLabel != null)
        {
            soulSlotLabel.gameObject.SetActive(bound);
            soulSlotLabel.text = waiting ? "부활 대기" : "귀속";
        }
        if (bound)
            contents[0].color = waiting ? new Color(0.72f, 0.52f, 0.96f, 0.6f) : Color.white;
    }

    public void SetupSlot(int index, bool preserveAspect)
    {
        contents[index].color = Color.white;
        contents[index].raycastTarget = true;
        contents[index].preserveAspect = preserveAspect;

        Button btn = contents[index].GetComponent<Button>();
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() => OnSlotClicked?.Invoke(index));
    }

    // AA 재로딩 없이 스프라이트만 즉시 교환 (순서 바꾸기용)
    public void SwapSlotSprites(int a, int b)
    {
        (contents[a].sprite, contents[b].sprite) = (contents[b].sprite, contents[a].sprite);
    }

    #region Drag And Drop (UI 순수 시각 처리)
    private void RightDragAndDropSub()
    {
        foreach (var image in contents)
        {
            image.OnBeginDragAsObservable()
                .Where(pointEvent => pointEvent.button == PointerEventData.InputButton.Right)
                .Subscribe(_ => RightClickPress())
                .AddTo(this);

            image.OnDragAsObservable()
                .Where(pointEvent => pointEvent.button == PointerEventData.InputButton.Right)
                .Subscribe(_ => GhostChaseMouse())
                .AddTo(this);

            image.OnEndDragAsObservable()
                .Where(pointEvent => pointEvent.button == PointerEventData.InputButton.Right)
                .Subscribe(_ => RightClickRelease())
                .AddTo(this);
        }
    }

    private void RightClickPress()
    {
        GameObject mouseObj = GetMouseRayObject();
        if (mouseObj == null) return;

        ghostSprite.sprite = mouseObj.GetComponent<Image>().sprite;
        onClickItemIndex = int.Parse(mouseObj.name);
        ghostSprite.enabled = true;
    }

    private void GhostChaseMouse()
    {
        ghostSprite.transform.position = Mouse.current.position.ReadValue();
    }

    private void RightClickRelease()
    {
        GameObject mouseObject = GetMouseRayObject();
        if (mouseObject != null && int.TryParse(mouseObject.name, out int targetIndex))
        {
            // 교환 로직은 Presenter로 위임
            OnItemSwapped?.Invoke(onClickItemIndex, targetIndex);
        }

        onClickItemIndex = -1;
        ghostSprite.enabled = false;
    }

    private GameObject GetMouseRayObject()
    {
        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        { position = Mouse.current.position.ReadValue() };
        List<RaycastResult> results = new();
        EventSystem.current.RaycastAll(pointerData, results);
        return results.Count > 0 ? results[0].gameObject : null;
    }
    #endregion
}
