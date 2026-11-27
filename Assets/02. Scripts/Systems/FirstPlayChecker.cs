using UnityEngine;

public class FirstPlayChecker : MonoBehaviour
{
    void Start()
    {
        if (GameManager.Instance.saveDataManager.wrapperPreviewData == null)
            GameManager.Instance.saveDataManager.Init();
    }
}
