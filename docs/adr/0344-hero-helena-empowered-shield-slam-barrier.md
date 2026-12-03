# 0344. The Empowered Shield Slam barrier's duration, amount and consumption follow the game data and the logs

Status: Accepted

## Context

- The barrier is effect 2229. Its duration is tuning `AbsorbProc.Duration` 12 of ability 977; the tooltip says 8. The
  barrier's `applybuff` has `duration` 12000 in Prvc4XmbdHBaVRKy fight 12 and xkGbdm8aNDwTcgjF fight 2.
- The absorb amount is 17.43 × Strength × (1 + Expertise): tuning `AbsorbProc.StrCoefficient` 17.43 of ability 977 and
  the caster terms of `Ability.BaseHeal` with no HealScale. It is WP05's absorb amount, native `CrAddOnAbsorbValue` at
  0x14521BE40.
- Effect 2229's record has no AbsorbConsumptionScaler, and the absorb pass takes 1.0 for an effect with none (binary
  0x1450E4E35, `data/research/tank-healer/absorb-driver/answer.md`).
- Combat logs, every Helena slice in `data/fights`: of 1,136 barriers removed before their 12 s with no refresh between,
  the absorbed parts over the applied amount are 1.000 at p10, 1.258 at the median and 1.98 or more in 32. A ratio of 1
  to 2 is a pool losing each part times 1, or 0.5 on a deduction crit. Sentinel's Bastion - II (scaler 0.5 in its record)
  has 1.98 or more in 301 of 306 on the same slices.
- Unscarred Soul (talent 390): "The absorb shield from your Empowered Shield Slams takes 20% reduced damage & enemies
  that attack you while it is active take 100% Strength physical damage." The barrier loses 0.8 of each part it takes
  (tuning `MeleeCleaveAbsorbBuff.ReducedDamageReflectDamage.AbsorbDamageMultiplier` 0.8, effect 2339). The reflect is
  ability 1591 and its hits are effect 2340. UNVERIFIED: no logged Helena has the talent.
- Unscarred Soul's trigger is each enemy damage event on Helena with damage while her barrier holds: the health lost plus
  the absorbed part above 0, which is `Event.Incoming.Damage` with `TotalHealthChange` below 0. The hit that uses the
  barrier up is among them.

## Decision

- `HoldTheLine.BarrierSeconds` is `ShieldSlam.Constants.AbsorbProcDuration`, 12 s.
- `HoldTheLine.ApplyBarrier` applies `HoldTheLine.Barrier` and an absorb of `BarrierStrengthCoefficient` × Strength × (1 +
  Expertise) for `BarrierSeconds`.
- `HoldTheLine.BarrierLoggedConsumptionScaler` is 1.0. `HoldTheLine.BarrierConsumptionScaler` is the scaler as applied;
  `UnscarredSoul.Bind` sets it to `BarrierLoggedConsumptionScaler` × 0.8.
- `UnscarredSoul.Bind`: in a sim, each enemy hit on Helena with `DamageTaken.Amount` + `DamageTaken.Absorbed` above 0
  deals the reflect to the enemy while `HoldTheLine.BarrierAbsorb` has not ended, the hit that uses it up included. A
  replay deals each reflect hit the log has, through the defensive proc `UnscarredSoul.ProcKey`.

## Code

- `src/FellowshipSim.Core/Heroes/Helena/Abilities/HoldTheLine.cs`: `HoldTheLine.BarrierSeconds`,
  `HoldTheLine.BarrierLoggedConsumptionScaler`, `HoldTheLine.BarrierConsumptionScaler`, `HoldTheLine.ApplyBarrier`
- `src/FellowshipSim.Core/Heroes/Helena/Talents/UnscarredSoul.cs`: `UnscarredSoul.Bind`, `UnscarredSoul.Reflect`
