# 0267. fetch-fights.cs takes ranked current-patch fights and keeps a points reserve

Status: Accepted

## Context

Each fight download costs FellowshipLogs points, and the points reset each hour. An HTTP 429 or 5xx response is a
refusal for the rate limit or a server error, and says nothing about the report.

## Decision

- `Directory.Build.props` sets `UserSecretsId` to `simfell`. Every project and every `tools/*.cs` script reads the one
  user-secrets store `simfell` in development.
- `tools/fetch-fights.cs` takes fights from the hero's ranking lists in the latest zone, from rank 1 down, one encounter
  after another, so the set spans the zone's dungeons.
- A run counts when it started on or after the patch's release day (`GamePatch.Current`), its report has the patch's log
  format, and its fight has a player of the hero.
- A download is the ranked player's events of the fight, or with `--party` the whole party's
  (`<report>_fight<N>.raw.json`). A player's fight already in `data/fights` counts and is not downloaded again.
- Credentials are `FELLOWSHIPLOGS_CLIENT_ID` and `FELLOWSHIPLOGS_CLIENT_SECRET`, from the environment or the `simfell`
  user secrets.
- `WaitForPointsAsync` waits for the hourly reset when fewer than `Reserve` (600) points are left in the hour.
- `Throttled` treats HTTP 429 and 5xx responses as a refusal and stops the run. Any other `FellowshipLogsException` is a
  failed download of that fight.

## Code

- `Directory.Build.props`
- `tools/fetch-fights.cs`: `WaitForPointsAsync`, `Throttled`, `RankingQueue`
