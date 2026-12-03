namespace FellowshipSim.Core.Engine;

public sealed record DeathCauseReport(string Name, int Id, double Deaths)
{
    public const string NoHitName = "No hit";
}
