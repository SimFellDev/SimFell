namespace FellowshipSim.Core.Engine;

public sealed record DamagePattern
{
    public static readonly DamagePattern Default = new();

    public static readonly DamagePattern None = new() { Hits = [] };

    public const double DefaultSpread = 0.2;

    public const double DefaultScale = 1;

    public const int AbilityId = 0;

    public IReadOnlyList<IncomingHitKind>? Hits { get; init; }

    public double Spread { get; init; } = DefaultSpread;

    public double IntervalSpread { get; init; } = DefaultSpread;

    public double Scale { get; init; } = DefaultScale;

    public IReadOnlyList<IncomingHitKind> Kinds => Hits ?? DefaultHits;

    public static IReadOnlyList<IncomingHitKind> DefaultHits => DamagePatternDefaults.Hits;

    public bool Equals(DamagePattern? other) =>
        other is not null && Spread == other.Spread && IntervalSpread == other.IntervalSpread && Scale == other.Scale
        && (Hits == null ? other.Hits == null : other.Hits != null && Hits.SequenceEqual(other.Hits));

    public override int GetHashCode() => HashCode.Combine(Spread, IntervalSpread, Scale, Hits?.Count ?? -1);
}
