namespace FellowshipSim.Core.Engine;

/// <summary>
/// The hero's deaths over a sim's fights: <see cref="Deaths"/> a fight, <see cref="FightsWithDeath"/> the share of fights
/// with a death of the hero (0 to 1), <see cref="FirstDeathTime"/> the mean seconds into a fight of its first death over
/// those fights (null with no death), <see cref="SecondsDead"/> the seconds from each death to its revive or the fight's
/// end, a fight, and <see cref="ByAbility"/> the enemy ability of each death.
/// </summary>
public sealed record DeathsReport(
    double Deaths,
    double FightsWithDeath,
    double? FirstDeathTime,
    double SecondsDead,
    IReadOnlyList<DeathCauseReport> ByAbility);
