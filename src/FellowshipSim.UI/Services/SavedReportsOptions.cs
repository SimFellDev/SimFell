namespace FellowshipSim.UI.Services;

public sealed record SavedReportsOptions(string? ApiAddress = null, string? ReportsAddress = null, string EngineVersion = SavedReportsOptions.DevelopmentVersion)
{
    public const string DevelopmentVersion = "development";
}
