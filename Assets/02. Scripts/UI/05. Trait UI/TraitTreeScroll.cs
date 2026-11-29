using System;
using UniRx;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class TraitTreeScroll : ScrollRect, IPointerClickHandler
{
    private const float Duration = 0.15f;
    internal const float SelectionClearance = 12;
    private RectTransform spacer;
    private RectTransform tree;
    private float treeHeight;
    private float spacerHeight;
    private IDisposable correction;
    private bool droppingSpacer;
    private bool dragged;

    public Action BackgroundTapped { get; set; }

    public float NormalPosition => Mathf.Clamp(content.anchoredPosition.y - spacerHeight, 0, MaxNormal);
    private float MaxNormal => Mathf.Max(0, treeHeight - viewport.rect.height);

    public void Bind(RectTransform topSpacer, RectTransform treeBody)
    {
        spacer = topSpacer;
        tree = treeBody;
        horizontal = false;
        vertical = true;
        movementType = MovementType.Clamped;
    }

    public void Show(float height, float? position)
    {
        CancelCorrection();
        treeHeight = height;
        ResizeSpacer(0);
        SetPosition(position.HasValue ? Mathf.Clamp(position.Value, 0, MaxNormal) : MaxNormal);
    }

    public void Reveal(RectTransform card, float panelHeight)
    {
        CancelCorrection();
        float position = content.anchoredPosition.y - spacerHeight;
        float cardTop = card.anchoredPosition.y + card.rect.height / 2;
        float target = Mathf.Min(position, -panelHeight - SelectionClearance - cardTop);
        target = Mathf.Min(target, MaxNormal);
        float required = Mathf.Max(0, -target);
        if (Mathf.Approximately(target, position) && Mathf.Approximately(required, spacerHeight))
            return;

        // Grow the scrollable range without moving the tree on screen.
        ResizeSpacer(Mathf.Max(required, spacerHeight));
        SetPosition(position + spacerHeight);
        Animate(target, required);
    }

    public void RemoveSpacer(bool animate)
    {
        CancelCorrection();
        float target = NormalPosition;
        if (animate && spacerHeight > 0 && !Mathf.Approximately(content.anchoredPosition.y - spacerHeight, target))
        {
            droppingSpacer = true;
            Animate(target, 0);
        }
        else
        {
            ResizeSpacer(0);
            SetPosition(target);
        }
    }

    private void ResizeSpacer(float value)
    {
        spacerHeight = value;
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, treeHeight + value);
        TraitScreen.Band(spacer, true, 0, value);
        TraitScreen.Band(tree, true, value, treeHeight);
    }

    private void SetPosition(float y) => SetContentAnchoredPosition(new Vector2(0, y));

    private void Animate(float target, float finalSpacer)
    {
        float start = content.anchoredPosition.y - spacerHeight;
        if (Mathf.Approximately(start, target))
        {
            ResizeSpacer(finalSpacer);
            SetPosition(target + finalSpacer);
            droppingSpacer = false;
            return;
        }

        float elapsed = 0;
        correction = Observable.EveryUpdate().Subscribe(_ =>
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Duration);
            if (t >= 1)
            {
                ResizeSpacer(finalSpacer);
                SetPosition(target + finalSpacer);
                CancelCorrection();
            }
            else
            {
                float remaining = 1 - t;
                SetPosition(Mathf.LerpUnclamped(start, target, 1 - remaining * remaining * remaining) + spacerHeight);
            }
        });
    }

    private void CancelCorrection()
    {
        correction?.Dispose();
        correction = null;
        droppingSpacer = false;
        StopMovement();
    }

    private void BeginManualScroll()
    {
        // A close in progress must not leave a blank spacer behind.
        if (droppingSpacer)
            RemoveSpacer(false);
        else if (correction != null)
            CancelCorrection();
    }

    public override void OnInitializePotentialDrag(PointerEventData data)
    {
        dragged = false;
        base.OnInitializePotentialDrag(data);
    }

    public override void OnBeginDrag(PointerEventData data)
    {
        BeginManualScroll();
        dragged = true;
        base.OnBeginDrag(data);
    }

    public override void OnScroll(PointerEventData data)
    {
        BeginManualScroll();
        base.OnScroll(data);
    }

    public void OnPointerClick(PointerEventData data)
    {
        if (!dragged && data.button == PointerEventData.InputButton.Left)
            BackgroundTapped?.Invoke();
        dragged = false;
    }

    protected override void OnDisable()
    {
        CancelCorrection();
        dragged = false;
        base.OnDisable();
    }
}
