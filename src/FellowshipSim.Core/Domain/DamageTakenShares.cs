namespace FellowshipSim.Core.Domain;

/// <summary>
/// A tank member's shares of the enemies' hits, one for each <see cref="DamageTakenClass"/>: the member takes each hit as
/// its raw amount times the share of the hit's class (<see cref="SimulationContext.DealDamageTo"/>). The shares are the
/// tank's net damage over the hits' unmitigated amount (<see cref="TankMemberShares"/>), so its own mitigation and
/// self-healing are in them.
/// </summary>
public sealed record DamageTakenShares(double PhysicalAutoAttack, double Physical, double Magic)
{
    /// <summary>The share of <paramref name="c"/>.</summary>
    public double Of(DamageTakenClass c) => c switch
    {
        DamageTakenClass.PhysicalAutoAttack => PhysicalAutoAttack,
        DamageTakenClass.Physical => Physical,
        _ => Magic,
    };

    /// <summary>
    /// The class of a hit of <paramref name="school"/> with its preset's <paramref name="flags"/>: a magic hit is
    /// <see cref="DamageTakenClass.Magic"/>; a physical hit with a dodge roll is an auto attack (the auto attack rows
    /// <c>EnemyPhysicalAutoAttack</c>, <c>HeroPhysicalAutoAttack</c> and <c>HeroPhysicalAutoAttack_NoCrit</c> of
    /// <see cref="EffectCalculationPresets"/> are the rows with <see cref="EffectCalculationFlags.Dodge"/>); any other hit is
    /// <see cref="DamageTakenClass.Physical"/>.
    /// </summary>
    public static DamageTakenClass ClassOf(DamageSchool school, EffectCalculationFlags flags) =>
        school == DamageSchool.Magic ? DamageTakenClass.Magic
        : (flags & EffectCalculationFlags.Dodge) != 0 ? DamageTakenClass.PhysicalAutoAttack
        : DamageTakenClass.Physical;
}
