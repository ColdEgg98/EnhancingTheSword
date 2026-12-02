using System;
using UnityEngine;
using UnityEngine.EventSystems;

internal sealed class WeaponBoxGridTap : MonoBehaviour, IPointerClickHandler
{
    internal Action Clicked;

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && !eventData.dragging &&
            eventData.pointerPress == gameObject)
            Clicked?.Invoke();
    }
}
