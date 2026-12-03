# 0176. A periodic effect's tick keeps the log tick it reserved across a lost or refreshed tick

Status: Accepted

## Context

An effect's duration can run out before a tick it asked for fires, as before its partial tick.

A log tick after a partial tick's time belongs to the next application on the enemy (Amethyst Splinter). In the Mara
combat logs new applications follow a partial tick and its removal closely: w7khnMKAa4TxXrmC fight 23 at 85.189 and
T2qLPpmMkrAtJ9B1 fight 18 at 53.144.

A refresh of a running effect (Vigour's Soulbrand) can pair the ask's entry with its prediction before the next ask. The
entry has then left `EffectTicks.Reserved`.

The effect's own cast chooses its enemies from its first tick's hits (Slaughter).

## Decision

- `LogOutcomeSource.TickAt`: when the tick asked for last never fired, the current tick takes its place and the log tick
  it reserved.
- `LogOutcomeSource.TickAt`: for a partial tick on a target, a reserved log tick later than the scheduled time plus
  `ReplayOptions.TickTimeToleranceSeconds` is released (`HitLedger.ReleaseTick`) for the next application.
- `LogOutcomeSource.TickAt` removes the last `EffectTicks.Reserved` entry only when the list is not empty.
- `HitLedger.FreeForTick` treats a log hit an engine hit chose as its target and has not matched yet as free for a tick.

## Code

- `src/FellowshipSim.Engine/Replay/LogOutcomeSource.cs`: `LogOutcomeSource.TickAt`, `LogOutcomeSource.EffectTicks`,
  `HitLedger.FreeForTick`, `HitLedger.ReleaseTick`
