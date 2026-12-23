# Replay accuracy

The engine reproduces each hero's damage in the combat logs of the patch it models (`GamePatch.Current`). This page
states the targets, the measure and the rules of evidence. Four stages make one hero more accurate, each in its own
context:

| Stage | Run by | Output |
| --- | --- | --- |
| 1. Spec | `/replay-accuracy <Hero>`: the worktrees, the fights, the baseline, then the `accuracy-spec-writer` agent | `docs/accuracy/<branch>.md` |
| 2. Implementation | the same session: teammates `simfell-engineer` (SimFell worktree) and `game-data-authority` (extractor worktree) | commits and a pull request |
| 3. Adversarial review | `/replay-accuracy-review <branch>` in a new session | `docs/accuracy/<branch>.review.md` |
| 4. Spec audit | `/replay-accuracy-audit <branch>` in a new session: the `spec-conformance-auditor` agent | `docs/accuracy/<branch>.audit.md` |

`<branch>` is `<hero>-accuracy-v<N>`, the name of both worktrees.

`/replay-fix <findings.json>` works the findings of one downloaded review on the current branch: one
`replay-finding-fixer` run per finding, each change kept when the measure shows a gain on its own finding.

## The measure

`HeroAccuracyTests` measures one hero over every fight of the current patch in `data/fights`:

```
ACCURACY_HERO=Rime ACCURACY_LABEL=baseline dotnet test tests/FellowshipSim.Tests -c Release --filter HeroAccuracyTests
```

Each player of the hero gets an exact replay (the log's dice) and a free-dice run (the engine's dice, 100 runs by
default). The result is in `data/accuracy/<Hero>/<label>.txt` and `.json`. A label other than `baseline` prints each
headline number next to the baseline's.

### Damage taken and healing

After the damage sections, the measure has five sections of the damage the hero takes and the healing, from the exact
replay (`HealthMeasure`). The review page has the same tables, and its findings JSON has the rows outside a target in
`health`.

The replay gives the hero each logged enemy hit through the engine's damage-taken formula, with the log's
`unmitigatedAmount` and outcome (`hitType`). Its terms are those of its damage effect (`IncomingHitTerms`): a logged
ability ID is its creature slot's direct hit, a tick its periodic hit, and an ID of an effect + 1,000,000 that effect. The
effect's calculation preset sets each target term by its flag: Armor, Avoidance, the incoming damage multipliers, each of
the school pair's two terms, and the area multiplier. The school is the effect's tag, `EffectType.Physical` tested before
`EffectType.Magic`, so a magic hit of a physical preset (High Tide) takes neither pair. An ID of no creature hit takes the
ability's FellowshipLogs type (1024 is Magic), and the auto attack's preset for an ability with a miss, a dodge or a parry
in the fight. A heal of
another player's on the hero restores the log's `amount + overheal`. An absorb of another player's on the hero takes the
log's part of each hit, before the hero's own absorbs take theirs. A hit's `absorbed` events are those of its attacker and
ability within 50 ms whose sum fits the hit's `absorbed` A (A − n ≤ sum ≤ A for n truncated parts), the largest such sum
and then the nearest such set, else nearest first while their sum stays within the hit's `absorbed`: a hit's events straddle a
millisecond. Each absorb's deduction crit in a hit is the log's where the hit's pools settle it (`AbsorbCritReading`):
the player's pool before the hit (`absorb_before`, the latest reading) less the pool after it is Σ part × scaler × crit
factor over the hit's absorbs, and an absorb whose factor every fitting assignment shares has that crit. An absorb left
open rolls. The hero's heals and absorbs are the engine's, with a
heal's crit from the log. The hero's gem reactions to its hits and health come from the log (`Hero.FollowsLog`): the
auras of Might of the Minotaur and Tranquil Resolve, the heals of Reaper's Reprieve, Unyielding Vitality and Rogue's
Resurgence, and the absorbs of Sentinel's Bastion (`FollowedGemEffects`). Helena's Toughness takes the log's share before
each hit, the higher of the hit's reading and the reading before it (`LogResources`, `AtHitsTaken`): the share sets the
tier of the hit's reduction. Another player's aura on the hero is its `PartyBuffs` entry's, at the log's events of it.
An entry with `LoggedAs` follows another effect's events: Bluey's Gambit has no log event and follows Fluttercall: Protect
from a Sylvie with the talent (`GiverTalentId`, the script's players' talents). Another player's aura whose first event on
the hero is its removal was up as the fight began: the hero has it from the start, and the max health of the combatantinfo
leaves out its Stamina part (Natural Selection, Stamina × 1.25, removed at its Sylvie's death: `NaturalSelectionLogTests`).
A hit on the hero from a player (Aeona's Stagger ticks, Xavian's Aura of Solace transfers, the hero's own abilities in a
dungeon that turns them on it) is the log's damage after mitigation: the log's parts of other casters' absorbs come off it,
the hero's absorbs take their part of the rest, and health loses what is left. A hit of the hero's own member effects is
the hero's (`Hero.MemberEffectLogIds`). Resonating Soul has no log events, and is a
factor of each hit at the replayed health. The other players are party members with the log's health.

| Section | A row | Columns |
| --- | --- | --- |
| `damage taken` | an enemy ability (damage ID) | hits; compared (the hits whose log has `unmitigated = amount + mitigated + absorbed`) and sum broken; the log's and the engine's `mitigated`, `absorbed` and amount over the compared hits, the log's amount with its `overkill`; share; calibration (engine over log); hits within 2% |
| `outcomes` | Hits, Misses, Dodges, Parries, Blocks, Crits | the log's count; the exact replay's expected count (the sum of each hit's chance); the free dice's expected count (the mean over the runs) |
| `healing` | a heal ID of the hero's | the log's and the engine's heals; pairs; the log's and the engine's `amount + overheal` over the pairs; share; calibration (engine over log); the log's and the engine's crits; pairs with the log's heal inside the engine's spread; the log's and the engine's `amount` and `overheal` over every heal |
| `absorbs` | an absorb ID, the hero's (`hero`) or another caster's on the hero (`other`) | the log's and the engine's applications; the log's applied amount and the engine's at the log's `applybuff`s (within 0.1 s; a `refreshbuff` logs no amount); calibration (engine over log, the hero's rows); the log's and the engine's absorbed amount |
| `health` | one line | the readings (the log's health at each hit and heal of another's), the corrections and their share of the hits taken, the mean of the engine's health share less the log's and of its absolute value, the mean of the engine's max health over the log's |

A health reading is the log's health against the engine's health before or after the event, whichever is nearer.
More than 5% of the log's max health apart, the replay sets the engine's health to the log's: a correction. At a heal
the log's health is its `hitPoints`. At a hit it is `hitPoints` + `amount` + `overkill` − H: the log writer
(0x145296FB0) takes `amount` off the health before the hit, and the health loses H alone. With no pool left, `amount` has
the absorbed part in it, and H is `amount` less the absorbs' parts. A hook's part (Stagger, Aura of Solace's transfer) is
outside `amount`, the hero's own as much as another caster's: Aeona's Stagger of her own hits is 0.300 of H before it on
652 hits with Stagger alone and 787 with absorbs (`AeonaOwnStaggerLogTests`). The hero's next event with no hit or heal on it, within 0.5 s of a hit with no pool left
and an `absorbed` part, reads this health and not `hitPoints` (all downloaded fights of the six tanks and healers:
absorbs 2,399 against 40, hooks 2,832 against 145, both 659 against 7; 572, 744 and 138 read neither).
Under Epoch Break's pause (1002613) on the hero the health holds, and a hit's log health is `hitPoints` + `amount`
(`EpochBreakPauseLogTests`). The Dune's Grace and The Wolf's Guile, which come with the hero's defensive ability, are on
the hero at the log's events of them (`ProtectiveEnchantAuraLogTests`).
The hero's max health is the combatantinfo's `health`. It has the MaxHealth modifiers of the auras up as the fight begins
in it (Patient Soul's × 1.05), so the replay takes them out of it.

`tools/fetch-fights.cs` downloads the fights:

```
dotnet run tools/fetch-fights.cs -- --hero Rime --count 15
```

It reads the hero's ranking lists in the latest zone from rank 1 down, one encounter after another. A run counts when it
started on or after the patch's release day, its report has the patch's log format, and its fight has a player of the
hero. Its last lines give the fights found against the count asked for, and the candidates skipped by reason.

## The findings document

A review's page has a **Findings JSON** button. The file has the review's findings for an agent, from
`ReplayFindingsDocument`, and it is the input of `/replay-fix`.

| Field | Contents |
| --- | --- |
| `schema` | the format's version (`ReplayFindingsDocument.Schema`) |
| `hero`, `patch` | the hero and the patch of the engine that wrote the document |
| `thresholds` | the tests' values, from `ReplayFindings` and `ReplayOptions` |
| `totals` | the fight's damage, hits, steps, forced casts and issues, findings per group, and `impact`: the sum over findings off target |
| `unmodeled` | `abilities`, `customizations`, `externalAuras` and `untrackedLogAuras`: step 1 of the order of work |
| `fight` | `review`, the fight, the player, and `files`: repository paths of each file of the fight |
| `findings[]` | one per `IssueEntity`, in the order of work, each group by `impact` |

A finding has:

| Field | Contents |
| --- | --- |
| `key` | `IssueEntity.KeyText`, the same in every review and every run: `DamageId:1001242`, `Resource:Mana`, `Aura:1001395`, `Ability:<name>`, `Proc:<key>` |
| `rank`, `group`, `kind`, `id`, `name` | the place in the order of work and the entity. `id` is `ability_id` in `hits.csv` |
| `impact` | the damage at stake as a fraction of the log's damage; absent for a resource, aura, ability or proc |
| `issues`, `issueKinds` | the count, and the count of each kind of issue |
| `damage` | a damage ID's numbers, and in `gates` the tests that placed it in its group |
| `drift` | a resource's or aura's `net` and `gross` log minus engine, `cancelling`, and `afterAbilities` |
| `proc` | `rolls`, `expectedProcs`, `procs` |
| `splits` | conditions dividing the ratio: the condition, then hits and mean ratio on each side |
| `examples` | the first, median and worst issue of each kind, with the step's ability; each kind's first has `state`, the engine's state |
| `sampleHits` | a damage ID's median and worst normal and crit hits, first engine-only and first missing hit, each with `state` |

A finding in `WithinTargets` has its numbers alone.

## Targets

| Measure | Target |
| --- | --- |
| Exact replay damage / log, each fight | 99% to 101% |
| Free dice mean / log, all fights | 98% to 102% |
| Mean log percentile in free dice | 30% to 70% |
| Calibration (mean log/engine), normal and crit, each damage ID over 1% of the log's damage | 0.98 to 1.02 |
| Log hits matched | 98% or more |
| Engine-only hits, each damage ID over 1% of the log's damage | 2% of its log hits or fewer |
| Damage taken calibration, each enemy ability with 1% of the log's amount or more | 0.98 to 1.02 |
| Healing calibration, each heal ID with 1% of the log's `amount + overheal` or more | 0.98 to 1.02 |
| Absorb calibration, each absorb ID of the hero's with 1% of the log's applied amount or more | 0.98 to 1.02 |
| Health corrections | under 2% of the hero's hits taken |

The free-dice percentile is the share of the engine's runs below the log's damage. A model with the game's mechanics
puts the log near the middle of its runs. A percentile near 0% or 100% means the engine is low or high on average, or
its spread is too narrow.

Free dice takes the fight's positions from the log, as it takes the casts. A multi-target hit strikes the enemies of the
log's group of its damage ID that an exact replay pairs it with (`HitLedger.ClaimGroup`), as an exact replay strikes
them. A hit with no such group, and a hit that picks its own target, reaches the enemies the log shows the player
hitting between the latest cast and the next. A hit lands nowhere where an exact replay's would: an ID of
`ReplayOptions.UnmatchedHitsMissIds` with no log hit of its own on its target, and a hit at an enemy that dies in the
log within `ReplayOptions.DefaultTravelSeconds` with no log hit of its ID on it. Free dice lands a hit at its release,
with no travel.

## The order of work

1. **Unmodeled content.** Every name in `unmodeled abilities` and `unmodeled customizations` is damage the engine has
   no model of. Each one is built from its game data first.
2. **Calibration.** A damage ID whose normal and crit ratios agree and sit off 1.000 has a missing or wrong multiplier:
   a coefficient, a talent, a buff, a party buff (`PartyBuffs`), class tuning (`ClassTuningHistory`) or target falloff.
   A crit ratio off on its own is crit power.
3. **Hit counts.** Missing and engine-only hits of one damage ID are a timing, proc or targeting model: tick period,
   haste on the period, partial ticks, travel time, proc chance or internal cooldown, target cap.
4. **Resources and auras.** A resource or aura drifting from the log changes later casts and procs. Its first
   occurrence in a fight is the place to read.

Each step ranks damage IDs by `log damage x |1 - ratio|`, largest first.

A tank's or a healer's sections follow the same order, after the damage's: the abilities and customizations with an effect
on damage taken or healing, then the calibration of the `damage taken`, `healing` and `absorbs` rows, then the `outcomes`
counts, then the `health` corrections. A row's calibration agrees with its hits when its mitigated and absorbed parts are
the log's; a gap in mitigated is a reduction (an aura, Armor, a school's term), and a gap in absorbed is an absorb.

## Evidence

Combat logs are inexact:

- A timestamp is the server frame's, about 33ms, and events of one frame are logged up to a few milliseconds apart.
- Events of one frame are in no fixed order: a cast, its hit, its aura and its resource change appear in any order.
- An event is missing from a log at times: an aura removal at a fight's end or on death, a resource update, a hit on an
  enemy the logger never saw arrive.
- Resource values are snapshots and round in the log.
- A hit's amount is after the enemy's damage taken modifiers. An enemy debuff from another player changes it.

`ReplayOptions` holds each tolerance the replay applies. A tolerance changes only with log evidence for the
new value, in the commit message of the change.

A mechanic is established by:

1. **Game data first.** The datamine export (`entities.jsonl` in `Fellowship_Data_Extractor/output/export-<build>/`),
   then the cooked assets and Blueprint bytecode the extractor dumps, then the shipping binary by static disassembly.
   The game data gives the mechanic. A log confirms it.
2. **A pattern in the logs.** A mechanic read from logs holds in at least two fights and over every occurrence in them.
   One event is an example, never a proof.
3. **A source for every value.** Every constant, multiplier, period, chance and cap in the engine has a source: a
   game data record, an asset property, a Blueprint function, a binary address, or a log pattern with its fights. A
   hero mechanic's source is in the hero's `NOTES.md`, and that of an engine or replay decision is in the commit
   message of its change.
   A difference with no such source stays in the measure as a difference. It has a line in the hero's `NOTES.md` under
   "Not yet explained", with its numbers and every source checked. The engine has no constant chosen to make a number
   match: Abilities whose log damage is 1.4 times the engine's keep their engine damage until a source gives the
   1.4.

## Where a change belongs

| Finding | Place |
| --- | --- |
| A game value or mechanic | the hero's classes in `FellowshipSim.Core/Heroes/<Hero>`, with the value's source in the hero's `NOTES.md` |
| A replay tolerance or an engine decision, with its evidence | `ReplayOptions` or the engine, with the evidence in the commit message |
| How the log shows a resource, proc, party buff or past tuning | `FellowshipSim.Engine/Replay` (`LogResources`, `ProcEvidence`, `PartyBuffs`, `ClassTuningHistory`) |
| How the replay pairs log events with engine events, and compares them | `FellowshipSim.Engine/Replay` (`ReplayDriver`, `LogOutcomeSource`, `ReplayVerifier`, `ReplayOptions`) |
| What the logs showed, with the fights | `Heroes/<Hero>/NOTES.md` |
| A value the datamine export lacks | a reader in `Fellowship_Data_Extractor`, and the export re-run |

Core has no knowledge of logs. A change in `FellowshipSim.Engine/Replay` applies to every hero, so `dotnet test`
replays every downloaded fight before it is committed.
