using System.Globalization;
using System.Net;
using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Engine;

namespace FellowshipSim.Reports;

public static class SimProfileReportWriter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string DpsChart = "dps";
    private const string HpsChart = "hps";
    private const string DtpsChart = "dtps";
    private const int FirstDuplicateNumber = 2;
    private const int HexColorLength = 6;

    private readonly record struct ChartBar(SimProfileReportRow Row, double Value);

    private readonly record struct ChartGroup(string? Group, List<ChartBar> Bars);

    private const string Style = """
#overview{
h3{font-family:inherit;color:var(--muted);font-size:12px;font-weight:600;letter-spacing:.08em;text-transform:uppercase;margin:18px 0 8px}
.bars{list-style:none;margin:0;padding:0;display:grid;gap:6px}
.bar>a{display:grid;grid-template-columns:28px minmax(4.5em,8em) minmax(0,1fr);align-items:center;column-gap:10px;border-radius:6px;color:inherit;text-decoration:none}
.bar>a:hover{background:var(--row-hover)}
.bar>a:focus-visible{outline:2px solid var(--accent);outline-offset:2px}
.bar img{width:28px;height:28px;border-radius:6px;background:var(--bg);display:block}
.bar .name{font-size:14px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.bar .name small{display:block;color:var(--muted);font-size:11px;line-height:1.25;white-space:normal;overflow-wrap:anywhere}
.track{display:flex;align-items:center;gap:8px;min-width:0;height:28px;background:#18181c;border-radius:0 4px 4px 0}
.fill{flex:none;height:18px;border-radius:0 4px 4px 0;min-width:2px}
.value{flex:none;font-size:13px;font-variant-numeric:tabular-nums;white-space:nowrap}
.scroll{overflow-x:auto}
td.hero{white-space:nowrap}td.hero a{color:inherit}td.hero img{width:24px;height:24px;border-radius:6px;background:var(--bg);vertical-align:middle;margin-right:8px}
.overrides{display:inline-block;margin-left:6px;padding:1px 8px;border:1px solid var(--warn);border-radius:999px;color:var(--warn);font-size:11px;white-space:nowrap}
tr.hero-row td{border-bottom:none}
tr.profile-row td{padding-top:0}
details summary{cursor:pointer;color:var(--muted);font-size:13px}
pre{margin:8px 0 0;padding:10px 12px;background:var(--bg);border:1px solid var(--border);border-radius:6px;font:12px/1.5 var(--code-font);white-space:pre-wrap;overflow-wrap:anywhere;max-height:480px;overflow-y:auto}
@media (max-width:720px){
.bar>a{grid-template-columns:24px minmax(4em,5.5em) minmax(0,1fr);column-gap:8px}.bar img{width:24px;height:24px}.bar .name{font-size:13px}.value{font-size:12px}
table,tbody,tr,td{display:block}thead{display:none}
tr.hero-row{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);column-gap:20px;padding-top:12px;border-top:1px solid var(--border)}
tr.hero-row td{padding:2px 0;border:none;text-align:right}
tr.hero-row td[data-label]{display:flex;align-items:baseline;justify-content:flex-end;column-gap:.3em}
tr.hero-row td::before{content:attr(data-label);flex:none;margin-right:auto;padding-right:8px;color:var(--muted);font-size:12px;text-transform:uppercase;letter-spacing:.06em;font-weight:600}
tr.hero-row td.hero{grid-column:1/-1;order:-2;text-align:left;font-weight:600;padding-bottom:6px}tr.hero-row td.hero::before{content:none}
tr.hero-row td.profile{grid-column:1/-1;order:-1;overflow-wrap:anywhere}
tr.profile-row td{padding:6px 0 12px;border:none}
}
}
""";

    public static string Render(SimProfileReport report, IReadOnlyList<SimResult> results)
    {
        if (results.Count != report.Rows.Count) throw new ArgumentException($"{report.Rows.Count} rows have {results.Count} results.", nameof(results));
        var views = Views(report, results);
        var html = ReportHtml.Start($"Sim results · {report.Patch.Name}", ReportHtml.OverviewStyle + Style);
        html.Append("<div id=\"overview\" data-back=\"Back to all profiles\">\n");
        Head(html, report);

        var rows = report.Rows;
        Chart(html, report, views, DpsChart, "Damage per second", [new(null, rows.OrderByDescending(r => r.Dps).Select(r => new ChartBar(r, r.Dps)).ToList())]);

        var healers = rows.Where(r => r.Role == Role.Healer && r.Hps != null).OrderByDescending(r => r.Hps).Select(r => new ChartBar(r, r.Hps!.Value)).ToList();
        var tankHealing = rows.Where(r => r.Role == Role.Tank && r.Hps != null).OrderByDescending(r => r.Hps).Select(r => new ChartBar(r, r.Hps!.Value)).ToList();
        if (healers.Count + tankHealing.Count > 0) Chart(html, report, views, HpsChart, "Healing per second", [new("Healers", healers), new("Tanks", tankHealing)]);

        var tanks = rows.Where(r => r.Role == Role.Tank && r.Dtps != null).OrderBy(r => r.Dtps).Select(r => new ChartBar(r, r.Dtps!.Value)).ToList();
        if (tanks.Count > 0) Chart(html, report, views, DtpsChart, "Damage taken per second", [new(null, tanks)]);

        Table(html, report, views);
        html.Append("</div>\n");
        return ReportHtml.End(html, views.Values.Select(v => new EmbeddedReport(v.Fragment, SimReportData.Of(report.LabelOf(v.Row), v.Row.Hero, v.Row.Profile, v.Result))), hidden: true);
    }

    private static void Head(StringBuilder html, SimProfileReport report)
    {
        html.Append("<header><h1>Sim results</h1>\n<p class=\"meta\">");
        html.Append("<span>Patch ").Append(Encoded(report.Patch.Name)).Append("</span>");
        html.Append("<span>").Append(Encoded(report.CreatedAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", Inv))).Append(" UTC</span></p>\n");
        var shared = SharedSettings(SimProfileReportHead.Of(report));
        if (shared.Count > 0)
        {
            html.Append("<p class=\"meta\">");
            foreach (var text in shared) html.Append("<span>").Append(Encoded(text)).Append("</span>");
            html.Append("</p>");
        }
        html.Append("</header>\n");
    }

    private static List<string> SharedSettings(SimProfileReportHead head)
    {
        var shared = new List<string>(head.Fight);
        if (head.Iterations is { } iterations) shared.Add($"{iterations.ToString("N0", Inv)} iterations");
        if (head.TargetError is > 0 and var error) shared.Add($"target error {error.ToString("0.###", Inv)}%");
        if (head.Seed is { } seed) shared.Add($"seed {seed.ToString(Inv)}");
        return shared;
    }

    private static void Chart(StringBuilder html, SimProfileReport report, IReadOnlyDictionary<SimProfileReportRow, View> views, string id, string heading,
        IReadOnlyList<ChartGroup> groups)
    {
        var max = groups.SelectMany(g => g.Bars).Select(b => b.Value).DefaultIfEmpty(0).Max();
        html.Append("<section id=\"").Append(id).Append("\"><h2>").Append(Encoded(heading)).Append("</h2>\n");
        foreach (var (group, bars) in groups)
        {
            if (bars.Count == 0) continue;
            if (group != null) html.Append("<h3>").Append(Encoded(group)).Append("</h3>\n");
            html.Append("<ol class=\"bars\" data-chart=\"").Append(id).Append("\">\n");
            foreach (var (row, value) in bars)
            {
                var ratio = max > 0 ? Math.Clamp(value / max, 0, 1) : 0;
                html.Append("<li class=\"bar\" data-hero=\"").Append(Encoded(row.Hero)).Append("\" data-profile=\"").Append(Encoded(row.ProfileName)).Append("\">");
                html.Append("<a href=\"").Append(Encoded(views[row].Address)).Append("\" data-tooltip=\"").Append(Encoded(BarTip(id, views[row]))).Append("\">");
                html.Append("<img src=\"").Append(Encoded(row.Portrait)).Append("\" alt=\"\" width=\"28\" height=\"28\">");
                html.Append("<span class=\"name\">").Append(Encoded(row.Hero));
                if (report.SharesHero(row)) html.Append("<small>").Append(Encoded(row.ProfileName)).Append("</small>");
                html.Append("</span>");
                html.Append("<span class=\"track\"><span class=\"fill\" style=\"width:calc((100% - 4.5em) * ").Append(ratio.ToString("0.####", Inv))
                    .Append(");background:#").Append(Color(row.Color)).Append("\"></span>");
                html.Append("<span class=\"value\">").Append(FormatNumber(value)).Append("</span></span></a></li>\n");
            }
            html.Append("</ol>\n");
        }
        html.Append("</section>\n");
    }

    private static void Table(StringBuilder html, SimProfileReport report, IReadOnlyDictionary<SimProfileReportRow, View> views)
    {
        html.Append("<section id=\"profiles\"><h2>Profiles</h2>\n<div class=\"scroll\"><table><thead><tr>");
        html.Append("<th>Hero</th><th>Role</th><th>Profile</th><th class=\"num\">DPS</th><th class=\"num\">HPS</th><th class=\"num\">DTPS</th>");
        html.Append("<th class=\"num\">Mitigated %</th><th class=\"num\">EHRPS</th><th class=\"num\">Iterations</th>");
        html.Append("</tr></thead><tbody>\n");
        foreach (var row in report.Rows.OrderBy(r => r.Hero, StringComparer.Ordinal).ThenBy(r => r.ProfileName, StringComparer.Ordinal))
        {
            html.Append("<tr class=\"hero-row\" data-hero=\"").Append(Encoded(row.Hero)).Append("\" data-profile=\"").Append(Encoded(row.ProfileName)).Append("\">");
            html.Append("<td class=\"hero\"><img src=\"").Append(Encoded(row.Portrait)).Append("\" alt=\"\" width=\"24\" height=\"24\"><a href=\"").Append(Encoded(views[row].Address)).Append("\">").Append(Encoded(row.Hero)).Append("</a></td>");
            html.Append("<td data-label=\"Role\">").Append(RoleName(row.Role)).Append("</td>");
            html.Append("<td class=\"profile\" data-label=\"Profile\">").Append(Encoded(row.ProfileName));
            if (row.Overrides > 0) html.Append(" <span class=\"overrides\">").Append(AppliedOverride.CountText(row.Overrides)).Append("</span>");
            html.Append("</td>");
            html.Append("<td class=\"num\" data-label=\"DPS\">").Append(FormatNumber(row.Dps)).Append(" <span class=\"margin\">± ").Append(FormatNumber(row.DpsMargin)).Append("</span></td>");
            html.Append("<td class=\"num\" data-label=\"HPS\">").Append(Optional(row.Hps)).Append("</td>");
            html.Append("<td class=\"num\" data-label=\"DTPS\">").Append(Optional(row.Dtps)).Append("</td>");
            html.Append("<td class=\"num\" data-label=\"Mitigated %\">").Append(OptionalPercent(row.MitigatedShare)).Append("</td>");
            html.Append("<td class=\"num\" data-label=\"EHRPS\">").Append(Optional(row.Ehrps)).Append("</td>");
            html.Append("<td class=\"num\" data-label=\"Iterations\">").Append(FormatNumber(row.Iterations)).Append("</td></tr>\n");
            html.Append("<tr class=\"profile-row\"><td colspan=\"9\"><details><summary>Profile of ").Append(Encoded(report.LabelOf(row))).Append("</summary><pre>")
                .Append(Encoded(row.Profile)).Append("</pre></details></td></tr>\n");
        }
        html.Append("</tbody></table></div></section>\n");
    }

    private sealed record View(string Fragment, SimProfileReportRow Row, SimResult Result)
    {
        public string Address => "#" + Uri.EscapeDataString(Fragment);
    }

    private static Dictionary<SimProfileReportRow, View> Views(SimProfileReport report, IReadOnlyList<SimResult> results)
    {
        var views = new Dictionary<SimProfileReportRow, View>(ReferenceEqualityComparer.Instance);
        var fragments = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < results.Count; i++)
        {
            var name = report.Rows[i].ProfileName;
            var fragment = name;
            for (var n = FirstDuplicateNumber; !fragments.Add(fragment); n++) fragment = $"{name}-{n.ToString(Inv)}";
            views[report.Rows[i]] = new View(fragment, report.Rows[i], results[i]);
        }
        return views;
    }

    private static string BarTip(string chart, View view)
    {
        var result = view.Result;
        var lines = new List<string> { view.Row.ProfileName };
        void Line(string label, double? value)
        {
            if (value is { } number) lines.Add($"{label}: {number.ToString("N1", Inv)}");
        }
        void Spread(DpsDistribution? spread, double? mean)
        {
            Line("Maximum", spread?.Max);
            Line("Upper quartile", spread?.UpperQuartile);
            Line("Mean", mean);
            Line("Median", spread?.Median);
            Line("Lower quartile", spread?.LowerQuartile);
            Line("Minimum", spread?.Min);
        }
        switch (chart)
        {
            case DpsChart:
                Spread(result.Distribution, view.Row.Dps);
                Line("Margin of error", view.Row.DpsMargin);
                break;
            case HpsChart:
                Spread(result.HpsDistribution, view.Row.Hps);
                Line("Healing deficit", result.HealingDeficit?.PerSecond);
                Line("Party deaths a fight", result.PartyDeathsAFight);
                break;
            default:
                Line("Mean", view.Row.Dtps);
                Line("Normal", result.Dtps?.Normal);
                Line("Absorbed", result.Dtps?.Absorbed);
                Line("Blocked or Staggered", result.Dtps?.Staggered);
                if (view.Row.MitigatedShare is { } share) lines.Add($"Mitigated: {(share * Percentage.PerFraction).ToString("N1", Inv)}%");
                Line("EHRPS", view.Row.Ehrps);
                break;
        }
        return string.Join('\n', lines);
    }

    private static string RoleName(Role role) => role switch
    {
        Role.Tank => "Tank",
        Role.Healer => "Healer",
        _ => "DPS",
    };

    private static string Optional(double? value) => value is { } number ? FormatNumber(number) : "—";

    private static string OptionalPercent(double? share) =>
        share is { } number ? Encoded((number * Percentage.PerFraction).ToString("N1", Inv) + "%") : "—";

    private static string Color(string color) =>
        color.Length == HexColorLength && color.All(Uri.IsHexDigit) ? color : "a1a1aa";

    private static string FormatNumber(double value) => Encoded(value.ToString("N0", Inv));

    private static string Encoded(string text) => WebUtility.HtmlEncode(text);
}
