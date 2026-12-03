# 0345. Helena's Shield Throw targets, Siegebreaker's damage taken and Defiance differ between a sim and a replay

Status: Accepted

## Context

- In the logs Shield Throw's first hit often strikes another enemy than the cast's target, and a cast bounces fewer
  times than the 5 its tooltip allows.
- Siegebreaker (ability 1515) applies effect 2224 for 20 s with damage taken × 0.75 (tuning `IncomingDamageMultiplier`
  of ability 1515, MultiplyCompound) beside its buff, effect 2192, of the same 20 s. The logs have no event of effect
  2224 (Prvc4XmbdHBaVRKy fight 12).
- Defiance (talent 648) is effect 3094: Block chance + 0.05 (BlockChance Additive) and healing taken × 1.2
  (IncomingHealMultiplier) below 80% health.

## Decision

- `ShieldThrow.BounceProcKey`: a sim bounces to every enemy up to `Constants.MaxNumBounces`; a replay bounces as often
  as the log shows.
- `ShieldThrow.FirstTarget`: in a sim the first hit strikes the cast's target. In a replay it strikes the enemy of the
  log's first hit. Each enemy, the cast's target first, rolls `ShieldThrow.FirstHitProcKey` until one is the first hit's.
- `Siegebreaker.Buff` is effect 2192 and has effect 2224's damage taken × 0.75, so a replay applies the modifier with the
  logged buff.
- `Defiance.Buff` is a situational aura: up all fight in a sim with no change of Helena's health, applied and removed at
  each crossing of `Defiance.HealthThreshold` once her health changes, and following the log in a replay.

## Code

- `src/FellowshipSim.Core/Heroes/Helena/Abilities/ShieldThrow.cs`: `ShieldThrow.BounceProcKey`,
  `ShieldThrow.FirstHitProcKey`, `ShieldThrow.FirstTarget`, `ShieldThrow.Bounce`
- `src/FellowshipSim.Core/Heroes/Helena/Abilities/Siegebreaker.cs`: `Siegebreaker.Buff`
- `src/FellowshipSim.Core/Heroes/Helena/Talents/Defiance.cs`: `Defiance.Bind`, `Defiance.Buff`
