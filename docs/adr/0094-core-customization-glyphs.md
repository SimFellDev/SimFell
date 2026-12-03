# 0094. Glyph bindings of The Sinister, The Vehement and The Wayfarer

Status: Accepted

## Context

- The Sinister is glyph 701: "Your [CORE] abilities have increased Critical Strike chance and increased Critical Strike
  power" by rank. Combat logs: Bursting Ice's pulses (effect 1396) crit for the same multiple of a normal pulse with the
  glyph as without it. Crit over normal, log against engine: Slick and Loreuxe match the multiple without the glyph's crit
  power (4Ln6PQZCRzc7Wpta fights 77 and 78, jHDC613ZzbTYR8wW fight 18). The pulses also crit less often than the engine's
  chance with the glyph's. Freezing Torrent's ticks in the same fights have the glyph: their crit over normal matches the
  glyph's. No downloaded log has the glyph on Tariq, so Heavy Strike and Chain Lightning are UNVERIFIED.
- The Vehement is glyph 712. Every few BASIC abilities (`Constants.CounterThresholdByRank`) the target erupts. The eruption
  deals that hit's damage again (effect 3193, no crit) to all enemies around it, increased by the Critical Strike chance up
  to `Constants.CritChanceThreshold`. The counter is effect 3194. Beyond `Constants.TargetCountScaling` targets the eruption
  deals sqrt(TargetCountScaling / N) of its damage (fs_tc_uploads s3/gear_data.json). A Cold Snap crit on many enemies in
  the combat logs matches the formula exactly.
- The Vehement's counter advances once per cast of a BASIC ability, on the cast's first hit. Combat logs: Frost Bolt counts
  when the bolt hits, not when its cast completes. In nZwRApWB8aKPDQrk fight 3 (Mara) a Skittering Blades cast hitting 11
  to 15 enemies adds one stack.
- The Wayfarer is glyph 703: "Every interval you gain The Wayfarer, granting you Haste by rank for a duration. Each time you
  use your [CORE] ability, the time to The Wayfarer's next application is reduced within a range, relative to the cooldown
  of the [CORE] ability used. Abilities with no cooldown provide a minimum reduction." The buff is effect 3184. The time to
  the next application is effect 3183, "The Wayfarer will apply again once this expires". The first application is at the
  start of the fight.
- The Wayfarer's tooltip gives the range: "reduced by 0.2 to 8 seconds"; "Abilities with no cooldown provide 0.2 seconds
  reduction".
- The Wayfarer's fraction of a CORE ability's cooldown is 4/30, from the glyph 703 constants
  `CooldownReduction.MovementAbilityCooldownFractionMultiplier` and `MovementAbilityCooldownDenominator`. Combat logs: each
  cycle is `Constants.Cooldown` less that fraction of the cooldown of each Bursting Ice and Freezing Torrent completed in it
  (N18KtgP3rvpYGm24 fight 27, Rzg1nQNHpm2fhYtB fight 23). A cast taking the time past 0 applies The Wayfarer as the cast
  completes.
- Effect 3183 has the tags System and no RemoveOnDeath.

## Decision

- `TheSinister.Bind` adds the crit chance and the crit power to every Core ability of the hero except `BurstingIce`. The crit
  power multiplies the ability's crit multiplier (`Ability.CritPowerMultiplier`), as Biting Cold's does. Only the ability's
  own hits have the bonus. Hits of an effect the ability applies have none.
- `TheVehement.Bind` marks each BASIC cast at `Hero.OnCastResolving`. The first hit of that ability takes the mark and
  advances the counter; the cast's later hits find no mark. `TheVehement.TakeMark` drops a mark no hit takes in
  `TheVehement.MarkSeconds`, so a cast with no hit never counts another cast's second hit.
- `TheVehement.Bind` applies `Constants.TargetCountScaling` as sqrt(TargetCountScaling / N) to the eruption beyond that many
  enemies, and caps the crit chance term at `Constants.CritChanceThreshold`.
- `TheWayfarer.MinReductionSeconds` is 0.2 and `TheWayfarer.MaxReductionSeconds` is 8.0, from the tooltip.
  `TheWayfarer.ReductionPerCooldownSecond` is 4/30. A completed CORE cast takes its cooldown times that fraction, clamped to
  the range, off `TheWayfarer.OnCooldown`. A reduction past 0 removes the aura, and the removal grants The Wayfarer.
- `TheWayfarer.OnCooldown` has `KeepsOnDeath`, so the cooldown stays through the hero's death.
- `TheWayfarer.Bind` grants the first application at the fight's first ability cast (`Hero.OnCastStarted` with no
  `OnCooldown` aura). That cast stands for the glyph's application at the start of the fight.

## Consequences

Two Vehement cases in the logs have no model. gpfHLmTBrqcd3Zn4 fight 37 erupts one hit early, each time on a Cold Snap
that consumed Frostwyrm's Spite with the counter near its threshold. PCaMVTFbZzNLrfx3 fight 5 never does in the same
situation. In nZwRApWB8aKPDQrk fight 3 the eruption lands a few milliseconds before the cast's own hits; the engine's
eruption follows the first hit.

## Code

- `src/FellowshipSim.Core/Customization/Glyphs/TheSinister.cs`: `TheSinister.Bind`
- `src/FellowshipSim.Core/Customization/Glyphs/TheVehement.cs`: `TheVehement.Bind`, `TheVehement.TakeMark`, `TheVehement.MarkSeconds`
- `src/FellowshipSim.Core/Customization/Glyphs/TheWayfarer.cs`: `TheWayfarer.MinReductionSeconds`, `TheWayfarer.MaxReductionSeconds`, `TheWayfarer.ReductionPerCooldownSecond`, `TheWayfarer.OnCooldown`, `TheWayfarer.Bind`
