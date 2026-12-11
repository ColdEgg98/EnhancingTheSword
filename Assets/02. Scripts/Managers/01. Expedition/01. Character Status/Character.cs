using UnityEngine;

namespace Expedition
{
    [RequireComponent(typeof(Animator), typeof(SpriteRenderer))]
    public abstract class Character : MonoBehaviour
    {
        [SerializeField] protected CharacterStatus status = new CharacterStatus();
        public CharacterStatus Status => status;
        public bool Alive => status.CurrentHP > 0;

        protected Animator animator;
        private SpriteRenderer body;
        private Vector3 origin;
        private float cooldown;
        private float elapsed;
        private float duration;
        private bool struck;

        protected abstract float Reach { get; }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            body = GetComponent<SpriteRenderer>();
            origin = transform.localPosition;
        }

        public void ResetRound(float delay)
        {
            status.Restore();
            cooldown = delay;
            duration = 0;
            transform.localPosition = origin;
            body.color = Color.white;
            animator.speed = 1;
            animator.Play("Idle", 0, 0);
        }

        public void Tick(Character target)
        {
            cooldown -= Time.deltaTime;
            if (cooldown <= 0 && Alive && target.Alive)
            {
                cooldown = (float)(1 / status.attackSpeed);
                duration = Mathf.Min(0.5f, cooldown);
                elapsed = 0;
                struck = false;
                animator.speed = 0.5f / duration;
                animator.Play("Attack", 0, 0);
            }

            if (duration <= 0) return;
            elapsed += Time.deltaTime;
            float phase = Mathf.Clamp01(elapsed / duration);
            float offset = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(phase * 2 - 1));
            transform.localPosition = origin + Vector3.right * (Reach * offset);
            if (!struck && phase >= 0.56f && Alive && target.Alive)
            {
                struck = true;
                double power = status.attackPower;
                if (Random.value < status.criticalChance) power *= status.criticalDamage;
                target.status.TakeDamage(power);
                target.OnHit();
            }
            if (phase >= 1) duration = 0;
        }

        protected virtual void OnHit()
        {
            body.color = new Color(1, 0.4f, 0.4f);
            CancelInvoke(nameof(ClearFlash));
            Invoke(nameof(ClearFlash), 0.12f);
        }

        private void ClearFlash() => body.color = Color.white;
    }
}
