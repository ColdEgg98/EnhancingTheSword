using TMPro;
using UniRx;
using UnityEngine;

public class ShowGold : MonoBehaviour
{
    [SerializeField]
    private TextMeshProUGUI goldText;

    private void Awake() => Bind(goldText);

    private static void Bind(TextMeshProUGUI label)
    {
        GameManager.Instance.gold
            .Select(value => StrUtiity.ToWonFormat(value))
            .Subscribe(value => label.text = value)
            .AddTo(label);
    }

    internal UnityEngine.UI.Image CopyDisplay(RectTransform host)
    {
        var panel = Instantiate((RectTransform)goldText.transform.parent,host,false);
        panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
        panel.anchoredPosition = Vector2.zero;
        panel.localScale = Vector3.one * Mathf.Min(host.rect.width/panel.rect.width,host.rect.height/panel.rect.height);
        foreach (var graphic in panel.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            graphic.raycastTarget = false;
        var label = panel.GetComponentInChildren<TextMeshProUGUI>(true);
        label.alignment = TextAlignmentOptions.Center;
        var textRect = label.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(100, 0);
        textRect.offsetMax = new Vector2(-20, 0);
        label.enableAutoSizing = true;
        label.fontSizeMin = 18;
        label.fontSizeMax = 41;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        Bind(label);
        return panel.Find("Money Icon").GetComponent<UnityEngine.UI.Image>();
    }
}
