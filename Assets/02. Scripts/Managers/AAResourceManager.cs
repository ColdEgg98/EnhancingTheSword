using Cysharp.Threading.Tasks;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.UI;

public class AAResourceManager
{
    public Dictionary<string, AsyncOperationHandle<Sprite>> loadhandles = new();

    // [추가] UI Image별 최신 요청 상태를 관리하기 위한 토큰 딕셔너리
    private Dictionary<int, CancellationTokenSource> imageLoadingTokens = new();
    private const string PLACEHOLDER_KEY = "Placeholder";

    public UniTask SetSpriteAsync(IViewable viewable, Image targetImage) =>
        SetSpriteAsync(viewable, targetImage, Color.white);

    internal UniTask SetSpriteAsync(IViewable viewable, Image targetImage, Color tint) =>
        SetSpriteAsync(viewable, targetImage, tint, true);

    internal UniTask SetExactSpriteAsync(IViewable viewable, Image targetImage, Color tint) =>
        SetSpriteAsync(viewable, targetImage, tint, false);

    private async UniTask SetSpriteAsync(IViewable viewable, Image targetImage, Color tint, bool allowFallback)
    {
        if (viewable == null || targetImage == null) return;

        // [핵심 1] 1프레임 깜빡임 방지: 새로운 이미지를 로드하기 전에 기존 스프라이트 비우기
        //targetImage.sprite = null;
        targetImage.color = Color.clear;

        string key = viewable is MaterialItem { AddressID: "Mgold" } ? "MGold" : viewable.AddressableKey;
        if (viewable is MaterialItem { WeaponBox: not null } box)
        {
            key = string.IsNullOrEmpty(box.SpriteAddress) || box.SpriteAddress == PLACEHOLDER_KEY
                ? BoxSpriteAddress(box.WeaponBox.MaxRarity)
                : box.SpriteAddress;
            allowFallback = false;
        }
        if (string.IsNullOrEmpty(key))
        {
            CancelSpriteLoad(targetImage);
            if (!allowFallback) return;
            key = PLACEHOLDER_KEY;
        }

        // [핵심 2] 빠른 연타 시 이전 요청 취소
        int imageId = targetImage.GetInstanceID();
        CancelSpriteLoad(targetImage);

        // 새로운 토큰 발급 및 저장
        var newCts = new CancellationTokenSource();
        imageLoadingTokens[imageId] = newCts;

        // 로딩 시작 (토큰을 넘겨줌)
        try { await LoadSprite(key, targetImage, tint, newCts.Token, allowFallback); }
        finally
        {
            if (imageLoadingTokens.TryGetValue(imageId, out var latest) && latest == newCts)
            {
                imageLoadingTokens.Remove(imageId);
                newCts.Dispose();
            }
        }
    }

    internal static string BoxSpriteAddress(ERarity maximum) => maximum switch
    {
        ERarity.커먼 => "CommonBox",
        ERarity.언커먼 => "UncommonBox",
        ERarity.레어 => "RareBox",
        ERarity.유니크 => "UniqueBox",
        ERarity.크로니클 => "ChronicleBox",
        ERarity.신화 => "MythBox",
        ERarity.마스터 => "MasterBox",
        _ => null
    };

    internal void CancelSpriteLoad(Image image)
    {
        if (image != null && imageLoadingTokens.Remove(image.GetInstanceID(), out var token))
        {
            token.Cancel();
            token.Dispose();
        }
    }

    // [수정] CancellationToken 매개변수 추가
    private async UniTask LoadSprite(string key, Image targetImage, Color tint, CancellationToken token, bool allowFallback)
    {
        if (loadhandles.TryGetValue(key, out var cached) && cached.IsValid())
        {
            if (cached.Status == AsyncOperationStatus.Succeeded)
            {
                // 취소되지 않았다면 적용
                if (!token.IsCancellationRequested && targetImage != null)
                {
                    targetImage.sprite = cached.Result;
                    targetImage.color = tint;
                }
                return;
            }

            if (cached.Status == AsyncOperationStatus.Failed)
            {
                Addressables.Release(cached);
                loadhandles.Remove(key);
            }
            else
            {
                // 로딩 중인 캐시 대기 (취소 시 예외 발생을 막기 위해 SuppressCancellationThrow 사용)
                await UniTask.WaitUntil(() => !cached.IsValid() || cached.IsDone, cancellationToken: token).SuppressCancellationThrow();

                if (token.IsCancellationRequested) return;
                if (cached.IsValid() && cached.Status == AsyncOperationStatus.Succeeded)
                {
                    if (targetImage != null)
                    {
                        targetImage.sprite = cached.Result;
                        targetImage.color = tint;
                    }
                }
                else if (allowFallback && key != PLACEHOLDER_KEY)
                    await LoadSprite(PLACEHOLDER_KEY, targetImage, tint, token, false);
                return;
            }
        }

        var handle = Addressables.LoadAssetAsync<Sprite>(key);
        loadhandles[key] = handle;

        await UniTask.WaitUntil(() => !handle.IsValid() || handle.IsDone, cancellationToken: token).SuppressCancellationThrow();

        // 취소되었다면 UI에 적용하지 않고 즉시 종료 (캐시는 남겨둠)
        if (token.IsCancellationRequested || !handle.IsValid()) return;

        if (handle.Status == AsyncOperationStatus.Succeeded)
        {
            if (targetImage != null)
            {
                targetImage.sprite = handle.Result;
                targetImage.color = tint;
            }
        }
        else
        {
            Debug.LogWarning($"❔ [ResourceManager] AA을 찾을 수 없습니다 : {key}");
            Addressables.Release(handle);
            loadhandles.Remove(key);

            // Placeholder로 폴백
            if (allowFallback && key != PLACEHOLDER_KEY)
                await LoadSprite(PLACEHOLDER_KEY, targetImage, tint, token, false);
            else if (allowFallback)
                Debug.LogError($"❌ [ResourceManager] Placeholder AA도 찾을 수 없습니다.");
        }
    }

    public async UniTask SetSpriteAsync(string addressKey, Image targetImage)
    {
        Weapon viewableInstance = new();
        viewableInstance.AddressID = addressKey;
        await SetSpriteAsync(viewableInstance, targetImage);
    }

    public void ReleaseAllAssets()
    {
        HashSet<string> keys = new();

        string currentEquipKey = null;
        if (GameManager.Instance.currentWeapon.Value != null) currentEquipKey = GameManager.Instance.currentWeapon.Value.AddressID;

        foreach (var handle in loadhandles)
        {
            // 메인 화면의 무기 릴리즈 방지
            if (currentEquipKey != null && currentEquipKey == handle.Key)
                continue;

            keys.Add(handle.Key);
            Addressables.Release(handle.Value);
        }

        foreach (string key in keys)
        {
            loadhandles.Remove(key);
        }

        // [추가] 에셋 해제 시 실행 중인 렌더링(로딩) 작업들 일괄 취소 처리
        foreach (var cts in imageLoadingTokens.Values)
        {
            cts.Cancel();
            cts.Dispose();
        }
        imageLoadingTokens.Clear();
    }
}
