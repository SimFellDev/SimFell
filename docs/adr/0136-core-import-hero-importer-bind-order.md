# 0136. HeroImporter sets base stats from the build and binds in a fixed order

Status: Accepted

## Context

A build holds the gear's raw stats. Its Armor is the character's total.

Covetous Greed raises every gem colour's power, rounded down. In the combat logs the shown Topaz power is the raised one.

Some augmentations key off the weapon ability.

Every legendary item of the game data has Blood of the Undying. A logged max health already includes Blood of the
Undying's bonus.

## Decision

- `HeroImporter.Import` sets the base stats from the gear's raw stats plus the hero's base Main Stat
  (`StatBlock.BasePrimaryStat`) and Stamina (`StatBlock.BaseStamina`) and the stat enchants' ratings. Every other bonus
  adds to them as it binds.
- The Armor attribute's base is the build's Armor with The Oak's multiplier taken out (`TheOak.BaseArmor`).
- The relic passives bind before the gems, and each gem's power is `Math.Floor` of its power times the relic passives'
  `GemPowerMultiplier`.
- The weapon is equipped before the augmentations bind.
- `HeroImporter.Import` adds `LegendaryStats.BloodOfTheUndying` to a DPS hero for any legendary item ID. A tank or healer
  (`Hero.TakesLoggedHealth`) gets it only when a legendary item of the game data (`GameHeroData.Legendaries`) is in the
  build.
- With Blood of the Undying applied, `Hero.Stats.LoggedMaxHealth` and `Hero.Stats.LoggedBaseHealth` are divided by
  `LegendaryStats.BloodOfTheUndyingMaxHealth`.

## Code

- `src/FellowshipSim.Core/Import/HeroImporter.cs`: `HeroImporter.Import`
- `src/FellowshipSim.Core/Customization/ProtectiveEnchants/TheOak.cs`: `TheOak.BaseArmor`
