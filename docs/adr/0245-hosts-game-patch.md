# 0245. GamePatch tells patches apart by release day and log format version

Status: Accepted

## Context

A FellowshipLogs report's `gameVersion` is 1 for every patch. Patch 0.5.1.0's Steam news post is of 2026-10-28 20:37
UTC, and it was live by 2026-10-29 09:14 UTC. Its logs have format version 9, the same as 0.5.0.0's (reports of
2026-10-28, 10-29, 10-31 and 11-02).

## Decision

- `GamePatch` has the release day and the combat-log format version (the report's `logVersion`).
- `GamePatch.Current` is 0.5.1.0, the live Steam version, released 2026-10-29 with log version 9. The release day alone
  tells it apart from 0.5.0.0.

## Code

- `src/FellowshipSim.Logs/GamePatch.cs`: `GamePatch`, `GamePatch.Current`, `GamePatch.Covers`
