# 0051. EffectCalculationFlags are the flags of the game's calculation presets

Status: Accepted

## Context

Each effect has a calculation preset in the game data table `DT_EffectCalculationPresets`. A preset's flags name the
terms of the damage-taken calculation. `ApplySourceDifficultyMultipliers` scales an enemy's hit with
`DifficultyLevel.Damage`.

## Decision

- `EffectCalculationFlags` has the preset flags `SimulationContext.DealDamageTo` reads. A clear flag leaves its term out
  of the hit. `EffectCalculationPresets` has the rows.
- `EffectCalculationFlags.DifficultyMultipliers` is the game's `ApplySourceDifficultyMultipliers`.
  `SimulationContext.DealDamageTo` does not read it: the hit's source applies `DifficultyLevel.Damage` to the amount
  (`DamagePatternRun`).

## Code

- `src/FellowshipSim.Core/Domain/EffectCalculationFlags.cs`: `EffectCalculationFlags`, `EffectCalculationFlags.DifficultyMultipliers`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.DealDamageTo`
- `src/FellowshipSim.Core/Engine/DamagePatternRun.cs`: `DamagePatternRun`
