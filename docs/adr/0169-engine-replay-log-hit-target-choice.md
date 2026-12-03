# 0169. A hit that picks its own target takes the log hit nearest its expected landing

Status: Accepted

## Context

Chain Lightning's bounces land a fixed interval apart. A later log hit on the preferred enemy therefore belongs to a
later engine hit.

Some hits can only go to the hero's current target and share their damage ID with hits that pick a target, as Cascading
Blitz swallows do.

An ID with its own late window in `ReplayOptions.HitLateSecondsById` does not travel and lands at the engine's time. A
travel time learned from such an ID carries one mispairing into the next.

Engine and log hit times differ by a few milliseconds (server frames), and travelling hits land after the engine releases
them. Two pulses of one damage ID can land on one target in the same server frame. A proc pulse and a partial final pulse
can also land in the same server frame.

## Decision

- `LogOutcomeSource.ChooseTarget` with a preferred enemy takes the preferred enemy when it has a log hit landing now.
  Otherwise it takes the log hit nearest the expected landing, and the preferred enemy's hit wins a tie.
- `LogOutcomeSource.ChooseTarget` without a preferred enemy avoids the hero's current target, leaving its log hits for the
  hits that can only go there.
- `HitLedger.NextUnclaimedTarget` picks the free log hit landing closest to the release plus the ID's typical travel time.
  A hit on the avoided target wins only when closer by `ReplayOptions.AvoidedTargetPenaltySeconds`. A hit on the preferred
  target wins a tie within `ReplayOptions.SameTickSeconds`.
- `HitLedger.NextUnclaimedTarget` adds no travel time to the expected landing of an ID in
  `ReplayOptions.HitLateSecondsById`.
- `HitLedger.Groups` splits the hits of one ID into multi-target groups: hits landing within
  `ReplayOptions.HitGroupSeconds` of the group's first hit, each target at most once. A second hit on a target is another
  pulse.
- `HitLedger.ClaimGroup` takes the nearest unclaimed group in time.
- Between groups landing within a few milliseconds of each other, `HitLedger.ClaimGroup` gives a partial tick
  (`tickFraction` below 1) the group dealing clearly less than the previous one on the same targets
  (`ReplayOptions.PartialTickRatio`), and a full tick the group that does not. A mismatch adds
  `ReplayOptions.PartialMismatchPenaltySeconds` to the group's distance.

## Code

- `src/FellowshipSim.Engine/Replay/LogOutcomeSource.cs`: `LogOutcomeSource.ChooseTarget`, `HitLedger.NextUnclaimedTarget`,
  `HitLedger.Groups`, `HitLedger.ClaimGroup`, `HitLedger.GroupRatio`
