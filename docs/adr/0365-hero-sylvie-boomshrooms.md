# 0365. SylvieGarden keeps the Boomshrooms, and Shroomsplosion shows the mature ones as stacks

Status: Accepted

## Context

- Ability 1073: a budding Boomshroom reaches full maturity after `GrowthDuration` 3 seconds and lasts `LifeTime` 60
  seconds. One buds where each plant expires.
- Game data (Boomshroom minion Blueprint) grows a Boomshroom in 0.5 x `GrowthDuration` 3 = 1.5 s.
- The combat logs show no aura of the mature Boomshrooms.

## Decision

- `SylvieGarden.AddBoomshrooms` keeps each Boomshroom's mature time and end.
- `Shroomsplosion.GrowthScale` is 0.5. `Shroomsplosion.Bud` matures a Boomshroom `GrowthDuration` x `GrowthScale` after
  it buds.
- `Shroomsplosion.Mature` is an internal aura with the mature Boomshrooms as stacks, for action lists as
  `buff.boomshrooms.stack`.

## Code

- `src/FellowshipSim.Core/Heroes/Sylvie/SylvieGarden.cs`: `SylvieGarden`, `SylvieGarden.AddBoomshrooms`
- `src/FellowshipSim.Core/Heroes/Sylvie/Abilities/Shroomsplosion.cs`: `Shroomsplosion.GrowthScale`, `Shroomsplosion.Bud`,
  `Shroomsplosion.Mature`
