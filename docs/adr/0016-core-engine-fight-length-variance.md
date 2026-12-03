# 0016. A fight's length variance comes from the seed's hash, apart from the fight's dice

Status: Accepted

## Context

`length_variance` varies a training fight's length, or each dungeon pull's duration and its groups' times. A seed has
the same fight in every run.

## Decision

- `FightOptions.LengthVariance` spreads a value over plus or minus that share of it: 0.2 gives 240 to 360 s for a 300 s
  sim. The values are the training dummies' fight length, or a dungeon pull's `DungeonPull.DurationSeconds` and its
  groups' `EnemyGroup.FirstSeenSeconds` and `EnemyGroup.DiesSeconds`.
- `FightOptions.VarianceScale` is the same for a seed in every run.
- `FightOptions.Uniform` derives the share in [0, 1) from `SimulationRng.SeedHash` of the seed, so the fight's length
  variance leaves the fight's own dice untouched.

## Code

- `src/FellowshipSim.Core/Engine/FightOptions.cs`: `FightOptions.LengthVariance`, `FightOptions.Length`,
  `FightOptions.VarianceScale`, `FightOptions.Uniform`
