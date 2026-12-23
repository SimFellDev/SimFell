namespace FellowshipSim.UI.Services;

public sealed record OnlineReportsOptions(string? ApiAddress = null, string? ReportsAddress = null, string EngineVersion = OnlineReportsOptions.DevelopmentVersion)
{
    public const string DevelopmentVersion = "development";
}
