namespace FellowshipSim.Core.Engine;

/// <summary>
/// Game attributes, named as in the game data (effect "modifiers[].attribute"). <see cref="Domain.AuraDef.StatMask"/> has a
/// bit for each, so the enum has at most 64 members.
/// </summary>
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
    // The attributes of a party member's damage-taken formula (SimulationContext.DealDamageTo).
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
    // The attributes of a heal and an absorb (Ability.Heal, SimulationContext.ApplyAbsorb).
    HealScale,
    IncomingHealMultiplier,
    IncomingAbsorptionMultiplier,
    // The caster's absorbs: the amount of each absorb it applies (SimulationContext.ApplyAbsorb).
    OutgoingAbsorptionMultiplier,
    // An enemy's attack speed: its auto attack's cooldown is divided by it (Engine.EnemyActions).
    AttackSpeed,
}

/// <summary>Modifier operations, as the game data names them (effect "modifiers[].op").</summary>
public enum ModifierOp
{
    /// <summary>Adds the value ("+X").</summary>
    Additive,
    /// <summary>"X increased": all such modifiers add their (value - 1) together, then multiply once (game data op "Multiplicitive").</summary>
    MultiplyAdditive,
    /// <summary>"X more": each multiplies the result (game data op "MultiplyCompound").</summary>
    MultiplyCompound,
}

/// <summary>One modifier, per stack of the aura carrying it.</summary>
public readonly record struct StatModifier(StatType Type, double Value, ModifierOp Op = ModifierOp.Additive)
{
    public static StatModifier Add(StatType type, double value) => new(type, value, ModifierOp.Additive);
    public static StatModifier Increased(StatType type, double multiplier) => new(type, multiplier, ModifierOp.MultiplyAdditive);
    public static StatModifier More(StatType type, double multiplier) => new(type, multiplier, ModifierOp.MultiplyCompound);
}

/// <summary>Accumulates modifiers for one attribute and applies them to a base value.</summary>
public struct ModifierFold
{
    private double _add;
    private double _increased;
    private double _more;
    private bool _hasMore;

    public void Accept(in StatModifier mod, int stacks)
    {
        switch (mod.Op)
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
    /// <summary>Percent per rating point (settings.json statCalculation.attributes.*.baseStatMultiplier).</summary>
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

        double output = Breakpoints[0] * Multipliers[0];
        double remaining = unmitigatedPercent - output;
        double currentBreakpoint = output;

        for (int i = 1; i < Breakpoints.Length; i++)
        {
            double prevBreakpoint = currentBreakpoint;
            currentBreakpoint += (Breakpoints[i] - Breakpoints[i - 1]) / Multipliers[i];
            double segment = currentBreakpoint - prevBreakpoint;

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

    /// <summary>The rating whose percentage is <paramref name="percent"/>: the inverse of <see cref="FromRating"/>.</summary>
    public static double ToRating(double percent)
    {
        double unmitigated = Math.Min(percent, Breakpoints[0]) / Multipliers[0];
        double output = Breakpoints[0];
        int i = 1;
        for (; i < Breakpoints.Length && percent > output; i++)
        {
            double segment = Math.Min(percent, Breakpoints[i]) - output;
            unmitigated += segment / Multipliers[i];
            output += segment;
        }
        if (percent > output) unmitigated += (percent - output) / Multipliers[^1];
        return unmitigated / PercentPerRating;
    }

    public static double CalculateEffectiveExpertise(double rating, double flatBonus = 0.0) => FromRating(rating) + flatBonus;
}

/// <summary>
/// A hero's base stats. Ratings, primary attribute and Stamina start from the gear's (with the hero's base) and every
/// bonus adds to them as it binds.
/// </summary>
public class StatBlock
{
    public const double BaseCritChance = 0.05;
    /// <summary>Every hero's base Main Stat and Stamina (game data hero baseAttributes, the same for every hero).</summary>
    public const double BasePrimaryStat = 100;
    public const double BaseStamina = 100;
    /// <summary>
    /// Every hero's base Spirit: none. (The base once assumed here was Oracle's Foresight II + Death's Grasp, which nearly
    /// every logged build has; Xue, with only the gem, matches the smaller value.)
    /// </summary>
    public const double BaseSpirit = 0.0;
    public const double BaseCritMultiplier = 2.0;

    /// <summary>The primary stat (Intellect, Strength or Agility): the gear's and the base, with the flat bonuses.</summary>
    public double PrimaryStat { get; set { field = value; Version++; } }
    public double Stamina { get; set; } = 635;
    /// <summary>Multiplier on <see cref="Stamina"/> (Titan's Blood, the gem power overcap).</summary>
    public double StaminaMultiplier { get; set; } = 1.0;
    public double Armor { get; set; } = 539;

    /// <summary>Stamina with its multipliers.</summary>
    public double TotalStamina => Stamina * StaminaMultiplier;

    /// <summary>
    /// The multiplier of every hero's max health: (BaseHealth + Stamina x StaminaToMaxHealthMultiplier) x it (Blueprint
    /// <c>ui/inventory/character_stats_entry/Get Real Base Health Value</c>, offset 513). <c>InstanceMaxHealthMultiplier</c>
    /// is a float of <c>CRBasicAttributeSet</c> no asset sets; its native writers are unread. Combat logs: 1 for every player
    /// with no other max health term in data/fights (yMAZVJL9hTpFjqbC fight 7 Helena 50064 against 50103, Y4wpb2f3gc8LqJDX
    /// fight 14 Gunde 30610 and Xavian 38850, g6zBdpvJCmh2HfrD fight 31 Xavian 47192), and with
    /// <see cref="Customization.Legendaries.LegendaryStats.BloodOfTheUndyingMaxHealth"/> the record's formula of the
    /// combatantinfo Stamina is within 1% of the log's maxHitPoints for each hero in three fights:
    /// Aeona HgamNcX24tJ3qVQA #21, Hzc78X3TFPvMVnhb #3, PFtrX9RZJxmv1QfT #2;
    /// Ardeos 1cAfr4DvZKzMqV76 #10, 1p7AXmHfwV9CYMxR #30, 3ZFzwxmn4JaYqR12 #3;
    /// Elarion 3ZFzwxmn4JaYqR12 #1, 7Zmfx9gq6HjvThzc #1, 8vb2pTAhFQRcktaD #2;
    /// Gunde 2NwV9b6jdhFnzXJk #2, 8vb2pTAhFQRcktaD #2, CwmX2Tb8GA6hyc1v #8;
    /// Helena 1p7AXmHfwV9CYMxR #30, 8vb2pTAhFQRcktaD #2, HgamNcX24tJ3qVQA #21;
    /// Mara 3M2vWr8taxVfTQFY #53, CwmX2Tb8GA6hyc1v #8, dBgbn8wD1RxL7Kma #9;
    /// Meiko 2NwV9b6jdhFnzXJk #2, 3M2vWr8taxVfTQFY #53, 7Zmfx9gq6HjvThzc #1;
    /// Rime 1cAfr4DvZKzMqV76 #10, 3M2vWr8taxVfTQFY #53, BWFTRPJkz24QLjxM #2;
    /// Sylvie 8vb2pTAhFQRcktaD #2, CwmX2Tb8GA6hyc1v #8, gZdryvDb9th8XxqM #5;
    /// Tariq 1p7AXmHfwV9CYMxR #30, 2NwV9b6jdhFnzXJk #2, 3ZFzwxmn4JaYqR12 #1;
    /// Vigour 1cAfr4DvZKzMqV76 #10, 1p7AXmHfwV9CYMxR #30, 2NwV9b6jdhFnzXJk #2;
    /// Xavian 1cAfr4DvZKzMqV76 #10, 3ZFzwxmn4JaYqR12 #3, b649dhNptyW132Tm #5.
    /// </summary>
    public const double InstanceMaxHealthMultiplier = 1.0;

    /// <summary>
    /// The hero's health before Stamina (game data hero baseAttributes BaseHealth). <see cref="Domain.Hero"/> and
    /// <see cref="Domain.PartyActor"/> set it from the actor's hero record.
    /// </summary>
    public double BaseHealth { get; set; }

    /// <summary>
    /// Health per point of Stamina (game data hero baseAttributes StaminaToMaxHealthMultiplier). <see cref="Domain.Hero"/>
    /// and <see cref="Domain.PartyActor"/> set it from the actor's hero record.
    /// </summary>
    public double StaminaToMaxHealth { get; set; }

    /// <summary>
    /// The build's max health (a log's combatantinfo <c>health</c>) without Blood of the Undying's part
    /// (<see cref="Import.HeroImporter"/>). In a replay it is the log's, from the fight's start without the auras' MaxHealth
    /// modifiers (<c>ReplayDriver.StartFromLoggedMaxHealth</c> takes them out).
    /// </summary>
    public double? LoggedMaxHealth { get; set; }

    /// <summary>
    /// The part of <see cref="LoggedMaxHealth"/> that does not scale with Stamina (<see cref="MaxHealthWithStamina"/>):
    /// BaseHealth over Blood of the Undying's multiplier when the logged value had the legendary's part taken out, else
    /// BaseHealth. Measures (Helena and Sylvie, data/accuracy um-probe2 against um-probe): the logged max health of a fight
    /// with a Stamina aura is nearer the log's, 0.99963 against 0.99962 for Helena and 0.99950 against 0.99948 for Sylvie,
    /// than with BaseHealth times the multiplier.
    /// </summary>
    public double? LoggedBaseHealth { get; set; }

    /// <summary>
    /// Maximum health before the auras' MaxHealth modifiers (<see cref="Domain.Hero.MaxHealth"/> and
    /// <see cref="Domain.Health.Max"/> have them): <see cref="LoggedMaxHealth"/> in a replay, else (BaseHealth + Stamina x
    /// StaminaToMaxHealthMultiplier) x <see cref="InstanceMaxHealthMultiplier"/>. Combat logs: with the auras' modifiers on
    /// the whole value, it gives the logged health of each player of RawGearStatsTests within rounding.
    /// </summary>
    public double MaxHealth => LoggedMaxHealth ?? (BaseHealth + TotalStamina * StaminaToMaxHealth) * InstanceMaxHealthMultiplier;

    /// <summary>
    /// <see cref="MaxHealth"/> with Stamina times <paramref name="staminaFactor"/>: the Stamina part of max health (all of it
    /// but BaseHealth) times the factor. A <see cref="LoggedMaxHealth"/> is <see cref="LoggedBaseHealth"/> + its Stamina part.
    /// An actor with no hero record (no Stamina to max health multiplier) has <see cref="MaxHealth"/>.
    /// </summary>
    public double MaxHealthWithStamina(double staminaFactor)
    {
        if (staminaFactor == 1.0 || StaminaToMaxHealth == 0.0) return MaxHealth;
        if (LoggedMaxHealth is { } logged)
        {
            double fixedPart = LoggedBaseHealth ?? BaseHealth;
            return fixedPart + (logged - fixedPart) * staminaFactor;
        }
        return (BaseHealth + TotalStamina * staminaFactor * StaminaToMaxHealth) * InstanceMaxHealthMultiplier;
    }

    public double CritRating { get; set { field = value; Version++; } }
    public double HasteRating { get; set { field = value; Version++; } }
    public double ExpertiseRating { get; set { field = value; Version++; } }
    public double SpiritRating { get; set { field = value; Version++; } }

    /// <summary>Permanent percent bonuses beyond ratings (gem nodes), added on top of the base percentages.</summary>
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

    /// <summary>Changes whenever the primary stat, a rating or a bonus percentage is set.</summary>
    public int Version { get; private set; }

    /// <summary>
    /// Percentage for a rating stat after <paramref name="extraRating"/> more rating, keeping the base
    /// percentage and adding only the diminishing-returns-adjusted difference.
    /// </summary>
    public static double WithExtraRating(double basePercent, double baseRating, double extraRating) =>
        extraRating == 0
            ? basePercent
            : basePercent + StatDiminishingReturns.FromRating(baseRating + extraRating) - StatDiminishingReturns.FromRating(baseRating);
}
