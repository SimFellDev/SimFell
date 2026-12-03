namespace FellowshipSim.Core.Domain;

public sealed record CreatureAbilityHit
{
    public required int EffectId { get; init; }

    public string? Name { get; init; }

    public bool Healing { get; init; }

    public double? Coefficient { get; init; }

    public IReadOnlyList<CreatureCoefficientVariant> Variants { get; init; } = [];

    public CreatureAttribute? Attribute { get; init; }

    public DamageSchool? School { get; init; }

    public string? Element { get; init; }

    public double? Spread { get; init; }

    public string? CalculationPreset { get; init; }

    public double? Period { get; init; }

    public double? Duration { get; init; }

    public int? MaxStacks { get; init; }

    public EffectCalculationPreset? Preset => CalculationPreset is { } name ? EffectCalculationPresets.ByName(name) : null;

    public EffectCalculationFlags TargetFlags
    {
        get
        {
            var flags = Preset?.Flags ?? EffectCalculationFlags.None;
            return School == null ? flags & ~(DamageTakenFormula.SchoolFlags(DamageSchool.Physical) | DamageTakenFormula.SchoolFlags(DamageSchool.Magic)) : flags;
        }
    }
}
