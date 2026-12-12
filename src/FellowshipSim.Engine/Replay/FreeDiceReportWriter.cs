using System.Globalization;
using System.Net;
using System.Text;

namespace FellowshipSim.Engine.Replay;

public static class FreeDiceReportWriter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const double TotalGoodShare = 0.02, TotalWarnShare = 0.05, AbilityGoodShare = 0.03, AbilityWarnShare = 0.10;

    private const double HistogramMargin = 0.02;

    private const int BarTopGap = 10, BarGap = 2, LabelEdge = 40, LabelDrop = 16;

    public static void Write(FreeDiceReplay.Result result, string path, string? navigation = null) =>
        File.WriteAllText(path, Render(result, navigation));

    public static string Render(FreeDiceReplay.Result result, string? navigation = null)
    {
        var html = new StringBuilder();
        html.Append(ReplayReportWriter.Head($"Free dice: {result.PlayerName}"));
        if (navigation != null) html.Append(navigation);
        html.Append($"<h1>Free dice: {Html(result.PlayerName)} - {Html(result.FightName)}</h1>");
        html.Append("<div class=\"muted\">The fight replayed many times: casts follow the log, the engine rolls its own crits, " +
                  "procs and damage spread, and area hits reach the enemies the player was fighting at the time. " +
                  "If the engine is right, the log should look like a typical run (somewhere near the middle).</div>");

        var place = result.LogPercentile;
        var placeClass = place is >= FreeDicePlace.TypicalLow and <= FreeDicePlace.TypicalHigh ? ReplayReportWriter.OkClass : place is >= FreeDicePlace.UnusualLow and <= FreeDicePlace.UnusualHigh ? "warn" : ReplayReportWriter.BadClass;
        html.Append("<div class=\"panel grid\">");
        Stat(html, "Log damage", Amount(result.LogDamage), "");
        Stat(html, "Engine average", $"{Amount(result.Mean)} <span class=\"{RatioClass(result.Mean / result.LogDamage, TotalGoodShare, TotalWarnShare)}\">({Share(result.Mean / result.LogDamage)} of log)</span>", "");
        Stat(html, "Engine 5-95%", $"{Amount(result.Percentile(FreeDiceReplay.RangeLow))} - {Amount(result.Percentile(FreeDiceReplay.RangeHigh))}", $"spread {Share(result.StdDev / result.Mean)} (1 std dev)");
        Stat(html, "Log's place", $"<span class=\"{placeClass}\">{place.ToString("P0", Inv)}</span>", "of the engine's runs dealt less than the log");
        Stat(html, "Runs", result.EngineTotals.Count.ToString(Inv), $"{result.Elapsed.TotalSeconds.ToString("F1", Inv)}s; casts forced (engine short of resources): {result.MeanForcedCasts.ToString("F1", Inv)} per run");
        html.Append("</div>");

        html.Append("<h2>Engine runs</h2><div class=\"panel\">");
        html.Append("<div class=\"legend\"><span><i style=\"background:var(--engine)\"></i>engine runs</span><span><i style=\"background:var(--log)\"></i>log</span></div>");
        html.Append(Histogram(result.EngineTotals, result.LogDamage));
        html.Append("</div>");

        html.Append("<h2>Damage by ability</h2><div class=\"muted\">Engine columns are averages over the runs. A log damage outside the " +
                  "engine's 5-95% range is flagged: one such source can be luck, several point at the engine.</div>");
        html.Append("<div class=\"panel scroll\"><table><thead><tr><th>Ability</th><th class=\"num\">ID</th>" +
                  "<th class=\"num\">Log damage</th><th class=\"num\">Engine average</th><th class=\"num\">Engine vs log</th>" +
                  "<th class=\"num\">Engine 5-95%</th><th class=\"num\">Log hits</th><th class=\"num\">Engine hits</th>" +
                  "<th class=\"num\">Log crit</th><th class=\"num\">Engine crit</th></tr></thead><tbody>");
        foreach (var ability in result.Abilities)
        {
            var outside = ability.LogDamage < ability.Engine5 || ability.LogDamage > ability.Engine95;
            var ratio = ability.LogDamage > 0 ? $"<span class=\"{RatioClass(ability.EngineMean / ability.LogDamage, AbilityGoodShare, AbilityWarnShare)}\">{Share(ability.EngineMean / ability.LogDamage)}</span>" : "<span class=\"muted\">engine only</span>";
            html.Append($"<tr><td>{Html(ability.Name)}{(outside ? " <span class=\"tag\" title=\"The log's damage is outside the engine's 5-95% range\">outside range</span>" : "")}</td>" +
                      $"<td class=\"num muted\">{ability.Id}</td><td class=\"num\">{Amount(ability.LogDamage)}</td><td class=\"num\">{Amount(ability.EngineMean)}</td>" +
                      $"<td class=\"num\">{ratio}</td><td class=\"num muted\">{Amount(ability.Engine5)} - {Amount(ability.Engine95)}</td>" +
                      $"<td class=\"num\">{ability.LogHits.ToString("N0", Inv)}</td><td class=\"num\">{ability.EngineHits.ToString("N1", Inv)}</td>" +
                      $"<td class=\"num\">{Rate(ability.LogCrits, ability.LogHits)}</td><td class=\"num\">{Rate(ability.EngineCrits, ability.EngineHits)}</td></tr>");
        }
        html.Append($"<tr class=\"total\"><td>Total</td><td></td><td class=\"num\">{Amount(result.LogDamage)}</td><td class=\"num\">{Amount(result.Mean)}</td>" +
                  $"<td class=\"num\"><span class=\"{RatioClass(result.Mean / result.LogDamage, TotalGoodShare, TotalWarnShare)}\">{Share(result.Mean / result.LogDamage)}</span></td>" +
                  $"<td class=\"num muted\">{Amount(result.Percentile(FreeDiceReplay.RangeLow))} - {Amount(result.Percentile(FreeDiceReplay.RangeHigh))}</td><td></td><td></td><td></td><td></td></tr>");
        html.Append("</tbody></table></div></main></body></html>");
        return html.ToString();
    }

    private static void Stat(StringBuilder html, string label, string value, string note) =>
        html.Append($"<div><div class=\"muted\">{label}</div><div style=\"font-size:18px;font-weight:600\">{value}</div>" +
                  (note.Length > 0 ? $"<div class=\"muted\">{note}</div>" : "") + "</div>");

    private static string Histogram(IReadOnlyList<double> totals, double log)
    {
        const int bins = 40, width = 1000, height = 180, pad = 24;
        var low = Math.Min(totals.Min(), log);
        var high = Math.Max(totals.Max(), log);
        var span = Math.Max(high - low, 1.0);
        low -= span * HistogramMargin;
        high += span * HistogramMargin;
        var counts = new int[bins];
        foreach (var total in totals) counts[Math.Clamp((int)((total - low) / (high - low) * bins), 0, bins - 1)]++;
        var max = counts.Max();
        double PlotX(double value) => (value - low) / (high - low) * width;
        var svg = new StringBuilder($"<svg class=\"chart\" viewBox=\"0 0 {width} {height + pad}\" role=\"img\" aria-label=\"Engine runs against the log\">");
        var barW = (double)width / bins;
        for (var i = 0; i < bins; i++)
        {
            if (counts[i] == 0) continue;
            var barHeight = (double)counts[i] / max * (height - BarTopGap);
            svg.Append(string.Format(Inv, "<rect x=\"{0:F1}\" y=\"{1:F1}\" width=\"{2:F1}\" height=\"{3:F1}\" fill=\"var(--engine)\" opacity=\"0.75\"/>",
                i * barW + 1, height - barHeight, barW - BarGap, barHeight));
        }
        svg.Append($"<line class=\"axis\" x1=\"0\" y1=\"{height}\" x2=\"{width}\" y2=\"{height}\"/>");
        svg.Append(string.Format(Inv, "<line x1=\"{0:F1}\" y1=\"0\" x2=\"{0:F1}\" y2=\"{1}\" stroke=\"var(--log)\" stroke-width=\"3\"/>", PlotX(log), height));
        svg.Append(string.Format(Inv, "<text x=\"{0:F1}\" y=\"{1}\" text-anchor=\"middle\">log {2}</text>", Math.Clamp(PlotX(log), LabelEdge, width - LabelEdge), height + LabelDrop, Amount(log)));
        svg.Append($"<text x=\"0\" y=\"{height + LabelDrop}\">{Amount(low)}</text><text x=\"{width}\" y=\"{height + LabelDrop}\" text-anchor=\"end\">{Amount(high)}</text>");
        svg.Append("</svg>");
        return svg.ToString();
    }

    private static string RatioClass(double ratio, double good, double warn)
    {
        var off = Math.Abs(1 - ratio);
        return off <= good ? ReplayReportWriter.OkClass : off <= warn ? "warn" : ReplayReportWriter.BadClass;
    }

    private static string Rate(double crits, double hits) => hits > 0 ? (crits / hits).ToString("P1", Inv) : "-";
    private static string Amount(double value) => value.ToString("N0", Inv);
    private static string Share(double value) => value.ToString("P1", Inv);
    private static string Html(string text) => WebUtility.HtmlEncode(text);
}
