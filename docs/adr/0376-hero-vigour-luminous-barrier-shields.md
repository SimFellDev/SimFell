# 0376. Luminous Barrier's shields, Residual Luminosity and Enlightened Soul's ×1.25

Status: Accepted

## Context

Ability 996's tooltip: "RESIDUAL LUMINOSITY: When Luminous Barrier expires or is removed from a player, they gain Residual
Luminosity for 15 seconds, reducing all damage taken by 5%."

Enlightened Soul (talent 56) adds 3 seconds to each active Luminous Barrier at each Radiant Blast, up to the effect's full
duration (tuning `DotHotExtension.PeriodicEffectMaxDurationFactor` 1). Combat logs: with Enlightened Soul, 76 of 223
barriers of D1fBhVPkwYKXWbpr fight 1 and 46 of 188 of 1cAfr4DvZKzMqV76 fight 10 last over 12.1 s (the longest 38.8 s and
46.0 s). Without it, qrdKLXWa4yR81gHk fight 2 has 114 of 323 at 12 s and 9 over 12.1 s.

Enlightened Soul's record has tuning `DotHotExtension.DoTHotCoefficientScaler` 1.25. Combat logs: the one Vigour of the 24
slices without Enlightened Soul, qrdKLXWa4yR81gHk fight 2, has 0.800 of the engine's barrier with that ×1.25 on 325 of 325
applications, the first at 16.1 s. The 23 Vigours with it have 0.97 to 1.02. That Vigour has Radiant Soul (talents 651,
656, 654, 393, 566, 179, 653).

Radiant Soul (talent 654) has the tooltip text "Rune of Renewal's healing, Luminous Barrier's absorb, and Soulbrand's damage
is increased by 25%". Its record's `changes` are HealScale and DamageScale MultiplyCompound 1.25 on abilities 994, 995 and
999 and effects 1315, 1319 and 2432 (tuning `DoTHotCoefficientScaler` 1.25), with no Luminous Barrier ability or effect.

The Mystic raises Luminous Barrier's shield (ADR 0095). The log's `applybuff` event has the amount before the raise, and the
`refreshbuff` event after it the raised amount.

## Decision

- `LuminousBarrier.Shield` replaces the hero's shield on the member, and applies `LuminousBarrier.Residual` when it
  replaces one.
- `LuminousBarrier.Connect` applies `Residual` when a shield is used in full.
- The end handler of `LuminousBarrier.ScheduleEnd` applies `Residual` to a shield still on the member at its end. A shield
  used up or replaced already gave its `Residual`, and a shield extended since has a later end.
- `LuminousBarrier.Extend` adds seconds to each of the hero's shields on the party, up to `DurationSeconds`, and schedules
  the new end.
- `EnlightenedSoul.Bind` adds `Constants.DotHotExtensionDoTHotCoefficientScaler` to `LuminousBarrier.PowerMultipliers`.
  `RadiantSoul.Bind` adds its 1.25 to `RuneOfRenewal.PowerMultipliers` and `Soulbrand.PowerMultipliers` alone.

## Code

- `src/FellowshipSim.Core/Heroes/Vigour/Abilities/LuminousBarrier.cs`: `LuminousBarrier.Shield`,
  `LuminousBarrier.ScheduleEnd`, `LuminousBarrier.Extend`, `LuminousBarrier.Connect`, `LuminousBarrier.Residual`
- `src/FellowshipSim.Core/Heroes/Vigour/Talents/EnlightenedSoul.cs`: `EnlightenedSoul.Bind`
- `src/FellowshipSim.Core/Heroes/Vigour/Talents/RadiantSoul.cs`: `RadiantSoul.Bind`
