# 0147. A sim to a target error reports its error so far and a fraction from the square-root law

Status: Accepted

## Context

A `target_error` above 0 is SimulationCraft's `target_error`: the margin of error of the mean at 95% confidence, in
percent of the mean, at which the sim ends. The margin falls with the square root of the fights, so the fights a target
needs are the fights so far times the error squared over the target squared. In a tank's sim with incoming damage the
value it reads is external healing required.

## Decision

- `SimSettings`: fight i of a Monte Carlo sim has seed `FirstSeed` + i. A `TargetError` above 0 ends the sim at that
  margin of error, and `Iterations` is then the most fights. In a sim of a tank with `IncomingDamage`, `TargetError` reads
  external healing required in place of DPS (`TargetErrorMoments`).
- `SimResult.MarginPercent` is the 95% confidence margin of error of the value `target_error` reads, in percent: of
  `MeanExternalHealingRequired` in a tank's sim, over the larger of it and `ExternalHealing.MarginFloorShare` of
  `MeanUnmitigatedDtps` (`TargetErrorMoments`), and of `MeanDps` in every other sim. It is infinite for a mean of 0.
- `SimProgress` counts the completed fights of a sim of `Fights` fights. A sim to a `TargetError` has its margin of error
  so far in `Error`, both in percent of the mean, and `Fights` is its most fights.
- `SimProgress.Fraction` for a sim to a target error is the larger of its share of the most fights and its share of the
  fights the target needs: target squared over error squared.
- `LocalSimEngine.SimulateAsync` keeps the error of the fights merged so far in a boxed object for the progress of a sim to
  a target error, because a boxed value is written and read whole across threads.

## Code

- `src/FellowshipSim.Engine/SimSettings.cs`: `SimSettings.FirstSeed`, `SimSettings.TargetError`, `SimSettings.Iterations`
- `src/FellowshipSim.Engine/SimResult.cs`: `SimResult.MarginPercent`
- `src/FellowshipSim.Engine/SimProgress.cs`: `SimProgress`, `SimProgress.Fraction`
- `src/FellowshipSim.Engine/LocalSimEngine.cs`: `LocalSimEngine.SimulateAsync`
