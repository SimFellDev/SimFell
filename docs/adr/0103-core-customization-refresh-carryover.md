# 0103. A refreshed buff keeps up to 0.3 of its duration from the time left

Status: Accepted

## Context

CRAbilitySystemGlobals `GameplayEffectRefreshDurationCarryOverLimit` is 0.3 (`DefaultGame.ini`; settings.json
`effectDurationRefresh`). It applies to an effect with `EffectLogic.CarryOverDuration` and no `EffectLogic.Proc`. Effect
2174 (Martial Initiative) is such an effect. The refresh routine is at 0x1452D7CD0 of build 26320967.

Combat logs of Martial Initiative: a refresh lasts the duration plus the time left, up to 1.3 x the duration. Sylvie,
3nm4cBv9ACQw7THd fight 7, a 6.4 s duration: refreshes of 8.192 s with 1.76 s left at 29.516, 7.880 s with 1.45 s left at
36.261, and 8.320 s with 2.59 s left at 119.510. kYCNMwGW6cRKngr2 fight 2: 7.321 s with 0.89 s left at 22.708, and
8.319 s with 2.09 s left at 61.544.

The Philosopher's buff (effect 3189) has a carry-over fraction measured from combat logs. In yMAZVJL9hTpFjqbC fight 7 a
refresh with enough time left is removed later than a fresh buff. A refreshed buff outlasts `Constants.Duration`.

## Decision

- `MartialInitiative.RefreshCarryover` is 0.3, the game setting's value. `MartialInitiative.Buff` sets
  `RefreshCarryoverFraction` to it.
- `ThePhilosopher.RefreshCarryoverFraction` is 0.3, the value measured from the logs. `ThePhilosopher.Buff` sets
  `RefreshCarryoverFraction` to it.

## Code

- `src/FellowshipSim.Core/Customization/Aspects/MartialInitiative.cs`: `MartialInitiative.RefreshCarryover`,
  `MartialInitiative.Buff`
- `src/FellowshipSim.Core/Customization/Glyphs/ThePhilosopher.cs`: `ThePhilosopher.RefreshCarryoverFraction`,
  `ThePhilosopher.Buff`
