# 0167. A replay script reads health above a unit's maximum as 0

Status: Accepted

## Context

- The log writes a health below 0 as an unsigned 32-bit number. It is above the unit's maximum. A killing blow on an
  enemy has one: 1p7AXmHfwV9CYMxR fight 30 @ 157.097 logs 4294950962 of 726971. A dead player's events have one too.
- Many returns of a dead player have no `resurrect` event: a release, or a wipe.
- Health-dependent effects need each enemy's health.

## Decision

- `Builder.SampleEnemyHealth` samples an enemy's health from each event with the enemy as source or target. A health
  above the maximum is 0.
- `Builder.WriteHealth` writes a health above the maximum as 0.
- `Builder.Alive` is true for a health above 0 and at most the maximum. `Builder.FollowPlayerDeath` revives the player at
  a `resurrect` event on them, or at their first event with an `Alive` health.
- `Builder.FollowMembers` samples each other player's health from every event with them as source or target, at the
  enemy health step `HealthSampleStep`. A member's death and return follow `FollowPlayerDeath`'s rule.
- `Builder.AddEnemyLifetimes` demises an enemy last seen `LastSeenBeforeEndMs` (2000 ms) or more before the fight's end,
  with `enemy_demise` reason `last_seen`.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayScriptBuilder.cs`: `Builder.SampleEnemyHealth`, `Builder.WriteHealth`,
  `Builder.Alive`, `Builder.FollowPlayerDeath`, `Builder.FollowMembers`, `Builder.FollowMember`,
  `Builder.AddEnemyLifetimes`, `ReplayScriptBuilder.LastSeenBeforeEndMs`
