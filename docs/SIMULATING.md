# Sim a profile

A profile is a `.simc` file: the hero, stats, talents, traits, blessings, gear and its `actions` lines, which are the
action list. Keep profiles in `data/profiles/<Hero>/`.

A sim's profile also has the sim settings: `iterations`, `target_error`, `threads`, `seed`, `duration` and `targets` (training
dummies), `length_variance` (a fraction), `health_follows_time`, `boss`, `starting_spirit`,
`reaction_delays`, `proc_reaction` (seconds), `deaths` (`true` by default; `false` stops a party member's health at
1), `incoming_damage` (`false` by default; for a hero with role tank or healer, and a problem with a DPS hero), and
`enemy` and `enemy_difficulty` ([Enemy actions](#enemy-actions)), `external_healing_interval` (seconds,
[External healing required](#external-healing-required)), and the damage pattern's settings
([The damage pattern](#the-damage-pattern)).
`target_error` is SimulationCraft's: the sim ends once the margin of
error of the mean DPS at 95% confidence is below that percent of the mean, checked from 100 fights on, and `iterations`
is the most fights (1,000,000 without an `iterations` line). In a tank's sim with `incoming_damage=true` it reads
external healing required in place of DPS. A dungeon fight has a dungeon's lines in place of `duration` and `targets`. The lines are in any
order. The last line of a setting is the setting, and a `dungeon=` line starts a dungeon that replaces the one before. Each
`party_member=` line adds a member to the party ([The party](#the-party)).
Every option of the **Sim** page is a line of this text, and a sim's job is the text alone.

The **Sim** page loads a profile file or pasted text, sets iterations and the fight, and starts the sim.
The sim's page (a tab in the desktop app) shows its progress, then its result: mean, minimum and maximum DPS, the
standard deviation, the margin of error, the fights by DPS, and DPS for each ability. **Save as HTML** saves the result as an HTML file. **Advanced**, at the
end, has the sim's profile. **Load** puts its build, action list and settings in the Sim page, as a compare run's
**Load** does.

## The party

A `party_member=<name>` line adds a member of the hero's party, with the keys of a dungeon's enemy group line after the
name:

```
party_member=Gwen,role=tank,hero=Helena,stamina=1200,armor=900
party_member=Tom,role=healer
party_member=Ada,hero=Ardeos
```

| Key | Value | Default |
| --- | --- | --- |
| `role` | `tank`, `healer` or `dps` | the role of the member's hero; `dps` for a member with no `hero` either |
| `hero` | the name of a hero record | the role's default hero: Helena (tank), Vigour (healer), Elarion (DPS) |
| `stamina` | the member's Stamina, 0 or more | the simulated hero's Stamina |
| `armor` | the member's Armor, 0 or more | the simulated hero's Armor |
| `damage_taken` | a tank member's shares of the enemies' hits, `<physical auto attack>/<physical>/<magic>`, each 0 or more | the shares of the member's hero (`TankMemberShares`) |
| `weapon` | a tank member's weapon, by the name of a `.simc` profile's `weapon` line (`darkfrost_arms`) | none |

The lines name every member other than the hero, of any roles and any count from 0 to 4: two tanks and no healer, or four
DPS heroes. A name with a comma is quoted. The lines are a third family beside the settings and the dungeon's lines, in
any order among them, and every hero's profile reads and writes them. `party_member=none` is a party of the hero alone.

With `incoming_damage=true` and no `party_member` line, the party is the game's standard one: a tank (Helena), a healer
(Vigour) and two DPS heroes (Elarion and Mara), with the simulated hero in the place of its role.

`damage_taken` and `weapon` are keys of a member with role `tank` alone; on another member each is a problem of its line.

### The party in a healer's sim

In a sim of a hero with role healer, every member has health and takes the hits of the enemies' casts naming it, and
the hero alone casts. A member's auras are the hero's on it: a damage reduction, a periodic heal, an absorb.

- **A tank member** takes each hit as its raw amount times its `damage_taken` share of the hit's class, with no armor,
  dodge, parry, block or crit; the hero's auras and absorbs on it act on the rest. A hit's class is its preset's: a
  magic hit, a physical auto attack (a preset with a dodge roll), or another physical hit. The first living tank member
  is the threat target of every enemy.
- **A tank member's effects on the enemies** (`TankMemberEffects`, measured over the tank players of the whole-fight
  files) act while it lives. With Al'zerac's Shackle as its `weapon`, each enemy with no crowd control immunity has
  AttackSpeed × (1 − 0.4 × the hero's share of the enemies' time under the tank's Slow): Helena 0.5397, Meiko 0.5910,
  Xavian 0.5827. A Meiko member scales every enemy hit by 1 − 0.1 × 0.8615, the share of the enemies' hits under
  Enfeebled. The member interrupts its hero's share of the enemies' interruptible casts and channels, at its median
  seconds into the cast: Helena 0.1908 at 1.17 s, Meiko 0.1948 at 1.23 s, Xavian 0.1923 at 1.20 s, and no interrupt within
  its hero's interrupt cooldown (12 s) of the one before.
- **A living Helena member's auras** scale every other member's hit, the hero's among them: × (1 − 0.175 × 0.3751) for
  Martial Command's party buff (0.825 on 0.3751 of the other players' damage in her fights), and a magic hit × (1 − 0.2 ×
  0.0563) besides for Grand Melee's friendly aura (`TankMemberEffects`).
- **Every other member**, the hero among them, takes each hit through the damage-taken formula with its own Armor and its
  hero's record. A DPS member of a `party_member` line takes its hero's share of the formula's amount
  (`DpsMemberDamageTaken`): the logs' damage before the absorbs over the formula's, outside every aura the sim gives a
  member from its own source, times 1 − the player's own heals and absorbs share. Ardeos 0.570, Elarion 0.635, Gunde 0.577,
  Mara 0.630, Rime 0.592, Tariq 0.634. A training dummy's damage pattern takes neither of these two terms.
- **Storm Shield** (affix 25) shields every member with no tank shares, the hero among them, for its 8 s countdown.
- **Shares.** `TankMemberShares` has each tank hero's three shares, measured over the hero's whole-fight files by
  `tools/measure-tank-shares.cs`: (`amount` + the amount other players' absorbs took − its own heals' `amount` − its
  absorb restores) / `unmitigatedAmount`, by the class of each hit's ability. A hit's absorb restore is
  min(`absorbed`, `amount`): the log's health falls by the hit's `amount` at its damage event and rises by that much at
  the next event with no heal event. A miss, dodge or parry has no `unmitigatedAmount`, and counts the mean of its
  ability's landed hits on the tank in its file. The own heals and restores divide over the classes by each class's part of
  `amount` + the other players' absorbs.
- **Deaths.** A member at 0 health dies. A pull after downtime starts with every member alive at full health; a pull
  chained to the one before it starts with each member's health and deaths at that pull's end. The hero's Revive
  revives a dead member in combat. With every member dead the enemies cast nothing, the pull's times go on, and every
  member is alive at full health `PartyRevival.Seconds` (8) later; a revived hero keeps 0.75 of its Spirit Points.

A dungeon import from a whole-fight file writes the dungeon's text and one `party_member` line for each other player of
the fight, with the player's name, role and hero, the Stamina at which the hero's record gives the health of its
`combatantinfo` event, and that event's Armor (`Engine/Replay/PartyReader`). The event's own Stamina is the gear's alone,
without the base Stamina, the gem power overcap and Blood of the Undying.

## Enemy actions

With `incoming_damage=true`, each enemy with a creature casts the abilities of its creature's ability slots at the
party's members, and each hit goes through the member's damage-taken formula. With `false`, no enemy acts on a member.

- **Training dummies.** `enemy=<creature>` makes each training dummy that creature: a creature ID, or a name one creature
  has (`enemy=128`, `enemy=Barbarous Lasher`). `enemy_difficulty=<n>` is the game's difficulty number of its hits, 47
  (Eternal 27) unless given. `enemy=pattern` is a tank's [damage pattern](#the-damage-pattern). With no `enemy` line,
  each dummy of a tank's fight is the Tanking Dummy (creature 4): each of the hero's hits
  on it that is no damage over time has a Dummy Slap back on the hero, a physical hit of half the hit's amount, at every
  difficulty.
- **Dungeon enemies.** A group's creature is its `creature=<id>` key, or with no key the one creature of its `name`. A
  name two creatures have (Ice Shardling, Spiderling, Chicken and others) gives no creature without the key. A dungeon
  enemy's hits have the dungeon's `difficulty`. A group's `interrupt_ability` cast is the group's cast with
  `incoming_damage=false` alone.
- **Slots.** An enemy entering combat starts the initial cooldown of each timer slot of its default combat phase that
  its difficulty unlocks. With no cast in progress, it casts its ready slot of the highest priority. A slot's cooldown
  starts at its cast's end; after it the enemy's other slots, its auto attack aside, wait out the slot's padding. An
  auto attack waits for a cast and its channel to end.
- **Interrupts.** The hero's interrupt stops a cast of an ability with an interruptible cast or channel (`target.casting`
  is 1). The slot casts again its interrupt cooldown later, or 4 seconds later with none.
- **Targets.** Each ability's target rule picks among the party's members: the threat target, a random member other than
  it, random members, members in melee or at range, members by health, a member of a role, or every living member. The
  threat target is the first living tank (the hero in a tank's sim), or a random living member held until it dies;
  a taunt holds the enemy on the hero for 6 seconds. A cast at a member that takes no damage has its cast time and no
  hit: in a tank's sim the hero alone takes hits.
- **Hits.** A hit's raw amount is its coefficient × the creature's attribute × the difficulty's damage scale × the
  enemy's damage scales, with its spread. A periodic hit ticks for its duration with its stacks, a channel hits at each
  tick, an effect with an attribute modifier is an aura on the member, and a stun stops the hero's casts.

## The damage pattern

A training fight with `incoming_damage=true` has a damage pattern, with no enemy casting, for a hero of role healer with
no `enemy=<creature>` line, and for a hero of role tank with the line `enemy=pattern`. Three kinds of hit repeat for the
fight's length, each kind's first hit one interval after the fight's start. A kind with an amount of 0 has no hit. Each
hit is a row of the result's damage taken by its kind's name, with the first training dummy as its creature.

A healer's kinds are shares of the hit member's max health. Each is a magic hit of no preset flag: the hero's damage
reduction auras and absorbs on the member act on it, and the member's Armor and avoidance do not.

| Setting | Hit | Default |
| --- | --- | --- |
| `tank_hit`, `tank_hit_interval` | the first living member of role tank | 0.08430 each 1.670 s |
| `party_pulse`, `party_pulse_interval` | every living member at once | 0.16616 each 7.729 s |
| `member_hit`, `member_hit_interval` | one random living member of another role | 0.25253 each 7.563 s |

A tank's kinds are base amounts on the hero, each times the damage scale of `enemy_difficulty` (175.45 at 47). Each goes
through the hero's damage-taken formula: armor, dodge, parry, block, damage taken modifiers and absorbs. An aura of the
hero's on the first training dummy with the outgoing damage attribute scales the hit, and the pattern is the same at
every count of training dummies.

| Setting | Hit | Default |
| --- | --- | --- |
| `auto_attack`, `auto_attack_interval` | physical, preset `EnemyPhysicalAutoAttack` | 174.360 each 0.888 s |
| `physical_hit`, `physical_hit_interval` | physical, preset `EnemyPhysicalArea` | 341.026 each 9.624 s |
| `magic_hit`, `magic_hit_interval` | magic, preset `EnemyMagicalArea` | 116.892 each 2.569 s |

`damage_spread` (0.2) is each hit's spread and `damage_interval_spread` (0.2) each interval's: a uniform roll from 0.9
to 1.1 of the value at 0.2. `damage_scale` (1) multiplies the three amounts. A pattern setting in a dungeon fight is a
problem, and so is a healer's setting in a sim of another role, and a tank's setting in a sim of another role or with no
`enemy=pattern` line.

The defaults are from the boss seconds of the 52 whole-fight files of 11 dungeons (`tools/measure-damage-pattern.cs`).
An amount is the median of its hits. A hit's share is its health loss, its `amount` less the part shields took of it, plus the part other players' absorbs took, over the member's max health. `tank_hit_interval` is the median seconds between the tank's hits of 0.05 of its
max health or more, and `tank_hit` the tank's net damage a second times it. Each other interval is its amount over the
logs' amount a second of its kind, so a default pattern has the logs' damage a second.

## Fights

The **Modes** tab has two kinds of fight:

- **Training dummies** (the default): a number of training dummies for the whole duration. **The dummies are bosses**
  sets whether boss-only effects (Ruby's Blessing of the Conqueror) count.
- **Dungeon**: the pulls of a dungeon in turn, up to the dungeon's time limit. Each enemy's health falls from full to
  none over its pull's duration, whatever the hero does, and the enemy dies at the duration's end. A hero who does
  nothing still ends each pull at its duration. Between pulls is downtime, with no enemies and no actions. The fight's
  DPS is over its whole length, downtime included. The result adds the DPS to bosses, the party DPS (the health the
  enemies lost each second, also a line of the DPS chart) and the hero's share of the group's damage: the hero's damage
  to each enemy, up to its health, over the party's. The Dungeon card starts with the built-in `Default` dungeon: Cithrel's Fall's
  creatures in four trash pulls and two bosses, Cithrel the final boss.

**Proc reaction (ms)** in the **Fight settings** card is the time a proc's gain takes to reach the action list: 300 ms by
default, as SimulationCraft's player `reaction_mean`. Until it passes, `buff.<proc>` reads the proc as it was before the gain:
down for a new proc, the stacks before a new stack, and the time left before a refresh. 0 shows each gain at once. The
command line's `--proc-reaction <ms>` is the same setting.

The **Dungeon** card has a comment, the time limit, the difficulty and the pulls. Each pull has a
comment and a name in its head, and opens to its name, its start (after downtime, or chained to another pull's end), its
duration, the final boss, another pull it takes in with that pull's trigger, and its enemy groups. A group has a
comment, a count (trash), a name, Spirit Points, hit points, priority, and an interrupt ability with its cooldown and cast
time. Empty Spirit Points and hit points are the game data values of the creature with the group's name. A new pull's name is the lowest whole number no pull has. Renaming a pull renames it in every `chain_with` and
`pull_with`. **Save** writes `data/dungeons/<name>.simc` in the desktop app and `data/visitors/<visitor id>/dungeons/` in
the web app.

The Dungeon card's toolbar has **Revert**, **Save**, **Duplicate**, **Import**, **Export** and **Delete**. **Import** takes a
FellowshipLogs fight link, a `.simc` file (the upload icon) or pasted dungeon text. A fight link's import reads the
fight's enemy deaths and one player's damage events, dealt and taken: the fight's tank's, or with no tank, a damage
dealer's (`Engine/Replay/DungeonReader`):

- The difficulty is the Eternal level of the fight's `difficultyLevel` (50 is Eternal 30).
- The enemies are the enemies that player hit or was hit by, and the enemies dying without either. Each enemy's
  `creature` is its game ID, and its name, hit points, Spirit Points and boss rank are its creature's in the game data; an enemy of no creature is left out and named
  in the dungeon's comment.
- The pulls are the dungeon's packs: its creature placements in the Codex's data export, a patrol's placements together
  and every other placement with those within 1,200 units of it. Each enemy is in the pack of the nearest placement of its
  creature to its first contact, or of a pack met in the 30 seconds before. An enemy with neither is a spawn, a pull of
  its own with the spawns of its creature met within 3 seconds of it.
- A pull's duration runs from its first contact to its last death. Its downtime is the time since the pulls before it
  ended; a pull starting before that end joins the pull before it through `pull_with` at its log offset.
- Each enemy is in combat from its own first contact (`first_seen`) to its own death (`dies`), or from its pull's start
  when it dies without contact. A pull's enemies of one creature within 2 seconds of each other in both are one line with
  the mean of each, and each boss has a line.
- The affixes are the affixes of the fight's `dungeonstart` event that the engine models. Each Anomalous Orb line has
  `priority=1`.

**Export** shows the dungeon as text, with **Copy** and **Download**:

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

A `#` line is a comment. A comment above a `pull.X+=/` enemy group line belongs to that group, a comment above any other
pull line or after the last pull belongs to the pull, and any other comment belongs to the dungeon. A pull whose first
group has a comment starts with its options line, or with an empty `pull.X=/` line.

`difficulty` is an Eternal level, 0 for Base. Each difficulty multiplies creature health and damage by the game's scale
for it: 1.31 at Base, 58.26 at Eternal 10 and 351.49 at Eternal 32 for health.

`affixes` names the run's dungeon affixes, separated by commas. A text without it has none. The dungeon editor has a
checkbox for each.

- `anomalous_orbs` (Anomalous Orbs): each enemy line named `Anomalous Orb` is an orb. A text with no such line has three
  orbs 128 to 148 seconds into the run, then every 128 to 148 seconds of combat, each in combat for 13 seconds. An orb is a priority target
  (`target.is_priority`) with 0 Spirit Points. It casts Detonate (`target.casting`) from entering combat. The party stops
  each cast after 2.15 seconds, and the orb casts again 9 seconds later, or 12 seconds after an interrupt of the hero's.
  An orb takes 4 times the damage while it is not casting. Its death gives the hero a stack of Anomalous Residue: 480
  power of the orb's gem colour for 60 seconds, 3 stacks of a colour at most.
- `storm_shield` (Storm Shield): every 59 to 72 seconds of the run, the hero has Storm Shield for 8 seconds, then
  Storm's Fury for 20 seconds: 20% crit chance.
- With `incoming_damage=true`, `storm_shield` deals 1728 times the difficulty's damage scale, divided among the living
  members, to each member at the charge's end. `anomalous_orbs` deals 2000 times the scale to each member as a Detonate
  cast completes. `meteor_rain` (Meteor Rain) every 40 to 55 seconds sends a meteor at each member, which lands on it with
  a chance of 4% for 650 times the scale. `binding_ice` (Binding Ice) every 35 to 50 seconds erupts 5 seconds later on each
  member for 180 times the scale. `blood_shards` (Blood Shards) deals 0.7% of a dying enemy's maximum health to each member
  (no difficulty scale).
- With `incoming_damage=true`, `challenge` (Challenge) gives each enemy that is no boss 1.1 times the health and 1.1 times the
  damage, `ultimatum` gives each boss 1.1 times the health and 1.05 times the damage, and `stone_skin` (Stone Skin) gives each
  enemy that is no boss 1.3 times the health. A party of four or more members also scales every enemy's health by its tanks
  (1.2, 1, 0.9, 0.75, 0.65 for 0 to 4) and its damage by its DPS heroes (1.25, 1.1, 1, 0.85, 0.65 for 0 to 4); the standard
  party has both at 1.
- `vayrs_legacy`, `ashas_regret`, `empowered_minions`, `shadow_lords_trial`, `ghorn_the_avalanche` and
  `eira_the_white_witch` change no enemy or member of a dungeon's text.

A wave of orbs or a charge due in a boss fight comes 12.4 seconds later, and a boss's end drops it for a new wait.

`pull.X=/` starts pull X and `pull.X+=/` adds a line to it. A pull name has letters, digits and `_`. A line is an enemy
group (`count=`), a boss (`boss.N`; several make a council) or the pull's options. Group values: `count`, `name` (in
quotes when it has a comma), `creature` (the creature's ID; an import writes each enemy's), `spirit_points` (each enemy's), `priority=1`, `hit_points` (the creature's health, before
the difficulty scale), `interrupt_ability`, `cooldown` and `cast_time` (2.5 s unless given; the first cast is one
cooldown after the enemy arrives), `first_seen` and `dies`. A group without `spirit_points` or `hit_points` takes the
value of the game data's creature of its name, so `name="Ancient Koros"` alone is the boss with its game data health and
Spirit Points.

A group's enemies enter combat `first_seen` seconds after their pull starts (0 unless given) and die `dies` seconds after
it starts (the pull's `duration` unless given). Each enemy's health falls from full to none between the two. `dies` is
more than `first_seen` and at most the pull's `duration`. In the example, pull 2's first four Ghouls die 30 s into the
pull, and two more enter combat at 12.5 s and die at the pull's 45 s. While a pull has no enemy in combat and one still to
enter, the fight is as in downtime: the hero takes no action. `active_enemies` counts the enemies in combat.

Pull options:

- `duration`: seconds from the pull's start to its enemies' deaths. Every pull has one.
- `downtime`: seconds before the pull starts, after the pull before it ends.
- `chain_with=X`: the pull starts as pull X ends, with no downtime.
- `pull_with=X`: pull X's enemies join this pull, at its start or at one trigger: `offset_ms` after the start,
  `offset_pct` (the pull's average health %), `after_deaths` (the pull's own enemies dead) or `after_deaths_total` (all
  enemies of the combined pull dead). A death count is a number or a percent (`50%`).
- `final=1`: the pull's boss is the final boss.

Pulls run in the order of their `pull.X=/` lines. A pull taken in by another runs with it, and a chained pull runs as the
pull it names ends. The fight's length variance varies each `duration`, `first_seen` and `dies`.

Action lists read the fight with these values:

| Value | What it reads |
|---|---|
| `dungeon_event.adds.exists` | 1 while a dungeon enemy that is not a boss is in combat |
| `dungeon_event.adds.count` | the enemies in combat that are not bosses |
| `dungeon_event.adds.in` | seconds until the next pull with enemies that are not bosses, an estimate; 10000 when none follows |
| `dungeon_event.boss.exists` | 1 while a boss is in combat, or with training dummies that are bosses |
| `dungeon_event.boss.count` | the bosses in combat (3 in a council of three) |
| `dungeon_event.boss.final` | 1 while the final boss is in combat |
| `dungeon_event.boss.in` | seconds until the next pull with a boss, an estimate; 10000 when none follows |
| `dungeon_event.fight.remains` | seconds until the fight ends, an estimate in a dungeon |
| `target.is_boss` | 1 when the target is a boss |
| `target.is_priority` | 1 when the target is a priority target |
| `target.time_to_die` | seconds until the target dies, from its health loss so far, its group's `dies` or pull duration, or the training dummy fight's end |
| `target.casting` | 1 when the target is casting an interruptible ability |
| `target.cast.remains` | seconds until the target's cast ends; 0 when it is not casting |
| `target.targets_hero` | 1 when the target's threat target is the hero |

Rime's Brain Freeze and Gunde's Jawbreaker interrupt a casting target. An uninterrupted cast has no effect.

A boss that is not the final boss is `dungeon_event.boss.exists&!dungeon_event.boss.final`. A list with
`raid_event.<x>` reads it as `dungeon_event.<x>`, and `fight_remains` as `dungeon_event.fight.remains`; the editor
shows and saves the new names.

## Damage taken, healing and deaths

A sim in which enemies hit the hero, or the hero heals or gives an absorb, has these in its result beside DPS. A sim
with none of them has each of them null.

- **Damage taken.** DTPS (`MeanDtps`) is the hero's damage taken amount a second, after mitigation and absorbs, and
  `MeanUnmitigatedDtps` the amount before them. A killing hit counts whole. `DamageTaken` has a row for each enemy
  ability and its creature: hits a fight, unmitigated, mitigated, blocked, absorbed and amount, the misses, dodges,
  parries, blocks and crits, and the ability's share of the amount. Hits count every hit, the avoided ones among them,
  and unmitigated is amount + mitigated + absorbed.
- **Healing.** HPS (`MeanHps`) is the hero's healing amount and the amount its absorbs took, a second. `MeanRawHps` adds
  the overhealing and counts each absorb's whole amount. `OverhealShare` is overhealing over healing with overhealing.
  `Healing` has a row for each ability: casts, heals, crits, amount and overhealing, on the hero and on the other
  members, and the ability's absorbs, their amount applied and the amount they took.
- **Deaths.** `Deaths` has the hero's deaths a fight, the share of fights with one, the mean time of the first, the
  seconds dead a fight (to a revive or the fight's end), and the deaths by the enemy ability whose hit killed the hero.
  `PartyDeaths` has each other member's deaths a fight, and the share of fights with every member dead at one time.
- **Health.** `HealthTimeline` has the hero's health share at the start of each second: the mean and the 10th percentile
  over the run's first 100 fights.
- **The party.** A sim in which other members take hits has `PartyDamageTaken`, a row for each enemy ability over every
  member and a row for each member, and `MeanPartyDtps`, the amount every member takes a second, the hero's among it.
- **The typical fight** has its hits on the hero (`HitsTaken`), its heals and absorbs (`Heals`) and its deaths
  (`DeathEvents`) in order, beside its casts and hits.

Each value a second is the total over the fights' seconds. The command line's text summary has the DTPS, HPS, overheal
and deaths lines, and the DTPS of each enemy ability, for a result with them.

### External healing required

A sim of a hero with role tank and `incoming_damage=true` has one number for the healing the hero needs from outside
itself: external healing required a second. Lower is better.

- **The rule.** The hero's health drops by each hit's amount, after its mitigation and absorbs, and rises by its own
  heals; a heal on a full hero is overhealing. A hit leaving the hero under full health with no restore due makes one
  due `external_healing_interval` seconds later, and the restore gives the hero full health. The restore is no heal: it
  has no caster, no roll and no aura, and it is in no healing row. A hit of more than the hero's health is a death of
  the fight's count: the hero's health is full again at once, the restore due is gone, and the fight goes on with the
  hero's auras, cooldowns and resources. `deaths=false` stops the hero's health at 1 with no death.
- **The number.** A fight's external healing is the hero's damage taken (a killing hit whole) less the health its own
  heals restore. `MeanExternalHealingRequired` is the mean over the fights of each fight's external healing over its
  seconds, and `MeanExternalHealingRequiredShare` the same as a share of the hero's max health a second; each has its
  standard deviation. `ExternalHealingTimeline` has the mean external healing at each second, each hit at its time and
  each own heal at its time, over the fights going then. `ExternalHealingInterval` is the interval. `Deaths` counts the
  killing hits by enemy ability, with no seconds dead.
- **The interval.** `external_healing_interval` defaults to 0.171 s: the median seconds from a hit with a health loss on a tank to the
  next heal on it from another player, over six tank slices of the logs (`tools/measure-external-healing-interval.cs`).
  The interval decides the missing health a self-heal has to restore, and the hits a death takes; mitigation and absorbs
  lower the number at every interval. Two results compare at one interval.
- **`target_error`** reads external healing required: its margin is 1.96 standard errors over the larger of its mean
  and 1% of `MeanUnmitigatedDtps`, so a sim with every hit absorbed ends at its margin too.

Every other sim has each of these members null. The command line's text summary has the external healing required,
its share of max health and the interval.

Each finished sim is saved in `data/results/` (the desktop app) or `data/visitors/<visitor id>/results/` (the web app),
so it stays after a restart.

The **Results** button at the top right counts your running jobs. It opens a sidebar with your sims and replays still
in the queue, with their progress and buttons to cancel or remove them, then your recent sims and replays, newest
first. Select one to open its page. Two jobs run at once and the rest wait in the queue.

## Sim from the command line

```
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Rime/PROFILE.simc --iterations 10000 --threads 8
```

Replace `PROFILE` with the name of your profile file.

`simfell` writes the result to stdout and its progress to stderr. Ctrl+C cancels the sim. You can run several at once.
Each option is a line added at the end of the profile, so it replaces the profile's own line for that setting. The
options are the following:

- `--profile <file>`: the profile to sim (required)
- `--iterations <n>`: fights (default 100 for a profile with no sim settings)
- `--dungeon <name|file>`: fights of a dungeon, built in (`Default`) or a dungeon `.simc` file; its pulls set the enemies and its time limit the longest fight. Without it, the fights are training dummies
- `--duration <seconds>`: length of each fight of training dummies (default 300)
- `--targets <n>`: training dummies in each fight (default 1)
- `--seed <n>`: seed of the first fight; fight i has seed + i (default 1)
- `--threads <n>`: most threads the fights use (default 80% of the logical processors)
- `--format <text|json>`: a text summary, or the `SimResult` record as JSON (default `text`)
