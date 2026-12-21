namespace Expedition
{
    public sealed class Goblin : Enemy
    {
        protected override float Reach => -0.65f;

        private void Reset()
        {
            status = new CharacterStatus
            {
                maxHP = 55,
                attackPower = 6,
                attackSpeed = 0.5,
                criticalChance = 0
            };
        }

        protected override void OnHit()
        {
            animator.Play("OnHit", 0, 0);
        }
    }
}
