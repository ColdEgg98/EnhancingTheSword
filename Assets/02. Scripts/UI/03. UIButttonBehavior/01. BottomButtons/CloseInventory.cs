using UnityEngine;
using UnityEngine.UI;

public class CloseInventory : MonoBehaviour
{
    [SerializeField] private InventoryPresenter presenter;

    private void Awake()
    {
        if (presenter == null)
            presenter = FindAnyObjectByType<InventoryPresenter>(FindObjectsInactive.Include);

        GetComponent<Button>().onClick.AddListener(() =>
        {
            Debug.Log("버튼 클릭 감지됨.");
            if (presenter != null && presenter.gameObject.activeSelf)
                presenter.CloseInventory();
        });
    }
}
