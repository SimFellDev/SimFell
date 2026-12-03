# 0135. A character build holds the gear's raw stats and its items by game ID

Status: Accepted

## Context

The engine adds the hero's base stats and every bonus as each part of a build binds. A build that held a stat with a
bonus in it would count that bonus twice.

Game item IDs are shared between heroes: each hero has its own item of an ID.

In game data an item's stat is its `StatRows.Magnitude` plus its tempers, rounded.

## Decision

- `CharacterBuild` stats are the gear's raw stats. `CharacterBuild.MaxHealth` is the maximum health from the combat log's
  `combatantinfo`, and 0 when unknown.
- `CharacterBuild.GemPower` is each colour's gem power from the gear's sockets and bonuses, before the relics'
  multiplier.
- `CharacterBuild.StatEnchants` holds each enchant's ID and the rating it adds to each of its two stats, summed over the
  items with the enchant. The build's rating fields exclude these ratings; the engine adds them through
  `CharacterBuild.EnchantRating`.
- `CharacterBuild.StatEnchantCounts` is the number of slots each stat enchant fills, by ID, when known. From a log it is
  one per fixed rating step, rounded up, on each item with the enchant, plus the weapon tree's points in it. A stat
  enchant absent from it counts as its rating over that step.
- `CharacterBuild.Relic1ItemId` and `CharacterBuild.Relic2ItemId` are relic item IDs, 0 for none. Item 5926 is Orb of
  Inner Seas, for Accursed Trophy.
- `CharacterBuild.Gear` has one piece per filled slot with its tempers. Picking gear sets the raw stats to the pieces'
  stats summed and the relics, legendary and weapon to the pieces' own; a log gives both. A build made before builds held
  their gear has an empty `Gear`, and its stats stay as they are.
- `CharacterBuild.StatsFromOldProfile` is true when the stats came from a profile written before builds held the gear's
  raw stats. That profile's percentages became ratings unchanged, and its stats likely count bonuses the engine adds
  again. Editing a stat clears the flag.
- A `GearItem` lookup needs the hero: `GearItem.Find(hero, id)`.
- `GearItem.StatPerTemper` is 1: a temper adds 1 to each of the item's stats except Stamina. A temper adds
  `GearItem.StaminaPerTemper` to Stamina. `FellowshipSim.Codex.Generators`' `ItemGenerator` checks every item at its most
  tempers.

## Code

- `src/FellowshipSim.Core/Import/CharacterBuild.cs`: `CharacterBuild.MaxHealth`, `CharacterBuild.StatsFromOldProfile`,
  `CharacterBuild.GemPower`, `CharacterBuild.StatEnchants`, `CharacterBuild.StatEnchantCounts`,
  `CharacterBuild.Relic1ItemId`, `CharacterBuild.Gear`, `CharacterBuild.EnchantRating`
- `src/FellowshipSim.Core/Import/GearItem.cs`: `GearItem.Find`, `GearItem.StatPerTemper`, `GearItem.StatsAt`
