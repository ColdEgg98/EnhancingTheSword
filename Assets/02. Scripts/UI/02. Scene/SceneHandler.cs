using System.Collections.Generic;
using TMPro;
using UniRx;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using Cysharp.Threading.Tasks;

public class SceneHandler : MonoBehaviour
{
    [Header("UI Elements")]
    [SerializeField] private Image targetImage; // 무기 이미지
    [SerializeField] private GameObject soulBindingVfx;
    private SoulWeaponView soulWeaponView;
    private Material _material;
    private int _flashID;
    [SerializeField] private TextMeshProUGUI weaponNameText; // 무기 이름
    [SerializeField] private TextMeshProUGUI probabilityText; // 강화 확률
    [SerializeField] private TraitNodeView probabilityTraitCard;
    [SerializeField] private TextMeshProUGUI InfoText; // 무기 강화 & 판매 정보 표기
    [SerializeField] private TextMeshProUGUI TipText; // 좌상단에 튜토리얼
    [SerializeField] private GameObject TesterButton; // 테스트 헬퍼
    private Weapon weapon;
    private bool isFocus;
    private EnhanceSword enhanceSword;
    private TraitService traitService;
    private bool shownWithProtection;
    private EnhancementProbabilityView probabilityView;
    private EnhancementProbability attemptProbability, previewProbability;
    private Weapon attemptWeapon;
    private UserData attemptData;
    private long nextProbabilityBoundary;
    private bool refreshPending;
    private bool compactInfo;
    private string cost, materials, resale;

    private void Awake()
    {
        _flashID = Shader.PropertyToID("_FlashAmount");
        _material = targetImage.material;
        probabilityView = gameObject.AddComponent<EnhancementProbabilityView>();
        probabilityView.Initialize(probabilityText, probabilityTraitCard);
        SetSubscribe();
    }

    private void Start()
    {
        enhanceSword = FindAnyObjectByType<EnhanceSword>();
        if (enhanceSword != null)
        {
            enhanceSword.ProbabilityReady += ShowAttemptOdds;
            enhanceSword.ProbabilityFinished += FinishAttemptOdds;
        }
        traitService = GameManager.Instance.traitService;
        traitService.Changed += RefreshWeaponInfo;
        soulWeaponView = targetImage.gameObject.AddComponent<SoulWeaponView>();
        soulWeaponView.Initialize(soulBindingVfx, weaponNameText.font, RefreshWeaponInfo);
        RefreshWeaponInfo();
        GameManager.Instance.uiManager.TipTextAppend("강화 하기 (Space)");
        GameManager.Instance.uiManager.TipTextAppend("가방 열기 (E)");
        GameManager.Instance.uiManager.TipTextAppend("판매 (S)");
#if UNITY_EDITOR
        TesterButton.SetActive(true);
#endif
    }

    private void OnDestroy()
    {
        if (enhanceSword != null)
        {
            enhanceSword.ProbabilityReady -= ShowAttemptOdds;
            enhanceSword.ProbabilityFinished -= FinishAttemptOdds;
        }
        if (traitService != null)
            traitService.Changed -= RefreshWeaponInfo;
    }

    private void RefreshWeaponInfo()
    {
        if (weapon == null) return;
        UpdateWeaponName(weapon);
        UpdateWeaponInfo(weapon);
    }

    private void LateUpdate()
    {
        if (weapon == null) return;
        bool small = PhoneLayout.CompactText;
        if (small != compactInfo)
        {
            compactInfo = small;
            InfoText.fontSizeMax = small ? 32 : 25;
            if (cost != null) DisplayCosts(cost, materials, resale);
        }
        long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        if (refreshPending || shownWithProtection != weapon.IsAntiDestruction || now >= nextProbabilityBoundary)
            UpdateWeaponInfo(weapon);
    }

    private void ShowAttemptOdds(Weapon target, EnhancementProbability probability)
    {
        if (ReferenceEquals(weapon, target))
        {
            attemptData = GameManager.Instance.currentData;
            attemptWeapon = target;
            attemptProbability = probability;
            probabilityView.Show(probability, previewProbability);
        }
    }

    private void FinishAttemptOdds()
    {
        attemptWeapon = null;
        attemptData = null;
        attemptProbability = null;
        refreshPending = true;
    }

    internal static string GetRarityColor(ERarity rarity) => rarity switch
    {
        ERarity.언커먼 => "#8DE898",
        ERarity.레어 => "#81BCFF",
        ERarity.유니크 => "#D0A4FF",
        ERarity.크로니클 => "#FFC477",
        ERarity.신화 => "#FF6262",
        ERarity.마스터 => "#FFE477",
        _ => "#FFFFFF"
    };

    private void UpdateWeaponName(Weapon target)
    {
        var soul = GameManager.Instance.currentData?.soulWeapon;
        string prefix = "";
        if (soul?.IsBound(target.InstanceId) == true &&
            (soulWeaponView == null || !soulWeaponView.IsPresentingBinding(target)))
        {
            string title = soul.Evolved ? "[영겁의]" : "[영혼의]";
            prefix = $"<color=#D8BBFF><size=84%>{title}</size></color> ";
        }

        weaponNameText.text = $"{prefix}<b>{target.WeaponName}</b> " +
            $"<color={GetRarityColor(target.Rarity)}><size=84%>({target.Rarity})</size></color>";
    }

    private void SetSubscribe()
    {
        GameManager.Instance.currentWeapon
            .Subscribe(weapon =>
            {
                if (weapon == null)
                {
                    GameObjectsSetActive(false);
                }
                else
                {
                    LoadSprite().Forget();
                    UpdateWeaponName(weapon);
                    GameObjectsSetActive(true);
                }

                // 무기 정보(강화 비용 등) 갱신
                this.weapon = weapon;
                refreshPending = true;
            })
            .AddTo(this);

        // 인벤토리 등 무기 변경시 스프라이트 변경
        GameManager.Instance.selectWeaponIndex
            .Subscribe(index =>
            {
                if (GameManager.Instance.selectWeaponIndex.Value <= -1)
                {
                    GameManager.Instance.currentWeapon.Value = null;
                    return;
                }
                // 강화 중 무기 변경 시 연출 초기화
                _material.DOKill();
                _material.SetFloat(_flashID, 0f);

                if (GameManager.Instance.currentData.myWeapons.Count > index)
                    GameManager.Instance.currentWeapon.Value = GameManager.Instance.currentData.myWeapons[index];
            })
            .AddTo(this);

        // focus 켰을 때 UI 갱신
        GameManager.Instance.isFocusOn
            .Subscribe(boolean =>
            {
                isFocus = GameManager.Instance.FocusEnabled;
                UpdateWeaponInfo(weapon);
            })
            .AddTo(this);

        // 좌상단 팁 뜨는거 관리
        GameManager.Instance.uiManager.tipList
            .ObserveCountChanged()
            .Subscribe(_ =>
            {
                string stringFormat = string.Join("\n", GameManager.Instance.uiManager.tipList);
                TipText.text = stringFormat;
            })
            .AddTo(this);
    }

    private void GameObjectsSetActive(bool v)
    {
        targetImage.gameObject.SetActive(v);
        weaponNameText.gameObject.SetActive(v);
        InfoText.gameObject.SetActive(v);
        if (!v)
            probabilityView.ShowUnavailable(null);
    }

    public async UniTask LoadSprite()
    {
        IViewable viewable = GameManager.Instance.currentWeapon.Value;
        await GameManager.Instance.aAResourceManager.SetSpriteAsync(viewable, targetImage);
    }

    public void UpdateWeaponInfo(Weapon weapon)
    {
        var game = GameManager.Instance;
        if (weapon == null || !ReferenceEquals(this.weapon, weapon) || game.selectWeaponIndex.Value < 0)
            return;

        refreshPending = false;
        long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var runtime = game.currentData.traitRuntime;
        nextProbabilityBoundary = runtime == null ? long.MaxValue :
            now < runtime.warmUntil ? runtime.warmUntil :
            now < runtime.warmReadyAt ? runtime.warmReadyAt : long.MaxValue;
        shownWithProtection = weapon.IsAntiDestruction;
        // 강화 가격 계산
        long price = GameManager.Instance.GetEnhancingPrice();
        long salePrice = GameManager.Instance.GetSalePrice(weapon);

        if (weapon.Index >= 20)
        {
            probabilityView.ShowUnavailable("마지막 단계에 도달했습니다.");
            DisplayCosts("-", "-", StrUtiity.ToWonFormat(salePrice));
            return;
        }
        else if (weapon.Index >= GameManager.Instance.currentData.shopData.anvilLevel * 4)
        {
            probabilityView.ShowUnavailable("모루 레벨이 부족합니다!\n상점에서 모루를 강화하세요.");
            DisplayCosts("-", "-", StrUtiity.ToWonFormat(salePrice));
            return;
        }
        else if (game.currentData.soulWeapon?.waiting == true && game.selectWeaponIndex.Value == 0)
        {
            probabilityView.ShowUnavailable("영혼 무기가 부활을 기다리고 있습니다.");
            DisplayCosts("-", "-", "-");
            return;
        }

        string colorCode = (isFocus) ? "<color=#FF0000>" : "<color=#FFD700>";
        var preview = game.GetAttemptOdds(weapon, EnhanceSword.BonusWithoutMiniGame, now);
        previewProbability = EnhancementProbability.Capture(game, weapon, preview, now);
        var currentAttempt = ReferenceEquals(attemptWeapon, weapon) && ReferenceEquals(attemptData, game.currentData)
            ? attemptProbability : null;
        probabilityView.Show(currentAttempt ?? previewProbability, previewProbability);

        DisplayCosts(StrUtiity.ToWonFormat(price, colorCode), ListToString(weapon.NeedItems),
            StrUtiity.ToWonFormat(salePrice));
    }

    private void DisplayCosts(string price, string items, string sale)
    {
        (cost, materials, resale) = (price, items, sale);
        InfoText.text = compactInfo
            ? $"강화  {price}\n재료  {items}\n판매  {sale}"
            : $"무기 강화 금액\n\t{price}\n필요 아이템\n\t{items}\n무기 판매 가격\n\t{sale}";
    }

    private string ListToString(List<int> list)
    {
        string str = (list == null || list.Count == 0) ? "-" : string.Join(",", list);
        return str;
    }
}
