# 0041. Ability cooldowns, haste and Cooldown Recovery

Status: Accepted

## Context

Game data field `cooldownTimeRateScalesOff` lists the attributes an ability's cooldown runs with. Haste in it on a
single-charge ability divides the cooldown. Haste in it on an ability with charges reads in the tooltip as "Cooldown
Acceleration equal to your Haste". For Rime the list has Haste on Cold Snap alone. The list omits CooldownRecovery for every
weapon ability, every relic ability and any ability whose cooldown effect is static. An auto attack has no cooldown effect
(`GA_*AutoAttack`, build 27271866). Under Fated Strike's Glorious Purpose, +200% Cooldown Recovery, the median time
between swings is unchanged: Gunde 832 ms and 835 ms (2NwV9b6jdhFnzXJk fight 2), Meiko 1135 ms and 1136 ms (the same
fight) and 1668 ms and 1669 ms (3M2vWr8taxVfTQFY fight 53). Game data field `cooldownDurationScalesOff` lists
CooldownReduction for a cooldown it shortens. Both fields are empty for a static cooldown (build 27271866): the
interrupts, the dispels and Anchor. Cooldown Reduction and Cooldown Recovery leave it unchanged. Taunt has two charges
and CooldownRecovery in `cooldownTimeRateScalesOff`. An ability with charges lists no CooldownReduction. Game data field
`castTimeScalesWithHaste` marks a cast time haste shortens. Cooldown recovery multipliers add up as the sum of their
bonuses. The duration of a cooldown and of a charge's recharge is
`(1 - CooldownReduction) x ((CooldownDuration + CooldownPreAdditives) x CooldownMultipliers + CooldownPostAdditives)`. One
builder (0x145094C00, called by `ApplyCooldown` 0x14508BD20) makes both, and `CRChargeEffect`'s constructor (0x145099260)
uses `CRCooldownReductionMagnitudeCalc` (0x14509CE30). CooldownRecovery and Haste are in a charge's time rate
(build 27271866).

`SimTime` is in whole milliseconds, so a recharge with a fraction of a millisecond ends at the nearest one. With a charge
back only at the next millisecond after that time, a cooldown of the length of the global cooldown misses the decision at
its end and waits for the next: Gunde's swings were at every second global cooldown.

## Decision

- `CooldownState.Advance` gives a charge back at `CooldownState.NextChargeAt`, the recharge's end in whole milliseconds.
- `Ability.SetCooldown(seconds, charges, scalesWithHaste)` sets `CooldownScalesWithHaste` for a single-charge ability and
  `ChargesRechargeWithHaste` for an ability with charges when `scalesWithHaste` is true. A weapon ability has neither,
  and `TwilightSkybolt` alone sets `ChargesRechargeWithHaste` itself.
- With `CooldownScalesWithHaste`, `Ability.TriggerCooldown` divides the cooldown by (1 + haste) once, when it starts.
- With `ChargesRechargeWithHaste`, haste adds to the recovery rate while charges recharge.
- `Ability.IgnoresCooldownRecovery` is true for every weapon and relic ability (set in the constructor), for an ability whose
  cooldown effect is static and for an auto attack. Its cooldown runs outside the Cooldown Recovery attribute.
- `Ability.IgnoresCooldownReduction` is true for an ability whose cooldown effect is static, for an auto attack and for
  Wild Swing. `Ability.TriggerCooldown` takes no Cooldown Reduction off its cooldown.
- `Ability.AddCooldownPostAdditive` adds seconds to the cooldown `Ability.SetCooldown` sets, before and after the call. A
  legendary's multiplier bound after an enchant therefore keeps the enchant's seconds whole.
- `Ability.CastTimeScalesWithHaste` follows `castTimeScalesWithHaste`. `GetAdjustedCastTime` divides the cast time by
  (1 + haste) when it is true.
- `AuraContainer.SumBonuses` sums (value - 1) over every active modifier of a stat type, with no regard to stacks or the
  modifier's op. Cooldown recovery multipliers add up this way.

## Code

- `src/FellowshipSim.Core/Domain/Hero.cs`: `CooldownState.Advance`, `CooldownState.NextChargeAt`
- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.SetCooldown`, `Ability.AddCooldownPostAdditive`, `Ability.TriggerCooldown`,
  `Ability.CooldownScalesWithHaste`, `Ability.ChargesRechargeWithHaste`, `Ability.IgnoresCooldownRecovery`,
  `Ability.IgnoresCooldownReduction`, `Ability.CastTimeScalesWithHaste`
- `src/FellowshipSim.Core/Domain/Aura.cs`: `AuraContainer.SumBonuses`
