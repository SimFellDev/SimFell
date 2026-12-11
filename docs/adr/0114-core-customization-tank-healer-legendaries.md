# 0114. Tank and healer legendary powers

Status: Accepted

## Context

- Everlasting Spirit's graph (game build 27271866) sets its pulse's DamageScale to 1 +
  `Constants.AgilityCoefficientMultiplierPerStack` (0.4) × the Serenity stacks consumed, over
  `Constants.AgilityCoefficient` (0.35). The pulse comes when effect 1510 is applied (934 of 934 hits in three fights of
  two reports).
- Fortress in the Sands' effect 3367 is the linked effect of Solar Shield's effect 2551 on its target under legendary power
  579.
- Light's Reverence is legendary power 565 (Vigour). Dawnbreaker Orb stops after 2000 units, waits 1.5 s, returns hitting
  each target again, and deals 25% more damage and healing. Record `changes`: DamageScale and HealScale MultiplyCompound 1.25
  on ability 992 and effects 1310 and 1311. Tuning: `PingPong.MaxDistance` 2000, `AtPivotWaitTime` 1.5,
  `PassiveDamageAndHealScaler` 1.25. Game-data-authority: the orb clears its hit list at the turn. Each of the 24 Vigour
  slices of the patch has the power.
- Solar Glare is legendary power 605: enemies hit by Solar Blades deal 20% reduced damage to the player for 5 seconds, and
  Solar Blades has a 30% chance of +100% additional critical strike chance. Effect 2727 "Blinding Horizon" goes on each enemy
  hit. Combat logs XyGpcHjNaAzgk7mW fight 20 @ 11.121: every enemy Solar Blades hits gets it.
- Blinding Horizon's `CRActorDependencyComponent` multiplies Xavian's IncomingDamageMultiplier (MultiplyCompound) by
  `Constants.DamageReductionIncomingDamageMultiplier` against the enemy with the debuff (row
  `AtTargetInstantAoe.Talent.DamageReduction.IncomingDamageMultiplier`). It applies to that enemy's hits on him. The combat
  log has no event for it.
- Unrelenting Thicket is legendary power 609: Ironleaf Ward spawns 4 Prickly Vines (game data `NumberTurretsSpawned`) at
  each commit, has 2 charges and gains Cooldown Acceleration equal to Haste. Each vine is the ability's 27 s vine (monitor
  ubergraph 428).
- Unyielding Bloom is legendary power 411 (effect 2172): 50% of Heartbloom overhealing becomes an absorb for up to 15 seconds,
  capped at 1000% of Intellect, and damage absorbed by it is reduced by 50% (absorb consumption scaler `Constants.DamageScaler`
  0.5). Game data (Sylvie's overheal monitor): a Heart Bloom pulse's overheal times `OverhealScaler` 0.5 (376) is added to the
  member's remaining Unyielding Bloom, clamped to 10 x Intellect x (1 + Expertise) (526 to 970). The absorb is applied again
  with the sum (1054 to 1369), times (1 + Expertise).
- The (1 + Expertise) factor is the caster term of `CrAddOnAbsorbValue` (0x14521BE40). Combat logs of the Sylvie slices of
  patch 0.5.1.0 (`UnyieldingBloomLogTests`): of 3,102 first absorbs on a player, 3,067 are 0.5 x the Heart Bloom pulse's
  overhealing x (1 + Expertise) within 1%, and none is 0.5 x the overhealing. Example: 8vb2pTAhFQRcktaD fight 2 at 24.187 s,
  1,734 of 2,534 overhealing at Expertise 0.368. The next pulse's absorb is (1,734 + 0.5 x 4,726) x 1.368 = 5,605 (log
  5,606).

## Decision

- `EverlastingSpirit.Bind` pulses at each Serenity for 0.35 × (1 + 0.4 × stacks) of Agility, and applies
  `EverlastingSpirit.Buff` with IncomingDamageMultiplier × (1 - 0.005 × stacks).
- `FortressInTheSands.ReductionEffectId` is 3367.
- `LightsReverence.Bind` sets `DawnbreakerOrb.ReturnPass` and adds `Constants.PingPongPassiveDamageAndHealScaler` to the orb's
  power multipliers.
- `SolarGlare.Bind` applies `SolarGlare.Debuff` to every enemy Solar Blades strikes. `SolarGlare.SelfReduction` is an internal
  aura in `Xavian.EnemyAuraDependencies`, paired with the debuff.
- `UnrelentingThicket.Bind` spawns `Constants.NumberTurretsSpawned` Prickly Vines at each Ironleaf Ward.
- `UnyieldingBloom.Bind` adds the pulse's overheal times `Constants.OverhealScaler` to the member's active Unyielding Bloom,
  clamps the sum to `Constants.MaxAbsorbMainStatFraction` x Intellect x (1 + Expertise), and multiplies the clamped sum by
  `UnyieldingBloom.ExpertiseFactor`.

## Code

- `src/FellowshipSim.Core/Customization/Legendaries/EverlastingSpirit.cs`: `EverlastingSpirit.Bind`, `EverlastingSpirit.Buff`
- `src/FellowshipSim.Core/Customization/Legendaries/FortressInTheSands.cs`: `FortressInTheSands.ReductionEffectId`
- `src/FellowshipSim.Core/Customization/Legendaries/LightsReverence.cs`: `LightsReverence.Bind`
- `src/FellowshipSim.Core/Customization/Legendaries/SolarGlare.cs`: `SolarGlare.Bind`, `SolarGlare.SelfReduction`
- `src/FellowshipSim.Core/Customization/Legendaries/UnrelentingThicket.cs`: `UnrelentingThicket.Bind`
- `src/FellowshipSim.Core/Customization/Legendaries/UnyieldingBloom.cs`: `UnyieldingBloom.Bind`, `UnyieldingBloom.ExpertiseFactor`
