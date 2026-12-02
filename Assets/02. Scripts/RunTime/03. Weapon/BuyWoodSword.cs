using UnityEngine;
using UnityEngine.UI;
using UniRx;
using UniRx.Triggers;
using System;

public class BuyWoodSword : MonoBehaviour
{
    Button _btn;

    void Awake()
    {
        _btn = GetComponent<Button>();
        _btn.onClick.AddListener(BuySword);

        _btn.OnPointerDownAsObservable()
            .SelectMany(_ =>
                Observable.Timer(TimeSpan.FromSeconds(.5f), TimeSpan.FromSeconds(0.1f))
                .TakeUntil(_btn.OnPointerUpAsObservable())
            )
            .Subscribe(_ =>
            {
                BuySword();
            })
            .AddTo(this);
    }

    private void BuySword()
    {
        if (GameManager.Instance.currentData.myWeapons.Count < WeaponInventoryModel.SlotCount)
        {
            long swordPrice = 10000;
            if (GameManager.Instance.gold.Value < swordPrice)
            {
                GameManager.Instance.uiManager.UIFactory.ShowNotice("골드가 부족합니다.", Color.white);
                return;
            }
            var game = GameManager.Instance;
            if (!game.traitService.TrySaveAction(() =>
            {
                game.gold.Value -= swordPrice;
                game.userDataManager.AddOwnedWeapon(game.allOfWeaponDictionary[1]);
            }))
            {
                game.ShowNotice("목검 구매를 저장하지 못했습니다.");
                return;
            }

            // 진동 피드백
#if UNITY_ANDROID || UNITY_IOS || UNITY_EDITOR
            Handheld.Vibrate();
#endif

            GameManager.Instance.ShowToast($"목검을 구매했습니다.\n{StrUtiity.ToWonFormat(swordPrice)}를 사용했습니다.");
        }
        else
        {
            GameManager.Instance.uiManager.UIFactory.ShowNotice("인벤토리가 가득 찼습니다.");
        }
    }
}
