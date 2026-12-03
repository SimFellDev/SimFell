# 0313. SylvieSimTests counts fights with a death through a hook at the fight's first event

Status: Accepted

## Context

- The party exists only after the fight begins. Every member is there at the fight's first event.
- Measured in `SylvieSimTests`: with the damage pattern of generic hits at difficulty 47 and each member's own terms, the
  default action list has no death in 0.2% of 500 fights for Aeona and Vigour, and in 6.2% for Sylvie. A fight with no death
  is therefore no rule of the default action list.

## Decision

- `Hero.FightBegun` schedules the "Party deaths" event at `SimTime.Zero`. That event subscribes to each party member's
  `Died`.
- The training fight test prints its share of fights with no death and appends the line to
  `data/research/tank-healer/wp15-sylvie/sims.txt`. It asserts no share.

## Code

- `tests/FellowshipSim.Tests/SylvieSimTests.cs`: `SylvieSimTests`
