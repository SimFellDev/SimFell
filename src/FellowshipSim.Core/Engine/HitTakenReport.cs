using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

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
