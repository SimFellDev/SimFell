# 0018. SimulationContext's fight state: dice, party reads, deaths and enemies

Status: Accepted

## Context

A combat log names an enemy but has no game ID for it, and several creatures can share a name. A replay applies the
deaths the log has. Incoming hits and the party's side roll dice of their own in a sim with a party or incoming damage.

## Decision

- `PartyRng` is a second dice for every roll of an incoming hit and of the party's side, so the hero's rolls on `Rng`
  are the same with and without them. Its seed is `SimulationRng.SeedHash` of the fight's seed (`SeedRolls`).
- `Boss` is true while a dungeon boss is in combat, and in a training dummy fight against a boss.
- `AplMember` is the member an action list's `member.*` reads: each candidate of a `target_if` over the party in turn,
  and the picked member in that action's `if`. Outside them it is null, and `member.*` reads `HeroMember`.
- `Deaths` is the setting `deaths`. True lets a member at 0 health die. False stops a member's health at 1
  (`Health.Lose`).
- `ExternalHealing` is the external healing rule of a tank's sim with incoming damage. It is null in every other fight.
- `Kill` makes a member die at once whatever its health and asks no `PartyMember.BeforeDeath`, because it applies a
  death the log has.
- `GetOrSpawnEnemy` takes `SpiritPointValue` from the creatures with the enemy's name (`GameCreatures.Named`). Where
  several creatures have the name, the highest Spirit Points count.
- `EnemyDemising` is raised as an enemy dies or leaves combat, before its removal, so effects on it can still resolve.

## Code

- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.PartyRng`, `SimulationContext.SeedRolls`,
  `SimulationContext.Boss`, `SimulationContext.AplMember`, `SimulationContext.Deaths`,
  `SimulationContext.ExternalHealing`, `SimulationContext.Kill`
- `src/FellowshipSim.Core/Engine/SimulationContext.cs`: `SimulationContext.GetOrSpawnEnemy`,
  `SimulationContext.EnemyDemising`, `SimulationContext.RemoveEnemy`
