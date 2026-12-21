using UnityEngine;

namespace Expedition
{
    public abstract class Enemy : Character
    {
        [SerializeField, Min(0)] private int gold = 100;
        [SerializeField] private string itemId = "MIron";
        internal int Gold => gold;
        internal string ItemId => itemId;
        public const float DefeatDuration = 0.80f;

        public void Fall()
        {
            animator.speed = 1;
            animator.Play("Die", 0, 0);
        }

        public void FadeOut(float elapsed)
        {
            // Keep the hit position, including when a slime is defeated mid-jump.
            if (GroundLift > 0)
            {
                float drop = Mathf.Min(GroundLift, Time.deltaTime * 1.5f);
                GroundLift -= drop;
                transform.localPosition += Vector3.down * drop;
            }
            var color = body.color;
            color.a = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.42f, DefeatDuration, elapsed));
            body.color = color;
        }
    }
}
