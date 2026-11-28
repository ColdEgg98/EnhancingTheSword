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
    private TextMeshProUGUI amount, prefix, status;
    private RawImage aura;
    private RectTransform absorb;
    private float absorbTime;
    private RectTransform modal;
    private GameObject bindingEffect;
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

    public void Initialize(GameObject effect, TMP_FontAsset labelFont, TMP_Text nameLabel)
    {
        game = GameManager.Instance;
        service = game.traitService;
        forge = FindAnyObjectByType<EnhanceSword>();
        input = FindAnyObjectByType<InputActions>();
        font = labelFont;
        bindingEffect = effect;

        ring = TraitScreen.Box("부활 영혼", transform);
        TraitScreen.Stretch(ring);
        var auraRect = TraitScreen.Box("영겁의 오라", ring);
        TraitScreen.Stretch(auraRect);
        aura = auraRect.gameObject.AddComponent<RawImage>();
        aura.raycastTarget = false;
        var fx = effect.GetComponent<SoulBindingVfx>();
        aura.material = fx.GlowMaterial;
        aura.texture = fx.GlowMaterial.mainTexture;
        aura.color = new Color(1f, 1f, 1f, 0.45f);
        status = TraitScreen.Text("특성 상태", transform.parent, font, "", 18, TextAlignmentOptions.Center);
        var statusRect = status.rectTransform;
        statusRect.anchorMin = statusRect.anchorMax = new Vector2(0.5f, 0.88f);
        statusRect.sizeDelta = new Vector2(490, 64);
        status.gameObject.AddComponent<TraitStatusView>().Initialize(status);
        prefix = TraitScreen.Text("영혼 수식어", nameLabel.transform, font, "", 20, TextAlignmentOptions.Right);
        var rect = prefix.rectTransform;
        rect.anchorMin = new Vector2(-0.6f, 0);
        rect.anchorMax = new Vector2(0, 1);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        prefix.color = violet;
        amount = TraitScreen.Text("부활 진행", ring, font, "", 20, TextAlignmentOptions.Center);
        rect = amount.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.16f);
        rect.sizeDelta = new Vector2(120, 35);
        service.Changed += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (service != null) service.Changed -= Refresh;
        if (status != null) Destroy(status.gameObject);
        if (prefix != null) Destroy(prefix.gameObject);
        if (modal != null) CloseModal();
    }

    private void OnDisable()
    {
        CancelHold();
        CancelAbsorption();
        if (modal != null) CloseModal();
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (pointer.HasValue || e.button != PointerEventData.InputButton.Left || !CanInteract()) return;
        pointer = e.pointerId;
        pressedAt = Time.unscaledTime;
        pressedWeapon = game.currentWeapon.Value;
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
        pointer = null;
        pressedWeapon = null;
    }

    private void Update()
    {
        if (game == null) return;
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
        if (Time.unscaledTime - pressedAt < HoldSeconds) return;
        var weapon = pressedWeapon;
        CancelHold();

        var soul = game.currentData.soulWeapon;
        if (soul?.IsBound(weapon.InstanceId) == true)
            ShowDialog($"영혼의 역사\n부활 {soul.revivals}회\n{(soul.Evolved ? "진화 완료" : "진화 전")}", null);
        else if (soul?.weaponId != null)
            ShowDialog("귀속을 변경하면 이전 무기의 역사·진화·부활 대기가 사라집니다.", () => Bind(weapon));
        else
            Bind(weapon);
    }

    private void Bind(Weapon weapon)
    {
        if (!CanInteract() || game.currentWeapon.Value != weapon || !service.TryBind(weapon)) return;
        if (bindingEffect != null) Instantiate(bindingEffect, transform, false).transform.SetAsLastSibling();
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
        if (confirm != null) AddButton("귀속 변경", 85, () => { CloseModal(); confirm(); });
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

    private void CloseModal()
    {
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
                particle.material = bindingEffect.GetComponent<SoulBindingVfx>().GlowMaterial;
                particle.texture = particle.material.mainTexture;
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
        prefix.text = bound ? (soul.Evolved ? "[영겁의]" : "[영혼의]") : "";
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
