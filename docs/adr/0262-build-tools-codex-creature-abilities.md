# 0262. CreatureGenerator writes each creature ability's hits from the export's effects

Status: Accepted

## Context

The generated code has no reference to FellowshipAnalyzer.Codex.SDK. The export leaves out timer values equal to the
asset's default, 0. The export gives an effect the channel's `fieldSources` rows: Sanguine Ritual's effect 3037 has the
rows of ability 2180's channel duration and tick, and its GE `GE_MC_BloodSummoner_ChannelSpawnBloodAnimation_TickDamage`
has no duration or period. The ability applies it at each channel tick (ubergraph 3306 and 3359). The target formula's
school test checks a tag under `EffectType.Physical` first, then one under `EffectType.Magic` (binary 0x145107A70, build
26320967). Game data coefficient keys include `IntCoefficient` and the misspelled `AoePrimayDamageCoefficient`.

## Decision

- `CreatureGenerator` writes a public partial `<Name>GameCreature` class in `FellowshipSim.Core.Domain` for each
  creature, with the constants `ID` (a FellowshipLogs NPC actor's gameID), `NAME`, `RANK` (a `CreatureRank`, the SDK's
  ranks), `BASE_HEALTH` (before the difficulty's scale), `SPIRIT_POINTS`, `KILL_SCORE`, `STRENGTH`, `AGILITY`,
  `INTELLECT`, `ARMOR` and `RESIST`. `Abilities` has a `CreatureAbilitySlot` per `abilities[]` entry naming an ability,
  `Passives` the effect IDs of its passives, `PassiveAbilities` the ability IDs of its passives, and `FoundIn` the
  dungeon IDs of its `foundIn`. `GameCreatures` has every class's values as a `CodexCreature` by ID and name. The game
  data is the `AdditionalFiles` `entities.jsonl` and `settings.json`, read through FellowshipAnalyzer.Codex.SDK.
- Diagnostics: CODEX052, a hand-written member (in a partial or base class) with a generated member's name; CODEX053, an
  export value with no member in the `FellowshipSim.Core.Domain` enums; CODEX054, a hit with no coefficient; CODEX055, a
  slot phase with no tag; CODEX056, an effect with several coefficients.
- `CreatureGenerator.WriteRanks` writes the SDK's `CreatureRank` values as an enum of the generated code's own.
- `CreatureGenerator.WriteTargetTags` writes the `CreatureTag` enum: a member for each tag of the export's target
  selections (`preferredTags`, `avoidedTags`), named after the tag without its `CustomAssetTags.` prefix, its segments in
  Pascal case (`FKBossElfDragonMultiDashPreferNonTank`). A slot's `CreatureTargetRule.PreferredTags` and `AvoidedTags`
  have these members. `CreatureAbilityText.NameTargetTags` names the tags of every slot's ability before any slot's
  text. A tag with no letter or digit, a tag with a member name starting with a digit, and two tags of one member name
  are each a CODEX053 problem, and such a tag has no member and no place in a target rule.
- `CreatureAbilityText` writes a slot initializer for each `abilities[]` entry naming an ability. Hits are the ability's
  effects with a calculation preset or a damage or healing role. Applied effects are every other effect the ability
  reaches through `applies`, `parts` and the `applies` of those effects. Problems go to `Problems` as `code|message`
  lines.
- A timer value the export leaves out is 0.
- When an effect's period and duration rows are the ability's `channelTick` and `channelTime` rows
  (`CreatureAbilityText.ChannelRow`), they belong to the channel and are not written on the hit. The hit lands once at
  each channel tick.
- `CreatureAbilityText.School` takes the effect's school tag at or under `EffectType.Physical` first, then one at or
  under `EffectType.Magic`. An effect with neither tag takes the first of its own schools, else of the ability's
  (Shatterstrike's effect 922). The element is the text after the school's name in those schools.
- `CreatureAbilityText.Coefficient` picks the hit's coefficient by the first matching rule:
  1. the ability's coefficient whose part the effect's role starts with, longest part first (with `Soaked` and
     `Unsoaked` parts, role `UnsoakedDamage` picks `Unsoaked`);
  2. a coefficient in the effect's tuning: one the role names, else an attribute's plain name, else the first, the
     effect's own before others;
  3. the ability's coefficient with no part, or its only one;
  4. the share of maximum health of a user-defined heal.

  It also returns the attribute multiplied, the spread and the text of other coefficients (`Variants`). An effect with a
  `UserDefined` calculation modifier is a heal of a share of the target's maximum health, with the modifier's
  coefficient and attribute `UserDefined`.
- `CreatureAbilityText.ScaledAttribute` gives the attribute a coefficient naming none multiplies: for a
  `DamageCoefficient` key (Blade of Cithrel's Attack, effect 896), the first of the effect's `scalesOff`. A user-defined
  damage calculation of a share of maximum health (Blazing Earth, effect 2331) gives `UserDefined`. Otherwise it gives
  null.
- `CreatureAbilityText.AttributeOfKey` reads the attribute from a coefficient tuning key. `Int` counts as Intellect and
  `Prima` as PrimaryAttribute.

## Code

- `src/FellowshipSim.Codex.Generators/CreatureGenerator.cs`: `CreatureGenerator.WriteRanks`, `CreatureGenerator.WriteTargetTags`
- `src/FellowshipSim.Codex.Generators/CreatureAbilityText.cs`: `CreatureAbilityText.ChannelRow`,
  `CreatureAbilityText.School`, `CreatureAbilityText.Coefficient`, `CreatureAbilityText.ScaledAttribute`,
  `CreatureAbilityText.AttributeOfKey`, `CreatureAbilityText.NameTargetTags`, `CreatureAbilityText.AddTargetTags`
- `src/FellowshipSim.Core/Generated/Codex/Creature/CreatureTag.g.cs`: `CreatureTag`
