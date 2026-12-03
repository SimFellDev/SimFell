using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests;

public static class TestFlags
{
    public const EffectCalculationFlags NoRoll = EffectCalculationFlags.IncomingMultipliers
        | EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier
        | EffectCalculationFlags.MagicDamageReduction | EffectCalculationFlags.MagicalIncomingDamageMultiplier;
}
