# 0001. Catalog builds its class lists at build time and reads each ID from an instance

Status: Accepted

## Context

`Catalog` finds every hero, talent, augmentation, glyph, relic passive, legendary, weapon and dungeon affix the engine
has by its class. A new class with its ID constant and a public parameterless constructor needs no registration, and
builds and combat logs use it at once.

FellowshipSim.Core.Generators' `CatalogGenerator` writes the hero class list and each constructor list at build time.

The game data's half of each class has the class's ID, written by a Codex generator: `TalentId` on a talent,
`<Type>Id` on an augmentation, `GlyphId` and `GlyphName` on a glyph, `AbilityId` on a weapon ability, `RelicPassiveId`
on a relic passive, and `HeroName` and `ItemIds` on a legendary. These values are instance members of the generated
half, so the catalog has no ID before it constructs a class.

## Decision

- `CatalogGenerator` writes `HeroClasses`, `NewHero`, `TalentConstructors`, `AugmentationConstructors` (from a rank),
  `GlyphConstructors` (from a rank), `LegendaryConstructors`, `WeaponConstructors`, `RelicPassiveConstructors` and
  `DungeonAffixConstructors` into the `partial` class `Catalog`.
- `TalentsById`, `AugmentationClasses`, `GlyphClasses`, `WeaponClasses` and `RelicPassiveClasses` construct one
  instance of each class (rank 1 for augmentations and glyphs) and read its ID from it: `Talent.Id`, `Augmentation.Id`,
  `Glyph.Id` with `Glyph.Name`, `Weapon.WeaponAbilityId` and `RelicPassive.Id`.
- An ID of 0 is unknown, and its class has no entry.
- Two classes with one ID throw `InvalidOperationException` naming both classes, so the catalog fails to start.
- `LegendaryClasses` reads each legendary's `HeroName`, in lower case, and its `ItemIds` from an instance.
  `LegendariesByItem` keys each constructor by hero and item ID; two classes with one key fail the catalog's start.

## Code

- `src/FellowshipSim.Core/Catalog.cs`: `Catalog.TalentsById`, `Catalog.TalentsByIdOf`, `Catalog.AugmentationClasses`,
  `Catalog.GlyphClasses`, `Catalog.WeaponClasses`, `Catalog.RelicPassiveClasses`, `Catalog.LegendaryClasses`,
  `Catalog.LegendariesByItem`
- `src/FellowshipSim.Core.Generators/CatalogGenerator.cs`: `CatalogGenerator`
