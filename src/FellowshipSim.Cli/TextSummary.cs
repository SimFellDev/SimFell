using System.Globalization;
using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;

namespace FellowshipSim.Cli;

public static class TextSummary
{
    public const string Empty = "-";

    private const int ColumnCount = 5;
    private const int FirstNumberColumn = 2;

    private readonly record struct SummaryRow(string Label, string Value);

    private readonly record struct TakenTotal(string Name, double Amount);

    public static string Format(SimResult result)
    {
        var culture = CultureInfo.InvariantCulture;
        var rows = new List<SummaryRow>
        {
            new("Mean DPS", result.MeanDps.ToString("N1", culture)),
            new("Min DPS", result.MinDps.ToString("N1", culture)),
            new("Max DPS", result.MaxDps.ToString("N1", culture)),
            new("Std dev", result.StandardDeviation.ToString("N1", culture)),
            new("Iterations", result.Iterations.ToString("N0", culture)),
            new("Duration", result.DurationSeconds.ToString("0.###", culture) + " s"),
        };
        if (result.MeanDtps is { } dtps) rows.Add(new SummaryRow("DTPS", dtps.ToString("N1", culture)));
        if (result.MeanUnmitigatedDtps is { } unmitigated) rows.Add(new SummaryRow("Unmitigated DTPS", unmitigated.ToString("N1", culture)));
        if (result.MeanHps is { } hps) rows.Add(new SummaryRow("HPS", hps.ToString("N1", culture)));
        if (result.MeanRawHps is { } rawHps) rows.Add(new SummaryRow("Raw HPS", rawHps.ToString("N1", culture)));
        if (result.OverhealShare is { } overheal) rows.Add(new SummaryRow("Overheal", (overheal * Percentage.PerFraction).ToString("N1", culture) + "%"));
        if (result.Deaths is { } deaths)
        {
            rows.Add(new SummaryRow("Deaths a fight", deaths.Deaths.ToString("N2", culture)));
            rows.Add(new SummaryRow("Fights with a death", (deaths.FightsWithDeath * Percentage.PerFraction).ToString("N1", culture) + "%"));
            if (deaths.FirstDeathTime is { } first) rows.Add(new SummaryRow("First death", first.ToString("N1", culture) + " s"));
        }
        if (result.MeanPartyDtps is { } partyDtps) rows.Add(new SummaryRow("Party DTPS", partyDtps.ToString("N1", culture)));
        if (result.MeanExternalHealingRequired is { } external)
        {
            rows.Add(new SummaryRow("External healing required", external.ToString("N1", culture)));
            if (result.MeanExternalHealingRequiredShare is { } share) rows.Add(new SummaryRow("External healing of max health", (share * Percentage.PerFraction).ToString("N2", culture) + "% a second"));
            if (result.ExternalHealingInterval is { } interval) rows.Add(new SummaryRow("External healing interval", interval.ToString("0.###", culture) + " s"));
        }
        var abilities = result.AbilityDps.OrderByDescending(a => a.Value)
            .Select(a => new SummaryRow(a.Key, a.Value.ToString("N1", culture)))
            .ToList();
        var seconds = Math.Max(1.0, result.DurationSeconds);
        var taken = (result.DamageTaken ?? [])
            .GroupBy(t => t.Id == DamagePattern.AbilityId ? $"{DamagePattern.AbilityId}/{t.Name}" : $"{t.Id}/{t.Name}/{t.Creature}")
            .Select(g => new TakenTotal(g.First().Name, g.Sum(t => t.Amount)))
            .OrderByDescending(t => t.Amount)
            .Select(t => new SummaryRow(t.Name, (t.Amount / seconds).ToString("N1", culture)))
            .ToList();
        var all = rows.Concat(abilities).Concat(taken).ToList();
        var labelWidth = all.Max(r => r.Label.Length);
        var valueWidth = all.Max(r => r.Value.Length);

        var builder = new StringBuilder();
        foreach (var (label, value) in rows) builder.AppendLine($"{label.PadRight(labelWidth)}  {value.PadLeft(valueWidth)}");
        if (abilities.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("DPS by ability");
            foreach (var (label, value) in abilities) builder.AppendLine($"{label.PadRight(labelWidth)}  {value.PadLeft(valueWidth)}");
        }
        if (taken.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("DTPS by enemy ability");
            foreach (var (label, value) in taken) builder.AppendLine($"{label.PadRight(labelWidth)}  {value.PadLeft(valueWidth)}");
        }
        return builder.ToString();
    }

    public static string Format(SimProfileReport report)
    {
        var culture = CultureInfo.InvariantCulture;
        var cells = new List<string[]> { new[] { "Hero", "Role", "DPS", "HPS", "DTPS" } };
        cells.AddRange(report.Rows.OrderByDescending(r => r.Dps).Select(r => new[]
        {
            report.LabelOf(r), r.Role.ToString(), r.Dps.ToString("N0", culture), r.Hps?.ToString("N0", culture) ?? Empty, r.Dtps?.ToString("N0", culture) ?? Empty,
        }));
        int[] widths = [.. Enumerable.Range(0, ColumnCount).Select(c => cells.Max(row => row[c].Length))];
        var text = new StringBuilder();
        foreach (var row in cells)
        {
            text.Append(row[0].PadRight(widths[0])).Append("  ").Append(row[1].PadRight(widths[1]));
            for (var c = FirstNumberColumn; c < ColumnCount; c++) text.Append("  ").Append(row[c].PadLeft(widths[c]));
            text.AppendLine();
        }
        return text.ToString();
    }
}
