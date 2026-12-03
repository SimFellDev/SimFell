# 0003. Engine hot paths allocate nothing per call

Status: Accepted

## Context

Party targeting, pooled hits and periodic effects run many times in each fight. An allocation on these paths costs
speed, and a pooled object holding references keeps those objects alive.

## Decision

- `PartyTargets.LeastHealth` iterates the party by index, because a `foreach` over the list interface allocates its
  enumerator.
- `PendingHit.Clear` drops every reference, so a pooled hit keeps no hero, target or handler alive.
- `PeriodicEffect` sizes its `_events` list for the events it schedules at its start, so the list does not regrow. This
  is a speed measure.
- Ardeos's `Detonate._targets` (the enemies with an effect at the cast) and `Pyromania._others` (the other enemies in
  priority order) are fields kept between casts, so `Detonate.Execute` and `Pyromania.Execute` allocate no list per cast.

## Code

- `src/FellowshipSim.Core/Engine/PartyTargets.cs`: `PartyTargets.LeastHealth`
- `src/FellowshipSim.Core/Engine/PendingHit.cs`: `PendingHit.Clear`
- `src/FellowshipSim.Core/Engine/PeriodicEffect.cs`: `PeriodicEffect._events`, `PeriodicEffect.Begin`,
  `PeriodicEffect.BeginHasted`
- `src/FellowshipSim.Core/Heroes/Ardeos/Abilities/Detonate.cs`: `Detonate._targets`, `Detonate.Execute`
- `src/FellowshipSim.Core/Heroes/Ardeos/Abilities/Pyromania.cs`: `Pyromania._others`, `Pyromania.Execute`
