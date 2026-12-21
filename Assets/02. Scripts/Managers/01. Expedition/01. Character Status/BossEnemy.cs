using UnityEngine;

namespace Expedition
{
    public abstract class BossEnemy : Enemy
    {
        [SerializeField] private string displayName;
        public string DisplayName => displayName;
        public SpriteRenderer Body => body;
        public virtual float EntranceDuration => 1.6f;
        public virtual float FallDuration => 0.6f;
        public void Appear() => animator.Play("Appear", 0, 0);

        protected override void OnHit()
        {
            if (!Attacking && Alive) animator.Play("OnHit", 0, 0);
        }
    }
}
