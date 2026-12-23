# Xavian: what the logs showed

How Xavian's mechanics were pinned down, beyond the tooltips.
Measured on the 16 Xavian players of patch 0.5.0.0 in `data/fights` (15 fights from 2026-10-23 to 2026-10-31, and
XyGpcHjNaAzgk7mW fight 22) unless noted. Game values are from game data build 26136736.

## Damage

- **Damage IDs:** Sun Strike, Blinding Slash, Solar Blades, Omnistrike, Brilliant Flash, Shining Halo, Decree of the Sun,
  Sky Crash and Ruptured Dawn are logged under their ability IDs. Aura of Solace's pulses are effect 2669 (1002669),
  Sunburn 2660, Invictus 2721, Counter-Attack 2651 and Solaris 2553.
- **Counter-Attack:** Xavian's Parry of an enemy's attack triggers it on that enemy (talent Vanguard of Vengeance). A
  Hallowed Shield stack and a Vanguard of Vengeance stack are in the same server frame (XyGpcHjNaAzgk7mW fight 20 @
  7.516 and 15.834). Two Parries in one server frame are two Counter-Attacks: in every downloaded Xavian
  fight, 2,135 of the 18,451 Counter-Attack hits are at most 34 ms after the first hit of their group. The groups are
  per Xavian player, and a hit more than 34 ms after its group's first hit starts a new group. A replay fires one
  Counter-Attack for each log hit. Over the 16
  fights all 14,407 log hits match (exact replay 100.3%, free dice 97.7%).
- **Solaris:** Xavian's overhealing triggers it on nearby enemies (GE_Sune_OverhealToAoeDamage). In XyGpcHjNaAzgk7mW
  fight 20 it is 0.5s after a Brilliant Flash (11.988 -> 12.492, 13.223 -> 13.730). A replay deals Solaris at the log's hits
  with the log's amounts (exact replay the matched hit, free dice the nearest log hit within 0.1s).
  Known gap over the 16 fights: the engine has no hit for 1,774 of the 74,327 log hits (exact replay 98.7% of the log's
  19.85M, free dice 98.8%), and 361 engine hits are below the log's amount (log 811 against engine 67 on 23.1 at
  677.597).
- **Solaris, game data:** ability 1850, effect 2553. `GA_Sune_Passive_Mechanics` offsets 89 to 250 and 1353: a heal of
  Xavian's on himself with overhealing deals `SetByCaller.Damage` = overheal × 0.05 to each enemy within a cylinder of
  radius 1000 around him, 0.5 s after the heal. Damage falls off as sqrt(5/N) beyond the target falloff threshold 5. The
  preset is EnemyMagicalArea: the target's incoming multipliers apply, and the hit cannot crit. No log hit of the 74,327 is
  a crit.
- **Solaris and NotReflectable heals:** the overhealing of a heal with the tag `EffectLogic.NotReflectable` deals no Solaris. The
  self-heals with the tag are The Viper's Strike (effect 2860) and Unyielding Vitality (effects 1932 and 1933), of the records
  of game data build 27271866. The share of overheals with a Solaris hit 0.44 to 0.56 s later, over the overheals with no other
  heal's overheal within 0.25 s: The Viper's Strike 0% (JwTgytkjcd3YmxWH fights 19 and 25), and over 35 Xavian player slices
  Unyielding Vitality 0% of 2,155, Brilliant Flash 98.4% of 11,637, Decree of the Sun 98.9% of 2,518 and Reaper's Reprieve
  84.8% of 1,776.
- **Target count falloff thresholds** (game data `targetCountFalloff`): Aura of Solace's effect 2669 8 (maxTargets 20),
  Brilliant Flash's effect 2565 3, Decree of the Sun's effect 2561 8 (maxTargets 20), Invictus's effect 2721 1.
- **Solar Blades:** the main target takes its 200% whatever the count. Every other enemy loses damage as sqrt(5/N) over
  all N enemies struck, the main target counted (log/engine 0.99-1.01 at every N from 2 to 17, 27,127 hits).
- **Brilliant Flash, enhanced:** the main target takes 150% with no falloff. The other N enemies lose damage as
  sqrt(3/N) over those N alone; counting the main target too left them 1.14 times low at N = 3 and 1.05 at N = 12
  (1,932 enhanced casts).
- **Sun Strike:** each nearby enemy's hit rolls its own crit at 15% of the main hit's power, losing damage as sqrt(3/N)
  over the N nearby enemies (XyGpcHjNaAzgk7mW fight 20 @ 34.506: log splash/main 0.130 at N = 4, 0.079 at 10 and 0.057
  at 20, against 0.15 × sqrt(3/N) of 0.130, 0.082 and 0.058). The main target's hit has the splash's damage ID.
- **Invictus:** every enemy takes the same amount, never a crit, losing damage as sqrt(1/N) over N enemies (over 2,000
  casts). Its calculation preset is FlatDamageHealingScaling (`GE_Sune_Talent_SingleTargetAbsorb_AoeDamage_Damage`;
  `DT_EffectCalculationPresets`: CanCrit false, DefaultSpread 0, ApplySourceDamageHealingMultipliers and
  ApplySourceExpertiseMultiplier true), so Expertise applies once more after the absorb. Log/engine is 0.92-1.09 a fight.
  Talent 604's text: the damage is 1% of the maximum absorb for every 1% Critical Strike chance; while Solar Shield is
  up, Cooldown Recovery is 1% higher for every 3% Haste (effect 2551 `Haste.HasteToCooldownRecoveryScaler` 0.33334); the
  target's Armor is higher by Xavian's Expertise %; each Spirit Refund takes 2 seconds off Solar Shield's cooldown.
- **Shining Halo:** the pulses keep the damage of the cast's moment. A buff gained or lost after the cast leaves them as
  they are (XyGpcHjNaAzgk7mW fight 20 @ 15.099 and 39.519).
- **Sunburn (Solar Burn):** effect 2660, 9s, period 1.5. A tick deals a sixth of the main target's Solar Blades hit, crit
  included (2302 -> 384, XyGpcHjNaAzgk7mW fight 20 @ 11.122), and
  never crits or spreads. A refresh adds the damage left, the old tick times the time left over 1.5s, to the new hit
  (XyGpcHjNaAzgk7mW fight 20, 39.621-69.472: the old tick's share is 0.44-0.55 against 0.43-0.55 from the time left).
- **Attack:** 609 of 7,353 swings were avoided (19 misses and 11 dodges in XyGpcHjNaAzgk7mW fight 20). No other Xavian
  hit was avoided. Combat logs record every swing as a cast.

## Timing

- **Global cooldown:** 1.5s shortened by Haste (Brilliant Flash and Omnistrike 1.17s apart at the most common spacing).
- **Attack:** a 3.0s swing shortened by Haste (row `Sune.MeleeAutoAttack.SwingTimer`). The median swings are 2.204s apart
  at 35.4% Haste and 1.804s at 65.4% (b7XFCPDZRxTGW9NQ fight 1, player 3), 2.204s at 36.7% and 1.803s at 65.3%
  (XyGpcHjNaAzgk7mW fight 20). Times the Haste multiplier, each is 2.98-3.01s.
- **Shining Halo:** a pulse as it is cast, then one every 1.50s whatever the Haste (XyGpcHjNaAzgk7mW fight 20, 24
  halos). A new halo replaces the one up: the log has no pulse of the old halo after the cast. Each Brilliant Flash while
  it is up adds 2s.
- **Aura of Solace:** a pulse every 1.50s from the cast whatever the Haste, 10 Mana each (XyGpcHjNaAzgk7mW fight 20,
  1,735 hits). A pulse burns the enemies in
  combat with Xavian within a large radius (effect 2667), so the log has no pulse while none is near. In 4 fights with
  one cast the pulses end while effect 2667 stays up: Gift of Solace (effect 2670) leaves every ally at once and the log
  has no removal of 2667 (XyGpcHjNaAzgk7mW fight 20 @ 228.508 of 743s, fight 22 @ 53.203 of 722s, YC861NTRgLbmw4Qa
  fight 31 after 60.6s of 1079s, Fc8v6yWxD14GQMnV fight 19 after 105.3s of 1613s). The radius is 1500 around Xavian
  (ability 1915), and the pulses move with Xavian: every logged pulse hit is within 1600 of Xavian and 3400 or more from
  the cast. After each of the 4 ends, Xavian's melee hits reach enemies within 1400 of Xavian. Game data has no end
  condition for effect 2667 besides death (EffectLogic.RemoveOnDeath). A replay therefore deals each pulse at its group
  of log hits, with the engine's damage; a sim pulses every 1.50s while 2667 is up.
- **Aura of Solace transfer:** ability 1917 transfers 10% of the damage nearby allies take to Xavian (codex ability 1917;
  effect 2666, role `TransferedDamage`). FellowshipLogs logs the share as an `absorbed` event of 1002666 on the ally,
  joined to the hit, and counts it as Blocked or Staggered (report 3q9Za4BWJmVLgHy1 fight 16).
- **Sunburn:** a tick every 1.5s shortened by Haste, with a partial tick as it runs out (7 ticks of 593 and one of 342
  over 9.02s, XyGpcHjNaAzgk7mW fight 20 @ 74.748). A refresh keeps the tick timing.
- **Sky Crash:** the crash deals its damage 0.17s after the cast.

## Procs and resources

- **Swift Reprieval:** an aura with stacks (effect 2663). Brilliant Flash takes a stack, or an Omega Reprieval stack
  first when Xavian has one. Effect 2663's text: "Your Brilliant Flare turns into Brilliant Flash, causing it to be
  instant cast, have no Mana cost ... Brilliant Flash requires and consumes 1 stack of Swift Reprieval." Its most stacks
  are 3, `HeroMaxResources` (XyGpcHjNaAzgk7mW fight 20 and gd6ByNrf81jc9aWw fight 3: 117 gains to 3 stacks, none past it).
- **Omega Reprieval:** effect 2574's text: "Your next Brilliant Flash is Enhanced, does not consume Swift Reprievals and
  replenishes 12% of your maximum Mana" (`Sune.BuffedTargetedCastedHealOrDamage.ProcConsumed.MaxManaFractionGain`).
  Ability 1861's text: an Enhanced Flash has 50% increased power on the main target, and cast on an enemy it is also cast
  on all enemies within a large range of that enemy.
- **Brilliant Spirit:** "Xavian's Brilliant Flash ability has a chance equal to your Spirit to trigger a Spirit Refund
  even though it does not have a Mana cost. When it does, you instantly gain 50 Mana."
- **Golden Hour:** the Omnistrike after it removes Golden Hour and applies 1 stack of Omega Reprieval (XyGpcHjNaAzgk7mW
  fight 20 @ 29.724). Effect 2661 "Golden Hour" lasts 12s. Its text gives +25% crit chance, and the constant
  `Talent.CooldownProc.Buff.CritChanceIncrease` is 0. Ability 1855's constant `Talent.PowerScaler` 1.5 is the talent's
  Brilliant Flash damage bonus.
- **Solar Glare:** every enemy Solar Blades hits gets Blinding Horizon (effect 2727).
- **Mana:** the log reports Mana as resource type 1, in hundredths of a maximum of 1440. The Spirit text: "Xavian's
  passive Mana Generation is increased by an amount equal to your Spirit".
- **Spirit of Heroism:** effect 2662 (`GE_Sune_SpiritTriggeredBuff`): "Haste is increased by 30%. Mana regeneration is
  increased by 600%." It sets ManaRegenRate × 3 and ManaRegenTickTime × 0.5, so 6 times the Mana every second. Xavian
  gets effect 2662 from Decree of the Sun, never effect 2253, and has it 38s with Sapphire's Blessing of the Prophet - II
  (20s and 18s).
- **Hallowed Shield and Vanguard of Vengeance:** their stacks come from Parries, and a replay follows the log's stacks.
  Vanguard of Vengeance's stack is effect 2652 (20s, 20 stacks, Spirit +0.005 each), and its Parry chance is effect 2654
  (`GE_Sune_Talent_IncreasedParryChance_Buff`, a passive effect of `CAA_Talent_Sune_Talent13`), Additive.
- **Tempered Descent:** effect 2646, 18s: Armor × 1.4 and movement speed +20%. It is applied with the crash's damage
  (XyGpcHjNaAzgk7mW fight 20 @ 10.222).
- **Magic Ward:** effect 2650 (`GE_Sune_Talent_ReducedIncomingMagicDamage_Buff`), 4s, Magic Damage taken -30%. It is
  applied with the shield (XyGpcHjNaAzgk7mW fight 20 @ 1.136).
- **Protective enchants:** Xavian's row (`CharacterID.Hero.Sune`) of the "Hero To Data Map" of `GA_Perk_Passive_DamageToHeal`
  and `GA_Perk_Passive_MaxHealthBasedAbsorb` has the tag `CustomAssetTags.Sune.DroppedPulseAoe.Ability`. Shining Halo
  alone has it (`GA_Sune_DroppedPulseAoe` AbilityTags), so both enchants trigger on its commit. The Dragon's absorb on
  Xavian is row `Perk.MaxHealthBasedAbsorb.DPS.MaxHealthPercentage`, 0.10 of maximum health.
- **The Stag** (protective enchant 58): his description names Solar Shield, not Shining Halo, "+12% damage reduction for
  8 seconds", effect 2862 (IncomingDamageMultiplier 0.88 MultiplyCompound, 8 s). 3q9Za4BWJmVLgHy1 fight 9 (player 1): 4
  `applybuff` and 398 `refreshbuff` of 1002862 at 402 Solar Shield casts, against 47 Shining Halo casts.

## Healing and absorbs

- **Brilliant Flare:** a non-crit heal's `amount` + `overheal` is 7.52 x Strength x (1 + Expertise) within the spread,
  with no aura of a Strength, Expertise or HealScale modifier on Xavian: 0.999 in b649dhNptyW132Tm fight 5 timestamp 26148872
  and 1.072 in qrdKLXWa4yR81gHk fight 2 timestamp 185039 (`BrilliantFlareLogTests`). The Expertise is the `combatantinfo`
  rating's and the Emerald node Tactician's Accumen of the `emerald` power, which the rating leaves out. The heal is
  effect 2573 `GE_Sune_CastedSingleTargetHeal_Heal`, execution `CRStrengthHealCalculation`, preset `HeroMagicalDirect`.
- **Brilliant Flash's self-heal:** `GA_Sune_InstantSingleTargetHealOrDamage` 4407 to 5087: a cast at an enemy also heals
  Xavian (effect 2564), × the self-heal scaler (1.2) while Omega Reprieval is up (6753 to 6912).
- **Decree of the Sun:** effect 2557 makes Xavian immune to all damage for 3 seconds (DamageMitigationScale Override 0),
  and the explosion is at its end. The outcome roll comes before the scale (driver 0x1450DD10A to 0x1450DD1D3), so Xavian
  still parries. Absorbs take from the scaled hit (driver 0x14508F6A2 to 0x14508F73F, build 27271866), so they keep their
  amounts: the pool stays at 4,996 over the immune hits of JwTgytkjcd3YmxWH fight 19 from 32,352,839 to 32,353,041. The
  immunity's normal end (`OnCompleteNormal`) applies effect 2558 for 5 seconds: IncomingDamageMultiplier × 0.5,
  MultiplyCompound. The heal pulses every 1.0 s (`AoeHeal.PulsePeriod`; granted ability 1851, `..._PeriodicHeal`,
  TickAsync at offset 360, no tick at its start) through the immunity and the reduction: SelfBuff 2559's duration is
  3 + 5 s (`GA_Sune_SelfImmunityAndAoeHeal` ubergraph 438 to 691).
- **Solar Shield:** the `applybuff`'s `absorb` is 22.998 x Strength x (1 + Expertise), within 1% for 25 of 27 shields
  with no such aura over 12 fights. Hallowed Shield's stacks do not change it: 8750 with 13 stacks and with none (Y4wpb2f3gc8LqJDX fight 25 timestamps
  11738422 and 11461193), 8187 with 1 and with none (qrdKLXWa4yR81gHk fight 2 timestamps 740123 and 186269), while
  `SolarShield.MaxAbsorb` multiplies them in.

## Damage taken (WP14)

Scripts and outputs in `data/research/tank-healer/wp14-xavian/scripts/`. The five slices are 1cAfr4DvZKzMqV76 fight 10
(player 107), qrdKLXWa4yR81gHk fight 2 (3), d1LvbCpBWXRM8Hcm fight 14 (2), b649dhNptyW132Tm fight 5 (79) and
YC861NTRgLbmw4Qa fight 31 (109).

- **Parry:** the hero record's 0.05, Aura of Solace's 0.08, Vanguard of Vengeance's 0.10 and 0.20 for each Blinded stack
  on the attacker (`parry.cs`). A Parry takes one Blinded stack off the attacker, and the log has that removal before
  the hit. An attacker with 2 stacks before its hit is parried 2,450 times in 4,050 (60%). The attackers with 1 and 0
  stacks are parried 1,821 times, against 1,733 at 0.40 and 0.20. Over the 16 fights the exact replay expects 14,569
  Parries against the log's 14,407. Blinded's Parry chance is `GE_Sune_AutoAttackParryDebuff_SelfBuff`, a
  `CRActorDependencyComponent` of effect 2555, row `Sune.AutoAttackParryDebuff.ParryChanceIncrease`, Additive (ability
  1858's tooltip: "an additional +20% chance to be Parried by you"). `GA_Sune_Passive_Mechanics` offsets 4999 to 5274 take
  the stack off at each Parry.
- **Blinded:** effect 2555, at most 2 stacks (AggregateBySource). All 1,809 applications in the five slices last
  800,000 ms: the duration is ScalableFloat Value 100 × row 8, and the export and the tooltip give the row's 8 alone.
- **Solar Shield:** a shield used up before its end absorbed 2.16 to 4.00 times its applied amount (median 2.90 of 130,
  `shield.cs`): the consumption scaler 0.5, halved again by the absorb's crit roll. Of 1,718 shields, 1,529 end at a
  recast. Their median absorbed amount is 0.
- **Brilliant Flash:** a cast at an enemy heals Xavian. Nearly every cast has a self-heal of 1855: 319 heals of 331 casts in d1LvbCpBWXRM8Hcm fight 14 and 760 of 765 in qrdKLXWa4yR81gHk fight 2 (`heals.cs`). Most of
  each heal is overhealing: 5.43M of 5.60M in qrdKLXWa4yR81gHk fight 2.
- **Decree of the Sun:** each cast heals every party member about 7.4 times. It has 104 self-heals and 309 heals of
  others for 14 casts in d1LvbCpBWXRM8Hcm fight 14, and 185 and 537 for 24 casts in qrdKLXWa4yR81gHk fight 2.
- **Shining Halo:** casts are 18 s or more apart (median 32.8 s over 102 casts in four slices, `intervals.cs`). 43 of the
  102 casts follow hits on 10 or more enemies in the 3 s before, and 14 follow hits on one enemy.
- **Solaris:** with one enemy hit, a Solaris hit is a median 1.35 times 0.05 of the overheal of the self-heal 0.4 to 0.6 s
  before it (p10 0.91, p90 1.61, 742 groups; `solaris.cs`).

### Not yet explained

- Solaris's 1.35 above, against the 0.05 of `GA_Sune_Passive_Mechanics` with the target's damage taken multipliers.
- Each sim of the three imported fights has a log DPS 0.82 to 0.86 of the sim's (`XavianDefensiveSimTests`), across every
  damage ID, Blinding Slash and Omnistrike most.

- Solar Shield's absorb is 1.045 of 22.998 x Strength x (1 + Expertise) in b649dhNptyW132Tm fight 5 timestamp 26148939, with
  the build of qrdKLXWa4yR81gHk fight 2, whose 3 shields are within 1%, and 1.023 in Fc8v6yWxD14GQMnV fight 19
  timestamp 51072459. Checked: the export's effect modifiers of the auras on Xavian and on the target, the Expertise of the
  Emerald nodes, and the build.
- Every hit on Xavian in the fights before 2026-10-29 has a damage after mitigation of the log's × 1.250 in exact replay
  (median per hit, physical and magic, every minute of the fight), and every hit in the fights from 2026-10-29 has × 1.000
  (`data/research/tank-healer/tank-armor-terms/Xavian-oak.tsv`). The ten fights before: b649dhNptyW132Tm 5, Fc8v6yWxD14GQMnV
  19, gd6ByNrf81jc9aWw 3, MaFcV76YpJfBK4DW 7, p8VJDcBdxa7ghqG3 124, XyGpcHjNaAzgk7mW 20 and 22 (× 1.40 in 20),
  YC861NTRgLbmw4Qa 31, zgxBpVKw2m71cDdk 5, zVQhq7LYC69mxATr 2; the last of them is 2026-10-28 22:20 UTC, and the first
  fight after, qrdKLXWa4yR81gHk 2, is 2026-10-29 16:28 UTC with the same player and build as b649dhNptyW132Tm 5. So the
  game's damage taken on Xavian changed between those times, and the engine has the game data of 2026-10-30. Checked:
  talents, augmentations, protective enchants, every logged aura on Xavian (none is in every fight of one group and in
  none of the other), the party, the dungeon and its level.
  The × 1.250 is on the hits with the log's Solar Shield (1002551) up. In each of the ten fights before, the median of the
  engine's T over the log's is 1.250 with the shield up in the log and the engine, and 1.000 with it down in both. In the six
  fights from 2026-10-29 it is 1.000 either way (`data/research/tank-healer/hit-absorbs/Xavian-aura.txt`). Before
  2026-10-29 the shield took 20% off the damage taken on Xavian.

## Defensives at boss mechanics

`XAVIAN_DEFENSIVE_MEASURE=1` `XavianDefensiveMeasureTests` reads the 16 fights of patch 5.2.0 in `data/fights` with a
Xavian tank and a boss `tank_buster` or `spell` hit on him (226.8 minutes). The hits are the damage pattern's boss groups
(`PatternReader`).

- **Casts a minute:** Solar Shield 13.69 (0.33 of them on another member; 5.56 to 21.81 by fight), Shining Halo 2.14 (1.43
  to 2.63), Decree of the Sun 0.91 (0.29 to 1.66). Shining Halo's 30 s cooldown has Cooldown Recovery in its
  `cooldownTimeRateScalesOff` (ability 1859), and Invictus raises Cooldown Recovery while Solar Shield is up, so a fight
  has up to 2.63 a minute.
- **Defensives up at the hit:** 60 `tank_buster` hits: Solar Shield 88.3%, Shining Halo 81.7%, Decree of the Sun 23.3%,
  none of them 1. 259 `spell` hits: 92.3%, 89.6% and 21.2%, none 3. Decree of the Sun's uptime is about 12% at 0.91 casts
  a minute of 8 s each, so the logged players cast it ahead of a boss mechanic about twice as often as chance. Solar
  Shield's median time from its cast to the hit is 1.5 s, as from a recast every 4.4 s.
- **Tank buster share** (damage after mitigation before absorbs over unmitigated damage): 0.284 over the 60 hits, 0.354
  as the mean of each hit's. `TankBusterMeasureTests` gives Xavian 0.279 over 42 hits.
- **Decree of the Sun and `GameDefensives`:** ability 1853 has no `cooldown` field. It costs 100 Spirit
  (`AbilityCost`, `SpiritPointCost`). Effect 2557 (`DamageMitigationScale` Override 0) and effect 2558
  (`IncomingDamageMultiplier` 0.5, MultiplyCompound) are Beneficial and not System. `DefensiveGenerator` takes the abilities
  with a cooldown or a resource cost, so its row is a multiplier of 0, and a lethal boss mechanic hit at 100
  Spirit or more is a death of a missed Decree of the Sun.
- **Default action list:** Decree of the Sun in a tank buster's 1.5 s warning, or a boss spell's warning below 40%
  health, against a boss; on trash when ready. Shining Halo on cooldown. Brilliant Flare while Solar Shield is more than
  2 s from ready. `profiles/winter-reset`, `--dungeon Default`, Eternal 40, 250 iterations, 4 threads, mean of seeds 1,
  1001 and 2001:

  | List | DPS | DTPS | Mitigated | EHRPS | Lethal tank busters | Deaths | Solar Shield / min | Halo / min | Decree / min | Buster share |
  | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
  | Before | 9,549 | 7,897 | 81.2% | 1,973 | 1.50 | 0.029 | 8.97 | 1.47 | 0.84 | 0.283 |
  | After | 9,988 | 6,840 | 83.5% | 1,309 | 0.76 | 0.055 | 8.88 | 2.47 | 0.72 | 0.134 |

  Decree of the Sun in every tank buster's warning alone has 0.50 lethal tank busters, EHRPS 1,501, DPS 9,852 and 0.075
  deaths: the boss spells it no longer meets at random raise the deaths with Solar Shield ready. Every death of both lists
  has a defensive ready: Solar Shield at 0.029 of the 0.029 before and 0.053 of the 0.055 after, Shining Halo at the rest.

## Imposing Presence

Imposing Presence (talent 569): enemies in Shining Halo have 20% reduced Attack Speed and 35% reduced Movement Speed
(`DroppedPulseAoeTalentDroppedPulseAoeDebuffsTargetsAttackSpeedScaler` 0.8,
`DroppedPulseAoeTalentDroppedPulseAoeDebuffsTargetsMoveSpeedScaler` 0.65). Effect 2657 is Infinite, with child 3114
(AttackSpeed MultiplyCompound 0.8) and child 3113 (MoveSpeed). A Continuous area actor on the halo applies it while an
enemy overlaps the halo, and removes it when the enemy leaves or the halo expires, with no linger (Blueprint and binary
reads, build 27319798). Effect 3114 is no crowd control, so it slows a boss with effect 142.

The engine puts `ImposingPresence.Debuff` on every active enemy at the halo's placing and at each pulse, and takes it off
every enemy when the halo ends (`ShiningHalo.Ended`, at the first pulse time past the halo's end), since the engine has
no positions and a trash pack is stacked in the halo. It lowers the auto-attack lines of the damage pattern.

## Unverified

Effect 2657 has no combat log events: 11 fights of `data/fights` have Imposing Presence (2tFmjpRHqVLYQxy9 fight 6 the
first) and none has log ID 1002657 or 1003114. No log has confirmed the debuff, and the pattern reader cannot take it out
of a logged auto-attack rate.
