using Coffee.UIExtensions;
using DG.Tweening;
using UnityEngine;

public class EnhancingEffect : MonoBehaviour
{
    [SerializeField] private UIParticle PStartEffect;
    private ParticleSystem startPaticle;

    [SerializeField] private UIParticle PEndEffect;
    private ParticleSystem endPaticle;

    void Awake()
    {
        startPaticle = PStartEffect.GetComponent<ParticleSystem>();
        endPaticle = PEndEffect.GetComponent<ParticleSystem>();
    }

    public void StartEffect()
    {
        if (endPaticle.isPlaying) endPaticle.Stop();
        PStartEffect.Play();
    }

    public void EndEffect()
    {
        if (startPaticle.isPlaying) startPaticle.Stop();
        PEndEffect.Play();
    }

    public void PlaySoulRegen(UnityEngine.UI.Image weapon, GameObject effectPrefab, int lostLevels)
    {
        GameManager.Instance.soundManager.PlayFixedPitchSFX("Break");
        var canvas = weapon.GetComponentInParent<Canvas>().rootCanvas;
        var veil = TraitScreen.Box("검혼 재생성", canvas.transform);
        TraitScreen.Stretch(veil);
        var darkness = veil.gameObject.AddComponent<UnityEngine.UI.Image>();
        darkness.raycastTarget = false;
        darkness.color = new Color(0.06f, 0.02f, 0.10f, 0.58f);
        if (effectPrefab != null) Instantiate(effectPrefab, weapon.transform, false);
        darkness.DOFade(0, 0.25f).SetDelay(0.35f).SetUpdate(true).SetLink(veil.gameObject)
            .OnComplete(() => Destroy(veil.gameObject));
        GameManager.Instance.ShowToast(lostLevels == 0 ? "검혼의 의지 · 단계 유지" : $"검혼의 의지 · {lostLevels}단계 하락");
    }

    public void ShowEndureGrade(UnityEngine.UI.Image weapon)
    {
        if (weapon == null) return;
        var grade = TraitScreen.Text("보정 타격 등급", weapon.transform, TMPro.TMP_Settings.defaultFontAsset,
            "GOOD", 32, TMPro.TextAlignmentOptions.Center);
        grade.color = new Color(0.65f, 1f, 0.75f);
        TraitScreen.Stretch(grade.rectTransform);
        grade.DOFade(0, 0.3f).SetDelay(0.6f).SetUpdate(true).SetLink(grade.gameObject)
            .OnComplete(() => Destroy(grade.gameObject));
    }

    public void StopStartEffect()
    {
        startPaticle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }
}
