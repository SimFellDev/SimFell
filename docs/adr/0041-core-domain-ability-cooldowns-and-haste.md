# 0041. Ability cooldowns, haste and Cooldown Recovery

Status: Accepted

## Context

Game data field `cooldownTimeRateScalesOff` lists the attributes an ability's cooldown runs with. Haste in it on a
single-charge ability divides the cooldown. Haste in it on an ability with charges reads in the tooltip as "Cooldown
Acceleration equal to your Haste". For Rime the list has Haste on Cold Snap alone. The list omits CooldownRecovery for every
weapon ability and for any ability whose cooldown effect is static. Game data field `castTimeScalesWithHaste` marks a cast
time haste shortens. Cooldown recovery multipliers add up as the sum of their bonuses.

## Decision

- `Ability.SetCooldown(seconds, charges, scalesWithHaste)` sets `CooldownScalesWithHaste` for a single-charge ability and
  `ChargesRechargeWithHaste` for an ability with charges when `scalesWithHaste` is true. A weapon ability has neither.
- With `CooldownScalesWithHaste`, `Ability.TriggerCooldown` divides the cooldown by (1 + haste) once, when it starts.
- With `ChargesRechargeWithHaste`, haste adds to the recovery rate while charges recharge.
- `Ability.IgnoresCooldownRecovery` is true for every weapon ability (set in the constructor) and for an ability whose
  cooldown effect is static. Its cooldown runs outside the Cooldown Recovery attribute.
- `Ability.CastTimeScalesWithHaste` follows `castTimeScalesWithHaste`. `GetAdjustedCastTime` divides the cast time by
  (1 + haste) when it is true.
- `AuraContainer.SumBonuses` sums (value - 1) over every active modifier of a stat type, with no regard to stacks or the
  modifier's op. Cooldown recovery multipliers add up this way.

## Code

- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.SetCooldown`, `Ability.TriggerCooldown`,
  `Ability.CooldownScalesWithHaste`, `Ability.ChargesRechargeWithHaste`, `Ability.IgnoresCooldownRecovery`,
  `Ability.CastTimeScalesWithHaste`
- `src/FellowshipSim.Core/Domain/Aura.cs`: `AuraContainer.SumBonuses`
