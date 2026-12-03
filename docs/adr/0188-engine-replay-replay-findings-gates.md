# 0188. Statistical gates of replay findings and the findings document's format

Status: Accepted

## Context

A replay review groups a fight's issues into findings, one per damage ID, resource, aura, ability or proc. The gates
that place a damage ID in a group compare means of log over engine ratios, and a small sample has a spread of its own.
A review tries every aura on every damage ID as a split, so it tests many candidate splits in each fight.

A swap between two hits of one release keeps the release's total. A wrong multiplier moves the release's totals with
its hits. The replay takes the log's state after every step's check (`ReplayDriver`), so each resource or aura issue is
one step's difference, and the differences add up. A difference on one step and its opposite on the next step is one
event logged on the other side of the reading.

A person downloads the findings JSON from a review and hands it to `/replay-fix` (fields in `docs/REPLAY_ACCURACY.md`).
A reader takes one finding from the file at a time. A browser worker runs the code writing it. Every engine state in a
finding is a page of auras.

## Decision

- `ReplayFindings.CalibrationTolerance` (0.02) is the calibration target of docs/REPLAY_ACCURACY.md: a mean log/engine
  ratio within 0.02 of 1.
- `ReplayFindings.ReleaseFits` counts a hit out of range as fitting when its log amount is inside the range of another
  engine hit of the same release. Such a log hit belongs to that other engine hit's target, or to the same target's later
  release, so the mismatch is a target pairing and no damage error.
- A calibration mean is off only at `CalibrationStandardErrors` (3.0) standard errors or more from 1
  (`ReplayFindings.IsOff`). A closer mean is the spread of a small sample.
- A split passes only with a difference of `SplitMinimumDifference` (0.02) or more and `SplitStandardErrors` (5.0)
  standard errors or more. The gates are strict because of the number of candidate splits.
- A damage ID is mispaired when, among other gates, the release totals' standard deviation is at most the hits' ratio
  standard deviation over `PairingScatterReduction` (3.0). A swap between hits of one release reduces the scatter of
  its ratios by at least this factor in the totals.
- In `ReplayFindings.Damage`, a `FindingGroup.ReplayPairing` finding's impact is the larger of the release totals'
  stake (`pairedStake`) and the count impact, and the finding has no splits. A mispaired swap moves no damage, and it
  leaves the single hits' ratios with no meaning about the game.
- `ReplayFindings.Splits` keeps one line for auras always up together, through `DistinctBy` on the hits-with count and
  the ratio rounded to 3 digits. Such auras divide the hits the same way.
- `ReplayFindings.Drift` adds each step's difference to a net and a gross, and counts a difference on one step and its
  opposite on the next as cancelling (`CancellingShare`).
- `ReplayFindingsDocument` writes unindented JSON with `Utf8JsonWriter`. The JSON is unindented because a reader takes
  one finding from it, and `Utf8JsonWriter` is the writer because a browser worker runs it.
- `ReplayFindingsDocument` writes the engine state on the first example of each issue kind alone. A state on every
  example would bloat the file.

## Consequences

A change to `ReplayFindings.CalibrationTolerance` needs the same change in docs/REPLAY_ACCURACY.md.

## Code

- `src/FellowshipSim.Engine/Replay/ReplayFindings.cs`: `ReplayFindings.CalibrationTolerance`,
  `ReplayFindings.ReleaseFits`, `ReplayFindings.CalibrationStandardErrors`,
  `ReplayFindings.SplitMinimumDifference`, `ReplayFindings.SplitStandardErrors`,
  `ReplayFindings.PairingScatterReduction`, `ReplayFindings.IsOff`, `ReplayFindings.Damage`, `ReplayFindings.Splits`,
  `ReplayFindings.Drift`
- `src/FellowshipSim.Engine/Replay/ReplayFindingsDocument.cs`: `ReplayFindingsDocument.ForFight`,
  `ReplayFindingsDocument.WriteFinding`
