using System.Text.Json;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

internal static class SimProfileReportFixture
{
    public static string Path { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "sim-profile-report.json");

    public static SimProfileReport Report => JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(Path), JsonSerializerOptions.Web)!;

    public static IReadOnlyList<SimProfileReportRow> OneRowOfEachRole => [.. Report.Rows.GroupBy(r => r.Role).Select(g => g.First())];
}
