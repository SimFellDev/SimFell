# 0035. SimulationContext keeps per-hit work free of hashing and allocation

Status: Accepted

## Context

A fight deals many hits and casts, and each one reaches `SimulationContext`. Hits use few name strings, mostly
constants, so the same string instance recurs. A C# closure's captures are allocated where their scope begins, so a
lambda in a method allocates on every call of that method, including calls that never reach the lambda.

## Decision

- Damage totals by name are a list in the order each name first dealt damage. Names equal but for case share one total
  (`_damageSlotByName`, `StringComparer.OrdinalIgnoreCase`). A hit finds its total by the name's string instance
  (`_damageSlotByInstance`, `ReferenceEqualityComparer`) with no hashing of the characters.
- Ahead of the instance dictionary, `Deal` checks a cache of 64 recent name instances (`RecentDamageNames`), indexed by
  the low bits of the instance's `RuntimeHelpers.GetHashCode`.
- `ActiveEnemies` is a snapshot list. An enemy arriving, dying or leaving sets it to null, and the next read builds a new
  list. No list changes in place.
- `ActiveEnemiesExcept` keeps its list until the `ActiveEnemies` list or the target changes. A list once made never
  changes.
- `PendingHit` objects are pooled (`_hitPool`, `RentHit`, `ReturnHit`). A hit returns to the pool once it has landed. A
  hit still travelling at `Reset` leaves with the cleared queue.
- `BeginCast(Hero, Ability, EnemyTarget?, SimTime, PartyMember?)` is a method of its own, so `Activate` allocates the
  completion closure only for a cast with a cast time.
- `LandInLastTick` is a method of its own, so `Land` allocates its closure only for a hit in a tick's last execution.

## Code

- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext._damageByName`,
  `SimulationContext._damageSlotByName`, `SimulationContext._damageSlotByInstance`, `SimulationContext.RecentDamageNames`,
  `SimulationContext.Deal`, `SimulationContext.DamageSlot`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.ActiveEnemies`,
  `SimulationContext.ActiveEnemiesExcept`, `SimulationContext.GetOrSpawnEnemy`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext._hitPool`, `SimulationContext.RentHit`,
  `SimulationContext.ReturnHit`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.Activate`, `SimulationContext.BeginCast`,
  `SimulationContext.Land`, `SimulationContext.LandInLastTick`
