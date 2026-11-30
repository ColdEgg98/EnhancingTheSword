using TMPro;
using Traits;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class SoulWeaponView : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IPointerExitHandler, IBeginDragHandler, IDragHandler
{
    private const float HoldSeconds = 0.5f;
    private readonly Color violet = new(0.72f, 0.45f, 0.97f);
    private TraitService service;
    private GameManager game;
    private EnhanceSword forge;
    private TMP_FontAsset font;
    private RectTransform ring;
    private Image[] segments;
    private TextMeshProUGUI amount;
    private RawImage aura;
    private RectTransform absorb;
    private float absorbTime;
    private RectTransform modal;
    private GameObject bindingEffect;
    private SoulBindingVfxController bindingVfx;
    private RectTransform weaponRect;
    private System.Action refreshWeaponName;
    private Weapon confirmationWeapon;
    private Weapon presentingWeapon;
    private Weapon effectWeapon;
    private int displayedUnits;
    private int displayedRevivals;
    private bool hydrated;
    private string displayedId;
    private int? pointer;
    private bool animateGauge;
    private int firstUnits, finalUnits, requiredSouls;
    private bool presentRevival;
    private int lastFilled;
    private bool arrived;
    private float pressedAt;
    private Weapon pressedWeapon;

    private InputActions input;

    public void Initialize(GameObject effect, TMP_FontAsset labelFont, System.Action refreshName)
    {
        game = GameManager.Instance;
        service = game.traitService;
        forge = FindAnyObjectByType<EnhanceSword>();
        input = FindAnyObjectByType<InputActions>();
        font = labelFont;
        bindingEffect = effect;
        weaponRect = (RectTransform)transform;
        refreshWeaponName = refreshName;

        ring = TraitScreen.Box("부활 영혼", transform);
        TraitScreen.Stretch(ring);
        var auraRect = TraitScreen.Box("영겁의 오라", ring);
        TraitScreen.Stretch(auraRect);
        aura = auraRect.gameObject.AddComponent<RawImage>();
        aura.raycastTarget = false;
        var glowMaterial = effect != null ? effect.GetComponent<SoulBindingVfxController>().GlowMaterial : null;
        if (glowMaterial != null)
        {
            aura.material = glowMaterial;
            aura.texture = glowMaterial.mainTexture;
        }
        aura.color = new Color(1f, 1f, 1f, 0.45f);
        amount = TraitScreen.Text("부활 진행", ring, font, "", 20, TextAlignmentOptions.Center);
        var rect = amount.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.16f);
        rect.sizeDelta = new Vector2(120, 35);
        service.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (service != null) service.Changed -= Refresh;
        if (bindingVfx != null) bindingVfx.Completed -= EndBindingPresentation;
        if (modal != null) CloseModal();
    }

    private void OnDisable()
    {
        CancelHold();
        ResetBindingPresentation();
        CancelAbsorption();
        if (modal != null) CloseModal();
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (pointer.HasValue || e.button != PointerEventData.InputButton.Left || !CanInteract()) return;
        pointer = e.pointerId;
        pressedAt = Time.unscaledTime;
        pressedWeapon = game.currentWeapon.Value;
        if (game.currentData.soulWeapon?.IsBound(pressedWeapon.InstanceId) != true)
        {
            var effect = GetBindingVfx();
            EndBindingPresentation();
            if (effect != null)
            {
                effectWeapon = pressedWeapon;
                effect.Begin(weaponRect, HoldSeconds);
            }
        }
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (pointer == e.pointerId) CancelHold();
    }

    public void OnPointerExit(PointerEventData e) => OnPointerUp(e);
    public void OnBeginDrag(PointerEventData e) => OnPointerUp(e);
    public void OnDrag(PointerEventData e) => OnPointerUp(e);

    private bool CanInteract() => service != null && service.Effects.CanBindSoul &&
        game.currentWeapon.Value != null && (forge == null || !forge.isEnhancing) && modal == null;

    private void CancelHold()
    {
        if (pointer.HasValue && bindingVfx != null) bindingVfx.Cancel();
        pointer = null;
        pressedWeapon = null;
    }

    private void Update()
    {
        if (game == null) return;
        if (confirmationWeapon != null && confirmationWeapon != game.currentWeapon.Value)
            CloseModal();
        if (effectWeapon != null && effectWeapon != game.currentWeapon.Value)
            ResetBindingPresentation();
        if (animateGauge)
        {
            absorbTime += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(absorbTime / 0.30f);
            if (absorb != null)
                absorb.anchoredPosition = Vector2.Lerp(new Vector2(88, 48), Vector2.zero, t) +
                    Vector2.up * (Mathf.Sin(t * Mathf.PI) * 35);
            if (!arrived && t >= 1)
            {
                arrived = true;
                game.soundManager.PlayFixedPitchSFX("SoulAbsorb");
                if (absorb != null) Destroy(absorb.gameObject);
                absorb = null;
            }
            if (arrived)
            {
                int units = Mathf.Min(finalUnits, firstUnits + 1 + Mathf.FloorToInt((absorbTime - 0.30f) * 30f));
                if (units != lastFilled)
                {
                    lastFilled = units;
                    RenderGauge(requiredSouls, units);
                    if ((units - 1) / 3 != (Mathf.Max(0, units - 2)) / 3 || units == finalUnits)
                        game.soundManager.PlayFixedPitchSFX("SoulCharge");
                }
                if (units == finalUnits)
                {
                    animateGauge = false;
                    if (presentRevival) NotifyRevival();
                    Refresh();
                }
            }
        }
        if (!pointer.HasValue) return;
        var data = EventSystem.current?.currentInputModule;
        if (data == null || !CanInteract() || pressedWeapon != game.currentWeapon.Value) { CancelHold(); return; }
        float progress = (Time.unscaledTime - pressedAt) / HoldSeconds;
        if (bindingVfx != null && game.currentData.soulWeapon?.IsBound(pressedWeapon.InstanceId) != true)
            bindingVfx.SetProgress(progress);
        if (progress < 1f) return;
        var weapon = pressedWeapon;
        pointer = null;
        pressedWeapon = null;

        var soul = game.currentData.soulWeapon;
        if (soul?.IsBound(weapon.InstanceId) == true)
        {
            if (bindingVfx != null) bindingVfx.Cancel();
            ShowDialog($"영혼의 역사\n부활 {soul.revivals}회\n{(soul.Evolved ? "진화 완료" : "진화 전")}", null);
        }
        else if (soul?.weaponId != null)
        {
            confirmationWeapon = weapon;
            ShowDialog("귀속을 변경하면 이전 무기의 역사·진화·부활 대기가 사라집니다.", () => Bind(weapon));
        }
        else
            Bind(weapon);
    }

    private void Bind(Weapon weapon)
    {
        if (!CanInteract() || game.currentWeapon.Value != weapon)
        {
            if (bindingVfx != null) bindingVfx.Cancel();
            return;
        }

        // TryBind publishes the saved state synchronously. Hold the nameplate until the flash finishes.
        if (bindingVfx != null && bindingVfx.IsHolding) presentingWeapon = weapon;
        if (service.TryBind(weapon))
        {
            if (bindingVfx != null) bindingVfx.Confirm();
        }
        else
        {
            if (bindingVfx != null) bindingVfx.Cancel();
            EndBindingPresentation();
        }
    }

    public bool IsPresentingBinding(Weapon weapon) => presentingWeapon != null && presentingWeapon == weapon;

    public void PlayRegeneration()
    {
        if (presentingWeapon != null || pointer.HasValue || confirmationWeapon != null) return;
        var effect = GetBindingVfx();
        if (effect == null) return;
        effectWeapon = game.currentWeapon.Value;
        effect.PlayPreview(weaponRect);
    }

    private SoulBindingVfxController GetBindingVfx()
    {
        if (bindingEffect == null) return null;
        if (bindingVfx == null)
        {
            bindingVfx = Instantiate(bindingEffect, transform, false).GetComponent<SoulBindingVfxController>();
            bindingVfx.Completed += EndBindingPresentation;
        }
        return bindingVfx;
    }

    private void ResetBindingPresentation()
    {
        effectWeapon = null;
        if (bindingVfx != null) bindingVfx.ResetEffect();
        EndBindingPresentation();
    }

    private void EndBindingPresentation()
    {
        if (presentingWeapon == null) return;
        presentingWeapon = null;
        refreshWeaponName?.Invoke();
    }

    private void ShowDialog(string text, System.Action confirm)
    {
        var canvas = GetComponentInParent<Canvas>().rootCanvas;
        modal = TraitScreen.Box("영혼 확인", canvas.transform);
        TraitScreen.Stretch(modal);
        modal.gameObject.AddComponent<Canvas>().overrideSorting = true;
        modal.GetComponent<Canvas>().sortingOrder = 205;
        modal.gameObject.AddComponent<GraphicRaycaster>();
        modal.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.85f);
        var label = TraitScreen.Text("안내", modal, font, text, 24, TextAlignmentOptions.Center);
        TraitScreen.Stretch(label.rectTransform, 20, 20, 80, 20);
        AddButton(confirm == null ? "닫기" : "취소", confirm == null ? 0 : -85, CloseModal);
        if (confirm != null) AddButton("귀속 변경", 85, () => { CloseModal(true); confirm(); });
        input?.SetTraitScreenOpen(true);
    }

    private void AddButton(string caption, float x, UnityEngine.Events.UnityAction click)
    {
        var rect = TraitScreen.Box(caption, modal);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.30f);
        rect.anchoredPosition = new Vector2(x, 0);
        rect.sizeDelta = new Vector2(140, 56);
        rect.gameObject.AddComponent<Image>().color = new Color(0.27f, 0.17f, 0.36f);
        rect.gameObject.AddComponent<Button>().onClick.AddListener(click);
        TraitScreen.Stretch(TraitScreen.Text("Label", rect, font, caption, 21, TextAlignmentOptions.Center).rectTransform);
    }

    private void CloseModal() => CloseModal(false);

    private void CloseModal(bool confirming)
    {
        if (!confirming && confirmationWeapon != null && bindingVfx != null)
            bindingVfx.Cancel();
        confirmationWeapon = null;
        modal.gameObject.SetActive(false);
        Destroy(modal.gameObject);
        modal = null;
        input?.SetTraitScreenOpen(false);
    }

    private void Refresh()
    {
        var soul = game.currentData?.soulWeapon;
        var target = game.currentWeapon.Value;
        bool sameBinding = hydrated && displayedId != null && displayedId == soul?.weaponId;
        if (!sameBinding || (!soul.waiting && !presentRevival && soul.revivals == displayedRevivals))
            CancelAbsorption();
        if (sameBinding && (soul.units > displayedUnits || soul.revivals > displayedRevivals))
        {
            CancelAbsorption();
            presentRevival = soul.revivals > displayedRevivals;
            if (isActiveAndEnabled)
            {
                requiredSouls = SoulWeaponState.RequiredUnits((int)game.currentData.myWeapons[0].Rarity) / 3;
                firstUnits = displayedUnits;
                finalUnits = presentRevival ? 3 * requiredSouls : soul.units;
                lastFilled = firstUnits;
                absorb = TraitScreen.Box("영혼 흡수", transform);
                absorb.sizeDelta = new Vector2(32, 32);
                var particle = absorb.gameObject.AddComponent<RawImage>();
                if (bindingEffect != null)
                {
                    particle.material = bindingEffect.GetComponent<SoulBindingVfxController>().GlowMaterial;
                    particle.texture = particle.material.mainTexture;
                }
                particle.raycastTarget = false;
                animateGauge = true;
                absorbTime = 0;
                arrived = false;
            }
            else if (presentRevival) NotifyRevival();
        }
        hydrated = true;
        displayedId = soul?.weaponId;
        displayedUnits = soul?.units ?? 0;
        displayedRevivals = soul?.revivals ?? 0;
        bool bound = soul != null && target != null && soul.IsBound(target.InstanceId);
        aura.gameObject.SetActive(bound && soul.Evolved);
        if (animateGauge) { RenderGauge(requiredSouls, lastFilled); return; }
        bool waiting = soul?.waiting == true;
        amount.gameObject.SetActive(waiting);
        if (!waiting)
        {
            if (segments != null) foreach (var segment in segments) segment.transform.parent.gameObject.SetActive(false);
            return;
        }
        int count = SoulWeaponState.RequiredUnits((int)game.currentData.myWeapons[0].Rarity) / 3;
        RenderGauge(count, soul.units);
    }

    private void CancelAbsorption()
    {
        animateGauge = false;
        presentRevival = false;
        if (absorb != null) Destroy(absorb.gameObject);
        absorb = null;
    }

    private void NotifyRevival()
    {
        game.soundManager.PlayFixedPitchSFX("SoulRevive");
        game.ShowNotice(game.currentData.soulWeapon?.revivals == 10 ? "영혼의 진화 · 영겁의 영혼으로 깨어났습니다." : "영혼 무기가 부활했습니다.");
        presentRevival = false;
    }

    private void RenderGauge(int count, int units)
    {
        amount.gameObject.SetActive(true);
        if (segments == null || segments.Length != count)
        {
            if (segments != null) foreach (var segment in segments) Destroy(segment.transform.parent.gameObject);
            segments = new Image[count];
            for (int i = 0; i < count; i++)
            {
                var rect = TraitScreen.Box("영혼 칸", ring);
                float angle = 2 * Mathf.PI * i / count;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f + 0.4f * Mathf.Sin(angle), 0.5f + 0.4f * Mathf.Cos(angle));
                rect.sizeDelta = new Vector2(7, 20);
                rect.localRotation = Quaternion.Euler(0, 0, -360f * i / count);
                rect.gameObject.AddComponent<Image>().color = new Color(0.23f, 0.15f, 0.3f);
                var fill = TraitScreen.Box("충전", rect);
                TraitScreen.Stretch(fill);
                var image = fill.gameObject.AddComponent<Image>();
                image.color = violet;
                image.raycastTarget = false;
                rect.GetComponent<Image>().raycastTarget = false;
                segments[i] = image;
            }
        }
        for (int i = 0; i < count; i++)
        {
            segments[i].transform.parent.gameObject.SetActive(true);
            segments[i].gameObject.SetActive(true);
            segments[i].rectTransform.anchorMax = new Vector2(1, Mathf.Clamp01((units - 3 * i) / 3f));
        }
        amount.text = $"{units / 3} / {count}";
    }
}
