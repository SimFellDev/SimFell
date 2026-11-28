namespace FellowshipSim.Core.Engine;

/// <summary>
/// The damage pattern of a tank's or a healer's fight with incoming damage (<see cref="DamagePatternHits"/>): generic hit
/// kinds (<see cref="IncomingHitKind"/>, the profile's <c>incoming_hit</c> lines) on the party, with no enemy casting.
/// <see cref="Hits"/> null is <see cref="DefaultHits"/>, and an empty list a pattern of no hit (<c>incoming_hit=none</c>).
/// <see cref="Spread"/> and <see cref="IntervalSpread"/> are the spreads of a kind with none of its own, and
/// <see cref="Scale"/> multiplies every amount.
/// </summary>
public sealed record DamagePattern
{
    /// <summary>Every setting at its default.</summary>
    public static readonly DamagePattern Default = new();

    /// <summary>A pattern of no hit.</summary>
    public static readonly DamagePattern None = new() { Hits = [] };

    /// <summary>Each hit's spread and each interval's: <see cref="IncomingRolls.Spread"/>, from 0.9 to 1.1 of the value at 0.2, the presets' <c>DefaultSpread</c>.</summary>
    public const double DefaultSpread = 0.2;

    /// <summary>The multiplier of the amounts with no <c>damage_scale</c> line.</summary>
    public const double DefaultScale = 1;

    /// <summary>The ability ID of each kind's hit: none, since no game record has the pattern.</summary>
    public const int AbilityId = 0;

    /// <summary>The kinds of the profile's <c>incoming_hit</c> lines; null for <see cref="DefaultHits"/>.</summary>
    public IReadOnlyList<IncomingHitKind>? Hits { get; init; }

    /// <summary>The setting <c>damage_spread</c>: the spread of each hit of a kind with no spread of its own.</summary>
    public double Spread { get; init; } = DefaultSpread;

    /// <summary>The setting <c>damage_interval_spread</c>: the spread of each interval of a kind with no interval spread of its own.</summary>
    public double IntervalSpread { get; init; } = DefaultSpread;

    /// <summary>The setting <c>damage_scale</c>: the multiplier of every amount.</summary>
    public double Scale { get; init; } = DefaultScale;

    /// <summary>The pattern's kinds: <see cref="Hits"/>, or <see cref="DefaultHits"/> for null.</summary>
    public IReadOnlyList<IncomingHitKind> Kinds => Hits ?? DefaultHits;

    /// <summary>The built-in default list (<see cref="DamagePatternDefaults"/>).</summary>
    public static IReadOnlyList<IncomingHitKind> DefaultHits => DamagePatternDefaults.Hits;

    public bool Equals(DamagePattern? other) =>
        other is not null && Spread == other.Spread && IntervalSpread == other.IntervalSpread && Scale == other.Scale
        && (Hits == null ? other.Hits == null : other.Hits != null && Hits.SequenceEqual(other.Hits));

    public override int GetHashCode() => HashCode.Combine(Spread, IntervalSpread, Scale, Hits?.Count ?? -1);
}
