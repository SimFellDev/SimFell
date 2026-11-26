namespace FellowshipSim.Core.Domain;

/// <summary>
/// The tanks' passive: <c>GE_Shared_Tank_ReducedIncomingDamage</c>, effect 2445, infinite, with
/// PhysicalIncomingDamageMultiplier and MagicalIncomingDamageMultiplier × <see cref="Multiplier"/> (MultiplyCompound, row
/// <c>Shared.Tank.ReducedIncomingDamage</c>). Game data: it is a PassiveGameplayEffect of <c>BP_Hero_Meiko</c> (defaults.json
/// line 116), <c>BP_Hero_Warmaster</c> (Helena, line 105) and <c>BP_Hero_Sune</c> (Xavian, line 107): the three heroes with role
/// <see cref="Role.Tank"/>. The export's hero records name no passive effect, so the role selects it. A hero record's own
/// IncomingDamageMultiplier is 1 for every hero, so the term is not counted twice.
/// </summary>
public static class TankReducedIncomingDamage
{
    public const int EffectId = 2445;

    /// <summary>Row <c>Shared.Tank.ReducedIncomingDamage</c> 0.90.</summary>
    public const double Multiplier = 0.9;

    /// <summary>The passive's aura: no log event shows it, so it is the engine's own.</summary>
    public static readonly AuraDef Aura = AuraDef.Internal("Tank: Reduced Incoming Damage", 0, 1,
        StatModifier.More(StatType.PhysicalIncomingDamageMultiplier, Multiplier),
        StatModifier.More(StatType.MagicalIncomingDamageMultiplier, Multiplier));

    /// <summary>True for a hero whose Blueprint has the passive: a hero of role <see cref="Role.Tank"/>.</summary>
    public static bool Has(Hero hero) => hero.Record.Role == Role.Tank;
}
