# 0102. Patient Soul is two situational auras: effect 2149 in a sim, both effects from the log in a replay

Status: Accepted

## Context

- Patient Soul is sigil 46. Tooltip: "Standing still for a time grants you Patient Soul, increasing your Max Health and
  your Expertise rating. Patient Soul persists for a time after you start moving."
- The game data has two effects of ability 1487, each with MaxHealth MultiplyCompound 1.05 at every rank and the rank's
  Expertise rating: 2149 while the hero stands still (infinite), and 2150 for 6 s after the hero moves.
- Combat logs D1fBhVPkwYKXWbpr fight 1, player 1: 2150 removed at 4.2 s, 2149 applied at 5.8 s and swapped for 2150 at
  7.4 s. Max health is 22,496 with either effect and 21,425 with neither.
- Combat logs zgxBpVKw2m71cDdk fight 5, the Xavian player: max health 36,355 with it and 34,623 from 2150's removal at
  430.1 s.
- An Ardeos combatantinfo of `RawGearStatsTests` shows 2150, and its logged health includes it.
- The engine has no hero movement.

## Decision

- `PatientSoul.BuffEffectId` is 2149 and `PatientSoul.PersistingBuffEffectId` is 2150.
- `PatientSoul.MaxHealthMultiplier` is 1.05 at every rank.
- `PatientSoul.Bind` adds `PatientSoul.Buff` (2149) to `Hero.SituationalAuras`, so a sim keeps it up, and
  `PatientSoul.PersistingBuff` (2150) to `Hero.LoggedSituationalAuras`. A replay follows the log for both. Each has the
  rank's Expertise rating and `StatModifier.More(StatType.MaxHealth, MaxHealthMultiplier)`.

## Code

- `src/FellowshipSim.Core/Customization/Sigils/PatientSoul.cs`: `PatientSoul.BuffEffectId`,
  `PatientSoul.PersistingBuffEffectId`, `PatientSoul.MaxHealthMultiplier`, `PatientSoul.Buff`,
  `PatientSoul.PersistingBuff`, `PatientSoul.Bind`
