# 0332. Ardeos's procs and their proofs in a replay

Status: Accepted

## Context

- A replay takes the log's attacks of a Fire Frogs cast's frogs as that cast's own.
- A Pyrophibian Frenzy frog leaps at any enemy.
- Pyromania picks the other enemies for Engulfing Flames in priority order: enemies without it first, then the most
  health first. The log shows the enemies gaining Engulfing Flames at the cast.
- A tick Spontaneous Combustion empowers is a grievous crit. Combat logs (Fc8v6yWxD14GQMnV fight 19, YC861NTRgLbmw4Qa
  fight 31): the share of grievous ticks matches the base chance at both fights' crit ratings.

## Decision

- `FireFrogs.Execute` rolls `FireFrogs.ConjuredProcKey` at chance 1.0 for each frog of the cast, so a replay matches the
  log's attacks of the cast to those frogs.
- `PyrophibianFrenzy.Bind` rolls `PyrophibianFrenzy.ProcKey` on each hit of the hero's effects. Its proof in a replay is a
  frog attack on any enemy.
- `Pyromania.Execute` rolls `Pyromania.TargetProcKey` at chance 1.0 for each other enemy in priority order. A replay takes
  the enemies the log shows gaining Engulfing Flames at the cast.
- `SpontaneousCombustion.Empower` rolls `Constants.Chance` on each Searing Blaze and Engulfing Flames tick, one proc key
  for each effect (`SpontaneousCombustion.SearingBlazeProcKey`, `SpontaneousCombustion.EngulfingFlamesProcKey`). A replay
  takes the grievous crit as the proof of the proc.

## Code

- `src/FellowshipSim.Core/Heroes/Ardeos/Abilities/FireFrogs.cs`: `FireFrogs.Execute`, `FireFrogs.ConjuredProcKey`
- `src/FellowshipSim.Core/Heroes/Ardeos/Talents/PyrophibianFrenzy.cs`: `PyrophibianFrenzy.Bind`
- `src/FellowshipSim.Core/Heroes/Ardeos/Abilities/Pyromania.cs`: `Pyromania.Execute`, `Pyromania.TargetProcKey`
- `src/FellowshipSim.Core/Heroes/Ardeos/Talents/SpontaneousCombustion.cs`: `SpontaneousCombustion.Empower`
