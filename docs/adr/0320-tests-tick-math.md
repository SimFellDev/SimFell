# 0320. TickMath adds 1e-9 before the floor of a tick count

Status: Accepted

## Context

In floating point, 2.8 / 0.4 is 6.999999999999999. The tick count of 2.8 seconds at a period of 0.4 seconds is 7.

## Decision

`TickMath.FullTicks` is floor(duration / tick + 1e-9). `TickMath.PartialTick` compares the time left after the full
ticks with its threshold less 1e-9, and with no threshold counts a partial tick for more than 1e-9 seconds left.

## Code

- `tests/FellowshipSim.Tests/Functional/Harness/TickMath.cs`: `TickMath.FullTicks`, `TickMath.PartialTick`
