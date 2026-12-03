# 0106. Relic passives: Gilded Broach's hidden Main Stat buff and log-only heal, and Undying Heart's proc with no cooldown

Status: Accepted

## Context

- Combat logs list a relic item in the gear by its game item ID and its name.
- Covetous Greed multiplies the power of every gem colour.
- Gilded Broach is relic passive 782 (Orb of Sanguine Restoration). Its tooltip is "When dipping below a health
  threshold, you are instantly healed for a share of your maximum health. This can occur once per cooldown." The heal is
  defensive. The passive also grants effect 3274, a Main Stat multiplier: game data `Constants.PowerScaler` with Strength,
  Agility and Intellect MultiplyCompound. The tooltip leaves this buff out. The user stated it, and combat logs
  kzGvHPF1n8RqLw2f fight 3 show Tariq's Strength above the gear's and bonuses'.
- Gilded Broach's heal is effect 3272 "Torment of Bael'Aurum", `EffectType.Healing`, applied by relic passive 782 (game
  data build 26320967). Combat logs have 46 heal events of log ID 1003272 in 27 of the 285 per-player raw fight files.
- Undying Heart is relic passive 779 (Orb of Gathering Storms). Its tooltip is "Your abilities have a chance to increase
  your Haste for a time." It is ability 2327 and effect 3270 Dark Prophecy, rolled on every ability used. The game data's
  cooldown does not hold between procs: 12 procs come before it has passed after the previous proc on the same hero
  (1p7AXmHfwV9CYMxR fight 30, dBgbn8wD1RxL7Kma fight 9, Fc8v6yWxD14GQMnV fight 19, fXyzwGcQkTrLD34R fight 4,
  pWmcV42K39GHTLQX fight 23). The roll has Haste off (game data row `ArmorSetBonus.HasteBuffOnAbilityUse.PPM`).

## Decision

- `RelicItem` has the game item ID and name, the pair combat logs list in the gear, and the icon URL from the game data.
- `RelicPassive.GemPowerMultiplier` is 1.0 on every relic passive and Covetous Greed's gem power bonus on
  `CovetousGreed`. `HeroImporter` multiplies the gear's gem power of every colour by the product of the hero's relic
  passives' multipliers when the build is imported.
- `GildedBroach.Bind` adds `GildedBroach.Buff` (effect 3274, `StatType.PrimaryAttributeMultiplier` by
  `Constants.PowerScaler`) to the hero's passive auras.
- `GildedBroach.HealEffectId` is 3272.
- `GildedBroach.Bind` skips the heal when `Hero.FollowsLog` is true. A replay takes the heal from the log, and the
  `GildedBroach.HealCooldown` lockout aura would move the hero's aura expiries.
- `UndyingHeart.Bind` rolls a `RealPpm` with `usesHaste: false` at `RelicPassiveProcsPerMinute` on every completed cast,
  and applies `UndyingHeart.Buff` (effect 3270) on a success. It has no cooldown between procs.

## Code

- `src/FellowshipSim.Core/Customization/RelicPassives/RelicItem.cs`: `RelicItem`
- `src/FellowshipSim.Core/Customization/RelicPassives/RelicPassive.cs`: `RelicPassive.GemPowerMultiplier`
- `src/FellowshipSim.Core/Customization/RelicPassives/CovetousGreed.cs`: `CovetousGreed.GemPowerMultiplier`
- `src/FellowshipSim.Core/Import/HeroImporter.cs`: `HeroImporter`
- `src/FellowshipSim.Core/Customization/RelicPassives/GildedBroach.cs`: `GildedBroach.Buff`, `GildedBroach.BuffEffectId`,
  `GildedBroach.HealEffectId`, `GildedBroach.HealCooldown`, `GildedBroach.Bind`
- `src/FellowshipSim.Core/Customization/RelicPassives/UndyingHeart.cs`: `UndyingHeart.Buff`, `UndyingHeart.EffectId`,
  `UndyingHeart.Bind`
