# 0107. Relic passive values from tooltips and the Dragonbone Dice roll

Status: Accepted

## Context

- The relic passive records of Accursed Trophy (777) and Covetous Greed (780) have no tuning value for their bonus.
- Accursed Trophy's tooltip: "for 20 seconds" and "increasing your Primary Stat by 20%".
- Covetous Greed's tooltip: "Your Gem Power is increased by 25%".
- Dragonbone Dice is relic passive 778 (Orb of Awakened Gaze): "Your critical strikes have a chance to increase your Primary
  Stat for a time." Its ability is 2326 and its effect 3268 Draconic Might. The game data's cooldown does not hold between
  procs: 16 procs come before it has passed after the previous one on the same hero (Fc8v6yWxD14GQMnV fight 19,
  fXyzwGcQkTrLD34R fight 4, YC861NTRgLbmw4Qa fight 31). The game data's rate row is `ArmorSetBonus.PowerBonusOnCrit.PPM`
  x (1 + CritChance). The tooltip has a rate of its own.

## Decision

- `AccursedTrophy.DurationSeconds` is 20 and `AccursedTrophy.PrimaryStatBonus` is 1.2, from the tooltip.
- `CovetousGreed.GemPowerBonus` is 1.25, from the tooltip.
- `DragonboneDice.Bind` rolls a `RealPpm` at `RelicPassiveProcsPerMinute` on each crit, with Haste off and the rate scaled by
  (1 + CritChance). It has no cooldown between procs.

## Code

- `src/FellowshipSim.Core/Customization/RelicPassives/AccursedTrophy.cs`: `AccursedTrophy.DurationSeconds`, `AccursedTrophy.PrimaryStatBonus`
- `src/FellowshipSim.Core/Customization/RelicPassives/CovetousGreed.cs`: `CovetousGreed.GemPowerBonus`
- `src/FellowshipSim.Core/Customization/RelicPassives/DragonboneDice.cs`: `DragonboneDice.Bind`
