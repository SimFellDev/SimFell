# 0142. SimJobQueue runs a few owned jobs at once and throttles their Changed events

Status: Accepted

## Context

Sims and reviews run as background jobs with progress. The web app has many visitors on one queue, and a Blazor
component shows the jobs of its visitor alone. Progress arrives far more often than a page can redraw.

## Decision

- `SimJobQueue` runs `SimJobQueueOptions.MaxConcurrentJobs` jobs at once in enqueue order, and the rest stay
  `SimJobStatus.Queued`. Each running job's work runs on a thread-pool thread with its share of
  `SimJobQueueOptions.ThreadBudget`.
- Each job has an owner, such as one web visitor, and only that owner lists, reads, cancels or removes it. Every member
  is safe to call from any thread.
- `SimJobQueue.Enqueue`'s work result becomes `SimJob.Result`. An exception makes the job `Failed`, and an
  `OperationCanceledException` of the job's own token makes it `Cancelled`.
- `SimJobQueue.Changed` is raised when a job is enqueued, removed or changed. A status change raises it at once. Progress
  raises it at most once per `SimJobQueueOptions.ProgressInterval` per job, and the latest progress always raises it. It
  is raised on a job thread or the caller's thread, so a Blazor component handles it through `InvokeAsync`. It is raised
  for every owner's jobs, so a subscriber shows only the jobs of its own owner.
- `SimJob.LastRaised` is the `System.Diagnostics.Stopwatch` timestamp of the last `Changed` for the job. `SimJob.RaisePending`
  is 1 while a delayed `Changed` for the job is waiting, and 0 otherwise.
- `SimJobQueue.QueueMoved` is raised when a queued job starts or is cancelled, because `SimJobQueue.JobsAhead` changes for
  the jobs queued after it. It is raised on a job thread or the caller's thread.
- `SimJobQueue.JobsAhead` counts the queued jobs of every owner ahead of the job, and is null for a job not queued.
- `SimJobQueue.Cancel` makes a queued job `Cancelled` at once. For a running job it cancels the token: the job becomes
  `Cancelled` only when its work throws for the token, and work that ignores the token and ends leaves the job `Done`. It
  returns false when no unfinished job has the id.
- `SimJobQueue.Remove` cancels the owner's queued or running job first, then removes it from the list. It returns false
  when the owner has no job with the id.
- `SimJobContext` is the `IProgress` of `ISimEngine.SimulateAsync`, counting completed fights, and of
  `ISimEngine.ReviewAsync`, counting steps. `SimJobContext.CancellationToken` is cancelled when the job is cancelled or
  removed. `SimJobContext.Report` with a null fraction or a null message keeps the current value, and the reported
  fraction never falls.
- A `SimJobKind.Review` job downloads the logged fight, then replays it.

## Code

- `src/FellowshipSim.Engine/Jobs/SimJobQueue.cs`: `SimJobQueue`, `SimJobQueue.Changed`, `SimJobQueue.QueueMoved`,
  `SimJobQueue.Enqueue`, `SimJobQueue.JobsAhead`, `SimJobQueue.Cancel`, `SimJobQueue.Remove`, `SimJobQueue.RaiseThrottled`
- `src/FellowshipSim.Engine/Jobs/SimJob.cs`: `SimJob.LastRaised`, `SimJob.RaisePending`
- `src/FellowshipSim.Engine/Jobs/SimJobContext.cs`: `SimJobContext`, `SimJobContext.CancellationToken`, `SimJobContext.Report`
- `src/FellowshipSim.Engine/Jobs/SimJobKind.cs`: `SimJobKind.Review`
