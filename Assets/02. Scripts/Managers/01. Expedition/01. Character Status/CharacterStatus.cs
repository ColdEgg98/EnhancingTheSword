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
        [Newtonsoft.Json.JsonProperty] public double CurrentHP { get; private set; }

        [Newtonsoft.Json.JsonProperty(NullValueHandling = Newtonsoft.Json.NullValueHandling.Ignore)]
        public EquipmentBonuses bonuses;

        internal CharacterStatus Copy() => (CharacterStatus)MemberwiseClone();
        internal void Sync(CharacterStatus source) => CurrentHP = source.CurrentHP;
        internal void KeepHealth(CharacterStatus previous) =>
            CurrentHP = System.Math.Min(maxHP, previous.CurrentHP);
        public void Restore() => CurrentHP = maxHP;

        public void Heal(double amount)
        {
            if (CurrentHP > 0 && amount > 0) CurrentHP = System.Math.Min(maxHP,CurrentHP + amount);
        }
        public void TakeFixedDamage(double amount) => CurrentHP = System.Math.Max(0, CurrentHP - amount);

        internal static double EquipmentDamage(double power, double defense, double toughness, double reduction)
        {
            double rate = .6 * System.Math.Log(1 + defense / 100) / System.Math.Log(11);
            if (rate > .85) rate = .85 + .1 * (rate - .85) / (.1 + rate - .85);
            return System.Math.Max(1,power * (1-rate) * (1-reduction/100) - toughness);
        }

        public void TakeDamage(double power)
        {
            double multiplier = 1 / (1 + System.Math.Log(1 + defense / 100));
            double damage = System.Math.Max(1, power * multiplier - toughness);
            CurrentHP = System.Math.Max(0, CurrentHP - damage);
        }
    }
}
