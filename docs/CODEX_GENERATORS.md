# Codex generators

This page has the classes and members each generator of FellowshipSim.Codex.Generators writes from the Codex's data
export. [Development](DEVELOPMENT.md#build) has the steps of a regeneration.

Every Codex generated class is committed in `src/FellowshipSim.Core/Generated/Codex/<generator>/` (`Ability/`,
`Talent/`...), and `FellowshipSim.Core`'s build compiles it, so a build needs no export: read a class's game
data half there. `tools/regenerate-codex.sh` runs the generators over the Codex's data export in `codex-export/`
(git-ignored, from `tools/download-codex-export.sh`; a build with `RegenerateCodex=true`) and writes the folder
again with `codex-export.sha256`, the export's hash. CI regenerates from that export and fails when the folder
changes (`tools/check-codex-generated.sh`), and gives a warning for a newer export. Tests check game data values
as numbers, never as generated constants.

A record's tuning values are in its class's nested `Constants`, each named after its tuning key's segments in
Pascal case (`Constants.MaxCharges`, `Constants.EnergyGainProcAgilityCoefficient`). A key's first segment naming
the record's own hero is dropped, and one naming another hero is that hero's name (`Firemage` is `Ardeos`);
`HeroSegments` has the internal names from the heroes' portraits. A hand-written member with a generated field's
name or `Constants` is a build error (CODEX009 and the like), and so is a hand-written constant with a `Constants`
member's name (CODEX039).

`FellowshipSim.Codex.Generators` writes each creature's `<Name>GameCreature` class from the export, with the constants
`STRENGTH`, `AGILITY`, `INTELLECT`, `ARMOR` and `RESIST`, and the static `Passives`, `PassiveAbilities`,
`FoundIn` and `Abilities` (a `CreatureAbilitySlot` for each ability the record's `abilities[]` names: timers,
priority, activation, target rule, `Hits` and `Applies`), and the `CreatureTag` enum of the target rules'
tags (`Generated/Codex/Creature/CreatureTag.g.cs`, with a member for each tag; `CithrelGameCreature.g.cs` and
`WarlordBroggGameCreature.g.cs` name their target rules' tags by it); a member of a hand-written half with a
generated member's name is CODEX052.

`GameSettingsGenerator` writes `EffectCalculationPresets`, `ThreatSettings`, `AiGlobals`, `PartyScaling`,
`DungeonModifierScales` and `DifficultyScaling.Levels` from `settings.json` (CODEX058 for a hand-written member
with a generated member's name).

`DefensiveGenerator` writes `GameDefensives.ByAbility`, an `AbilityDefense` for each ability with a cooldown
and a hero's beneficial effects that lower incoming damage or absorb it.

`DungeonGenerator` writes a `partial` `<Name>GameDungeon` class for each dungeon record, with or without a
hand-written half for the dungeon's mechanics: `DungeonId`, `DungeonName`, the record's fields as `Dungeon<Field>`
(`DungeonLevelType`, `DungeonQualifierTime`, `DungeonDifficulties`...), the tuning values, `DungeonPlacements`
with each creature by its `<Name>GameCreature` class's `ID` and a factory `() => new <Name>GameCreature()`,
and the `GameDungeon` overrides. `GameDungeon.All` and `GameDungeon.ById` have every dungeon.

`LegendaryGenerator` writes the game data's half of each `partial` legendary class named after a legendary power:
`PowerId`, the item IDs, the tuning values and the `Legendary` overrides. `Catalog` reads a legendary's hero
and items from an instance.

`AbilityGenerator` writes the game data's half of each `partial` ability class in `Heroes/<Hero>` named after an
ability record of that hero: `AbilityId`, `AbilityName`, the record's fields as `Ability<Field>` (`AbilityCategory`,
`AbilityCooldown`, `AbilityCastTime`...) and the tuning values. A class with `[Ability(<id>)]` has the record
of that ID. A record with `replaces`, `subcastOf` or `triggeredBy` has that ability's class as its base class,
and its half has `AbilityId` and the values that differ from the base ability's (`StealthBackstab`).

`TalentGenerator` writes the game data's half of each `partial` talent class in `Heroes/<Hero>` named after a talent
of that hero's talent slots: `TalentId`, `TalentName`, the record's fields as `Talent<Field>` (`TalentCooldown`,
`TalentDuration`, `TalentRadius`...) and the tuning values. `Catalog` reads a talent's ID from an instance.

`AugmentationGenerator` writes the game data's half of each `partial` aspect, sigil and protective enchant class
named after a record of its type: `<Type>Id`, `<Type>Name`, the record's fields as `<Type><Field>` (`SigilMaxRank`,
`AspectProcsPerMinute`, `ProtectiveEnchantDuration`...), the tuning values, and each rank run as a `double[]`
named after its key and `ByRank`. `Catalog` reads an augmentation's ID from an instance.

`GlyphGenerator` writes the game data's half of each `partial` glyph class named after a glyph record: `GlyphId`,
`GlyphName`, `GlyphMaxRank`, `GlyphAbilityRank` and the tuning values, each a constant when it is the same at
every rank and otherwise a `double[]` named after its key and `ByRank`. `Catalog` reads a glyph's ID and name
from an instance.

`WeaponGenerator` writes the game data's half of each `partial` weapon ability class in
`Customization/WeaponAbilities` named after a weapon power: `WeaponPowerId`, `WeaponPowerName`, `AbilityId` and
`AbilityName` of the ability the power grants under its name, that ability's fields as `Ability<Field>`, and the
power's tuning values. It writes `WeaponPowerId`, `WeaponPowerName` and `WeaponPowerAbilityId` for each `partial`
weapon class named after a weapon power or an item granting one. `Catalog` reads a weapon's `WeaponAbilityId`
from an instance.

`RelicPassiveGenerator` writes the game data's half of each `partial` relic passive class named after a relic passive
record: `RelicPassiveId`, `RelicPassiveName`, the record's fields as `RelicPassive<Field>` (`RelicPassiveCooldown`,
`RelicPassiveProcsPerMinute`), the tuning values, each granting item's `RelicItemId` and `RelicItemName`, and
`RelicPassiveItems`. `Catalog` reads a relic passive's ID and items from an instance.

`DungeonAffixGenerator` writes the game data's half of each `partial` dungeon affix class in `Dungeons/Affixes`
named after a dungeon affix record: `AffixId`, `AffixName`, `AffixIcon`, `AffixDescription` (without its markup)
with the `DungeonAffix` overrides `Icon` and `Description`, `AffixAbilityId`, the cast and cooldowns of the affix
creature's abilities (`DetonateCastTime`, `DetonateInterruptCooldown`...), each effect's `<Effect>EffectId`,
duration, stacks and modifiers, and the abilities' tuning values. A dungeon's `affixes=` names the affixes a
dungeon fight runs (`AffixRun`).

`HeroGenerator` writes the game data's half of each `partial` hero class in `Heroes/<Hero>` named after a hero
record: `HeroId`, `HeroName`, the record's fields as `Hero<Field>` (`HeroTitle`, `HeroMainStat`, `HeroRole`...), its
base attributes as `Hero<Attribute>` (`HeroBalancingDamageAura`, `HeroMaxResources`, `HeroMaxMana`...), the tuning
values the hero owns, `HeroTalentTree`, `HeroWeapons` and `HeroRecord` (`Hero.Record`, a `GameHeroRecord`: role,
main stat, base health, Stamina multiplier, dodge, parry and block chances, threat and incoming damage multipliers).

`GameHeroData.Heroes` has the `GameHeroRecord` of every hero record, and `GameHeroData.ByName` finds one.

Every icon and texture field is its texture's full size image URL
(`https://cdn.codex.fellowshipanalyzer.com/ui/<name>_full.webp`): `AbilityIcon`, `TalentIcon`,
`<Type>Icon`, `GlyphIcon`, a legendary's `PowerIcon` and `<Slot>ItemIcon`, a weapon's `WeaponPowerIcon` and
`WeaponPowerAbilityIcon`, `RelicPassiveIcon` and each `RelicItem`'s `Icon`, `HeroPortrait`, `HeroRoleIcon`,
`DungeonIcon`, `DungeonBackground` and `AffixIcon`. `Talent`, `Augmentation`, `Glyph`, `Legendary` and `Weapon`
have their icon in `Icon`.

`ItemGenerator` writes `GameGearData`: each hero's gear items with their stats untempered at the drop item level,
their most tempers, the Stamina a temper adds, their dungeons, weapon ability and icon URL, and each gear kind's
empty slot icon.

`GameIcons` and `GameHeroData` (`Core/Import`) have the icon URLs and hero data of the records with no class
(talents, weapon abilities, legendary powers, relic items, and the main stats, talent trees and weapons of the
heroes), and the tables over every record from `GameIconGenerator`, `LegendaryGenerator` and `WeaponGenerator`:
abilities and effects (a sim report's damage sources and auras), icons by name, gems, stat enchants, portraits,
legendary items, weapon heroes and names, and highest ranks.
