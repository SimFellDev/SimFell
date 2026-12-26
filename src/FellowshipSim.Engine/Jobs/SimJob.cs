using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Engine.Jobs;

public sealed class SimJob
{
    internal SimJob(string owner, SimJobKind kind, string title, object? input, RankingKind? rankingKind, Func<SimJobContext, Task<object?>> work)
    {
        Owner = owner;
        Kind = kind;
        Title = title;
        Input = input;
        RankingKind = rankingKind;
        Work = work;
    }

    public string Id { get; } = Guid.NewGuid().ToString("N");
    public string Owner { get; }
    public SimJobKind Kind { get; }
    public string Title { get; }
    public object? Input { get; }
    public RankingKind? RankingKind { get; }
    public SimJobStatus Status { get; internal set; } = SimJobStatus.Queued;
    public double? Progress { get; internal set; }
    public string? Message { get; internal set; }
    public RankingProgress? Ranking { get; internal set; }
    public DateTime CreatedAt { get; } = DateTime.UtcNow;
    public DateTime? StartedAt { get; internal set; }
    public DateTime? FinishedAt { get; internal set; }
    public string? Error { get; internal set; }
    public object? Result { get; internal set; }

    public bool IsFinished => Status is SimJobStatus.Done or SimJobStatus.Failed or SimJobStatus.Cancelled;

    internal Func<SimJobContext, Task<object?>> Work { get; }
    internal CancellationTokenSource Cancellation { get; } = new();
    internal long LastRaised;
    internal int RaisePending;
}
