using System;

namespace Traits
{
    [Serializable]
    public sealed class SoulWeaponState
    {
        public string weaponId;
        public bool waiting;
        public int units;
        public int revivals;
        public int protection;

        public bool IsBound(string id) => id != null && id == weaponId;
        public bool Evolved => revivals >= 10;

        public SoulWeaponState Copy() => (SoulWeaponState)MemberwiseClone();

        public void Bind(string id)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException(nameof(id));
            weaponId = id;
            waiting = false;
            units = revivals = protection = 0;
        }

        public void Clear()
        {
            weaponId = null;
            waiting = false;
            units = revivals = protection = 0;
        }

        public static int RequiredUnits(int rarity) => checked(Math.Max(1, rarity * rarity) * 3);

        public bool Absorb(string destroyedId, int rarity, int boundRarity, int devourRank, int fullRank)
        {
            if (!waiting || IsBound(destroyedId) || rarity <= 0) return false;
            units = checked(units + rarity * (3 + devourRank));
            if (units < RequiredUnits(boundRarity)) return false;
            units = 0;
            waiting = false;
            revivals = checked(revivals + 1);
            protection = 3 * fullRank;
            return true;
        }
    }
}
