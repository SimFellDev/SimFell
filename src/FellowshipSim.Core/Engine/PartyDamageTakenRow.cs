namespace FellowshipSim.Core.Engine;

/// <summary>
/// One row of <see cref="PartyDamageTakenReport"/>: an enemy ability (its name, ID and creature) or a member (its name, ID
/// 0, no creature). <see cref="Hits"/>, <see cref="Unmitigated"/>, <see cref="Absorbed"/> and <see cref="Amount"/> are
/// means per fight, and <see cref="Dtps"/> is the amount a second of the fights.
/// </summary>
public sealed record PartyDamageTakenRow(
    string Name,
    int Id,
    string? Creature,
    double Hits,
    double Unmitigated,
    double Absorbed,
    double Amount,
    double Dtps);
