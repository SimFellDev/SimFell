# 0131. Ultimatum's cooldown reduction adds to the hero's

Status: Accepted

## Context

Dungeon affix 16 has the text: "Bosses deal 5% more damage and have 10% more health. BONUS Heroes' ability cooldowns are
reduced by 10%." Its cooldown reduction is game data: modifier CooldownReduction (Additive) of effect 26, tuning
CooldownReductionIncrease, 0.10.

In 12 replays of 6 Ultimatum fights (4Ln6PQZCRzc7Wpta 72, c6QH41C2dYq7P3zb 13, Cf7npHNzRmALFJQy 1, GXFz3pZ94aQr2chV 3,
J8NxpFaC7Vjq2mZc 7, pWmcV42K39GHTLQX 23), the replay's cooldown issues fall with the reduction added, and fall less with
it multiplied with the hero's. A replay takes the enemies' health from the log.

## Decision

- `Ultimatum.CooldownReduction` (0.10) is added to the hero's `CooldownReductionPct` (`Ultimatum.ApplyToHero`).
  Static cooldowns and relic powers keep their cooldown (ADR 0041, ADR 0104).
- The boss damage and health parts change nothing in a replay, because a replay has the enemies' health from the log.
- `Ultimatum.Begin` restores the hero's cooldown reduction at `AffixRun.Ended`, keeping changes other sources made
  during the fight.

## Code

- `src/FellowshipSim.Core/Dungeons/Affixes/Ultimatum.cs`: `Ultimatum.CooldownReduction`, `Ultimatum.ApplyToHero`,
  `Ultimatum.Begin`
