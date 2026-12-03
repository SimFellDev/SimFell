# 0342. Each Gunde cast's Rend is one RendCast, with its empowerments fixed at the cast

Status: Accepted

## Context

- Serrated Edge's tooltip: "Your next damaging ability converts an additional share of the damage dealt into Rend."
  Serrated Edge's and Crimson Strikes' tooltips: neither interacts with Bloodbound Spirit ("Serrated Edge does not
  interact with your Bloodbound Spirit ability").
- Combat logs (n7zxK8harZT2wjDB fight 9, Chains#3 @ 108.0): Grim Carve uses Serrated Edge as it is cast, and every spin
  adds the full Serrated Edge share of its damage.
- Blueprint GA_Gunde_Passive_PerTargetAccumulatedBleed_Monitor (build 26320967) tests Reign in Blood's granted tag on
  each damage event it handles (offsets 1068 and 2732), and adds Reign in Blood's and Frenzied Reign's bonuses before
  the scaler (offsets 3498, 3573 and 3749). Bloodbound Spirit's Rend is the whole share times `DotScaler`, those
  bonuses included.
- Combat logs (Rend debuff stacks, 20 fights of patch 0.5.0.0): a Grim Carve spin after Reign in Blood ends adds 0.49 of
  its damage from a cast in it (median, 497 spins in 16 fights, e.g. 8vb2pTAhFQRcktaD fight 2, PFtrX9RZJxmv1QfT fight
  2), and a spin in it adds 1.05 from a cast before it (219 spins in 13 fights, e.g. 67qwcRKCWYFzyxPA fight 6,
  VP9bnawhd6prjfKN fight 8). Bloodbound Spirit pulses: 1.00 out of it from a cast in it (66 pulses, 9 fights), 2.08 in
  it from a cast before it (585 pulses, 13 fights, e.g. XQHxvNmwRp8TcMJG fights 2 and 3).
- Crimson Strikes empowers both Double Strike hits.
- Combat logs (Y4wpb2f3gc8LqJDX fight 25, 6 casts with both strikes crit): Bleeding Hearts' extra Heart Splitter strike
  is below the cast's strike. It has no share of the cast's Crimson Strikes multiplier.
- Blood Arc grants Crimson Strikes after its own hits.
- Gunde rolls his Spirit Refund only for abilities that apply Rend. A Murder of Crows stack makes that roll certain.
  Owed in Blood applies Rend and rolls no Spirit Refund.
- The talent's and its buff's name in combat logs is "Crimson Strikes"; the game data's `TalentName` is
  "Crimson strikes".

## Decision

- `GundeAbility.BeginRend` starts each cast's `RendCast`: the ability's `RendShare` plus `Gunde.SerratedEdgeShare`,
  which the cast uses up, and the product of `Gunde.RendCastMultipliers`. Every hit of the cast, each Grim Carve spin
  included, takes that share and multiplier.
- `RendCast.ShareAt` is the cast's share plus each of `Gunde.RendShareBonuses` (Reign in Blood, Frenzied Reign) as the
  hit lands, times the scaler.
- `GundeAbility.TakesRendEmpowerments` is true for every ability with a `RendShare`.
  `BloodboundSpirit.TakesRendEmpowerments` is false, so neither Serrated Edge nor Crimson Strikes applies to it.
  `BloodboundSpirit` sets `RendShareScaler` to `Constants.DotScaler`. `GundeAbility.RendShareScaler` is the game's
  Bloodbound Spirit `DotScaler` tuning value, a multiplier on the whole share with its bonuses, and 1.0 for every other
  ability.
- `DoubleStrike.Execute` deals both hits in one `GundeAbility.RendingPulse`, so one Crimson Strikes multiplier covers
  both.
- `HeartSplitter.Strike` with `extra` divides the hit by `RendCast.DamageMultiplier`.
- `CrimsonStrikes.Bind` removes the buff on each `Gunde.RendPulse`. Blood Arc's own pulse raises `RendPulse` before
  `BloodArc.Arced` grants the buff, so the pulse leaves the new buff in place.
- `CrimsonStrikes.Name` is `CrimsonStrikes.LogName`, "Crimson Strikes", the combat logs' name.
- `RendCast.Landed` calls `Gunde.RendCastLanded` at the cast's first landed hit, which rolls the Spirit Refund.
  `MurderOfCrows.Bind` adds a stack's guaranteed refund to `Hero.GuaranteedSpiritRefunds`. `OwedInBlood.Execute` adds
  its Rend through `Rend.Apply`, with no `RendCast`.

## Code

- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/GundeAbility.cs`: `GundeAbility.BeginRend`, `GundeAbility.RendingPulse`, `GundeAbility.RendShareScaler`, `GundeAbility.TakesRendEmpowerments`, `RendCast.ShareAt`, `RendCast.Landed`
- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/BloodboundSpirit.cs`: `BloodboundSpirit.TakesRendEmpowerments`, `BloodboundSpirit` constructor
- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/DoubleStrike.cs`: `DoubleStrike.Execute`
- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/HeartSplitter.cs`: `HeartSplitter.Strike`
- `src/FellowshipSim.Core/Heroes/Gunde/Abilities/OwedInBlood.cs`: `OwedInBlood.Execute`
- `src/FellowshipSim.Core/Heroes/Gunde/Talents/CrimsonStrikes.cs`: `CrimsonStrikes.Bind`, `CrimsonStrikes.LogName`
- `src/FellowshipSim.Core/Heroes/Gunde/Talents/MurderOfCrows.cs`: `MurderOfCrows.Bind`
- `src/FellowshipSim.Core/Heroes/Gunde/Gunde.cs`: `Gunde.RendCastLanded`, `Gunde.RendShareBonuses`, `Gunde.RendCastMultipliers`
