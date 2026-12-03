# 0363. Ice Comet: a snapshot at the cast, an impact after a delay, and Rising Talons, Cold Shower and Avalanche built on it

Status: Accepted

## Context

- Ice Comet is ability 1018. Combat logs report every Ice Comet's damage, cast or free, under ability 2227; the casts are
  logged as 1018.
- Combat logs (n7zxK8harZT2wjDB fight 9, PCaMVTFbZzNLrfx3 fight 5; 193 casts): a comet's impact comes within a few server
  frames of 0.30s plus 1.0s / (1 + haste) after the cast. Damage and crit chance are those at the cast. Icy Flow's
  reduced impact delay comes off the hasted part.
- Rising Talons is ability 2224 (Icy Talons) and replaces Ice Comet. It counts as an Ice Comet for talents (Avalanche, the
  spender crit buffs) and spends all Winter Orbs.
- Combat logs (10 Rime logs, 626 casts): Rising Talons has one wave of spikes per Winter Orb. The first erupts a fixed
  delay after the cast, a whole number of server frames, and the next ones a few server frames apart at any haste.
- Combat logs: every Rising Talons wave keeps the damage of the cast even if buffs drop before it lands
  (yMAZVJL9hTpFjqbC fight 7 @ 168.5, 207.4, 234.1). Each wave hits the enemies present when it erupts (@ 32.358: an enemy
  appearing after the cast is hit by every wave). The target falloff is fixed at the cast (PrkThcx8Y3RgVXyq @ 38.61:
  waves on 19, 7 and 3 enemies deal the same per hit).
- Per the user: only the first Rising Talons wave is the comet's impact for Frostweaver's Wrath. Free Ice Comets of Cold
  Shower and Avalanche stay plain Ice Comets even with Icy Talons. Cold Shower's comet can trigger Avalanche; Avalanche's
  own comets cannot.
- Cold Shower is talent 657: each Freezing Torrent tick has a chance to cast a free Ice Comet on the target.
- Avalanche is talent 48 (game data): Ice Comet has an 18% chance of one extra comet and a 9% chance of two. Combat logs
  (n7zxK8harZT2wjDB fight 9): each extra comet strikes a fixed number of server frames after the impact before it.

## Decision

- `IceComet.DamageLogId` is `IceComet.DamageId` (2227).
- `IceComet.Launch` snapshots damage, crit chance and crit power at the cast and schedules the impact after
  `IceComet.ImpactDelayFixedSeconds` (0.30) plus `IceComet.ImpactDelayHastedSeconds` (1.0), less
  `CurrentCast.DelayReductionSeconds`, over (1 + haste). The fixed part is the earliest usual time, so an impact never
  comes after the moment it lands in the log.
- `IceComet.ImpactCritChanceBonuses` are read once per impact, as it strikes.
- `IceComet.FreeCast` resolves through `ResolveCast` as an Ice Comet cast, so talents that add to the next Ice Comet
  apply. With `countsAsCast` its impact raises `IceComet.Struck`. `ColdShower.Bind` passes `countsAsCast: true` and
  `Avalanche.Bind` passes `false`. Both free casts go through the `IceComet` instance, never through `RisingTalons`.
- `RisingTalons` derives from `IceComet` and overrides only `MeetsRequirements` and `Execute`. `RisingTalons.Execute`
  spends every Winter Orb and schedules one wave per orb at `RisingTalons.FirstWaveDelaySeconds` (0.30) plus
  `RisingTalons.WaveIntervalSeconds` (4/30) per wave. These are the earliest usual times, so a wave never comes after the
  moment it lands in the log.
- `RisingTalons.Execute` fixes damage, the target falloff over the enemies at the cast, crit chance (with
  `CritChanceBonus` and `CurrentCast.CritChance`) and crit power at the cast. Each wave calls `IceComet.Impact` with
  `fixedFalloff: 1.0` on the enemies present when it erupts.
- Only the first wave reads `ImpactCritChanceBonuses` and raises `Struck`.
- `Avalanche.Bind` subscribes to `Struck` on every `IceComet` of the hero. It rolls `Avalanche.ProcKey` at
  `AnyExtraChance` (0.18 + 0.09) for one extra comet, then `Avalanche.SecondProcKey` at `SecondExtraChance`
  (0.09 / 0.27) for a second. These are the game's odds with one roll per extra comet. Extra comet i strikes
  i x `Avalanche.CometSpacingSeconds` (5/30) after the impact that raised `Struck`.
- The Avalanche test reads both rolled chances and checks the totals of 18% for one extra comet and 9% for two.

## Code

- `src/FellowshipSim.Core/Heroes/Rime/Abilities/IceComet.cs`: `IceComet.DamageId`, `IceComet.ImpactDelayFixedSeconds`,
  `IceComet.ImpactDelayHastedSeconds`, `IceComet.FreeCast`, `IceComet.Launch`, `IceComet.Impact`,
  `IceComet.ImpactCritChanceBonuses`, `IceComet.Struck`
- `src/FellowshipSim.Core/Heroes/Rime/Abilities/RisingTalons.cs`: `RisingTalons.FirstWaveDelaySeconds`,
  `RisingTalons.WaveIntervalSeconds`, `RisingTalons.Execute`
- `src/FellowshipSim.Core/Heroes/Rime/Talents/ColdShower.cs`: `ColdShower.Bind`
- `src/FellowshipSim.Core/Heroes/Rime/Talents/Avalanche.cs`: `Avalanche.AnyExtraChance`, `Avalanche.SecondExtraChance`,
  `Avalanche.CometSpacingSeconds`, `Avalanche.Bind`
- `tests/FellowshipSim.Tests/Functional/Rime/RimeTalents.cs`:
  `RimeTalents.Avalanche_Has_An_18_Percent_Chance_Of_1_Extra_Comet_And_9_Percent_Of_2`
