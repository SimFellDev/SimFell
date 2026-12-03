namespace FellowshipSim.Engine.Replay;

public sealed record Finding(
    IssueEntity Entity,
    string Name,
    FindingGroup Group,
    double? Impact,
    string Headline,
    IReadOnlyList<string> Facts,
    IReadOnlyList<DamageSplit> Splits,
    IReadOnlyList<ReplayIssue> Issues,
    IReadOnlyList<ReplayIssue> Examples)
{
    public DamageMetrics? Damage { get; init; }
    public DriftMetrics? Drift { get; init; }
    public ProcMetrics? Proc { get; init; }
    public IReadOnlyList<HitPair> SampleHits { get; init; } = [];
}
