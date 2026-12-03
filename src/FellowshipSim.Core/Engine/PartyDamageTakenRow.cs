namespace FellowshipSim.Core.Engine;

public sealed record PartyDamageTakenRow(
    string Name,
    int Id,
    string? Creature,
    double Hits,
    double Unmitigated,
    double Absorbed,
    double Amount,
    double Dtps);
