namespace FellowshipSim.Core.Engine;

/// <summary>
/// One heal or absorb of the hero's in a sim's typical fight: its time (seconds into the fight), the source's name and ID
/// (<see cref="HealingReport"/>'s), the member's name, the health restored and the overhealing, or for an absorb
/// (<see cref="IsAbsorb"/>) its amount and no overhealing, and the heal's crit.
/// </summary>
public sealed record HealReport(
    double Time,
    string Name,
    int Id,
    string Target,
    double Amount,
    double Overheal,
    bool Crit,
    bool IsAbsorb);
