# Adding a hero (and talents, gear and buffs)

This guide is for adding content to the engine by hand: a new hero, abilities, talents, aspects, sigils, protective
enchants, glyphs, relic passives, legendaries, weapons and buffs from other players. Rime (`src/FellowshipSim.Core/Heroes/Rime`) is the complete example
to copy from.

## How the engine is organised

```
src/FellowshipSim.Core/
  Domain/         Hero, Ability, Aura, resources, talents: the base classes everything builds on
  Engine/         the simulation: time, events, damage, periodic effects, procs, cooldowns
  Heroes/<Hero>/  one folder per hero: <Hero>.cs, Abilities/ (one file each), Talents/ (one file each)
  Customization/  gear shared by all heroes: Aspects/, Sigils/, ProtectiveEnchants/ (all Augmentations/), Glyphs/, Gems/,
                  RelicPassives/, Legendaries/, Weapons/, WeaponAbilities/
  Import/         CharacterBuild (a build by game IDs) and HeroImporter (build -> hero)
  Dungeons/       dungeons, difficulty, affixes (Affixes/) and creature scripts (<Dungeon>/)
  Catalog.cs      finds every class above by its ID: nothing to register by hand. A talent's, augmentation's, glyph's
                  and relic passive's Id, a legendary's ItemIds and HeroName, a weapon's WeaponAbilityId and a creature
                  script's CreatureId are read from an instance

src/FellowshipSim.Engine/
  Replay/         replaying combat logs and the review page, with everything only a replay needs (see section 5)
```

The engine knows nothing about combat logs or replays: `FellowshipSim.Core` does not reference the replay. What a
replay needs to read a log (how it reports resources, what proves a proc, buffs from other players, past balance
values) lives in tables in `FellowshipSim.Engine/Replay`.

Three rules hold everywhere:

1. **One class per file**, named after the class.
2. **Game values are public constants at the top of the class**: IDs, names, coefficients, cooldowns, durations,
   percentages, per-rank tables. Nothing is read from game data at runtime, so a patch that changes a number is a
   one-line edit.
3. **Write down where a value comes from** in its comment: the tooltip text, the game data record, or the combat logs it
   was measured from. Mark anything not yet checked against a log with `UNVERIFIED`.

## Where game values come from

- **The game data (datamine):** the Codex SDK exports `entities.jsonl` with every ability, effect, talent, aspect,
  sigil, protective enchant, glyph, gem ability and relic passive: cooldowns, cast times, coefficients, effect durations, stacks and stat modifiers. Use it as
  the reference when writing constants, and compare against it when the game is patched.
  `tools/download-codex-export.sh` downloads it into `codex-export/`. Each generator's half of a class is committed in
  `src/FellowshipSim.Core/Generated/Codex/<generator>/` (`Ability/`, `Talent/`...). Read a class's game data constants
  there.
- **Combat logs:** what really happens (timings, procs, partial ticks). The replay review shows where the engine and a
  log disagree.

A record's tuning values are in a nested `Constants` class of its generated half, so a tuning value never has the name
of a member such as `Ability.MaxCharges`. A tuning value's name is its tuning key's segments joined, each in Pascal case:
Cold Snap's `MaxCharges` is `Constants.MaxCharges`, and Mara's `Attack` has `Constants.AgilityCoefficient` (key
`AgilityCoefficient`) and `Constants.EnergyGainProcAgilityCoefficient` (key `EnergyGainProc.AgilityCoefficient`). A
first segment naming the record's own hero is dropped (`Firemage.` on an Ardeos talent), and a first segment naming
another hero is that hero's name (`Firemage.` on a Meiko talent is `Ardeos`). An internal name (`Firemage`, `Bowguy`,
`Warmaster`...) is a part of one hero's portrait (`hero_portrait_Firemage_default`), and its hero is the hero whose
records have the most tuning keys starting with it. Keys of a record with one value are one constant when the segments
of one, after the hero rule, end with the segments of the other (`Duration` and `Talent.Buff.Duration`). The constant is
named after the shortest key, and its summary names every key. A key whose segments end two keys of which neither ends
the other is a constant of its own: `Duration` beside `Buff.Duration` and `Debuff.Duration` is three constants. A value
by rank is a `double[]` with `ByRank` after its name. A renamed or removed key removes its constant, so code reading it
stops compiling.

A tuning key with the value of a field of the record has no constant in `Constants`. The record's `fieldSources` names
the key: a field of kind `ConstantsRow` has the value of one row, and its `tuning` keys are that row. Apocalypse's
`castTime` is `AbilityCastTime`, its summary names the key `CastTime`, and `Constants` has no `CastTime`. A weapon ability's
fields are its ability's, and a key of its weapon power with the row of one of those fields has no constant either. A key
with a value by rank keeps its constant, since the field is the first rank.

Two keys of a record with one name and different values are CODEX038. A hand-written constant or static readonly field
with the name of a member of the class's `Constants` is CODEX039: read the generated value. A hand-written member with
the name of a generated field constant or `Constants` is a build error (CODEX009, CODEX013 and the other "is a member"
errors): rename the member. A test checks a game data value as a number with a `// Game data:` comment, never as the
generated constant, so a new export with another value fails it.

### Creatures and settings tables

Each `<Name>GameCreature` class has the constants `STRENGTH`, `AGILITY`, `INTELLECT`, `ARMOR` and `RESIST`, and the static
`Passives` (effect IDs), `PassiveAbilities`, `FoundIn` (dungeon IDs) and `Abilities`: a `CreatureAbilitySlot` for each entry of
the record's `abilities[]` that names an ability. A slot has the phase, `Priority`, `Activation`, the `SlotTimer`s
(`InitialCooldown`, `Cooldown`, `InterruptCooldown`, `CcCooldown`, `Padding`), the ability's cast values, its
`CreatureTargetRule` (`Target`, null for an ability with no policy), its `Hits` (`CreatureAbilityHit`: coefficient, attribute,
school, spread, calculation preset) and its `Applies` (`CreatureAbilityEffect`). `GameCreatures.All` has the same values as
`CodexCreature`, with `Abilities` made on the first read. A member of a hand-written `partial` of a creature class with a
generated member's name is CODEX052. A hit with no coefficient is CODEX054, a slot's phase with no tag CODEX055 and an
effect with several coefficients CODEX056, each a warning in the script's build.

With the setting `incoming_damage`, `SimulationContext.StartEnemyActions` has an enemy cast its creature's slots
(`Engine/EnemyActions`), and `EnemyTarget.SlotCast` is raised at each cast with the members its rule picked. A hero's
interrupt calls `SimulationContext.Interrupt`, which stops a cast with `EnemyTarget.CastInterruptible` alone, and a
tank's taunt calls `SimulationContext.Taunt`. An affix that casts for its own enemies calls
`SimulationContext.StopEnemyActions`.

### Creature scripts

A creature's slots have no rule for its phase changes, for the casts of its slots no timer casts (`Manual`,
`OnGameplayEvent`, `ChargeBased`, and a slot not `EnabledByDefault`), or for the members of an ability with no target rule.
A `CreatureScript` has them for one creature: a class in `Dungeons/<Dungeon>/` deriving from `CreatureScript`, with a
public constructor without parameters and its `CreatureId` (the `<Name>GameCreature` class's `ID`). `Catalog` finds it by
that ID (`CreatureScript.For`), and each enemy of the creature has its own instance. `Dungeons/CithrelsFall/CithrelScript`
is the example to copy from, with a `NOTES.md` beside it of the logs' timeline.

- `Begin(EnemyRun run)` runs as the enemy enters combat. `EnemyRun` has the enemy, the `Context`, the `Party`, the fight's
  time (`Now`), the enemy's `Phase` and `HealthShare`, and the events `CastStarted` and `CastEnded` (with true for a
  completed cast).
- The graphs' calls are `EnemyRun` calls: `ChangePhase(tag)`, `QueueAbility(id)` (`ManuallyQueueAbility`: the next cast,
  whatever its timers), `EnableAbility(id)` and `DisableAbility(id)` (`SetPhaseAbilityEnabled`: an enabled slot casts by
  its timers from its initial cooldown), `BlockAbility(id)` and `UnblockAbility(id)` (a granted tag in the ability's
  `ActivationBlockedTags`: no cast, its timer running), `PauseTimers()` and `ResumeTimers()` (`PauseAbilityTimer`), and
  `Haste` (a haste modifier on the enemy: its casts and channels take 1 / (1 + haste) of their seconds). `After(seconds,
  action)` and `AtHealthShare(share, action)` run a rule at a time or as the health share falls to `share`.
- In a phase other than `AIPhase.DefaultCombat` the enemy casts that phase's `TimerBased` slots by the rules of
  `EnemyActions`. A phase change starts each slot's initial cooldown; a slot with `PreserveCooldownBetweenPhases` keeps the
  timer of its ability's slot in the phase before.
- `Members(run, slot, members)` names the members of an ability with no target rule; false leaves it to `EnemyActions`
  (each living member of an `Area` ability, none of another).
- `CommitsAtCastStart(slot)` is true for an ability whose graph commits it before its cast (`K2_CommitAbility` before
  `ServerStartCasting`): its slot's cooldown starts at the cast's start, not its end. `EndDelaySeconds(slot)` is a wait in
  the graph after the ability's hits and before `K2_EndAbility`: the enemy casts nothing else until the ability ends. The
  export has neither value, so the script has them from the ability's graph.
- Each value is a public constant with its source: the creature's `AIBC_*` asset, the ability's graph (asset and ubergraph
  offset), or a log pattern in two fights with the fights named.
- A script's casts raise `EnemyTarget.SlotCast` with their members, as the slots' casts do.

`GameSettingsGenerator` writes the tables of `settings.json`: `EffectCalculationPresets` (`All`, `ByName` and a member for each
row, with `EffectCalculationFlags` and the default spread), `ThreatSettings`, `AiGlobals`, `PartyScaling`,
`DungeonModifierScales` and `DifficultyScaling.Levels`. A hand-written member of a `partial` of one of them with a generated
member's name is CODEX058.

### Regenerating the game data

The build compiles the committed generated files and runs no generator. The generators run in
`tools/regenerate-codex.sh`, over the export in `codex-export/`:

```
tools/download-codex-export.sh
tools/regenerate-codex.sh
```

- **A new or renamed class:** a new `partial` ability, talent, legendary, augmentation, glyph, weapon or relic passive
  class has no generated half until the script runs, so its `AbilityId` and the like do not compile. Run the script and
  commit the class with its new file in `Generated/Codex/`. The CODEX diagnostics (CODEX006, CODEX009, CODEX038,
  CODEX039...) come from the generators, so they show in the script's build alone.
- **A new export:** the script writes `Generated/Codex/codex-export.sha256` with the export's hash. Commit the folder
  with the tests the new values change. CI's check compares the folder with the generators' files from the export
  of that hash. A newer export gives a warning and passes, until a commit regenerates the folder.
- **A worktree:** `codex-export/` is git-ignored, so a new worktree has none. A build needs none. For the script, run
  `tools/download-codex-export.sh` in the worktree.
- **A merge:** two branches regenerated from one export change different files, and merge cleanly. When they change
  one file, or come from two exports, take either side, run the script, and commit the folder.

**IDs in combat logs** are game IDs plus an offset: abilities as-is, effects (auras and effect damage) + 1,000,000,
talents + 2,000,000, augmentations + 3,000,000 (see `Domain/LogIds.cs`). Glyphs are the exception: logs give them per-item
IDs, so they are matched by name.

## 1. The hero class

Create `Heroes/<Hero>/<Hero>.cs`, a `partial` subclass of `Hero`. The class name is the hero's name in Pascal case
(`Elarion`); the catalog finds it automatically, and the web page lets you replay that hero's fights once it exists. The
record is the hero of that name in the game data. `HeroGenerator` writes the class's game data half:

- `HeroId` and `HeroName`;
- one constant per scalar field of the record, named `Hero` and the field's name: `HeroTitle`, `HeroMainStat`,
  `HeroColor`, `HeroPortrait`, `HeroRole`, `HeroRoleIcon`, `HeroOverallDifficulty`, `HeroOffense`, `HeroDefense` and
  `HeroControl` (`HeroPortrait` and `HeroRoleIcon` are full size image URLs);
- one constant per base attribute of the record, named `Hero` and the attribute's name: `HeroBalancingDamageAura`,
  `HeroMaxResources`, `HeroResources`, `HeroMaxResourcesSecond`, `HeroMaxMana`, `HeroManaRegenRate`, `HeroBaseHealth`...;
- `HeroTalentTree`, the hero's talent slot records, and `HeroWeapons`, each weapon item's name by the ability its weapon
  power grants, with the `WeaponNames` override of `Hero`;
- `HeroRecord`, the record's `GameHeroRecord`: ID, name, role, main stat, `BaseHealth`, `StaminaToMaxHealthMultiplier`,
  `DodgeChance`, `ParryChance`, `BlockChance`, `DamageThreatMultiplier`, `HealThreatMultiplier`,
  `IncomingDamageMultiplier` and `Melee` (a parry chance above 0), with the `Record` override of `Hero`.
  `GameHeroData.Heroes` has the `GameHeroRecord` of every hero record, a hero class or not, and `GameHeroData.ByName`
  finds one;
- `Constants`, with each tuning value of the record with no owner or the hero as its owner.

A number is an `int` when it is whole and a `double` otherwise. The class's own part has
the behaviour and the values the record does not have: Focus and Energy regeneration per second, Spirit Points per Spirit
Refund, log timings and proc keys.

```csharp
public sealed partial class Elarion : Hero
{
    public static readonly ResourceDef Focus = new("Focus", Max: HeroMaxResources, Initial: HeroResources);

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2, /* talent IDs in columns a, b, c */ 0, 0, 0)
        /* ... one row per talent row in game */);

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public override void Initialize()
    {
        AddResource(Focus);
        SpiritRefundResource = Focus;               // Spirit Refund gives back the hero's spender resource
        ClassDamageTuning = HeroBalancingDamageAura;  // every hero's class tuning aura (1 = none)
        Abilities.Add(new FocusedShot(this));
        // ...
    }

    public override void ResetForIteration() => ResetCombatState();
}
```

A fight's party is `SimulationContext.Party`: the hero's `PartyMember` (`HeroMember`) first, then one for each
`PartyMemberSpec` of `FightOptions.Party`, each with a `PartyActor`: a name, a role and the auras the hero gives it. The
hero alone casts. Each member has a `Health`:
`Max` is `StatBlock.MaxHealth`, `StatBlock.BaseHealth` + Stamina x `StatBlock.StaminaToMaxHealth` (the record's
`BaseHealth` and `StaminaToMaxHealthMultiplier`) or the log's in a replay, times the `StatType.MaxHealth` modifiers of the
actor's auras (`LegendaryStats.BloodOfTheUndying` on a legendary item, Patient Soul). `Hero.MaxHealth` is the same value
with no Stamina aura.
Health changes through `Health.Lose` and `Health.Restore` alone. A member at 0 dies: its cast and channel end,
`Hero.OnDied` and `PartyMember.Died` are raised, and its auras end but those with `KeepsOnDeath`, the passive and
situational ones and the engine's own. A dead hero casts nothing. `PartyMember.BeforeDeath` keeps a member at 1 health
for one loss, `SimulationContext.Revive` brings it back at a share of its health (`PartyMember.Revived`), and with the
setting `deaths=false` health stops at 1. In a tank's sim with incoming damage (`SimulationContext.ExternalHealing`) a
loss to 0 that no `BeforeDeath` handler stops is a death of the fight's count with no `Died`: the hero's health is full
again, its auras stay, and `Hero.OnHealthChanged` is raised. The restore after a hit goes through `Health.Restore`.

Shared mechanics are already in `Hero` and need no code: Spirit Refund (chance Spirit / (1 + Spirit), Rising Spirit,
the refund arriving 0.2s later), Spirit of Heroism, the global cooldown, cooldown recovery and haste, primary stat,
crit, expertise and spirit.

## 2. Abilities

One file per ability in `Heroes/<Hero>/Abilities/`. An ability with a record in the game data is a `partial` class named
after the record (the name in Pascal case, letters and digits only, an apostrophe inside its word) in the hero's
namespace. Of several records of that name and hero, the one with a category is the class's. `AbilityGenerator` writes
the class's game data half:

- `AbilityId`, `AbilityName` and `AbilityIcon` (the full size image URL of the record's icon);
- one constant per scalar field of the record, named `Ability` and the field's name: `AbilityCategory`,
  `AbilityCooldown`, `AbilityCharges`, `AbilityGlobalCooldown`, `AbilityGlobalCooldownScalesWithHaste`,
  `AbilityCastTime`, `AbilityCastTimeScalesWithHaste`, `AbilityChannelTime`, `AbilityChannelTick`, `AbilityCost`,
  `AbilityResource`, `AbilityDuration`, `AbilityPeriod`, `AbilityRange`, `AbilityMinRange`, `AbilityRadius` and
  `AbilityMaxTargets` (range, minimum range and radius in centimetres);
- `Constants`, with each tuning value of the record (`Constants.AgilityCoefficient`, `Constants.FocusGain`).

A record listed in another record's `additionalAbilities`, or with `replaces`, `subcastOf` or `triggeredBy`, is a
version of another ability and is no class's record by its name. Its class has the attribute `[Ability(<id>)]` and a name
of its own. When the record names a base ability, the generated half derives from that ability's class and has
`AbilityId` and the constants and tuning values with another value than the base ability's. The base class has the
others. A constant of the class's own part replaces the generated one, except `AbilityId`:

```csharp
[Ability(2308)]
public partial class StealthBackstab
{
    public new const string AbilityName = "Stealth Backstab";
    ...
}
```

The generated half of it:

```csharp
partial class StealthBackstab : global::FellowshipSim.Core.Heroes.Mara.Abilities.Backstab
{
    public new const int AbilityId = 2308;
    public new const global::FellowshipSim.Core.Domain.AbilityCategory AbilityCategory = global::FellowshipSim.Core.Domain.AbilityCategory.Core;
}
```

An ID with no record of the class's hero is CODEX046, and a base ability with no class is CODEX047.

A number is an `int` when it is whole and a `double` otherwise. The class's own part has
the behaviour and the values the record does not have: log timings, proc keys, other records' effect IDs. Constants
first, then auras, then the constructor and what the ability does:

```csharp
/// <summary>Focused Shot: ... (tooltip text)</summary>
public partial class FocusedShot : ElarionAbility
{
    public FocusedShot(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.AgilityCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        // SetCooldown(seconds, charges, scalesWithHaste) and SetChannel(duration, tickPeriod) as the game data says.
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Owner.GainResource(Elarion.Focus, Constants.FocusGain, ctx.CurrentTime);
        DealDamage(ctx, target);
    }
}
```

What the base class gives you:

| Need | Use |
|---|---|
| Cooldown, charges, haste-scaled cooldown | `SetCooldown(seconds, charges, scalesWithHaste)` in the constructor, `TriggerCooldown(ctx)` when cast |
| Channel | `SetChannel(duration, tickPeriod)`, then override `OnChannelTick` / `OnChannelEnd` |
| Usable during the global cooldown | `IgnoresGcd = true` |
| Can it be cast now (costs, requirements) | override `CanCast` |
| One hit | `DealDamage(ctx, target, damageMultiplier, canCrit, ..., onLanded, extraCritChance)` |
| Hits on every enemy, with sqrt(T/N) falloff beyond T targets | `AoeTargetThreshold = T`, then `DealAoeDamage(ctx, ctx.ActiveEnemies)` |
| A party member as the target | `TargetKind = AbilityTargetKind.LivingMember` (or `Hero`, `DeadMember`, `Party`) in the constructor; `CastTargetMember(ctx)` in `Execute` is the cast's member (`SimulationContext.BeginCast(..., member: m)`), the hero's member when the cast names none, and `hero.CastMember` is that member inside the cast hooks |
| One heal | `Heal(ctx, member, coefficient)`: coefficient × main attribute × (1 + Expertise) × HealScale × BalancingHealAura (`hero.ClassHealTuning`), crit and spread 0.2 rolled on `ctx.PartyRng` (`IOutcomeSource.ResolveHeal`), × the member's `IncomingHealMultiplier`. The result is a `HealingDone` (amount restored, overheal, crit, periodic); a dead member restores nothing |
| A heal of a share of max health, or of an amount | `HealHealthShare(ctx, member, share)`, `HealAmount(ctx, member, amount)`: no crit and no spread |
| A heal over time | `BeginPeriodicHeal(ctx, member, coefficientPerTick, seconds, period)`: the period divides by Haste and the last tick is partial |
| An absorb | `ctx.ApplyAbsorb(member, Owner, effectId, amount, seconds, consumptionScaler, this)`: the ability is the absorb's row in the result's healing; × the member's `IncomingAbsorptionMultiplier`, in place of the member's absorb of that effect from that caster |
| Damage logged under an effect ID | `DamageLogId = LogIds.Effect(effectId)` |
| A hasted damage-over-time or pulsing effect | `PeriodicEffect.BeginHasted(...)` (handles haste changes and the partial final tick), with `damageLogId` and, for an effect on one enemy, `target`: an exact replay fires each tick at its log tick |
| A buff | `public static readonly AuraDef Buff = AuraDef.Effect(name, effectId, seconds, maxStacks, modifiers)`, then `Owner.Auras.Apply(Buff, ctx.CurrentTime)` (an aura built at runtime, e.g. from a rank, is passed to `hero.Register(aura)` so it is listed too) |
| Spending or gaining a resource | `Owner.SpendResource(resource, amount, ctx)`, `Owner.GainResource(resource, amount, ctx.CurrentTime)` |
| A chance to proc | `ctx.Outcomes.RollProc(ProcKey, chance, ctx)` with a `public const string ProcKey` naming the proc. A buff the proc applies has `with { IsProc = true }`: an action list sees its gain after the proc reaction time |
| Procs per minute | `new RealPpm(ProcKey, ppm).Roll(hero, ctx)` |
| Something later | `ctx.Schedule(SimTime.FromSeconds(seconds), c => ..., "label")` |

Action lists (APL) refer to abilities by their name in snake case (`focused_shot`), to resources by name
(`focus`, `resource.focus`) and to buffs as `buff.<name>.stack`.

## 3. Talents

One file per talent in `Heroes/<Hero>/Talents/`. A talent with a record in the game data is a `partial` class named
after the record (the name in Pascal case, letters and digits only, an apostrophe inside its word) in the hero's
namespace; the record is the talent of that name in one of the hero's talent slots. `TalentGenerator` writes the class's
game data half:

- `TalentId`, `TalentName` and `TalentIcon` (the full size image URL of the record's icon), with the `Icon` override of
  `Talent`;
- one constant per scalar field of the record, named `Talent` and the field's name: `TalentCooldown`, `TalentCost`,
  `TalentDuration`, `TalentRange` and `TalentRadius`;
- `Constants`, with each tuning value of the record.

The build editor shows a talent with no class by its name and icon in `GameHeroData.TalentNames` and `GameIcons.Talents`.

As for abilities, a number is an `int` when it is whole and a `double` otherwise. The class's own part has the `Name` and `Id` overrides, the behaviour and the values the record does not have. A talent hooks
its effect into the hero in `Bind`, so abilities never check which talents are taken:

```csharp
/// <summary>Talent 627: "Each pulse of Bursting Ice grants you Harrowing Ice ..." (tooltip text)</summary>
public partial class HarrowingIce : Talent
{
    public const int EffectId = 2839;
    public static readonly AuraDef Buff = AuraDef.Effect("Harrowing Ice", EffectId, Duration, MaxStacks);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var burstingIce = hero.GetAbility<BurstingIce>();
        burstingIce.PulseDamageMultipliers.Add(ctx => 1.0 + DamageScalerPerStack * hero.Auras.GetStacks(Buff, ctx.CurrentTime));
        burstingIce.Pulsed += ctx => hero.Auras.Apply(Buff, ctx.CurrentTime);
    }
}
```

Hooks every hero has:

| Hook | Fires when |
|---|---|
| `hero.OnCastStarted`, `hero.OnCastCompleted` | a cast starts / resolves (instants resolve at once) |
| `hero.OnChannelTick`, `hero.OnChannelEnded` | a channel ticks / ends or is stopped |
| `ability.Hit` | one of that ability's hits lands (target, damage, whether it crit) |
| `hero.OnDamageDealt` | any hit lands (with its damage and whether it crit) |
| `hero.OnHealingDone`, `member.HealingTaken` | a heal of the hero's restores a member's health (its `HealingDone`, ability and member) |
| `hero.OnAbsorbApplied`, `hero.OnAbsorbed` | an absorb of the hero's goes on a member / takes an amount of a hit |
| `hero.OnCastResolving` | a cast is about to resolve: add to it ("your next X critically strikes"), see below |
| `hero.OnResourceGained`, `hero.OnResourceSpent`, `hero.OnResourceOverflow` | resource is gained (and from which enemy) / spent / gained past its maximum |
| `hero.AbilityDamageMultipliers`, `hero.TargetDamageMultipliers`, `hero.TargetCritChanceBonuses` | read on every hit |
| `hero.CooldownAccelerations` | time rates on one ability's cooldown, added outside the Cooldown Recovery attribute |
| `hero.CooldownRecoveryBonuses`, `hero.CooldownRecoveryCompounds` | calculated multiplier and MultiplyCompound sources of the Cooldown Recovery attribute; a fixed multiplier source is a `StatType.CooldownRecovery` aura modifier |
| `hero.PassiveAuras` | always-on auras (stat bonuses) |
| `hero.SituationalAuras` | auras that depend on what the engine does not simulate (your health, standing still, a boss fight): up all fight in a sim, following the log in a replay |
| `hero.OnSpiritRefund`, `hero.SpiritOfHeroismStarted`, `hero.SpiritOfHeroismEnded` | a Spirit Refund triggers / Spirit of Heroism starts or ends |
| `ability.BonusCoefficient`, `ability.CritPowerMultiplier`, `ability.CritChanceBonus` | extra Main Stat damage, crit power and crit chance on one ability's hits |
| `hero.GuaranteedSpiritRefunds` | effects that make the next Spirit Refund certain |

"Your next X critically strikes" and similar buffs use `hero.OnCastResolving`: check the ability, use up the buff and add
to the cast; every hit of that cast gets it (Rime: `FrostweaversWrath`, `IcyFlow`). A proc that casts an ability for
free resolves it as a cast too (`IceComet.FreeCast`), passing itself as the source.

An ability that reacts to another ability's hits subscribes to its `Hit` event in `Connect()`, which runs once all the
hero's abilities exist (Rime: Ice Blitz extending on every Frost Swallow hit).

When a talent needs a moment the general hooks do not cover, give the ability an event for it and raise it at that
moment (Rime: `BurstingIce.Pulsed`, `FrostBolt.Landed`, `IceComet.CometCast`), or a list the talent adds to
(`BurstingIce.PulseDamageMultipliers`, `GlacialBlast.CastHasteBonuses`). If a talent
changes how a spell works rather than adding to it (Icy Talons replacing two abilities), set a clearly named property
on the hero or ability from the talent's `Bind` and let the ability read it. An ability that replaces another and
counts as it for talents inherits from it and overrides only what differs (Rime: `TalonStrike : GlacialBlast`,
`RisingTalons : IceComet`); `hero.GetAbility<GlacialBlast>()` still returns Glacial Blast itself.

A talent that deals damage of its own keeps that inside the talent: a small private `Ability` subclass for the damage
numbers (coefficient, log ID, target falloff) and the talent's own state (Rime: `CoalescingFrost`).

Also list every talent in the hero's `TalentTree`, one `TalentSlot.InRow(row, cost, a, b, c)` per row as in game, and return it
from `TalentTreeSlots`. The action-list editor lists the auras of every talent in it.

## 4. Gear and other content

All found by the catalog through their ID constants; add the file and it is used.

| Content | Folder | Identified by |
|---|---|---|
| Aspect, sigil, protective enchant | `Customization/Aspects`, `Sigils`, `ProtectiveEnchants` | a `partial` class deriving from `Aspect`, `Sigil` or `ProtectiveEnchant`, named after the record of that type (Pascal case, letters and digits only, an apostrophe inside its word), with `Bind` and its `Id` and `Name` overrides; `AugmentationGenerator` writes its `<Type>Id`, `<Type>Name` and `<Type>Icon` (its icon URL, with the `Icon` override), a constant per scalar field of the record (`<Type>MaxRank`, `<Type>RandomChance`, `<Type>Cooldown`, `<Type>Duration`, and `<Type>ProcsPerMinute` from its one proc roll), and its tuning values and rank runs in `Constants`, each rank run as `public static readonly double[] Constants.<Key>ByRank` (the run's key without `Trait.<Row>.`, its segments joined) read with `ForRank(...)`. A `delta` run's values are multipliers (1.072 for 7.2%), and a `ticks` run's values are per tick |
| Glyph | `Customization/Glyphs` | a `partial` class deriving from `Glyph`, named after the glyph record (Pascal case, letters and digits only, an apostrophe inside its word), with `Bind` and its `Id` and `Name` overrides; `GlyphGenerator` writes its `GlyphId` and `GlyphName` (logs match glyphs by name), `GlyphIcon` (its icon URL, with the `Icon` override), `GlyphMaxRank` and `GlyphAbilityRank`, and its tuning values in `Constants`: a constant when the value is the same at every rank, otherwise `public static readonly double[] Constants.<Key>ByRank` read with `ForRank(...)` |
| Gem colour | `Customization/Gems` | its `AllNodes` table (node ID, slot, required power, values) |
| Relic passive | `Customization/RelicPassives` | a `partial` class deriving from `RelicPassive`, named after the relic passive record (Pascal case, letters and digits only, an apostrophe inside its word), with `Bind` and its `Id`, `Name` and `Items` overrides (`Items` returns `RelicPassiveItems`); `RelicPassiveGenerator` writes its `RelicPassiveId`, `RelicPassiveName` and `RelicPassiveIcon`, `RelicPassiveCooldown` and `RelicPassiveProcsPerMinute` (from its one proc roll), its tuning values in `Constants`, each granting item's `<Slot>ItemId`, `<Slot>ItemName` and `<Slot>ItemIcon` (`RelicItemId`, `RelicItemName`, `RelicItemIcon`), and `public static readonly RelicItem[] RelicPassiveItems`, each item with its ID, name and icon URL |
| Legendary | `Customization/Legendaries` | a `partial` class deriving from `Legendary`, named after the legendary power (Pascal case, letters and digits only), with `Bind`; `LegendaryGenerator` writes its `PowerId` and `PowerIcon`, its items' `<Slot>ItemId` and `<Slot>ItemIcon`, its tuning values in `Constants`, and its `LegendaryPowerId`, `Name`, `HeroName`, `ItemIds` and `Icon` (the first item's icon URL, else the power's) |
| Weapon | `Customization/Weapons` (+ its ability in `WeaponAbilities`) | a `partial` class deriving from `Weapon`, named after the weapon power or an item granting it (Pascal case, letters and digits only, an apostrophe inside its word), with its `Name`, `Equip` and a `WeaponAbilityId` override returning `WeaponPowerAbilityId`; `WeaponGenerator` writes its `WeaponPowerId`, `WeaponPowerName`, `WeaponPowerIcon`, `WeaponPowerAbilityId` and `WeaponPowerAbilityIcon`, with the `Icon` override. Its ability is a `partial` class deriving from `Ability` in `WeaponAbilities`, named after the weapon power; `WeaponGenerator` writes its `WeaponPowerId`, `WeaponPowerName`, `WeaponPowerIcon`, the granted ability's `AbilityId`, `AbilityName`, `AbilityIcon` and fields as `Ability<Field>` (`AbilityCategory`, `AbilityCooldown`, `AbilityCastTime`...), and the power's tuning values in `Constants` |
| Gear items (the editor's slots and their stats) | `GameGearData`, written by `ItemGenerator` from the game data | the item ID, per hero |
| Buff from another player | `FellowshipSim.Engine/Replay/PartyBuffs.cs` | the buff's effect ID (optionally scaled by the giver's sigil rank) |

Percentage bonuses to crit, haste, expertise or spirit go in `hero.Stats.Bonus*` (they apply in replays too: logs only give
ratings). Flat or percentage Main Stat bonuses apply only when `!hero.Stats.UsesSheetValues`, since a logged Main Stat
already includes them. A protective enchant derives from `ProtectiveEnchant`, which has no effect on the hero's damage. An enchant that changes
the damage the hero takes binds a passive aura (`hero.PassiveAuras.Add`: The Shadow, The Lake and The Oak, with the
modifiers of their effects), or a handler on the hero's party member bound in `hero.FightBegun`, which the fight's
`SimulationContext` is the argument of: `PartyMember.HitReductions` (The Beetle) and `PartyMember.BeforeDeath` (The
Mountain). Each handler keeps its cooldown in the closure that `FightBegun` creates, so each fight starts it ready.

## 5. Checking against combat logs

A replay needs a few facts about how logs show your hero, kept in `FellowshipSim.Engine/Replay` (the engine never sees
them):

| Table | What to add |
|---|---|
| `LogResources` | each resource the log reports: its resource type number, scale and tolerance |
| `ProcEvidence` | for each `ProcKey`: the aura or hit that proves in the log it procced |
| `ClassTuningHistory` | past class tuning values, so fights from before a change replay with the value they had |
| `PartyBuffs` | buffs other players give that change your damage |

Buffs to compare with the log are found by themselves (`ModeledAuras`: every `AuraDef` constant on the hero and what it
has).

1. Run the web page (`aspire run`), paste a log with your hero and click the player.
2. Open the review. It shows damage and hits per ability against the log, every step where the engine disagreed, casts
   the engine would have refused, and anything the build uses that is not modeled.
3. Fix the biggest differences first; a whole ability off by a constant factor usually means a missing talent, buff or
   multiplier, while scattered single hits are usually timing.
4. `dotnet test` replays every downloaded fight (`data/fights`) and checks each talent of Rime's tree in a normal sim.

`docs/REPLAY_ACCURACY.md` has the accuracy targets and the measure over many fights; `/replay-accuracy <Hero>` runs that
work for one hero in its own worktree.
