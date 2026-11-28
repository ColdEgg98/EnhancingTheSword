using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UniRx;

public class StrikePoint : MonoBehaviour, IMiniGame
{
    [SerializeField] private StrikePointView strikePointUI;
    [SerializeField] private InputActions inputActions;
    private UniTaskCompletionSource<bool> tcs; // UniTask 전용으로 변경

    private void Awake()
    {
        strikePointUI.isTimeOver
            .Subscribe(b =>
            {
                if (b)
                {
                    tcs?.TrySetResult(false);
                }
            })
            .AddTo(this)
            .AddTo(strikePointUI);
    }

    public UniTask<MiniGameResult> Play() => Play(null);

    public async UniTask<MiniGameResult> Play(PendingEnhancement attempt)
    {
        if (attempt != null && System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() >= attempt.startedAt + 5000)
            return new MiniGameResult { isPlayed = true, grade = MiniGameGrade.Miss };
        inputActions.SwitchToMiniGameMap();
        tcs = new UniTaskCompletionSource<bool>();
        inputActions.Actions.MiniGame.StrikePoint.performed += OnClickPoint;
        try
        {
            strikePointUI.gameObject.SetActive(true);
            if (attempt != null) strikePointUI.RestoreAttempt(attempt);
            bool clicked = await tcs.Task.AttachExternalCancellation(destroyCancellationToken);
            return clicked ? EvaluateResult(strikePointUI.hitPoint) :
                new MiniGameResult { isPlayed = true, grade = MiniGameGrade.Miss };
        }
        finally
        {
            if (inputActions != null)
            {
                inputActions.Actions.MiniGame.StrikePoint.performed -= OnClickPoint;
                inputActions.SwitchToForgeMap();
            }
            if (strikePointUI != null) strikePointUI.gameObject.SetActive(false);
            tcs = null;
        }
    }

    private MiniGameResult EvaluateResult(float hitPoint)
    {
        MiniGameResult result = new() { isPlayed = true };

        (float pointX, float halfWidth) = strikePointUI.GetPointValues();
        float leftPoint = pointX - halfWidth;
        float rightPoint = pointX + halfWidth;

        result.grade = (hitPoint > leftPoint && hitPoint < rightPoint) ? MiniGameGrade.Perfect : MiniGameGrade.Miss;

        return result;
    }

    private void OnClickPoint(InputAction.CallbackContext context)
    {
        // 이미 완료된 Task에 중복 셋팅되는 것을 방지
        tcs?.TrySetResult(true);
    }
}