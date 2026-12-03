# 0211. The build editor counts enchants against the gear's slots

Status: Accepted

## Context

- Combat logs of 46 players on patch 0.5.0.0: every non-legendary item holds exactly 3 slots. The slots are its gem power
  bonuses, its aspect, sigil and glyph ranks, and a stat enchant's rating over `EnchantSlots.RatingPerStatEnchant`
  rounded up.
- Combat logs of 89 players: no item holds more than 2 enchants of one kind.
- Combat logs: one stat enchant adds a rating of 6 to each of its stats at the current item level.
- Each item has one aspect, sigil, glyph or stat enchant. The neck has the protective enchants. Each gem power bonus is
  one more slot.
- The armor pieces with aspects, sigils and glyphs are head, shoulders, chest, back, hands, waist and feet: 7 pieces,
  less the legendary's. The weapon item, neck, wrists, rings and trinkets have stat enchants and gem power bonuses alone.
- The slot limits come from the user.
- An imported build can have more enchants than fit on its gear.

## Decision

- `EnchantSlots.SlotsPerPiece` is 3, `EnchantSlots.ArmorPieces` is 6, `EnchantSlots.OtherPieces` is 7,
  `EnchantSlots.MostOfAKindPerPiece` is 2 and `EnchantSlots.RatingPerStatEnchant` is 6. A weapon adds
  `EnchantSlots.WeaponSigils` 2, `EnchantSlots.WeaponStatEnchants` 2 and `EnchantSlots.WeaponAspects` 1. These limits
  come from the user, not from game data.
- Protective enchants count against their own limit alone, outside `EnchantSlots.Total`. Full gear with a weapon fills
  `EnchantSlots.TotalLimit`.
- `BuildEditor.Room` returns how many more of a slot fit on the gear with the rest of the enchants (`GearFit`), and for
  protective enchants up to their limit. With an `optionId`, the weapon's tree takes one of each at most, so an option the
  build has already can fit fewer times.
- `BuildEditor.FitsGear` is true when every enchant of the build can be worn on its gear.
- `BuildEditor.WeaponUsed` is the part of a slot's count in the weapon's tree. The tree fills first and takes at most one
  of each different enchant.
- `BuildEditor.SetStatEnchantRating` sets the rating a stat enchant adds to each of its two stats. The gear's raw ratings
  exclude stat enchant ratings.

## Code

- `src/FellowshipSim.UI/Build/EnchantSlot.cs`: `EnchantSlot`, `EnchantSlots.SlotsPerPiece`, `EnchantSlots.ArmorPieces`,
  `EnchantSlots.OtherPieces`, `EnchantSlots.MostOfAKindPerPiece`, `EnchantSlots.RatingPerStatEnchant`,
  `EnchantSlots.Total`, `EnchantSlots.TotalLimit`, `EnchantSlots.WeaponSigils`, `EnchantSlots.WeaponStatEnchants`,
  `EnchantSlots.WeaponAspects`
- `src/FellowshipSim.UI/Build/BuildEditor.cs`: `BuildEditor.Room`, `BuildEditor.FitsGear`, `BuildEditor.WeaponUsed`,
  `BuildEditor.SetStatEnchantRating`
