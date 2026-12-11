# 0095. The Monarch, The Mystic and The Philosopher scale with the hero's Haste and Spirit

Status: Accepted

## Context

The Monarch is glyph 705. Its tooltip reads "Your MAJOR abilities gain Cooldown Acceleration by rank. The bonus is
increased for every percent of Haste you have, up to a maximum".

The Mystic is glyph 706. Its tooltip reads "Your POWER abilities gain increased power by rank for every step of Spirit you
have, up to a Spirit cap". The game values are `Constants.SpiritAmountPerPowerInPercentage` and
`Constants.SpiritThreshold`. Its ability (2253, build 27271866) multiplies each hit and each heal whose source ability has the
tag `AbilityType.Power` by the power, and adds the same share to an absorption effect of that ability as it is applied.

Combat logs, as the median of a heal over the engine's without the glyph's multiplier on heals:

| Heal | No glyph | Glyph | Multiplier |
| --- | --- | --- | --- |
| Lashing Stormkick, rank 1 | 1.000 | 1.020 | 1.020 |
| Lashing Stormkick, rank 4 | 1.000 | 1.154 | 1.154 |
| Earthfist Barrage, rank 1 | 1.000 | 1.017 | 1.019 |
| Blood Rally (Sweeping Strike), rank 1 | 1.000 | 1.043 | 1.043 |
| Life Petal, rank 4 | 1.005 | 1.167 | 1.155 |
| Heart Bloom, rank 4 | 1.013 | 1.159 | 1.155 |
| Dawnbreaker Orb, rank 1 | 1.010 | 1.023 | 1.021 |
| Rune of Renewal, rank 1 | 1.004 | 1.026 | 1.020 |

Heals of other abilities have the same median with the glyph as without it. A heal that is a share of a POWER ability's
damage has the multiplier twice. Rune of Renewal's echo is an effect of Echo Monitor, an ability with no POWER tag, so an
echo has the multiplier of the heal it echoes alone. Aeona's and Xavian's POWER heals have no log of a wearer.

Luminous Barrier's `refreshbuff` event after its application has 1.019 and 1.021 of the `applybuff` event's absorb for the two
Vigours with the glyph (multipliers 1.0196 and 1.0216), and no Vigour without the glyph has that event. Meticulous
Runesmith's shield has none, and its amount is 0.5 of the heal.

The Philosopher is glyph 709. Its tooltip reads "Your [MAJOR] ability grants you Haste, Expertise and Critical Strike for
every step of Spirit you have (by rank), up to a Spirit cap, for a duration." Its buff is effect 3189. The game values are
`Constants.IncreasePerSpirit`, `Constants.CurrentSpiritPerIncreaseByRank`, `Constants.SpiritThreshold` and
`Constants.Duration`.

## Decision

- `TheMonarch.Bind` adds the rank's Cooldown Acceleration plus a Haste bonus to the MAJOR abilities. The Haste bonus is
  `HasteBonusPerPercent` per percent of Haste, capped at `MaxHasteBonus`.
- `TheMystic.Bind` multiplies a POWER ability's damage, its heals (`Hero.AbilityHealMultipliers`) and Luminous Barrier's shield by 1 + the rank's power per step x the steps of Spirit, capped at
  `Constants.SpiritThreshold`.
- `ThePhilosopher.Bind` applies its buff in `OnCastCompleted` of a MAJOR ability, after the ability resolves, so the
  ability's own effects count toward Spirit. Winter's Blessing's Spirit is one such effect.

## Code

- `src/FellowshipSim.Core/Customization/Glyphs/TheMonarch.cs`: `TheMonarch.Bind`
- `src/FellowshipSim.Core/Customization/Glyphs/TheMystic.cs`: `TheMystic.Bind`
- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.AbilityHealMultipliers`, `Hero.AbilityHealMultiplier`
- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.Heal`, `Ability.HealHealthShare`, `Ability.HealAmount`
- `src/FellowshipSim.Core/Heroes/Vigour/Abilities/RuneOfRenewal.cs`: `RuneOfRenewal.Echo`
- `src/FellowshipSim.Core/Heroes/Vigour/Abilities/LuminousBarrier.cs`: `LuminousBarrier.ShieldAmount`
- `src/FellowshipSim.Core/Customization/Glyphs/ThePhilosopher.cs`: `ThePhilosopher.Bind`
