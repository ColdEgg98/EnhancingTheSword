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
    public GameObject SoulBindingEffect => soulBindingVfx;
    private Material _material;
    private int _flashID;
    [SerializeField] private TextMeshProUGUI weaponNameText; // 무기 이름
    [SerializeField] private TextMeshProUGUI probabilityText; // 강화 확률
    [SerializeField] private TextMeshProUGUI InfoText; // 무기 강화 & 판매 정보 표기
    [SerializeField] private TextMeshProUGUI TipText; // 좌상단에 튜토리얼
    [SerializeField] private GameObject TesterButton; // 테스트 헬퍼
    private Weapon weapon;
    private bool isFocus;
    private EnhanceSword enhanceSword;
    private TraitService traitService;
    private bool shownWithProtection;
    private bool shownWarm;

    private void Awake()
    {
        _flashID = Shader.PropertyToID("_FlashAmount");
        _material = targetImage.material;
        SetSubscribe();
    }

    private void Start()
    {
        enhanceSword = FindAnyObjectByType<EnhanceSword>();
        if (enhanceSword != null)
            enhanceSword.OddsReady += ShowAttemptOdds;
        traitService = GameManager.Instance.traitService;
        traitService.Changed += RefreshWeaponInfo;
        targetImage.gameObject.AddComponent<SoulWeaponView>().Initialize(soulBindingVfx, weaponNameText.font);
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
            enhanceSword.OddsReady -= ShowAttemptOdds;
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
        bool warm = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() < GameManager.Instance.currentData?.traitRuntime?.warmUntil;
        if (shownWithProtection != weapon.IsAntiDestruction || warm != shownWarm)
            UpdateWeaponInfo(weapon);
    }

    private void ShowAttemptOdds(Weapon target, EnhancementOdds odds)
    {
        if (ReferenceEquals(weapon, target))
            ShowOdds(target, odds, false);
    }

    private void ShowOdds(Weapon target, EnhancementOdds odds, bool provisional)
    {
        string note = odds.IsGuaranteed ? "\n성공 보장" : provisional ? "\n타격 결과에 따라 변동" : "";
        string destruction = target.IsAntiDestruction ? $"0% (방지 {odds.Destruction:0.##}%)" : $"{odds.Destruction:0.##}%";
        double downgrade = target.Index == 1 ? 0 : odds.Downgrade;
        double maintain = odds.Maintain + (target.Index == 1 ? odds.Downgrade : 0);
        probabilityText.text =
            $"<color=#90E9A4>강화 성공 <b>{odds.Success:0.##}%</b></color>    " +
            $"<color=#A9DEFF>유지 <b>{maintain:0.##}%</b></color>\n" +
            $"<size=75%>하락 {downgrade:0.##}%    파괴 {destruction}{note}</size>";
    }

    private static string GetRarityColor(ERarity rarity) => rarity switch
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
        if (soul?.IsBound(target.InstanceId) == true)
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
                UpdateWeaponInfo(weapon);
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
        probabilityText.gameObject.SetActive(v);
    }

    public async UniTask LoadSprite()
    {
        IViewable viewable = GameManager.Instance.currentWeapon.Value;
        await GameManager.Instance.aAResourceManager.SetSpriteAsync(viewable, targetImage);
    }

    public void UpdateWeaponInfo(Weapon weapon)
    {
        // 파괴
        if (GameManager.Instance.selectWeaponIndex.Value == -1)
        {
            GameManager.Instance.traitService.PresentResult(() =>
                GameManager.Instance.uiManager.UIFactory.ShowNotice("무기가 파괴되었습니다", Color.red));
            return;
        }

        // 판매
        if (GameManager.Instance.selectWeaponIndex.Value == -2 || weapon == null)
            return;

        shownWithProtection = weapon.IsAntiDestruction;
        shownWarm = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() < GameManager.Instance.currentData.traitRuntime?.warmUntil;
        // 강화 가격 계산
        long price = GameManager.Instance.GetEnhancingPrice();
        long salePrice = GameManager.Instance.GetSalePrice(weapon);

        if (weapon.Index == 20)
        {
            probabilityText.text = "마지막 단계에 도달했습니다.";
            InfoText.text = $"무기 강화 금액\n\t-\n" +
                            $"필요 아이템\n\t-\n" +
                            $"무기 판매 가격\n\t{StrUtiity.ToWonFormat(salePrice)}";
            return;
        }
        else if (weapon.Index >= GameManager.Instance.currentData.shopData.anvilLevel * 4)
        {
            probabilityText.text = "모루 레벨이 부족합니다! 상점에서 모루를 강화하세요.";
            InfoText.text = $"무기 강화 금액\n\t-\n" +
                            $"필요 아이템\n\t-\n" +
                            $"무기 판매 가격\n\t{StrUtiity.ToWonFormat(salePrice)}";
            return;
        }

        string colorCode = (isFocus) ? "<color=#FF0000>" : "<color=#FFD700>";
        var preview = GameManager.Instance.GetEnhancementOdds(weapon, EnhanceSword.BonusWithoutMiniGame);
        ShowOdds(weapon, preview, !preview.IsGuaranteed && enhanceSword != null && enhanceSword.CanTriggerMiniGame);

        string tempFormat = $"무기 강화 금액\n\t{StrUtiity.ToWonFormat(price, colorCode)}\n" +
                            $"필요 아이템\n\t{ListToString(weapon.NeedItems)}\n" +
                            $"무기 판매 가격\n\t{StrUtiity.ToWonFormat(salePrice)}";
        InfoText.text = tempFormat;
    }

    private string ListToString(List<int> list)
    {
        string str = (list == null || list.Count == 0) ? "-" : string.Join(",", list);
        return str;
    }
}
