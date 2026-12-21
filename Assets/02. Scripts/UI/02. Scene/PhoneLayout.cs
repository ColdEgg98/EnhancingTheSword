using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Run before CanvasScaler's pre-render update, including when a hidden shop is reopened.
[DefaultExecutionOrder(-200)]
[RequireComponent(typeof(CanvasScaler))]
public sealed class PhoneLayout : MonoBehaviour
{
    [SerializeField] private RectTransform[] controls = System.Array.Empty<RectTransform>();
    [SerializeField] private Image background;
    [SerializeField] private RectTransform anvil;
    [SerializeField] private RectTransform shopList;
    [SerializeField] private GridLayoutGroup[] inventoryGrids = System.Array.Empty<GridLayoutGroup>();
    private Vector2[] mins, maxs;
    private Vector2 screen;
    private Rect safe;
    private float listHeight;
    private Image wideBackdrop;
    private readonly List<TextMeshProUGUI> visibleLabels = new();
    private const float Width = 1206f, MinHeight = 2144f;
    public static bool CompactText => ContentArea(Screen.safeArea).width < 720f;

    public static Rect ContentArea(Rect area)
    {
        if (area.width > area.height * Width / MinHeight)
        {
            float width = area.height * Width / MinHeight;
            area = new Rect(area.center.x - width / 2, area.y, width, area.height);
        }
        return area;
    }

    private void Awake()
    {
        mins = new Vector2[controls.Length];
        maxs = new Vector2[controls.Length];
        for (int i = 0; i < controls.Length; i++)
        {
            mins[i] = controls[i].anchorMin;
            maxs[i] = controls[i].anchorMax;
        }
        if (shopList) listHeight = shopList.sizeDelta.y;
    }

    private void OnEnable()
    {
        screen = Vector2.zero;
        Update();
    }

    private void Update()
    {
        var size = new Vector2(Screen.width, Screen.height);
        var area = Screen.safeArea;
        if (size == screen && area == safe) return;
        if (size.x <= 0 || size.y <= 0) return;
        screen = size;
        safe = area;
        if (area.width <= 0 || area.height <= 0) area = new Rect(Vector2.zero, size);
        Apply(size, ContentArea(area));
        RefreshText();
    }

    private void RefreshText()
    {
        // Rebuild SDF UVs from the new overlay scale, including fixed-size labels
        // whose local RectTransform did not resize with the Game view.
        GetComponentsInChildren(false, visibleLabels);
        foreach (var label in visibleLabels)
            if (label.isActiveAndEnabled) label.havePropertiesChanged = true;
        visibleLabels.Clear();
    }

    private void Apply(Vector2 size, Rect frame)
    {
        float scale = frame.width / Width;
        Vector2 canvasSize = size / scale;
        GetComponent<CanvasScaler>().referenceResolution = canvasSize;
        for (int i = 0; i < controls.Length; i++)
        {
            var item = controls[i];
            if (!item) continue;
            item.anchorMin = (frame.min + mins[i] * frame.size) / size;
            item.anchorMax = (frame.min + maxs[i] * frame.size) / size;
        }
        // Keep the twenty serialized slot bindings and their background grids in sync.
        bool tall = frame.height / scale >= 2360;
        foreach (var grid in inventoryGrids)
        {
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = tall ? 4 : 5;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.spacing = tall ? new Vector2(80, 22) : new Vector2(50, 35);
            ((RectTransform)grid.transform).anchoredPosition = new Vector2(0, tall ? 39 : -33);
        }
        if (shopList)
        {
            float extra = Mathf.Clamp(frame.height / scale - MinHeight, 0, 360);
            shopList.sizeDelta = new Vector2(shopList.sizeDelta.x, listHeight + extra);
            shopList.parent.GetComponent<RectTransform>().sizeDelta = new Vector2(1100, 1600 + extra);
        }
        if (!background || !background.sprite) return;
        Vector2 art = background.sprite.rect.size;
        var rect = background.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        if (!anvil)
        {
            rect.sizeDelta = art * Mathf.Max(canvasSize.x / art.x, canvasSize.y / art.y);
            rect.anchoredPosition = (canvasSize - rect.sizeDelta) * 0.5f;
            return;
        }

        // BackForPhone.png (658 x 1536), measured from the bottom left.
        Vector2 drain = new Vector2(333, 246);
        float floor = frame.yMin / scale + 365;
        // Let the artwork bleed into phone insets without zooming it to tablet width.
        bool phone = size.x / size.y <= 0.65f;
        float artWidth = phone ? canvasSize.x : Width;
        float zoom = Mathf.Max(artWidth / art.x, (canvasSize.y - floor) / (art.y - drain.y));
        zoom = Mathf.Max(zoom, floor / drain.y);
        float center = frame.center.x / scale;
        rect.sizeDelta = art * zoom;
        float left = phone
            ? Mathf.Clamp(center - drain.x * zoom, canvasSize.x - rect.sizeDelta.x, 0)
            : Mathf.Clamp(center - drain.x * zoom, center + Width / 2 - rect.sizeDelta.x, center - Width / 2);
        rect.anchoredPosition = new Vector2(left, floor - drain.y * zoom);

        // The button sprite is trimmed to 689 x 374. Its feet sit 100 units below
        // the bottom pivot of the 100-high interaction group.
        anvil.anchorMin = anvil.anchorMax = Vector2.zero;
        anvil.anchoredPosition = new Vector2(left + drain.x * zoom - 8, floor + 100);

        bool wide = left > 0.01f || left + rect.sizeDelta.x < canvasSize.x - 0.01f;
        if (wide && !wideBackdrop)
        {
            wideBackdrop = new GameObject("Backdrop", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            wideBackdrop.transform.SetParent(transform, false);
            wideBackdrop.transform.SetSiblingIndex(rect.GetSiblingIndex());
            wideBackdrop.raycastTarget = false;
            wideBackdrop.sprite = background.sprite;
            wideBackdrop.color = new Color(0.35f, 0.35f, 0.35f);
        }
        if (wideBackdrop)
        {
            wideBackdrop.enabled = wide;
            wideBackdrop.rectTransform.sizeDelta = art * Mathf.Max(canvasSize.x / art.x, canvasSize.y / art.y);
        }
    }
}
