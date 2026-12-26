namespace FellowshipSim.Engine;

public abstract record StreamLine<TProgress, TResult>(TProgress? Progress, TResult? Result, string? Error)
    where TProgress : class where TResult : class;
