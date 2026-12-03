# 0037. Stat attributes, modifier operations and base stats follow the game data

Status: Accepted

## Context

- The game data names attributes in effect `modifiers[].attribute` and operations in effect `modifiers[].op`. It spells
  the "X increased" operation "Multiplicitive" and the "X more" operation "MultiplyCompound".
- `settings.json` `statCalculation.attributes.*.baseStatMultiplier` is 0.0016.
- The game data hero `baseAttributes` give every hero a base Main Stat and Stamina of 100.
- An earlier base Spirit assumed Oracle's Foresight II + Death's Grasp, which nearly every logged build has. Xue, with
  only the gem, matches the smaller value.

## Decision

- `StatType` members have the game data's attribute names. `Domain.AuraDef.StatMask` has one bit per member, so the enum
  has at most 64 members.
- `ModifierOp` members have the game data's operation names. `MultiplyAdditive` is "X increased": all such modifiers add
  their (value - 1) together, then multiply once. `MultiplyCompound` is "X more": each modifier multiplies the result
  separately.
- `StatDiminishingReturns.PercentPerRating` is 0.0016.
- `StatBlock` holds a hero's base stats. Ratings, primary attribute and Stamina start from the gear's values together
  with the hero's base, and every bonus adds to them as it binds.
- `StatBlock.BasePrimaryStat` and `StatBlock.BaseStamina` are 100 each.
- `StatBlock.BaseSpirit` is 0 for every hero.
- `StatBlock.StaminaMultiplier` multiplies Stamina. Its sources are Titan's Blood and the gem power overcap.
- The `StatBlock` `Bonus*` percentages are permanent percent bonuses beyond ratings (gem nodes), added on top of the base
  percentages.

## Code

- `src/FellowshipSim.Core/Engine/StatBlock.cs`: `StatType`, `ModifierOp`, `ModifierFold`,
  `StatDiminishingReturns.PercentPerRating`
- `src/FellowshipSim.Core/Engine/StatBlock.cs`: `StatBlock.BasePrimaryStat`, `StatBlock.BaseStamina`,
  `StatBlock.BaseSpirit`, `StatBlock.StaminaMultiplier`, `StatBlock.BonusCritChance`, `StatBlock.BonusHaste`,
  `StatBlock.BonusExpertise`, `StatBlock.BonusSpirit`
