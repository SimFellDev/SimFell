# 0189. A replay takes the hero's max health, deaths and resources from the log

Status: Accepted

## Context

- The log's max health (the combatantinfo's health) is the max health with the auras the hero has as the fight begins.
  D1fBhVPkwYKXWbpr fight 1, player 1, has 22,497 in its combatantinfo with Patient Soul (effect 2150, MaxHealth × 1.05)
  up, and 22,496 and 21,425 as its maxHitPoints with it and without it.
- The part of the logged max health that does not scale with Stamina is `BaseHealth` without Blood of the Undying's
  share (`StatBlock.LoggedBaseHealth`).
- Another player's Stamina aura up as the fight begins (Natural Selection) is in the log's max health too.
- The replayed hits of a health replay stop the hero's health at 1.
- A player's slice of the log has no other member's damage on itself.
- Spirit Points carry over from earlier pulls of the dungeon.
- The log shows a share of the Spirit Points at death, and other resources refilled or emptied.

## Decision

- `ReplayDriver` sets `Stats.LoggedMaxHealth` to the log's max health until `StartFromLoggedMaxHealth` takes the auras'
  part out.
- `StartFromLoggedMaxHealth` divides the log's max health by the starting auras' `StatType.MaxHealth` modifiers. It then
  removes the part of a carried Stamina aura with the carried Stamina factor (`StatBlock.MaxHealthWithStamina`).
- In a health replay `Hero.FollowsLog` is set: the auras the log shows come and go at the log's events
  (`FollowSituationalAuras`, `SyncToLog`), whatever the replayed hits and health do.
- In a health replay `SimulationContext.Deaths` is false, and the hero dies and returns at the log's events alone.
- `ReplayDriver` counts `OnMemberEffect` only for the hero's own member.
- Resources that carry over from earlier pulls start at the log's first reading, through `LogResources.StartsFromLog`
  (`StartFromLoggedResources`).
- `SetFromFirstReading` sets the resource at the moment of the log's first reading at or after the given time, so what
  the engine gains before it (regeneration) does not count twice.
- `Die`: for a replay without health, the cast or channel ends and the hero loses every aura except passive and
  situational ones and those with `AuraDef.KeepsOnDeath`. Damage over time on enemies goes on, except for an effect that
  ends on its source's death (`Hero.OnDied`). A health replay uses `SimulationContext.Kill`.
- A DPS hero's death follows upstream: it is no party member's death, with no `Kill` call.
- `Revive`: the player returns through `SimulationContext.Revive` at `Revive.HealthShare`, and every resource the log
  reports takes the log's first reading after it.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayDriver.cs`: `ReplayDriver` constructor, `ReplayDriver.StartFromLoggedMaxHealth`,
  `ReplayDriver.Run`, `ReplayDriver.StartFromLoggedResources`, `ReplayDriver.SetFromFirstReading`, `ReplayDriver.Die`,
  `ReplayDriver.Revive`
