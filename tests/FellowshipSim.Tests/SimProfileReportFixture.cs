using System.Text.Json;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;
using FellowshipSim.Reports;

namespace FellowshipSim.Tests;

internal static class SimProfileReportFixture
{
    public static string Path { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "sim-profile-report.json");

    public static SimProfileReport Report => JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(Path), JsonSerializerOptions.Web)!;

    public static SimResult ResultOf(SimProfileReportRow row) => new(row.Dps, row.Dps - 100, row.Dps + 100, 10, new Dictionary<string, double> { ["Frost Bolt"] = row.Dps },
        row.Iterations, 60, MeanHps: row.Hps, MeanDtps: row.Dtps,
        Distribution: new DpsDistribution(row.Dps - 100, row.Dps + 100, [1, 2, 1], row.Dps - 50, row.Dps + 1, row.Dps + 50));

    public static string Render(SimProfileReport report) => SimProfileReportWriter.Render(report, [.. report.Rows.Select(ResultOf)]);

    public static IReadOnlyList<SimProfileReportRow> OneRowOfEachRole => [.. Report.Rows.GroupBy(r => r.Role).Select(g => g.First())];
}
