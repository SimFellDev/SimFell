namespace FellowshipSim.Core.Engine;

public sealed record BuffReport(
    string Name,
    bool OnTarget,
    double Uptime,
    double Applications,
    double Refreshes,
    double AverageDuration,
    double AverageStacks,
    int MaxStacks,
    double AtMaxStacks,
    double AverageGap,
    int LogId = 0,
    IReadOnlyList<double>? Spans = null);
