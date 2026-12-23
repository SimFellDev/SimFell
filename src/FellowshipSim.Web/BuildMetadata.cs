using System.Reflection;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Web;

public static class BuildMetadata
{
    private const string ReportsApiAddressKey = "ReportsApiAddress";

    private const string ReportsAddressKey = "ReportsAddress";

    private const string SimFellVersionKey = "SimFellVersion";

    public static OnlineReportsOptions OnlineReports { get; } =
        new(ValueOf(ReportsApiAddressKey), ValueOf(ReportsAddressKey), ValueOf(SimFellVersionKey) ?? OnlineReportsOptions.DevelopmentVersion);

    private static string? ValueOf(string key) =>
        typeof(BuildMetadata).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value;
}
