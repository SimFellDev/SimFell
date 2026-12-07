using System.Globalization;
using System.Net;
using System.Text;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Engine.BulkSim;

public static class BulkSimReportWriter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string Style = """
@import url("https://fonts.googleapis.com/css2?family=Cinzel:wght@600;700&family=Inter:wght@400;500;600;700&display=swap");
:root{color-scheme:dark;--bg:#000000;--surface:#121215;--text:#ecedee;--muted:#a1a1aa;--border:#27272a;--row-line:#1e1e22;--track:#18181c;--heading:#d4af6e;--heading-font:Cinzel, Georgia, serif;--code-font:ui-monospace, "Cascadia Mono", Consolas, monospace}
*{box-sizing:border-box}html,body{overflow-x:clip}body{margin:0;background:var(--bg);color:var(--text);font:15px/1.5 Inter,system-ui,-apple-system,"Segoe UI",Roboto,sans-serif}
main{max-width:1180px;margin:0 auto;padding:24px 16px 64px}
h1,h2,h3{font-family:var(--heading-font);color:var(--heading);letter-spacing:.04em}h1{font-size:24px;margin:0 0 6px}h2{font-size:17px;margin:36px 0 12px}
h3{font-family:inherit;color:var(--muted);font-size:12px;font-weight:600;letter-spacing:.08em;text-transform:uppercase;margin:18px 0 8px}
.meta{margin:0;color:var(--muted);font-size:14px}.meta span+span::before{content:"\00b7";padding:0 8px}
.meta span{display:inline-block}
section{background:var(--surface);border:1px solid var(--border);border-radius:12px;padding:4px 16px 16px;margin-top:20px}
section>h2{margin:14px 0 12px}
.bars{list-style:none;margin:0;padding:0;display:grid;gap:6px}
.bar{display:grid;grid-template-columns:28px minmax(4.5em,8em) minmax(0,1fr);align-items:center;column-gap:10px}
.bar img{width:28px;height:28px;border-radius:6px;background:var(--bg);display:block}
.bar .name{font-size:14px;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
.bar .name small{display:block;color:var(--muted);font-size:11px;line-height:1.25;white-space:normal;overflow-wrap:anywhere}
.track{display:flex;align-items:center;gap:8px;min-width:0;height:28px;background:var(--track);border-radius:0 4px 4px 0}
.fill{flex:none;height:18px;border-radius:0 4px 4px 0;min-width:2px}
.value{flex:none;font-size:13px;font-variant-numeric:tabular-nums;white-space:nowrap}
.scroll{overflow-x:auto}
table{border-collapse:collapse;width:100%;font-size:14px;font-variant-numeric:tabular-nums}
th,td{text-align:left;padding:8px 10px;border-bottom:1px solid var(--row-line);vertical-align:middle}
th{font-size:11px;color:var(--muted);font-weight:600;letter-spacing:.06em;text-transform:uppercase;border-bottom-color:var(--border);white-space:nowrap}
td.num,th.num{text-align:right;white-space:nowrap}
td.hero{white-space:nowrap}td.hero img{width:24px;height:24px;border-radius:6px;background:var(--bg);vertical-align:middle;margin-right:8px}
.margin{color:var(--muted)}
tr.hero-row td{border-bottom:none}
tr.profile-row td{padding-top:0}
details summary{cursor:pointer;color:var(--muted);font-size:13px}
pre{margin:8px 0 0;padding:10px 12px;background:var(--bg);border:1px solid var(--border);border-radius:6px;font:12px/1.5 var(--code-font);white-space:pre-wrap;overflow-wrap:anywhere;max-height:480px;overflow-y:auto}
@media (max-width:720px){
main{padding:16px 10px 48px}section{padding:4px 12px 12px}
.bar{grid-template-columns:24px minmax(4em,5.5em) minmax(0,1fr);column-gap:8px}.bar img{width:24px;height:24px}.bar .name{font-size:13px}.value{font-size:12px}
table,tbody,tr,td{display:block}thead{display:none}
tr.hero-row{display:grid;grid-template-columns:minmax(0,1fr) minmax(0,1fr);column-gap:20px;padding-top:12px;border-top:1px solid var(--border)}
tr.hero-row td{padding:2px 0;border:none;text-align:right}
tr.hero-row td[data-label]{display:flex;align-items:baseline;justify-content:flex-end;column-gap:.3em}
tr.hero-row td::before{content:attr(data-label);flex:none;margin-right:auto;padding-right:8px;color:var(--muted);font-size:12px;text-transform:uppercase;letter-spacing:.06em;font-weight:600}
tr.hero-row td.hero{grid-column:1/-1;order:-2;text-align:left;font-weight:600;padding-bottom:6px}tr.hero-row td.hero::before{content:none}
tr.hero-row td.profile{grid-column:1/-1;order:-1;overflow-wrap:anywhere}
tr.profile-row td{padding:6px 0 12px;border:none}
}
""";

    public static string Write(BulkSimReport report)
    {
        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n");
        sb.Append("<title>Bulk sim · ").Append(E(report.Patch.Name)).Append("</title>\n<style>\n").Append(Style).Append("</style></head><body><main>\n");
        Head(sb, report);

        var rows = report.Rows;
        Chart(sb, report, "dps", "Damage per second", [(null, rows.OrderByDescending(r => r.Dps).Select(r => (r, r.Dps)).ToList())]);

        var healers = rows.Where(r => r.Role == Role.Healer && r.Hps != null).OrderByDescending(r => r.Hps).Select(r => (r, r.Hps!.Value)).ToList();
        var tankHealing = rows.Where(r => r.Role == Role.Tank && r.Hps != null).OrderByDescending(r => r.Hps).Select(r => (r, r.Hps!.Value)).ToList();
        if (healers.Count + tankHealing.Count > 0) Chart(sb, report, "hps", "Healing per second", [("Healers", healers), ("Tanks", tankHealing)]);

        var tanks = rows.Where(r => r.Role == Role.Tank && r.Dtps != null).OrderBy(r => r.Dtps).Select(r => (r, r.Dtps!.Value)).ToList();
        if (tanks.Count > 0) Chart(sb, report, "dtps", "Damage taken per second", [(null, tanks)]);

        Table(sb, report);
        sb.Append("</main></body></html>\n");
        return sb.ToString();
    }

    private static void Head(StringBuilder sb, BulkSimReport report)
    {
        sb.Append("<header><h1>Bulk sim</h1>\n<p class=\"meta\">");
        sb.Append("<span>Patch ").Append(E(report.Patch.Name)).Append("</span>");
        sb.Append("<span>").Append(E(report.CreatedAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", Inv))).Append(" UTC</span></p>\n");
        var shared = SharedSettings(report.Rows);
        if (shared.Count > 0)
        {
            sb.Append("<p class=\"meta\">");
            foreach (string text in shared) sb.Append("<span>").Append(E(text)).Append("</span>");
            sb.Append("</p>");
        }
        sb.Append("</header>\n");
    }

    private static List<string> SharedSettings(IReadOnlyList<BulkSimRow> rows)
    {
        var settings = rows.Select(r => SimProfile.Parse(r.Profile).Settings).ToList();
        var shared = new List<string>();
        if (Shared(settings.Select(s => s.Dungeon?.Format() ?? $"{s.TargetCount}/{s.DurationSeconds.ToString(Inv)}"))) shared.AddRange(Fight(settings[0]));
        if (Shared(rows.Select(r => r.Iterations))) shared.Add($"{rows[0].Iterations.ToString("N0", Inv)} iterations");
        if (Shared(settings.Select(s => s.TargetError)) && settings[0].TargetError > 0) shared.Add($"target error {settings[0].TargetError.ToString("0.###", Inv)}%");
        if (Shared(settings.Select(s => s.FirstSeed))) shared.Add($"seed {settings[0].FirstSeed.ToString(Inv)}");
        return shared;
    }

    private static bool Shared<T>(IEnumerable<T> values) => values.Distinct().Count() == 1;

    private static string[] Fight(SimSettings settings) => settings.Dungeon is { } dungeon
        ? [dungeon.Name, dungeon.Level?.Label ?? $"Difficulty {dungeon.Difficulty.ToString("N0", Inv)}"]
        : [settings.TargetCount == 1 ? "1 training dummy" : $"{settings.TargetCount.ToString("N0", Inv)} training dummies", $"{settings.DurationSeconds.ToString("0.###", Inv)} s"];

    private static void Chart(StringBuilder sb, BulkSimReport report, string id, string heading,
        IReadOnlyList<(string? Group, List<(BulkSimRow Row, double Value)> Bars)> groups)
    {
        double max = groups.SelectMany(g => g.Bars).Select(b => b.Value).DefaultIfEmpty(0).Max();
        sb.Append("<section id=\"").Append(id).Append("\"><h2>").Append(E(heading)).Append("</h2>\n");
        foreach (var (group, bars) in groups)
        {
            if (bars.Count == 0) continue;
            if (group != null) sb.Append("<h3>").Append(E(group)).Append("</h3>\n");
            sb.Append("<ol class=\"bars\" data-chart=\"").Append(id).Append("\">\n");
            foreach (var (row, value) in bars)
            {
                double ratio = max > 0 ? Math.Clamp(value / max, 0, 1) : 0;
                sb.Append("<li class=\"bar\" data-hero=\"").Append(E(row.Hero)).Append("\" data-profile=\"").Append(E(row.ProfileName)).Append("\">");
                sb.Append("<img src=\"").Append(E(row.Portrait)).Append("\" alt=\"\" width=\"28\" height=\"28\">");
                sb.Append("<span class=\"name\">").Append(E(row.Hero));
                if (report.SharesHero(row)) sb.Append("<small>").Append(E(row.ProfileName)).Append("</small>");
                sb.Append("</span>");
                sb.Append("<span class=\"track\"><span class=\"fill\" style=\"width:calc((100% - 4.5em) * ").Append(ratio.ToString("0.####", Inv))
                    .Append(");background:#").Append(Color(row.Color)).Append("\"></span>");
                sb.Append("<span class=\"value\">").Append(N(value)).Append("</span></span></li>\n");
            }
            sb.Append("</ol>\n");
        }
        sb.Append("</section>\n");
    }

    private static void Table(StringBuilder sb, BulkSimReport report)
    {
        sb.Append("<section id=\"profiles\"><h2>Profiles</h2>\n<div class=\"scroll\"><table><thead><tr>");
        sb.Append("<th>Hero</th><th>Role</th><th>Profile</th><th class=\"num\">DPS</th><th class=\"num\">HPS</th><th class=\"num\">DTPS</th><th class=\"num\">Iterations</th>");
        sb.Append("</tr></thead><tbody>\n");
        foreach (var row in report.Rows.OrderBy(r => r.Hero, StringComparer.Ordinal).ThenBy(r => r.ProfileName, StringComparer.Ordinal))
        {
            sb.Append("<tr class=\"hero-row\" data-hero=\"").Append(E(row.Hero)).Append("\" data-profile=\"").Append(E(row.ProfileName)).Append("\">");
            sb.Append("<td class=\"hero\"><img src=\"").Append(E(row.Portrait)).Append("\" alt=\"\" width=\"24\" height=\"24\">").Append(E(row.Hero)).Append("</td>");
            sb.Append("<td data-label=\"Role\">").Append(RoleName(row.Role)).Append("</td>");
            sb.Append("<td class=\"profile\" data-label=\"Profile\">").Append(E(row.ProfileName)).Append("</td>");
            sb.Append("<td class=\"num\" data-label=\"DPS\">").Append(N(row.Dps)).Append(" <span class=\"margin\">± ").Append(N(row.DpsMargin)).Append("</span></td>");
            sb.Append("<td class=\"num\" data-label=\"HPS\">").Append(Optional(row.Hps)).Append("</td>");
            sb.Append("<td class=\"num\" data-label=\"DTPS\">").Append(Optional(row.Dtps)).Append("</td>");
            sb.Append("<td class=\"num\" data-label=\"Iterations\">").Append(N(row.Iterations)).Append("</td></tr>\n");
            sb.Append("<tr class=\"profile-row\"><td colspan=\"7\"><details><summary>Profile of ").Append(E(report.LabelOf(row))).Append("</summary><pre>")
                .Append(E(row.Profile)).Append("</pre></details></td></tr>\n");
        }
        sb.Append("</tbody></table></div></section>\n");
    }

    private static string RoleName(Role role) => role switch
    {
        Role.Tank => "Tank",
        Role.Healer => "Healer",
        _ => "DPS",
    };

    private static string Optional(double? value) => value is { } v ? N(v) : "—";

    private static string Color(string color) =>
        color.Length == 6 && color.All(Uri.IsHexDigit) ? color : "a1a1aa";

    private static string N(double value) => E(value.ToString("N0", Inv));

    private static string E(string s) => WebUtility.HtmlEncode(s);
}
