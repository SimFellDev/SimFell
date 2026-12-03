# 0346. Helena's Toughness is a share of a maximum built on Strength and the secondary stats

Status: Accepted

## Context

- Combat logs give Toughness as resource type 3: the amount and the maximum, in hundredths.
- The maximum is 770% of Strength (tuning `MaxToughnessStrengthScaler` 7.7 of ability 960). Every 1% of Critical
  Strike, Haste, Expertise and Spirit raises the final amount by 2% (ability 977).
- A Toughness gain in the game data ("generates ... shareOfMaximum") is a share of the 770% of Strength, not of the
  raised maximum. Shields Up's gain is game data `Warmaster.Toughness.DefenceBuff.StrengthScaler`, 2.31 of Strength:
  0.3 of the 7.7.
- Toughness's damage reduction is effect 1249 `GE_Warmaster_Toughness`. Its magnitude
  `GMMC_Warmaster_Toughness_DamageReduction` is 1 minus the reduction of the current Toughness's tier and Front Line
  Defender's bonus. The log has no event of effect 1249.
- `GA_Warmaster_ToughnessMonitor.ReduceToughness` takes the hit's amount before the absorbs × r / (1 − r) off Toughness,
  r the tier's reduction without Front Line Defender's. A blocked hit costs none.
- Toughness decays by 1% of its maximum each 10 s from the first hit of a fight (tuning `ToughnessDecayFactor`,
  `ToughnessDecayPeriod`).
- Helena loses no Toughness while she has the tag `CustomGrantedTags.Warmaster.NoResourceLossSelfBuffActive`: under Iron
  Wall, under the Empowered Shield Slam barrier (Hold the Line), and for 1.1 s after a Shields Up cast. The 1.1 s are
  effect 2475 `GE_Warmaster_DefenceBuff_TemporaryToughnessLossProtection` (tuning
  `TemporaryTougnessLossProtection.DurationInSeconds` of ability 984).
- Second Wind counts the damage Toughness reduced (`GE_Warmaster_Talent_ToughnessBuff_Stacker`): |the hit's amount
  before the absorbs| × (1 / (1 − r) − 1), r without Front Line Defender's, for every hit that lands, a blocked one
  among them.

## Decision

- `Helena.Toughness` is a share of the maximum, 0 to 100. The maximum changes with Strength and the secondary stats, so
  the share is the quantity the engine and the log compare.
- `Helena.ToughnessStatMultiplier` is the maximum over 770% of Strength: 1 + 2 × (Critical Strike + Haste + Expertise +
  Spirit).
- `Helena.ToughnessMaximum` is `SecondWind.Constants.MaxToughnessStrengthScaler` × Strength ×
  `ToughnessStatMultiplier`, in damage.
- `Helena.GainToughness` takes a share of the 770% of Strength and divides it by `ToughnessStatMultiplier`. The gain is
  therefore a smaller share of a maximum the secondary stats have raised. `ShieldsUp.ToughnessShare` is 0.3.
- `Helena.ToughnessAura(tier)` is an internal aura for tiers 1 to 4 with damage taken × (1 − `ToughnessReduction(tier)`),
  MultiplyCompound on `StatType.IncomingDamageMultiplier`. It has the role of effect 1249.
- `Helena.ToughnessLossProtection` is the 1.1 s aura a Shields Up cast applies; `ShieldsUp.LossProtectionEffectId` is
  2475. `Helena.ToughnessLossProtected` has the role of the tag `NoResourceLossSelfBuffActive`: true under `IronWall.Buff`,
  while `HoldTheLine.BarrierUp`, or under `ToughnessLossProtection`.
- `Helena.ToughnessReduced` is raised for every landed hit with the damage Toughness reduced on it, for Second Wind.
- `Helena.BindToughness`: in a sim, before each hit the aura of her Toughness's tier applies. After the hit the
  Toughness cost is the hit's amount before the absorbs × r / (1 − r) as a share of `ToughnessMaximum`, r from
  `BaseReduction`. A blocked hit costs none, and no hit costs any under `ToughnessLossProtected`. The decay starts at the
  first hit and skips a period under the protection.
- In a replay (`Hero.FollowsLog`) Toughness comes from the log before each cast and has no decay. The tier's reduction is
  a factor of Helena's member (`PartyMember.IncomingDamageFactors`) in place of the aura, so a replayed hit changes no aura
  of hers. The hitting enemy's Lingering Concussion is a factor of her member in a sim and in a replay.
- A context of several fights keeps its `HeroMember`. `BindToughness` adds the `IncomingDamageFactors` factor once per
  member, guarded by `_factorMember`.

## Code

- `src/FellowshipSim.Core/Heroes/Helena/Helena.cs`: `Helena.Toughness`, `Helena.ToughnessStatMultiplier`,
  `Helena.ToughnessMaximum`, `Helena.GainToughness`, `Helena.ToughnessAura`, `Helena.ToughnessLossProtection`,
  `Helena.ToughnessLossProtected`, `Helena.ToughnessReduced`, `Helena.BindToughness`, `Helena.BaseReduction`,
  `Helena.LoseToughness`, `Helena.DecayToughness`
- `src/FellowshipSim.Core/Heroes/Helena/Abilities/ShieldsUp.cs`: `ShieldsUp.LossProtectionEffectId`,
  `ShieldsUp.ToughnessShare`, `ShieldsUp.Execute`
