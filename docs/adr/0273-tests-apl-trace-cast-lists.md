# 0273. APL trace tests compare decisions with a fight's casts in the order the casts finish

Status: Accepted

## Context

- `RolledFight.Casts` lists a cast when it finishes. A cast still running at the fight's end is absent, and an instant
  cast started during another cast is listed before it.
- Ardeos casts Incinerate during the global cooldown (`use_off_gcd=1`), so a decision runs while the global cooldown
  lasts.
- In fight 16 of the `ProcReactionTests` run, Tariq's default list after a first line reading
  `buff.executioners_grin.up` (the fixture build's legendary proc) has 4 decisions inside the proc reaction time of the
  proc's gain.

## Decision

- `AplFightTraceTests` and `AplSwitchTargetTests` compare a traced fight's cast list with the decided casts in order, and
  accept 0 or 1 decided casts past the cast list's end.
- `AplOffGcdTests` expects Ice Blitz, instant, before the Frost Bolt it went during.
- `AplFightTraceTests` traces an Ardeos profile with Incinerate and Engulfing Flames, both `use_off_gcd=1`. Engulfing
  Flames is ready and higher in the list, and the decision during Incinerate's global cooldown refuses it.
- `ProcReactionTests` asserts at least one refused step in fight 16. A small engine change removing some of the 4
  decisions therefore leaves one.

## Code

- `tests/FellowshipSim.Tests/AplFightTraceTests.cs`: `AplFightTraceTests`
- `tests/FellowshipSim.Tests/Apl/AplSwitchTargetTests.cs`: `AplSwitchTargetTests`
- `tests/FellowshipSim.Tests/Apl/AplOffGcdTests.cs`: `AplOffGcdTests`
- `tests/FellowshipSim.Tests/Apl/ProcReactionTests.cs`:
  `ProcReactionTests.A_Debugged_Decision_Refuses_The_Cast_Of_A_Proc_Inside_The_Reaction_Time`
