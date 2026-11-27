using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class OpeningDirection : MonoBehaviour
{
    [SerializeField] private TextAsset openingLine;
    [SerializeField] private TextMeshProUGUI lineText;
    [SerializeField] private CanvasGroup coverCanvas;
    [SerializeField] private CanvasGroup textCanvas;

    [Header("Typing Settings")]
    [SerializeField] private float charInterval = 0.05f;
    [SerializeField] private float lineInterval = 1.5f;

    [Header("Fade Settings")]
    [SerializeField] private float fadeInDuration = 1.0f;
    [SerializeField] private float fadeOutDuration = 2.0f;

    [Header("Scene Settings")]
    [SerializeField] private int nextSceneIndex = 3;

    private OpeningData openingData;
    private Coroutine openingSequence;
    private Sequence fadeSequence;
    private bool isLoadingNextScene;

    private void Awake()
    {
        if (openingLine == null)
        {
            Debug.LogError("OpeningLine (TextAsset)이 인스펙터에 할당되지 않았습니다.");
            return;
        }

        openingData = JsonUtility.FromJson<OpeningData>(openingLine.text);

        if (openingData == null || openingData.lines == null)
            Debug.LogError("JSON 파싱에 실패했거나 lines 데이터가 비어있습니다.");

        coverCanvas.alpha = 1f;
        textCanvas.alpha = 0f;
    }

    private void Start()
    {
        if (!isLoadingNextScene && openingData?.lines != null)
            openingSequence = StartCoroutine(RunOpeningSequence());
    }

    public void SkipOpening()
    {
        if (openingSequence != null)
        {
            StopCoroutine(openingSequence);
            openingSequence = null;
        }

        fadeSequence?.Kill();
        fadeSequence = null;
        LoadNextScene();
    }

    private IEnumerator RunOpeningSequence()
    {
        fadeSequence = DOTween.Sequence()
            .Join(coverCanvas.DOFade(0f, fadeInDuration))
            .Join(textCanvas.DOFade(1f, fadeInDuration))
            .SetEase(Ease.InOutSine);
        yield return fadeSequence.WaitForCompletion(true);
        fadeSequence = null;
        coverCanvas.blocksRaycasts = false;

        lineText.text = string.Empty;
        var charDelay = new WaitForSeconds(charInterval);
        var lineDelay = new WaitForSeconds(lineInterval);
        foreach (string line in openingData.lines)
        {
            foreach (char character in line)
            {
                lineText.text += character;
                yield return charDelay;
            }

            yield return lineDelay;
            lineText.text = string.Empty;
        }

        coverCanvas.blocksRaycasts = true;
        fadeSequence = DOTween.Sequence()
            .Join(coverCanvas.DOFade(1f, fadeOutDuration))
            .Join(textCanvas.DOFade(0f, fadeOutDuration))
            .SetEase(Ease.InSine);
        yield return fadeSequence.WaitForCompletion(true);
        fadeSequence = null;
        openingSequence = null;

        LoadNextScene();
    }

    private void LoadNextScene()
    {
        if (isLoadingNextScene)
            return;

        isLoadingNextScene = true;
        SceneManager.LoadSceneAsync(nextSceneIndex);
    }

    private void OnDestroy()
    {
        fadeSequence?.Kill();
    }
}

[System.Serializable]
public class OpeningData
{
    public string[] lines;
}
