using System.Globalization;
using System.Text;
using FellowshipSim.Core;
using FellowshipSim.Engine.BulkSim;

namespace FellowshipSim.Cli;

public static class BulkSimTextTable
{
    public const string Empty = "-";

    public static string Format(BulkSimReport report)
    {
        var culture = CultureInfo.InvariantCulture;
        var cells = new List<string[]> { new[] { "Hero", "Role", "DPS", "HPS", "DTPS" } };
        cells.AddRange(report.Rows.OrderByDescending(r => r.Dps).Select(r => new[]
        {
            report.LabelOf(r), r.Role.ToString(), r.Dps.ToString("N0", culture), Optional(r.Hps), Optional(r.Dtps),
        }));
        int[] widths = [.. Enumerable.Range(0, 5).Select(c => cells.Max(row => row[c].Length))];
        var text = new StringBuilder();
        foreach (var row in cells)
        {
            text.Append(row[0].PadRight(widths[0])).Append("  ").Append(row[1].PadRight(widths[1]));
            for (int c = 2; c < 5; c++) text.Append("  ").Append(row[c].PadLeft(widths[c]));
            text.AppendLine();
        }
        return text.ToString();
    }

    private static string Optional(double? value) => value is { } v ? v.ToString("N0", CultureInfo.InvariantCulture) : Empty;
}
