using UnityEngine;

namespace Expedition
{
    public sealed class RiderGoblin : BossEnemy
    {
        protected override float Reach => -0.72f;
        protected override float AttackLength => 16f / 12;
        protected override float Contact => 12f / 16;
        public float Charge { get; private set; }

        public override void ResetRound(float delay)
        {
            base.ResetRound(delay);
            Charge = 0;
        }

        protected override float AttackOffset(float phase)
        {
            Charge = Mathf.InverseLerp(0.15f, 0.62f, phase);
            if (phase < 0.62f)
                return 0.10f * Charge + Mathf.Sin(phase * 170) * 0.032f * Charge;
            Charge = 0;
            if (phase < Contact)
                return Mathf.SmoothStep(0.1f, Reach, Mathf.InverseLerp(0.62f, Contact, phase));
            return Mathf.SmoothStep(Reach, 0, Mathf.InverseLerp(Contact + 0.04f, 1, phase));
        }
    }
}
