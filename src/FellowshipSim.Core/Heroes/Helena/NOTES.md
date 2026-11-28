# Helena: mechanics in the combat logs

The fights are the 18 Helena fights of patch 0.5.0.0 in `data/fights`, from `tools/fetch-fights.cs --hero Helena`.
7Q1wTztGbqpCm9ga fight 8 has no combatant info for its Helena, so it has no build and no replay.

## Resources

- Toughness is resource type 3: the amount and the maximum, in hundredths. The maximum changes during a fight
  (HrNZ6wQfFKGxybDR fight 1: 769,174 at 2.0s, 1,053,920 at 13.0s, 1,550,152 at 24.4s), so the replay compares the share
  of the maximum (`LogResources`).
- Spirit Points are resource type 4, as for every hero.

## Veteran of War

- Each reduction is twice the seconds its tooltip names. With the tooltips' seconds the replay finds Shockwave on cooldown
  at 718 of its logged casts, Shield Throw at 173 and Shield Slam at 112. With twice them, Shockwave is on cooldown at 3
  and Shield Slam at 14. Shield Throw is on cooldown at one logged cast each in D1fBhVPkwYKXWbpr fight 1,
  HgamNcX24tJ3qVQA fight 21 and mThk4v1f8WGbBd7Q fight 1, with 0.12 to 0.38 s left.
- Rising Spirit (effect 3115) comes with each Spirit Refund and stacks to 10, as for every hero.

## Abilities

- Shockwave's hits are effect 1272, all in the cast's server frame, on up to 20 enemies. Its slow is effect 1270.
- Shield Slam's hits on the main target and on the other enemies are all logged as 977, in the cast's server frame.
- Shield Throw's first hit lands 0.27-0.37s after the cast; each bounce lands 0.03-0.2s after the hit before it, on an
  enemy the shield has not hit yet. A cast has 3.5 hits on average (9,856 hits from 2,778 casts).
- Sweeping Strike's hits lose damage as sqrt(1/N): v8rhNxVc3PwDqzBA fight 4 @ 12.823 strikes 15 enemies, and each hit
  is 0.93-1.08 of the engine's sqrt(1/15) share. Its bleed ticks are effect 1276.
- Charge is cast up to 1.1s into a global cooldown.
- Razor Shrapnel (effect 2357) deals 40% of the Shield Throw hit that triggered it, in that hit's server frame, and never
  crits (3,260 hits).

## Talents

- Aftershock: Helena's hits on an enemy with the debuff (effect 2428) deal 1.19-1.23 times what they deal without it, as
  the game data's IncomingDamageScaler 1.2 says, against the tooltip's 30%.
- Siegebreaker with Martial Command at the tooltip's 25%, as log damage over the engine's on hits with no Aftershock (17
  fights):
  Shockwave 0.92, Shield Slam 0.94, Shield Throw 0.94, Attack 0.92, Power Strike 0.92, bleed 0.92, Charge 0.91,
  Measured Strike 0.98, Sweeping Strike 1.17 and Emerald Judgement 1.18; outside Siegebreaker each is 0.98-1.03. Effect
  1239's DamageScale x1.15 gives 0.92 of x1.25.
- The Best Defense (effect 1231) comes 389 times in 7 fights.
- Second Wind (effect 1215) comes 176 times in 4 fights; its build-up is effect 1214.
- Attack: 1,024 of 11,385 swings are a miss or a dodge (log hit types 0 and 7), a hit of 0 damage.
- A replay gives The Best Defense, Punishing Strikes and Second Wind at each gain of their buff in the log, and deals
  each Unscarred Soul hit the log has.
- Gleaming Shield: each stack of the buff (effect 3096, up to 10) adds 3% to the Armor Shield Slam's extra damage reads.
  With the stacks, Shield Slam's hits are 1.02 times the engine's (36,523 hits over 18 fights); with the build's Armor
  alone, 1.11.

## Damage taken (19 Helena slices of patch 0.5.0.0, `data/research/tank-healer/wp14-helena/`)

- Toughness's amount and maximum in the log are in hundredths of damage. A hit lowers Toughness by its amount before the
  absorbs × r / (1 − r) of the tier's reduction r: 0.0526, 0.1765, 0.3333 and 0.5385 at the four tiers, on physical and magic
  hits alike, though 18 of the 19 slices have Front Line Defender (`toughness-drops.txt`). A blocked hit lowers it by
  nothing.
- A hit's Toughness tier is that of the higher of two readings: the hit event's `targetResources` and Helena's event
  before it. Over the Helena slices of patch 0.5.1.0, the exact replay's damage after mitigation is 1.000 of the log's at
  the median on the 463 hits whose reading at the hit is of the higher tier and on the 1,457 whose reading before it is
  (`HelenaToughnessTierLogTests`). With the tier of her Toughness at her latest cast less her hits since, the hits of a
  tier below the log's read 1.10 to 1.33.
- Bluey's Gambit (effect 1422, × 0.95) has no log event. Fluttercall: Protect (1001485) on Helena from a Sylvie with
  talent 26 stands for it: her hits under it read 1.000 of the log's damage after mitigation with the term
  (bpjNZLD3v2GJAkWB fight 2, 2,484 hits), and on patch 0.5.0.0 they read 1.053 without it (dBgbn8wD1RxL7Kma fight 9,
  pWmcV42K39GHTLQX fight 23). Her 8,538 hits under it from a Sylvie without the talent read 1.000 (`BlueysGambitLogTests`).
- Hits not blocked, (`amount` + `absorbed`) / `unmitigatedAmount` falls with the Toughness tier at the hit:
  physical 0.285, 0.255, 0.217, 0.187, 0.160 at tiers 0 to 4; magic ticks 0.872 to 0.404 (`helena-logs.txt`).
- Blocks: 18.8% of the landed physical hits outside Shields Up and 52.2% inside it (base 0.15, Guarded Veteran 0.05, and
  Shields Up's 0.25 and Guarded Veteran's 0.05 more). Shields Up is up 92.8% of the time.
- Self-healing: Blood Rally 101.8 a second (5.97 heals a Sweeping Strike cast, so its period is not hasted), The Viper's
  Strike 279 a second where the build has the enchant (each heal 0.3 of the hit of its timestamp). Absorbs: the barrier 767
  a second (`duration` 12000), The Dragon's Embrace 496 a second (0.0600 of max health each).
- The barrier's pool loses each part it takes times 1, or 0.5 on a deduction crit: of 1,136 barriers removed before their
  12 s with no refresh between, absorbed over applied is 1.000 at p10, 1.258 at the median, and 1.98 or more in 32; Sentinel's
  Bastion - II (scaler 0.5) has 1.98 or more in 301 of 306 (every Helena slice of `data/fights`). A refresh of the barrier
  logs a `refreshbuff` with no `absorb`: 2,296 of them against 1,432 `applybuff`s.
- Casts a minute: Shields Up 10.9, Hold the Line 5.9, Shield Slam 19.9, Sweeping Strike 1.8, Siegebreaker 0.81, Taunt 0.94,
  Bash 1.12, Iron Wall 0.46, Grand Melee 0.41.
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
- Siegebreaker's Spirit of Heroism is effect 1350 (240 applications), never effect 2253.
