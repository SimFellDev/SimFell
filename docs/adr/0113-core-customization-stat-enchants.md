# 0113. Stat enchants: one record per pair of stats, named by the item's main stat

Status: Accepted

## Context

- Stat enchants are new in 0.5.0.0: game data "enchant" records, `ItemTrait.TraitCategory.StatEnchant`. Each rank adds
  rating to each of two stats.
- One ID covers one pair of stats. Its name depends on the main stat of the item it is on: Strength "Might", Agility
  "Guile", Intellect "Cunning".
- The game data's maxRank of every stat enchant is 300.
- The game data's enchant records are 65 to 70.
- Combat logs list a stat enchant among an item's augmentations (ID + 3,000,000) with its rank. The log's combatantinfo
  ratings include stat enchants.

## Decision

- `StatEnchant` has the ID, the three names (`StrengthName`, `AgilityName`, `IntellectName`) and the two ratings
  (`FirstRating`, `SecondRating`). `StatEnchant.NameFor` picks the name for an item's main stat.
- `StatEnchant.MaxRankPerItem` is 300, the most ranks on one item.
- `StatEnchant.All` has the enchant records 65 to 70.
- A build's ratings are the gear's without the stat enchants.

## Code

- `src/FellowshipSim.Core/Customization/StatEnchants/StatEnchant.cs`: `StatEnchant`, `StatEnchant.MaxRankPerItem`,
  `StatEnchant.All`, `StatEnchant.NameFor`
