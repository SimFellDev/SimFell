# 0021. HealthRecorder's damage taken rows and death causes

Status: Accepted

## Context

- Hits of one enemy ability come in runs.
- When a hit kills a member, the death event comes first, inside the hit (`SimulationContext.DealDamageTo`), and the hit's
  event follows.
- A tank's sim (`ExternalHealing`) counts a death toward the fight's deaths with no time dead and the hero at full health.
- An imported hero has no name.

## Decision

- `HealthRecorder.OnDamageTaken` keeps the last enemy ability's tally rows (`_lastHeroRow`, `_lastPartyRow`) for speed.
- A death is pending (`_pendingDeath`) until the killing hit's event, and takes its cause from that hit.
- `HealthRecorder.OnExternalDied` counts a tank's sim death toward the fight's deaths with no time dead and the hero at full
  health. Its ability is the killing hit's.
- `PartyMember.TallyName` is the `TallyName` of a member's spec name, or of its hero's name for a member with no spec
  name. `HealthRecorder.Name` is its `Name`.
- `MonteCarloChunk.TakenTotals` is one enemy ability's hits added up, or one member's hits with `Id` 0 and no `Creature`.

## Code

- `src/FellowshipSim.Core/Engine/HealthRecorder.cs`: `HealthRecorder.OnDamageTaken`, `HealthRecorder.OnExternalDied`,
  `HealthRecorder.Name`, `HealthRecorder._pendingDeath`
- `src/FellowshipSim.Core/Domain/PartyMember.cs`: `PartyMember.TallyName`
- `src/FellowshipSim.Core/Engine/MonteCarloChunk.cs`: `MonteCarloChunk.TakenTotals`
