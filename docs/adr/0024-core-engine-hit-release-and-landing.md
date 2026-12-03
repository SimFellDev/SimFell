# 0024. A hit's random parts are decided at release and its damage at landing

Status: Accepted

## Context

A hit with a travel time lands after its release. The game computes the damage when the hit lands, from the stats at
that moment, and a hit whose target died while it travelled deals nothing.

## Decision

- `HitOutcome` is decided when a hit is released: its crit, its travel time before landing (`LandingDelay`) and its
  damage spread roll. The damage itself is computed when the hit lands, from the stats at that moment.
- `HitOutcome.Missed` marks a hit that never lands (its target died while it travelled). It deals no damage and
  triggers nothing.
- `RandomOutcomeSource.ResolveHit`: a hit at an enemy out of combat misses and rolls nothing. The tick of an effect with
  `PeriodicEffect.TicksAfterTargetDies` is the one exception: it hits its own target after that target dies.
- `PendingHit.Snapshot` makes a hit keep its numbers from its release in place of the stats at its landing.
- `PendingHit.Group` is the ability a hit with fixed numbers belongs to in the report (Heart Splitter's Exsanguinate).
- `IOutcomeSource.HitFinished` is called once a landed hit is dealt and everything it triggered (procs, follow-up hits)
  has run.

## Code

- `src/FellowshipSim.Core/Engine/Outcomes.cs`: `HitOutcome`, `HitOutcome.Missed`, `RandomOutcomeSource.ResolveHit`,
  `IOutcomeSource.HitFinished`
- `src/FellowshipSim.Core/Engine/PendingHit.cs`: `PendingHit.Snapshot`, `PendingHit.Group`
