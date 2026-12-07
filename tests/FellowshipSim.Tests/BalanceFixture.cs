using System.Text.Json;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Balance;

namespace FellowshipSim.Tests;

internal static class BalanceFixture
{
    public static string Path { get; } = System.IO.Path.Combine(AppContext.BaseDirectory, "Fixtures", "balance-report.json");

    public static BalanceReport Report => JsonSerializer.Deserialize<BalanceReport>(File.ReadAllText(Path), JsonSerializerOptions.Web)!;

    public static BalanceEntry EntryOf(BalanceRow row)
    {
        var profile = SimProfile.Parse(row.Profile).Profile;
        return new BalanceEntry(row.Hero, row.ProfileName, new SimcProfile(profile.Build, profile.ActionList).Format());
    }

    public static IReadOnlyList<BalanceEntry> Entries => [.. Report.Rows.Select(EntryOf)];
}
