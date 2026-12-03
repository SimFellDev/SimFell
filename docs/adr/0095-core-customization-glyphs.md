# 0095. The Monarch, The Mystic and The Philosopher scale with the hero's Haste and Spirit

Status: Accepted

## Context

The Monarch is glyph 705. Its tooltip reads "Your MAJOR abilities gain Cooldown Acceleration by rank. The bonus is
increased for every percent of Haste you have, up to a maximum".

The Mystic is glyph 706. Its tooltip reads "Your POWER abilities gain increased power by rank for every step of Spirit you
have, up to a Spirit cap". The game values are `Constants.SpiritAmountPerPowerInPercentage` and
`Constants.SpiritThreshold`.

The Philosopher is glyph 709. Its tooltip reads "Your [MAJOR] ability grants you Haste, Expertise and Critical Strike for
every step of Spirit you have (by rank), up to a Spirit cap, for a duration." Its buff is effect 3189. The game values are
`Constants.IncreasePerSpirit`, `Constants.CurrentSpiritPerIncreaseByRank`, `Constants.SpiritThreshold` and
`Constants.Duration`.

## Decision

- `TheMonarch.Bind` adds the rank's Cooldown Acceleration plus a Haste bonus to the MAJOR abilities. The Haste bonus is
  `HasteBonusPerPercent` per percent of Haste, capped at `MaxHasteBonus`.
- `TheMystic.Bind` multiplies a POWER ability's damage by 1 + the rank's power per step x the steps of Spirit, capped at
  `Constants.SpiritThreshold`.
- `ThePhilosopher.Bind` applies its buff in `OnCastCompleted` of a MAJOR ability, after the ability resolves, so the
  ability's own effects count toward Spirit. Winter's Blessing's Spirit is one such effect.

## Code

- `src/FellowshipSim.Core/Customization/Glyphs/TheMonarch.cs`: `TheMonarch.Bind`
- `src/FellowshipSim.Core/Customization/Glyphs/TheMystic.cs`: `TheMystic.Bind`
- `src/FellowshipSim.Core/Customization/Glyphs/ThePhilosopher.cs`: `ThePhilosopher.Bind`
