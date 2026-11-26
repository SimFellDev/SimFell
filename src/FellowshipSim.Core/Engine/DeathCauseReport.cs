namespace FellowshipSim.Core.Engine;

/// <summary>
/// The deaths of the hero a fight from one enemy ability's hit, by its name and ID. A death with no hit (a death the log
/// has) is the row <see cref="NoHitName"/>, ID 0.
/// </summary>
public sealed record DeathCauseReport(string Name, int Id, double Deaths)
{
    /// <summary>The row of the deaths with no enemy hit.</summary>
    public const string NoHitName = "No hit";
}
