namespace FellowshipSim.Engine.Jobs;

public sealed record SimJobQueueOptions
{
    public int MaxConcurrentJobs { get; init; } = 2;

    public int ThreadBudget { get; init; } = MonteCarloSimulator.DefaultDegreeOfParallelism;

    public TimeSpan ProgressInterval { get; init; } = TimeSpan.FromMilliseconds(100);
}
