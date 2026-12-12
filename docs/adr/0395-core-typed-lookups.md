# 0395. Engine lookups are keyed by typed handles, and a string is the edge's

Status: Accepted

## Context

- A string key's lookup hashes the key's characters, and a misspelled key is a missing row at run time. A typed key's
  lookup hashes a number or a reference, and a misspelled key is a build error.
- The engine's names are the text of a `.simc` profile and its action list, JSON between processes and browser workers,
  a combat log's strings, and the game data's names.
- One aura key's `AuraId` can belong to definitions of two names, a `with` copy of a new `SourceId` gives one name
  several IDs, hit names include damage over time, ability groups and `Direct Hit` with no `Ability`, and two party
  members can share a name. A tally row's identity in a result is its name.

## Decision

- **Handles.** Engine work keys every lookup, set and list by a type the compiler checks:
  - `AuraId` (`AuraDef.Id`): the slot of an aura's key. `AuraContainer`, `Hero.CooldownAccelerationAuraIds`,
    `DotTracker.RateAuraIds` and the recorder's aura watch are keyed by it.
  - `AuraName`: the handle of an action-list slug, with every `AuraId` of an `AuraDef` of that slug, an ID registered
    after a program's bind included. `AuraContainer.FindActive`, `AuraSearch`, `AuraLookup` and `ITargetEffects.FindOn`
    take it.
  - `CooldownId` (`Ability.CooldownId`): one per name of a hero's abilities under `OrdinalIgnoreCase`. `Hero.Cooldowns`
    is keyed by it, and `FindCooldown`, `IsCooldownReady`, `GetCooldownRemains` and `ReduceCooldown` take the `Ability`.
  - `TallyName`: one object per name under `Ordinal`, compared by reference, and `TallyName.Folded` the one object of
    its `OrdinalIgnoreCase` group. A fight's tally rows (`FightRecorder.Tally`, `HealthTally`, `SimulationContext`'s
    damage totals, `MonteCarloSimulator`'s totals) are keyed by it, by `AuraSpanKey` and by `HealthTally.TakenKey`.
    `TallyName.Index` is its place in the order of the names made, and `SimulationContext`'s damage slots are an array
    by the `Folded` name's index.
  - `ProcKey`: one object per proc key under `OrdinalIgnoreCase`, a static field of the proc's owner.
    `IOutcomeSource.RollProc`, `RealPpm`, `BadLuckProc`, `DefensiveProc` and `ControlledRandomBool` take it, and the
    replay's `ProcEvidence` and `LogOutcomeSource.ProcStats` are keyed by it.
  - `AuraSlots.LoggedAuraKey`: an aura's log ID and source ID, the key of a logged aura's slot.
  - `GameHeroRecord`: `DpsMemberDamageTaken`, `TankMemberShares` and `TankMemberEffects` take the record a party
    member is built with and switch on its `Id`. A hero with no record is a null record, the default arm.
  - `BadLuckProc` and `DungeonPull`, by reference.
  - The enums `GemValue` (a gem node's values) and `CreatureTag` (a creature target rule's tags, from the Codex
    generator), and the generated `HeroId` constants (The Wolf's and The Dune's multipliers).
- **Where a name becomes a handle.**
  - `AuraDef`'s construction registers its key in `AuraSlots` and sets `Id`, `AplName` and `TallyName`.
  - `Ability`'s construction sets `CooldownId` and `TallyName`, and `PartyMember`'s sets `TallyName`.
  - `BoundExpression.BindProperty` resolves an aura, debuff or dot name to its `AuraName`, a cooldown, action, channel or
    `prev` name to its `Ability`, and a resource name to its `ResourceDef`. `AplProgram.Bind` resolves a list name
    through `AplActionLists.Named`. A name with no handle is a problem of its line in `AplListCheck`.
  - A hit's `TallyName` is its caller's: an `Ability`'s own, or a static `TallyName` beside the name's constant.
    `SimulationContext.ApplyDamage`, `RentHit` and `DealLoggedHit`, and `Ability.DealDamage`, `DealAoeDamage` and
    `DealKeptHit` take it, and `DamageContext.AbilityTallyName` is the same object.
  - An `IncomingHitKind` has its name's `TallyName` and its preset's flags from construction, and an `Actor` has its
    name's `TallyName` from the first read after each set of the name. A sim's incoming hit has its kind's `TallyName`,
    and `HealthRecorder` keys a taken row by it and by the enemy's.
  - An `EnemyGroup` has its name's `TallyName` from construction. `AnomalousOrbs` and Breaker of Chains (`Hero`) test an
    enemy by its `Actor.TallyName`, `VexirasVenom` a hit by its `AbilityTallyName`, and `Hero.CooldownIdOf` another
    hero's ability by its `TallyName.Folded`. A hit's group is a `TallyName` (`PendingHit.Group`,
    `DamageContext.AbilityGroup`), and `FightRecorder` tests it against the hit's name by reference. A dungeon fight's
    affix pull is its run's `AffixPull`.
  - `DungeonProfile`'s construction and each set of its `Affixes` resolve the affix keys to their `DungeonAffix` objects
    in order (`DungeonProfile.DungeonAffixes`), and a key with no affix has none. `DungeonFight.Run` begins each.
  - `FightOptions`'s set of `Party` resolves each member's hero to its `GameHeroRecord` (`FightOptions.PartyRecords`),
    and each fight's `SimulationContext.MakeParty` takes the records with the members.
  - A replay's names are the log's text. An unmatched logged hit resolves its name when the replay deals it, and
    `HealthRecorder` resolves a logged incoming hit's name through `RecentTallyNames`, a cache of 64 recent name
    instances. An absorb with no ability has its effect's name from a table by effect ID.
  - `MonteCarloChunk`, `SimResult` and the report records have names, as JSON. `Combine` gives each name of a
    chunk its `TallyName` before the merge.
  - `RuneOfRenewal.Buff` builds an `AuraDef` at each access, and `Sapphire.ResonatingSoulAura` at each call of the
    gem's health update. Each construction resolves the aura's `TallyName` through `TallyName.Of` and registers its key
    and slug in `AuraSlots`: 330 constructions a fight for Vigour, and 15 to 29 for a hero with the gem.
- **The edge.** `tools/conventions-edge.tsv` lists each file whose strings are the text of a profile or an action list,
  JSON, a combat log, UI display, or a name table a parser or binder resolves once, with its reason. A string-keyed
  dictionary, set, list or `StringComparer` in FellowshipSim.Core or FellowshipSim.Engine is in those files alone. Each
  row names one file with a `string-key` site. A replay file has a row when it reads or writes a combat log's text, a
  replay script's JSON or a review page.
- **The checker's rule.** `tools/conventions.cs`'s `string-key` rule counts, in FellowshipSim.Core and
  FellowshipSim.Engine outside the edge files:
  - `Dictionary`, `IDictionary`, `IReadOnlyDictionary`, `ConcurrentDictionary`, `FrozenDictionary`,
    `ImmutableDictionary`, `SortedDictionary`, `SortedList`, `OrderedDictionary`, `ReadOnlyDictionary` and `ILookup`
    with a `string` key;
  - `HashSet`, `ISet`, `IReadOnlySet`, `FrozenSet`, `ImmutableHashSet`, `List`, `IList`, `IReadOnlyList`,
    `ImmutableArray`, `IEnumerable`, `ICollection`, `IReadOnlyCollection`, `SortedSet`, `Queue`, `Stack`, `LinkedList`
    and `ImmutableList` of `string`;
  - `Func<string, ...>`;
  - a `string[]` field, property or record parameter a `Contains`, `IndexOf`, `Any`, `Exists` or `BinarySearch` call of
    the file reads by its name or as a member (`this.names`);
  - a `ToDictionary`, `ToHashSet`, `ToLookup`, `ToFrozenDictionary`, `ToFrozenSet`, `ToImmutableDictionary`,
    `ToImmutableHashSet`, `GroupBy`, `DistinctBy` or `CountBy` call with a key selector of a string literal, an
    interpolated string, `nameof`, `ToString()`, `.Name`, `.Slug` or `.Key` (a `ToHashSet` reads its
    `Select`'s selector). A `.Key` is no site when its source has a key of another type: a `GroupBy`, `ToDictionary`,
    `ToLookup` or `CountBy` with another key selector, a `Select` with another type's key, a method of the file or a
    declaration of the file with another key or element type, or a `var` local of the file whose initializer is such a
    source. `Where`, `OrderBy`, `Distinct`, `Skip`, `Take`,
    `ToList` and their kind keep their source's key;
  - each `StringComparer` name. A call passing a `StringComparer` is one site, at the `StringComparer`.

  A local `List<string>` whose every read is an `Add`, a `Count` or an argument of `string.Join` or `string.Concat` is
  text, and no site.
- CI runs `dotnet run tools/conventions.cs -- check`. `tools/convention-baseline.tsv` has no row, so one `string-key`
  site outside the edge files fails it (ADR 0397).

## Code

- `src/FellowshipSim.Core/Domain/AuraId.cs`, `AuraName.cs`, `CooldownId.cs`, `AuraSlots.cs`, `BadLuckProc.cs`
- `src/FellowshipSim.Core/Domain/Aura.cs`: `AuraDef.Id`, `AuraDef.AplName`, `AuraDef.TallyName`, `AuraContainer`
- `src/FellowshipSim.Core/Domain/Ability.cs`: `Ability.CooldownId`, `Ability.TallyName`
- `src/FellowshipSim.Core/Domain/PartyMember.cs`: `PartyMember.TallyName`
- `src/FellowshipSim.Core/Domain/DamageContext.cs`: `DamageContext.AbilityTallyName`
- `src/FellowshipSim.Core/Domain/Actor.cs`: `Actor.TallyName`
- `src/FellowshipSim.Core/Domain/DpsMemberDamageTaken.cs`, `TankMemberShares.cs`, `TankMemberEffects.cs`
- `src/FellowshipSim.Core/Engine/TallyName.cs`, `RecentTallyNames.cs`, `SourceDamage.cs`, `PendingHit.cs`, `ProcKey.cs`
- `src/FellowshipSim.Core/Engine/IncomingHitKind.cs`: `IncomingHitKind.TallyName`, `IncomingHitKind.Flags`
- `src/FellowshipSim.Core/Dungeons/EnemyGroup.cs`: `EnemyGroup.TallyName`
- `src/FellowshipSim.Core/Dungeons/DungeonProfile.cs`: `DungeonProfile.DungeonAffixes`
- `src/FellowshipSim.Core/Engine/FightOptions.cs`: `FightOptions.PartyRecords`
- `src/FellowshipSim.Core/Engine/DungeonFight.cs`: `DungeonFight.Run`, `DungeonFight.SpawnByAffix`
- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.CooldownIdOf`
- `src/FellowshipSim.Engine/Replay/ProcEvidence.cs`, `LogOutcomeSource.cs`, `LogCastCounts.cs`, `LogAuraTimeline.cs`
- `src/FellowshipSim.Core/Engine/FightRecorder.cs`: `FightRecorder.AuraSpanKey`, `FightRecorder.Tally`
- `src/FellowshipSim.Core/Engine/HealthTally.cs`: `HealthTally.TakenKey`
- `src/FellowshipSim.Core/Engine/HealthRecorder.cs`, `SimulationContext.cs`: `SimulationContext.Deal`
- `src/FellowshipSim.Core/APL/Expressions/BoundExpressions.cs`: `BoundExpression.BindProperty`
- `src/FellowshipSim.Core/APL/AplProgram.cs`: `AplProgram.Bind`, `AplProgram.BindTraced`
- `src/FellowshipSim.Core/APL/AplActionLists.cs`: `AplActionLists.Named`, `AplActionLists.Default`
- `src/FellowshipSim.Core/Customization/Gems/GemValue.cs`, `GemNodeValue.cs`
- `src/FellowshipSim.Core/Heroes/Vigour/Abilities/RuneOfRenewal.cs`: `RuneOfRenewal.Buff`
- `src/FellowshipSim.Core/Customization/Gems/Sapphire.cs`: `Sapphire.ResonatingSoulAura`
- `src/FellowshipSim.Core/Generated/Codex/Creature/CreatureTag.g.cs`
- `tools/conventions.cs`: `Conventions.StringKeyed`, `Conventions.KeysByString`, `Conventions.KeyedByOtherType`,
  `Conventions.JoinedText`, `Conventions.MembershipList`
- `tools/conventions-edge.tsv`, `tools/convention-baseline.tsv`
