namespace FellowshipSim.Engine.Jobs;

public sealed record SimJobQueueOptions
{
    public const int DefaultMaxConcurrentJobs = 2;

    public const int DefaultProgressIntervalMilliseconds = 100;

    public int MaxConcurrentJobs { get; init; } = DefaultMaxConcurrentJobs;

    public int ThreadBudget { get; init; } = MonteCarloSimulator.DefaultDegreeOfParallelism;

    public TimeSpan ProgressInterval { get; init; } = TimeSpan.FromMilliseconds(DefaultProgressIntervalMilliseconds);
}
