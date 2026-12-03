# 0330. Ardeos's damage over time effects run on one DotTracker

Status: Accepted

## Context

- Every hit and tick reads the effects on its enemy, and one hit's or tick's reads are mostly of one enemy.
- A `foreach` over `IReadOnlyList<T>` allocates an enumerator.
- Extending an effect changes its expiry and its queued event, and the enemy's list of effects stays the same.
- Talents and legendaries bind in any order. Crackling Inferno and Explosivo add burns of their own after other talents
  have bound to the hero's effects.
- Engulfing Flames runs as several copies side by side on one enemy. An action list reads it as one effect.
- The game skips a hasted periodic effect's partial final tick within a few server frames of its last tick.

## Decision

- `DotTracker._byTarget` keeps the effects per enemy as well as in `_active`, for speed: every hit reads the effects on
  its target (Devouring Flame).
- `DotTracker.On` caches the last enemy and its list in `_lastTarget` and `_lastOn`, for speed. An enemy's list changes
  in place, so the cached list stays valid.
- `DotTracker.Schedule` moves the queued event with `SimulationContext.Reschedule`, for speed: the event queue then holds
  no cancelled copy of the event.
- `DotInstance.Progress` is in base seconds of the tick period done at `DotInstance.LastUpdate`, and `DotInstance.Rate`
  is base seconds of the tick period done per second (haste and tick rate bonuses).
- `DotTracker.Count` and `SlowBurn.Bind`'s tick handler walk `DotTracker.On(target)` by index, with no copy of the
  list.
- `DotTracker.Expire` gives the partial final tick only when `PeriodicEffect.MinHastedPartialTickSeconds` or more has
  passed since `DotInstance.LastTickAt`, the rule of every hasted periodic effect.
- `Ardeos.ForEveryDot` runs its action on every `DamageOverTime` in `Ardeos.AllDots` and keeps it for every later one.
  `Ardeos.AddDot` runs the kept actions on a new effect.
- `Ardeos.FindOn` reads every copy of an effect on the enemy as one: it runs until its last copy runs out and has the
  stacks of every copy. `TargetEffectPick.Oldest` and `TargetEffectPick.Newest` read the copy applied first or last, and
  `TargetEffectPick.ExpiresFirst` the copy that runs out first, with its own expiry and stacks.

## Code

- `src/FellowshipSim.Core/Heroes/Ardeos/Abilities/DotTracker.cs`: `DotTracker._byTarget`, `DotTracker.On`, `DotTracker.Schedule`,
  `DotTracker.Count`, `DotTracker.Expire`
- `src/FellowshipSim.Core/Heroes/Ardeos/Abilities/DotInstance.cs`: `DotInstance.Progress`, `DotInstance.Rate`
- `src/FellowshipSim.Core/Heroes/Ardeos/Talents/SlowBurn.cs`: `SlowBurn.Bind`
- `src/FellowshipSim.Core/Heroes/Ardeos/Ardeos.cs`: `Ardeos.ForEveryDot`, `Ardeos.AddDot`, `Ardeos.FindOn`
