# 0340. Owed in Blood is a situational aura, and a cast uses stacks removed in the same moment

Status: Accepted

## Context

- Owed in Blood's stacks come from Blood Feathers Gunde walks over, so no ability grants them.
- A replay follows the log's stacks. The log removes them in the same moment as the cast that uses them, so the cast
  can come just after the removal.
- A sim picks up a Blood Feather about half a second after it spawns.

## Decision

- `Gunde.Initialize` adds `OwedInBlood.Buff` to `Hero.SituationalAuras`. A sim therefore starts a Gunde fight with one
  Owed in Blood stack, and a replay follows the log's stacks.
- `OwedInBlood._saved` is the game's `SavedDotDamage`: the Rend damage the held stacks save.
- `OwedInBlood._removed` holds the stacks and saved damage the buff had when last removed, and the time.
  `OwedInBlood.Stacks` and `OwedInBlood.Saved` take them when the cast comes at that same time.

## Consequences

- A functional test of Owed in Blood's stacks removes the starting stack first.
- A test that removes the stacks waits 10ms before a cast that must find none.
- A test waits at least a second after a feather spawns before it reads the stacks.

## Code

- `src/FellowshipSim.Core/Heroes/Gunde/Gunde.cs`: `Gunde.Initialize`, `Gunde.CollectFeathers`, `Gunde.FeatherPickupSeconds`
- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/OwedInBlood.cs`: `OwedInBlood._saved`, `OwedInBlood._removed`, `OwedInBlood.Stacks`, `OwedInBlood.Saved`
- `tests/FellowshipSim.Tests/Functional/Gunde/GundeResourceEconomy.cs`
- `tests/FellowshipSim.Tests/Functional/Gunde/GundeAbilities.cs`
