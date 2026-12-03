# 0033. RealPpm rolls a proc per minute as the game's RollProcPerMinute does

Status: Accepted

## Context

The game rolls a proc per minute in `RollProcPerMinute`, with a drought factor on the time since the last proc and a
floor on the chance until the stream's first proc.

## Decision

- With R the hasted rate, `RealPpm.Roll`'s chance is the drought factor times the time since the last roll per minute
  times R. The drought factor is `DroughtSlope` and `DroughtOffset` on the time since the last proc, capped at
  `LongestDroughtSeconds` (1000). Until the stream's first proc the chance is at least R over `FirstProcFloorDivisor`.
- `RealPpm.DroughtSlope` (0.05) and `RealPpm.DroughtOffset` (3.5) are the slope and offset of the drought factor,
  applied on R times seconds.
- `RealPpm.FirstProcFloorDivisor` (8.0) is the game's `FirstProcChanceFloorPPMDivisor` at its default.
- The stream's times start at the dungeon's start. Nothing clears them or the first proc within a run.
- `usesHaste` is the game data's `scalesWithHaste`. `rateScale` is an ability's own factor on the rate at each roll,
  from the game data's formula.

## Code

- `src/FellowshipSim.Core/Engine/RealPpm.cs`: `RealPpm`, `RealPpm.Roll`, `RealPpm.DroughtSlope`, `RealPpm.DroughtOffset`,
  `RealPpm.LongestDroughtSeconds`, `RealPpm.FirstProcFloorDivisor`
