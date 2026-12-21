namespace Expedition
{
    public sealed class Slime : Enemy
    {
        protected override float Reach => -0.85f;

        protected override float JumpHeight(float phase)
        {
            float t = UnityEngine.Mathf.InverseLerp(0.12f, 0.76f, phase);
            return 0.14f * 4 * t * (1 - t);
        }

        private void Reset()
        {
            status = new CharacterStatus
            {
                maxHP = 50,
                attackPower = 5,
                attackSpeed = 0.5,
                criticalChance = 0
            };
        }

        protected override void OnHit()
        {
            animator.Play("Hit", 0, 0);
        }
    }
}
