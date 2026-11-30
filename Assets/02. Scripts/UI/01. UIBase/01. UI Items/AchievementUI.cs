using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using TMPro;

public class AchievementUI : UIBase
{
    [SerializeField] private Image icon;
    [SerializeField] private TextMeshProUGUI traitPointsText;
    private RectTransform rect;
    private float rectHeight;

    public override Transform InitializeTarget {get; protected set;}

    void Awake()
    {
        SetContext();
        rect = GetComponent<RectTransform>();
        rectHeight = rect.rect.height;
    }

    public async UniTask ShowSequence(Dictionary<EUIRole, string> data, string addKey, int traitPoints, string detail = null)
    {
        if (!TryGetComponent<Canvas>(out var canvas)) canvas = gameObject.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 210;
        base.Init(data);
        if (traitPointsText != null)
        {
            traitPointsText.text = detail ?? $"특성 포인트 +{traitPoints} PT";
            traitPointsText.gameObject.SetActive(detail != null || traitPoints > 0);
        }

        bool showIcon = !string.IsNullOrEmpty(addKey);
        if (icon != null)
        {
            icon.sprite = null;
            icon.enabled = showIcon;
        }
        if (showIcon) await SetImageAsync(EUIRole.MainImage, addKey);

        if (this == null) return;

        await PlayAnimation();
    }

    public override async Task PlayAnimation()
    {
        rect.anchoredPosition = new Vector2(1, -rectHeight);

        Sequence seq = DOTween.Sequence();
        _ = seq.SetLink(gameObject);
        _ = seq.Append(rect.DOAnchorPosY(0, 1.0f).SetEase(Ease.OutCubic));
        _ = seq.AppendInterval(3.0f);
        _ = seq.Append(rect.DOAnchorPosY(-rectHeight, 1.5f).SetEase(Ease.InCubic));
        await seq.AsyncWaitForCompletion();
    }

    protected override void SetInitTarget()
    {
        InitializeTarget = GameObject.FindWithTag("AchievementTarget")?.transform;
    }
}
