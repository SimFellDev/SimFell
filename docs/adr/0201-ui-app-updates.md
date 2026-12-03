# 0201. App updates come from the public releases repository's Latest release

Status: Accepted

## Context

The source repository is private. The builds are released to the public repository `SimFellDev/SimFell-Releases`, so
reading its releases needs no login. Each release is tagged `v` plus its version.

## Decision

- `AppUpdates.ReleasesRepository` is `SimFellDev/SimFell-Releases`.
- `AppUpdates` compares the packaged app's version with GitHub's Latest release of that repository, never a
  pre-release. It asks once and keeps the answer, and a failed check counts as no update.
- The pretend `AppRelease` stands in for the latest release without asking, to show the update banner in testing.
- `AppUpdates.Version` is null for a build made outside the release workflow.

## Code

- `src/FellowshipSim.UI/Services/AppUpdates.cs`: `AppUpdates`, `AppUpdates.ReleasesRepository`, `AppUpdates.Version`,
  `AppRelease`
