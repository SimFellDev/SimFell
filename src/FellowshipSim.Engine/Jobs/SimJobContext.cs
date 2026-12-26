using FellowshipSim.Engine.Ranking;

namespace FellowshipSim.Engine.Jobs;

public sealed class SimJobContext : IProgress<SimProgress>, IProgress<string>, IProgress<RankingProgress>
{
    private readonly SimJobQueue _queue;

    internal SimJobContext(SimJobQueue queue, SimJob job, int degreeOfParallelism)
    {
        _queue = queue;
        Job = job;
        DegreeOfParallelism = degreeOfParallelism;
    }

    public SimJob Job { get; }

    public int DegreeOfParallelism { get; }

    public CancellationToken CancellationToken => Job.Cancellation.Token;

    public void Report(double? fraction, string? message = null) => _queue.Report(Job, fraction, message);

    public void Report(SimProgress value) => Report(value.Fraction, value.Text);

    public void Report(string value) => Report(null, value);

    public void Report(RankingProgress value) => _queue.Report(Job, value.Fraction, value.Text, value);
}
