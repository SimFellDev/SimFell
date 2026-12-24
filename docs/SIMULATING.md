# Sim a profile

A profile is a `.simc` file: the hero, stats, talents, aspects, sigils, protective enchant, glyphs, gems, gear, the sim's
settings and the `actions` lines of its [action list](ACTION_LISTS.md). Keep profiles in `data/profiles/<Hero>/`. Every
option of the **Sim** page is a line of this text, and a sim's job is the text alone.

- **Order.** Lines are in any order, and the last line of a setting wins. A `dungeon=` line starts a dungeon that
  replaces the one before.
- **Stats.** `primary_stat`, `stamina`, `armor`, `crit_rating`, `haste_rating`, `expertise_rating` and `spirit_rating`.
- **Gear.** A gear line (`head=<item>,id=<item id>,tempers=<count>`) sets Stamina, the main stat and the four ratings to
  the sum of the gear read so far. Armor is the sum of the items' armor and Stoic's Teachings, times The Oak's multiplier.
  A stat line after the gear sets that stat alone, and a stat line before it gives way to the gear.

## Settings

| Line | Value |
| --- | --- |
| `iterations` | the fights (1000); with `target_error`, the most fights (1,000,000) |
| `target_error` | ends the sim once the 95% margin of error of the mean DPS is below this percent of the mean, checked from 100 fights on. A tank's sim with incoming damage reads EHRPS |
| `threads`, `seed` | the threads, and the first fight's seed; fight i has seed + i |
| `duration`, `targets`, `boss` | training dummies: seconds (300), count (1), and whether they are bosses (`true`) |
| `length_variance` | the variance of the fight's length, a fraction (0) |
| `health_follows_time`, `starting_spirit` | whether a dummy's health falls with the fight's time (`true`), and the hero's Spirit Points at the start (0) |
| `reaction_delays` | a player's reaction time before the cast after a channel (`true`) |
| `proc_reaction` | seconds until the action list sees a proc's gain (0.3) |
| `incoming_damage` | a tank's or a healer's incoming damage (`true`); a DPS hero has none |
| `deaths` | `false` stops health at 1 (`true`) |
| `enemy_difficulty` | the Eternal level of a training fight's hits (38) |
| `party_composition`, `party_member` | [The party](#the-party) |
| `incoming_hit`, `damage_scale`, `damage_spread`, `damage_interval_spread` | [The damage pattern](#the-damage-pattern) |

A dungeon fight has a [dungeon's lines](#dungeon-text) in place of `duration` and `targets`.

## The party

A party is 4 heroes, and the simulated hero alone casts. With no `party_member` line the other three are the standard
heroes of their roles: Helena, Vigour, Elarion and Mara.

A `party_member=<name>` line starts a member's block, up to the next one. A profile has three blocks or none, of any
roles, and the hero's own lines go above the first.

```
party_member=Gwen
role=tank
hero=Helena
primary_stat=1450
stamina=1200

party_member=Tom
role=healer
```

| Key | Value | Default |
| --- | --- | --- |
| `role` | `tank`, `healer` or `dps` | the role of the member's hero, else `dps` |
| `hero` | a hero's name | Helena, Vigour or Elarion, by role |
| the stat lines above | the member's totals, as its character sheet shows them | the simulated hero's |
| `damage_taken` | a tank's share of each hit it takes: `<physical auto attack>/<physical>/<magic>` | its hero's (`TankMemberShares`) |
| `sustain` | the share of each hit left after the heals and absorbs of every player but the simulated hero | its hero's; 1 for a healer |

`party_composition=<tanks>/<healers>/<dps>` has the roles of the 3 other members. `default` is one tank, one healer and
two DPS heroes with the simulated hero in one place. Every other composition scales enemy health and damage, the heroes'
damage and the healing they take by the game's rows (`PartyComposition`).

In a healer's sim every member takes the hits naming it:

- **A tank member** takes each hit's raw amount times its `damage_taken` share and its `sustain`.
- **Every other member** takes the damage-taken formula with its own Armor and its hero's record. A DPS member's hit is
  also times its hero's mitigation and its `sustain` (`DpsMemberDamageTaken`).
- **Deaths.** A member at 0 health dies. A pull after downtime starts with every member alive at full health. After a
  wipe, every member is alive again 8 seconds later.

## The damage pattern

A tank's or a healer's fight with incoming damage has generic enemy hits on the party, one `incoming_hit` line for each
kind:

```
incoming_hit=auto_attack,target=tank,school=physical,preset=EnemyPhysicalAutoAttack,amount=285.3,interval=1.391,phase=boss,spread=2,interval_sigma=1.51
incoming_hit=volley,target=random,count=2,school=physical,preset=EnemyPhysicalArea,amount=200,interval=20,burst=3,burst_gap=1
incoming_hit=dot,target=not_tank,school=physical,preset=EnemyPhysicalOT,amount=67.2,interval=45.042,period=1.2,duration=5
```

| Key | Value | Default |
| --- | --- | --- |
| the name | the kind's row in the result | needed |
| `target` | `tank`, `all`, `random` (`count` living members) or `not_tank` (`count` living members of another role) | needed |
| `count` | the members of a `random` or `not_tank` cast | 1 |
| `school` | `physical` or `magic` | needed |
| `preset` | a row of the game's `EffectCalculationPresets` | needed |
| `amount` | the unmitigated base amount, before the difficulty's damage scale and `damage_scale` | needed |
| `interval`, `first` | the mean seconds between events, and the seconds to the first | needed, one interval |
| `burst`, `burst_gap` | the casts of an event and the seconds between them | 1, 0 |
| `period`, `duration` | a damage over time: `amount` every `period` seconds for `duration` seconds | none |
| `phase` | `any`, `boss` or `trash` | `any` |
| `spread`, `interval_spread` | s is a uniform roll from 1 − s / 2 to 1 + s / 2, from 0 to 2 | `damage_spread`, `damage_interval_spread` (0.2 each) |
| `interval_sigma` | the log-normal sigma of the intervals, from 0 to 3, in place of `interval_spread`: clusters of casts with the same mean gap | none |
| `auto_attack` | `true` divides each interval by the enemy's attack speed | `false` |

A training fight is a boss phase. A dungeon fight is a boss phase while a boss is in combat and a trash phase while other
enemies are, and a kind's time runs in its own phase alone. In a tank's sim the hero alone takes damage.
`incoming_hit=none` is a pattern with no hit. An `incoming_hit` line in a DPS hero's sim is a problem of its line.

### The default list

A profile with incoming damage and no `incoming_hit` line has the lines of `DamagePatternDefaults`, measured from logged
fights with `tools/measure-damage-pattern.cs`. Their names, for conditions on `incoming_hit.<name>.in`:

- Boss: `boss_auto_attack_tank`, `boss_auto_attack_not_tank`, `boss_tank_buster_physical`, `boss_tank_buster_magic`,
  `boss_physical_hit_tank`, `boss_physical_hit_not_tank`, `boss_spell_tank`, `boss_spell_not_tank`, `boss_aoe`,
  `boss_dot_tank`, `boss_dot_all`, `boss_dot_not_tank`
- Trash: `trash_auto_attack_tank`, `trash_auto_attack_not_tank`, `trash_physical_hit_tank`,
  `trash_physical_hit_random_2`, `trash_physical_hit_not_tank`, `trash_spell_tank`, `trash_aoe`, `trash_dot_all`

The **Damage pattern** card shows their values. **Edit the list** copies them into the profile.

### Import a logged fight

The **Import** button of the **Damage pattern** card, or `--import-fight` on the command line, takes a fight's dungeon,
party and pattern into the profile. The character, action list and spread settings stay. The import needs a whole-fight
file (`<report>_fight<N>.raw.json`, every party member's events) for a tank or a healer.

`PatternReader` makes the lines from the enemies' hits on the party. A line's name is its phase, kind and target:
`dot`, `auto_attack`, `aoe` (three members or more), `tank_buster` (the tank alone, a base amount of 1000 or more), else
`physical_hit` or `spell`. Each line keeps the log's damage and casts a second. A line under 1% of its phase's damage is
merged into another.

## Fights

- **Training dummies** (the default): `targets` dummies for `duration` seconds.
- **Dungeon**: the pulls of a dungeon in turn, up to its time limit. Each enemy's health falls from full to none over its
  pull's duration, whatever the hero does. Between pulls is downtime, with no enemies and no actions. DPS is over the
  whole length, downtime included.

A logged fight imports as a dungeon from the **Dungeon** card, by its FellowshipLogs link. Its pulls are the dungeon's
packs of creature placements, its difficulty the fight's Eternal level, and its affixes those the engine models. An
enemy of no creature in the game data is left out and named in the dungeon's comment.

### Dungeon text

```
# Cithrel's Fall, two trash pulls before the first boss.
dungeon=Default
difficulty=10
time_limit=1800
affixes=anomalous_orbs,storm_shield
# Imps and their captain.
pull.1=/duration=40
pull.1+=/count=5,name=Imp,spirit_points=3,hit_points=7857
# Big Cast is interruptible.
pull.1+=/count=1,name="Ogre Captain",spirit_points=10,priority=1,hit_points=11546,interrupt_ability="Big Cast",cooldown=20,cast_time=2.5
pull.2=/count=4,name=Ghoul,hit_points=5000,dies=30
pull.2+=/count=2,name=Ghoul,hit_points=5000,first_seen=12.5
pull.2+=/duration=45,downtime=20
pull.3=/count=3,name=Bat,spirit_points=2,hit_points=3374
pull.3+=/duration=30,chain_with=2
pull.last_boss=/duration=90,final=1,downtime=30,pull_with=wisps,offset_pct=50
pull.last_boss+=/boss.1,name="Ancient Koros"
pull.wisps=/count=2,name=Wisp,hit_points=15145,duration=20
```

`pull.X=/` starts pull X and `pull.X+=/` adds a line to it. A line is an enemy group (`count=`), a boss (`boss.N`; several
make a council) or the pull's options. A `#` comment belongs to the group or pull line under it. Above `dungeon=`, or
where no such line follows, it belongs to the dungeon or the last pull.

| Dungeon line | Value |
| --- | --- |
| `difficulty` | the Eternal level, 1 to 50 (40): the scale of creature health and damage |
| `time_limit` | the longest fight, in seconds |
| `affixes` | the run's affixes, separated by commas |

| Group value | Meaning |
| --- | --- |
| `count`, `name`, `creature` | the enemies, their name (in quotes with a comma) and creature ID |
| `spirit_points`, `hit_points` | each enemy's, before the difficulty scale; by default those of the creature of that name |
| `priority=1` | a priority target |
| `interrupt_ability`, `cooldown`, `cast_time` | an interruptible cast; the first is one cooldown after the enemy arrives (cast time 2.5 s) |
| `first_seen`, `dies` | seconds after the pull's start the enemies enter combat (0) and die (the pull's `duration`) |

| Pull option | Meaning |
| --- | --- |
| `duration` | seconds from the pull's start to its enemies' deaths; every pull has one |
| `downtime` | seconds before the pull, after the one before it ends |
| `chain_with=X` | the pull starts as pull X ends |
| `pull_with=X` | pull X joins this pull at its start, or at `offset_ms`, `offset_pct` (average health %), `after_deaths` or `after_deaths_total` (a number or a percent) |
| `final=1` | the pull's boss is the final boss |

### Affixes

The **Dungeon** card has a tile for each affix with its game description. The engine models these five; the others change
no enemy or member:

- `anomalous_orbs`: orbs with an interruptible cast, which take 4 times the damage while not casting and give the hero gem power
  at their death. Enemy lines named `Anomalous Orb` replace the default waves.
- `storm_shield`: the hero has Storm Shield, then Storm's Fury with 20% crit chance.
- `beguilers_presence`: illusions in some trash combats. Their casts lower the party's defenses and crit chance, and an
  illusion's death gives the party Clear Minded.
- `storm_surge`: storms give each member Static Charge, which hits enemies. Lightning strikes hurt a tank or healer with incoming damage.
- `ultimatum`: 10% more cooldown reduction for the hero.

### Fight values in action lists

| Value | Meaning |
|---|---|
| `dungeon_event.adds.exists`, `.count` | enemies in combat that are not bosses |
| `dungeon_event.boss.exists`, `.count`, `.final` | bosses in combat, and whether one is the final boss |
| `dungeon_event.adds.in`, `dungeon_event.boss.in` | estimated seconds until the next such pull; 10000 when none follows |
| `dungeon_event.fight.remains` | estimated seconds until the fight ends |
| `active_enemies` | the enemies in combat |
| `target.is_boss`, `target.is_priority`, `target.casting` | 1 or 0; `casting` is an interruptible cast |
| `target.time_to_die`, `target.cast.remains` | estimated seconds |
| `target.targets_hero` | 1 in a tank's sim with incoming damage |

`raid_event.<x>` and `fight_remains` are read as `dungeon_event.<x>` and `dungeon_event.fight.remains`.

## Results

The **Results** button lists your queued and running jobs, two at once, then the saved sims and replays. **Save as
HTML** saves a result as one file. **Advanced** has the sim's profile, and **Load** puts it in the Sim page.

- **DTPS**: Normal (health lost to hits and to the hero's own staggered damage) and Absorbed (taken by absorbs and hit
  reductions). Blocked or Staggered is apart from it.
- **Mitigated %**: the mitigated amount over the mitigated amount and DTPS. Avoided hits and enemy damage debuffs count
  in a tank's mitigation by kind.
- **HPS**: effective heals and the damage absorbs took. The overheal share is overhealing over HPS and overhealing.
  Healing of a member who takes no damage is shown apart.
- **Self-sustain share**: the hero's heals and absorbs on itself over its damage taken and absorbed.
- **Active %**: the share of the fight inside gaps of 10 seconds or less between hits on the hero.
- **Party DPS** and the hero's share of it, in a dungeon: against the health the enemies lost.

### External healing required

EHRPS is the external healing a tank needs a second, as FellowshipLogs has it: Normal damage and the damage other
players' absorbs took, less the tank's own effective heals. Lower is better. It exists in a tank's sim with incoming
damage, where no party member heals the tank:

- **Lethal hits.** A hit that would kill the tank leaves it at a random 30% to 70% of its health. That heal is external
  healing.
- **Boss mechanics.** A boss mechanic is a `phase=boss`, `target=tank` kind with no period and a preset with no dodge: the
  two default tank busters and `boss_spell_tank`. The tank is healed to full before each one, and that heal is external
  healing.
- **Lethal tank busters.** A boss mechanic with a lethal hit is counted by ability and healed as above.
- **Missed defensives.** A lethal tank buster is a death when a defensive of the tank's was ready, off, and enough to
  survive the hit. The tank returns at full health and the fight goes on. `deaths=false` heals this hit as any other.

## Sim from the command line

```
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Rime/PROFILE.simc --iterations 10000 --threads 8
```

`simfell` writes the result to stdout and its progress to stderr. Each setting option is a line added at the end of the
profile. A profile with no sim settings has 100 iterations here. `simfell --help` describes every option:

- Settings: `--iterations`, `--target-error`, `--duration`, `--targets`, `--dungeon <name|file>`, `--seed`, `--threads`,
  `--reactions <on|off>`, `--proc-reaction <ms>`
- Logged fight: `--import-fight <file>` with `--player <id|name>`
- Output: `--format <text|json|html>`, `--output <file>`, and `--print-profile`, which writes the profile and runs no sim

The exit code is 0 for a finished run, 1 for a profile, fight or file the engine refuses, 2 for a usage error and 130 for
Ctrl+C.

To edit the pattern of a logged fight, save the imported profile first:

```
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Xavian/PROFILE.simc --import-fight data/fights/REPORT_fightN.raw.json --player NAME --print-profile > imported.simc
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile imported.simc --iterations 100
```

### Two or more profiles

Each `--profile` option is one more profile, simmed in turn with the same options into one result with a row for each.
A profile with no `actions` line has its hero's built-in `Default` action list. `--format html` is a page with DPS, HPS
and DTPS charts, and each bar opens that profile's sim report.

### Profiles and reports of a patch

`profiles/<patch>/<patch>_<hero>.simc` is each hero's profile for a patch: the character's lines alone, with an item in
each gear slot and no stat line.
`tools/write-reports.sh <patch>` sims the folder on the `Default` dungeon into `reports/<patch>.html` and
`reports/<patch>.json`. The Reports workflow publishes them at https://simfelldev.github.io/SimFell/reports/.
