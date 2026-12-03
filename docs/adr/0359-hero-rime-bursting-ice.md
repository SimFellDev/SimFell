# 0359. Bursting Ice: a hasted debuff timer per cast, ended by its enemy's death, with Winter's Embrace divided out

Status: Accepted

## Context

- Bursting Ice is ability 1031. Its debuff is effect 1395, its pulse damage effect 1396, and Winter's Embrace effect 2303.
- Tooltip: "Winter's Embrace does not affect Bursting Ice."
- Effect 1395 is tagged `EffectType.Dot`. A haste change inside a pulse repeats that pulse a server frame later.
- Effect 1395 has `EffectLogic.RemoveOnDeath`. Combat logs (Rime's 15 fights of patch 0.5.0.0) end debuffs early, nearly
  all with no pulse at the removal. Winter's Embrace ends with them (GWChJ8P7tn6fHgV3 fight 20 @ 352.564).
- Combat logs (10 Rime logs, 526 Bursting Ice debuffs): the final pulse deals the fraction of a pulse period left when
  the debuff runs out.
- A pulse's Anima comes through ability 1033. Ability 1033 ends inside the pulse, and an ability's end flushes the
  server's ability queue.

## Decision

- `BurstingIce.DamageScaleFor` divides each `MultiplyCompound` `DamageScale` modifier of `BurstingIce.WintersEmbrace` out
  of the hero's damage scale while Winter's Embrace is up.
- `BurstingIce.Execute` runs the debuff's pulses on `PeriodicEffect.BeginHasted`, the period timer for an
  `EffectType.Dot` effect, with `partialFinalTick: true`. The final pulse's `fraction` scales its damage in
  `BurstingIce.DealPulse`.
- `BurstingIce.Execute` subscribes to `SimulationContext.EnemyDemising` for the debuff's enemy. That enemy's death stops
  the debuff with no pulse. The debuff's `onEnd` removes the subscription, and the last debuff to end removes Winter's
  Embrace (`BurstingIce._activeDebuffs`).
- Each pulse sets `Hero.QueueFlushingTick` to the pulse's damage log ID and period timer. A cast the ability queue held
  then runs inside the pulse.

## Code

- `src/FellowshipSim.Core/Heroes/Rime/Abilities/BurstingIce.cs`: `BurstingIce.DamageScaleFor`, `BurstingIce.Execute`,
  `BurstingIce.DealPulse`, `BurstingIce.WintersEmbrace`
- `src/FellowshipSim.Core/Domain/Hero.cs`: `Hero.QueueFlushingTick`
