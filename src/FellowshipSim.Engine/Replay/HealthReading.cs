namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The hero's health in the log at a hit taken or a heal of another's on the hero, against the engine's: the log's health
/// (<c>hitPoints</c>, at a hit with the absorbed part back, <see cref="HitTakenPair.HealthAfter"/>) and <c>maxHitPoints</c>, the engine's health nearer the log's of its health before and after the event,
/// the engine's max health, and whether the replay set its health to the log's there.
/// </summary>
public sealed record HealthReading(double Time, double LogHp, double LogMax, double EngineHp, double EngineMax, bool Corrected)
{
    /// <summary>The engine's health share less the log's, each of its own max health.</summary>
    public double ShareDifference => (EngineMax > 0 ? EngineHp / EngineMax : 0) - (LogMax > 0 ? LogHp / LogMax : 0);
}
