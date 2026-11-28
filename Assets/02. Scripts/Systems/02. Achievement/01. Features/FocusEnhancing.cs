using System;
using UniRx;
using UnityEngine;
using UnityEngine.UI;

public class FocusEnhancing : MonoBehaviour
{
    [SerializeField] private GameObject focusButtonObj;
    [SerializeField] private Button button;
    private bool isFocusing;
    private TraitService service;

    private void Start()
    {
        service = GameManager.Instance.traitService;
        button.onClick.AddListener(FocusButtonBehavior);
        service.Changed += RefreshAccess;
        RefreshAccess();
    }

    private void OnDestroy()
    {
        if (service != null) service.Changed -= RefreshAccess;
    }

    private void RefreshAccess()
    {
        bool unlocked = service.Effects.Sum(Traits.TraitEffectKind.FocusMode) > 0;
        if (!unlocked && isFocusing) FocusButtonBehavior();
        focusButtonObj.SetActive(unlocked);
    }

    private void FocusButtonBehavior()
    {
        RectTransform rect = focusButtonObj.gameObject.GetComponent<RectTransform>();
        if (!isFocusing && service.Effects.Sum(Traits.TraitEffectKind.FocusMode) == 0) return;
        isFocusing = !isFocusing;
        GameManager.Instance.isFocusOn.Value = isFocusing;

        if (isFocusing)
            GameManager.Instance.redSquareManager.ResizableRedSquareGenerater(rect, 170f, -75f);
        else
            GameManager.Instance.redSquareManager.RedSquareRemover(rect);
    }
}
