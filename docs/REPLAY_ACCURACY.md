# Replay accuracy

The engine reproduces each hero's damage in the combat logs of the patch it models (`GamePatch.Current`). Four stages make
one hero more accurate, each in its own context:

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

```
dotnet run tools/fetch-fights.cs -- --hero Rime --count 15
ACCURACY_HERO=Rime ACCURACY_LABEL=baseline dotnet test tests/FellowshipSim.Tests -c Release --filter HeroAccuracyTests
```

Each player of the hero in `data/fights` gets an exact replay (the log's dice) and a free-dice run (the engine's dice, 100
runs by default). The result is in `data/accuracy/<Hero>/<label>.txt` and `.json`. A label other than `baseline` prints
each headline number next to the baseline's.

Free dice takes the fight's casts and positions from the log.

### Damage taken and healing

The exact replay also gives the hero each logged enemy hit through the damage-taken formula, with the log's
`unmitigatedAmount` and outcome. The hit's terms are its damage effect's (`IncomingHitTerms`). Other players' heals,
absorbs and hits on the hero are the log's. The hero's own heals and absorbs are the engine's, with the log's crits, and
its gem reactions follow the log (`Hero.FollowsLog`).

| Section | A row | Compared |
| --- | --- | --- |
| `damage taken` | an enemy ability | mitigated, absorbed and amount, over the hits whose log has `unmitigated = amount + mitigated + absorbed` |
| `outcomes` | hits, misses, dodges, parries, blocks, crits | the log's count, the sum of each hit's chance, the free dice's mean |
| `healing` | a heal ID of the hero's | `amount + overheal` over the pairs, crits |
| `absorbs` | an absorb ID, the hero's or another caster's | applied and absorbed amounts |
| `health` | one line | the readings, corrections and mean health difference |

Calibration in these sections is engine over log. A health reading more than 5% of max health from the engine's sets the
engine's health to the log's: a correction. After a hit, the log's `hitPoints` is the health before it less `amount`, and
with no pool left `amount` has the absorbed part in it (`HealthMeasure`).

## The findings document

The **Findings JSON** button of a review writes its findings for an agent (`ReplayFindingsDocument`), the input of
`/replay-fix`.

| Field | Contents |
| --- | --- |
| `schema`, `hero`, `patch` | the format's version, the hero, and the patch of the engine |
| `thresholds` | the tests' values, from `ReplayFindings` and `ReplayOptions` |
| `totals` | the fight's counts, findings per group, and `impact`: the sum over findings off target |
| `unmodeled` | `abilities`, `customizations`, `externalAuras`, `untrackedLogAuras`: step 1 of the order of work |
| `health` | the damage taken, healing and absorb rows outside a target |
| `fight` | `review`, the fight, the player, and `files`: repository paths of each file of the fight |
| `findings[]` | one per `IssueEntity`, in the order of work, each group by `impact` |

A finding has:

| Field | Contents |
| --- | --- |
| `key` | `IssueEntity.KeyText`, the same in every run: `DamageId:1001242`, `Resource:Mana`, `Aura:1001395`, `Ability:<name>`, `Proc:<key>` |
| `rank`, `group`, `kind`, `id`, `name` | the place in the order of work and the entity. `id` is `ability_id` in `hits.csv` |
| `impact` | the damage at stake as a fraction of the log's damage; absent for a resource, aura, ability or proc |
| `issues`, `issueKinds` | the count, and the count of each kind |
| `damage` | a damage ID's numbers, and in `gates` the tests that placed it in its group |
| `drift` | a resource's or aura's `net` and `gross` log minus engine, `cancelling`, and `afterAbilities` |
| `proc` | `rolls`, `expectedProcs`, `procs` |
| `splits` | conditions dividing the ratio, with hits and mean ratio on each side |
| `examples` | the first, median and worst issue of each kind; each kind's first has `state`, the engine's state |
| `sampleHits` | median and worst normal and crit hits, first engine-only and first missing hit, each with `state` |

A finding in `WithinTargets` has its numbers alone.

## Targets

| Measure | Target |
| --- | --- |
| Exact replay damage / log, each fight | 99% to 101% |
| Free dice mean / log, all fights | 98% to 102% |
| Mean log percentile in free dice (the share of runs below the log) | 30% to 70% |
| Calibration (mean log/engine), normal and crit, each damage ID over 1% of the log's damage | 0.98 to 1.02 |
| Log hits matched | 98% or more |
| Engine-only hits, each damage ID over 1% of the log's damage | 2% of its log hits or fewer |
| Damage taken calibration, each enemy ability with 1% of the log's amount or more | 0.98 to 1.02 |
| Healing calibration, each heal ID with 1% of the log's `amount + overheal` or more | 0.98 to 1.02 |
| Absorb calibration, each absorb ID of the hero's with 1% of the log's applied amount or more | 0.98 to 1.02 |
| Health corrections | under 2% of the hero's hits taken |

## The order of work

1. **Unmodeled content.** Build each name in `unmodeled abilities` and `unmodeled customizations` from its game data
   first.
2. **Calibration.** A damage ID whose normal and crit ratios agree and sit off 1.000 has a missing or wrong multiplier:
   a coefficient, a talent, a buff, a party buff (`PartyBuffs`), class tuning (`ClassTuningHistory`) or target falloff.
   A crit ratio off on its own is crit power.
3. **Hit counts.** Missing and engine-only hits of one damage ID are a timing, proc or targeting model: tick period,
   haste on the period, partial ticks, travel time, proc chance or internal cooldown, target cap.
4. **Resources and auras.** A drift changes later casts and procs. Read its first occurrence in a fight.

Each step ranks damage IDs by `log damage x |1 - ratio|`, largest first.

A tank's or a healer's sections follow after the damage's, in the same order: unmodeled content, the calibration of
`damage taken`, `healing` and `absorbs`, the `outcomes`, then the `health` corrections. A gap in mitigated is a reduction (an
aura, Armor, a school's term), and a gap in absorbed is an absorb.

## Evidence

Combat logs are inexact:

- A timestamp is the server frame's, about 33ms, and events of one frame are logged up to a few milliseconds apart, in no
  fixed order.
- An event is missing at times: an aura removal at a fight's end or on death, a resource update, a hit on an enemy the
  logger never saw arrive.
- Resource values are snapshots and round in the log.
- A hit's amount is after the enemy's damage taken modifiers. An enemy debuff from another player changes it.

`ReplayOptions` holds each tolerance the replay applies. A tolerance changes only with log evidence for the new value, in
the commit message of the change.

A mechanic is established by:

1. **Game data first.** The datamine export (`entities.jsonl` in `Fellowship_Data_Extractor/output/export-<build>/`),
   then the cooked assets and Blueprint bytecode the extractor dumps, then the shipping binary by static disassembly.
   A log confirms the mechanic.
2. **A pattern in the logs.** A mechanic read from logs holds in at least two fights and over every occurrence in them.
   One event is an example, never a proof.
3. **A source for every value.** Every constant, multiplier, period, chance and cap has a source: a game data record, an
   asset property, a Blueprint function, a binary address, or a log pattern with its fights.

A difference with no such source stays a difference: a line in the hero's `NOTES.md` under "Not yet explained", with its
numbers and every source checked. The engine has no constant chosen to make a number match.

## Where a change belongs

| Finding | Place |
| --- | --- |
| A game value or mechanic | the hero's classes in `FellowshipSim.Core/Heroes/<Hero>`, with its source and fights in the hero's `NOTES.md` |
| A replay tolerance or an engine decision | `ReplayOptions` or the engine, with the evidence in the commit message |
| How the log shows a resource, proc, party buff or past tuning | `FellowshipSim.Engine/Replay` (`LogResources`, `ProcEvidence`, `PartyBuffs`, `ClassTuningHistory`) |
| How the replay pairs log events with engine events, and compares them | `FellowshipSim.Engine/Replay` (`ReplayDriver`, `LogOutcomeSource`, `ReplayVerifier`, `ReplayOptions`) |
| A value the datamine export lacks | a reader in `Fellowship_Data_Extractor`, and the export re-run |

Core has no knowledge of logs. A change in `FellowshipSim.Engine/Replay` applies to every hero, so `dotnet test` replays
every downloaded fight before it is committed.
