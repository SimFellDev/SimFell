# Helena: mechanics in the combat logs

The fights are the 18 Helena fights of patch 0.5.0.0 in `data/fights`, from `tools/fetch-fights.cs --hero Helena`.
7Q1wTztGbqpCm9ga fight 8 has no combatant info for its Helena, so it has no build and no replay.

## Resources

- Toughness is resource type 3: the amount and the maximum, in hundredths. The maximum changes during a fight
  (HrNZ6wQfFKGxybDR fight 1: 769,174 at 2.0s, 1,053,920 at 13.0s, 1,550,152 at 24.4s), so the replay compares the share
  of the maximum (`LogResources`).
- Spirit Points are resource type 4, as for every hero.
- Each Spirit Refund gives 1.2 Spirit Points: "Each time you trigger the Spirit Refund you gain 1.2 Spirit Points toward
  your Spirit Ability charge" (hero 22 spiritAbility, entities.jsonl v26320967).

## Veteran of War

- Each reduction is twice the seconds its tooltip names. With the tooltips' seconds the replay finds Shockwave on cooldown
  at 718 of its logged casts, Shield Throw at 173 and Shield Slam at 112. With twice them, Shockwave is on cooldown at 3
  and Shield Slam at 14. Shield Throw is on cooldown at one logged cast each in D1fBhVPkwYKXWbpr fight 1,
  HgamNcX24tJ3qVQA fight 21 and mThk4v1f8WGbBd7Q fight 1, with 0.12 to 0.38 s left.
- While Siegebreaker is up "the cooldown reduction granted by your Veteran of War is doubled" (effect 2192).
- Rising Spirit (effect 3115) comes with each Spirit Refund and stacks to 10, as for every hero.

## Abilities

- Shockwave's hits are effect 1272, all in the cast's server frame, on up to 20 enemies. Its slow is effect 1270.
- Shield Slam's hits on the main target and on the other enemies are all logged as 977, in the cast's server frame.
- Shield Throw's first hit lands 0.27-0.37s after the cast (HrNZ6wQfFKGxybDR fight 1, v8rhNxVc3PwDqzBA fight 4); each
  bounce lands 0.03-0.2s after the hit before it, on an enemy the shield has not hit yet. A cast has 3.5 hits on average
  (9,856 hits from 2,778 casts). In HrNZ6wQfFKGxybDR fight 1 @ 16.027 the first hit lands 0.33s after the cast, and each
  bounce deals what the first hit deals.
- Shield Throw's Toughness gain is the damage × 0.2 (tuning `ToughnessFromDamageDealtScaler`) as a flat gain with no
  secondary-stat term: "Each time Shield Throw deals damage it generates Toughness relative to the damage dealt"
  (`GA_Warmaster_BouncyProjectile` ubergraph 1380 and 2252, the gain's flat part).
- Sweeping Strike's hits lose damage as sqrt(1/N): v8rhNxVc3PwDqzBA fight 4 @ 12.823 strikes 15 enemies, and each hit
  is 0.93-1.08 of the engine's sqrt(1/15) share. Its bleed ticks are effect 1276.
- Charge has no global cooldown in the game data, and it is cast up to 1.1s into a global cooldown (18 fights).
- Razor Shrapnel (effect 2357) deals 40% of the Shield Throw hit that triggered it, in that hit's server frame, and never
  crits (3,260 hits).

## Talents

- Aftershock (talent 213): Helena's hits on an enemy with the debuff (effect 2428) deal 1.19-1.23 times what they deal
  without it (8 fights with the talent), against the tooltip's 30%. The game data has IncomingDamageMultiplier × 1.2
  (MultiplyCompound): `Warmaster.MoveToTargetStun.Talent.ArrivalMeleeAoeSlow.TargetExtraWarmasterDamage.IncomingDamageScaler`
  1.2, owner effect 2428 (entities.jsonl v26320967).
- Siegebreaker with Martial Command at the tooltip's 25%, as log damage over the engine's on hits with no Aftershock (17
  fights):
  Shockwave 0.92, Shield Slam 0.94, Shield Throw 0.94, Attack 0.92, Power Strike 0.92, bleed 0.92, Charge 0.91,
  Measured Strike 0.98, Sweeping Strike 1.17 and Emerald Judgement 1.18; outside Siegebreaker each is 0.98-1.03. Effect
  1239's DamageScale x1.15 gives 0.92 of x1.25.
- Martial Command (talent 14) gives 2 Spirit Points a Shield Throw (game data
  `Warmaster.BouncyProjectile.Talent.SpiritPointGain.NumPoints`). Its party buff is effect 1240
  (`GE_Warmaster_SharedToughnessAura_PartyBuff`), on each ally within 40 m while Siegebreaker's effect 1239 lasts. Effect
  1240's PhysicalIncomingDamageMultiplier and MagicalIncomingDamageMultiplier (MultiplyCompound,
  `SetByCaller.IncomingDamageScale`) are 1 − 0.5 × the reduction of Helena's Toughness level, live: the 0.5 is the literal at
  offset 461 of `GA_Warmaster_Passive_SharedToughnessAura_PartyControl.UpdateEffectToughness`.
- The Best Defense (effect 1231) comes 389 times in 7 fights. Talent 207: each Block has a chance (2.0 PPM) to reset
  Shield Throw's cooldown and make the next Shield Throw within 12 seconds deal 20% increased damage. The 2.0 PPM rolls on
  each block, scaled by Haste (the talent's ubergraph @229).
- Second Wind (effect 1215) comes 176 times in 4 fights; its build-up is effect 1214. Talent 219: when Toughness has
  reduced damage equal to 30% of Maximum Health, Helena gains 20% increased Strength (effect 1215, Strength x1.2) for 14
  sec.
- Shield Mastery (talent 208): "The cooldown of your Shields Up and Shield Throw abilities are reduced relative to the
  amount of damage you mitigate with Toughness." Blueprint and binary reads, build 27319798 (`ReduceToughness` of
  `GA_Warmaster_ToughnessMonitor`, on each `Event.Incoming.Damage` and `Event.Incoming.Damage.CriticalHit`):
  - H is `-HealthChangedInfo.TotalHealthChange`: the hit's health damage plus its absorbed part, after Toughness's
    reduction. A hit the absorbs take whole still sends the damage event and counts its absorbed amount. A hit reduction
    of a hook (stagger, redirect) is not in H. A crit runs it once. A block, stagger damage, environmental damage and an
    effect tagged `EffectLogic.NoLogging` give nothing.
  - DR is `BPL_Warmaster.ToughnessToDamageReductionCalc` of her Toughness before the hit: 0.05, 0.15, 0.25 and 0.35 from
    0.001, 0.25, 0.5 and 0.75 of the maximum. It has no Front Line Defender term, so with that talent the talent's
    cooldown reduction reads the lower damage reduction.
  - The mitigated damage is H × DR / (1 − DR), and the factor is that over the Toughness maximum × 0.1
    (`ToughnessTalentBouncyProjectileDefensiveBuffCooldownReductionFactor`).
  - Toughness drops by the same mitigated damage, H × DR / (1 − DR), with or without the talent. A hook's hit reduction
    is outside the drop as well (Blueprint and binary reads, build 27319798: `ReduceToughness` of
    `GA_Warmaster_ToughnessMonitor`).
  - Shield Throw (985) and Shields Up (984) each lose the factor × their full cooldown with Cooldown Reduction applied
    (`GetCooldownTimeForAbility`), with no cap and no internal cooldown. The codex has Shield Throw's cooldown duration
    scaling with Cooldown Reduction and Haste, and Shields Up's with Cooldown Reduction alone (Haste is its rate).
  - `ReduceCooldownForAbility` on an ability not on cooldown does nothing and stores nothing. On Shields Up, a reduction
    of at least the recharging charge's time left restores floor(L / D) + 1 charges for a leftover L and a recharge D;
    the next recharging charge restarts at D less the rest of the leftover, and the leftover is lost only when no charge
    is still recharging. On Shield Throw the leftover is lost.
  - `CustomGrantedTags.Warmaster.NoResourceLossSelfBuffActive` sets the mitigated damage to 0. Effects 1254 (Iron Wall),
    2229 (Empowered Shield Slam: Barrier) and 2475 (Shields Up's 1.1 s Toughness loss protection) are its only grantors
    (`grantedTags`, entities.jsonl v27319798).
  - `ToughnessTalentBouncyProjectileDefensiveBuffCooldownReductionPassiveAddedBlockChance` 0.1 is no part of the talent.
    Its one reader is the effect of a talent "Guarded Veteran (old)" outside the build's talent slots, and the export
    gives the row to talent 208 by mistake.
  - Three fights of `data/fights` have the talent. Their exact replays find Shield Throw or Shields Up on cooldown at 1
    logged cast with the talent and at 3 without it: 7x26DLN9GzgMqZwT fight 3 (Shield Throw, 0.35 s left without it),
    D1fBhVPkwYKXWbpr fight 1 (Shield Throw, 0.31 s left with it and 0.38 s without) and dwVcDAaP9phZnzJg fight 2
    (Shields Up, 0.04 s left without it). Their logged casts a minute: Shields Up 3.81, 5.96 and 13.82, Shield Throw
    3.73, 4.70 and 9.35.
- Skull Cracker (talent 214): Shield Throw has +20% critical strike chance and deals 100% increased damage to the first
  target it hits.
- Attack: a 2.5s swing shortened by Haste. The median swings are 2.004s apart at 24.6% Haste and 1.670s at 49.2%
  (1p7AXmHfwV9CYMxR fight 30, player 142), 1.603s at 56.4% and 1.336s at 86.4% (Prvc4XmbdHBaVRKy fight 12, player 2).
  Times the Haste multiplier, each is 2.49-2.51s. Game data row `Hero.AutoAttack.DefaultSwingTimer` is 2.5, and
  the logs give Helena the same value.
- Attack: 1,024 of 11,385 swings are a miss or a dodge (log hit types 0 and 7), a hit of 0 damage.
- A replay gives The Best Defense, Punishing Strikes and Second Wind at each gain of their buff in the log, and deals
  each Unscarred Soul hit the log has.
- Gleaming Shield: each stack of the buff (effect 3096, up to 10) adds 3% to the Armor Shield Slam's extra damage reads.
  With the stacks, Shield Slam's hits are 1.02 times the engine's (36,523 hits over 18 fights); with the build's Armor
  alone, 1.11.
- Gleaming Shield (talent 641): the buff lasts 3 s and loses one stack on expiry. Shield Slam adds 10% of Helena's Armor
  to its damage on every target hit (game data `Helena.Talent.IncreasedArmorFromAbilities.MeleeCleave.AdditionalDamageBasedOnArmor`
  0.1). Each stack adds 0.03 of the Armor attribute's base value: effect 3096 is Armor Additive by SetByCaller of
  `GetFloatAttributeBase(Armor)` × 0.03, set at the first application (`GA_Warmaster_Passive_Talent_IncreasedArmorFromAbilities`
  ubergraph 429 to 693). The base value is the gear's Armor; Stoic's Teachings is an Additive modifier of effects 1923 and
  1924, outside it. An Additive term comes before the Multiplicitive ones, so The Oak's 1.25 multiplies it. In exact
  replay Helena's Armor-flag hits at 10 stacks read the log's at (gear + 0.3 × gear + Stoic's) × The Oak: with The Oak and
  no Stoic's (Prvc4XmbdHBaVRKy fight 12, X82J6bGRNBracxLg fight 7), with The Oak and Stoic's 120 (mThk4v1f8WGbBd7Q fight
  1, YFXWfABdbaMRPV6Q fight 6), without either (HrNZ6wQfFKGxybDR fight 1, XQHxvNmwRp8TcMJG fight 3).

## Damage taken (19 Helena slices of patch 0.5.0.0, `data/research/tank-healer/wp14-helena/`)

- Toughness's amount and maximum in the log are in hundredths of damage. A hit lowers Toughness by its amount before the
  absorbs × r / (1 − r) of the tier's reduction r: 0.0526, 0.1765, 0.3333 and 0.5385 at the four tiers, on physical and magic
  hits alike, though 18 of the 19 slices have Front Line Defender (`toughness-drops.txt`). A blocked hit lowers it by
  nothing.
- A hit's Toughness tier is that of the higher of two readings: the hit event's `targetResources` and Helena's event
  before it. Over the 15 Helena slices of patch 5.2.0 in `LogTestFights.Helena`, the exact replay's damage
  after mitigation is 1.000 of the log's at the median on the 215 hits whose reading at the hit is of the higher tier and
  on the 865 whose reading before it is. With the tier of her Toughness at her latest cast less her hits since, the hits
  of a tier below the log's read 1.10 to 1.33. The replay's damage after mitigation is more than 2 from the log's at 61
  of the 215, 313 of the 865 and 2,961 of the 11,836 hits with one tier (`HelenaToughnessTierLogTests`).
- Bluey's Gambit (effect 1422, × 0.95) has no log event. Fluttercall: Protect (1001485) on Helena from a Sylvie with
  talent 26 stands for it: her 1,718 hits under it read 1.000 of the log's damage after mitigation at the median with the
  term, over the 15 Helena slices of patch 5.2.0 in `LogTestFights.Helena`, and on patch 0.5.0.0 they read 1.053 without
  it (dBgbn8wD1RxL7Kma fight 9, pWmcV42K39GHTLQX fight 23). Her 2,082 hits under it from a Sylvie without the talent read
  1.000 at the median. The replay's damage after mitigation is more than 2 from the log's at 493 of the 1,718 and 778 of
  the 2,082 (`BlueysGambitLogTests`).
- Hits not blocked, (`amount` + `absorbed`) / `unmitigatedAmount` falls with the Toughness tier at the hit:
  physical 0.285, 0.255, 0.217, 0.187, 0.160 at tiers 0 to 4; magic ticks 0.872 to 0.404 (`helena-logs.txt`).
- Blocks: 18.8% of the landed physical hits outside Shields Up and 52.2% inside it (base 0.15, Guarded Veteran 0.05, and
  Shields Up's 0.25 and Guarded Veteran's 0.05 more). Shields Up is up 92.8% of the time. Those shares include physical
  hits of presets with no block.
- Blocks of enemy auto attacks, 15 Helena fights of patch 5.2.0 with Guarded Veteran: under
  Shields Up 47.2% of 16,973 attempts and 55.4% of the landed hits, outside it 18.7% of 943 attempts and 21.3% of the
  landed hits. Miss, dodge and parry are 5.1%, 4.7% and 5.2% of the attempts. Block is one slot of the one outcome draw,
  after parry. Under Shields Up block is 0.944 of its 0.50 chance per attempt and dodge 0.94 of its 0.05; the winter-reset
  profile sim at Eternal 14 blocks 50.4% of its auto attack attempts and 59.2% of the landed ones.
- Toughness gains, as a share of the logged maximum between two readings below it:
  Shield Slam 0.150 a cast for 1 to 6 or more enemies hit (411 casts), Shockwave 0.350
  a cast with Greater Shockwave (272 casts), Shields Up 0.300. A blocked hit changes Toughness by 0 in 8,728 of 8,767
  intervals; ability 984's tooltip's 3% a Block has no gain in the logs.
- Master of War (talent 647): each Block takes 0.2 s off Grand Melee's cooldown. Every Helena of the 15 fights has the
  talent. Their Grand Melee casts come 66.9 to 128 s apart with 9 to 142 blocks between, under the 150 s cooldown less
  0.2 s a block. The Monarch's Cooldown Acceleration on Major abilities shortens the cooldowns in the sim; the logged
  glyphs are unchecked.
- Self-healing: Blood Rally 101.8 a second (5.97 heals a Sweeping Strike cast, so its period is not hasted), The Viper's
  Strike 279 a second where the build has the enchant (each heal 0.3 of the hit of its timestamp). Absorbs: the barrier 767
  a second (`duration` 12000), The Dragon's Embrace 496 a second (0.0600 of max health each).
- Blood Rally (effect 3098) heals 0.05 of max health each second (tuning `HealthRegen.PercentOfMaxHealth` 0.05 and
  `HealthRegen.Period` 1 of ability 981; Lingering Rush has its own): 3,505 heals of effect 3098 from 587 Sweeping Strike
  casts over the 19 Helena slices, 5.97 a cast, with no tick at the application.
- The Dragon's absorb (effect 2854) is 0.0600 of `maxHitPoints` at its `applybuff` in Prvc4XmbdHBaVRKy fight 12 (260
  absorbs) and mThk4v1f8WGbBd7Q fight 1 (343). The 0.06 is row `Perk.MaxHealthBasedAbsorb.Tanks.MaxHealthPercentage` of
  her (`CharacterID.Hero.Warmaster`) entry of `GA_Perk_Passive_MaxHealthBasedAbsorb`'s "Hero To Data Map" (ubergraph
  offsets 236, 566).
- The protective enchants trigger on Shields Up: her entry of their "Hero To Data Map" (`GA_Perk_Passive_DamageToHeal`
  offset 721, `GA_Perk_Passive_MaxHealthBasedAbsorb` offset 997) has the tag
  `CustomAssetTags.Warmaster.DefenceBuff.Ability`, and Shields Up alone has it. In 5 Helena slices each of the 133 gains of
  The Viper's buff follows a Shields Up cast (`viper-dragon.txt`).
- The barrier's pool loses each part it takes times 1, or 0.5 on a deduction crit: of 1,136 barriers removed before their
  12 s with no refresh between, absorbed over applied is 1.000 at p10, 1.258 at the median, and 1.98 or more in 32; Sentinel's
  Bastion - II (scaler 0.5) has 1.98 or more in 301 of 306 (every Helena slice of `data/fights`). A refresh of the barrier
  logs a `refreshbuff` with no `absorb`: 2,296 of them against 1,432 `applybuff`s.
- The barrier as a defensive at a lethal boss mechanic: a Shield Slam with an Empowered Shield Slam stack up
  puts up the barrier, 17.43 × Strength × (1 + Expertise) (`AbsorbProcStrCoefficient` of ability 977), and the barrier's
  pool loses each part it takes times its consumption scaler (1, or 0.5 with Sentinel's Bastion - II). Its absorb on the
  hit is the pool over the scaler. A Shield Slam with no Empowered Shield Slam stack puts up no barrier.
- Casts a minute: Shields Up 10.9, Hold the Line 5.9, Shield Slam 19.9, Sweeping Strike 1.8, Siegebreaker 0.81, Taunt 0.94,
  Bash 1.12, Iron Wall 0.46, Grand Melee 0.41. In the 15 fights of patch 5.2.0 (12,279 s): Iron
  Wall 0.49 and Grand Melee 0.43. Iron Wall comes at full Toughness in most casts, 61 to 247 s apart, two in five of them
  with a boss hitting her; three in four Grand Melee casts come on trash with three or more enemies hitting her.
- Defensives at boss tank busters: the 51 boss tank buster hits on Helena of `TankBusterMeasureTests` (8 whole-fight files
  of patch 5.2.0), each matched to its log `damage` event by ability and `unmitigatedAmount`, with her buffs at the hit. At
  levels 30 to 40 (33 hits, 27 magic; 25 of them in rDRtgqawPMzAQ1BW fight 22 and tXRH14pmTMJLcbdg fight 36): Shields Up
  up at 32, The Stag 31, Siegebreaker 17, Iron Wall 10, the barrier 7, Grand Melee 5. Iron Wall is cast in the 3 s before
  4 of them and Grand Melee before 3. Over each buff's uptime (Iron Wall 0.49 × 12 s, Grand Melee 0.43 × 10 s and
  Siegebreaker 0.81 × 20 s a minute), Iron Wall is up at three times its share of the time, Grand Melee twice, and
  Siegebreaker twice.
- Replay of the damage taken (`data/accuracy/Helena/wp14-helena-t7-presets.txt`): the engine's amount is 1.005 of the log's
  over the 18 fights. Per hit, the engine's share over the log's is one constant for every row of a school within a fight
  (1.12 to 1.16 in xkGbdm8aNDwTcgjF fight 2; physical 1.00 to 1.05 and magic 1.14 to 1.20 in Prvc4XmbdHBaVRKy fight 12,
  `hit-groups.txt`), the fights' other players' auras on Helena.

## Free dice

- Free dice, 100 runs a fight with seeds 1-100 (the accuracy measure's defaults), deals 100.8% of the log's damage over
  the 18 fights, the log at its 37.9% point.
- Free dice's hits on several enemies reach every enemy the log has Helena hitting between two casts. Shield Throw
  bounces 5 times against the log's average of 3.5 hits per cast (free dice 101.4% of the log), and Razor Shrapnel
  strikes up to 12 of those enemies (123.7%).
- Each Spirit Refund adds 2s to Rising Spirit's time left, 10s in all over a chain of stacks, in the engine as in the
  logs: the rule fits the removal times of 896 of 902 Helena stack chains.
- Siegebreaker's Spirit of Heroism is effect 1350 (240 applications from 270 Siegebreaker casts in 19 fights), never
  effect 2253. Effect 1350 "Spirit of Heroism": "Haste is increased by 30%", Haste +0.3 for 20 s (codex).

## Game data

- Bash (ability 976): interrupts the target's spellcasting and stops it casting for 4 sec, with no effect unless it
  interrupts a spell; usable during the Global Cooldown; cooldown 12s.
- Charge (ability 974): 361.7% of Strength physical damage and a 2 second Stun; cooldown 20s.
- Grand Melee (ability 1465): for 10 seconds all enemies in a large radius use only Auto Attacks and attack Helena, and
  allies in the radius take 20% reduced magic damage; usable during the Global Cooldown; cooldown 150s. The friendly aura
  is effect 2205 on Helena for 10 s.
- Hold the Line (ability 975): resets Shield Slam's cooldown and makes the next Shield Slam within 12 seconds Empowered,
  applying a barrier absorbing up to 1743% of Strength for 8 seconds (tooltip); usable during the Global Cooldown;
  cooldown 30s. Veteran of War: 10 seconds off Shield Slam, Shield Throw, Shields Up and Shockwave. Empowered Shield Slam
  is effect 2435 (up to 2 stacks) and its barrier is effect 2229.
- Iron Wall (ability 973): Helena's Toughness cannot be reduced for 12 seconds; usable during the Global Cooldown;
  cooldown 90s. The buff is effect 1254.
- Measured Strike (ability 980): 71% of Strength physical damage to the target and nearby enemies; no cooldown. Veteran
  of War: 2 seconds off Shield Slam and Shield Throw. Damage falls off as sqrt(3/N) beyond 3 enemies (effect 1273).
- Power Strike (ability 982): 403.4% of Strength physical damage to the target; cooldown 6s, shortened by Haste at the
  cast. Veteran of War: 2 seconds off Shield Slam and Shield Throw.
- Shield Slam (ability 977): 601.496% of Strength physical damage to the target and 75.8% to other enemies near it;
  Cooldown Acceleration equal to Haste; generates 15% Toughness; 2 charges of 7.5s each. Lingering Concussion (effect
  2478) on the main target gives 3% reduced damage for 12 seconds, up to 5 stacks. Veteran of War: 3.0 seconds off
  Shockwave. The other enemies' hits lose damage as sqrt(8/N) beyond 8 enemies (effect 1264).
- Shields Up (ability 984): raises Toughness by 30% and Block chance by 25% for 12 sec; Cooldown Acceleration equal to
  Haste; each successful Block generates 3% Toughness; usable during the Global Cooldown; 2 charges, 30s each. The buff
  is effect 1282.
- Shield Throw (ability 985): 341.6% of Strength physical damage, bouncing to up to 5 additional nearby enemies; cooldown
  21s, shortened by Haste at the cast. Veteran of War: 3.0 seconds off Shockwave.
- Shockwave (ability 979): 383.3% of Strength physical damage to enemies in a large radius, slowing them for 5 seconds;
  generates 25% Toughness; cooldown 30s, shortened by Haste at the cast; up to 20 enemies, losing damage as sqrt(5/N)
  beyond 5. Veteran of War: 6 seconds off Shields Up. The hits are effect 1272 and the slow is effect 1270.
- Siegebreaker (ability 1515, Spirit ability): for 20 seconds Veteran of War's cooldown reduction is doubled, Helena
  takes 25% reduced damage, and Shield Slam, Shield Throw and Shockwave deal 25% increased damage; grants Spirit of
  Heroism. The buff is effect 2192.
- Sweeping Strike (ability 981): 375.6% of Strength physical damage to the target and nearby enemies, and Blood Rally for
  6 seconds (5% of max Health healed every second); enemies hit bleed for 60% of Strength physical damage every 1.5
  seconds for 12 seconds. Cooldown 30s; the hits lose damage as sqrt(1/N) beyond one enemy (effect 1274).
- Sweeping Strike's bleed is effect 1276 (EffectType.Dot, EffectLogic.CarryOverDuration): 60% of Strength physical
  damage every 1.5 s for 12 s, one bleed per enemy, ticking every hasted period with a partial final tick.
- **The Stag** (protective enchant 58): her description names Shields Up, "+12% damage reduction for 8 seconds". Each
  Shields Up cast applies effect 2862 (IncomingDamageMultiplier 0.88 MultiplyCompound, `duration` 8): JQ31WV9rwXykTxRh
  fight 8 (player 2) has 24 `applybuff` of 1002862 with `duration` 8000 and 169 `refreshbuff` at 193 Shields Up casts.

## Unverified

- Punishing Strikes (talent 644): successful blocks have a 6% chance to grant 2 stacks of Punishing Strikes (effect
  3095), and the next Measured Strike deals 100% increased damage and has 100% increased Veteran of War. No log has the
  talent.
- Sharpened Blade (talent 215): enemies with Sweeping Strike's bleed have 20% reduced attack speed, and Power Strike deals
  200% more damage to them. Effect 1276 (talent `SweepingStrikeApplied`, `IncreasedDamage.DamageMultiplier` 3) has the
  damage multiplier. No log has the talent.
- Sword and Board (talent 209): Power Strike has a 50% chance to replenish 1 charge of Shield Slam and grant Empowered
  Shield Slam for 12 seconds. One log has the talent (D1fBhVPkwYKXWbpr fight 1).
- The Toughness maximum is 7.7 × Strength × (1 + 2 × (Critical Strike + Haste + Expertise + Spirit)). Ability 977's
  tooltip: "Your maximum Toughness value (770% of Strength) is equal to 770% strength. Every 1% of Critical Strike,
  Haste, Expertise, and Spirit you have further increases the final amount by 2%". The 7.7 is the tuning value
  `MaxToughnessStrengthScaler` and the 2 is `MaxToughnessTotalSecondaryStatModifier`, both in the `Constants` of Second
  Wind (talent 219).
