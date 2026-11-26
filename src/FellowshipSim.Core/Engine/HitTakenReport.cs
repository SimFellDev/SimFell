using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// One enemy hit on the hero in a sim's typical fight: its time (seconds into the fight), the enemy ability's name and ID,
/// the creature, the <see cref="DamageTaken"/> values and the outcome.
/// </summary>
public sealed record HitTakenReport(
    double Time,
    string Name,
    int Id,
    string Creature,
    double Unmitigated,
    double Mitigated,
    double Absorbed,
    double Amount,
    IncomingHitOutcome Outcome);
