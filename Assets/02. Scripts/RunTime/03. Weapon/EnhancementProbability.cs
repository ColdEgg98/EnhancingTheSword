using System;
using System.Collections.Generic;
using System.Linq;
using Traits;

[Flags]
internal enum EnhancementResultColumn
{
    None = 0,
    Success = 1,
    Maintain = 2,
    Downgrade = 4,
    Destruction = 8
}

internal readonly struct EnhancementResultChances
{
    private readonly double success, maintain, downgrade, destruction;

    internal EnhancementResultChances(EnhancementOdds odds, int index, bool potion, bool bound,
        int stacks, int warningRank, int willRank)
    {
        success = odds.Success;
        destruction = odds.Destruction;
        maintain = odds.Maintain;
        downgrade = odds.Downgrade;

        if (index <= 1 || EnhancementAttemptResolver.SavesDowngrade(bound, stacks))
        {
            maintain += downgrade;
            downgrade = 0;
        }

        if (potion)
        {
            maintain += destruction;
            destruction = 0;
            return;
        }

        double cancelled = destruction * EnhancementAttemptResolver.WarningChance(warningRank);
        maintain += cancelled;
        destruction -= cancelled;
        double regenerated = destruction * EnhancementAttemptResolver.RegenerationChance(bound, willRank);
        if (EnhancementAttemptResolver.RegeneratedIndex(index, willRank) < index)
            downgrade += regenerated;
        else
            maintain += regenerated;
        destruction -= regenerated;

        if (EnhancementAttemptResolver.SavesDestruction(bound, stacks))
        {
            if (index > 1)
                downgrade += destruction;
            else
                maintain += destruction;
            destruction = 0;
        }
    }

    internal double this[int column] => column switch
    {
        0 => success,
        1 => maintain,
        2 => downgrade,
        3 => destruction,
        _ => throw new ArgumentOutOfRangeException(nameof(column))
    };
}

internal sealed class EnhancementProbability
{
    private const EnhancementResultColumn Success = EnhancementResultColumn.Success;
    private const EnhancementResultColumn Maintain = EnhancementResultColumn.Maintain;
    private const EnhancementResultColumn Downgrade = EnhancementResultColumn.Downgrade;
    private const EnhancementResultColumn Destruction = EnhancementResultColumn.Destruction;

    internal readonly struct Effect
    {
        internal readonly TraitDefinition Trait;
        internal readonly EnhancementResultColumn Columns;
        internal readonly string Text, Badge, Note;
        internal readonly long Until;
        internal readonly double[] Changes;

        internal Effect(TraitDefinition trait, EnhancementResultColumn columns, string text, string badge,
            long until, double[] changes, string note)
        {
            Trait = trait;
            Columns = columns;
            Text = text;
            Badge = badge;
            Until = until;
            Changes = changes;
            Note = note;
        }

        internal string Status(long now) => Until == 0 ? Badge : $"{Badge}{Math.Max(0, (Until - now + 999) / 1000)}초";
    }

    internal readonly EnhancementResultChances Chances;
    internal readonly IReadOnlyList<Effect> Effects;
    internal readonly bool Guaranteed, Attempt;
    internal readonly bool MaintainIncludesProtection;
    internal readonly long Time;

    private EnhancementProbability(EnhancementResultChances chances, IReadOnlyList<Effect> effects, bool guaranteed,
        bool attempt, bool maintainIncludesProtection, long time)
    {
        Chances = chances;
        Effects = effects;
        Guaranteed = guaranteed;
        Attempt = attempt;
        MaintainIncludesProtection = maintainIncludesProtection;
        Time = time;
    }

    internal static EnhancementProbability Capture(GameManager game, Weapon weapon, EnhancementOdds odds, long now,
        bool attempt = false, MiniGameGrade? grade = null, bool endured = false)
    {
        var data = game.currentData;
        var service = game.traitService;
        var effects = service.Effects;
        var runtime = data.traitRuntime;
        bool sameTarget = weapon.InstanceId != null && runtime?.targetId == weapon.InstanceId;
        bool bound = data.soulWeapon?.IsBound(weapon.InstanceId) == true;
        int stacks = bound ? data.soulWeapon.protection : 0;
        bool potion = weapon.IsAntiDestruction;
        bool focus = data.pendingEnhancement?.focus ?? game.FocusEnabled;
        long clock = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        EnhancementResultChances Project(EnhancementOdds input, TraitEffects inputs, int protection) =>
            new(input, weapon.Index, potion, bound, protection, (int)inputs.Sum(TraitEffectKind.SoulWarning),
                (int)inputs.Sum(TraitEffectKind.SoulWill));

        var chances = Project(odds, effects, stacks);
        bool protectedMaintain = chances[1] > odds.Maintain + (weapon.Index <= 1 ? odds.Downgrade : 0) + 1e-8;
        var rows = new List<Effect>();
        if (service.Catalog != null && service.Progress != null)
        {
            foreach (var trait in service.Catalog.Definitions.OrderBy(item => item.DisplayOrder).ThenBy(item => item.Id, StringComparer.Ordinal))
            {
                if (!service.Progress.Ranks.TryGetValue(trait.Id, out int rank) || rank <= 0)
                    continue;

                EnhancementResultColumn direct = EnhancementResultColumn.None;
                string badge = "", note = "", detail = trait.Description;
                bool showStatus = false;
                long until = 0;
                bool excludeFlow = false, excludeAwakening = false, excludeEcho = false, excludeFocus = false;
                bool excludeProtection = false, excludeEndurance = false;
                foreach (var effect in trait.Effects)
                {
                    switch (effect.Kind)
                    {
                        case TraitEffectKind.Warmup when runtime != null && now < runtime.warmUntil:
                            direct |= Success;
                            until = runtime.warmUntil;
                            showStatus = true;
                            detail = $"성공 +{3.3 * rank:0.#}%p";
                            break;
                        case TraitEffectKind.Warmup when runtime != null && clock < runtime.warmReadyAt:
                            until = runtime.warmReadyAt;
                            badge = "대기 ";
                            showStatus = true;
                            detail = "유지 결과로 예열 발동";
                            break;
                        case TraitEffectKind.Flow when sameTarget && runtime.flow > 0:
                            direct |= Success;
                            excludeFlow = true;
                            int maximum = (int)effects.Sum(TraitEffectKind.Flow);
                            badge = $"{runtime.flow}/{maximum}";
                            showStatus = true;
                            detail = $"성공 +{3 * runtime.flow}%p";
                            if (runtime.flow >= maximum)
                                note = "다음 적용 후 종료";
                            break;
                        case TraitEffectKind.MaintainAwakening when sameTarget && runtime.awakened:
                            direct |= Success;
                            excludeAwakening = true;
                            badge = "보장";
                            showStatus = true;
                            detail = "다음 강화 1회 성공 보장";
                            break;
                        case TraitEffectKind.MaintainAwakening when sameTarget && runtime.maintains > 0:
                            badge = $"{runtime.maintains}/{6 - (int)effects.Sum(TraitEffectKind.MaintainAwakening)}";
                            showStatus = true;
                            detail = "연속 유지 진행";
                            break;
                        case TraitEffectKind.SoulEcho when runtime?.echoes > 0:
                            direct |= Destruction;
                            excludeEcho = true;
                            badge = $"{runtime.echoes}회";
                            showStatus = true;
                            detail = "파괴 −3%p";
                            int wraithRank = (int)effects.Sum(TraitEffectKind.SoulWraith);
                            if (wraithRank > 0)
                                note = $"성공 시 {20 * wraithRank}% 확률로 잔향 보존";
                            break;
                        case TraitEffectKind.FocusMode when focus:
                            direct |= Success;
                            excludeFocus = true;
                            break;
                        case TraitEffectKind.GuaranteeThroughRarity when (int)weapon.Rarity <= effect.Amount:
                            direct |= Success;
                            break;
                        case TraitEffectKind.LowRaritySuccessPoints when weapon.Rarity <= ERarity.언커먼:
                        case TraitEffectKind.HighRaritySuccessPoints when weapon.Rarity >= ERarity.유니크:
                            direct |= Success;
                            break;
                        case TraitEffectKind.SoulBond when bound:
                            direct |= Maintain | Downgrade;
                            break;
                        case TraitEffectKind.PerfectRatio when grade == MiniGameGrade.Perfect:
                            direct |= Success;
                            break;
                        case TraitEffectKind.EndureMiss when endured:
                            direct |= Success;
                            excludeEndurance = true;
                            detail = "MISS → GOOD";
                            break;
                        case TraitEffectKind.SoulWarning:
                            direct |= Destruction | Maintain;
                            break;
                        case TraitEffectKind.SoulWill when bound:
                            direct |= Destruction | (EnhancementAttemptResolver.RegeneratedIndex(weapon.Index, rank) < weapon.Index
                                ? Downgrade : Maintain);
                            break;
                        case TraitEffectKind.SoulFull when stacks > 0:
                            direct |= Maintain | Downgrade | Destruction;
                            excludeProtection = true;
                            badge = $"{stacks}중첩";
                            showStatus = true;
                            detail = "귀속 무기 보호";
                            break;
                    }
                }

                if (direct == EnhancementResultColumn.None && !showStatus)
                    continue;

                var columns = EnhancementResultColumn.None;
                var changes = new double[4];
                if (direct != EnhancementResultColumn.None)
                {
                    var other = TraitEffects.Calculate(service.Catalog, service.Progress, trait.Id);
                    float miniBonus = grade.HasValue
                        ? new MiniGameResult { isPlayed = true, grade = excludeEndurance ? MiniGameGrade.Miss : grade.Value }
                            .GetBonusChance(other.Sum(TraitEffectKind.PerfectRatio))
                        : EnhanceSword.BonusWithoutMiniGame;
                    var otherOdds = game.GetOddsWithEffects(weapon, miniBonus, now, other, excludeFocus, excludeFlow,
                        excludeAwakening, excludeEcho);
                    var baseline = Project(otherOdds, other, excludeProtection ? 0 : stacks);
                    for (int i = 0; i < changes.Length; i++)
                    {
                        var column = (EnhancementResultColumn)(1 << i);
                        changes[i] = chances[i] - baseline[i];
                        if ((direct & column) != 0 && Math.Abs(changes[i]) > 1e-8)
                            columns |= column;
                    }
                }

                if (columns != EnhancementResultColumn.None || showStatus)
                {
                    if (direct != EnhancementResultColumn.None && columns == EnhancementResultColumn.None)
                        note = string.IsNullOrEmpty(note) ? "현재 확률 변화 없음" : $"현재 확률 변화 없음\n{note}";
                    rows.Add(new Effect(trait, columns, detail, badge, until, changes, note));
                }
            }
        }

        return new EnhancementProbability(chances, rows, odds.IsGuaranteed, attempt, protectedMaintain, now);
    }
}
