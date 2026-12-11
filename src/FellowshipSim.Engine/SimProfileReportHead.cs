using System.Globalization;

namespace FellowshipSim.Engine;

public sealed record SimProfileReportHead(IReadOnlyList<string> Fight, int? Iterations, double? TargetError, int? Seed)
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static SimProfileReportHead Of(SimProfileReport report)
    {
        var rows = report.Rows;
        var settings = rows.Select(r => SimProfile.Parse(r.Profile).Settings).ToList();
        return new SimProfileReportHead(
            Shared(settings.Select(s => s.Dungeon?.Format() ?? $"{s.TargetCount}/{s.DurationSeconds.ToString(Inv)}")) ? FightOf(settings[0]) : [],
            Shared(rows.Select(r => r.Iterations)) ? rows[0].Iterations : null,
            Shared(settings.Select(s => s.TargetError)) ? settings[0].TargetError : null,
            Shared(settings.Select(s => s.FirstSeed)) ? settings[0].FirstSeed : null);
    }

    private static bool Shared<T>(IEnumerable<T> values) => values.Distinct().Count() == 1;

    private static string[] FightOf(SimSettings settings) => settings.Dungeon is { } dungeon
        ? [dungeon.Name, dungeon.Level?.Label ?? $"Difficulty {dungeon.Difficulty.ToString("N0", Inv)}"]
        : [settings.TargetCount == 1 ? "1 training dummy" : $"{settings.TargetCount.ToString("N0", Inv)} training dummies", $"{settings.DurationSeconds.ToString("0.###", Inv)} s"];
}
