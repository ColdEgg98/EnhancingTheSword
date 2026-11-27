using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class TraitDetailsView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    private int? activePointer;
    private Vector2 start;
    private RectTransform panel;
    private Outline outline;
    private Sequence feedback;
    private Vector2 rest;
    public Action Dismiss { get; set; }

    public void OnBeginDrag(PointerEventData data)
    {
        if (activePointer.HasValue)
            return;
        activePointer = data.pointerId;
        start = data.position;
    }

    public void OnDrag(PointerEventData data) { }

    public void BindFeedback(RectTransform target)
    {
        panel = target;
        rest = target.anchoredPosition;
        outline = target.gameObject.AddComponent<Outline>();
        outline.effectDistance = new Vector2(2, -2);
        outline.effectColor = Color.clear;
    }

    public void PlayBlocked()
    {
        ResetFeedback();
        var red = new Color(0.71f, 0.28f, 0.25f);
        outline.effectColor = red;
        feedback = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
        feedback.Join(panel.DOShakeAnchorPos(0.32f, new Vector2(6, 0), 12, 0, false, true));
        feedback.Join(DOTween.To(() => 0f, blend => outline.effectColor = Color.Lerp(red, Color.clear, blend), 1f, 0.32f));
        feedback.OnComplete(ResetFeedback);
    }

    public void OnEndDrag(PointerEventData data)
    {
        if (activePointer != data.pointerId)
            return;

        activePointer = null;
        data.eligibleForClick = false;
        Vector2 movement = data.position - start;
        float scale = transform.lossyScale.y;
        if (movement.y > 26f * scale && movement.y > Mathf.Abs(movement.x))
            Dismiss?.Invoke();
    }

    private void OnDisable()
    {
        activePointer = null;
        ResetFeedback();
    }

    private void ResetFeedback()
    {
        var previous = feedback;
        feedback = null;
        previous?.Kill();
        if (panel == null)
            return;
        panel.anchoredPosition = rest;
        outline.effectColor = Color.clear;
    }
}
