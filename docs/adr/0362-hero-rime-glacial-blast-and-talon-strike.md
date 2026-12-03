# 0362. Glacial Assault's explosion and Talon Strike built on Glacial Blast

Status: Accepted

## Context

- Glacial Assault is talent 38. Its explosion (ability 2023) deals 30% of the initial damage to nearby enemies. The text
  of ability 2023 gives a different fraction. Ability 2023 has maxTargets 40.
- Combat logs: the explosion is a fraction of the hit actually dealt (crit included), never crits itself, and loses
  damage as a square-root falloff beyond 12 targets (yMAZVJL9hTpFjqbC fight 7 @ 31.8s).
- Talon Strike is ability 2223 (Icy Talons) and replaces Glacial Blast. It deals one ice spike per Winter Orb spent and
  costs all Winter Orbs. It counts as a Glacial Blast for talents (Glacial Assault, the spender crit buffs).
- Per the user: Talon Strike with Glacial Assault is free and fires as if cast with full Winter Orbs. Rising Talons never
  uses Glacial Assault in the logs.
- Inferred from logs, against the tooltip's silence: across 10 logs, counting the full-orb spikes of a Glacial Assault
  Talon Strike as spent for Wisdom of the North removes most Ice Blitz cooldown misses. Some casts still come just as
  Ice Blitz returns, so the count is not too fast.

## Decision

- `GlacialBlast.Explode` runs from the hit's `onLanded` with the damage it dealt. It strikes up to
  `GlacialBlast.GlacialAssaultExplosionMaxTargets` (40) enemies other than the target for
  `GlacialBlast.GlacialAssaultExplosionFraction` (0.30) of that damage, with sqrt(T/N) beyond
  `GlacialBlast.GlacialAssaultExplosionTargetThreshold` (12), and `canCrit: false`.
- `TalonStrike` derives from `GlacialBlast` and overrides only `GetAdjustedCastTime` (instant), `MeetsRequirements` and
  `Execute`.
- With Glacial Assault, `TalonStrike.Execute` spends no Winter Orb and deals `Rime.MaxWinterOrbs` spikes. It reports
  those spikes to `Hero.NotifyResourceSpent` for `Rime.WinterOrbsResource`, the count Wisdom of the North reads.

## Code

- `src/FellowshipSim.Core/Heroes/Rime/Abilities/GlacialBlast.cs`: `GlacialBlast.GlacialAssaultExplosionFraction`,
  `GlacialBlast.GlacialAssaultExplosionTargetThreshold`, `GlacialBlast.GlacialAssaultExplosionMaxTargets`,
  `GlacialBlast.Explode`
- `src/FellowshipSim.Core/Heroes/Rime/Abilities/TalonStrike.cs`: `TalonStrike.Execute`
