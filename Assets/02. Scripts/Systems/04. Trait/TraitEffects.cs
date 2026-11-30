using System;

namespace Traits
{
    public readonly struct TraitEffects
    {
        private readonly double[] amounts;
        public double SuccessPoints => Sum(TraitEffectKind.SuccessPoints);
        public double DestructionPoints => Sum(TraitEffectKind.DestructionPoints);
        public double EnhancementCostRatio => Sum(TraitEffectKind.EnhancementCostRatio);
        public double SalePriceRatio => Sum(TraitEffectKind.SalePriceRatio);
        public double HighRaritySuccessPoints => Sum(TraitEffectKind.HighRaritySuccessPoints);
        public bool CanBindSoul => Sum(TraitEffectKind.SoulBinding) > 0;
        public readonly int? GuaranteedRarity;

        private TraitEffects(double[] amounts, int? rarity)
        {
            this.amounts = amounts;
            GuaranteedRarity = rarity;
        }

        public double Sum(TraitEffectKind kind) => amounts == null ? 0 : amounts[(int)kind];

        public static TraitEffects Calculate(TraitCatalog catalog, TraitProgress progress)
            => Calculate(catalog, progress, null);

        public static TraitEffects Calculate(TraitCatalog catalog, TraitProgress progress, string excludedId)
        {
            var amounts = new double[Enum.GetValues(typeof(TraitEffectKind)).Length];
            int? rarity = null;
            foreach (var investment in progress.Ranks)
            {
                if (investment.Key == excludedId)
                    continue;
                if (!catalog.TryGet(investment.Key, out var trait))
                    throw new ArgumentException($"특성 정의가 없습니다: {investment.Key}");
                foreach (var effect in trait.Effects)
                {
                    if (effect.Kind == TraitEffectKind.GuaranteeThroughRarity)
                    {
                        rarity = Math.Max(rarity ?? -1, (int)effect.Amount);
                        continue;
                    }
                    int index = (int)effect.Kind;
                    amounts[index] += effect.Amount * investment.Value;
                    if (!IsFinite(amounts[index]))
                        throw new OverflowException("특성 효과 합계가 표현 범위를 벗어났습니다.");
                }
            }
            return new TraitEffects(amounts, rarity);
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
