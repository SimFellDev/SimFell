# Enemy accuracy

A dungeon's enemies in a sim cast their abilities at the party as the same enemies do in the combat logs. This page
has the measure, its targets and the rules of evidence. The measure compares the enemies ability by ability: the
casts, the members each cast hits, the hit sizes and the party's damage taken.

## The measure

`EnemyAccuracyTests` measures one dungeon over its whole-fight files in `data/fights`
(`<report>_fight<N>.raw.json`, from `tools/fetch-fights.cs --party`):

```
ACCURACY_DUNGEON="Cithrel's Fall" ACCURACY_LABEL=baseline dotnet test tests/FellowshipSim.Tests -c Release --filter EnemyAccuracyTests
```

- A file is the dungeon's when its `dungeonstart` event has the dungeon's name. A file whose `dungeonstart` level has
  no level in `DifficultyScaling` (level 82 in four files) is named in the file's head and left out, and so is a fight
  with no tank or a tank of a hero with no class in the engine.
- Each fight's dungeon is `DungeonReader.FromFight` of `WholeFight.ToDungeonFight`, and its party is
  `PartyReader.FromFight`. The hero is the fight's tank, with its `combatantinfo` build and its hero's default action
  list. The sim has `incoming_damage=true` and `deaths=false`, so every cast has its logged members to pick, and the
  measure is of the enemies alone.
- `ACCURACY_ITERATIONS` sets the sim fights of each file (default 200) and `ACCURACY_THREADS` their threads (default 8,
  at most 8). The fights run one after another.
- The file is `data/accuracy/enemies/<Dungeon>/<label>.txt`. With no `ACCURACY_DUNGEON`, or with no fight of the
  dungeon, the test passes and writes nothing.
- `ACCURACY_HERO_ROLE=healer` has the fight's healer as the hero, with its build and its hero's default action list, and
  writes `<label>.healer.txt`. Each fight is simmed twice. The file has the measure's report of the healer-hero sims,
  then each fight's tank-hero sim (T) beside its healer-hero sim (H): for each ability with 1% of either sim's
  unmitigated damage on a role, its casts a minute, members a cast, median hit and unmitigated damage a second on the
  tank, the healer and the DPS heroes with H / T, a `*` on an H / T outside 5%, and the three largest gaps on each role.

### The rows

For each creature, a row for each ability, the log beside the sim:

| Column | Value |
| --- | --- |
| Casts a minute | casts over the creature's minutes in combat, instances summed |
| First cast | median seconds from an instance's first event to the ability's first cast, with the 10th and 90th percentile |
| Interval | median, 10th and 90th percentile of the seconds between an instance's casts |
| Stopped | the share of casts with a cast time begun and stopped, the DPS heroes' share of those, and their median seconds into the cast |
| Members a cast | mean members of the casts that hit a member: a cast that hits none counts on neither side |
| Role shares | the shares of hits on the tank, the healer and the DPS heroes |
| Hit | median unmitigated amount of the hits that are not periodic, and of the periodic hits |
| Difficulty term | the log's median hit over the sim's raw hit in each fight, with its difficulty and the tank's hero, and the hit term with its least and most over the fights |
| Damage share | the ability's share of the party's unmitigated damage taken |

A median and a percentile are by nearest rank: the value at index ⌊n × p⌋ of the sorted values.

Then, for the dungeon:

- the party's unmitigated damage taken a second by role, the log beside the sim;
- the tank's unmitigated damage taken a second by class: an auto attack slot's hits, the other physical hits, and the
  magic hits;
- the damage with no creature of the sim: the abilities of sources with no group in the dungeon text (the Environment
  and the affixes' sources), and the abilities of no slot of their creature;
- the rows outside a target, worst damage share first: the order of work.

### The log's side

- An enemy is an NPC actor's instance, and its creature is the actor's `gameID`. A member is a player of `FightParty`,
  with its hero record's role. A player with no `combatantinfo` (the hero `Unknown` in four files) is no member, and its
  hits are left out.
- An instance's first event is its first damage event with a member, dealt or taken, or its first `begincast` or
  `cast` at a member. Its time in combat runs from there to its `death`, or to its last damage event with a member.
- A cast is a `cast` event of an instance in combat with no `fake` flag. A `begincast` completes with the instance's
  next `cast` of the ability. An `interrupt` naming the ability in `extraAbilityGameID` stops it, by the role of its
  player, and so does the instance's next `begincast`. A cast in progress at the instance's death counts neither way.
- A hit is a `damage` event of an NPC on a member. Its row is the creature's slot whose ability ID is the hit's log ID,
  or whose hit's effect has it as its log ID (effect ID + 1,000,000: Sanguine Claws' ticks are 1003047). A log ID of no
  slot is a row of its own.
- The hit size is the `unmitigatedAmount` of the hits of hit type 1 (Hit), periodic with `tick`. A hit with no
  `unmitigatedAmount` (a miss, a dodge or a parry) counts its row's median hit of the fight in the unmitigated damage,
  so the damage is the enemies' whatever the members avoid.
- A cast's hits are an instance's hits of the ability that are not periodic, within 100 ms of the first of them.

### The sim's side

`EnemySimRecorder` listens to each fight's enemies through the heroes it is attached to. It draws no roll, so a sim is
the same with and without it, and only the measure attaches it.

- An enemy's first event is its entry into combat, and its time in combat runs to its death or the fight's end.
- A cast is a slot's cast at its end (`EnemyTarget.SlotCastDone`), at the time of the log's `cast` event. A cast with a
  cast time is begun at `EnemyTarget.SlotCast`, and it is stopped when the enemy's cast ends before its time: by the
  hero's interrupt, or else by the party's DPS heroes (`EnemyAbilityTuning.StopShare`).
- A cast's members are the members its target rule picked (`EnemyTarget.SlotCast`). Each completed cast of a slot with
  a damaging hit that picked a member counts its members, as the log's hit groups do.
- A hit is each `EnemyTarget.SlotHit`: each damaging hit of a cast on each living member its rule picked, at the cast's
  end or at each tick of its channel, whether the member takes damage or not. Its unmitigated amount is the raw amount
  (`EnemyActions.RawAmount`), before the spread roll. A periodic hit's application is one sample of the hit size, and
  its duration over its period is the count of its ticks in the hits and the damage.
- A file's samples (first casts, intervals, stop seconds and hits) are their sorted values at every
  (iterations / 20)th place, so each file's samples weigh by their count.

## Targets

| Measure | Target |
| --- | --- |
| Casts a minute, each ability with 1% of the dungeon's unmitigated damage or more | within 10% of the log's |
| Hit, each such ability | its hit term within 5% of 1: the median of the fights' difficulty terms, each fight weighed by its log hits of the row (the pooled medians with no fight of direct hits on both sides) |
| Each role share, each such ability | within 10 points of the log's |
| Members a cast, each such ability | within 0.3 of the log's |
| The party's unmitigated damage taken a second, each role | within 10% of the log's |

A row outside a target has a `*` and a line in the order of work, with the targets it misses. The share is the log's.

## The order of work

1. **No creature and no slot.** A source with no group in the dungeon text, and an ability of no slot of its creature,
   is damage the sim has no model of.
2. **Casts a minute, first cast and interval.** A slot's timers, its priority and the abilities holding it.
3. **Members a cast and role shares.** The slot's target rule, an area ability's hit share.
4. **Hit and difficulty term.** The hit's coefficient, attribute, preset and damage scale. A term off 1 at every
   difficulty is the hit's value; a term that moves with the difficulty is the difficulty's scale.
5. **Stopped.** The share of the casts the party's DPS heroes stop.

Each step takes the rows by damage share, largest first.

## Evidence

The combat logs are inexact in the ways `docs/REPLAY_ACCURACY.md` lists under Evidence. For the enemies:

- A cast's hits on several members land over a few server frames: the measure takes a source's hits within 100 ms as
  one cast's.
- A hit size at one difficulty differs by the tank's hero: Cithrel's Attack is 95.6k with Meiko and 104.4k with Helena
  at difficulty 44 (Hzc78X3TFPvMVnhb fight 3 has Meiko). The difficulty term has the tank's hero beside it.
- Ground and aura damage has no cast (Wild Bloom's Thorns, 5,109 hits in 1cAfr4DvZKzMqV76 fight 10).
- An auto attack waits out each other ability to its end: the ability's graph blocks `AbilityType.AutoAttack` while it is
  active. Where the auto attack was ready, its next cast after the ability's cast event is at the ability's end delay at
  the 10th percentile (Shatterstrike 1.50 s, Razor Trap 1.34 s), and the median is later by the enemy's turn and move
  back to its target. The end delay is the check of a graph's value, never its source.
- A master data ability's `type` is a string (`"type":"1"` for a physical ability). An ability with no slot is physical or
  magic by it.

A value is established by:

1. **Game data first.** A creature's slots, timers, target rules and hits are game data (`<Name>GameCreature`). A game
   data value has its record.
2. **A pattern in the logs.** A constant from the logs holds in at least two fights, named in its comment, over every
   occurrence in them.
3. **A source for every value.** A difference with no source stays in the measure as a difference.

## Where a change belongs

| Finding | Place |
| --- | --- |
| A wrong value in the export | a reader in `Fellowship_Data_Extractor`, and the export re-run |
| A rule the slots lack | a `CreatureScript` (WP18) |
| A hit share or a stop share | `EnemyAbilityTuning` constants, with their fights named |
| An ability's end delay (a graph's `WaitDelayCR` or `Delay` before `K2_EndAbility`) | an `EnemyAbilityTuning` end delay with its graph's offsets, or a `CreatureScript`'s `EndDelaySeconds` where it changes in the fight |
| A rule of every creature | the enemy actions themselves (`Engine/EnemyActions`) |
