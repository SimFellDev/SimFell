# 0098. Kindling's burn: one proc timer, a kept tick rhythm on refresh and a partial final tick

Status: Accepted

## Context

- Kindling is sigil 28 (ability 172, damage effect 104). Tooltip: "Your Damage Effects have a chance to burn the target,
  dealing a share of your Main Stat in fire damage to them over a duration". The heal over time has no effect on damage.
- The applied and refresh listeners at ability 172 have `InTriggerPeriodicExecutions` false: each application of a
  harmful effect rolls, and a damage over time tick does not. The roll is on one hasted proc timer for every target
  (`ScaleWithHaste` true).
- Each tick is `Constants.DotFlatDamageValueByRank` x Main Stat (effect 104's `DamageScale` modifier), preset
  `HeroMagicalOT` (crits, Expertise).
- Effect 104's `DurationMagnitude` is 9 s, not hasted. Its `Period` is 1.5 s: hasted, no tick on application, a partial
  final tick (asset tag `EffectType.Dot`).
- Effect 104 has `StackPeriodResetPolicy` NeverReset and `StackDurationRefreshPolicy` RefreshOnSuccessfulApplication.
  Combat logs GWChJ8P7tn6fHgV3 fight 20 @ 28.823 show the ticks keep their rhythm after a refresh, and the burn ends one
  duration after the refresh.
- The burn's duration runs out at its end, and the partial tick (the hasted progress left) comes on the next server
  frame.
- `Hero.OnDamageDealt` runs on every hit.

## Decision

- `Kindling.DurationSeconds` is 9.0 and `Kindling.TickSeconds` is 1.5.
- `Kindling.Bind` rolls one `RealPpm` on every hit that is not a damage over time tick (`Hero.DotDamageIds`) and on every
  `Hero.OnHarmfulEffectApplied`.
- A proc on a burning enemy restarts the burn's end and keeps its tick timer.
- The burn's ticks run on `HastedTimer.StartPeriod`, the game's period timer for an `EffectType.Dot` effect.
- At the burn's end, the partial tick comes `AuraContainer.ExpiryLagSeconds` later, scaled by the hasted progress of the
  period.
- The `Hero.OnDamageDealt` handler captures nothing per hit, and the burn's closures exist only from its ignition. This is
  for speed.
- `KindlingDot` has `LogIds.Effect(104)` as its damage log ID, and `Kindling.Bind` adds it to `Hero.DotDamageIds`.

## Code

- `src/FellowshipSim.Core/Customization/Sigils/Kindling.cs`: `Kindling.DamageEffectId`, `Kindling.DurationSeconds`,
  `Kindling.TickSeconds`, `Kindling.Bind`, `Kindling.Burn`, `Kindling.KindlingDot`
