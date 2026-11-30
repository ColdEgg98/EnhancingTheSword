using System.Collections.Generic;

internal static class EnhancementRoutes
{
    internal static bool TryGetNormal(Weapon weapon, IReadOnlyDictionary<int, Weapon> weapons,
        out Weapon next, out Weapon previous)
    {
        next = previous = null;
        return weapon != null && weapon.Index is >= 1 and < 20 && EnhancementFailureRules.Supports(weapon.Rarity) &&
            weapons.TryGetValue(weapon.Index + 1, out next) &&
            (weapon.Index == 1 || weapons.TryGetValue(weapon.Index - 1, out previous));
    }

    internal static int[] DisplayBasePercentages(Weapon weapon, IReadOnlyDictionary<int, Weapon> weapons)
    {
        if (!TryGetNormal(weapon, weapons, out _, out _)) return null;
        var odds = EnhancementOdds.Calculate(weapon, 0, false, 0, default);
        double downgrade = weapon.Index > 1 ? odds.Downgrade : 0;
        var precise = new[] { odds.Success, odds.Maintain + odds.Downgrade - downgrade, downgrade, odds.Destruction };
        var rounded = new int[precise.Length];
        int remaining = 100;
        for (int i = 0; i < precise.Length; i++)
        {
            rounded[i] = (int)System.Math.Floor(precise[i]);
            remaining -= rounded[i];
            precise[i] -= rounded[i];
        }
        while (remaining-- > 0)
        {
            int largest = 0;
            for (int i = 1; i < precise.Length; i++)
                if (precise[i] > precise[largest]) largest = i;
            rounded[largest]++;
            precise[largest] = -1;
        }
        return rounded;
    }
}
