using System;

namespace Traits
{
    public readonly struct TraitEffects
    {
        public readonly double SuccessPoints;
        public readonly double DestructionPoints;
        public readonly double EnhancementCostRatio;
        public readonly double SalePriceRatio;
        public readonly int? GuaranteedRarity;

        private TraitEffects(double success, double destruction, double cost, double sale, int? rarity)
        {
            SuccessPoints = success;
            DestructionPoints = destruction;
            EnhancementCostRatio = cost;
            SalePriceRatio = sale;
            GuaranteedRarity = rarity;
        }

        public static TraitEffects Calculate(TraitCatalog catalog, TraitProgress progress)
        {
            double success = 0, destruction = 0, cost = 0, sale = 0;
            int? rarity = null;
            foreach (var investment in progress.Ranks)
            {
                if (!catalog.TryGet(investment.Key, out var trait))
                    throw new ArgumentException($"특성 정의가 없습니다: {investment.Key}");

                foreach (var effect in trait.Effects)
                {
                    double amount = effect.Amount * investment.Value;
                    switch (effect.Kind)
                    {
                        case TraitEffectKind.SuccessPoints: success += amount; break;
                        case TraitEffectKind.DestructionPoints: destruction += amount; break;
                        case TraitEffectKind.EnhancementCostRatio: cost += amount; break;
                        case TraitEffectKind.SalePriceRatio: sale += amount; break;
                        case TraitEffectKind.GuaranteeThroughRarity:
                            rarity = Math.Max(rarity ?? -1, (int)effect.Amount);
                            break;
                    }
                }
            }

            if (!IsFinite(success) || !IsFinite(destruction) || !IsFinite(cost) || !IsFinite(sale))
                throw new OverflowException("특성 효과 합계가 표현 범위를 벗어났습니다.");
            return new TraitEffects(success, destruction, cost, sale, rarity);
        }

        public static long AdjustPrice(long price, double ratio, long minimum)
        {
            if (ratio == 0)
                return price;
            try
            {
                decimal adjusted = price * (1m + (decimal)ratio);
                return (long)Math.Clamp(decimal.Truncate(adjusted), minimum, long.MaxValue);
            }
            catch (OverflowException)
            {
                return Math.Sign(price) * Math.Sign(ratio) > 0 ? long.MaxValue : minimum;
            }
        }

        private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
