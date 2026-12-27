using System;
using Cysharp.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

internal sealed class WeaponBoxView : MonoBehaviour
{
    private enum Stage { Closed, Selecting, Summoning, Results }

    private GameManager game;
    private InputActions input;
    private InputAction back;
    private TMP_FontAsset font;
    private IWeaponBoxSummon summon;
    private WeaponBoxStage summonPrefab, visuals;
    private GameObject resultDim;
    private WeaponBoxResults resultView;
    private AudioSource summonAudio;
    private WeaponBoxOpenRequest request;
    private WeaponBoxResult result;
    private Action refreshInventory;
    private Stage stage;
    private bool submitting;
    private int quantity;
    private int backFrame = -1;

    private RectTransform overlay, safe, selection, summoning, results;
    private TextMeshProUGUI title, description, counts, amount, reason, useLabel;
    private Image boxArt;
    private Button minimum, decrement, increment, maximum, use;

    internal bool IsOpen => stage != Stage.Closed;

    internal void ConfigureStage(WeaponBoxStage prefab) => summonPrefab = prefab;

    internal void Initialize(GameManager manager, Transform canvas, TMP_FontAsset textFont,
        Action refresh, IWeaponBoxSummon presentation = null)
    {
        game = manager;
        font = textFont != null ? textFont : TMP_Settings.defaultFontAsset;
        input = FindAnyObjectByType<InputActions>();
        back = FindAnyObjectByType<InputSystemUIInputModule>()?.cancel?.action;
        if (back != null) back.performed += BackInput;
        refreshInventory = refresh;
        Build(canvas);
        summon = presentation ?? new WeaponBoxSummon(this, game, visuals, summonAudio);
    }

    internal void OpenEquipment(bool daily)
    {
        if (IsOpen || game.currentData == null) return;
        request = new WeaponBoxOpenRequest(game.currentData,null) { Equipment=true, Daily=daily };
        quantity = 1;
        title.text = daily ? "오늘의 장비" : "왕실 장비 상자";
        description.text = daily ? "매일 오전 9시 초기화 (한국 시간) · 커먼 80%, 언커먼 20%" :
            "커먼 55% · 언커먼 30% · 레어 12%\n유니크 2.7% · 크로니클 0.3%";
        boxArt.sprite = GuildShop.Art(daily ? 6 : 5);
        boxArt.color = Color.white;
        SetStage(Stage.Selecting);
        PositionSafeArea();
        RefreshSelection();
        input?.SetWeaponBoxOpen(true);
        EventSystem.current?.SetSelectedGameObject(null);
    }

    internal void Open(MaterialItem item)
    {
        if (IsOpen) return;
        request = game.weaponBoxes.Prepare(item);
        quantity = 1;
        title.text = item.ItemName;
        description.text = item.Description;
        SetStage(Stage.Selecting);
        PositionSafeArea();
        RefreshSelection();
        game.aAResourceManager.SetSpriteAsync(item, boxArt).Forget();
        input?.SetWeaponBoxOpen(true);
        EventSystem.current?.SetSelectedGameObject(null);
    }

    private void Build(Transform canvas)
    {
        overlay = WeaponCodexLayout.Surface("Weapon Box", canvas, new Color(0.11f, 0.08f, 0.07f, 0.87f), true).rectTransform;
        TraitScreen.Stretch(overlay);
        var layer = overlay.gameObject.AddComponent<Canvas>();
        layer.overrideSorting = true;
        layer.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        layer.sortingOrder = 210;
        overlay.gameObject.AddComponent<GraphicRaycaster>();
        if (summonPrefab != null)
        {
            visuals = Instantiate(summonPrefab, overlay, false);
            TraitScreen.Stretch((RectTransform)visuals.transform);
            visuals.Build();
            summonAudio = visuals.gameObject.AddComponent<AudioSource>();
            summonAudio.playOnAwake = false;
            summonAudio.spatialBlend = 0;
        }
        var dim = WeaponCodexLayout.Surface("Result Dim", overlay, new Color(0, 0, 0, 0.65f));
        TraitScreen.Stretch(dim.rectTransform);
        resultDim = dim.gameObject;
        safe = TraitScreen.Box("Safe Area", overlay);
        selection = Panel("Use Weapon Box");
        summoning = TraitScreen.Box("Summoning", safe);
        TraitScreen.Stretch(summoning);
        results = TraitScreen.Box("Weapon Box Results", safe);
        BuildSelection();
        BuildSummon();
        var modalHost = TraitScreen.Box("Weapon Box Detail Layer", overlay);
        TraitScreen.Stretch(modalHost);
        resultView = new WeaponBoxResults(game, font, results, modalHost, visuals, Close);
        SetStage(Stage.Closed);
    }

    private RectTransform Panel(string name)
    {
        var panel = WeaponCodexLayout.Surface(name, safe, WeaponCodexLayout.Background, true).rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        return panel;
    }

    private void BuildSelection()
    {
        WeaponCodexLayout.Column(selection, 12, 4);
        var header = WeaponCodexLayout.Row("Header", selection, 45);
        header.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        title = WeaponCodexLayout.Label("Box Name", header, font, "", 19, TextAlignmentOptions.Center);
        WeaponCodexLayout.Size(title, 45).flexibleWidth = 1;
        var close = WeaponCodexLayout.Button("닫기", header, font, Close, out _);
        WeaponCodexLayout.Size(close, 45, 55);
        var artArea = TraitScreen.Box("Box Art Area", selection);
        WeaponCodexLayout.Size(artArea, 86);
        boxArt = WeaponCodexLayout.Surface("Box Art", artArea, Color.clear);
        boxArt.preserveAspect = true;
        boxArt.rectTransform.sizeDelta = new Vector2(84, 84);
        description = TextRow("Description", selection, "", 37, 15);
        counts = TextRow("Inventory Counts", selection, "", 28, 14);
        var controls = WeaponCodexLayout.Row("Quantity Controls", selection, 41);
        minimum = WeaponCodexLayout.Button("MIN", controls, font, () => SetQuantity(1), out _);
        decrement = WeaponCodexLayout.Button("−", controls, font, () => SetQuantity(quantity - 1), out _);
        amount = WeaponCodexLayout.Label("Quantity", controls, font, "", 19, TextAlignmentOptions.Center);
        WeaponCodexLayout.Size(amount, 41, 38);
        increment = WeaponCodexLayout.Button("+", controls, font, () => SetQuantity(quantity + 1), out _);
        maximum = WeaponCodexLayout.Button("MAX", controls, font, () => SetQuantity(int.MaxValue), out _);
        reason = TextRow("Use Status", selection, "", 29, 14);
        use = WeaponCodexLayout.Button("사용", selection, font, Submit, out useLabel);
        WeaponCodexLayout.Size(use, 43);
    }

    private void BuildSummon()
    {
        var skip = WeaponCodexLayout.Button("SKIP", summoning, font, () => CompleteSummon(result), out _);
        var rect = (RectTransform)skip.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.sizeDelta = new Vector2(74, 44);
        rect.anchoredPosition = new Vector2(-10, -10);
    }

    private TextMeshProUGUI TextRow(string name, Transform parent, string value, float height, float size)
    {
        var label = WeaponCodexLayout.Label(name, parent, font, value, size, TextAlignmentOptions.Center);
        WeaponCodexLayout.Size(label, height);
        return label;
    }

    private void SetQuantity(int newQuantity)
    {
        quantity = newQuantity;
        RefreshSelection();
    }

    private void RefreshSelection(string error = null)
    {
        var stock = game.weaponBoxes.Counts(request);
        quantity = stock.Maximum == 0 ? 0 : Mathf.Clamp(quantity, 1, stock.Maximum);
        counts.text = $"보유 수량 {stock.Owned}    빈 무기 슬롯 {stock.Empty}";
        amount.text = quantity.ToString();
        minimum.interactable = decrement.interactable = quantity > 1;
        maximum.interactable = increment.interactable = quantity < stock.Maximum;
        use.interactable = !submitting && quantity > 0;
        useLabel.text = quantity > 0 ? $"{quantity}개 사용" : "사용";
        if (request.Equipment)
        {
            counts.text = $"보유 {game.gold.Value:N0} G   ·   개당 {request.Cost:N0} G";
            useLabel.text = quantity > 0 ? $"{quantity}개 개봉   {quantity*request.Cost:N0} G" : "개봉 불가";
            reason.text = error ?? (stock.Empty == 0 ? "오늘 구매 완료" : quantity == 0 ? "골드가 부족합니다." :
                request.Daily ? "하루 1회" : $"최대 30개 · 레어 이상 확정까지 {10-request.Slot.guild.pity}회");
            return;
        }
        reason.text = error ?? (stock.Empty == 0 ? "무기 인벤토리에 빈 슬롯이 부족합니다." :
            stock.Owned == 0 ? "보유한 상자가 없습니다." : "");
    }

    private void Submit()
    {
        if (stage != Stage.Selecting || submitting || quantity == 0) return;
        submitting = true;
        use.interactable = false;
        bool saved;
        string error;
        try { saved = game.weaponBoxes.TryOpen(request, quantity, out result, out error); }
        finally { submitting = false; }
        if (!saved)
        {
            RefreshSelection(error);
            refreshInventory();
            return;
        }

        SetStage(Stage.Summoning);
        var committed = result;
        try { summon.Play(committed, () => CompleteSummon(committed)); }
        catch (Exception failure)
        {
            Debug.LogException(failure);
            CompleteSummon(committed);
        }
    }

    private void CompleteSummon(WeaponBoxResult committed)
    {
        if (stage != Stage.Summoning || result != committed) return;
        SetStage(Stage.Results);
        StopSummon();
        resultView.Show(committed, safe);
    }

    private void LateUpdate()
    {
        if (!IsOpen) return;
        if (request.Slot != game.currentData)
        {
            Dismiss(false);
            return;
        }
        PositionSafeArea();
        if (stage == Stage.Results) resultView.Update(Time.unscaledDeltaTime);
    }

    private Rect lastSafeArea;
    private Vector2Int lastScreenSize;

    private void PositionSafeArea()
    {
        var area = PhoneLayout.ContentArea(Screen.safeArea);
        var size = new Vector2Int(Screen.width, Screen.height);
        if (area == lastSafeArea && size == lastScreenSize) return;
        if (size.x < 1 || size.y < 1 || area.width <= 0 || area.height <= 0) return;
        Canvas.ForceUpdateCanvases();
        if (overlay.rect.width <= 0 || overlay.rect.height <= 0) return;
        lastSafeArea = area;
        lastScreenSize = size;
        float scale = Mathf.Min(area.width / 390f, area.height / 410f);
        safe.anchorMin = safe.anchorMax = new Vector2(area.center.x / size.x, area.center.y / size.y);
        safe.anchoredPosition = Vector2.zero;
        safe.sizeDelta = area.size / scale;
        safe.localScale = new Vector3(scale * overlay.rect.width / size.x, scale * overlay.rect.height / size.y, 1);
        float width = Mathf.Min(420, safe.sizeDelta.x - 24);
        selection.sizeDelta = new Vector2(width, 375);
        resultView.Resize(safe);
    }

    private void SetStage(Stage next)
    {
        stage = next;
        selection.gameObject.SetActive(next == Stage.Selecting);
        summoning.gameObject.SetActive(next == Stage.Summoning);
        results.gameObject.SetActive(next == Stage.Results);
        resultDim.SetActive(next == Stage.Results);
        if (visuals != null) visuals.gameObject.SetActive(next == Stage.Summoning || next == Stage.Results);
        overlay.gameObject.SetActive(next != Stage.Closed);
    }

    private void BackInput(InputAction.CallbackContext _)
    {
        if (!IsOpen || backFrame == Time.frameCount) return;
        backFrame = Time.frameCount;
        if (stage == Stage.Summoning) CompleteSummon(result);
        else if (resultView.DetailOpen) resultView.CloseDetail();
        else Close();
    }

    private void StopSummon()
    {
        try { summon.Stop(); } catch (Exception error) { Debug.LogException(error); }
    }

    private void Close()
    {
        Dismiss(true);
    }

    private void Dismiss(bool returnToInventory)
    {
        if (!IsOpen || submitting) return;
        var committed = result;
        var slot = request.Slot;
        bool wasSummoning = stage == Stage.Summoning;
        result = null;
        request = null;
        SetStage(Stage.Closed);
        if (wasSummoning) StopSummon();
        input?.SetWeaponBoxOpen(false);
        game.aAResourceManager.CancelSpriteLoad(boxArt);
        resultView.Clear();
        if (returnToInventory && slot == game.currentData)
        {
            if (committed != null) refreshInventory();
            committed?.PresentAchievements();
        }
    }

    private void OnDisable()
    {
        Dismiss(false);
    }

    private void OnDestroy()
    {
        if (back != null) back.performed -= BackInput;
        resultView?.Dispose();
        if (overlay != null) Destroy(overlay.gameObject);
    }
}
