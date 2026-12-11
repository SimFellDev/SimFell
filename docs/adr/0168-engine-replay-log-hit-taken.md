# 0168. A logged hit on the player keeps the log's own fields and readings

Status: Accepted

## Context

A replay of a tank or a healer deals the enemies' logged hits to the player. A `damage` event of an actor that is no
player has the log's `unmitigatedAmount`, `amount`, `mitigated`, `absorbed`, `blocked`, `overkill` and `hitType`, and
the player's `targetResources`. The health in `targetResources` is the health before the hit in some events and after it
in others.

The log caps `amount` at the player's health and records the rest as `overkill`. The engine's `DamageTaken` amount has
no cap.

An enemy's cast event has the player's resources after its hit, so it gives no reading before the hit.

The logged `amount` subtracts the absorb left after the hit (game serializer 0x145275470, builder 0x145296FB0).
FellowshipLogs' `mitigated` is a number of its own. The sum `unmitigated = amount + overkill + mitigated + absorbed`
therefore fails on 6.1% of the enemies' hits on players.

Some hits on the player come from a player: another hero's Stagger ticks, Xavian's Aura of Solace transfers, and a
player's own abilities in a dungeon that turns them on the player.

## Decision

- `LogHitTaken` has the log's `unmitigatedAmount`, `amount`, `mitigated`, `absorbed`, `blocked`, `overkill` and
  `hitType` as they are.
- `LogHitTaken.AbilityType` is the ability's `type` in the report's `master_data.abilities`, FellowshipLogs' ability
  type. It is null for a report with no such entry.
- `LogHitTaken.Hp` is the player's health in the event, before or after the hit as the log has it. It is null for an
  event with none.
- `LogHitTaken.HealthAmount` is `amount + overkill`: the hit's amount to health with no cap at the health left, for
  comparison with the engine's uncapped `DamageTaken` amount.
- `LogHitTaken.AbsorbLeft` is the player's absorb pool after the hit (`targetResources.absorb`), null for an event with
  none.
- `LogHitTaken.AbsorbBefore` is the `absorb` of the player's resources at the player's latest event before the hit,
  skipping an enemy's cast event. It is null when no earlier event has one.
- `LogHitTaken.ResourceSharesAt` has the share of its maximum of each resource with
  `LogResources.LogResource.AtHitsTaken`, keyed by log resource type, from the hit's `targetResources`. It is null for a
  hero with no such resource. `LogHitTaken.ResourceSharesBefore` has the same shares at the player's latest event before
  the hit with them, skipping an enemy's cast event.
- `LogHitTaken.FromPlayer` is true for a hit from a player. `ReplayObservations.HitsFromPlayers` counts them.
- `LogHitTaken.MitigationUnlogged` is true for a hit from a player with neither `unmitigatedAmount` nor `absorbed`.
- `LogHitTaken.SumHolds` is true when `unmitigated` equals `HealthAmount + mitigated + absorbed` to within 1. The replay
  compares the hits with `SumHolds` alone.

## Code

- `src/FellowshipSim.Engine/Replay/LogHitTaken.cs`: `LogHitTaken`, `LogHitTaken.AbilityType`, `LogHitTaken.Hp`,
  `LogHitTaken.HealthAmount`, `LogHitTaken.AbsorbLeft`, `LogHitTaken.AbsorbBefore`, `LogHitTaken.ResourceSharesAt`,
  `LogHitTaken.ResourceSharesBefore`, `LogHitTaken.FromPlayer`, `LogHitTaken.MitigationUnlogged`, `LogHitTaken.SumHolds`
