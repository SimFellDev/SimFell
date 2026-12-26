using System.Diagnostics;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Engine.Jobs;

public sealed class SimJobQueue
{
    private readonly Lock _lock = new();
    private readonly List<SimJob> _jobs = [];
    private readonly LinkedList<SimJob> _queued = [];
    private int _running;

    public SimJobQueue(SimJobQueueOptions? options = null)
    {
        Options = options ?? new SimJobQueueOptions();
        if (Options.MaxConcurrentJobs < 1) throw new ArgumentOutOfRangeException(nameof(options), "MaxConcurrentJobs is at least 1.");
    }

    public SimJobQueueOptions Options { get; }

    public int JobDegreeOfParallelism => Math.Max(1, Options.ThreadBudget / Options.MaxConcurrentJobs);

    public event Action<SimJob>? Changed;

    public event Action? QueueMoved;

    public SimJob Enqueue<T>(string owner, SimJobKind kind, string title, Func<SimJobContext, Task<T>> work, object? input = null, RankingKind? rankingKind = null)
    {
        var job = new SimJob(owner, kind, title, input, rankingKind, async context => await work(context));
        lock (_lock)
        {
            _jobs.Add(job);
            _queued.AddLast(job);
        }
        Raise(job);
        StartQueued();
        return job;
    }

    public IReadOnlyList<SimJob> List(string owner)
    {
        lock (_lock) return _jobs.Where(j => j.Owner == owner).ToList();
    }

    public SimJob? Get(string owner, string id)
    {
        lock (_lock) return Find(owner, id);
    }

    public int? JobsAhead(SimJob job)
    {
        lock (_lock)
        {
            var ahead = 0;
            for (var node = _queued.First; node != null; node = node.Next, ahead++)
            {
                if (node.Value == job) return ahead;
            }
            return null;
        }
    }

    public bool Cancel(string owner, string id)
    {
        SimJob? job;
        var leftQueue = false;
        lock (_lock)
        {
            job = Find(owner, id);
            if (job == null || job.IsFinished) return false;
            if (job.Status == SimJobStatus.Queued)
            {
                _queued.Remove(job);
                Finish(job, SimJobStatus.Cancelled);
                leftQueue = true;
            }
        }
        job.Cancellation.Cancel();
        Raise(job);
        if (leftQueue) RaiseQueueMoved();
        return true;
    }

    public bool Remove(string owner, string id)
    {
        Cancel(owner, id);
        SimJob? job;
        lock (_lock)
        {
            job = Find(owner, id);
            if (job == null) return false;
            _jobs.Remove(job);
        }
        Raise(job);
        return true;
    }

    private SimJob? Find(string owner, string id) => _jobs.FirstOrDefault(j => j.Id == id && j.Owner == owner);

    internal void Report(SimJob job, double? fraction, string? message, RankingProgress? ranking = null)
    {
        if (job.IsFinished) return;
        if (fraction is { } done) job.Progress = Math.Max(job.Progress ?? 0, Math.Clamp(done, 0, 1));
        if (message != null) job.Message = message;
        if (ranking != null) job.Ranking = ranking;
        RaiseThrottled(job);
    }

    private void StartQueued()
    {
        while (true)
        {
            SimJob job;
            lock (_lock)
            {
                if (_running >= Options.MaxConcurrentJobs || _queued.First is not { } first) return;
                job = first.Value;
                _queued.RemoveFirst();
                _running++;
                job.Status = SimJobStatus.Running;
                job.StartedAt = DateTime.UtcNow;
            }
            Raise(job);
            RaiseQueueMoved();
            _ = Task.Run(() => RunAsync(job));
        }
    }

    private async Task RunAsync(SimJob job)
    {
        var context = new SimJobContext(this, job, JobDegreeOfParallelism);
        SimJobStatus status;
        object? result = null;
        string? error = null;
        try
        {
            result = await job.Work(context);
            status = SimJobStatus.Done;
        }
        catch (OperationCanceledException) when (job.Cancellation.IsCancellationRequested)
        {
            status = SimJobStatus.Cancelled;
        }
        catch (Exception exception)
        {
            status = SimJobStatus.Failed;
            error = exception is SimEngineException or FellowshipLogsException ? exception.Message : $"{exception.GetType().Name}: {exception.Message}";
        }

        lock (_lock)
        {
            _running--;
            job.Result = result;
            job.Error = error;
            if (status == SimJobStatus.Done) job.Progress = 1;
            Finish(job, status);
        }
        Raise(job);
        StartQueued();
    }

    private static void Finish(SimJob job, SimJobStatus status)
    {
        job.Status = status;
        job.FinishedAt = DateTime.UtcNow;
    }

    private void RaiseThrottled(SimJob job)
    {
        var elapsed = Stopwatch.GetElapsedTime(Volatile.Read(ref job.LastRaised));
        if (elapsed >= Options.ProgressInterval)
        {
            Raise(job);
            return;
        }
        if (Interlocked.Exchange(ref job.RaisePending, 1) == 1) return;
        _ = Task.Delay(Options.ProgressInterval - elapsed).ContinueWith(_ =>
        {
            Volatile.Write(ref job.RaisePending, 0);
            Raise(job);
        }, TaskScheduler.Default);
    }

    private void RaiseQueueMoved()
    {
        if (QueueMoved is not { } moved) return;
        foreach (var handler in moved.GetInvocationList().Cast<Action>())
        {
            try
            {
                handler();
            }
            catch (Exception)
            {
            }
        }
    }

    private void Raise(SimJob job)
    {
        Volatile.Write(ref job.LastRaised, Stopwatch.GetTimestamp());
        if (Changed is not { } changed) return;
        foreach (var handler in changed.GetInvocationList().Cast<Action<SimJob>>())
        {
            try
            {
                handler(job);
            }
            catch (Exception)
            {
            }
        }
    }
}
