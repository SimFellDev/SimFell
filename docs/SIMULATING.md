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
- **Item level and rarity.** A gear line and a `bag` line take `ilvl=<level>` and `rarity=<name>`: `head=<item>,id=<item
  id>,tempers=3,ilvl=240,rarity=epic`. The rarities are `uncommon`, `rare`, `epic`, `regal` and `legendary`. An item
  level is a multiple of 15, up to 315. It starts at 45 for a Neck, Wrist or Ring, 105 for a Relic and 150 for a Weapon.
  A Legendary has 150 to 360. A line with neither option has the item's top drop. The item level sets the stats, the
  kinds of modifier the item takes and a stat enchant's rating: 4, 5 from item level 150 and 6 from 300. The rarity sets
  its [modifier slots](#modifiers-after-a-change-of-gear).
- **Bag.** A `bag=<item>,id=<item id>,tempers=<count>` line is an item the player owns. The last line of an item wins.
  The bag changes no stat and no sim. [Best in bag](#best-in-bag) ranks its combinations.

## Settings

| Line | Value |
| --- | --- |
| `iterations` | the fights (1000); with `target_error`, the most fights (1,000,000) |
| `target_error` | ends the sim once the 95% margin of error of the mean DPS is below this percent of the mean, checked from 100 fights on. A tank's sim with incoming damage reads EHRPS |
| `threads` | the threads |
| `seed` | empty (the default): each run has a new UUID, and each of its fights a seed of its own from it. A whole number, or a result's UUID, repeats a run exactly at any number of threads. Its fights still have different seeds |
| `duration`, `targets`, `boss` | training dummies: seconds (300), count (1), and whether they are bosses (`true`) |
| `length_variance` | the variance of the fight's length, a fraction (0) |
| `health_follows_time`, `starting_spirit` | whether a dummy's health falls with the fight's time (`true`), and the hero's Spirit Points at the start (0) |
| `reaction_delays` | a player's reaction time before the cast after a channel (`true`) |
| `proc_reaction` | seconds until the action list sees a proc's gain (0.3) |
| `max_legendaries` | the most Legendaries the build wears (1), also in a [gear ranking](#gear-rankings). A profile with more is a problem |
| `drop_tempers` | the tempers [Droptimizer](#droptimizer)'s drops have, or `max` (`max`). A count above an item's most is that item's most |
| `incoming_damage` | a tank's or a healer's incoming damage (`true`); a DPS hero has none |
| `deaths` | `false` counts no death: a hit that would kill is healed all the same (`true`) |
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
- **Deaths.** A hit that would kill the hero or a member is a death of that member. A heal then leaves the member at a
  random 30% to 70% of its health, with its buffs, and the fight continues. That heal is part of the
  [healing deficit](#healing-deficit). A death prevented by an effect, such as The Mountain, is neither.
- **Downtime.** A pull after downtime starts with every member at full health.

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

### Healing deficit

The healing deficit is the healing a second that the healer's party lacked to stay alive. Lower is better. Each death
adds one heal: from the health the lethal hit would have left, below 0, to the 30% to 70% the member lands at. A healer's
result has:

- the deaths a fight of the hero and of each member, by killing ability, and the time of the hero's first death
- the healing deficit of the party, of the hero and of each member, and its mean at each second of the fight

HPS excludes these heals. With `deaths=false` the deficit still counts and the deaths are 0.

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

## Gear rankings

Three modes of the **Modes** tab rank changes to the hero's gear, on the fight and the action list of the Sim page. One
mode is on at a time, and [the command line](#rank-gear-from-the-command-line) has the same three.

| Question | Ranking |
| --- | --- |
| Which dungeon has the best drops for the hero, and which of its items are a gain? | [Droptimizer](#droptimizer) |
| Which of the items the player owns are the best to wear? | [Best in bag](#best-in-bag) |
| Which gems, modifiers and protective enchants are the best on the gear worn? | [Customization optimizer](#customization-optimizer) |

A DPS hero ranks by DPS. A tank or a healer ranks by a [focus](#focus-of-a-tank-or-a-healer), and Balance is the default.

- **The current build** has the stats of its gear. A ranking ignores a stat line, so its number can differ from the
  profile's sim.
- **The action list** stays the same for every candidate. A ranking shows the best gear for that list, and a large
  change of stats or another Legendary can need another list. Sim the best builds with a list written for them before a
  costly change.
- **The total** is on each card before a run, and changes with the picks: the items of Droptimizer, the combinations of
  Best in bag, and the changes in the first round of the customization optimizer. Above 300,000 the card has a warning:
  the run takes long, and fewer picks give a faster result.

### Droptimizer

Droptimizer sims the current build with one drop at a time, in each slot the item fits.

- **Run.** The league and the difficulty set the item levels and the rarities of the drops, and the card shows them. The
  default is Eternal 7. From Eternal 7 on, the drops are the same at every difficulty.
- **Dungeons.** An Eternal run drops the items of its dungeon. The card picks the dungeons the game offers at the
  difficulty and marks the others `not at <difficulty>`. **Offered** picks them again. A Pinnacle or a Casual run drops
  the items of every dungeon.
- **Casual.** The drops are for the slots at the build's lowest item level. The game data has no rarity for them, so the
  player picks it (Epic).
- **Tempers.** Each drop has its most tempers. A row's gain then includes the tempers the item worn lacks.
  `drop_tempers=0` ranks the items as they drop.
- **Legendaries.** The build wears one Legendary by default (`max_legendaries`). A Legendary for another slot also puts
  the best Regal drop in the slot of the one worn. With no such drop the Legendary is left out, and the result names it.

An item already worn is a candidate in its own slot alone, when the drop has a higher item level, rarity or tempers.

The result groups the rows by dungeon or by slot. Each dungeon has two numbers:

- **Expected gain**: the mean gain of one drop. An item whose gain is within its margin of error counts as 0.
- **Chance of a gain**: the chance that one run drops an item whose gain is above its margin. It grows with the run's
  number of rolls, shown beside it.

Both numbers assume that items of one rarity have equal weights, that rolls are independent, that a run can drop an item
again, and that a Low roll has the low item level and a High roll the high one. The game's server picks the items, so
the game data does not have these rules. The rows of the items need none of these assumptions.

### Best in bag

Best in bag sims the combinations of the items in the bag and the gear worn. The **Bag** card of the Hero tab has the
items, or the profile's `bag` lines:

```
bag=orb_of_gathering_storms,id=5924,tempers=8
bag=sandstride_bindings,id=5854,tempers=3,ilvl=300,rarity=epic
bag=trolltooth_scrimshaw_ring,id=5936,tempers=8
```

A new build from a log has the log's items in its bag, and a refresh from a log adds them to the bag. A share link has
the worn gear alone.

Uncheck an item to leave it out. Lock a slot to keep the item worn. A slot with every item unchecked also keeps it.

- **Combination limit.** A bag has at most 10,000,000 combinations and 16 items a slot. Its two rings are different
  items, and so are its two relics. Above a limit, the run cannot start and the card names the slots with the most items.
- **Equal combinations.** Combinations with equal stats, modifier slots, weapon, relics and Legendary are one candidate.
  Armor counts too in a tank's or a healer's sim. The result has the combination with the fewest changed pieces.
- **Candidate limit.** A bag with more candidates than the following limits is screened first:

  | App | DPS hero | Tank | Healer |
  | --- | --- | --- | --- |
  | Desktop app, local app, command line | 18,000 | 13,000 | 9,000 |
  | Web app | 18,000 | 12,300 | 7,800 |
  | Browser app | 3,900 | 2,400 | 2,400 |

A screened run sims a sample of the bag, fits the ranking's number to the stats, and ranks the candidates with the best fit. The
result shows the size of the sample and the fit's error. The picks can miss the best combination by a small amount. When
the result says that there are more candidates than one run can rank, lock slots or uncheck items and run again.

The result shows the best gear beside the gear worn, slot by slot, with a mark on each changed piece. Among the ties with
the best it takes the one with the fewest changed pieces. Uncheck **Prefer the fewest changed pieces among ties** to take
row 1. The best combination and its ties, the sidegrades, are a group of their own at the top. **From best** is a row's
difference from row 1. When no combination is a gain, the result says that the gear worn is the best of the bag.

### Customization optimizer

The customization optimizer keeps the gear and changes the kinds checked: gems, stat enchants, gem power bonuses,
glyphs, sigils, aspects and protective enchants. Each round sims single changes to the build and applies the best one.
The run ends when no change has a gain above its margin of error, or at the most rounds (20).

- **The result depends on the start.** The run ends at a build that no single change improves. A run from another build
  can end at a better one. Two runs of Rime on the same gear, from different customizations, ended 0.63% apart.
- **Gems.** A gem changes its color and keeps its tier. A socket's tier on the card is the tier of its gem in both
  builds.
- **Rounds.** A run that ends at its most rounds says so. Load the best build and run again to find more.

The result has the changes in order, each with its gain and cost, and the build before and after. The whole gain is from
a separate sim of the first and the last build, with fights of its own.

- **Cost.** A modifier is 1,000 gold and 1 Eternal currency: Souldust for a stat enchant or a glyph, Godstone for a
  sigil or an aspect, Aether for a gem power bonus. A gem's color is 100 gold and 1 Eternal Aether.
- **Random reroll.** A change that needs the weapon or the necklace attunement tree has no cost in the result, because
  the game rerolls the whole category at random.

### Modifiers after a change of gear

Gems, modifiers and tree choices belong to the character, so a change of gear keeps them. The gear sets how many
modifiers fit:

| Rarity | Modifier slots | Most tempers from item level 315 |
| --- | --- | --- |
| Uncommon | 0 | 4 |
| Rare | 1 | 5 |
| Epic | 2 | 6 |
| Regal | 3 | 8 |
| Legendary | 0 | 0 |

- An item has at most 2 modifiers of one kind.
- Head, Shoulders, Back, Chest, Hands, Legs and Feet take every kind. Neck, Wrist, Ring, Relic and Weapon take stat
  enchants and gem power bonuses.
- An item takes a gem power bonus from item level 75, a glyph from 120, a sigil from 210 and an aspect from 240.
- A weapon's attunement tree adds 2 sigils, 2 stat enchants and 1 aspect from item level 270. A necklace's tree has the
  3 protective enchants from item level 180.

When a candidate's gear has fewer slots, the ranking removes the modifiers with the lowest measured value until the rest
fit. When it has more, the ranking adds the ones with the highest value. The row names each modifier removed or added.
Slots empty on the current build stay empty.

### Read a ranking

Each row is one build against the current build:

- **Gain** is in percent of the current build. An EHRPS gain is a fall of EHRPS. A tank's or a healer's row has the gain of
  its focus, and the gains of DPS and of EHRPS or HPS, each with its margin.
- **Margin** is the gain's margin of error at 95% confidence.
- **Verdict** is **Better** or **Worse** when the gain or the loss is above its margin, else **Too close to call**.
  About 1 in 20 rows equal to the current build is outside its margin by chance.
- **Tie with the best**: the difference to the first row is within their margin. Chance could explain the order of ties.
- **Loss**: a Better row with a loss of DPS, HPS or EHRPS above its margin names it, such as `15.30% less HPS`.
- **Stage** is the last stage of the row. Rows that reached a later stage are first, and the rows of one stage are in the
  order of their gain.
- **Current build** has its own place among the rows. **Go to current build** goes to it.

**Run details** has the fight, the counts of fights and candidates, the time taken, the engine version and the seed.

A ranking has up to three stages, and each has one precision, the margin of a gain in the ranking's focus:

| Stage | Name | DPS | Self-sustain, a tank's Balance | Healing, a healer's Balance |
| --- | --- | --- | --- | --- |
| 1 | Low precision | ±5% | ±5% | ±5% |
| 2 | Medium precision | ±0.2% | ±0.7% | ±0.5% |
| 3 | High precision | ±0.05% | ±0.4% | ±0.25% |

A ranking starts at the stage with the fewest expected fights for its number of candidates, and keeps the stages' names. Most
rankings start at Low precision, and one of a few candidates can start at Medium or High. The candidates that can still be
the best go on to the next stage. The precisions are equal for every hero, number of candidates and fight length. Droptimizer
also has Medium precision for each item that can still be a gain.

- A row clearly behind ended in an earlier stage, with a wider margin than the first rows. A candidate has at least 50 fights,
  so a margin at Low precision is mostly below 5%.
- The first row has High precision, unless each candidate was clearly behind before it.
- A hero whose fights differ more, such as Xavian, needs more fights for a precision, so the ranking takes longer.
- Every fight of every candidate has its own seed. A gain's margin has the error of both builds: the current build has more
  fights than a candidate, because every gain is against it.
- A run with an empty seed has other fights each time, so close rows can change places between two runs.

**Load** puts a row's build in the Sim page. **View report** opens the full result of the current build or one of the 10
best rows. A saved ranking has its best 500 rows.

### Focus of a tank or a healer

The focus is the number a ranking compares, and each ranking's card has the choice. It orders the rows, picks the candidates that go on, values the gems and the
modifiers, and has the stages' precision.

| Focus | Hero | Order | Use |
| --- | --- | --- | --- |
| DPS | tank, healer | highest DPS first | the hero survives with ease, and the group needs damage |
| Self-sustain | tank | lowest [EHRPS](#external-healing-required) first | the tank needs too much healing, or the group has little |
| Healing | healer | highest HPS first | the group dies or stays low |
| Balance | tank, healer | highest balance score first | both count, or the choice is open: the default |

The fight is the same for each focus. Incoming damage stays on, so a tank's DPS has its procs and resources from the hits
it takes. With `incoming_damage=false` a tank or a healer has the DPS focus alone.

The balance score is 100 for the current build, and a gain is the mean of two percentages:

- **Healer:** `(DPS gain % + HPS gain %) / 2`. Gear with 4% more DPS and 5% more HPS has a gain of 4.5%.
- **Tank:** `(DPS gain % + fall of EHRPS in % of the damage taken a second) / 2`. Take a tank with 1,000 DPS, 500 EHRPS and
  5,000 damage taken a second. Gear with 1,030 DPS and 450 EHRPS has 3% more DPS, and the fall of 50 EHRPS is 1% of the
  damage taken. Its gain is 2%.

A tank's EHRPS can be a small number, where a small change is a large percentage. The share of the damage taken has an equal
weight for a tank with a low EHRPS and one with a high EHRPS. A row still shows the EHRPS gain in percent of the EHRPS, 10%
for this gear.

**Largest loss allowed** is an optional limit of the Balance focus, in percent from 0 up to below 100. The field is under the focus, and an empty
field is no limit. Balance is an average, so a large gain on one side can hide a loss on the other. With a limit of 5, gear
with 33% more DPS and 8.34% less HPS ranks below every row within the limit, with the reason: `8.34% less HPS, over the 5% limit`.

- A loss is less DPS, less HPS or more EHRPS, in percent of the current build. The limit applies
  to each of the two alone.
- A row is over the limit when its loss is above it by more than the margin of that gain. With a limit of 0, each loss above its margin
  is over.
- The rows over the limit have a group of their own at the end of Best in bag, and a heading of their own in each group of
  Droptimizer. They are outside the count of **Better**, the ties and the choice of the best row.
- A drop over the limit counts as no gain in a dungeon's expected gain and chance of a gain.
- The customization optimizer has one limit for the whole change against the current build. A gain in one change gives the later changes more
  room, and a loss leaves them less.
- When every gain above its margin is over the limit, the page says so.

Read both gains of a Balance row before you choose. Two rows can tie with one ahead on DPS and the other on survival. The
precision is the focus's alone, so the margins of the other gains can be wider. Rank again with another focus for more
fights on that number.

A healer's HPS is over the whole fight, because each lethal hit is healed and the fight continues. A healer who takes
more damage has more to heal, so gear with less Armor can show more HPS. **View report** opens a build's
[deaths and healing deficit](#healing-deficit): compare them before you choose between two builds with nearly equal HPS.

## Sim from the command line

```
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Rime/PROFILE.simc --iterations 10000 --threads 8
```

`simfell` writes the result to stdout and its progress to stderr. Each setting option is a line added at the end of the
profile. A profile with no sim settings has 100 iterations here. `simfell --help` describes every option:

- Settings: `--iterations`, `--target-error`, `--duration`, `--targets`, `--dungeon <name|file>`, `--seed`, `--threads`,
  `--reactions <on|off>`, `--proc-reaction <ms>`
- Logged fight: `--import-fight <file>` with `--player <id|name>`
- Gear rankings: `--rank` and [its options](#rank-gear-from-the-command-line)
- Output: `--format <text|json|html>`, `--output <file>`, and `--print-profile`, which writes the profile and runs no sim

The exit code is 0 for a finished run, 1 for a profile, fight or file the engine refuses, 2 for a usage error and 130 for
Ctrl+C.

To edit the pattern of a logged fight, save the imported profile first:

```
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Xavian/PROFILE.simc --import-fight data/fights/REPORT_fightN.raw.json --player NAME --print-profile > imported.simc
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile imported.simc --iterations 100
```

### Rank gear from the command line

`--rank <droptimizer|best-in-bag|customizations>` runs one of the [gear rankings](#gear-rankings) on one profile. An
option without its ranking is a usage error.

| Ranking | Option | Value |
| --- | --- | --- |
| each | `--max-legendaries <n>` | the most Legendaries a build wears (1) |
| | `--focus <name>` | `dps`, `self-sustain` or `balance` for a tank; `dps`, `healing` or `balance` for a healer (`balance`) |
| | `--loss-limit <percent>` | the [largest loss allowed](#focus-of-a-tank-or-a-healer) of the balance focus, from 0 up to below 100 (no limit) |
| `droptimizer` | `--league <name>` | `Eternal`, `Pinnacle` or `Casual` (`Eternal`) |
| | `--difficulty <n\|name>` | Eternal 1 to 50 (7); Pinnacle 14, 19 or 27 (14); Casual `Beginner`, `Experienced` or `Hardcore` (`Beginner`) |
| | `--from <dungeon>` | a dungeon of an Eternal run, repeatable (the dungeons the game offers at the difficulty) |
| | `--drop-rarity <name>` | the rarity of a Casual run's drops (`Epic`) |
| | `--drop-tempers <max\|n>` | the tempers of each drop (`max`) |
| `best-in-bag` | `--leave-out <item id>` | an item no combination has, repeatable |
| | `--lock <slot>` | a slot that keeps the item worn, repeatable, by its key in the profile (`ring1`) |
| | `--candidates <n>` | the candidate limit, at least 230 (the desktop app's) |
| `customizations` | `--kinds <list>` | `gems`, `stat-enchants`, `gem-power`, `glyphs`, `sigils`, `aspects`, `protective-enchants`, separated by commas (every kind) |
| | `--rounds <n>` | the most rounds (20) |

The stages set the fights of a ranking, and `--iterations` the fights of the 10 best rows' full results. The
command writes the total of the run to stderr before it starts, with the warning and the note of the card. In a customizations run each socket keeps its
gem's tier. `--format json` is the `SavedRanking` record, and
`--format html` a page of the table with the full results.

Rank the drops of one dungeon for a Winter Reset profile, in 60-second fights:

```
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile profiles/winter-reset/winter-reset_rime.simc --rank droptimizer --from Stormwatch --duration 60 --threads 4
```

The output starts with the current build and the dungeons, and then has the rows:

```
Droptimizer: winter-reset_rime (Rime)
Current build: 23,396 DPS ± 8
Drops of Eternal 7. The drops have their most tempers.

Dungeon     Expected gain  Chance of a gain  Rolls
Stormwatch         +0.50%             21.5%      2

 #  Item                          Slot            Gain  Margin  Verdict            Stage             Drop                                                   Replaces
 1  Void-touched Conduit          Weapon        +6.96%   0.05%  Better             High precision    Item level 315, 8 tempers, Voidbringer's Touch         Void-touched Conduit, Icicles of An'zhyr
 2  Orb of Gathering Storms       Relic         +1.74%   0.18%  Better             Medium precision  Item level 315, 8 tempers                              Orb of Awakened Gaze
 3  Sandstride Bindings           Feet          +0.12%   0.17%  Too close to call  Medium precision  Item level 315, 8 tempers                              Elemental Footwraps
 -  Current build
 4  Hourglass Gown                Chest         -0.29%   0.18%  Worse              Medium precision  Item level 315, 8 tempers                              Regalia of Hubris
...
Better: 2 of 18
Ties with the best: 0
...
Stage 1, Low precision (±5%): 18 candidates, 1,150 fights.
Stage 2, Medium precision (±0.2%): 14 candidates, 217,700 fights.
Stage 3, High precision (±0.05%): 1 candidate, 490,500 fights.

Time taken: 1 min 51 s. Engine version: development f3d66d2c.

Seed: e33158be-13c0-4174-b177-10fcca239a12
```

Rank the bag of a profile with the bag lines of [Best in bag](#best-in-bag), without one of its items and with a slot
locked:

```
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Rime/PROFILE.simc --rank best-in-bag --leave-out 5854 --lock ring1 --duration 60 --threads 4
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
