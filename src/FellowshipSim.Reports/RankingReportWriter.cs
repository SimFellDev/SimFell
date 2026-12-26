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
    private const int DroptimizerColumns = 8;

    private const string Style = """
#overview{
.tiles{display:grid;grid-template-columns:repeat(auto-fit,minmax(170px,1fr));gap:12px;margin-top:20px}
.tile{display:flex;flex-direction:column;gap:2px;min-width:0;padding:14px 16px;background:var(--surface);border:1px solid var(--border);border-radius:10px}
.tile span{color:var(--muted);font-size:11px;letter-spacing:.1em;text-transform:uppercase}.tile strong{font-size:22px;font-variant-numeric:tabular-nums}
.tile strong+strong{margin-top:-2px}.tile strong.two{font-size:17px}.tile strong small{display:inline;font-size:12px;font-weight:400}
.tile em{color:var(--muted);font-size:12px;font-style:normal;overflow-wrap:anywhere}
.details{display:grid;grid-template-columns:repeat(auto-fill,minmax(180px,1fr));gap:10px 24px;margin:0;font-size:14px}.details dt{color:var(--muted);font-size:12px}.details dd{margin:0;overflow-wrap:anywhere;font-variant-numeric:tabular-nums}
.gain{color:var(--heading)}.loss{color:var(--bad)}.same{color:var(--muted)}
.note{margin:0 0 10px;color:var(--warn);font-size:14px}.hint{margin:10px 0 0;color:var(--muted);font-size:13px}
summary{display:flex;flex-wrap:wrap;align-items:baseline;gap:2px 14px;padding:12px 4px 8px;border-top:1px solid var(--border);color:var(--muted);font-size:13px;cursor:pointer}
summary::before{content:"\25b8";color:var(--muted)}details[open]>summary::before{content:"\25be"}
summary h3{margin:0;font-family:inherit;font-size:15px;letter-spacing:0}summary strong{color:var(--text);font-variant-numeric:tabular-nums}
.pill{display:inline-block;padding:1px 9px;border:1px solid var(--border);border-radius:999px;color:var(--muted);font-size:12px;white-space:nowrap}
.pill.gain{border-color:var(--accent);background:var(--selected);color:var(--text)}.pill.loss{border-color:rgb(248 113 145 / .5);color:var(--text)}
.tie,.loses{display:block;margin-top:4px;font-size:11px;white-space:nowrap}.tie{color:var(--heading)}.loses{color:var(--bad);white-space:normal}
@media (min-width:721px){.ranking{table-layout:fixed}.ranking .place{width:44px}.ranking .slot{width:86px}.ranking .mean{width:104px}.ranking .gain-cell{width:88px}.ranking .verdict{width:140px}.ranking .link{width:92px}}
section>.meta{margin-bottom:10px}
.mean span,.gain-cell strong,.gain-cell .margin{display:block}.gain-cell .margin{font-size:12px}
.piece{display:flex;align-items:center;gap:10px;min-width:0}.piece+.piece{margin-top:6px}
.piece img{flex:none;width:32px;height:32px;border:1px solid var(--border);border-radius:6px;background:var(--bg)}
.piece.legendary img{border-color:var(--legendary)}.piece.legendary b{color:var(--legendary)}
.piece b{display:block;font-weight:600}.piece span{min-width:0;overflow-wrap:anywhere}
small{display:block;color:var(--muted);font-size:12px;overflow-wrap:anywhere}
.replaces{color:var(--muted);overflow-wrap:anywhere}
a{color:var(--heading)}
tr.base td{background:var(--selected)}
tr.over td{padding-top:16px;color:var(--bad);font-size:13px;font-weight:600}
@media (max-width:720px){
.tiles{grid-template-columns:repeat(2,minmax(0,1fr))}
table,tbody{display:block}thead{display:none}
tr{display:flex;flex-wrap:wrap;gap:6px 10px;padding:10px 0;border-bottom:1px solid #1e1e22}
td{display:block;padding:0;border:0}
td.place{flex:0 0 24px;text-align:center}td.main{flex:1 1 calc(100% - 60px)}td.added,td.cost{flex:1 1 100%;padding-left:38px;font-size:13px}
td.replaces{flex:1 1 calc(100% - 140px);font-size:12px}td.slot{flex:0 0 auto;padding-left:38px;font-size:12px}
td.replaces:not(:empty)::before{content:"Replaces "}td[data-label]::before{content:attr(data-label);display:block;color:var(--muted);font-size:11px}
td.num{text-align:left}td.mean{padding-left:34px}td.verdict{flex:1 1 calc(100% - 130px);padding-left:34px}td.num:empty,td.slot:empty,td.replaces:empty,td.verdict:empty{display:none}
tr.base td{background:none}tr.base{background:var(--selected)}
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
        Meta(html, [$"{ranked.Base.Build.Name} ({ranked.Base.Build.Hero})", .. SimProfileReportHead.FightOf(ranked.Ranking.Settings), .. ranked.Ranking.Settings.Seeds is { } seeds ? [$"seed {seeds.Run}"] : Array.Empty<string>()]);
        Meta(html, [$"Patch {patch.Name}", $"{createdAt.ToUniversalTime().ToString("yyyy-MM-dd HH:mm", Inv)} UTC"]);
        html.Append("</header>\n");
        Tiles(html, view);
        html.Append("<section id=\"ranking\"><h2>").Append(view.IsCustomizations ? "Changes in order" : Encoded(title)).Append("</h2>\n");
        foreach (var note in ranked.Ranking.Notes) html.Append("<p class=\"note\">").Append(Encoded(note)).Append("</p>\n");
        if (view.IsCustomizations && view.FocusText is { } focus) html.Append("<p class=\"meta\">").Append(Encoded(focus)).Append("</p>\n");
        if (ranked.Ranking.Customizations is { } changes) Changes(html, view, changes);
        else Rows(html, view);
        html.Append("</section>\n");
        DetailsOfRun(html, view);
        html.Append("</div>\n");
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
        var values = view.ValuesOf(view.Base);
        html.Append("<div class=\"tile\"><span>").Append(RankingView.BaseLabel).Append("</span>");
        foreach (var value in values)
        {
            html.Append(values.Count > 1 ? "<strong class=\"two\">" : "<strong>").Append(Encoded($"{value.Mean} {value.Unit}")).Append(" <small>± ").Append(Encoded(value.Margin)).Append("</small></strong>");
        }
        html.Append("</div>");
        Tile(view.IsCustomizations ? "Whole gain" : "Best", view.GainText(view.Best?.Result ?? view.Base),
            view.Best is { } picked && view.OtherGainsOf(picked.Result) is { Count: > 0 } gains ? string.Join(" · ", new[] { view.BestText, view.GainsText(gains), view.LossText(picked) }.OfType<string>()) : view.BestText,
            view.Best == null ? ClassOf(0) : ClassOf(view.Verdict(view.Best.Result)));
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

    private static void DetailsOfRun(StringBuilder html, RankingView view)
    {
        html.Append("<section id=\"details\"><h2>Run details</h2>\n<dl class=\"details\">");
        foreach (var (label, value) in view.Details) html.Append("<div><dt>").Append(Encoded(label)).Append("</dt><dd>").Append(Encoded(value)).Append("</dd></div>");
        html.Append("</dl>\n");
        if (!view.IsCustomizations) html.Append("<p class=\"hint\">").Append(Encoded(string.Join(" ", view.StageTexts))).Append("</p>\n");
        html.Append("</section>\n");
    }

    private static void Rows(StringBuilder html, RankingView view)
    {
        if (view.FocusText is { } focus) html.Append("<p class=\"meta\">").Append(Encoded(focus)).Append("</p>\n");
        if (view.Ranking.Drops != null) html.Append("<p class=\"meta\">").Append(Encoded(view.DropsText)).Append("</p>\n");
        if (view.BagText is { } bag) html.Append("<p class=\"meta\">").Append(Encoded(bag)).Append("</p>\n");
        if (view.IsBag && view.Best == null) html.Append("<p>").Append(Encoded(view.WornIsBestText)).Append("</p>\n");
        if (view.EveryGainIsOverText is { } over) html.Append("<p class=\"note\">").Append(Encoded(over)).Append("</p>\n");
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
            if (group.Lines.Count > 0 || group.CurrentBuildAt != null)
            {
                if (group.Explanation is { } explanation) html.Append("<p class=\"hint\">").Append(Encoded(explanation)).Append("</p>\n");
                TableStart(html, view);
                foreach (var (index, line) in group.Lines.Index())
                {
                    if (index == group.CurrentBuildAt) CurrentBuild(html, view);
                    if (!view.IsBag && index == group.OverTheLimitAt) OverTheLimit(html, view);
                    Row(html, view, line);
                }
                if (group.CurrentBuildAt == group.Lines.Count) CurrentBuild(html, view);
                html.Append("</tbody></table>");
            }
            html.Append("</details>\n");
        }
        if (view.LeftOutText is { } leftOut) html.Append("<p class=\"hint\">").Append(Encoded(leftOut)).Append("</p>\n");
        if (view.Ranking.Drops != null) html.Append("<p class=\"hint\">").Append(Encoded(RankingView.AssumptionsText)).Append("</p>\n");
    }

    private static void CurrentBuild(StringBuilder html, RankingView view)
    {
        html.Append("<tr class=\"base\"><td class=\"place\"></td><td class=\"main\"><b>").Append(RankingView.BaseLabel).Append("</b></td>");
        if (!view.IsBag) html.Append("<td class=\"slot\"></td><td class=\"replaces\"></td>");
        Values(html, view, view.Base);
        html.Append("<td class=\"num gain-cell\"></td>");
        foreach (var _ in view.Focus.OtherMeasures) html.Append("<td class=\"num gain-cell\"></td>");
        if (view.IsBag) FromBest(html, view, view.Base);
        html.Append("<td class=\"verdict\"></td><td class=\"link\">").Append(LinkTo(null)).Append("</td></tr>\n");
    }

    private static void OverTheLimit(StringBuilder html, RankingView view) =>
        html.Append("<tr class=\"over\"><td colspan=\"").Append(DroptimizerColumns + view.Focus.OtherMeasures.Count).Append("\">").Append(Encoded(view.OverTheLimitTitle)).Append("</td></tr>\n");

    private static void Values(StringBuilder html, RankingView view, RankRow row)
    {
        html.Append("<td class=\"num mean\">");
        foreach (var value in view.ValuesOf(row)) html.Append("<span>").Append(Encoded($"{value.Mean} {value.Unit}")).Append("</span>");
        html.Append("</td>");
    }

    private static void FromBest(StringBuilder html, RankingView view, RankRow row)
    {
        if (view.Best == null) return;
        if (view.FromBest(row) is { } behind) Gain(html, view.GainText(behind), view.MarginText(behind), behind.Verdict, RankingView.FromBestTitle);
        else html.Append("<td class=\"num gain-cell\"></td>");
    }

    private static void OtherGains(StringBuilder html, RankingView view, Func<RankMeasure, RankGain?> gainOf)
    {
        foreach (var measure in view.Focus.OtherMeasures)
        {
            if (gainOf(measure) is { } gain) Gain(html, view.GainText(gain), view.MarginText(gain), gain.Verdict, RankFocus.UnitOf(measure));
            else html.Append("<td class=\"num gain-cell\"></td>");
        }
    }

    private static void OtherGainHeads(StringBuilder html, RankingView view)
    {
        foreach (var measure in view.Focus.OtherMeasures) html.Append("<th class=\"num gain-cell\">").Append(RankFocus.UnitOf(measure)).Append(" gain</th>");
    }

    private static void TableStart(StringBuilder html, RankingView view)
    {
        html.Append("<table class=\"ranking\"><thead><tr><th class=\"place\">#</th><th>").Append(view.IsBag ? "Changed pieces" : "Item").Append("</th>");
        if (!view.IsBag) html.Append("<th class=\"slot\">Slot</th><th>Replaces</th>");
        html.Append("<th class=\"num mean\">Mean</th><th class=\"num gain-cell\">").Append(view.GainTitle).Append("</th>");
        OtherGainHeads(html, view);
        if (view.IsBag && view.Best != null) html.Append("<th class=\"num gain-cell\">").Append(RankingView.FromBestTitle).Append("</th>");
        html.Append("<th class=\"verdict\">Verdict</th><th class=\"link\"></th></tr></thead><tbody>\n");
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
        Values(html, view, line.Result);
        Gain(html, view.GainText(line.Result), view.MarginText(line.Result), view.Verdict(line.Result), view.GainTitle);
        OtherGains(html, view, m => view.GainOf(line.Result, m));
        if (view.IsBag) FromBest(html, view, line.Result);
        html.Append("<td class=\"verdict\"><span class=\"pill ").Append(ClassOf(view.Verdict(line.Result))).Append("\" data-tooltip=\"").Append(Encoded(view.VerdictTip(line.Result))).Append("\">")
            .Append(view.VerdictText(line.Result)).Append("</span>");
        if (line.TiesTheBest && view.Best != null) html.Append("<span class=\"tie\">").Append(RankingView.TieText).Append("</span>");
        if (view.LossText(line) is { } loss) html.Append("<span class=\"loses\">").Append(Encoded(loss)).Append("</span>");
        if (view.StageOf(line.Result) is { } stage) html.Append("<small data-tooltip=\"").Append(Encoded(stage.Tip)).Append("\">").Append(Encoded(stage.Name)).Append("</small>");
        html.Append("</td><td class=\"link\">").Append(line.HasReport ? LinkTo(line) : "").Append("</td></tr>\n");
    }

    private static void Changes(StringBuilder html, RankingView view, CustomizationSteps changes)
    {
        if (changes.Steps.Count == 0)
        {
            html.Append("<p>").Append(Encoded(view.NothingChangedText)).Append("</p>\n");
        }
        else
        {
            html.Append("<table><thead><tr><th>#</th><th>Removed</th><th>Added</th><th class=\"num\">").Append(view.GainTitle).Append("</th>");
            OtherGainHeads(html, view);
            html.Append("<th>Cost</th></tr></thead><tbody>\n");
            foreach (var (index, step) in changes.Steps.Index())
            {
                html.Append("<tr class=\"step\"><td class=\"place\">").Append(view.NumberText(index + 1)).Append("</td><td class=\"main\" data-label=\"Removed: \">").Append(Encoded(NamesOf(view, step.Difference.Removed)))
                    .Append("</td><td class=\"added\" data-label=\"Added: \">").Append(Encoded(NamesOf(view, step.Difference.Added))).Append("</td>");
                Gain(html, view.GainText(step), view.MarginText(step), 1, view.GainTitle);
                OtherGains(html, view, m => view.GainOf(step, m));
                html.Append("<td class=\"cost\">").Append(Encoded(view.CostText(step) ?? $"{RankingView.RandomRerollText}, {RankingView.RerollText(step.Reroll)}")).Append("</td></tr>\n");
            }
            html.Append("</tbody></table>\n");
        }
        if (view.Best is { } best)
        {
            html.Append("<p>Whole gain <strong class=\"").Append(ClassOf(view.Verdict(best.Result))).Append("\">").Append(Encoded(view.GainText(best.Result))).Append("</strong> <span class=\"margin\">± ")
                .Append(Encoded(view.MarginText(best.Result))).Append("</span> · ").Append(view.OtherGainsOf(best.Result) is { Count: > 0 } gains ? $"{Encoded(view.GainsText(gains))} · " : "").Append(LinkTo(null, "Report of the current build")).Append(best.HasReport ? $" · {LinkTo(best, "Report of the best build")}" : "").Append("</p>\n");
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

    private static void Gain(StringBuilder html, string gain, string margin, int verdict, string label) =>
        html.Append("<td class=\"").Append(NumberClass).Append(" gain-cell\" data-label=\"").Append(Encoded(label)).Append("\"><strong class=\"").Append(ClassOf(verdict)).Append("\">").Append(Encoded(gain)).Append("</strong><span class=\"margin\">± ")
            .Append(Encoded(margin)).Append("</span></td>");

    private static string LinkTo(RankingLine? line, string text = "View report") => $"<a href=\"#{FragmentOf(line)}\">{Encoded(text)}</a>";

    private static string ClassOf(int verdict) => verdict switch { > 0 => "gain", < 0 => "loss", _ => "same" };

    private static string Encoded(string text) => WebUtility.HtmlEncode(text);
}
