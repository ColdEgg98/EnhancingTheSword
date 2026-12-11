namespace Expedition
{
    public sealed class Slime : Character
    {
        protected override float Reach => -0.85f;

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
