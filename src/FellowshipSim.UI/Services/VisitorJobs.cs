using FellowshipSim.Engine.Jobs;
using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.UI.Services;

public sealed class VisitorJobs : IDisposable
{
    private readonly SimJobQueue _queue;

    public VisitorJobs(SimJobQueue queue, Visitor visitor)
    {
        _queue = queue;
        Visitor = visitor;
        _queue.Changed += OnChanged;
        _queue.QueueMoved += OnQueueMoved;
    }

    public Visitor Visitor { get; }

    public event Action<SimJob>? Changed;

    public IReadOnlyList<SimJob> List() => _queue.List(Visitor.Id);

    public SimJob? Get(string id) => _queue.Get(Visitor.Id, id);

    public SimJob Enqueue<T>(SimJobKind kind, string title, Func<SimJobContext, Task<T>> work, object? input = null, RankingKind? rankingKind = null) =>
        _queue.Enqueue(Visitor.Id, kind, title, work, input, rankingKind);

    public int? JobsAhead(SimJob job) => _queue.JobsAhead(job);

    public bool Cancel(string id) => _queue.Cancel(Visitor.Id, id);

    public bool Remove(string id) => _queue.Remove(Visitor.Id, id);

    private void OnChanged(SimJob job)
    {
        if (job.Owner == Visitor.Id) Changed?.Invoke(job);
    }

    private void OnQueueMoved()
    {
        if (Changed is not { } changed) return;
        foreach (var job in List().Where(j => j.Status == SimJobStatus.Queued)) changed(job);
    }

    public void Dispose()
    {
        _queue.Changed -= OnChanged;
        _queue.QueueMoved -= OnQueueMoved;
    }
}
