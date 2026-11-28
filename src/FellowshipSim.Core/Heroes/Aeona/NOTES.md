# Aeona: what the combat logs show

The slices are the nine Aeona players' fights in `data/fights` (patch 0.5.0.0): 3ZFzwxmn4JaYqR12 fights 1 and 3,
HgamNcX24tJ3qVQA fight 21, Hzc78X3TFPvMVnhb fight 3, n7zxK8harZT2wjDB fight 9, PFtrX9RZJxmv1QfT fight 2, WcTBrQNX46m9axqP
fights 7 and 12, and zgxBpVKw2m71cDdk fight 5. Every one of them wears Timeweaver Dress (Chrono Trigger).

## Resources

- Mana is resource type 1 and Chrona type 2, both in hundredths (144000 and 10000 at most).
- Mana regenerates 7.2 a second in combat (1440 × 0.0005 every 0.1 s). Time Shard costs 1 Mana.
- Each cast has a `fake: true` copy in the log. Cast counts are of the other copy.

## Aura of Deferred Fate and Stagger

- The staggered part of a hit is an `absorbed` event of 1002739: 0.300 of the hit's `amount` and that part (median of
  1,521 hits in PFtrX9RZJxmv1QfT fight 2 and 967 in WcTBrQNX46m9axqP fight 12). A hit the other absorbs take whole has a part of 0.
- On Aeona's own hits the part is an `absorbed` event of 1002739 with Aeona as its source, outside the hit's `amount`. With
  no pool left it is 0.300 of the hit's H before it: `amount` less the absorbs' parts, plus the part (652 hits with Stagger
  alone, 787 with absorbs, over the Aeona slices of patch 0.5.1.0). 2,492 of the 2,494 hits that left a pool have no part
  (`AeonaOwnStaggerLogTests`): the 2 others are 2FWA9pVC1MjLKTzv fight 3 at 445.478 s and B8djLF1Gp9qbyzNx fight 23 at
  774.630 s.
- The part stays 0.300 with the Stagger past 60% of max health. The ticks then deal a fifth of the capped Stagger
  (PFtrX9RZJxmv1QfT fight 2, player 22, from 112.483 s on).
- The Stagger ticks (1002696, the member's damage on itself) come every 3.005 s (median), on a clock of the member's own.
  A part of x with a share f of a period to the next tick deals f × x / (4 + f) there and x / (4 + f) at each of the four
  ticks after it: 3771 at 181.985 s ticks 10 at 182.018 s and 940 four times; 6689 at 195.440 s ticks 777 at 197.041 s
  and 1478 four times (WcTBrQNX46m9axqP fight 12, player 66).
- A death empties the Stagger: after the death at 139.176 s the ticks of a Stagger of 16,794 are 0 until the next hit
  (WcTBrQNX46m9axqP fight 12, player 68).
- The ticks are much less than the parts: Amend Fate and Restore Continuity cleanse most of the Stagger. PFtrX9RZJxmv1QfT
  fight 2, player 22: 432,981 staggered and 134,211 ticked.

## Relay

- A Relay heal is the hit's damage × 1.000, and × 1.100 with Vestige of Eternity (HgamNcX24tJ3qVQA fight 21,
  PFtrX9RZJxmv1QfT fight 2). No relay heal crits.
- Oblivion's Mass Relay heals 4 members for 0.5 of its damage (0.55 with Vestige of Eternity).
- With Karmic Dispersion, Entropy's Claim's ticks heal 4 members for 0.500 of their damage, with no 1.1 (3ZFzwxmn4JaYqR12
  fight 1: 3,084 heals of 1876).
- Erasure's ticks (1002735) relay under Oblivion's ID 1970, Entropic Burst's (1002819) under Entropy's Claim's 1876, and
  Echoes of Ruin's damage over time under 1887, each tick its own heal.
- An enhanced Time Shard (Continuum Shift) heals each of the 4 members 1.1 × its damage with Vestige of Eternity
  (47,798 healing 52,577 each, PFtrX9RZJxmv1QfT fight 2 @ 23.983).

## Abilities

- Unfolding Doom's debuff (1002624, × 1.2) comes with its own hit: a first cast's hit has none of it (1959 of unmitigated
  1959) and a refreshing cast's has (4591 of 3826). With Chrono Trigger it lasts 15000 ms.
- Entropy's Claim (1002603) ticks at its application: 505 of 505 applications over the nine slices have a tick 0.033 to
  0.034 s on (median), and the next ticks a period apart from it (PFtrX9RZJxmv1QfT fight 2 @ 24.820: 24.856, 25.554,
  26.254). No application of Echoes of Ruin (1002616, 618) or Entropic Burst (1002819, 191 in n7zxK8harZT2wjDB fight 9) has
  a tick within 0.1 s.
- Entropic Burst (1002819) has one stack count per Aeona on each enemy, up to 10: the `stack` of its `applydebuffstack`
  lines, 1 at `applydebuff`. Each tick is the count times one stack. Over the six Aeona slices of patch 0.5.1.0 with the
  talent (c6ga1PKVfJNb2yHA fight 1, dA8yNqRDHchtX2xG fight 5, yVBhPHxX6dRzAnrY fights 7 and 11, R4qPL2nV7zcCrKwa fight 2,
  wBftpWMNTqLF2VZR fight 19), the exact replay's ticks at the log's stack over the log's have a median of 0.9959 (44,127
  ticks), and of 0.9955 to 1.0025 at each stack 1 to 10 against the other ticks of their eruption
  (`EntropicBurstLogTests`).
- The enemies of one Entropic Burst eruption share its falloff, Intellect and DamageScale: each of its application lines
  sets every stack's. Each eruption has one application line on each enemy it reaches, within 5 ms, and the falloff is
  sqrt(5/N) for those N lines. The replay takes an eruption's enemies from these lines (`LoggedApplications`): the engine's
  stack is the log's on 49,761 paired ticks, against 44,127 with the nearest group of tick hits.
- Every removal of an Entropy's Claim instance erupts in the same millisecond at a full duration (76/76, 111/111, 141/141,
  63/63, 67/67, 141/141 and 26/26 over seven slices), and 42 of 49 removals at the target's death erupt. A removal at
  the target's death with no other enemy alive within 800 has no application line (12 of 90 in the logs), and a replay's
  eruption there reaches no enemy.
- Every source value of an Entropic Burst tick is the latest eruption's on that enemy: Intellect, DamageScale, Expertise,
  BalancingDamageAura, crit chance and crit power (game data, binary). The crit and spread rolls and the target's values
  are each tick's.
- Temporal Barrage fires 5 bolts a cast: the first 0.43 to 0.70 s after the cast, the rest a hasted 0.5 s apart
  (3ZFzwxmn4JaYqR12 fight 1 @ 31.034, 48.267, 58.617, 67.538).
- Chrono Trigger's tick rate is on every enemy's Echoes of Ruin while an enemy has Unfolding Doom, and the running ticks
  change rate at the debuff's start and end: Doom on 12.1 from 21.314 to 36.343 s, Echoes of Ruin on 12.1, 15.2 and 17.1
  ticking 1.40 to 1.51 s apart on all three to 35.007 s, then 1.60 s and 2.04 to 2.11 s apart (PFtrX9RZJxmv1QfT fight 2).
- An Echoes of Ruin refresh (1002616) adds the time left or 30% of 21 s, whichever is less: 320 of 320 refreshdebuff events
  over six slices (PFtrX9RZJxmv1QfT fight 2 @ 79.176: 5,661 ms left, 26,661 ms; @ 93.512: 6,664 ms left, 27,300 ms).
- Every cast of Temporal Barrage (772) and Twilight Skybolt (830) names target -1 over the nine slices. A cast that heals has
  heals of its ID and no hit of it: 87 Barrage casts (3 to 5 heals each) and 77 Skybolt casts. A damaging Barrage's Relay
  heals of 1926 come in the frame of each bolt's hit (PFtrX9RZJxmv1QfT fight 2 @ 16.270: 767 healed, 697 dealt). The replay
  casts a healing one on the member it heals (`LoggedHealCasts`).
- Amend Fate's cast names no target; its heal of 1964 on the member comes in the same millisecond.
- Restore Continuity heals the members with Stagger (two at PFtrX9RZJxmv1QfT fight 2 @ 42.585).
- Under Epoch Break's pause (1002613) the member's health holds. A hit's `hitPoints` is the held health less its `amount`:
  `hitPoints + amount` is the health of the heal before it in the span on 114 of 169 hits (patch 0.5.1.0), and that health
  less H on none (`EpochBreakPauseLogTests`). The heals in the span read the held health, below max health too (6 of 8 spans with heals
  below max hold within 2).
- Epoch Break (1002613 on each member, 6 s): each member then takes one heal of 1881 6.01 s on, equal for all of them and
  0.98 to 1.0 of Aeona's healing in the 6 s (PFtrX9RZJxmv1QfT fight 2: 160,024 to two members at 231.1 s, of 162,607).
- Continuum Shift's buff (1002676) comes with each Unfolding Doom and goes at the next Time Shard or Entropy's Claim
  (87 of 87 in PFtrX9RZJxmv1QfT fight 2).
- Time Shard crits 1,450 of its 1,593 hits over the eight slices (Chrono Trigger's +100% under Unfolding Doom).
- 95 of 1,825 completed Time Shard casts over the nine slices have no hit on their target within 2 s, 89 of them on a
  living target (3ZFzwxmn4JaYqR12 fight 1: 11 of 403; zgxBpVKw2m71cDdk fight 5 @ 52.188 and 404.531). The Vehement's
  counter (1003194) does not count them, and the eruption (1003193) comes at the hit of a Time Shard: each eruption of the
  eight slices has an engine eruption in the exact replay with them missing.
- Erasure ticks on one hasted clock from its first application. A new Oblivion hit does not restart the clock. A fresh hit
  ticks 0.05 of itself until 8 s after the last hit, with a partial last tick: 9,564 and 8,344 at 69.572 and 70.543 s tick
  773 seven times and 93 at 78.558 s (3ZFzwxmn4JaYqR12 fight 1). A new hit's share joins by the binary's
  `CrAddToAndRecalculatePeriodicEffect` (0x14521C1D0, `Erasure.RefreshedTick`): on enemy 13.1 of that fight the ticks after
  five hits are 751, 1,118, 1,489, 2,002 and 1,998 against 750.2, 1,118.3, 1,488.0, 2,005 and 1,998.3.
- Oblivion's Embrace (1002736) is 0.25 of an Oblivion heal's overhealing. Its pool falls by 0.5 of a part, or 0.25 on a crit of
  the absorb: 145 and 354 of the 499 uses of one hit (PFtrX9RZJxmv1QfT 2, Hzc78X3TFPvMVnhb 3, WcTBrQNX46m9axqP 12). A shield
  running takes the new part up to 0.15 × the member's max health × (1 + Aeona's Expertise) (game data,
  `GA_Lisa_Passive_Talent_InstantDamageSpender_Absorb`): over the Aeona slices of patch 0.5.1.0, 27,523 of 56,406 running
  shields are at that cap within 1%, and 35,616 are above 0.15 × max health (`OblivionsEmbraceLogTests`).
- Uchronia (1002593) and Chrona Tap (1002588) follow every Chrona spend: 133 applications, 266 stack gains and 132 removals
  of 1002593, and 107 applications, 424 stack gains and 107 removals of 1002588 (PFtrX9RZJxmv1QfT fight 2).
- Converging Timelines (1003266): 531 applications and 427 refreshes at 532 spenders (PFtrX9RZJxmv1QfT fight 2).
- Resonant Fate: 18 applications of 1003259 on members and 19 of 1002586 (PFtrX9RZJxmv1QfT fight 2).
- Twilight Skybolt heals 5 to 18 times a fight, under 1% of her healing.

## Not yet explained

- Aeona's Stagger ticks on herself are 1.324 of the log's (engine 736,891, log 556,552 over the nine slices), while her
  staggered parts are 1.065 (engine 1,855,592, log 1,742,426 on the hits with a part in both) and agree within 1% on 382
  hits whose H before Stagger agrees. Her Stagger is therefore cleansed less in the engine; the cleanse cap's terms are
  `UNVERIFIED` (`StaggerCleanse`). The heal reduction of Stagger is no cause: row `Lisa.Stagger.HealStaggerReductionFactor`
  is 0 (`AC_Hero_Lisa`), and its hook 0x1452C8900 is registered only above 0 (0x1452CA26A).
- The Stagger clock in the binary (`CRStaggerActorComponent::TickComponent` 0x1452CDD70, bucket add 0x1452CF830) is a
  countdown per member: it starts at the member's first add with a whole period, loops on its phase, waits with what is
  left of its period while the member holds no Stagger, and the next add resumes it. The logs agree on the first tick:
  2.97 s after the first part on 36 of 36 members. The engine's clock is the fight start's. With the binary's clock the
  ticks read 1.383 and her corrections 380, against 1.324 and 375, so the engine keeps the fight start's clock until the
  cleanse is explained (`data/research/tank-healer/healer-taken/DeferredFate-clock.cs.txt`).
