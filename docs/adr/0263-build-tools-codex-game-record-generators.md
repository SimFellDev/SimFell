# 0263. The hero, talent, dungeon and settings generators write members named after the game data

Status: Accepted

## Context

The SDK's settings document has one property per setting. A dungeon's name can be shared with another dungeon, be
missing or start with a digit. An affix's creatures have a passive effect the affix applies. The damage-taken formula
reads only the calculation preset flags `EffectCalculationFlags` has a member for.

## Decision

- `HeroGenerator` writes the game data half of each partial class deriving from `FellowshipSim.Core.Domain.Hero` in
  `FellowshipSim.Core.Heroes.<Hero>` or a namespace inside it, from the hero record whose Pascal case name (letters and
  digits only, apostrophe kept inside its word) equals the class name.
  - Constants: `HeroId`, `HeroName`, `Hero<Field>` per scalar field (`HeroTitle`, `HeroMainStat`, `HeroRole`;
    `HeroPortrait` and `HeroRoleIcon` are full size image URLs), `Hero<Attribute>` per base attribute
    (`HeroBalancingDamageAura`, `HeroMaxResources`, `HeroMaxMana`), and tuning values in nested `Constants` through
    `TuningNames` with the record as hero. A tuning value is the hero's when it has no owner or the hero owns it.
  - `HeroTalentTree` has the talent slot records row by row and column by column. `HeroWeapons` maps each weapon item name
    by the ability its weapon power grants (also the `WeaponNames` override). `HeroRecord` is the `GameHeroRecord` (also
    the `Record` override).
  - `GameHeroData.Heroes` has every hero record's `GameHeroRecord`. `GameHeroData` `MainStats`, `TalentTrees` and
    `Weapons` have the heroes with no class, by hero name.
  - A member named like a constant, or `Constants`, is CODEX033.
- `TalentGenerator` writes a partial of each hero talent class (a partial class deriving from `Talent` in
  `FellowshipSim.Core.Heroes.<Hero>` or a nested namespace). The record is the talent of that hero (the hero of its
  talent slot, or one of its origins) whose Pascal case name is the class name. It writes `TalentId`, `TalentName`,
  `TalentIcon` (full size image URL, also the `Talent.Icon` override), one `Talent<Field>` per scalar field, and the
  tuning values in a nested `Constants` named by `TuningNames` with the namespace's hero as the record's hero. Records with
  no class go to `GameIcons.Talents` (icon URLs by ID) and `GameHeroData.TalentNames` (the names of those in a talent
  slot). A member of the class or a base class with a constant's name, or `Constants`, is CODEX013.
- `DungeonGenerator` writes a public partial `<Name>GameDungeon` class deriving from `GameDungeon` in
  `FellowshipSim.Core.Domain` for each dungeon record.
  - The class name is the Pascal case name plus `GameDungeon`. Dungeons sharing a name, without one, or with a name
    starting with a digit have the dungeon's ID after the name.
  - `DungeonId` is a FellowshipLogs fight's `gameZone` ID. `DungeonIcon` and `DungeonBackground` are full size image
    URLs. The tuning values go in a nested `Constants` with no hero as the record's hero.
  - `DungeonDifficulties` is a `public static readonly int[]`. `DungeonPlacements` is a
    `public static readonly CodexPlacement[]` with each creature by the ID of its `<Name>GameCreature` class and a factory.
  - A dungeon's mechanics go in a hand-written partial. A member of it or a base class with a constant's name, or
    `Constants`, is CODEX036.
  - A partial of `GameDungeon` has `All` (an instance of every dungeon class by ID) and `ById`.
- `DungeonAffixGenerator` writes the game data half of each partial class deriving from `DungeonAffix`, from the dungeon
  affix record whose Pascal case name is the class name. The affix's creatures are the creatures with a passive effect
  the affix applies (the Anomalous Orb of Anomalous Orbs).
  - Constants: `AffixId`, `AffixName`, `AffixIcon` (full size image URL), `AffixDescription` (without markup),
    `AffixAbilityId`; per creature ability `<Ability>AbilityId`, `<Ability>CastTime` and the creature record's fixed
    `InitialCooldown`, `Cooldown`, `InterruptCooldown` and `CcCooldown`; per effect of the affix (its ability and its
    creatures' abilities with a name no other has) `<Effect>EffectId`, `Duration`, `MaxStacks` and one
    `<Effect><Attribute>` per modifier value.
  - An ability with no name takes the name its effects share before their ':' ("Anomalous Residue").
  - The nested `Constants` has the affix ability's tuning values under `TuningNames` names, and each creature ability's
    with the ability's name first.
  - Effects sharing one name are CODEX050. A class member with a constant's name, or the name `Constants`, is CODEX051.
- `GameSettingsGenerator` writes from `settings.json`, through FellowshipAnalyzer.Codex.SDK:
  - `EffectCalculationPresets`: one `EffectCalculationPreset` per `effectCalculationPresets` row, its name without
    underscores, plus `All` and `ByName`;
  - `ThreatSettings` (`threat`) and `AiGlobals` (`aiGlobals`);
  - `PartyScaling` (`partyScaling`): the health scales of 4 and 5 members and each `HolyTrinityNerf` row, named without
    the `HolyTrinityNerf.` prefix and dots;
  - `DungeonModifierScales` (`dungeonModifiers`, names without dots);
  - `DifficultyScaling.Levels` (`difficultyScaling`): a `DifficultyLevel` per difficulty with the Eternal level of its
    label.

  Its members are the SDK document's properties, so a new setting needs no generator change. A hand-written partial
  member named like a generated one is CODEX058. Two rows with one member name, or a label without an Eternal level, is
  CODEX057.
- `GameSettingsGenerator.PresetFlags` lists the game data calculation preset flags `EffectCalculationFlags` has a member
  for.
- `GameIconGenerator` writes `FellowshipSim.Core.Import.GameIcons` tables over every record of a type, each icon a full
  size image URL. A record's row is the first record of its ID with an icon, in ID order.
  - `Abilities`, `Effects`, `StatEnchants` (enchant records) and `GemItems` (gem records) are icons by ID.
  - `Names` is icons by name from the first ability, effect, talent, aspect, sigil, protective enchant, glyph, weapon power
    or legendary power record of that name with an icon, in that order of types.
  - `Gems` is the first gem record's icon per colour, the last word of its name.
  - `Heroes` is each hero's portrait by hero name. `WeaponHeroes` is the heroes of each weapon category ability by ID.
  - `AugmentationMaxRanks` and `GlyphMaxRanks` are each aspect, sigil, protective enchant and glyph's `maxRank` other
    than 0, by ID.
- In every generator above, a tuning key with a field's value (`FieldTuning`) has no `Constants` entry. The game data is `entities.jsonl` and `settings.json`, read through FellowshipAnalyzer.Codex.SDK, and
  `CreatureGenerator` reports missing game data.

## Code

- `src/FellowshipSim.Codex.Generators/HeroGenerator.cs`
- `src/FellowshipSim.Codex.Generators/TalentGenerator.cs`
- `src/FellowshipSim.Codex.Generators/DungeonGenerator.cs`
- `src/FellowshipSim.Codex.Generators/DungeonAffixGenerator.cs`
- `src/FellowshipSim.Codex.Generators/GameSettingsGenerator.cs`: `GameSettingsGenerator.PresetFlags`
- `src/FellowshipSim.Codex.Generators/GameIconGenerator.cs`
