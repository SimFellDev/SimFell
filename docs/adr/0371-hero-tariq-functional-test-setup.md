# 0371. Setup of Tariq's functional tests

Status: Accepted

## Context

- Any legendary also gives Mote of Creation's +10% main stat.
- Blessing of the Deathdealer (+6% crit damage) is the Amethyst gem node unlocked at 1500 gem power. 1499 gem power has
  every node but that one.
- At an exact haste breakpoint a tick lands on the end of an effect.
- Some Tariq talents are in no combat log. The engine marks them unverified.

## Decision

- `TariqLegendaries`' damage tests wear the legendary in both fights they compare.
- The Wild Swing crit damage test in `TariqAbilities` compares 1499 and 1500 Amethyst gem power.
- `TariqHasteBreakpoints` uses hastes off the exact breakpoints, except in a test of that breakpoint.
- `TariqTalents` follows the tooltips, for the talents no combat log has shown as well. How Bloodline's Fury follows
  haste is tested in `TariqHasteBreakpoints`.

## Code

- `tests/FellowshipSim.Tests/Functional/Tariq/Specific/TariqLegendaries.cs`: `TariqLegendaries`
- `tests/FellowshipSim.Tests/Functional/Tariq/TariqAbilities.cs`: `TariqAbilities`
- `tests/FellowshipSim.Tests/Functional/Tariq/TariqHasteBreakpoints.cs`: `TariqHasteBreakpoints`
- `tests/FellowshipSim.Tests/Functional/Tariq/TariqTalents.cs`: `TariqTalents`
