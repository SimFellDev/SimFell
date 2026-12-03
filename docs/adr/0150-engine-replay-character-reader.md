# 0150. The character reader takes the gear's raw stats and IDs from combatantinfo

Status: Accepted

## Context

- The combatantinfo totals (crit, strength) include the hero's base stats, stat enchants, gem nodes, sigils and relics.
  The engine adds those on import.
- Only the hero's own primary stat is on their gear.
- Augmentation IDs in logs are the augmentation ID + 3,000,000 (`LogIds.AugmentationOffset`). Glyphs have per-item IDs in
  logs.
- The combatantinfo item field `upgrades` is the item's tempers.
- Combatantinfo `weaponTraits` and `neckTraits` have augmentation IDs + 3,000,000 with the points spent. The weapon
  ability is listed by its own game ID.
- One stat enchant slot on an item has a rating of 6.0 (combat logs). With one slot per 6.0 of rank, rounded up, combat
  logs show every non-legendary item holds the same number of slots.
- Combat logs show the combatantinfo ratings are the gear's, the enchants' and the gem nodes', with 6 rating per weapon
  tree point on a stat enchant node. At 1 rating per point every build with a weapon point fell short.

## Decision

- `CharacterReader.FromCombatantInfo` reads the stats as the gear's raw ones, each item's listed attributes summed. The
  combatantinfo totals are no input.
- `PrimaryStat` is the maximum of Strength, Agility and Intellect from the gear.
- Augmentations match by log ID less the offset. Glyphs match the game's glyphs by name.
- `CharacterReader.StatEnchantSlotRating` is 6.0. Each item has one stat enchant slot per `StatEnchantSlotRating` of rank,
  rounded up. Each weapon tree point on a stat enchant node adds one slot, and `StatEnchantSlotRating` to each of its
  stats.
- `upgrades` is the `GearPiece` temper count. Rings and relics fill their two slots in gear order.
- `GemPower` comes from the sockets and the gear's gem bonuses at multiplier 1.0, before the relics' multiplier (Covetous
  Greed).

## Code

- `src/FellowshipSim.Engine/Replay/CharacterReader.cs`: `CharacterReader.FromCombatantInfo`,
  `CharacterReader.StatEnchantSlotRating`
