using UnityEngine;

namespace Expedition
{
    public sealed class ExpeditionBattle : MonoBehaviour
    {
        [SerializeField] private Captain captain;
        [SerializeField] private Slime slime;
        [SerializeField] private Transform captainHealth;
        [SerializeField] private Transform slimeHealth;
        [SerializeField] private SpriteRenderer background;
        [SerializeField] private Camera battleCamera;
        private float restartAt;

        private float lastAspect;
        private float barHalfWidth;

        private void Start()
        {
            barHalfWidth = captainHealth.GetComponent<SpriteRenderer>().sprite.bounds.extents.x;
            BeginRound();
        }

        private void BeginRound()
        {
            captain.ResetRound(0.4f);
            slime.ResetRound(0.9f);
            restartAt = 0;
        }

        private void FitBackground()
        {
            float aspect = battleCamera.aspect;
            if (Mathf.Approximately(aspect, lastAspect)) return;
            lastAspect = aspect;
            float height = Mathf.Max(4.8f, 3.5f / aspect);
            battleCamera.orthographicSize = height / 2;
            // The path is 19% below the image center. Keep the feet on it at every aspect ratio.
            Vector3 cameraPosition = battleCamera.transform.position;
            cameraPosition.y = height * 0.19f - 0.9f;
            battleCamera.transform.position = cameraPosition;
            Vector3 size = background.sprite.bounds.size;
            float scale = Mathf.Max(height / size.y, height * aspect / size.x);
            background.transform.localScale = Vector3.one * scale;
            background.transform.position = Vector3.up * (size.y * scale * 0.19f - 0.9f);
        }

        private void Update()
        {
            FitBackground();
            captain.Tick(slime);
            slime.Tick(captain);
            UpdateBar(captainHealth, captain.Status);
            UpdateBar(slimeHealth, slime.Status);
            if (captain.Alive && slime.Alive) return;
            if (restartAt == 0) restartAt = Time.time + 1.2f;
            if (Time.time >= restartAt) BeginRound();
        }

        private void UpdateBar(Transform bar, CharacterStatus status)
        {
            float ratio = (float)(status.CurrentHP / status.maxHP);
            bar.localScale = new Vector3(ratio, 1, 1);
            bar.localPosition = Vector3.left * (barHalfWidth * (1 - ratio));
        }
    }
}
