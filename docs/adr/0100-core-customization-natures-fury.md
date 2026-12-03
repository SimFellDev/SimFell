# 0100. Nature's Fury: first hit at the cast's end, bounces 0.3 s apart on enemies not yet hit

Status: Accepted

## Context

- Nature's Fury is weapon ability 161 with a hasted cast (game data).
- Combat logs JW7pzaBxMd9bNCZK fight 112 and jHDC613ZzbTYR8wW fight 21, two Vigour players: the first hit lands as the
  cast ends, and each bounce lands 0.3 s after the previous one. Ability 13's `JumpDelay` is 0.15.
- The user stated that each enemy is hit at most once: the bounces go to enemies not yet hit and stop when none remain.
- Game data tuning `MaxEnemyTargets` of ability 13, the bounce ability weapon power 356 grants, is 4.
- UNVERIFIED: no Rime log has Nature's Fury. The game's damage spread for it differs from the engine's usual spread.

## Decision

- `NaturesFury.Hits` is 4 and `NaturesFury.BounceSeconds` is 0.3.
- `NaturesFury.Execute` schedules the first hit at the cast's end with `Constants.InitialHitPowerScaler`, then each bounce
  `BounceSeconds` after the previous one on an active enemy not yet hit, and stops when none remains.
- Nature's Fury uses the engine's usual damage spread.

## Code

- `src/FellowshipSim.Core/Customization/WeaponAbilities/NaturesFury.cs`: `NaturesFury.Hits`, `NaturesFury.BounceSeconds`,
  `NaturesFury.Execute`
