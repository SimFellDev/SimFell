using System.Text.Json;
using FellowshipSim.Engine.BulkSim;

namespace FellowshipSim.Tests;

internal static class BulkSimFixture
{
    public static string Path { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "bulk-sim-report.json");

    public static BulkSimReport Report => JsonSerializer.Deserialize<BulkSimReport>(File.ReadAllText(Path), JsonSerializerOptions.Web)!;

    public static BulkSimEntry EntryOf(BulkSimRow row, string lines = "") => new(row.Profile + "\n" + lines);

    public static IReadOnlyList<BulkSimEntry> Entries => [.. Report.Rows.Select(r => EntryOf(r))];
}
