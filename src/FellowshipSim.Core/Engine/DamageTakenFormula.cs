namespace FellowshipSim.Core.Engine;

public static class DamageTakenFormula
{
    public const double ArmorScalar = 0.00052;

    public const double ArmorAbsScalar = 0.00048;

    public const double ArmorToDamageReductionMultiplier = 0.7;

    public const double BlockArmorToFlatDamageReductionScalar = 0.15;

    public const double BlockDamageReductionMultiplier = 0.8;

    public const double MissChance = 0.05;

    public const double EnemyCritChance = 0.0;

    public const double EnemyCritMultiplier = 1.2;

    public const double DamageMitigationScale = 1.0;

    public const double BlockMinimumDamage = 1.0;

    public const double AbsorbDeductionCritScaler = 0.5;

    public static double AbsorbCritChance(double critChance) => critChance <= 0 ? 0.0 : 2 * critChance / (1 + critChance);

    public static double ArmorMultiplier(double armor)
    {
        var wholeArmor = Math.Truncate(armor);
        return 1.0 - ArmorScalar * wholeArmor / (ArmorToDamageReductionMultiplier + ArmorAbsScalar * Math.Abs(wholeArmor));
    }

    public static double Blocked(double amount, double blockMultiplier, double armor) =>
        Math.Max(amount * blockMultiplier - armor * BlockArmorToFlatDamageReductionScalar, BlockMinimumDamage);

    public static double Reduction(double reduction) => Math.Clamp(1.0 - reduction, 0.0, 1.0);

    public static EffectCalculationFlags SchoolFlags(DamageSchool school) => school == DamageSchool.Physical
        ? EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier
        : EffectCalculationFlags.MagicDamageReduction | EffectCalculationFlags.MagicalIncomingDamageMultiplier;

    public const EffectCalculationFlags TankShareFlags = EffectCalculationFlags.IncomingMultipliers
        | EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier
        | EffectCalculationFlags.MagicDamageReduction | EffectCalculationFlags.MagicalIncomingDamageMultiplier;
}
