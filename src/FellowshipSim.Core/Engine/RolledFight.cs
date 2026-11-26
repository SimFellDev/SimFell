namespace FellowshipSim.Core.Engine;

/// <summary>
/// One fight of a run again with its seed, crits and damage spread rolled (<see cref="MonteCarloSimulator.RollFight"/>): its
/// casts and its hits, in order, and its hits on the hero, the hero's heals and absorbs, and the party's deaths, each in
/// order and null for a fight with none.
/// </summary>
public sealed record RolledFight(IReadOnlyList<CastReport> Casts, IReadOnlyList<HitReport> Hits,
    IReadOnlyList<HitTakenReport>? HitsTaken = null, IReadOnlyList<HealReport>? Heals = null, IReadOnlyList<DeathReport>? Deaths = null);
