# Adding a hero (and talents, gear and buffs)

Rime (`src/FellowshipSim.Core/Heroes/Rime`) is the complete example to copy from.

```
src/FellowshipSim.Core/
  Domain/         Hero, Ability, Aura, resources, talents: the base classes
  Engine/         the simulation: time, events, damage, periodic effects, procs, cooldowns
  Heroes/<Hero>/  <Hero>.cs, Abilities/, Talents/, ActionLists/
  Customization/  gear shared by all heroes
  Dungeons/       dungeons, difficulty and affixes
  Catalog.cs      every class above by its ID, with nothing to register

src/FellowshipSim.Engine/Replay/   everything only a replay needs (section 5)
```

- One class per file, named after the class.
- Game values are public constants at the top of the class, and nothing reads game data at runtime.
- Code has no comments. The code explains each mechanic: its names, constants and structure state the rule. The evidence
  for a value (tooltip text, game data record, or combat logs with their fights) and the source of an engine, replay, UI
  or tooling decision are in the commit message of the change.
- Core has no reference to logs or replays.

## Where game values come from

The game data gives the values. Combat logs show what really happens (timings, procs, partial ticks).

A `partial` class named after its game data record gets a generated half from `FellowshipSim.Codex.Generators`, in
`src/FellowshipSim.Core/Generated/Codex/<generator>/`. Read a class's values there. The name is the record's in Pascal
case, letters and digits only. The hand-written half has the behaviour and the values the record does not have: log
timings, proc keys, other records' effect IDs.

| Class | Folder | Generated members |
| --- | --- | --- |
| Hero | `Heroes/<Hero>` | `HeroId`, `HeroName`, `Hero<Field>`, `HeroTalentTree`, `HeroWeapons`, `HeroRecord` |
| Ability | `Heroes/<Hero>/Abilities` | `AbilityId`, `AbilityName`, `Ability<Field>` |
| Talent | `Heroes/<Hero>/Talents` | `TalentId`, `TalentName`, `Talent<Field>` |
| Aspect, sigil, protective enchant | `Customization/Aspects`, `Sigils`, `ProtectiveEnchants` | `<Type>Id`, `<Type>Name`, `<Type><Field>` |
| Glyph | `Customization/Glyphs` | `GlyphId`, `GlyphName`, `GlyphMaxRank`, `GlyphAbilityRank` |
| Relic passive | `Customization/RelicPassives` | `RelicPassiveId`, `RelicPassiveName`, `RelicPassive<Field>`, `RelicPassiveItems` |
| Legendary | `Customization/Legendaries` | `PowerId`, `<Slot>ItemId` and the `Legendary` overrides |
| Weapon | `Customization/Weapons` | `WeaponPowerId`, `WeaponPowerName`, `WeaponPowerAbilityId` |
| Weapon ability | `Customization/WeaponAbilities` | the weapon power's and the granted ability's members |
| Dungeon | `Dungeons` | `DungeonId`, `DungeonName`, `Dungeon<Field>`, `DungeonPlacements` |
| Dungeon affix | `Dungeons/Affixes` | `AffixId`, `AffixName`, its abilities' timings and effects |

Other generators write whole classes: each `<Name>GameCreature` (attributes, `Abilities`, `Passives`, `FoundIn`), the
tables of `settings.json` (`EffectCalculationPresets`, `DifficultyScaling`, `RunRewards`...), `GameDefensives`, `GameGearData` (gear
items), `GameHeroData` and `GameIcons`.

**Tuning values** are in the class's nested `Constants`:

- The name is the tuning key's segments in Pascal case. A first segment naming the record's own hero is dropped, and
  another hero's internal name is that hero's name (`Firemage` is `Ardeos`).
- A value by rank is a `double[]` named `<Key>ByRank`, read with `ForRank(...)`.
- A key with the value of a record's field is that field's constant alone (`AbilityCastTime`).
- An ability record with no duration and no period has those of the one effect of its name that grants it (`Rend`).
- A whole number is an `int`, any other a `double`.
- The value's property in the class's `Tuning`, the number an override sets, is an `int` for a count and a `double` for any
  other. The words of `CountNames` (`Core/Overrides`) decide by the value's name. A new kind of count adds its word there.

A hand-written member with a generated member's name is a `CODEX...` error: rename it, or read the generated value.

**IDs in combat logs** are game IDs plus an offset (`Domain/LogIds.cs`): effects + 1,000,000, talents + 2,000,000,
augmentations + 3,000,000. Glyphs have per-item IDs and match by name.

### Regenerating the game data

The build compiles the committed files and runs no generator. Run the scripts (in Git Bash on Windows) after a new
datamine, a generator change, or a new or renamed `partial` class, and commit `Generated/Codex/`:

```
tools/download-codex-export.sh
tools/regenerate-codex.sh
```

- A new class does not compile until the script writes its half. `CODEX...` diagnostics show in the script's build alone.
- A test has a game data value as a number, so a new export with another value fails it. The new number is part of the
  commit.
- `codex-export/` is git-ignored: download it in each worktree. CI regenerates from the export of the committed hash and
  fails on a difference.
- After a merge conflict in the folder, take either side, run the script and commit.

## 1. The hero class

```csharp
public sealed partial class Elarion : Hero
{
    public static readonly ResourceDef Focus = new("Focus", Max: HeroMaxResources, Initial: HeroResources);

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2, 0, 0, 0));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public override void Initialize()
    {
        AddResource(Focus);
        SpiritRefundResource = Focus;
        ClassDamageTuning = HeroBalancingDamageAura;
        Abilities.Add(new FocusedShot(this));
    }

    public override void ResetForIteration() => ResetCombatState();
}
```

- `TalentSlot.InRow(row, cost, a, b, c)` is one talent row, with the talent IDs of its columns. The tree lists every
  talent.
- `SpiritRefundResource` is the hero's spender resource. `ClassDamageTuning` is its class tuning aura, 1 for none.
- `Initialize` adds every ability.

`Hero` already has Spirit Refund, Spirit of Heroism, the global cooldown, cooldown recovery, haste, crit, expertise and
spirit.

`SimulationContext.Party` has the hero's `PartyMember` first, then the others. Health changes through `Health.Lose` and
`Health.Restore` alone. A member at 0 dies and loses its auras but those with `KeepsOnDeath`.
`PartyMember.BeforeDeath` can keep it alive. In a tank's or a healer's sim with incoming damage, `DeathPrevention` heals
the member and it keeps its auras. `PartyMember.Died` is then for a tank's missed defensives alone. Damage an ability of the hero's deals to a
member passes its `DeathCause` to `Health.Lose`, for the report.

## 2. Abilities

```csharp
public partial class FocusedShot : ElarionAbility
{
    public FocusedShot(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.AgilityCoefficient;
        CastTime = SimTime.FromSeconds(AbilityCastTime);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        Owner.GainResource(Elarion.Focus, Constants.FocusGain, ctx.CurrentTime);
        DealDamage(ctx, target);
    }
}
```

A version of another ability (`replaces`, `subcastOf` or `triggeredBy` in its record) has `[Ability(<id>)]` and a name of
its own. Its generated half derives from the base ability's class and has only the values that differ:

```csharp
[Ability(2308)]
public partial class StealthBackstab
{
    public new const string AbilityName = "Stealth Backstab";
}
```

| Need | Use |
|---|---|
| Cooldown, charges | `SetCooldown(seconds, charges, scalesWithHaste)` in the constructor, `TriggerCooldown(ctx)` when cast |
| Channel | `SetChannel(durationSeconds, tickPeriodSeconds)`, `OnChannelTick`, `OnChannelEnd` |
| Usable during the global cooldown | `IgnoresGcd = true` |
| Cast requirements | override `CanCast(ctx, explain, out CastRefusal refusal)`: `CastRefusalKind.Cooldown` for a wait, else `Requirement` |
| One hit | `DealDamage(ctx, target, ...)` |
| Hits on every enemy, with sqrt(T/N) falloff beyond T targets | `AoeTargetThreshold = T`, then `DealAoeDamage(ctx, ctx.ActiveEnemies)` |
| A party member as the target | `TargetKind = AbilityTargetKind.LivingMember` (or `Hero`, `DeadMember`, `Party`), then `CastTargetMember(ctx)` in `Execute` |
| One heal | `Heal(ctx, member, coefficient)`; with no crit and no spread, `HealHealthShare` or `HealAmount` |
| A heal over time | `BeginPeriodicHeal(ctx, member, coefficientPerTick, seconds, period)` |
| An absorb | `ctx.ApplyAbsorb(member, Owner, effectId, amount, seconds, consumptionScaler, this)` |
| Damage logged under an effect ID | `DamageLogId = LogIds.Effect(effectId)` |
| A hasted damage over time or pulse | `PeriodicEffect.BeginHasted(...)`, with `damageLogId` and, on one enemy, `target`: an exact replay needs both |
| A buff | `public static readonly AuraDef Buff = AuraDef.Effect(name, effectId, seconds, maxStacks, modifiers)`, then `Owner.Auras.Apply(Buff, ctx.CurrentTime)`. Pass an aura built at runtime to `hero.Register(aura)` |
| An aura's state | `Owner.Auras.GetStacks(Buff, now)`, `Get`, `HasAura`, `Remove`, `ConsumeStack`, `Extend` |
| A cooldown's state | `Owner.IsCooldownReady(ability, now)`, `GetCooldownRemains`, `ReduceCooldown` |
| A resource | `Owner.SpendResource(resource, amount, ctx)`, `Owner.GainResource(resource, amount, ctx.CurrentTime)` |
| A chance to proc | `ctx.Outcomes.RollProc(ProcKey, chance, ctx)` with a `public static readonly ProcKey ProcKey = ProcKey.Of("<name>")`. The proc's buff has `with { IsProc = true }` |
| Procs per minute | `new RealPpm(ProcKey, ppm).Roll(hero, ctx)` |
| Something later | `ctx.Schedule(SimTime.FromSeconds(seconds), c => ..., "label")` |

Action lists name abilities in snake case (`focused_shot`), resources by name and buffs as `buff.<name>.stack`.

## 3. Talents

A talent hooks its effect into the hero in `Bind`, and abilities never check for talents:

```csharp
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

| Hook | Fires when, or adds |
|---|---|
| `hero.OnCastStarted`, `hero.OnCastCompleted` | a cast starts / resolves |
| `hero.OnCastResolving` | a cast is about to resolve: add to it ("your next X critically strikes") |
| `hero.OnChannelTick`, `hero.OnChannelEnded` | a channel ticks / ends or is stopped |
| `ability.Hit`, `hero.OnDamageDealt` | a hit of that ability / any hit lands |
| `hero.OnHealingDone`, `member.HealingTaken` | a heal of the hero's restores health |
| `hero.OnAbsorbApplied`, `hero.OnAbsorbed` | an absorb goes on a member / takes damage |
| `hero.OnResourceGained`, `hero.OnResourceSpent`, `hero.OnResourceOverflow` | a resource changes |
| `hero.OnSpiritRefund`, `hero.SpiritOfHeroismStarted`, `hero.SpiritOfHeroismEnded` | the Spirit mechanics |
| `hero.GuaranteedSpiritRefunds` | effects that make the next Spirit Refund certain |
| `hero.AbilityDamageMultipliers`, `hero.TargetDamageMultipliers`, `hero.TargetCritChanceBonuses` | read on every hit |
| `ability.CritPowerMultiplier`, `ability.CritChanceBonus` | one ability's crits |
| `hero.CooldownRecoveryBonuses`, `hero.CooldownRecoveryCompounds` | sources of the Cooldown Recovery attribute; a fixed one is a `StatType.CooldownRecovery` aura modifier |
| `hero.CooldownAccelerations` | time rates on one ability's cooldown, outside that attribute |
| `hero.PassiveAuras` | always-on auras |
| `hero.SituationalAuras` | auras of what the engine does not simulate: up all fight in a sim, the log's in a replay |

Patterns, with their Rime examples:

- **A moment no hook covers:** give the ability an event or a list (`BurstingIce.Pulsed`, `GlacialBlast.CastHasteBonuses`).
- **A reaction to another ability's hits:** subscribe in `Connect()`, which runs once every ability exists.
- **A changed spell:** set a named property on the hero or ability from `Bind` (Icy Talons).
- **A replacement that counts as the original:** inherit from it (`TalonStrike : GlacialBlast`).
- **A free cast from a proc:** resolve it as a cast with itself as the source (`IceComet.FreeCast`).
- **Damage of the talent's own:** a private `Ability` subclass inside the talent (`CoalescingFrost`).

## 4. Gear and other content

Add the `partial` class to its folder in the table above, deriving from `Aspect`, `Sigil`, `ProtectiveEnchant`, `Glyph`,
`RelicPassive`, `Legendary` or `Weapon`, with its `Bind` (a weapon's `Equip`) and its ID and name overrides.

- **Gear rankings:** a new glyph, aspect, sigil, protective enchant, relic or weapon needs no step of its own. The
  rankings read `Catalog` and the generated most ranks and items.
- **Gems:** a gem colour is its `AllNodes` table in `Customization/Gems`.
- **Buffs from another player:** `FellowshipSim.Engine/Replay/PartyBuffs.cs`, by effect ID.
- **Percentage bonuses** to crit, haste, expertise or spirit go in `hero.Stats.Bonus*`, so they apply in replays too: logs
  only give ratings.
- **Damage the hero takes:** a passive aura (The Gryphon), or a handler bound in `hero.FightBegun`, so its cooldown starts
  ready in each fight: `PartyMember.HitReductions` (The Beetle), `PartyMember.BeforeDeath` (The Mountain).

### A new hero in the gear rankings

Add a row to `MeasuredFights.All` in `FellowshipSim.Engine/Ranking` for each measure the hero ranks by: DPS for a DPS
hero, HPS for a healer, EHRPS and DPS for a tank. The cards' expected time reads it, and `ExpectedFightsTests` fails
without it.

- The deviations are the standard deviation of one fight, in percent of the mean, in fights of 30, 60, 120, 180, 300 and
  600 seconds. Measure each in 2,000 fights of the hero's patch profile on one training dummy with
  `length_variance=0.2`.
- The fights a second are for 300-second fights. The expected time reads their ratio to the row of Rime (DPS), Helena
  (EHRPS) or Sylvie (HPS), so measure that hero beside the new one and scale to its row.

## 5. Checking against combat logs

| Table in `FellowshipSim.Engine/Replay` | What to add |
|---|---|
| `LogResources` | each resource the log reports: its type number, scale and tolerance |
| `ProcEvidence` | for each `ProcKey`: the aura or hit that proves the proc in the log |
| `ClassTuningHistory` | past class tuning values |
| `PartyBuffs` | buffs from other players |

1. Run the web app (`aspire run`), paste a log with your hero on **Log Replay** and click the player.
2. Fix the biggest differences first. A whole ability off by a constant factor is usually a missing talent, buff or
   multiplier. Scattered single hits are usually timing.
3. `dotnet test` replays every downloaded fight.

[Replay accuracy](REPLAY_ACCURACY.md) has the targets and the measure over many fights.
