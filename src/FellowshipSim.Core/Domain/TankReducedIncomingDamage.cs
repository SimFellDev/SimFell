namespace FellowshipSim.Core.Domain;

public static class TankReducedIncomingDamage
{
    public const int EffectId = 2445;

    public const double Multiplier = 0.9;

    public static readonly AuraDef Aura = AuraDef.Internal("Tank: Reduced Incoming Damage", 0, 1,
        StatModifier.More(StatType.PhysicalIncomingDamageMultiplier, Multiplier),
        StatModifier.More(StatType.MagicalIncomingDamageMultiplier, Multiplier));

    public static bool Has(Hero hero) => hero.Record.Role == Role.Tank;
}
