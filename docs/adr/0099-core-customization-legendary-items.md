# 0099. Legendary items, their power IDs and their stats

Status: Accepted

## Context

- One legendary item ID grants a different legendary power on each hero.
- Gunde's Northlander's Wraps (item 5900) has no legendary power of its own in the game data.
- Legendary stat 790 is Blood of the Undying, "+10% Maximum Health", on every legendary item of the game data. It is effect
  3366, tuning `MaxHealthMultiplier`, MaxHealth Multiplicitive. Items 5898, 5899 and 5900 list it with Strand of Eternity and
  Mote of Creation.
- Combat logs (`RawGearStatsTests`' raw gear players): with Blood of the Undying, `StatBlock.MaxHealth` of the combatantinfo
  Stamina is within 1% of the log's `maxHitPoints` for 171 of the 199 players wearing a legendary item in data/fights.
  1cAfr4DvZKzMqV76 fight 10, Rime: Stamina 426, 1.1 x 24332 = 26765, the log's 26765.

## Decision

- `Legendary.ItemIds` lists the item IDs granting the power, and `Legendary.HeroName` names the hero.
- `Legendary.Icon` is the first item's icon (generated `<Slot>ItemIcon`), else the power's (generated `PowerIcon`), and null
  for neither.
- `CarrionOnslaught.PowerId` is 0.
- `LegendaryStats.BloodOfTheUndyingStatId` is 790 and `LegendaryStats.BloodOfTheUndyingMaxHealth` is 1.1.

## Code

- `src/FellowshipSim.Core/Customization/Legendaries/Legendary.cs`: `Legendary.ItemIds`, `Legendary.Icon`
- `src/FellowshipSim.Core/Customization/Legendaries/CarrionOnslaught.cs`: `CarrionOnslaught.PowerId`
- `src/FellowshipSim.Core/Customization/Legendaries/LegendaryStats.cs`: `LegendaryStats.BloodOfTheUndyingStatId`, `LegendaryStats.BloodOfTheUndyingMaxHealth`
