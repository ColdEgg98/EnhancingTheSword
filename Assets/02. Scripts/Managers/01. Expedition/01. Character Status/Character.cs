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
        protected SpriteRenderer body;
        public float GroundLift { get; protected set; }
        public Vector3 Home => origin;
        protected virtual float JumpHeight(float phase) => 0;
        public float ExtraReach { get; set; }
        protected bool Attacking => duration > 0;
        protected virtual float AttackLength => 0.5f;
        protected virtual float Contact => 0.56f;
        protected virtual float AttackOffset(float phase) =>
            (Reach + ExtraReach) * Mathf.SmoothStep(0, 1, 1 - Mathf.Abs(phase * 2 - 1));
        private Vector3 origin, spawn;
        private static readonly int WalkState = Animator.StringToHash("Base Layer.Walk");
        private float duration, recoilTime, distance, lunge;
        private float hitPose, resumeSpeed;
        public event System.Action<Character, SpriteRenderer, double, bool, float> Hit;

        protected abstract float Reach { get; }

        private void Awake()
        {
            animator = GetComponent<Animator>();
            body = GetComponent<SpriteRenderer>();
            spawn = transform.localPosition;
        }

        public virtual void ResetRound(float delay)
        {
            status.Restore();
            StandAt(spawn, delay);
        }

        public void Walk()
        {
            hitPose = 0;
            animator.speed = 1;
            if (animator.HasState(0, WalkState)) animator.Play(WalkState, 0, 0);
        }

        public void StandAt(Vector3 position, float delay)
        {
            origin = position;
            hitPose = recoilTime = lunge = 0;
            duration = 0;
            GroundLift = 0;
            transform.localPosition = origin;
            body.color = Color.white;
            animator.speed = 1;
            animator.Play("Idle", 0, 0);
        }

        internal ExpeditionRun.Fighter CreateFighter(float delay)
        {
            float interval = (float)(1 / status.attackSpeed);
            float length = Mathf.Min(AttackLength, interval);
            var enemy = this as Enemy;
            return new ExpeditionRun.Fighter
            {
                preferredRange = this is Goblin ? 820 : this is RiderGoblin ? 1180 : this is Slime ? 900 : 0,
                stats = status.Copy(), initial = ExpeditionRun.Countdown(delay),
                period = ExpeditionRun.Countdown(interval),
                contact = Mathf.Max(1, Mathf.CeilToInt(length * Contact * ExpeditionRun.Hz - 0.00001f)),
                gold = enemy ? enemy.Gold : 0, item = enemy ? enemy.ItemId : null
            };
        }

        internal void Swing(float normalized = 0)
        {
            hitPose = 0;
            duration = Mathf.Min(AttackLength, (float)(1 / status.attackSpeed));
            animator.speed = AttackLength / duration;
            animator.Play("Attack", 0, normalized);
        }

        internal void Present(ExpeditionRun.Fighter actor, bool restore = false)
        {
            status.Sync(actor.stats);
            if (hitPose > 0)
            {
                hitPose -= Time.deltaTime;
                if (hitPose <= 0) animator.speed = resumeSpeed;
            }
            recoilTime = Mathf.Max(0, recoilTime - Time.deltaTime);
            float length = Mathf.Min(AttackLength, (float)(1 / status.attackSpeed));
            float phase = actor.age < 0 ? 1 : Mathf.Clamp01(actor.age / (length * ExpeditionRun.Hz));
            if (restore && phase < 1) Swing(phase);
            if (phase >= 1) duration = 0;
            lunge = AttackOffset(phase);
            GroundLift = JumpHeight(phase);
            ApplyPosition();
        }

        internal void Recover(float time)
        {
            if (hitPose > 0)
            {
                hitPose = 0;
                animator.speed = resumeSpeed;
            }
            float t = Mathf.Clamp01(time / .22f);
            if (t >= 1) duration = 0;
            transform.localPosition = Vector3.Lerp(transform.localPosition, origin, t);
        }

        internal void Strike(Character target, double damage, bool critical)
        {
            if (hitPose > 0)
            {
                hitPose = 0;
                animator.speed = resumeSpeed;
            }
            OnStrike();
            target.ReceiveHit(this, damage, critical, Mathf.Sign(Reach));
        }

        private void ApplyPosition()
        {
            float recoil = distance * Mathf.Pow(recoilTime / 0.22f, 2);
            transform.localPosition = origin + Vector3.right * (lunge + recoil) + Vector3.up * GroundLift;
        }

        private void ReceiveHit(Character attacker, double damage, bool heavy, float direction)
        {
            if (damage == 0)
            {
                Hit?.Invoke(attacker, body, 0, false, direction);
                return;
            }
            // Heavy displacement is part of the simulation. Only add a small hit accent here.
            distance = direction * (heavy ? 0.045f : 0.08f);
            recoilTime = 0.22f;
            OnHit();
            if (Alive)
            {
                if (hitPose <= 0) resumeSpeed = animator.speed;
                hitPose = heavy ? .078f : .045f;
                animator.speed = 0;
            }
            else animator.speed = 1;
            Hit?.Invoke(attacker, body, damage, heavy, direction);
        }

        protected virtual void OnStrike() { }
        protected virtual void OnHit() { }
    }
}
