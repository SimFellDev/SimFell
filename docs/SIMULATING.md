# Sim a profile

A profile is a `.simc` file: the hero, stats, talents, traits, blessings, gear and its `actions` lines, which are the
action list. Keep profiles in `data/profiles/<Hero>/`.

The stats are `primary_stat`, `stamina`, `armor`, `crit_rating`, `haste_rating`, `expertise_rating` and `spirit_rating`.
Each gear line (`head=<item>,id=<item id>,tempers=<count>`, and `relic1`, `relic2` and `weapon` with an `id` and
`tempers`) sets Stamina, the main stat and the four ratings to the sum of the gear read so far, each item at its
tempers. A stat line sets its own stat. Each stat comes from whichever of its lines is last, so a stat line before the
gear gives way to the gear, a stat line after the gear sets that stat alone, and a stat with no line has the gear's
sum. Armor has no gear sum. A profile written by SimFell has the gear's stat lines after the gear, for each stat other
than the gear's sum.

A sim's profile also has the sim settings: `iterations`, `target_error`, `threads`, `seed`, `duration` and `targets` (training
dummies), `length_variance` (a fraction), `health_follows_time`, `boss`, `starting_spirit`,
`reaction_delays`, `proc_reaction` (seconds), `deaths` (`true` by default; `false` stops a party member's health at
1, and a tank in its own sim then never dies), `incoming_damage` (`true` by default; `false` turns off a tank's or a healer's incoming damage, and a DPS hero has none),
`enemy_difficulty` and the damage pattern's settings ([The damage pattern](#the-damage-pattern)).
`target_error` is SimulationCraft's: the sim ends once the margin of
error of the mean DPS at 95% confidence is below that percent of the mean, checked from 100 fights on, and `iterations`
is the most fights (1,000,000 without an `iterations` line). In a tank's sim with `incoming_damage=true` it reads
EHRPS in place of DPS. A dungeon fight has a dungeon's lines in place of `duration` and `targets`. The lines are in any
order. The last line of a setting is the setting, and a `dungeon=` line starts a dungeon that replaces the one before. Each
`party_member=` line starts a member's block in the party ([The party](#the-party)), and each `incoming_hit=` line a kind of hit to
the damage pattern.
Every option of the **Sim** page is a line of this text, and a sim's job is the text alone.

The **Sim** page loads a profile file or pasted text, sets iterations and the fight, and starts the sim.
The sim's page (a tab in the desktop app) shows its progress, then its result: mean, minimum and maximum DPS, the
standard deviation, the margin of error, the fights by DPS, and DPS for each ability. **Save as HTML** saves the result as an HTML file. **Advanced**, at the
end, has the sim's profile. **Load** puts its build, action list and settings in the Sim page, as a compare run's
**Load** does.

Each section of the result folds to its title line, and the outline beside the sections (above them in a narrow window)
links to each section the result has. A healer's result has the healing sections in the layout of the damage
sections: **HPS** over the fight, **HPS distribution** (the fights by HPS) and **Healing by ability** (amount, casts,
average cast, heals, average heal, crit share, HPS and overheal share). A tank's result has **Tank**: DTPS with its Normal, Absorbed and Blocked or Staggered, Mitigated %, EHRPS with its
Mitigated %, Active %, the self-sustain share, the effective self-healing, the incoming damage as shares (prevented,
absorbed by its own absorbs, self-healed and EHR), and the mitigation by
kind (avoided hits, armor, Avoidance, block, damage reduction, enemy debuffs and absorbs) as a share of the unmitigated
damage. **Damage taken by ability** counts misses, dodges and parries under Avoided and blocks under Blocks. A tank's
result also has **Damage taken** over the
fight beside **Damage taken by ability**, and its self-sustain: **Self-sustain** over the fight (the damage its mitigation
took and its heals and absorbs on itself), **Mitigation by ability** and **Self healing by ability**.

## The party

A `party_member=<name>` line starts the block of a member of the hero's party. Each line of a member's key under it is
that member's, up to the next `party_member` line:

```
party_member=Gwen
role=tank
hero=Helena
primary_stat=1450
stamina=1200
armor=900
crit_rating=410
haste_rating=520
expertise_rating=300
spirit_rating=260

party_member=Tom
role=healer

party_member=Ada
hero=Ardeos
```

| Key | Value | Default |
| --- | --- | --- |
| `role` | `tank`, `healer` or `dps` | the role of the member's hero; `dps` for a member with no `hero` either |
| `hero` | the name of a hero record | the role's default hero: Helena (tank), Vigour (healer), Elarion (DPS) |
| `primary_stat` | the member's total main stat, 0 or more | the simulated hero's |
| `stamina` | the Stamina at which the member's hero record has the member's max health, 0 or more | the simulated hero's Stamina |
| `armor` | the member's Armor, 0 or more | the simulated hero's Armor |
| `crit_rating`, `haste_rating`, `expertise_rating`, `spirit_rating` | the member's total rating, 0 or more | the simulated hero's |
| `damage_taken` | a tank member's mitigation shares of the enemies' hits, `<physical auto attack>/<physical>/<magic>`, each 0 or more | the shares of the member's hero (`TankMemberShares`) |
| `sustain` | the share of each hit the member leaves to the hero after the heals and absorbs of every player but the simulated hero, 0 or more | its hero's (`TankMemberShares.SustainFor`, `DpsMemberDamageTaken.SustainFor`); 1 for a healer |

A member's stats have the hero's keys, each the member's total, as its character sheet shows it: every bonus of its gear,
gems and talents is counted in. The members do not cast, and each member's stats are on its actor (`PartyActor.Stats`).
A block's keys are each given once.

The blocks name the 3 members other than the hero, of any roles: two tanks and no healer, or three DPS heroes. A profile
with another count of blocks has a problem on its last `party_member` line. A name with a comma is quoted. The hero's lines go above the first `party_member` line: a line of the hero's
under one is a problem, and so is `role`, `hero`, `damage_taken` or `sustain` above the first. The settings, the dungeon's
lines and the `incoming_hit` lines go anywhere, and every hero's profile reads and writes the blocks.
A `party_member` line also reads the keys after the name, split by
commas (`party_member=Tom,role=healer`), the form of a profile saved before the blocks.

With `incoming_damage=true` and no `party_member` line, the members are the party composition's: each role's standard
heroes first (Helena; Vigour; Elarion and Mara), then the role's other heroes, never the simulated hero.

### Party composition

A party has 4 heroes. `party_composition=default` is the game's holy trinity: one tank, one healer and two DPS heroes,
with the simulated hero in the place of its role. `party_composition=<tanks>/<healers>/<dps>` is the roles of the 3
members besides the hero, adding up to 3: `party_composition=0/2/1` for a DPS hero is no tank, two healers and two DPS
heroes. With `party_member` lines the composition is their roles, and a `party_composition` line that differs from them
is a problem.

Every other composition scales the fight, by the game's `HolyTrinityNerf` rows:

| Count | Scales | 0 | 1 | 2 | 3 | 4 |
| --- | --- | --- | --- | --- | --- | --- |
| Tanks | enemy max health | 1.2 | 1 | 0.9 | 0.75 | 0.65 |
| DPS heroes | enemy damage | 1.25 | 1.1 | 1 | 0.85 | 0.65 |
| Healers | the heroes' damage | 0.85 | 1 | 1.15 | 1.35 | 1.65 |
| Healers | the healing and absorbs each hero takes | 1.2 | 1 | 0.85 | 0.7 | 0.55 |

With no tank, each hero takes physical hits × 0.8, magic hits × 0.9 and area hits × 1.0 at difficulty 1, moving in a
line to × 0.5, × 0.75 and × 1.7 at difficulty 19 and beyond. With 3 or 4 healers, an enemy takes the hero's damage ×
`1 + (1 − health share) × amp`, with amp 0.4 at 3 healers and 1 at 4.

The **Party composition** card on the **Modes** tab has **Default** and **Custom**, for every hero; Custom has the
number of tanks, healers and DPS heroes besides the hero. With `party_member` lines the card shows their composition.

`damage_taken` is a key of a member with role `tank` alone; on another member it is a problem of its line.

The **Party** card on the Sim page's **Modes** tab has a row for each member, with incoming damage on. A row's head has
the member's portrait, name, role, hero and the values its block has, and the row opens to the name, the hero, its stats
and sustain, and a tank member's damage taken shares. **Import** takes a FellowshipLogs link with its fight and
player and puts the fight's other players in the party, with the rest of the page as it was. The **Text** tab has the
card's `party_member` blocks, coloured and completed as a `.simc` file's: a text with no problem is the party at each
edit. The **Incoming damage** card and the **Damage pattern** card have a **Text** tab of their own lines too:
`incoming_damage`, `deaths` and `enemy_difficulty`; and `incoming_hit`, `damage_scale`,
`damage_spread` and `damage_interval_spread`.

### The party in a healer's sim

In a sim of a hero with role healer, every member has health and takes the hits naming it, and the hero alone casts. A member's auras are the hero's on it: a damage reduction, a periodic heal, an absorb.

- **A tank member** takes each hit as its raw amount times its `damage_taken` share of the hit's class and its `sustain`,
  with no armor, dodge, parry or block; the hero's auras and absorbs on it act on the rest. A hit's class is its preset's:
  a magic hit, a physical auto attack (a preset with a dodge roll), or another physical hit.
- **A living Helena member's auras** scale every other member's hit, the hero's among them: × (1 − 0.175 × 0.3751) for
  Martial Command's party buff (0.825 on 0.3751 of the other players' damage in her fights), and a magic hit × (1 − 0.2 ×
  0.0563) besides for Grand Melee's friendly aura (`TankMemberEffects`).
- **Every other member**, the hero among them, takes each hit through the damage-taken formula with its own Armor and its
  hero's record. A DPS member takes its hero's mitigation of the formula's amount and its `sustain`
  (`DpsMemberDamageTaken`). A damage pattern's hit takes every term, as any enemy's hit does: its amount is unmitigated.
- **Levels.** A member's enemy hits have four levels (`Engine/Replay/PartyLevels`, the hits the pattern reader counts):
  1, the `unmitigatedAmount`, a miss, dodge or parry at the mean of its ability's landed hits on the member; 2, after the
  member's mitigation and before every absorb and heal, the health lost plus `absorbed`; 3, level 2 less the heals and
  absorbs on the member of every player but the simulated one; 4, the health lost, 0 with an absorb pool left after the
  hit and else `amount` − `absorbed`. The log's `amount` has the absorbed part in it: over the 41 whole-fight files of
  0.5.1.0 the 11,574 absorbed hits with no pool left have an `amount` of 0.982 of the unabsorbed rate of their member and
  ability, and `amount` + `absorbed` 1.499 of it; the 48,092 with a pool left have an `absorbed` of 0.948 of it.
- **Terms.** Over the 41 whole-fight files of 0.5.1.0 with a healer, the healer as the simulated player, outside every aura
  the sim gives a member from its own source (`Engine/Replay/MemberDamageTakenAuras`; `PartyTermMeasureTests`,
  data/research/tank-healer/pattern-model/party-terms.txt): a tank hero's class shares are its level 2 over its level 1,
  so they hold its avoidance; a DPS hero's mitigation is its level 2 over the formula's amount of its landed hits; each
  hero's sustain is its level 3 over its level 2. A share of the hit varies less per file than the same heals and absorbs
  a second (coefficients of variation 0.04 to 0.21 against 0.24 to 0.60).

| Member | Shares (auto attack / physical / magic) or mitigation | Sustain |
| --- | --- | --- |
| Helena | 0.1006 / 0.1405 / 0.3328 | 0.6245 |
| Meiko | 0.0766 / 0.1534 / 0.2376 | 0.7611 |
| Xavian | 0.0702 / 0.1942 / 0.2711 | 0.4279 |
| Ardeos | 0.7220 | 0.8424 |
| Elarion | 0.6069 | 0.8835 |
| Gunde | 0.7143 | 0.8769 |
| Mara | 0.6225 | 0.8608 |
| Rime | 0.6034 | 0.8470 |
| Tariq | 0.5433 | 0.8923 |

- **Deaths.** A member at 0 health dies. A pull after downtime starts with every member alive at full health; a pull
  chained to the one before it starts with each member's health and deaths at that pull's end. The hero's Revive
  revives a dead member in combat. With every member dead the pull's times go on, and every member is alive at full health `PartyRevival.Seconds` (8) later; a revived hero keeps 0.75 of its Spirit Points.

A dungeon import from a whole-fight file writes the dungeon's text, a `party_member` block for each other player of
the fight, and for a tank or a healer hero the fight's `incoming_hit` lines ([The pattern reader](#the-pattern-reader)). A player's block has its name, role and hero, the Stamina at which the hero's record gives the health of its
`combatantinfo` event, and that event's Armor, ratings and primary stat, the highest of its strength, agility and intellect (`Engine/Replay/PartyReader`). It has the player's own terms from the
fight: a tank's `damage_taken` class share where the class has 200 landed hits outside the auras above, and every
player's `sustain` where it has 200 hits; the hero's value stands for a class or a player with fewer. The event's own Stamina is the gear's alone,
without the base Stamina, the gem power overcap and Blood of the Undying. A player with no `combatantinfo` event
(2FWA9pVC1MjLKTzv fight 3) has the Stamina of its hits' highest max health and the simulated hero's Armor.

## The damage pattern

A tank's or a healer's fight with `incoming_damage=true` has a damage pattern: generic enemy hits on the party, with no
enemy casting. Each kind of hit is an `incoming_hit` line, a family of lines beside the settings, as `party_member` is:

```
incoming_hit=auto_attack,target=tank,school=physical,preset=EnemyPhysicalAutoAttack,amount=285.3,interval=1.391,phase=boss,spread=2,interval_sigma=1.51
incoming_hit=aoe,target=all,school=magic,preset=EnemyMagicalArea,amount=121.6,interval=5.226,phase=boss,spread=2,interval_sigma=1.24
incoming_hit=volley,target=random,count=2,school=physical,preset=EnemyPhysicalArea,amount=200,interval=20,burst=3,burst_gap=1
incoming_hit=dot,target=not_tank,school=physical,preset=EnemyPhysicalOT,amount=67.2,interval=45.042,period=1.2,duration=5
```

| Key | Value | Default |
| --- | --- | --- |
| the name | the kind's row in the result's damage taken | needed |
| `target` | `tank`: the hero of role tank, else the first living member of role tank; `all`: every living member; `random`: `count` random living members; `not_tank`: `count` random living members of another role | needed |
| `count` | the members of a `random` or `not_tank` cast, 1 or more | 1 |
| `school` | `physical` or `magic` | needed |
| `preset` | a row of the game's `EffectCalculationPresets`: the flags of each member's damage-taken terms | needed |
| `amount` | the base amount, 0 or more | needed |
| `interval` | the mean seconds between events, above 0 | needed |
| `first` | the seconds of the kind's phase to its first event | one interval |
| `burst`, `burst_gap` | the casts of an event and the seconds between them | 1, 0 |
| `period`, `duration` | a damage over time: a cast puts it on each of its members, ticking `amount` every `period` seconds for `duration` seconds, and a cast on a member with it refreshes its duration; its ticks are periodic hits | none |
| `phase` | `any`, `boss` or `trash` | `any` |
| `spread`, `interval_spread` | the kind's spreads, from 0 to 2 | `damage_spread` and `damage_interval_spread` |
| `interval_sigma` | the log-normal sigma of the kind's intervals, from 0 to 3, in place of `interval_spread` | none |
| `auto_attack` | `true` for an auto attack: each interval is over its enemy's attack speed, a boss line's the boss's and another line's the mean of the active enemies' | `false` |

- **Amounts.** A hit is `amount` × the damage scale of the fight's difficulty × `damage_scale` × its spread roll, an
  unmitigated amount: `enemy_difficulty` in a training fight (an Eternal level, 38 unless given, 173.77), the dungeon's
  difficulty in a dungeon fight. An aura of the hero's on the hit's enemy with the outgoing damage
  attribute scales it. Each member's own terms take it once: the hero's damage-taken formula under the preset's flags and
  the school, a tank member's shares, a DPS member's mitigation, each member's sustain, and a Helena member's auras ([The party in a healer's
  sim](#the-party-in-a-healers-sim)).
- **Members.** A cast picks among the living members, and its hit goes to a picked member that takes damage. In a tank's
  sim the hero alone takes damage, so the hero takes each `tank` and `all` cast and its share of a `random` one.
- **Phases.** A training fight is a boss phase, with the first training dummy as each hit's enemy. A dungeon fight's boss
  phase is a time with a boss in combat, and its trash phase a time with enemies in combat and no boss. A kind runs in its
  phase alone: the time to its next event waits outside it, in downtime, and from a party's wipe to its revival, and runs
  on in the kind's next window. Each hit's enemy is the first boss in combat in a boss window, else the first enemy in
  combat.
- **Spreads.** A spread s is a uniform roll from 1 − s / 2 to 1 + s / 2 of the value. Its mean is 1 and its coefficient
  of variation s / (2 sqrt 3): 0.058 at 0.2, 0.577 at 2. `spread` is each hit's and `interval_spread` each interval's.
  `damage_spread` (0.2) and `damage_interval_spread` (0.2) are the spreads of a kind with none of its own. `damage_scale`
  (1) multiplies every amount. Every roll is on the party's dice.
- **Interval sigma.** With `interval_sigma` σ, each interval is `interval` × exp(σz − σ² / 2), z a standard normal roll.
  The roll is log-normal, of mean 1 and coefficient of variation sqrt(exp(σ²) − 1): 1.31 at σ 1. Most gaps are short and
  a few are long, so a kind's casts come in clusters, and `interval` stays the mean gap. A line has `interval_spread` or
  `interval_sigma`.
- **Text.** `incoming_hit=none` is a pattern of no hit. A bad line is a problem of its line, and an `incoming_hit` line in
  a sim of a DPS hero is a problem.

### The default list

A profile with `incoming_damage=true` and no `incoming_hit` line has the built-in default list
(`DamagePatternDefaults`): the pattern reader's lines over the 36 whole-fight files of patch 5.2.0 at levels 1 to 38 in
11 dungeons, 11,079 boss seconds and 19,512 trash seconds (`tools/measure-damage-pattern.cs`). Its base damage
a second is 487.64, equal to the logs'.

| Phase | Name | Target | School, preset | Amount | Interval | Spread | Interval sigma |
| --- | --- | --- | --- | --- | --- | --- | --- |
| boss | `boss_auto_attack_tank` | tank | physical, `EnemyPhysicalAutoAttack` | 337.9 | 1.131 s | 2 | 1.14 |
| boss | `boss_auto_attack_not_tank` | not_tank | physical, `EnemyPhysicalAutoAttack` | 196.9 | 20.736 s | 2 | 1.13 |
| boss | `boss_tank_buster_physical` | tank | physical, `EnemyPhysicalDirect` | 1231 | 395.66 s | 0.55 | 0.8 |
| boss | `boss_tank_buster_magic` | tank | magic, `EnemyMagicalArea` | 1436.5 | 98.919 s | 0.75 | 0.53 |
| boss | `boss_physical_hit_tank` | tank | physical, `EnemyPhysicalAutoAttack` | 257.2 | 14.925 s | 2 | 1.24 |
| boss | `boss_physical_hit_not_tank` | not_tank | physical, `EnemyPhysicalArea` | 284 | 56.572 s | 2 | 1.12 |
| boss | `boss_spell_tank` | tank | magic, `EnemyMagicalArea` | 308 | 29.385 s | 1.63 | 1.04 |
| boss | `boss_spell_not_tank` | not_tank | magic, `EnemyMagicalDirect` | 320.4 | 24.73 s | 2 | 0.99 |
| boss | `boss_aoe` | all | magic, `EnemyMagicalArea` | 142.5 | 11.83 s | 2 | 1.29 |
| boss | `boss_dot_tank` | tank | magic, `EnemyMagicalOT` | 198.9 every 1.5 s for 4.5 s | 48.02 s | 2 | 0.8 |
| boss | `boss_dot_all` | all | magic, `EnemyMagicalOT` | 83.1 every 1 s for 2 s | 87.64 s | 1.77 | 0.8 |
| boss | `boss_dot_not_tank` | not_tank | magic, `EnemyMagicalOT` | 92.6 every 1.5 s for 2 s | 9.376 s | 2 | 1.01 |
| trash | `trash_auto_attack_tank` | tank | physical, `EnemyPhysicalAutoAttack` | 170.9 | 0.475 s | 1.84 | 1.34 |
| trash | `trash_auto_attack_not_tank` | not_tank | physical, `EnemyPhysicalAutoAttack` | 157.2 | 5.29 s | 2 | 1.26 |
| trash | `trash_physical_hit_tank` | tank | physical, `EnemyPhysicalAutoAttack` | 248.3 | 4.842 s | 2 | 1.41 |
| trash | `trash_physical_hit_random_2` | random, count 2 | physical, `EnemyPhysicalArea` | 199.2 | 41.846 s | 2 | 1.21 |
| trash | `trash_physical_hit_not_tank` | not_tank | physical, `EnemyPhysicalDirect` | 182.3 | 16.828 s | 2 | 1.39 |
| trash | `trash_spell_tank` | tank | magic, `EnemyMagicalDirect` | 320.9 | 15.389 s | 1.03 | 1.2 |
| trash | `trash_aoe` | all | magic, `EnemyMagicalArea` | 162.9 | 36.405 s | 2 | 1.32 |
| trash | `trash_dot_all` | all | magic, `EnemyMagicalOT` | 68.8 every 1 s for 2 s | 59.062 s | 2 | 1.1 |

### The pattern reader

`Engine/Replay/PatternReader` reads a whole-fight file's lines, and a fight's import ([Import a logged
fight](#import-a-logged-fight)) writes them for a tank or a healer hero.

- **Hits.** A hit is a `damage` event of an enemy of the fight on a party member while an enemy is in combat, from its
  first contact to its death or last contact. Thorns' hits are left out: they reflect the party's own hits. A hit within a
  boss's time in combat is of phase boss, any other of phase trash. A hit's base amount is its `unmitigatedAmount` over
  the damage scale of the fight's difficulty times its party's enemy primary stat level (`PartyComposition.EnemyPrimaryStat`)
  times the damage scale of the enemy damage debuffs on its source at its time (`EnemyDamageDebuffs`: Enfeebled, 0.9, and
  Enfeebling Rootsap, 0.8). A logged `unmitigatedAmount` has those debuffs in it, and a sim applies its own hero's debuffs.
  A miss, dodge or parry counts in its line's rate at the mean base amount of
  its ability's landed hits on its member, and a crit counts in the rate alone.
- **Casts.** Hits of one source and ability within 0.1 s of each other are one cast. A member's ticks of one source and
  ability are one damage over time while each comes within two periods of the one before, and those starting together
  are one cast.
- **Kinds.** A cast is, in order: `dot` (periodic hits: a tick, or a creature hit with a period and a duration),
  `auto_attack` (an auto attack slot of its creature), `aoe` (three members or more), `tank_buster` (the tank alone, a base
  amount of 1000 or more: above 99% of the auto attacks, 841 at their 99th percentile; a line for each school), and `physical_hit` or `spell` by
  its school. Its target is `all` on three members or more, `tank` on the tank alone, `random` with count 2 on the tank
  and one other, and `not_tank` on others alone.
- **Names.** A line's name is its phase, its kind, the school of a `tank_buster`, its target and a count above 1, joined by
  `_` (`PatternReader.LineName`). A `tank_buster` on the tank and an `aoe` on all have no target in the name. Each line of
  a reading has a name of its own: `boss_tank_buster_magic`, `boss_spell_tank`, `trash_physical_hit_random_2`.
- **Values.** A line's `amount` is the mean base amount of its landed hits, crits among them, and its `interval` the amount
  × the members a cast hits × the hits a member takes of an event, over its base amount a second in its phase, so the line
  has the logs' base damage a second and its casts a second. The import measures each line's spreads from the log:
  `spread` is 2 sqrt 3 × the coefficient of variation of its landed hits' base amounts (at most 2), and `interval_sigma`
  is sqrt(ln(1 + c²)) of the coefficient of variation c of the gaps between its casts in each fight's phase time,
  each over its fight's mean gap (none under two gaps). In a reading of several fights, as the default list's, each
  fight weighs the same in both coefficients. Both rolls have a mean of 1, so the line keeps its amount and its rate. A line's hits pool abilities of
  several sizes, and a pack's casts come together: over the 41 files the lines' amounts have a coefficient of variation
  of 0.12 to 2.91, and their gaps within a fight 0.62 to 2.96. `school` is the plurality of its hits', and `preset` the plurality of its hits' of that school (a creature
  hit's, else the log's rule).
  `burst` and `burst_gap` are the median burst of casts of one source within 2 s and its median gap, for a median of 2 or
  more. A damage over time has the median period and duration of its applications. A line under 1% of its phase's base
  amount goes into the line of its target and name with the most, else of its target, else of its name, so each target's
  rate stays whole wherever the target has a line.

### Import a logged fight

`ISimEngine.ImportFightAsync(wholeFight, playerId, profile, settings)` imports a logged fight into a profile. The fight
is a whole-fight file: the party download of a fight, every party member's events (`<report>_fight<N>.raw.json`), from
`ReplayLibrary.GetPartyFightFileAsync`. The profile's character plays as the player with actor ID `playerId`. The result
is an `ImportedProfile`: `Text`, the profile's text; `Problem`, the problem of a fight the engine cannot read; and
`CurrentPatch`, true for a fight of the patch the engine models.

- **Dungeon.** The fight's dungeon lines replace the profile's dungeon.
- **Party.** A `party_member` block for each other player of the fight replaces the profile's party.
- **Pattern.** A tank or a healer hero has the party's `incoming_hit` lines in place of the profile's, with
  `incoming_damage=true`. The profile's `damage_spread`, `damage_interval_spread` and `damage_scale` stay. Each imported
  line has its own `spread`, and each with two gaps or more its own `interval_sigma`, so `damage_spread` acts on no
  imported line and `damage_interval_spread` on a line of fewer than two gaps alone. A DPS hero's
  profile has no `incoming_hit` line.
- **Problems.** A player's slice of a fight (`<report>_fight<N>_p<player>.raw.json`) has the player's damage events
  alone, and its import for a tank or a healer hero is a problem. So is a file the readers cannot read, and an actor ID of no player of the fight.

The import's text is a profile like any other: save it, change its `incoming_hit` lines, and sim it.

The **Damage pattern** card on the Sim page's **Modes** tab has a tank's or a healer's pattern, with incoming damage on:

- **Lists.** **Default list** is the built-in default list: the profile has no `incoming_hit` line, and its rows are
  read-only. **Edit the list** copies them into the profile as `incoming_hit` lines. **Custom list** is the profile's
  own lines, and **None** is `incoming_hit=none`.
- **Rows.** Each line is a row, as a dungeon's pull: its head has the name, the phase and the target, school, amount and
  interval, and the row opens to a field for each key, by group: **Hit** (name, phase, target and count, for `random`
  and `not_tank`), **Damage** (school, preset and amount) and **Timing** (interval and first), then under **Bursts,
  damage over time and spreads** **Burst** (casts and gap), **Damage over time** (period and duration) and **Spread**
  (hit, interval and interval sigma), open when one of them has a value. An empty optional
  field is the key's default. Each row moves up and down and has a delete button. **+ tank hit**, **+ all hit**,
  **+ random hit** and **+ not_tank hit** add a row with the values of the default list's first line of the target; a
  `random` row has those of its first `not_tank` line. A row's problem is its line's, under its fields.
- **Settings.** **Scale**, **Hit spread** and **Interval spread** are `damage_scale`, `damage_spread` and
  `damage_interval_spread`. The two spreads act on a line with no spread of its own: every line of the default list has
  its own `spread` and `interval_sigma`.
- **Import.** The card's **Import** takes a FellowshipLogs link with its fight and player (`?fight=N&source=P`). The page
  downloads the fight's party file (`ReplayLibrary.GetPartyFightFileAsync`, 17 to 99 MB, kept for the next import) and
  imports it with the page's character and settings. The fight's dungeon, party and pattern are the page's, and the
  build, its action list and the tab stay. A log of an earlier patch has a warning on the card. The browser app
  downloads and imports the file on a sim worker (`WorkerFightImporter`, `SimWorker.ImportPartyFight`), and the page
  has the profile's text alone. With a tank's or a healer's incoming damage on, the Dungeon card's **Import** takes a
  dungeon profile, and a fight's link imports on the Damage pattern card.

A result's damage taken rows have the kinds' names, one row for each kind and enemy. The command line's text summary has
one row for each kind's name, with the sum over its enemies.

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

The **Dungeon** card has a comment, the time limit, the difficulty, the affixes and the pulls. Each affix is a tile with its
game icon and name, gold while the run has it, and its game description as its tooltip. Each pull has a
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

- The difficulty is the fight's `difficultyLevel`, an Eternal level. An Adventure run is at level 1, with a `gameMode` of 2, 3
  or 4 in its `dungeonstart` event, and its import has a problem in place of a dungeon. A run from before patch 5.2.0 has a
  `gameMode` of 0, and its import has a problem too.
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

`difficulty` is an Eternal level from 1 to 50, 40 unless given. Each difficulty multiplies creature health and damage by the game's scale
for it: 2.6 at Eternal 1, 47.06 at Eternal 10 and 468.45 at Eternal 50 for health.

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
- `beguilers_presence` (Beguiler's Presence): up to four trash combats of the run each have an illusion, an enemy of
  the name of one of the combat's enemies with half its health, for 14.6 seconds. It casts Befuddle (2 seconds) and,
  every 4 to 6 seconds, Mirror Image (4 seconds), and the party stops some casts. Each Befuddle gives the party a stack
  of Warped Senses for 15 seconds: dodge, block, parry and crit chance 5% lower per stack. Each Mirror Image adds a
  copy of another enemy until the illusion dies. The illusion's death gives the party Clear Minded for 90 seconds: 10%
  Haste, Expertise, crit chance and Spirit.
- `storm_surge` (Storm Surge): every 50 to 70 seconds of the run, a 4-second lightning storm gives each party member a
  stack of Static Charge every 0.8 seconds, 5 stacks at most. Static Charge lasts 6 seconds and loses one stack each
  time it runs out. Every 2 seconds, and 2 seconds after each stack gained, the hero's Static Charge hits up to 5
  enemies in combat for 150% of primary stat, plus 10% per stack, less beyond 3 enemies. The storm's lightning strikes
  some members: a strike takes all of a member's Static Charge, and a tank or healer with incoming damage takes its
  damage.
- `ultimatum` (Ultimatum): the hero's cooldown reduction is 10% more, added to the hero's other cooldown reduction.
- `vayrs_legacy`, `ashas_regret`, `blood_shards`, `challenge`, `binding_ice`, `empowered_minions`, `meteor_rain`,
  `stone_skin`, `shadow_lords_trial`, `ghorn_the_avalanche` and `eira_the_white_witch` change no enemy or member of a
  dungeon's text.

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
| `target.targets_hero` | 1 in the sim of a tank hero with `incoming_damage=true`, whose damage pattern hits the hero |

Rime's Brain Freeze and Gunde's Jawbreaker interrupt a casting target. An uninterrupted cast has no effect.

A boss that is not the final boss is `dungeon_event.boss.exists&!dungeon_event.boss.final`. A list with
`raid_event.<x>` reads it as `dungeon_event.<x>`, and `fight_remains` as `dungeon_event.fight.remains`; the editor
shows and saves the new names.

## Damage taken, healing and deaths

A sim in which enemies hit the hero, or the hero heals or gives an absorb, has these in its result beside DPS. A sim
with none of them has each of them null.

- **Damage taken as FellowshipLogs has it**. `Dtps` has DTPS: Normal, the health the hero lost to hits and
  to its own damage (Deferred Fate's ticks), and Absorbed, the damage absorbs and hit reductions took, each a second
  over the fights' seconds. Blocked or Staggered, the share Deferred Fate moves out of a hit, is apart from DTPS.
  Mitigated % is the mitigated amount over the mitigated amount and DTPS; the mitigated amount is the landed hits'
  mitigation and the staggered share, less the hero's own damage. EHRPS, external healing required a second, is Normal
  and the damage other players' absorbs took, less the hero's effective heals on itself up to the health it lost since it was last at full health or dead; its Mitigated % is the
  mitigated amount over the mitigated amount and EHRPS. Active % is the share of the fight inside gaps of 10 seconds or
  less between hits on the hero.
- **Damage taken.** Normal DTPS (`MeanDtps`) is the hero's damage taken amount a second from hits, after mitigation and
  absorbs, and `MeanUnmitigatedDtps` the amount before them. A killing hit counts whole. The unmitigated amount has each missed,
  dodged or parried hit at its whole amount, and each hit before the enemy's damage debuffs. `DamageTaken`
  has a row for each enemy ability and its creature: hits a fight, unmitigated, mitigated, blocked, absorbed and
  amount, the misses, dodges, parries, blocks and crits, the ability's share of the amount, and the mitigated amount by
  kind: avoided hits (`Avoided`), enemy debuffs (`Debuffed`), armor, Avoidance, damage reduction and blocks (`Blocked`).
  Hits count every hit, the avoided ones among them, and unmitigated is amount + mitigated + absorbed.
- **Healing.** HPS (`MeanHps`) is the hero's healing amount and the amount its absorbs took, a second. `MeanRawHps` adds
  the overhealing. `OverhealShare` is overhealing over `MeanRawHps`'s amount. `HealingByTarget` has the heals,
  overhealing and absorbs consumed on the hero and on the other members a second, the overheal share of each, and the
  absorb pool applied a second. A member who takes no damage (the other members in a sim of a hero other than a healer)
  is out of these values; heals and absorbs on such a member are in the `Undamaged...` values. `Healing` has a row for
  each ability: casts, heals, crits, amount and overhealing, on the hero and on the other members, the ability's
  absorbs, their pool applied and the damage they took, of it the amount on the hero (`HeroAbsorbed`), and its heals on
  members who take no damage. `HpsDistribution` is the fights by HPS.
- **A tank.** A tank's result has `Tank`: the self-sustain share (the hero's heals on itself and the damage its own
  absorbs on itself took, over its damage taken and absorbed), the mitigation by kind a second and the effective
  self-healing a second. Its report has DTPS, Mitigated %, EHRPS and Active %, and the incoming damage as shares:
  prevented, absorbed by its own absorbs, self-healed and EHR.
- **Over the fight.** `HeroSeries` has the hero's values at each second, the mean over the fights going then: its
  healing and the damage its absorbs took, its damage taken, its mitigated damage, and its
  heals and absorbs on itself.
- **Deaths.** `Deaths` has the hero's deaths a fight, the share of fights with one, the mean time of the first, the
  seconds dead a fight (to a revive or the fight's end), and the deaths by the enemy ability whose hit killed the hero.
  `PartyDeaths` has each other member's deaths a fight, and the share of fights with every member dead at one time.
- **Health.** `HealthTimeline` has the hero's health share at the start of each second: the mean and the 10th percentile
  over the run's first 100 fights.
- **The party.** A sim in which other members take hits has `PartyDamageTaken`, a row for each enemy ability over every
  member and a row for each member, and `MeanPartyDtps`, the amount every member takes a second, the hero's among it.
- **The typical fight** has its hits on the hero (`HitsTaken`), its heals and absorbs (`Heals`) and its deaths
  (`DeathEvents`) in order, beside its casts and hits.

Each value a second is the total over the fights' seconds. The command line's text summary has the DTPS with its Normal,
Absorbed and Blocked or Staggered, Mitigated % and Active %, the HPS, overheal,
HPS by target, absorb, deaths and tank lines, and the DTPS of each enemy ability, for a result with them.

### External healing required

A sim of a hero with role tank and `incoming_damage=true` has EHRPS, external healing required a second as
FellowshipLogs has it. Lower is better. In a tank's sim no other player's absorb takes damage, so a fight's
EHR is its health lost less its own effective heals: its death-prevention heals, its heals before boss mechanics, its
refills after a counted death, the overkill of the hits that caused those deaths, and the health it ended the fight
below its start.

- **The rule**. No party member heals the tank, and its own heals restore its missing health; a heal on a
  full tank is overhealing. A hit that would take the tank to 0 health or below leaves it at a random 30% to 70% of its
  max health instead. The heal is that health less the health the hit would have left. The tank's own effects that
  keep it from death come first. The heal raises the tank's health-changed hooks and is in no healing row.
- **Lethal tank busters**. A boss mechanic is a kind of the damage pattern with phase `boss`, target `tank`,
  no period and a preset with no dodge (in the built-in pattern, `boss_tank_buster_physical`, `boss_tank_buster_magic`
  and `boss_spell_tank`). A boss mechanic whose hit, after the tank's mitigation and own absorbs, is at least the tank's health is a
  lethal tank buster: it leaves the tank at 30% to 70% of its health as any lethal hit does, and the tank section counts
  it a fight by the hit's ability.
- **The one death: a missed defensive**. A lethal tank buster is a death when the tank can cast one
  of its own defensives at the hit (a charge of its cooldown and its resource cost) and it is off, and the hit under
  that defensive would have left the tank alive. A defensive is an ability of the hero with a cooldown or a resource
  cost whose game data effects lower its incoming damage or absorb it, or with its own effect on a hit in the hero's code
  (Helena's Grand Melee, Siegebreaker and Shield Slam with an Empowered Shield Slam stack, Meiko's Stone Shield and Twin
  Souls: Bulwark, Xavian's Solar Shield, Shining Halo and Decree of the Sun). The death ends
  the tank's cast, absorbs and auras as any death does, and `Deaths` counts it with its time and ability, and the tank
  section with the defensive. At the same time the tank returns at full health and fights on. The return is no heal:
  it is in no healing row, no HPS and no external healing. `deaths=false` heals this hit like any other.
- **The heal before a boss mechanic**. At each hit of a boss mechanic, before its damage, the tank is healed
  to full health: the logged tank is at full health just before 80% of the boss tank busters of patch 5.2.0. The heal is
  external healing, raises the tank's health-changed hooks and is in no healing row.
- **The external healing.** A fight's external healing is the sum of its death-prevention heals and its heals before boss mechanics. `MeanExternalHealingRequired` is
  the mean over the fights of each fight's external healing over its seconds, and `MeanExternalHealingRequiredShare`
  the mean of each fight's external healing over its damage taken after mitigation and the tank's own absorbs; each has
  its standard deviation. `ExternalHealingTimeline` has the mean external healing at each second over the fights going
  then.
- **`target_error`** reads EHRPS: its margin is 1.96 standard errors of the fights' EHRPS over the larger of
  its mean and 1% of `MeanUnmitigatedDtps`.

Every other sim has each of these members null. The command line's text summary has EHRPS, its Mitigated %, the
death-prevention healing, the lethal tank busters a fight and the deaths by ability and by defensive ready. Every margin
of a tank's sim is that of EHRPS.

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
Each sim setting option is a line added at the end of the profile, so it replaces the profile's own line for that
setting. `simfell --help` writes the options with their descriptions. The options are the following:

- `--profile <file>`: the profile to sim (required). Give it once for each profile to sim
  [two or more profiles](#two-or-more-profiles)
- `--iterations <n>`: fights (default 100 for a profile with no sim settings). With `--target-error`, the most fights
  (default 1,000,000)
- `--target-error <pct>`: ends the sim once the margin of error of the mean DPS at 95% confidence is below this percent
  of the mean, checked from 100 fights on (default 0: every iteration)
- `--duration <seconds>`: length of each fight of training dummies (default 300)
- `--dungeon <name|file>`: fights of a dungeon, built in (`Default`) or a dungeon `.simc` file; its pulls set the enemies and its time limit the longest fight. Without it, the fights are training dummies
- `--targets <n>`: training dummies in each fight (default 1)
- `--seed <n>`: seed of the first fight; fight i has seed + i (default 1)
- `--threads <n>`: most threads the fights use (default 80% of the logical processors)
- `--reactions <on|off>`: a player's reaction time before the cast after a channel, as in the combat logs (default
  `on`). With `off`, the hero casts the moment a channel ends
- `--proc-reaction <ms>`: milliseconds a proc's gain takes to reach the action list (default 300)
- `--import-fight <file>`: the dungeon, party and damage pattern of a whole-fight file, as the profile's character
  playing as `--player` ([Import a logged fight](#import-a-logged-fight)). They replace the profile's dungeon,
  `party_member` and `incoming_hit` lines, and the other options are lines after them. `--dungeon` with it is a usage
  error
- `--player <id|name>`: the player of `--import-fight`'s fight, by actor ID or name (required with `--import-fight`)
- `--print-profile`: writes the profile the sim runs to stdout, options and imported lines included, and runs no sim
- `--format <text|json|html>`: a text summary, the `SimResult` record as JSON, or an HTML page (default `text`)
- `--output <file>`: the file the result is written to, in a folder created when it does not exist (default: stdout)
- `-h`, `--help`, `-?`: writes the options with their descriptions and runs no sim

`simfell`'s command line is a [System.CommandLine](https://learn.microsoft.com/dotnet/standard/commandline/syntax) root
command. An option's value follows its name after a space, `=` or `:` (`--iterations 1000`, `--iterations=1000`). The
options are in any order. An option given twice has its last value, and each `--profile` is one more profile. A number
has a `.` for its decimal point on every machine (`--duration 90.5`). A value starting with `@` is the value as written
(`--profile @x.simc` is the file `@x.simc`).

A usage error writes each of its problems to stderr, then `Run simfell --help for the options.`, and runs no sim: an
unknown option or argument, an option with no value, a value outside its option's rule (`--iterations 0`,
`--format xml`), a command line with no `--profile`, and a rule between options (`--import-fight` with no `--player`).

The exit code is 0 for a finished run, 1 for a profile, a fight or a sim the engine refuses and for a missing file, 2
for a usage error, and 130 for a run cancelled with Ctrl+C.

A tank's sim of a logged fight, its profile saved to edit its pattern:

```
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile data/profiles/Xavian/PROFILE.simc --import-fight data/fights/REPORT_fightN.raw.json --player NAME --print-profile > imported.simc
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile imported.simc --iterations 100
```

Replace `PROFILE`, `REPORT_fightN` and `NAME` with your profile, the fight's file and the logged player's name.

## Two or more profiles

```
dotnet run --project src/FellowshipSim.Cli -c Release -- --profile profiles/winter-reset/winter-reset_rime.simc --profile profiles/winter-reset/winter-reset_xavian.simc --dungeon Default --iterations 1000 --threads 4
```

With two or more `--profile` options, `simfell` sims the profiles in turn, each as its own sim with the same options, so
a profile's row has the numbers of `simfell --profile <file>` with those options. The result is one row for each
profile. Progress on stderr names the profile and its place in the run, and Ctrl+C cancels the run (exit code 130).
`--import-fight`, `--player` and `--print-profile` are options of one profile, and a usage error with two or more.
A profile with no `actions` line sims with its hero's built-in `Default` action list.

`--format` is the result's format:

- `text` (the default): a table with a row for each profile, highest DPS first: hero, role, DPS, HPS and DTPS, with `-`
  in place of a missing HPS or DTPS.
- `json`: the `SimProfileReport` record. Each row has its hero, role, colour, portrait, profile name, DPS and its margin
  of error, HPS, DTPS, iterations and the whole profile text of its sim.
- `html`: one HTML file with a bar chart for each stat, then a table with each row's role, profile name, DPS and its
  margin of error, HPS, DTPS, iterations and profile text. A bar's tooltip has the spread of the profile's fights, and a
  click on a bar or a hero opens the profile's sim report, at the page's address with `#<profile name>`. One profile with
  `--format html` is the page with its one row.

`--output <file>` writes the result to a file.

**Rows.** The rows are the profiles given, and two profiles of one hero are two rows. A row's profile text is the
file's text, then its hero's `Default` action list when the file has no `actions` line, then the options' lines, then a line for each command-line default in use (`iterations=100`). A sim of that
text has the row's numbers. A row's name is its hero. Two rows of one hero also have their profile's name, the name on
the profile's hero line (`rime="winter-reset_rime"`).

**Bars.** One sim of a profile gives every bar of its row, so a tank's DPS, HPS and DTPS come from the same fights.

- **Damage per second** (`SimResult.MeanDps`): a bar for each row, highest first.
- **Healing per second** (`MeanHps`): a bar for each healer and for each tank, highest first in each group. A healer's
  or a tank's profile has HPS unless it has the line `incoming_damage=false`.
- **Damage taken per second** (`Dtps.Dtps`): a bar for each tank, lowest first. A bar's tooltip has its
  Normal, Absorbed, Blocked or Staggered, Mitigated % and EHRPS.

The table has each row's DPS and HPS, and for a tank its DTPS, Mitigated % and EHRPS; the command line's table has the
same columns.

The page's head has the fight, the iterations, the target error and the seed where every row has the same one.

### The profiles folder

`profiles/<patch>/<patch>_<hero>.simc` is a profile of a hero for a patch, as SimulationCraft's `profiles/` folder.
`profiles/winter-reset/` has the Winter Reset's profiles (patch 5.2.0), one for each hero: `winter-reset_rime.simc`, `winter-reset_xavian.simc`
and the rest. Each file has the character's lines alone: stats, talents, traits, blessings and gear. Its sim has its
hero's built-in `Default` action list, the built-in `Default` dungeon (`--dungeon Default`), and for a tank or a healer
incoming damage, on by default, with the standard party (`StandardParty`) and the default damage pattern
(`DamagePatternDefaults`). The profile's name is the file's name without its extension.

Every file of a folder sims the same dungeon, so the rows of a folder's profiles compare. Every file of the folder in one
run, in bash:

```
profiles=()
for file in profiles/winter-reset/*.simc; do profiles+=(--profile "$file"); done
dotnet run --project src/FellowshipSim.Cli -c Release -- "${profiles[@]}" --dungeon Default --iterations 1000 --threads 4 --format html --output winter-reset.html
```

### The reports folder

`reports/<patch>.html` and `reports/<patch>.json` are the report of `profiles/<patch>/`: the page and the
`SimProfileReport` record of every file of the folder, at 5,000 iterations and 4 threads. `reports/winter-reset.html` and
`reports/winter-reset.json` are the Winter Reset's. `reports/` is git-ignored.

`tools/write-reports.sh <patch>` writes both files of a patch, in Git Bash or on Linux. It sims the folder once for each
file:

```
tools/write-reports.sh winter-reset
```

A new patch's report is the same command with the name of its `profiles/` folder.

The reports are published at https://simfelldev.github.io/SimFell/reports/, the repository's GitHub Pages site. That
landing page has three parts:

- **Header**: links to SimFell, its features page, this page, the issues and the repository.
- **Welcome**: SimFell in two sentences, the content of a report, the `profiles/` folder of each report, and a request
  to open an issue about a profile or a number that looks wrong.
- **Sim results**: the reports by patch, newest patch first. Each report has its name (`winter-reset`) as a heading and one link
  to its page. The link's text is the report's count of heroes and its fight (`12 heroes, Default, Eternal 40`), and
  the line under it has the iterations and the day of the sim.

Every fact of a link comes from the report's record, `reports/<patch>.json`: the patch, the rows' heroes, the fight
and the iterations every row has (`SimProfileReportHead`), and the day of `createdAt`. A new folder of `profiles/` has
its report on the landing page after the next run of the Reports workflow.

The Reports workflow (`.github/workflows/reports.yml`) runs `tools/write-reports.sh` for each folder of `profiles/`, then
writes and deploys the site. It runs on a push to `main` with a change to `profiles/`, to a project of the CLI's build,
to `tools/write-reports.sh`, to `tools/reports-index.cs` or to the workflow's file, and from Actions > Reports > Run
workflow. Each run's `reports` artifact has its `reports/` folder.

`tools/reports-index.cs` writes the site's folder: a copy of each report's page `reports/<patch>.html`, the landing
page `reports/index.html`, and a root `index.html` leading to `reports/`. The same folder on your machine, after
`tools/write-reports.sh`:

```
dotnet run tools/reports-index.cs -- site
```

The tool stops with an error when the folder named has a `reports/` folder already, when `reports/` has a file other
than a report's page and record, or when a report has no row for a file of its `profiles/` folder.
