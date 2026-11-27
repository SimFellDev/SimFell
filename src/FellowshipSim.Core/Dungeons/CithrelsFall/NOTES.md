# Cithrel: mechanics in the combat logs

Cithrel is creature 170 (`FK_BossElfDragon`), the final boss of Cithrel's Fall. The 10 whole-fight files with Cithrel are at
difficulties 29 to 47. `data/research/tank-healer/wp18/cithrel.cs` prints each fight's casts, and `cithrel.txt` is its
output. Times are seconds from Cithrel's first damage event.

## Prvc4XmbdHBaVRKy fight 12 (difficulty 44, Helena the tank)

| Ability | Casts (begincast for a cast, cast for an instant) | Target |
| --- | --- | --- |
| Breath of Al'zerac (763) | 12.0, 37.0, 62.0, 87.1; in Enraged 99.3, 119.3, 139.3, 159.4, 180.4, 202.1 | Helena |
| Path to Oblivion (764) | 18.1, 41.2, 65.6; in Enraged 104.4, 126.3, 148.2, 170.1, 192.0, 213.9 | a member that is no tank |
| Maelstrom (759) | 25.0, 50.0, 75.0; in Enraged 113.3, 133.8, 154.3, 174.8, 195.3 | none |
| Bloodhunter's Mark (71) | 48.1, 73.1; in Enraged 110.8, 130.8, 150.9, 172.4, 194.3 | a random member |
| Bloodhunt (761) | 53.6, 78.6; in Enraged 115.3, 135.9, 156.4, 177.0, 198.8 | none |
| Draconic Frenzy (765) | 90.6 (health 49.0%) | none |

Cithrel dies at 214.9 s.

## Rules

- **Breath, Maelstrom, Mark, Bloodhunt and Frenzy start their cooldowns at their cast's start.** Breath begins each 25.0 s
  in the default phase and each 20.0 s in Enraged, with its 1.5 s cast inside the cooldown. Path to Oblivion starts its
  cooldown at its cast's end: 21.1 + 20 = 41.1 against 41.2. The graphs commit Breath, Maelstrom, Mark, Bloodhunt and
  Frenzy before their casts, and Path from its cast's end.
- **Breath holds Cithrel for 2 s after its cast.** Path to Oblivion is ready at 64.2 s and begins at 65.6 s, 3.5 s after the
  Breath of 62.0 s (Prvc4XmbdHBaVRKy fight 12, Fc8v6yWxD14GQMnV fight 19).
- **Bloodhunt casts 5.5 s after each Mark, and 4.5 s in Enraged.** These are the slot's initial cooldowns, from the Mark's
  cast. In D1fBhVPkwYKXWbpr fight 1 a Mark of 72.8 s precedes the Frenzy of 74.5 s. Its Bloodhunt casts at 81.7 s, 4.5 s
  after the Enraged phase begins (77.2 s).
- **Draconic Frenzy casts as Cithrel's health falls under 50%, once the ability in progress ends.** Cithrel's health is
  49.0% to 50.0% at Frenzy's begincast in every fight. Frenzy follows a Path to Oblivion's cast end at once in
  Hzc78X3TFPvMVnhb fight 3 (68.3 s), PFtrX9RZJxmv1QfT fight 2 (93.3 s) and qrdKLXWa4yR81gHk fight 2 (93.6 s).
- **The Enraged phase begins 0.7 s after Frenzy's cast end.** Each Enraged slot's first cast is its initial cooldown
  later: Breath at +6, Path at +11, Mark at +17.5 and Maelstrom at +20. In Prvc4XmbdHBaVRKy fight 12 the cast ends at
  92.6 s, so the phase begins at 93.3 s, and Breath is at 99.3 s, Path at 104.4 s, Mark at 110.8 s and Maelstrom at
  113.3 s.
- **Casts are 30% faster in Enraged.** Path to Oblivion's 3 s cast takes 2.3 s and Breath's 1.5 s takes 1.2 s. The slot
  timers keep their seconds.
- **Breath hits the tank, and Path to Oblivion a member that is no tank.** Maelstrom and Bloodhunt have no target in the
  log.

## Health

Cithrel's health in the logs falls faster before 50% than after: 50.7% at 87.1 s of 214.9 s in Prvc4XmbdHBaVRKy fight 12.
A dungeon text's enemy loses health in a straight line to its `dies`, so a sim's Frenzy comes at half of that time.
`CithrelScriptTests` lists the log's Frenzy, the sim's half-health time and the sim's Frenzy for each fight.

# Cithrel's Fall: the other enemies in the combat logs

The 10 whole-fight files of Cithrel's Fall (difficulties 29 to 47). The scripts and their output are in
`data/research/tank-healer/wp16-cithrels-fall/`: `autogap.cs` (an auto attack's intervals), `autodebuff.cs` (the auras on
an enemy in its long and short intervals), `auratiming.cs` (an aura's times on an enemy against its casts), `hitshare.cs`
and `tickshare.cs` (an area ability's members by cast or tick), `hitshare_cf.txt`.

## Auto attacks

- **The tanks' Al'zerac's Shackle slows the auto attacks.** An auto attack of 2.5 s casts each 2.505 s, and each 4.175 s
  under Shackle's Slow (effect 66, AttackSpeed 0.6): Blade of Cithrel 1,407 and 549 intervals, Ravenous Brood (Ruins of
  Regath) 364 and 486. Slow is on in 475 of the 491 Ravenous Brood intervals of 4.0 to 4.5 s.
- **Raging Ice Elemental, Ancient Koros and Cithrel are not slowed.** Their passive 142 (`GE_CCImmune`) refuses effect 66,
  a crowd control effect; the Slow's damage, effect 65, lands. Raging Ice Elemental has 1,176 of 1,211 intervals at 2.505 s.
- **Haste shortens an auto attack.** Blade of Cithrel's Enraged (Haste +0.35) gives 464 intervals at 1.871 s; Cithrel's
  Enraged phase (haste 0.3) gives its 2.2 s Attack 189 intervals at 1.703 s.
- Many long intervals of the melee enemies have the enemy over 500 units from its target (324 of 780 of Blade of Cithrel's
  with positions): the enemy moves to its target.
- **An ability holds the auto attack to its end.** Each skill's graph blocks `AbilityType.AutoAttack` while it is active,
  and a `WaitDelayCR` after its hits keeps it active (`EnemyAbilityTuning`'s end delays). Where the auto attack was ready,
  the next one comes after the ability's cast event at its end delay's 10th percentile: Ice Spike 3.31 s (the cast event
  is at its start, 2.0 + 1.3), Shattering Barrier 0.60 s, Ice Breaker 1.27 s, Razor Trap 1.34 s, Betrayer's Arrow 1.24 s,
  Calamitous Fracture 1.20 s, Shatterstrike 1.50 s, Coldheart Poison 0.91 s. The medians are 0.3 to 1.4 s later: the enemy
  turns and moves back to its target. `data/research/tank-healer/enemy-residue/` has `around.cs` and its output.
- **Players' stuns stop the auto attacks.** Of the auras on these enemies, a stun, Web Crack, Intimidate and Grappling Arrow
  have no auto attack in their time (Xavian's Stunned 4 autos in 799 s, Meiko's 1 in 554 s). They hold 1% to 3% of a
  creature's time in combat.
- **The rest of the auto attacks' lost time is movement and target changes.** Ice Shardling (161), Eldrin Swordsman and
  Frozen Remnant cast no other ability, and 9% to 13% of their time is in long intervals with no stun: the enemy moved
  over 150 units, or its target changed (`autos.cs`).

## Blade of Cithrel's Slicing Blades (737)

- **A full channel hits a member 8 times**, at 0.0, 0.5 ... 3.5 s after the cast event (its graph's `TickImmediately`);
  the sim has 7 ticks. A channel hits its most-hit member 5.00 times on average with no stun and no death (405 casts).
- **A stun ends the channel.** 93 of 524 casts have a player's stun on the Blade in the channel, at a median 1.40 s into
  it, and none of them hits after the stun (`ticks.cs`).

## Blade of Cithrel (166)

- **Enrage at 30% health.** Enraged (1000894) lands on the Blade at 27% to 30% health, once, and stays to its death. Its
  casts take 1 / 1.35 of their seconds after it (Slicing Blades and Ice Breaker 1.5 s to 1.13 s). No player has 1000894.
- **Ice Breaker hits its target in 145 of 472 casts** and each other member in 23 of 1,416 chances.

## Area abilities: the picked member and the others

The picked member is the cast event's target, the tank for an ability with no target rule. A channel's shares are by tick.

| Ability | Picked member | Each other member |
| --- | --- | --- |
| Calamitous Fracture (754), hits up to 6 s after the cast | 50 of 84 casts | 16 of 252 |
| Ice Spike (720), hits up to 6 s after the cast | 14 of 216 | 11 of 648 |
| Ice Breaker (738) | 145 of 472 | 23 of 1,416 |
| Cold-blooded Twist (747) | 31 of 239 | 12 of 717 |
| Volatile Orb (757), hits up to 3 s after the cast | 3 of 108 | 2 of 324 |
| Rapid Fire (724), 10 ticks | 350 of 1,380 ticks | 77 of 4,140 |
| Rune of Detonation (730), 6 ticks, no rule | 28 of 576, every member | |

## Casts ended with no cast and no interrupt (the party's crowd control)

A begincast with no completing `cast` and no `interrupt` before the instance's next begincast or death is a silent end.
`data/research/tank-healer/wp16-empyrean-sands/scripts/cc.cs` over the 10 files, 3 s windows (`cc_cf.txt`): 274 silent
ends. By ability, the silent ends and those with a player's stun, root, pull or freeze on the instance in the cast:

| Ability | Silent ends | With crowd control |
| --- | --- | --- |
| Shattering Barrier (734) | 68 | 39 |
| Slicing Blades (737) | 44 | 30 |
| Ice Breaker (738) | 34 | 21 |
| Brine Bolt (217) | 29 | 14 |
| Rapid Fire (724) | 28 | 20 |
| Icy Annihilation (218) | 19 | 8 |
| Arcane Strike (731) | 15 | 9 |
| Ice Bolt (741) | 15 | 7 |
| Coldheart Poison (66) | 13 | 6 |
| Drain Life (744) | 6 | 3 |
| Glacial Slam (2086) | 2 | 0 |
| Temporal Manipulation (64) | 1 | 0 |

The tank's own interrupts are in the logs and not in the measure's sim, whose hero interrupts nothing.

## Enemies' buffs

- Eldrin Chronomancer's Temporal Manipulation (833, Haste +0.2) lands on enemies alone (YC861NTRgLbmw4Qa fight 31, 15).

## Hit sizes by the tank's hero

At difficulty 44 the term (the log's median hit over the sim's raw hit) of one hit is about 1.12 with Helena and 1.03 with
Meiko (Cithrel's Attack 1.122 and 1.027, Breath of Al'zerac 1.119 and 1.011; Hzc78X3TFPvMVnhb fight 3 and
PFtrX9RZJxmv1QfT fight 2 have Meiko, Prvc4XmbdHBaVRKy fight 12 and xkGbdm8aNDwTcgjF fight 17 Helena): a factor of about 0.91
on the enemies' hits with Meiko tanking, the hero's (WP14), not the creatures'. No creature value is tuned to it.
