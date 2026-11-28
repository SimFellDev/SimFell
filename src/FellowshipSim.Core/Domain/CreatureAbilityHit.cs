namespace FellowshipSim.Core.Domain;

/// <summary>
/// A damage or healing effect of a creature ability: game data effect <see cref="EffectId"/>, an effect with a calculation
/// preset. The raw amount of a hit is <see cref="Coefficient"/> × the creature's <see cref="Attribute"/>, before the difficulty's
/// damage scale. A periodic hit (<see cref="Period"/>) ticks for <see cref="Duration"/> seconds.
/// </summary>
public sealed record CreatureAbilityHit
{
    public required int EffectId { get; init; }

    public string? Name { get; init; }

    /// <summary>True for a heal of the effect's target, false for damage.</summary>
    public bool Healing { get; init; }

    /// <summary>Null where the export has no coefficient for the effect.</summary>
    public double? Coefficient { get; init; }

    /// <summary>The other coefficients the effect has under other tuning keys (a soaked and an unsoaked hit, a burst and a periodic part), empty for an effect with one.</summary>
    public IReadOnlyList<CreatureCoefficientVariant> Variants { get; init; } = [];

    /// <summary>The attribute of <see cref="Coefficient"/>.</summary>
    public CreatureAttribute? Attribute { get; init; }

    /// <summary>The school the damage-taken formula reduces the hit by; null where the effect and its ability name none.</summary>
    public DamageSchool? School { get; init; }

    /// <summary>The element after the school's name in the game data (<c>Water</c> of <c>Magic / Water</c>, <c>Bleed</c> of <c>Physical / Bleed</c>).</summary>
    public string? Element { get; init; }

    /// <summary>The spread of the coefficient; null where the preset's <see cref="EffectCalculationPreset.DefaultSpread"/> applies.</summary>
    public double? Spread { get; init; }

    /// <summary>Row name of the effect's <see cref="EffectCalculationPresets"/> row; null for an effect with none.</summary>
    public string? CalculationPreset { get; init; }

    public double? Period { get; init; }

    public double? Duration { get; init; }

    public int? MaxStacks { get; init; }

    /// <summary>The effect's preset row.</summary>
    public EffectCalculationPreset? Preset => CalculationPreset is { } name ? EffectCalculationPresets.ByName(name) : null;

    /// <summary>
    /// The flags of the <see cref="Preset"/> the damage-taken formula reads: the preset's, with the four flags of the school
    /// pairs clear for a hit of no <see cref="School"/>. The formula takes a school's pair only for an effect with that
    /// school (binary 0x145107A70, build 26320967).
    /// </summary>
    public EffectCalculationFlags TargetFlags
    {
        get
        {
            var flags = Preset?.Flags ?? EffectCalculationFlags.None;
            return School == null ? flags & ~(DamageTakenFormula.SchoolFlags(DamageSchool.Physical) | DamageTakenFormula.SchoolFlags(DamageSchool.Magic)) : flags;
        }
    }
}
