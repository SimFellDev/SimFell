using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// One heal of the hero's in an exact replay and the log's heal it pairs with: the heal's log ID and name, the target's actor
/// ID, the engine's heal at the middle of its spread (<see cref="HealingDone"/>), the low and high ends of its range, and the
/// log's heal (null for an engine heal with no log heal).
/// </summary>
public sealed record HealPair(int Id, string Name, int Target, double Time, HealingDone Engine, double Low, double High, LogHeal? Log)
{
    /// <summary>True when the log's heal before overhealing is inside the engine's range.</summary>
    public bool WithinSpread => Log != null && Log.Raw >= Low - 1.0 && Log.Raw <= High + 1.0;
}
