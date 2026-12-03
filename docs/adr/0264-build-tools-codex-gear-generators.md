# 0264. The gear generators write each customization class's game data half

Status: Accepted

## Context

The browser app's Debug interpreter refuses one initializer holding every hero's items (error: locals size too big).
Armor is no stat of a build. A record with one proc roll has its procs per minute as a field. A delta rank run's
tooltip shows the value less 1, and a ticks run's tooltip shows the value times the ticks.

## Decision

- `AugmentationGenerator` writes the game data half of each partial class deriving from `Augmentation` in
  `FellowshipSim.Core.Customization`. The record is the aspect, sigil or protective enchant (named by the class's base
  `Aspect`, `Sigil` or `ProtectiveEnchant`) whose Pascal case name (letters and digits only, apostrophe kept inside its
  word) is the class name. Constants are `<Type>Id`, `<Type>Name`, `<Type>Icon` (full size image URL, also the
  `Augmentation` `Icon` override) and one per scalar field. Tuning values and rank runs go in nested `Constants` under
  `TuningNames` names. A member named like a constant or `Constants` is CODEX017. `GameIcons.Augmentations` has the icon
  URLs of records with no class, by ID.
- `AugmentationGenerator.FieldsOf` writes a one-proc-roll record's procs per minute as `<Type>ProcsPerMinute`. Where a rank
  run has the proc roll's row, that rank run has the procs per minute of every rank.
- `AugmentationGenerator.RanksOf` gives each rank run a `public static readonly double[]` by rank (rank 1 first), named
  after its key without `Trait.<Row>.` plus `ByRank` (`Constants.CritPowerMultiplierByRank`). A run with a rank of no
  value has no array. A delta run's values are multipliers and a ticks run's values are per tick. The source text names
  the transform and the tooltip numbers.
- `GlyphGenerator` writes the game data half of each partial class deriving from `Glyph`, from the glyph record whose
  Pascal case name is the class name: `GlyphId`, `GlyphName`, `GlyphIcon` (full size image URL, also the `Icon`
  override), one `Glyph<Field>` per scalar field (`GlyphMaxRank`, `GlyphAbilityRank`), and tuning values in nested
  `Constants` named by `TuningNames` with no hero. A tuning value equal at every rank is a constant, and values differing
  by rank are a `public static readonly double[]` named after the key plus `ByRank`. `GameIcons.Glyphs` has the icon URLs
  of glyph records with no class, by ID. A class or base class member named like a constant, or `Constants`, is CODEX021.
- `LegendaryGenerator` writes the game data half of each partial class in `FellowshipSim.Core.Customization.Legendaries`
  named after a legendary power (Pascal case, letters and digits only): `PowerId`, `PowerIcon`, per-item constants by
  item slot (`HeadItemId`, `HeadItemIcon`), tuning values in nested `Constants` with the items' hero as the record's
  hero, and the `Legendary` overrides `LegendaryPowerId`, `Name`, `HeroName`, `ItemIds` and `Icon` (the first item's icon
  URL, else the power's). `GameIcons.LegendaryPowers` has the icon URLs of powers with no class by ID,
  `GameIcons.LegendaryItems` the icon URL of each hero's legendary rarity items by hero and ID, and
  `GameHeroData.Legendaries` the name of what each item grants by hero name and ID.
- `RelicPassiveGenerator` writes the game data half of each partial class deriving from `RelicPassives.RelicPassive`,
  from the relic passive record whose Pascal case name is the class name: `RelicPassiveId`, `RelicPassiveName`,
  `RelicPassiveIcon`, one `RelicPassive<Field>` per scalar field (`RelicPassiveCooldown`, and
  `RelicPassiveProcsPerMinute` from its one proc roll), and slot-prefixed `ItemId`, `ItemName` and `ItemIcon` per granting
  item ID. `RelicPassiveItems` is a `RelicItem[]` of those items. Tuning values go in nested `Constants` with no hero.
  `GameIcons.RelicItems` has, by ID, the icon URLs of items in the slots of items granting a relic passive, other than
  those granting a passive with a class. A member of the class or a base class with a constant's name or the name
  `Constants` is CODEX029.
- `WeaponGenerator` writes the game data half of two class kinds from the weapon power records.
  - A partial class deriving from `Weapon` (`FellowshipSim.Core.Customization.Weapons`) names the power whose name, or
    the name of an item granting it, is the class name in Pascal case. It gets `WeaponPowerId`, `WeaponPowerName`,
    `WeaponPowerIcon`, `WeaponPowerAbilityId` (the ability the power grants under the power's name),
    `WeaponPowerAbilityIcon` and the `Weapon.Icon` override. Its own part has `Name`, the `WeaponAbilityId` override and
    `Equip`.
  - A partial class deriving from `Ability` in `FellowshipSim.Core.Customization.WeaponAbilities` names the power whose
    Pascal case name is the class name, and the ability the power grants under its name. It gets `WeaponPowerId`,
    `WeaponPowerName`, `WeaponPowerIcon`, `AbilityId`, `AbilityName`, `AbilityIcon`, one `Ability<Field>` per scalar field
    of the ability record, and the power's tuning values in a nested `Constants` with no hero.
  - `GameIcons.WeaponAbilities` has the icon URLs of weapon category abilities with no weapon class, by ID.
    `GameHeroData.WeaponAbilityNames` has the name of every weapon category ability. A member of the class or a base class
    with a constant's name, or `Constants`, is CODEX025.
- In every generator above, a tuning key with a field's value (`FieldTuning`) has no `Constants` entry. The game data is `entities.jsonl` and `settings.json`, read through FellowshipAnalyzer.Codex.SDK, and
  `CreatureGenerator` reports missing game data.
- `ItemGenerator` writes `GameGearData` from `entities.jsonl` and `settings.json`.
  - An item is included when it is enabled in game, its slot is a wearable slot (a name in `items.slotNames` with a weight
    in `statCalculation.slotWeights`) and it has a dungeon source or grants a relic passive.
  - A slot's `GearKind` is the member of its name or its singular (Wrists is `GearKind.Wrist`).
  - Stats are untempered at the drop item level (`dropItemLevels`), from FellowshipAnalyzer.Codex.SDK's stat calculation.
    `ItemGenerator` builds the FellowshipExport stat calculation from the settings and the item documents alone.
  - Stamina per temper is `items.temperStaminaMultiplierAtItemLevel`, rounded to the int `staminaPerTemper`. A multiplier
    with a fraction fails the CODEX041 temper check.
  - `ItemGenerator.StatsOf` returns Stamina, primary stat, CritChance, Expertise, Haste and Spirit in `GearStats` order.
    It returns null with a problem for an item with a stat no build holds. Armor is left out.
  - Each hero's items are in a method of their own.
  - Diagnostics: CODEX040, a stat no build holds; CODEX041, an item at most tempers with stats other than untempered plus
    tempers; CODEX042, a wearable slot with no `GearKind` member; CODEX043, two items of one hero with one ID; CODEX044, a
    weapon power granting no ability; CODEX045, a wearable slot with no `slotIcons` icon.

## Code

- `src/FellowshipSim.Codex.Generators/AugmentationGenerator.cs`: `AugmentationGenerator.FieldsOf`,
  `AugmentationGenerator.RanksOf`
- `src/FellowshipSim.Codex.Generators/GlyphGenerator.cs`
- `src/FellowshipSim.Codex.Generators/LegendaryGenerator.cs`
- `src/FellowshipSim.Codex.Generators/RelicPassiveGenerator.cs`
- `src/FellowshipSim.Codex.Generators/WeaponGenerator.cs`
- `src/FellowshipSim.Codex.Generators/ItemGenerator.cs`: `ItemGenerator.StatsOf`
