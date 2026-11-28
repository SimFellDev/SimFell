using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests;

/// <summary>Preset flags of the tests' hits on a member.</summary>
public static class TestFlags
{
    /// <summary>
    /// A hit with no outcome roll and no Armor, Avoidance or area term: the incoming damage multipliers and both schools' pairs
    /// alone.
    /// </summary>
    public const EffectCalculationFlags NoRoll = EffectCalculationFlags.IncomingMultipliers
        | EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier
        | EffectCalculationFlags.MagicDamageReduction | EffectCalculationFlags.MagicalIncomingDamageMultiplier;
}
