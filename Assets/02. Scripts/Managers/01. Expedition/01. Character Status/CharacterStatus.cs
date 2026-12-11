using UnityEngine;

namespace Expedition
{
    [System.Serializable]
    public sealed class CharacterStatus
    {
        [Min(1)] public double maxHP = 100;
        [Min(0)] public double attackPower = 10;
        [Min(0.01f)] public double attackSpeed = 1;
        [Min(0)] public double defense;
        [Min(0)] public double toughness;
        [Range(0, 1)] public float criticalChance = 0.05f;
        [Min(1)] public double criticalDamage = 1.5;
        public double CurrentHP { get; private set; }

        public void Restore() => CurrentHP = maxHP;

        public void TakeDamage(double power)
        {
            double multiplier = 1 / (1 + System.Math.Log(1 + defense / 100));
            double damage = System.Math.Max(1, power * multiplier - toughness);
            CurrentHP = System.Math.Max(0, CurrentHP - damage);
        }
    }
}
