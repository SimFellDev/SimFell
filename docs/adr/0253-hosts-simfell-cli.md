# 0253. simfell keeps stdout for its result and reports progress on stderr

Status: Accepted

## Context

`MonteCarloSimulator.Run` has a default of 100 iterations. The benchmarks' Monte Carlo fight is 300 seconds long. Fight
progress comes from the fights' own threads.

## Decision

- `Program.cs` writes the result or the profile alone to stdout. Progress and errors go to stderr.
- The exit codes are 0 done, 1 refused profile or sim, 2 usage error and 130 cancelled.
- `CliOptions.DefaultSettings` has 100 iterations and a 300 second duration. Targets, seed and threads are the
  `SimSettings` defaults.
- `CliOptions.PlayerId` matches a member's actor ID or a member's name in any case. A name two members share matches the
  first of them.
- `ProgressLine.Report` writes on the reporting thread under its lock, so no line follows `ProgressLine.Clear`. It
  rewrites one stderr line at most once per `ProgressLine.Interval` (250 ms).

## Code

- `src/FellowshipSim.Cli/Program.cs`
- `src/FellowshipSim.Cli/CliOptions.cs`: `CliOptions.DefaultSettings`, `CliOptions.PlayerId`
- `src/FellowshipSim.Cli/ProgressLine.cs`: `ProgressLine.Report`, `ProgressLine.Clear`, `ProgressLine.Interval`
