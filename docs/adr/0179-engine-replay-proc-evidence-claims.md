# 0179. A proc roll in an exact replay claims one piece of log evidence

Status: Accepted

## Context

A resource reading at a cast is before the cast's cost. A rise from such a reading has no proc before the cast, and the
replay checks the resource at that reading.

Engine hits can land a few server frames from the log's. The hits that add stacks are a minimum interval apart.

A new debuff given several stacks at once is logged as its application and its stack count in the same millisecond.
Evidence: every Coalescing Frost application with extra stacks in the 15 Rime fights of
`docs/accuracy/rime-accuracy-v1.md`, each on a Freezing Torrent crit.

Hits in the same server frame on other enemies are other procs. A proc with a hit type proves a proc of the hit itself,
and its group is claimed before the roll (a Wild Swing the enemy avoided). A summoned attacker's later attacks belong to
the proc that summoned it.

## Decision

- `LogOutcomeSource.ClaimResourceEvidence` proves a resource-giving proc when the resource rises by the proc's gain,
  within a slack, between two neighbouring readings at most `ProcEvidence.ResourceEvidenceWindowSeconds` apart. The first
  reading is at most a frame after the roll, and the rise is beyond the regeneration at the current rate. A rise from a
  cast's reading counts the cost back and proves no proc before the cast. A rise of several gains proves as many procs,
  and a rise to the maximum proves one.
- `LogOutcomeSource.ClaimStackEvidence` takes the stack gain closest to the roll, the hit's own.
- `LogOutcomeSource.ClaimStackEvidence` sums the gains with the same time as that gain.
- `LogOutcomeSource.ClaimDamageEvidence` skips log hits an engine hit already accounts for (matched, or a group claimed
  for its targets). With `evidence.HitTypes` set, `Free` ignores `HitLedger.IsAccountedFor`.
- A `ReservesHit` proof takes the proc's own hit on its enemy (`HitLedger.ReserveForMatch`), not an earlier log hit still
  free.
- An `EachHitProves` proof claims one hit.
- Any other proof claims the hit's whole multi-target group, then the proc's later hits on any enemy. Each later hit is
  the first free hit from 3/4 to 3/2 of `FollowingSpacingSeconds` after the one before, widened by
  `FollowingSlackSeconds`.

## Code

- `src/FellowshipSim.Engine/Replay/LogOutcomeSource.cs`: `LogOutcomeSource.ClaimResourceEvidence`,
  `LogOutcomeSource.ClaimStackEvidence`, `LogOutcomeSource.ClaimDamageEvidence`, `HitLedger.ReserveForMatch`,
  `HitLedger.IsAccountedFor`
