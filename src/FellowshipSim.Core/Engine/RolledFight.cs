namespace FellowshipSim.Core.Engine;

public sealed record RolledFight(IReadOnlyList<CastReport> Casts, IReadOnlyList<HitReport> Hits,
    IReadOnlyList<HitTakenReport>? HitsTaken = null, IReadOnlyList<HealReport>? Heals = null, IReadOnlyList<DeathReport>? Deaths = null);
