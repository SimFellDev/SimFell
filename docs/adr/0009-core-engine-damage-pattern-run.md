# 0009. A damage pattern's kinds run in their phase's active time on the party's dice

Status: Accepted

## Context

A damage pattern is generic hits with no enemy casting, so no game record has them. `SimTime` has whole milliseconds,
so a damage over time's last tick can fall up to 1 ms past its end.

## Decision

- `DamagePattern.AbilityId` is 0 for every kind's hit, because no game record has the damage pattern.
- `DamagePatternHits.BeginTraining` runs a training fight as a boss phase from its start, with the fight's first training
  dummy as each hit's enemy. An aura of the hero's on the dummy with the outgoing damage attribute therefore scales the
  hits, and a proc of the hero's on its attacker hits the dummy.
- `DamagePatternRun.Update` runs a kind's events while its phase is active. Outside it, the time to the kind's next event
  waits, and the event comes that much later in the kind's next active time. A kind therefore has one event per interval
  of active time. The first event is `IncomingHitKind.First` seconds of active time in, or one rolled interval.
- A burst's casts after the first and a damage over time's ticks come at their own times. A cast outside the kind's phase
  hits no one.
- Member picks, spread rolls and log-normal interval rolls all use `SimulationContext.PartyRng`.
- A hit goes only to a picked member with `PartyMember.TakesDamage`. In a tank's sim a pick of another member therefore
  hits no one.
- `DamagePatternRun.Line.Tick` treats a tick up to 1 ms past the damage over time's end as the last tick.

## Code

- `src/FellowshipSim.Core/Engine/DamagePattern.cs`: `DamagePattern.AbilityId`
- `src/FellowshipSim.Core/Engine/DamagePatternHits.cs`: `DamagePatternHits.BeginTraining`
- `src/FellowshipSim.Core/Engine/DamagePatternRun.cs`: `DamagePatternRun.Update`, `DamagePatternRun.Line.Tick`
