# 0283. GearFit and the build editor hold enchants to the gear's slots

Status: Accepted

## Context

- The gear has 26 slots of stat enchants and gem power bonuses, and 12 ranks each of aspects, sigils and glyphs: 39 in all.
  A weapon adds 5: 2 stat enchants, 2 sigils and 1 aspect. The 3 protective enchants are outside the 39.
- Each of the 6 armor pieces (`EnchantSlots.ArmorPieces`) and 7 other pieces (`EnchantSlots.OtherPieces`) has 3 slots, at
  most 2 of one kind. The other pieces take stat enchants and gem power bonuses alone.
- One stat enchant slot is 6 rating (`EnchantSlots.RatingPerStatEnchant`). A log's stat enchant rating counts one enchant
  per 6 rating, rounded up: 29 rating is 5 enchants.
- Combat logs, neteX in Cf7npHNzRmALFJQy fight 1: 78 rating of stat enchants in 4 kinds, 17 gem power bonuses, 4 ranks each
  of aspects, sigils and glyphs, 3 protective enchants, and a weapon.

## Decision

- `GearFit.Fits` and `GearFit.Room` fit the kinds' counts to the pieces as a flow:
  - 12 glyph ranks take 2 slots of each armor piece. Gems then fill the 7 other pieces (2 each) and the 6 armor slots left:
    14 + 6 gems. The third slots of the other pieces still take stat enchants.
  - Armor full of aspects and sigils, and the other pieces full of stat enchants and gems, is 39 enchants, with no room for
    another.
  - 12 aspects leave 6 armor slots, and the other pieces take 14 stat enchants: 26 stat enchants do not fit, and 20 do.
  - The armor holds 12 sigil ranks and the weapon 2, and the weapon's 2 are two different sigils.
- One stat enchant kind alone fills the gear's 26 slots and one of the weapon's 2 stat enchant slots. The weapon's other
  slot takes a different stat enchant.
- `BuildEditor.SetStatEnchantRating` keeps a logged rating (29) with its count (5) until the count changes.
  `BuildEditor.SetStatEnchantCount` keeps a count with its rating, 6 a slot. A rating set by hand counts as its rating over
  6, rounded up (`BuildEditor.StatEnchantsFor`).
- `EnchantSlotsTests.Logged_Players_Fit_The_Limits` has neteX's build fit the limits.

## Code

- `src/FellowshipSim.UI/Build/GearFit.cs`: `GearFit.Fits`, `GearFit.Room`, `GearFit.GearLimit`, `GearFit.WeaponLimit`
- `src/FellowshipSim.UI/Build/EnchantSlot.cs`: `EnchantSlots`
- `src/FellowshipSim.UI/Build/BuildEditor.cs`: `BuildEditor.SetStatEnchantRating`, `BuildEditor.SetStatEnchantCount`,
  `BuildEditor.StatEnchantCount`, `BuildEditor.StatEnchantsFor`
- `tests/FellowshipSim.Tests/Services/EnchantSlotsTests.cs`: `EnchantSlotsTests`
