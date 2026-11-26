namespace FellowshipSim.Core.Domain;

/// <summary>One row of the game data's <c>DT_EffectCalculationPresets</c>: its <see cref="Name"/>, its <see cref="Flags"/> and its <see cref="DefaultSpread"/>.</summary>
/// <param name="Name">Row name.</param>
/// <param name="Flags">The flags <see cref="SimulationContext.DealDamageTo"/> and the enemy actions read.</param>
/// <param name="DefaultSpread">Spread of a hit whose coefficient has none.</param>
public sealed record EffectCalculationPreset(string Name, EffectCalculationFlags Flags, double DefaultSpread);
