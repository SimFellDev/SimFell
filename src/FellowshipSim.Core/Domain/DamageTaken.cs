namespace FellowshipSim.Core.Domain;

public readonly record struct DamageTaken(double Unmitigated, double Mitigated, double Blocked, double Absorbed, double Amount,
    IncomingHitOutcome Outcome);
