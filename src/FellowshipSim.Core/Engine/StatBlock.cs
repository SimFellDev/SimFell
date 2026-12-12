namespace FellowshipSim.Core.Engine;

public enum StatType
{
    PrimaryAttribute,
    PrimaryAttributeMultiplier,
    Stamina,
    CritRating,
    CritChance,
    CritMultiplier,
    HasteRating,
    Haste,
    ExpertiseRating,
    Expertise,
    SpiritRating,
    Spirit,
    DamageScale,
    CooldownReduction,
    CooldownRecovery,
    IncomingDamageMultiplier,
    Armor,
    Avoidance,
    DodgeChance,
    ParryChance,
    BlockChance,
    BlockDamageReductionMultiplier,
    PhysicalDamageReduction,
    MagicDamageReduction,
    PhysicalIncomingDamageMultiplier,
    MagicalIncomingDamageMultiplier,
    AoeIncomingDamageMultiplier,
    DamageMitigationScale,
    MaxHealth,
    HealScale,
    IncomingHealMultiplier,
    IncomingAbsorptionMultiplier,
    OutgoingAbsorptionMultiplier,
    SpiritGenerationDamage,
    SpiritRegenPeriod,
}

public enum ModifierOp
{
    Additive,
    MultiplyAdditive,
    MultiplyCompound,
}

public readonly record struct StatModifier(StatType Type, double Value, ModifierOp Operation = ModifierOp.Additive)
{
    public static StatModifier Add(StatType type, double value) => new(type, value, ModifierOp.Additive);
    public static StatModifier Increased(StatType type, double multiplier) => new(type, multiplier, ModifierOp.MultiplyAdditive);
    public static StatModifier More(StatType type, double multiplier) => new(type, multiplier, ModifierOp.MultiplyCompound);
}

public struct ModifierFold
{
    private double _add;
    private double _increased;
    private double _more;
    private bool _hasMore;

    public void Accept(in StatModifier mod, int stacks)
    {
        switch (mod.Operation)
        {
            case ModifierOp.Additive:
                _add += mod.Value * stacks;
                break;
            case ModifierOp.MultiplyAdditive:
                _increased += (mod.Value - 1.0) * stacks;
                break;
            case ModifierOp.MultiplyCompound:
                _more = (_hasMore ? _more : 1.0) * Math.Pow(mod.Value, stacks);
                _hasMore = true;
                break;
        }
    }

    public readonly double Apply(double baseValue) => (baseValue + _add) * (1.0 + _increased) * (_hasMore ? _more : 1.0);
}

public static class StatDiminishingReturns
{
    public const double PercentPerRating = 0.0016;

    private static readonly double[] Breakpoints = [0.10, 0.15, 0.20, 0.25];
    private static readonly double[] Multipliers = [
        1.0,
        0.98,
        0.96 * 0.98,
        0.94 * 0.96 * 0.98,
        0.92 * 0.94 * 0.96 * 0.98
    ];

    public static double Apply(double unmitigatedPercent)
    {
        if (unmitigatedPercent <= Breakpoints[0])
            return unmitigatedPercent * Multipliers[0];

        var output = Breakpoints[0] * Multipliers[0];
        var remaining = unmitigatedPercent - output;
        var currentBreakpoint = output;

        for (var i = 1; i < Breakpoints.Length; i++)
        {
            var prevBreakpoint = currentBreakpoint;
            currentBreakpoint += (Breakpoints[i] - Breakpoints[i - 1]) / Multipliers[i];
            var segment = currentBreakpoint - prevBreakpoint;

            if (remaining <= segment)
            {
                output += remaining * Multipliers[i];
                return output;
            }

            output += segment * Multipliers[i];
            remaining -= segment;
        }

        if (remaining > 0)
        {
            output += remaining * Multipliers[^1];
        }

        return output;
    }

    public static double FromRating(double rating) => Apply(rating * PercentPerRating);

    public static double ToRating(double percent)
    {
        var unmitigated = Math.Min(percent, Breakpoints[0]) / Multipliers[0];
        var output = Breakpoints[0];
        var i = 1;
        for (; i < Breakpoints.Length && percent > output; i++)
        {
            var segment = Math.Min(percent, Breakpoints[i]) - output;
            unmitigated += segment / Multipliers[i];
            output += segment;
        }
        if (percent > output) unmitigated += (percent - output) / Multipliers[^1];
        return unmitigated / PercentPerRating;
    }

    public static double CalculateEffectiveExpertise(double rating, double flatBonus = 0.0) => FromRating(rating) + flatBonus;
}

public class StatBlock
{
    public const double BaseCritChance = 0.05;
    public const double BasePrimaryStat = 100;
    public const double BaseStamina = 100;
    public const double BaseSpirit = 0.0;
    public const double BaseCritMultiplier = 2.0;
    public const double DefaultStamina = 635;
    public const double DefaultArmor = 539;

    public double PrimaryStat { get; set { field = value; Version++; } }
    public double Stamina { get; set; } = DefaultStamina;
    public double StaminaMultiplier { get; set; } = 1.0;
    public double Armor { get; set; } = DefaultArmor;

    public double TotalStamina => Stamina * StaminaMultiplier;

    public const double InstanceMaxHealthMultiplier = 1.0;

    public double BaseHealth { get; set; }

    public double StaminaToMaxHealth { get; set; }

    public double? LoggedMaxHealth { get; set; }

    public double? LoggedBaseHealth { get; set; }

    public double MaxHealth => LoggedMaxHealth ?? (BaseHealth + TotalStamina * StaminaToMaxHealth) * InstanceMaxHealthMultiplier;

    public double MaxHealthWithStamina(double staminaFactor)
    {
        if (staminaFactor == 1.0 || StaminaToMaxHealth == 0.0) return MaxHealth;
        if (LoggedMaxHealth is { } logged)
        {
            var fixedPart = LoggedBaseHealth ?? BaseHealth;
            return fixedPart + (logged - fixedPart) * staminaFactor;
        }
        return (BaseHealth + TotalStamina * staminaFactor * StaminaToMaxHealth) * InstanceMaxHealthMultiplier;
    }

    public double CritRating { get; set { field = value; Version++; } }
    public double HasteRating { get; set { field = value; Version++; } }
    public double ExpertiseRating { get; set { field = value; Version++; } }
    public double SpiritRating { get; set { field = value; Version++; } }

    public double BonusCritChance { get; set { field = value; Version++; } }
    public double BonusHaste { get; set { field = value; Version++; } }
    public double BonusExpertise { get; set { field = value; Version++; } }
    public double BonusSpirit { get; set { field = value; Version++; } }

    public double DerivedCritChance => BaseCritChance + StatDiminishingReturns.FromRating(CritRating);
    public double DerivedHaste => StatDiminishingReturns.FromRating(HasteRating);
    public double DerivedExpertise => StatDiminishingReturns.FromRating(ExpertiseRating);
    public double DerivedSpirit => BaseSpirit + StatDiminishingReturns.FromRating(SpiritRating);

    public double CritPercent => DerivedCritChance + BonusCritChance;
    public double HastePercent => DerivedHaste + BonusHaste;
    public double ExpertisePercent => DerivedExpertise + BonusExpertise;
    public double SpiritPercent => DerivedSpirit + BonusSpirit;

    public double CooldownReductionPct { get; set; }

    public int Version { get; private set; }

    public static double WithExtraRating(double basePercent, double baseRating, double extraRating) =>
        extraRating == 0
            ? basePercent
            : basePercent + StatDiminishingReturns.FromRating(baseRating + extraRating) - StatDiminishingReturns.FromRating(baseRating);
}
