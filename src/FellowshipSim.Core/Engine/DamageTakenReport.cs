namespace FellowshipSim.Core.Engine;

/// <summary>
/// One enemy ability's hits on the hero over a sim's fights (<see cref="Domain.SimulationContext.DealDamageTo"/>), by the
/// ability's name and ID and the creature casting it. Each value is a mean per fight. <see cref="Hits"/> counts every hit,
/// its misses, dodges and parries among them. <see cref="Unmitigated"/> = <see cref="Amount"/> + <see cref="Mitigated"/> +
/// 2 × <see cref="Absorbed"/>, and <see cref="Mitigated"/> has <see cref="Blocked"/> in it (<see cref="Domain.DamageTaken"/>).
/// <see cref="Share"/> is the ability's share of the hero's damage taken amount, from 0 to 1.
/// </summary>
public sealed record DamageTakenReport(
    string Name,
    int Id,
    string Creature,
    double Hits,
    double Unmitigated,
    double Mitigated,
    double Blocked,
    double Absorbed,
    double Amount,
    double Misses,
    double Dodges,
    double Parries,
    double Blocks,
    double Crits,
    double Share);
