namespace FellowshipSim.Core.Domain;

public sealed record DamageTakenShares(double PhysicalAutoAttack, double Physical, double Magic)
{
    public double Of(DamageTakenClass damageClass) => damageClass switch
    {
        DamageTakenClass.PhysicalAutoAttack => PhysicalAutoAttack,
        DamageTakenClass.Physical => Physical,
        _ => Magic,
    };

    public static DamageTakenClass ClassOf(DamageSchool school, EffectCalculationFlags flags) =>
        school == DamageSchool.Magic ? DamageTakenClass.Magic
        : (flags & EffectCalculationFlags.Dodge) != 0 ? DamageTakenClass.PhysicalAutoAttack
        : DamageTakenClass.Physical;
}
