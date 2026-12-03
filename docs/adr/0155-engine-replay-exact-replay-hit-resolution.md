# 0155. An exact replay resolves hits, heals and delays from the log's values

Status: Accepted

## Context

An exact replay casts at the log's times. The player's reaction delays are therefore already in those times.

A logged hit has its spread in its amount.

A hit released at a target that dies in the log before the hit could land has no log hit. Its flight can be as long as
the longest flight seen for its damage ID. Frost Bolt's flight varies with distance.

The engine has no blocks. A log hit's `UnblockedAmount` is its amount before its block.

## Decision

- `LogOutcomeSource.ResolveHit`: a hit whose target dies in the log before it could land is a missed hit. It deals no
  damage and triggers no procs or counters. The window runs from `ReplayOptions.SameTickSeconds` before the release to
  `HitLedger.LongestTravelSeconds` of the damage ID plus a server frame after it.
- `LogOutcomeSource.ReactionDelay` returns zero.
- `LogOutcomeSource.RollIncomingSpread` returns 1 for a logged hit. Without a logged hit it rolls on
  `SimulationContext.PartyRng`.
- `LogOutcomeSource.ResolveHeal` matches a heal to the log's unclaimed heal of the same ability ID on its target nearest
  now, within `ReplayOptions.HealMatchSeconds`. The heal's crit is the log heal's. Its spread is 1, the middle of the range
  the measure compares the log's heal with. A heal with no log heal does not crit.
- `HitPair.Ratio` divides the log hit's `UnblockedAmount` by `HitPair.EngineAmount`.

## Code

- `src/FellowshipSim.Engine/Replay/LogOutcomeSource.cs`: `LogOutcomeSource.ResolveHit`, `LogOutcomeSource.ReactionDelay`,
  `LogOutcomeSource.RollIncomingSpread`, `LogOutcomeSource.ResolveHeal`, `HitLedger.LongestTravelSeconds`, `HitPair.Ratio`
