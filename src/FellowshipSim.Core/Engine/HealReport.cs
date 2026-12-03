namespace FellowshipSim.Core.Engine;

public sealed record HealReport(
    double Time,
    string Name,
    int Id,
    string Target,
    double Amount,
    double Overheal,
    bool Crit,
    bool IsAbsorb);
