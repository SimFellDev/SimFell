# Empyrean Sands: mechanics in the combat logs

The 7 whole-fight files of Empyrean Sands at difficulties 33, 46 and 48 are 7Zmfx9gq6HjvThzc fight 2, b649dhNptyW132Tm
fight 5, d1LvbCpBWXRM8Hcm fight 14, dBgbn8wD1RxL7Kma fight 9, GXFz3pZ94aQr2chV fight 3, WcTBrQNX46m9axqP fight 12 and
xkGbdm8aNDwTcgjF fight 2. Y4wpb2f3gc8LqJDX fight 14 has `dungeonstart` level 82 and the measure leaves it out.
`data/research/tank-healer/wp16-empyrean-sands/scripts/` has the scripts: `events.cs` writes each file's NPC events as a
TSV, `abilities.cs` counts each ability's casts, hits and members, and `stops.cs` counts the interrupts by role.

## Auto attacks

- **An ability holds the auto attack to its end** (`EnemyAbilityTuning`'s end delays, from the abilities' graphs). Where
  the auto attack was ready, the next one comes 0.33 s (10th percentile) after Twisting Slice's cast end, its end delay
  0.3 s, and 2.03 s after Rabid Leap's cast, its landing at 0.8 s and its end delay 1.0 s.
- **Ravenous Brood's Rabid Leap jumps to a member that is no tank**, and the Brood moves back to the tank after it: the
  median next auto attack is 3.14 s after the leap's cast.
- **Large Chicken's Peck is most of the physical damage the sim lacks.** Peck is physical (master data type 1). It hits
  the tank 1,942 a second over the files, against the tank's physical shortfall of 2,250 a second in the measure. A party
  member's relic polymorphs an enemy into the chicken. Creature 278 has no slot in the export.

## Sin-Magir (87)

Times in dBgbn8wD1RxL7Kma fight 9 are seconds from Sin-Magir's first damage event (299.083 s). The encounter has one phase.

| Ability | Begincasts | Target |
| --- | --- | --- |
| Lunar Soulsear (458) | 9.7, 40.0, 70.2, 100.3 | the tank |
| Penumbra (460) | 24.7, 27.2, 29.7; 84.8, 87.3, 89.8 | none |
| Ruinous Starfall (456) | 32.7, 92.8 | none |

- **Lunar Soulsear casts each 30.0 s**: its 2 s cast, then its 28 s cooldown. Its channel hits the tank 7 times, one
  each 0.5 s (log ID 458), 283 hits of 294 ticks over the 7 files. No member takes 1002442: that effect hits Ruinous Stars.
- **Penumbra casts three times back to back, each 2.5 s, and Ruinous Starfall begins 0.5 s after the third.** The first
  Penumbras of two cycles are 60.1 s apart. Penumbra hits 1 member in 58 casts: the party stands outside its circle and
  inside its ring.
- **Ruinous Starfall spawns 10 Ruinous Stars at its cast end**, each beginning Darkstar Ruin's 30 s cast.
- **Celestial Burst (457)**, Sin-Magir's passive, hits 52 times over the 7 files, 1.04 members a hit. It has no slot.

## Ruinous Star (264)

- **A star erupts as the party kills it**: Darkstar Ruin hits all 4 members (140 eruptions, 3.99 members each) at the
  star's last event, 5.9 s or more after its spawn, and Sin-Magir gives each member a stack of Orb Energy (1002437).
- Of the 190 stars, 125 erupt at a kill and 15 at their cast's end 30 s after their spawn. 35 more end at a cast's end with
  no hit of their own, and 15 have no event after their begincast.

## Area abilities

| Ability | Hits | Chances |
| --- | --- | --- |
| Whirlwind (781), the tank | 214 | 280 ticks |
| Whirlwind (781), each non-tank | 17 | 840 |
| Charge (780), its target | 3 | 45 casts |
| Decimate (1641), the tank | 13 | 14 casts |
| Decimate (1641), each non-tank | 18 | 42 |
| Crescent Cleave (785) | 0 | 13 casts |
| Twisting Slice (2192), its target | 41 | 235 casts |
| Twisting Slice (2192), each other member | 21 | 705 |
| Winter Cataclysm (1834), the tank | 12 | 48 ticks |
| Winter Cataclysm (1834), each non-tank | 6 | 144 |
| Freezing Sleet (1833), each non-tank | 40 | 39 |

## Dots and effects

- **Rabid Leap's dot (1003355) ticks 235 times over 607 landings**, 0.39 a landing: it stops at the member's full health.
  No 1003063 or 1003064 occurs.
- **Collapsing Star's dot (1000946) is dispelled about 0.8 s after each of its 54 applications**, before its first tick at
  3 s: 7 ticks in all. No Wither (1001015) occurs.
- No Charge Bleeding (1000958), Charge Stun (1000956) or Orb Corruption (1000526) occurs.

## Stopped casts

| Ability | Begun | DPS interrupts | Median seconds into the cast |
| --- | --- | --- | --- |
| Sinnari's Wrath (1618) | 74 | 24 | 1.23 |
| Piercing Howl (2039) | 81 | 30 | 1.60 |
| Frenzy (2042) | 242 | 58 | 1.80 |
| Malice Bolt (2206) | 34 | 9 | 1.40 |
| Blood Bolt (2106) | 35 | 7 | 1.49 |

Sinnari's Wrath never completes: the tank interrupts 33 casts and the DPS heroes 24.

- **The party's crowd control stops casts with no interrupt event.** 19 Piercing Howls and 58 Frenzies end with no cast
  and no interrupt before the instance's next begincast. 53 of these 77 have a player's stun, Web Crack, Grappling Arrow or
  Shackle Freeze on the instance in the cast's 3 s, against 8 of the 221 completed or interrupted casts. The next begincast
  comes at the slot's CC cooldown: 25.8 s or more for Piercing Howl (25) and 9.1 s or more for Frenzy (9).

## Crimson Zealot (333)

- **Frenzy buffs the enemies in combat, not the party**: 1,124 applications of 1003058 on enemies after 88 completed casts,
  12.8 a cast, one stack, 8 s each. 18% of Ravenous Brood's Attacks land under it. Those read 1.18 to 1.26 of the others
  (d1LvbCpBWXRM8Hcm fight 14: 40,511 against 32,184).

## The party

- **In the two fights with Meiko tanking, the enemies' hits are about 0.91 of the other fights' at the same difficulty**:
  Ravenous Brood's Attack 0.913 and 0.915, Acolyte of Sinnari's 0.894 and 0.920, and Rabid Leap, which hits no tank, 0.944
  and 0.921 (7Zmfx9gq6HjvThzc fight 2, GXFz3pZ94aQr2chV fight 3).

## Stalking Grim (332)

- **Blood Scent (1003045) gains a stack at each death of an enemy in combat with the Grim**: d1LvbCpBWXRM8Hcm fight 14 has
  a Lost Soul's death at 114.413 s and the stack at 114.414 s. The Grim's hits grow with its stacks: its Attack's
  difficulty term is 1.07 to 1.40 by fight.

## Large Chicken (278)

- **A Large Chicken is an enemy a party member's relic polymorph turned into one** (`GA_RelicPower_PolymorphTargetWithSharedCharges`).
  It hits the tank with Peck (1002137), 344 hits in 6 files, 24k to 30k unmitigated at difficulty 46. The Codex export
  has no ability of it.
