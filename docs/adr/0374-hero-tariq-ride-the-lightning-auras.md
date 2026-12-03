# 0374. Ride the Lightning's Haste and Fury ticks

Status: Accepted

## Context

- Effect 2753 gives Haste while Thunder Call or Raging Tempest is active. Effect 1745 gives Fury every
  `Constants.RageIncreaseTickInterval`, a share of maximum Fury. The combat logs show neither as a buff.
- Raging Tempest removes Thunder Call and takes over from it.
- The Fury ticks are hasted by the haste as Thunder Call is cast, for the whole buff (confirmed in game, 2026-11-01).

## Decision

- `RideTheLightning.HasteBuff` is an internal aura. `RideTheLightning.Bind` applies it on `Hero.OnCastCompleted` of
  `ThunderCall` for `ThunderCall.AbilityDuration` and of `RagingTempest` for `RagingTempest.BuffSeconds`.
- On each such cast, the earlier Fury ticks stop and new ones start.
- The tick period is `Constants.RageIncreaseTickInterval / (1 + haste)` at the cast, kept until the buff ends. Each tick
  gives `Constants.RageIncreaseRagePerTick` times `Tariq.Fury.Max` while `Tariq.IsCharged`.

## Code

- `src/FellowshipSim.Core/Heroes/Tariq/Talents/RideTheLightning.cs`: `RideTheLightning.HasteBuff`, `RideTheLightning.Bind`
