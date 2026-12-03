namespace FellowshipSim.Engine.Replay;

public sealed record DamageMetrics(
    double LogDamage,
    double Share,
    int LogHits,
    int Matched,
    RatioStats Normal,
    RatioStats Crit,
    int OutOfRange,
    int EngineOnly,
    int EngineOnlyGroups,
    int Missing,
    int MissingGroups,
    double RatioDeviation,
    double SpreadDeviation,
    int ReleaseFits,
    RatioStats Releases,
    double LagMedian,
    double Lag90,
    TickOffsets? Ticks,
    DamageGates Gates);
