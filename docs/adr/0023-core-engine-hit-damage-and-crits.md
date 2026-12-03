# 0023. A hit's damage is computed on release and again on landing

Status: Accepted

## Context

A hit with a travel time lands after the hero's stats may have changed. The game data's grievous crit scalar is 1.0: a
grievous crit's multiplier is (crit chance - 1) x the scalar + the crit multiplier. A projectile can outlive its target,
and its return still matters (a swallow comes back).

## Decision

- `GrievousCritScalar` is 1.0. A crit chance above 100% is a grievous crit: base x (crit multiplier + overflow x
  `GrievousCritScalar`).
- `ApplyDamage` with `compute` evaluates it on release, to decide crit and travel, and again on landing, where the hit
  deals damage with the stats of that moment. `onLanded` gets the damage dealt, 0 when the hit hit nothing. A `snapshot`
  hit keeps its numbers from release.
- `ApplyDamage` with fixed numbers has no dependence on the landing moment. A `snapshot` hit lands with the time of its
  release. A hit with an `abilityGroup` is part of that ability in the report.
- `Land` of a hit on a target already gone deals nothing, calls `onLanded` with 0 and returns the hit to the pool.
- `DealLoggedHit` deals a fixed amount with no `IOutcomeSource` call. A replay uses it for each logged hit no engine hit
  matched.
- `CurrentTickFraction` is the fraction of a full tick being dealt. It is below 1 during the partial final tick of a
  periodic effect.

## Code

- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.GrievousCritScalar`,
  `SimulationContext.ApplyDamage`, `SimulationContext.Request`, `SimulationContext.Land`,
  `SimulationContext.DealLoggedHit`, `SimulationContext.CurrentTickFraction`
