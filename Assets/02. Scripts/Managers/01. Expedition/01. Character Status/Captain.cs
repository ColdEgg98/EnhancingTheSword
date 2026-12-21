namespace Expedition
{
    public sealed class Captain : Character
    {
        protected override float Reach => 0.65f;

        public void Celebrate()
        {
            animator.speed = 1;
            animator.Play("Victory", 0, 0);
        }

        protected override void OnHit()
        {
            animator.Play(Alive ? "OnHit" : "Die", 0, 0);
        }

        protected override void OnStrike()
        {
            // A hit during wind-up must not hide the swing that deals damage.
            if (animator.GetCurrentAnimatorStateInfo(0).IsName("OnHit"))
                animator.Play("Attack", 0, Contact);
        }
    }
}
