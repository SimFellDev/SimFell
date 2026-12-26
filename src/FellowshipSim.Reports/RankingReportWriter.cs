using System.Globalization;
using System.Net;
using System.Text;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Ranking;
using FellowshipSim.Logs;

namespace FellowshipSim.Reports;

public static class RankingReportWriter
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private const string BaseFragment = "base";
    private const string NoCustomizations = "—";
    private const string NumberClass = "num";

    private const string Style = """
#overview{
.tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:12px;margin-top:20px}
.tile{display:flex;flex-direction:column;gap:2px;min-width:0;padding:14px 16px;background:var(--surface);border:1px solid var(--border);border-radius:10px}
.tile span{color:var(--muted);font-size:11px;letter-spacing:.1em;text-transform:uppercase}.tile strong{font-size:22px;font-variant-numeric:tabular-nums}
.tile em{color:var(--muted);font-size:12px;font-style:normal;overflow-wrap:anywhere}
.gain{color:var(--heading)}.loss{color:var(--bad)}.same{color:var(--muted)}
.note{margin:0 0 10px;color:var(--warn);font-size:14px}.hint{margin:10px 0 0;color:var(--muted);font-size:13px}
summary{display:flex;flex-wrap:wrap;align-items:baseline;gap:2px 14px;padding:12px 4px 8px;border-top:1px solid var(--border);color:var(--muted);font-size:13px;cursor:pointer}
summary::before{content:"\25b8";color:var(--muted)}details[open]>summary::before{content:"\25be"}
summary h3{margin:0;font-family:inherit;font-size:15px;letter-spacing:0}summary strong{color:var(--text);font-variant-numeric:tabular-nums}
.pill{display:inline-block;padding:1px 9px;border:1px solid var(--border);border-radius:999px;color:var(--muted);font-size:12px;white-space:nowrap}
.pill.gain{border-color:var(--accent);background:var(--selected);color:var(--text)}.pill.loss{border-color:rgb(248 113 145 / .5);color:var(--text)}
.tie{display:block;margin-top:4px;color:var(--heading);font-size:11px;white-space:nowrap}
@media (min-width:721px){.ranking{table-layout:fixed}.ranking .place{width:44px}.ranking .slot{width:90px}.ranking .mean{width:100px}.ranking .gain-cell{width:100px}.ranking .verdict{width:150px}.ranking .link{width:104px}}
section>.meta{margin-bottom:10px}
.gain-cell strong,.gain-cell .margin{display:block}.gain-cell .margin{font-size:12px}
.piece{display:flex;align-items:center;gap:10px;min-width:0}.piece+.piece{margin-top:6px}
.piece img{flex:none;width:32px;height:32px;border:1px solid var(--border);border-radius:6px;background:var(--bg)}
.piece.legendary img{border-color:var(--legendary)}.piece.legendary b{color:var(--legendary)}
.piece b{display:block;font-weight:600}.piece span{min-width:0;overflow-wrap:anywhere}
small{display:block;color:var(--muted);font-size:12px;overflow-wrap:anywhere}
.replaces{color:var(--muted);overflow-wrap:anywhere}
a{color:var(--heading)}
tr.base td{background:var(--selected)}
@media (max-width:720px){
.tiles{grid-template-columns:repeat(2,minmax(0,1fr))}
table,tbody{display:block}thead{display:none}
tr{display:grid;grid-template-columns:32px minmax(0,1fr) auto;gap:4px 8px;padding:10px 0;border-bottom:1px solid #1e1e22}
td{display:block;padding:0;border:0}
td.place{grid-row:1/span 4;text-align:center}td.main{grid-column:2}td.gain-cell{grid-column:3;grid-row:1}
td.slot,td.replaces,td.cost,td.added{grid-column:2;font-size:12px}td.verdict{grid-column:3;grid-row:2/span 3;text-align:right}td.link{grid-column:2}
td.replaces::before{content:"Replaces "}td.main[data-label]::before,td.added::before{content:attr(data-label);color:var(--muted);font-size:12px}
td.mean{display:none}tr.base td.mean{display:block;grid-column:3;grid-row:1}tr.base td{background:none}tr.base{background:var(--selected)}
tr.base td.gain-cell,tr.base td.slot,tr.base td.replaces,tr.base td.verdict{display:none}
}
}
""";

    public static string Render(RankedBuild ranked, GamePatch patch, DateTime createdAt)
    {
        var view = new RankingView(ranked.Ranking, ranked.Base.Build, Inv);
        var title = RankingKinds.Title(ranked.Ranking.Kind);
        var html = ReportHtml.Start($"{title} · {ranked.Base.Build.Name}", ReportHtml.OverviewStyle + Style);
        html.Append("<div id=\"overview\" data-back=\"Back to the ranking\">\n");
        html.Append("<header><h1>").Append(Encoded(title)).Append("</h1>\n");
        Meta(html, [$"{ranked.Base.Build.Name} ({ranked.Base.Build.Hero})", .. SimProfileReportHead.FightOf(ranked.Ranking.Settings), $"seed {ranked.Ranking.Settings.FirstSeed.ToString(Inv)}"]);
        Meta(html, [$"Patch {patch.Name}", $"{createdAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", Inv)} UTC"]);
        if (view.Overrides.Count > 0) Meta(html, view.Overrides.Select(o => $"Override: {o.GameText()}"));
        html.Append("</header>\n");
        Tiles(html, view);
        html.Append("<section id=\"ranking\"><h2>").Append(view.IsCustomizations ? "Changes in order" : Encoded(title)).Append("</h2>\n");
        foreach (var note in ranked.Ranking.Notes) html.Append("<p class=\"note\">").Append(Encoded(note)).Append("</p>\n");
        if (ranked.Ranking.Customizations is { } changes) Changes(html, view, changes);
        else Rows(html, view);
        if (!view.IsCustomizations) html.Append("<p class=\"hint\">").Append(Encoded(string.Join(" ", view.StageTexts))).Append("</p>\n");
        html.Append("</section>\n</div>\n");
        return ReportHtml.End(html, ranked.Ranking.Result.Results.Select(r => ReportOf(ranked, view, r)), hidden: true);
    }

    private static EmbeddedReport ReportOf(RankedBuild ranked, RankingView view, RankedResult result)
    {
        var line = result.CandidateId == null ? null : view.Lines.First(l => l.Row.Id == result.CandidateId);
        return new EmbeddedReport(FragmentOf(line), SimReportData.Of(line?.Row.Label ?? RankingView.BaseLabel, ranked.Base.Build.Hero, view.ProfileOf(ranked.Base, line).Format(), result.Result));
    }

    private static string FragmentOf(RankingLine? line) => line == null ? BaseFragment : line.Row.Id.ToString(Inv);

    private static void Meta(StringBuilder html, IEnumerable<string> texts)
    {
        html.Append("<p class=\"meta\">");
        foreach (var text in texts) html.Append("<span>").Append(Encoded(text)).Append("</span>");
        html.Append("</p>\n");
    }

    private static void Tiles(StringBuilder html, RankingView view)
    {
        html.Append("<div class=\"tiles\">");
        Tile(RankingView.BaseLabel, $"{view.NumberText(view.Base.Mean)} {view.Unit}", $"± {view.NumberText(view.Base.Margin)}");
        Tile(view.IsCustomizations ? "Whole gain" : "Best", view.GainText(view.Best?.Result ?? view.Base), view.BestText, view.Best == null ? ClassOf(0) : ClassOf(view.Verdict(view.Best.Result)));
        if (view.Ranking.Customizations is { } changes)
        {
            Tile("Changes", changes.Steps.Count.ToString(Inv), RankingCount.Rounds(changes.Rounds, Inv));
            Tile("Gold", view.NumberText(changes.Cost.Gold), changes.Rerolls == 0 ? "for every change" : "without the random rerolls");
        }
        else
        {
            Tile("Better", view.BetterText, "at 95% confidence", ClassOf(1));
            Tile(view.TiesLabel, view.NumberText(view.Ties), "could be chance");
        }
        html.Append("</div>\n");

        void Tile(string label, string value, string detail, string style = "") => html.Append("<div class=\"tile\"><span>").Append(Encoded(label)).Append("</span><strong class=\"").Append(style)
            .Append("\">").Append(Encoded(value)).Append("</strong><em>").Append(Encoded(detail)).Append("</em></div>");
    }

    private static void Rows(StringBuilder html, RankingView view)
    {
        if (view.Ranking.Drops != null) html.Append("<p class=\"meta\">").Append(Encoded(view.DropsText)).Append("</p>\n");
        if (view.BagText is { } bag) html.Append("<p class=\"meta\">").Append(Encoded(bag)).Append("</p>\n");
        if (view.IsBag && view.Best == null) html.Append("<p>").Append(Encoded(view.WornIsBestText)).Append("</p>\n");
        TableStart(html, view);
        html.Append("<tr class=\"base\"><td class=\"place\"></td><td class=\"main\"><b>").Append(RankingView.BaseLabel).Append("</b></td>");
        if (!view.IsBag) html.Append("<td class=\"slot\"></td><td class=\"replaces\"></td>");
        html.Append("<td class=\"num mean\">").Append(view.NumberText(view.Base.Mean)).Append("</td><td class=\"num gain-cell\"></td><td class=\"verdict\"></td><td class=\"link\">")
            .Append(LinkTo(null)).Append("</td></tr>\n</tbody></table>\n");
        foreach (var group in view.Groups(RankingGrouping.Dungeon))
        {
            html.Append("<details open><summary><h3>").Append(Encoded(group.Title ?? "")).Append("</h3>");
            if (group.Gain is { } gain)
            {
                if (view.NotOfferedText(gain) is { } notOffered) html.Append("<span class=\"pill\">").Append(Encoded(notOffered)).Append("</span>");
                html.Append("<span>Expected gain <strong>").Append(Encoded(view.ExpectedGainText(gain))).Append("</strong></span><span>Chance of a gain <strong>")
                    .Append(Encoded(view.ChanceText(gain))).Append("</strong></span><span><strong>").Append(view.NumberText(gain.Rolls.Total)).Append("</strong> rolls</span>");
            }
            html.Append("<span>").Append(Encoded(view.GroupText(group))).Append("</span></summary>\n");
            if (group.Lines.Count > 0)
            {
                TableStart(html, view);
                foreach (var line in group.Lines) Row(html, view, line);
                html.Append("</tbody></table>");
            }
            html.Append("</details>\n");
        }
        if (view.LeftOutText is { } leftOut) html.Append("<p class=\"hint\">").Append(Encoded(leftOut)).Append("</p>\n");
        if (view.Ranking.Drops != null) html.Append("<p class=\"hint\">").Append(Encoded(RankingView.AssumptionsText)).Append("</p>\n");
    }

    private static void TableStart(StringBuilder html, RankingView view)
    {
        html.Append("<table class=\"ranking\"><thead><tr><th class=\"place\">#</th><th>").Append(view.IsBag ? "Changed pieces" : "Item").Append("</th>");
        if (!view.IsBag) html.Append("<th class=\"slot\">Slot</th><th>Replaces</th>");
        html.Append("<th class=\"num mean\">").Append(view.Unit).Append("</th><th class=\"num gain-cell\">Gain</th><th class=\"verdict\">Verdict</th><th class=\"link\"></th></tr></thead><tbody>\n");
    }

    private static void Row(StringBuilder html, RankingView view, RankingLine line)
    {
        html.Append("<tr data-candidate=\"").Append(line.Row.Id.ToString(Inv)).Append("\"><td class=\"place\">").Append(view.NumberText(line.Place)).Append("</td><td class=\"main\">");
        if (view.IsBag)
        {
            foreach (var piece in line.Pieces) Piece(html, view, piece, view.ItemOf(piece)?.Name ?? "", [view.PieceText(piece)]);
            Details(html, [line.Row.Detail, .. view.ChangeTexts(line.Row)]);
        }
        else
        {
            Piece(html, view, line.Pieces[0], line.Row.Label, [line.Row.Detail, .. view.ChangeTexts(line.Row)]);
        }
        html.Append("</td>");
        if (!view.IsBag)
        {
            html.Append("<td class=\"slot\">").Append(Encoded(view.SlotsText(line))).Append("</td><td class=\"replaces\">")
                .Append(Encoded(string.Join("; ", line.Pieces.Select(view.ReplacedText)))).Append("</td>");
        }
        html.Append("<td class=\"num mean\">").Append(view.NumberText(line.Result.Mean)).Append("</td>");
        Gain(html, view.GainText(line.Result), view.MarginText(line.Result), view.Verdict(line.Result));
        html.Append("<td class=\"verdict\"><span class=\"pill ").Append(ClassOf(view.Verdict(line.Result))).Append("\" data-tooltip=\"").Append(Encoded(view.VerdictTip(line.Result))).Append("\">")
            .Append(view.VerdictText(line.Result)).Append("</span>");
        if (line.TiesTheBest && view.Best != null) html.Append("<span class=\"tie\">").Append(RankingView.TieText).Append("</span>");
        html.Append("</td><td class=\"link\">").Append(line.HasReport ? LinkTo(line) : "").Append("</td></tr>\n");
    }

    private static void Changes(StringBuilder html, RankingView view, CustomizationSteps changes)
    {
        if (changes.Steps.Count == 0)
        {
            html.Append("<p>").Append(RankingView.NoChangeText).Append("</p>\n");
        }
        else
        {
            html.Append("<table><thead><tr><th>#</th><th>Removed</th><th>Added</th><th class=\"num\">Gain</th><th>Cost</th></tr></thead><tbody>\n");
            foreach (var (index, step) in changes.Steps.Index())
            {
                html.Append("<tr class=\"step\"><td class=\"place\">").Append(view.NumberText(index + 1)).Append("</td><td class=\"main\" data-label=\"Removed: \">").Append(Encoded(NamesOf(view, step.Difference.Removed)))
                    .Append("</td><td class=\"added\" data-label=\"Added: \">").Append(Encoded(NamesOf(view, step.Difference.Added))).Append("</td>");
                Gain(html, view.GainText(step), view.MarginText(step), 1);
                html.Append("<td class=\"cost\">").Append(Encoded(view.CostText(step) ?? $"{RankingView.RandomRerollText}, {RankingView.RerollText(step.Reroll)}")).Append("</td></tr>\n");
            }
            html.Append("</tbody></table>\n");
        }
        if (view.Best is { } best)
        {
            html.Append("<p>Whole gain <strong class=\"").Append(ClassOf(view.Verdict(best.Result))).Append("\">").Append(Encoded(view.GainText(best.Result))).Append("</strong> <span class=\"margin\">± ")
                .Append(Encoded(view.MarginText(best.Result))).Append("</span> · ").Append(LinkTo(null, "Report of the current build")).Append(best.HasReport ? $" · {LinkTo(best, "Report of the best build")}" : "").Append("</p>\n");
        }
        else
        {
            html.Append("<p>").Append(LinkTo(null, "Report of the current build")).Append("</p>\n");
        }
        html.Append("<p class=\"hint\">").Append(Encoded(view.RoundsText ?? "")).Append("</p>\n");
    }

    private static string NamesOf(RankingView view, IReadOnlyList<CustomizationCount> customizations) =>
        customizations.Count == 0 ? NoCustomizations : string.Join(", ", customizations.Select(c => CustomizationNames.CountedOf(view.Worn.Hero, c)));

    private static void Piece(StringBuilder html, RankingView view, GearPiece piece, string name, IReadOnlyList<string> details)
    {
        html.Append("<div class=\"piece").Append(view.ItemOf(piece)?.Legendary == true ? " legendary" : "").Append("\">");
        if (view.ItemOf(piece) is { } item) html.Append("<img src=\"").Append(Encoded(item.Icon)).Append("\" alt=\"\" width=\"32\" height=\"32\" loading=\"lazy\">");
        html.Append("<span><b>").Append(Encoded(name)).Append("</b>");
        Details(html, details);
        html.Append("</span></div>");
    }

    private static void Details(StringBuilder html, IEnumerable<string> details)
    {
        foreach (var detail in details) html.Append("<small>").Append(Encoded(detail)).Append("</small>");
    }

    private static void Gain(StringBuilder html, string gain, string margin, int verdict) =>
        html.Append("<td class=\"").Append(NumberClass).Append(" gain-cell\"><strong class=\"").Append(ClassOf(verdict)).Append("\">").Append(Encoded(gain)).Append("</strong><span class=\"margin\">± ")
            .Append(Encoded(margin)).Append("</span></td>");

    private static string LinkTo(RankingLine? line, string text = "View report") => $"<a href=\"#{FragmentOf(line)}\">{Encoded(text)}</a>";

    private static string ClassOf(int verdict) => verdict switch { > 0 => "gain", < 0 => "loss", _ => "same" };

    private static string Encoded(string text) => WebUtility.HtmlEncode(text);
}
