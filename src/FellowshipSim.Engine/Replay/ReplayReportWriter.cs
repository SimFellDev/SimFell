using System.Net;
using System.Text;

namespace FellowshipSim.Engine.Replay;

public static class ReplayReportWriter
{

    private const int SummaryFindings = 8;

    private const double FightDiffShare = 0.03;

    private const double AbilityDiffShare = 0.05;

    private const double ShownZeroDiff = 0.0005;

    internal const string OkClass = "ok", BadClass = "bad";

    private const double MegaSuffixScale = 1e6, KiloSuffixScale = 1e3;

    private const double ChartWidth = 1100, ChartHeight = 240, ChartLeft = 64, ChartRight = 12, ChartTop = 10, ChartBottom = 26;

    private const int ChartGridLines = 4;

    private const double ChartLabelGap = 6, ChartLabelCenter = 4;

    public static string Summary(ReplayResult result)
    {
        var summary = new StringBuilder();
        summary.AppendLine($"Replay {result.ReportCode} fight {result.FightId} ({result.FightName}) - {result.PlayerName} ({result.Hero})");
        summary.AppendLine(result.HaltedAt == null
            ? $"Replayed all {result.Steps.Count} steps: {result.PassedSteps} passed, {result.Steps.Count - result.PassedSteps} failed"
            : $"HALTED at step {result.HaltedAt.Index}/{result.TotalSteps} ({result.HaltedAt.AbilityName} @ {result.HaltedAt.Time:F3}s); {result.Steps.Count(s => s.Index < result.HaltedAt.Index)} steps passed before it");
        if (result.ForcedCasts.Count > 0) summary.AppendLine($"  casts forced to follow the log: {result.ForcedCasts.Count}");
        if (result.HaltedAt == null && result.PassedSteps < result.Steps.Count)
        {
            var first = result.Steps.First(s => !s.Passed);
            summary.AppendLine($"  first failing step: {first.Index} ({first.AbilityName} @ {first.Time:F3}s)");
        }
        var findings = ReplayFindings.From(result);
        foreach (var group in findings.GroupBy(f => f.Group))
        {
            summary.AppendLine($"  {group.Key}: {group.Count()} findings");
            foreach (var finding in group.Take(SummaryFindings))
            {
                var first = finding.Issues.Count > 0 ? $" (first at step {finding.Issues.Min(i => i.Step)})" : "";
                var impact = finding.Impact is { } share ? $"impact {share:0.00%}, " : "";
                var id = finding.Entity.Id > 0 ? $" ({finding.Entity.Id})" : "";
                summary.AppendLine($"      {finding.Name}{id}: {impact}{finding.Issues.Count} issues{first}: {finding.Headline}");
                foreach (var split in finding.Splits)
                {
                    summary.AppendLine($"          {split.Condition}: {split.RatioWith:F3} with (n={split.HitsWith}), {split.RatioWithout:F3} without (n={split.HitsWithout})");
                }
            }
            if (group.Count() > SummaryFindings) summary.AppendLine($"      and {group.Count() - SummaryFindings} more");
        }
        if (result.AllHits.Count > 0)
        {
            summary.AppendLine("  calibration (mean log/engine over matched hits; spread averages out to 1.000):");
            foreach (var row in Calibration(result))
            {
                summary.AppendLine($"    {row.Name,-26} {row.Id,8}  normal {Fmt(row.Normal)}  crit {Fmt(row.Crit)}");
            }
        }
        foreach (var issue in result.HaltIssues) summary.AppendLine($"  {issue}");
        summary.AppendLine($"  log hits matched: {result.MatchedLogHits}/{result.LogHits}; dealt by the replay: {result.LoggedHitsDealt}");
        return summary.ToString();
    }

    public static void Write(ReplayResult result, string path, string? navigation = null) => File.WriteAllText(path, Render(result, navigation));

    public static ReplayDamageTotals DamageTotals(ReplayResult result) =>
        new(result.EngineTotalDamage, result.LogDamage.Sum(d => d.UnblockedAmount));

    private static bool IsEngineHit(HitPair hit) => hit.Log == null || hit.LandedTime.HasValue;

    public static string RenderIndex(IReadOnlyList<IndexedFight> fights)
    {
        var html = new StringBuilder();
        html.Append(Head("Replay Reviews"));
        html.Append("<h1>Replay reviews</h1><div class=\"muted\">Every fight replayed through the engine (survey mode: the whole fight, casts follow the log). Click a fight for its full review.</div>");
        html.Append("<div class=\"panel scroll\"><table><thead><tr><th>Fight</th><th>Player</th><th>Report</th><th class=\"num\">Steps passed</th><th class=\"num\">Log hits matched</th><th class=\"num\">Log DPS</th><th class=\"num\">Engine DPS</th><th class=\"num\">Engine vs log</th><th class=\"num\">Forced casts</th></tr></thead><tbody>");
        foreach (var (result, file) in fights)
        {
            var (eng, log) = DamageTotals(result);
            var difference = log > 0 ? eng / log - 1 : 0;
            var dur = Math.Max(1, result.DurationSeconds);
            var cls = Math.Abs(difference) <= FightDiffShare ? "diff-ok" : "diff-bad";
            html.Append($"<tr><td><a href=\"{Html(file)}\">{Html(result.FightName)}</a></td><td>{Html(result.PlayerName)}</td><td>{Html(result.ReportCode)} #{result.FightId}</td>");
            html.Append($"<td class=\"num\">{result.PassedSteps} / {result.Steps.Count}</td><td class=\"num\">{(result.LogHits > 0 ? (double)result.MatchedLogHits / result.LogHits : 0):P1}</td>");
            html.Append($"<td class=\"num\">{log / dur:N0}</td><td class=\"num\">{eng / dur:N0}</td><td class=\"num {cls}\">{difference:+0.0%;-0.0%;0.0%}</td><td class=\"num\">{result.ForcedCasts.Count}</td></tr>");
        }
        html.Append("</tbody></table></div></main></body></html>");
        return html.ToString();
    }

    public sealed record CalibrationRow(string Name, int Id, RatioMean Normal, RatioMean Crit);

    public static IEnumerable<CalibrationRow> Calibration(ReplayResult result) =>
        result.AllHits.Where(h => h.Ratio.HasValue)
            .GroupBy(h => h.AbilityId)
            .Select(g => new CalibrationRow(g.First().AbilityName, g.Key, Mean(g.Where(h => !h.Crit)), Mean(g.Where(h => h.Crit))))
            .OrderByDescending(row => row.Normal.Count + row.Crit.Count);

    private static RatioMean Mean(IEnumerable<HitPair> hits)
    {
        var ratios = hits.Select(h => h.Ratio!.Value).ToList();
        return new RatioMean(ratios.Count, ratios.Count == 0 ? 0 : ratios.Average());
    }

    private static string Fmt(RatioMean ratio) => ratio.Count == 0 ? "     -      " : $"{ratio.Mean:F3} (n={ratio.Count,-4})";

    public static string Render(ReplayResult result, string? navigation = null)
    {
        var html = new StringBuilder();
        html.Append(Head("Replay Parity Review"));
        if (navigation != null) html.Append(navigation);
        return RenderBody(html, result);
    }

    internal static string Head(string title)
    {
        var html = new StringBuilder();
        html.Append("""
<!doctype html>
<html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
<title>Replay Parity Review</title>
<style>
@import url("https://fonts.googleapis.com/css2?family=Cinzel:wght@600;700&family=Inter:wght@400;500;600;700&display=swap");
:root{color-scheme:dark;--bg:#000000;--panel:#121215;--text:#ecedee;--muted:#a1a1aa;--line:#27272a;--row-line:#1e1e22;--row-hover:#18181c;--ok:#5fd69a;--ok-bg:rgba(95,214,154,.08);--bad:#f87191;--bad-bg:rgba(248,113,145,.1);--warn:#f5a524;--warn-bg:rgba(245,165,36,.1);--accent:#b08e58;--accent-text:#0f0f11;--heading:#d4af6e;--heading-font:Cinzel, Georgia, serif;--engine:#d4af6e;--log:#8ea2ff}
*{box-sizing:border-box}body{margin:0;background:var(--bg);color:var(--text);font:14px/1.45 Inter,system-ui,-apple-system,"Segoe UI",Roboto,sans-serif}
main{max-width:1180px;margin:0 auto;padding:24px 16px 64px}h1,h2,h3{font-family:var(--heading-font);color:var(--heading)}h1,h2{letter-spacing:.04em}h1{font-size:22px;margin:0 0 4px}h2{font-size:16px;margin:28px 0 10px}
h3{font-size:13px;letter-spacing:.08em;text-transform:uppercase;margin:20px 0 2px}
.muted{color:var(--muted)}.panel{background:var(--panel);border:1px solid var(--line);border-radius:12px;padding:14px 16px;margin:12px 0}
.halt{border-color:var(--bad);background:var(--bad-bg)}.done{border-color:var(--ok);background:var(--ok-bg)}
.tag{display:inline-block;font-size:11px;font-weight:600;padding:1px 7px;border-radius:999px;background:var(--line);margin-right:6px}
.tag.bad{background:var(--bad);color:var(--accent-text)}.ok{color:var(--ok)}.bad{color:var(--bad)}.warn{color:var(--warn)}
.scroll{overflow-x:auto}table{border-collapse:collapse;width:100%;font-size:13px;font-variant-numeric:tabular-nums}th,td{text-align:left;padding:7px 10px;border-bottom:1px solid var(--row-line);white-space:nowrap}
th{font-size:11px;color:var(--muted);font-weight:600;letter-spacing:.06em;text-transform:uppercase;border-bottom-color:var(--line)}td.num,th.num{text-align:right}tr.fail td{background:var(--bad-bg)}tr.skip td{color:var(--muted)}
details{margin:8px 0}summary{cursor:pointer;font-weight:600}ul{margin:6px 0;padding-left:20px}code{font-size:12px}
.grid{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:12px}
.chart{width:100%;height:auto;display:block}.chart text{fill:var(--muted);font-size:11px}.chart .axis{stroke:var(--line)}
.legend{display:flex;gap:16px;font-size:12px;color:var(--muted);margin-bottom:4px}.legend i{display:inline-block;width:14px;height:3px;vertical-align:middle;margin-right:6px}
td.diff-bad{color:var(--bad)}td.diff-ok{color:var(--ok)}tr.total td{font-weight:600;border-top:2px solid var(--line)}
.fightnav{display:flex;flex-wrap:wrap;gap:6px;margin:0 0 14px}.fightnav a{font-size:12px;padding:3px 9px;border:1px solid var(--line);border-radius:999px;color:var(--text);text-decoration:none;background:var(--panel)}
.fightnav a.cur{background:var(--accent);border-color:var(--accent);color:var(--accent-text)}a{color:var(--heading)}
button.state{font:inherit;font-size:12px;padding:1px 8px;border:1px solid var(--line);border-radius:6px;background:var(--panel);color:var(--heading);cursor:pointer}tr.state-row td{white-space:normal;background:var(--bg)}
td.wrap{white-space:normal;min-width:260px}
tr.finding{cursor:pointer}tr.finding:hover td,tr.finding.open td{background:var(--row-hover)}tr.finding td:first-child::before{content:"▸ ";color:var(--muted)}tr.finding.open td:first-child::before{content:"▾ "}
tr.finding-detail>td{white-space:normal;background:var(--bg);padding:10px 12px}
.timeline{display:block;width:100%;height:24px;margin-top:4px}.timeline rect{fill:var(--heading)}.timeline rect.track{fill:var(--line)}.timeline-axis{display:flex;justify-content:space-between;font-size:11px;margin-bottom:8px}
</style></head><body><main>
""");
        return html.ToString().Replace("<title>Replay Parity Review</title>", $"<title>{title}</title>");
    }

    private static string RenderBody(StringBuilder html, ReplayResult result)
    {
        html.Append($"<h1>Replay parity review</h1><div class=\"muted\">{Html(result.FightName)} · report {Html(result.ReportCode)} fight {result.FightId} · {Html(result.PlayerName)} ({Html(result.Hero)})</div>");

        if (result.HaltedAt != null)
        {
            html.Append($"<div class=\"panel halt\"><strong>Halted at step {result.HaltedAt.Index} of {result.TotalSteps}</strong> — {Html(result.HaltedAt.AbilityName)} at {result.HaltedAt.Time:F3}s. ");
            html.Append($"{result.Steps.Count(s => s.Index < result.HaltedAt.Index)} steps passed before it.<ul>");
            foreach (var issue in result.HaltIssues) html.Append($"<li><span class=\"tag bad\">{issue.Category}</span>step {issue.Step} @ {issue.Time:F3}s — {Html(issue.Message)}{Html(RangeText(issue))}</li>");
            html.Append("</ul></div>");
        }
        else
        {
            var cls = result.Completed ? "done" : "halt";
            html.Append($"<div class=\"panel {cls}\"><strong>Replayed all {result.Steps.Count} steps</strong> — {result.PassedSteps} passed, {result.Steps.Count - result.PassedSteps} failed.</div>");
        }

        html.Append($"<div class=\"muted\">Log hits matched by the engine: {result.MatchedLogHits:N0} of {result.LogHits:N0}</div>");
        if (result.ForcedCasts.Count > 0)
        {
            html.Append($"<details class=\"panel\"><summary>{result.ForcedCasts.Count} casts forced to follow the log (the engine would have refused them)</summary><ul>");
            foreach (var forced in result.ForcedCasts) html.Append($"<li>{Html(forced)}</li>");
            html.Append("</ul></details>");
        }
        RenderDamageOverview(html, result);
        var findings = ReplayFindings.From(result);
        var exampleSteps = FindingsSection.Render(html, findings, result);
        if (result.HaltedAt != null) exampleSteps.Add(result.HaltedAt.Index);

        var detailed = result.Steps.Where(s => exampleSteps.Contains(s.Index)).ToList();
        if (detailed.Count > 0)
        {
            html.Append($"<details class=\"panel\"><summary>Steps of the examples ({detailed.Count:N0})</summary>");
            foreach (var step in detailed) RenderStepDetail(html, step, open: step.Index == result.HaltedAt?.Index);
            html.Append("</details>");
        }

        html.Append("<h2>All steps</h2><div class=\"panel scroll\"><table><thead><tr><th class=\"num\">#</th><th class=\"num\">Time</th><th>Action</th><th>Ability</th><th class=\"num\">Enemies</th><th class=\"num\">Hits</th><th class=\"num\">Log dmg / engine</th><th>State</th><th>Result</th></tr></thead><tbody>");
        foreach (var step in result.Steps)
        {
            var matched = step.Hits.Where(h => h.Log != null && h.LandedTime.HasValue).ToList();
            var engineSum = matched.Sum(h => h.EngineAmount);
            var logSum = matched.Sum(h => h.Log!.UnblockedAmount);
            var stateOk = step.Resources.All(c => c.Matches) && step.Auras.All(a => a.Matches);
            var cls = !step.Passed ? "fail" : !step.Modeled ? "skip" : "";
            var index = exampleSteps.Contains(step.Index) ? $"<a href=\"#step-{step.Index}\">{step.Index}</a>" : step.Index.ToString();
            html.Append($"<tr class=\"{cls}\"><td class=\"num\">{index}</td><td class=\"num\">{step.Time:F3}</td><td>{Html(step.Kind)}</td><td>{Html(step.AbilityName)}</td><td class=\"num\">{step.ActiveEnemies}</td>");
            html.Append($"<td class=\"num\">{matched.Count}/{step.Hits.Count}</td><td class=\"num\">{(engineSum > 0 ? (logSum / engineSum).ToString("F3") : "—")}</td>");
            html.Append($"<td>{(stateOk ? $"<span class={OkClass}>match</span>" : $"<span class={BadClass}>differs</span>")}</td>");
            html.Append($"<td>{(!step.Modeled ? "skipped (no model)" : step.Passed ? $"<span class={OkClass}>pass</span>" : $"<span class={BadClass}>{step.Issues.Count} issue(s)</span>")}</td></tr>");
        }
        html.Append("</tbody></table></div>");

        html.Append("<h2>Coverage</h2><div class=\"grid\">");
        RenderCounts(html, "Abilities the engine does not model (skipped)", result.UnmodeledAbilities, "casts");
        RenderCounts(html, "Player auras in the log with no engine model (not checked)", result.UntrackedLogAuras, "steps active");
        RenderCounts(html, "Auras from other players on the player (no engine effect)", result.UnmodeledExternalAuras, "applications");
        html.Append("</div>");

        if (result.ProcStats.Count > 0)
        {
            html.Append("<h2>Proc rolls</h2><div class=\"panel scroll\"><table><thead><tr><th>Proc</th><th class=\"num\">Rolls</th><th class=\"num\">Expected procs</th><th class=\"num\">Log procs</th></tr></thead><tbody>");
            foreach (var proc in result.ProcStats) html.Append($"<tr><td>{Html(proc.Key)}</td><td class=\"num\">{proc.Rolls}</td><td class=\"num\">{proc.ExpectedProcs:F1}</td><td class=\"num\">{proc.Procs}</td></tr>");
            html.Append("</tbody></table><div class=\"muted\">Expected procs is the sum of the engine's chances; a large gap to the log count means the proc chance or its trigger is wrong.</div></div>");
        }

        RenderHealth(html, HealthMeasure.From(result));

        html.Append("</main></body></html>");
        return html.ToString();
    }

    private static void RenderHealth(StringBuilder html, HealthMeasure.Tables tables)
    {
        if (tables.Taken.Count == 0 && tables.Healing.Count == 0 && tables.Absorbs.Count == 0) return;
        string Cal(double calibration, double value, double total)
        {
            if (value <= 0) return "<td class=\"num\">-</td>";
            var targeted = total > 0 && value >= HealthMeasure.TargetShare * total;
            var cls = !targeted ? "" : HealthMeasure.OnTarget(calibration) ? " diff-ok" : " diff-bad";
            return $"<td class=\"num{cls}\">{calibration:F3}</td>";
        }

        if (tables.Taken.Count > 0)
        {
            var total = tables.Taken.Sum(r => r.LogAmount);
            html.Append("<h2>Damage taken</h2><div class=\"panel scroll\"><table><thead><tr><th>Ability</th><th class=\"num\">ID</th><th class=\"num\">Hits</th>");
            html.Append("<th class=\"num\">Compared</th><th class=\"num\">Sum broken</th><th class=\"num\">Log mitigated</th><th class=\"num\">Engine mitigated</th>");
            html.Append("<th class=\"num\">Log absorbed</th><th class=\"num\">Engine absorbed</th><th class=\"num\">Log amount</th><th class=\"num\">Engine amount</th>");
            html.Append("<th class=\"num\">Share</th><th class=\"num\">Calibration</th><th class=\"num\">Within 2%</th></tr></thead><tbody>");
            foreach (var row in tables.Taken)
            {
                html.Append($"<tr><td>{Html(row.Name)}</td><td class=\"num\">{row.Id}</td><td class=\"num\">{row.Hits:N0}</td><td class=\"num\">{row.Compared:N0}</td><td class=\"num\">{row.SumBroken:N0}</td>");
                html.Append($"<td class=\"num\">{row.LogMitigated:N0}</td><td class=\"num\">{row.EngineMitigated:N0}</td><td class=\"num\">{row.LogAbsorbed:N0}</td><td class=\"num\">{row.EngineAbsorbed:N0}</td>");
                html.Append($"<td class=\"num\">{row.LogAmount:N0}</td><td class=\"num\">{row.EngineAmount:N0}</td><td class=\"num\">{(total > 0 ? row.LogAmount / total : 0):P1}</td>");
                html.Append($"{Cal(row.Calibration, row.LogAmount, total)}<td class=\"num\">{row.WithinTwoPercent:N0}</td></tr>");
            }
            html.Append("</tbody></table></div>");
            html.Append("<div class=\"muted\">Each logged hit on the hero goes through the engine's damage taken formula with the log's unmitigated amount and outcome. The log's amount has its overkill; compared hits are those whose log has unmitigated = amount + mitigated + absorbed. Calibration is the engine's amount over the log's.</div>");

            html.Append("<h2>Outcomes</h2><div class=\"panel scroll\"><table><thead><tr><th>Outcome</th><th class=\"num\">Log count</th><th class=\"num\">Engine expected</th></tr></thead><tbody>");
            foreach (var row in tables.Outcomes) html.Append($"<tr><td>{Html(row.Outcome)}</td><td class=\"num\">{row.LogCount:N0}</td><td class=\"num\">{row.ExactExpected:N1}</td></tr>");
            html.Append("</tbody></table><div class=\"muted\">Engine expected is the sum of each hit's chance of the outcome.</div></div>");
        }

        if (tables.Healing.Count > 0)
        {
            var total = tables.Healing.Sum(r => r.LogRaw);
            html.Append("<h2>Healing</h2><div class=\"panel scroll\"><table><thead><tr><th>Heal</th><th class=\"num\">ID</th><th class=\"num\">Log heals</th><th class=\"num\">Engine heals</th>");
            html.Append("<th class=\"num\">Pairs</th><th class=\"num\">Log raw</th><th class=\"num\">Engine raw</th><th class=\"num\">Calibration</th><th class=\"num\">Log crits</th>");
            html.Append("<th class=\"num\">Engine crits</th><th class=\"num\">Within spread</th><th class=\"num\">Log amount</th><th class=\"num\">Engine amount</th>");
            html.Append("<th class=\"num\">Log overheal</th><th class=\"num\">Engine overheal</th></tr></thead><tbody>");
            foreach (var row in tables.Healing)
            {
                html.Append($"<tr><td>{Html(row.Name)}</td><td class=\"num\">{row.Id}</td><td class=\"num\">{row.LogHeals:N0}</td><td class=\"num\">{row.EngineHeals:N0}</td><td class=\"num\">{row.Paired:N0}</td>");
                html.Append($"<td class=\"num\">{row.LogRaw:N0}</td><td class=\"num\">{row.EngineRaw:N0}</td>{Cal(row.Calibration, row.LogRaw, total)}<td class=\"num\">{row.LogCrits:N0}</td>");
                html.Append($"<td class=\"num\">{row.EngineCrits:N0}</td><td class=\"num\">{row.WithinSpread:N0}</td><td class=\"num\">{row.LogAmount:N0}</td><td class=\"num\">{row.EngineAmount:N0}</td>");
                html.Append($"<td class=\"num\">{row.LogOverheal:N0}</td><td class=\"num\">{row.EngineOverheal:N0}</td></tr>");
            }
            html.Append("</tbody></table></div>");
            html.Append("<div class=\"muted\">Raw is amount + overheal over the pairs of an engine heal and its log heal; amount and overheal are over every heal.</div>");
        }

        if (tables.Absorbs.Count > 0)
        {
            var total = tables.Absorbs.Where(r => r.ByHero).Sum(r => r.LogApplied);
            html.Append("<h2>Absorbs</h2><div class=\"panel scroll\"><table><thead><tr><th>Absorb</th><th class=\"num\">ID</th><th>Caster</th><th class=\"num\">Log applications</th>");
            html.Append("<th class=\"num\">Engine applications</th><th class=\"num\">Log applied</th><th class=\"num\">Engine applied</th><th class=\"num\">Calibration</th>");
            html.Append("<th class=\"num\">Log absorbed</th><th class=\"num\">Engine absorbed</th></tr></thead><tbody>");
            foreach (var row in tables.Absorbs)
            {
                html.Append($"<tr><td>{Html(row.Name)}</td><td class=\"num\">{row.Id}</td><td>{(row.ByHero ? "hero" : "other")}</td><td class=\"num\">{row.LogApplications:N0}</td>");
                html.Append($"<td class=\"num\">{row.EngineApplications:N0}</td><td class=\"num\">{row.LogApplied:N0}</td><td class=\"num\">{row.EngineApplied:N0}</td>");
                html.Append($"{(row.ByHero ? Cal(row.Calibration, row.LogApplied, total) : "<td class=\"num\">-</td>")}<td class=\"num\">{row.LogAbsorbed:N0}</td><td class=\"num\">{row.EngineAbsorbed:N0}</td></tr>");
            }
            html.Append("</tbody></table></div>");
            html.Append("<div class=\"muted\">An absorb of another caster's on the hero has the log's amount and takes the log's part of each hit.</div>");
        }

        var health = tables.Health;
        html.Append("<h2>Health</h2><div class=\"grid\">");
        html.Append($"<div class=\"panel\"><div class=\"muted\">Readings</div><strong>{health.Readings:N0}</strong></div>");
        html.Append($"<div class=\"panel\"><div class=\"muted\">Corrections (share of {health.HitsTaken:N0} hits taken)</div><strong class=\"{(tables.HealthOnTarget() ? OkClass : BadClass)}\">{health.Corrections:N0}</strong> · {health.CorrectionShare:P1}</div>");
        html.Append($"<div class=\"panel\"><div class=\"muted\">Mean health share, engine less log</div><strong>{health.MeanShareDifference:+0.000;-0.000;0.000}</strong> · absolute {health.MeanAbsoluteShareDifference:F3}</div>");
        html.Append($"<div class=\"panel\"><div class=\"muted\">Max health, engine over log</div><strong>{health.MeanMaxHealthRatio:F3}</strong></div></div>");
    }

    private const double DpsWindowSeconds = 10.0;

    private static void RenderDamageOverview(StringBuilder html, ReplayResult result)
    {
        var engineHits = result.AllHits.Where(IsEngineHit).ToList();
        var duration = Math.Max(result.DurationSeconds,
            Math.Max(result.LogDamage.Select(d => d.Time).DefaultIfEmpty(0).Max(), engineHits.Select(h => h.LandedTime ?? h.EngineTime).DefaultIfEmpty(0).Max()));
        if (duration <= 0) return;
        var bins = (int)Math.Ceiling(duration);

        double[] Bin(IEnumerable<TimedAmount> hits)
        {
            var values = new double[bins];
            foreach (var (time, amount) in hits) values[Math.Clamp((int)time, 0, bins - 1)] += amount;
            return values;
        }
        var logBins = Bin(result.LogDamage.Select(d => new TimedAmount(d.Time, d.UnblockedAmount)));
        var engBins = Bin(engineHits.Select(h => new TimedAmount(h.LandedTime ?? h.EngineTime, h.EngineAmount)));

        double[] Cumulative(double[] values)
        {
            var totals = new double[values.Length];
            var sum = 0.0;
            for (var i = 0; i < values.Length; i++) totals[i] = sum += values[i];
            return totals;
        }
        double[] Rolling(double[] values)
        {
            var window = (int)DpsWindowSeconds;
            var averages = new double[values.Length];
            var sum = 0.0;
            for (var i = 0; i < values.Length; i++)
            {
                sum += values[i];
                if (i >= window) sum -= values[i - window];
                averages[i] = sum / Math.Min(window, i + 1);
            }
            return averages;
        }

        var logTotal = logBins.Sum();
        var engTotal = engBins.Sum();
        html.Append("<h2>Damage overview</h2>");
        html.Append($"<div class=\"grid\"><div class=\"panel\"><div class=\"muted\">Log damage</div><strong>{logTotal:N0}</strong> · {logTotal / duration:N0} DPS</div>");
        html.Append($"<div class=\"panel\"><div class=\"muted\">Engine damage (average rolls of every engine hit)</div><strong>{engTotal:N0}</strong> · {engTotal / duration:N0} DPS</div>");
        html.Append($"<div class=\"panel\"><div class=\"muted\">Engine vs log</div><strong>{(logTotal > 0 ? engTotal / logTotal - 1 : 0):+0.0%;-0.0%;0.0%}</strong> over {duration:F0}s</div></div>");

        html.Append("<div class=\"panel\"><div class=\"legend\"><span><i style=\"background:var(--log)\"></i>Log</span><span><i style=\"background:var(--engine)\"></i>Engine</span></div>");
        html.Append("<strong>Damage done</strong>");
        Chart(html, Cumulative(logBins), Cumulative(engBins), duration);
        html.Append($"<strong>DPS</strong> <span class=\"muted\">({DpsWindowSeconds:F0}s)</span>");
        Chart(html, Rolling(logBins), Rolling(engBins), duration);
        html.Append("</div>");

        RenderAbilityBreakdown(html, result, engineHits, duration);
    }

    private static void Chart(StringBuilder html, double[] log, double[] engine, double duration)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        var max = Math.Max(log.DefaultIfEmpty(0).Max(), engine.DefaultIfEmpty(0).Max());
        if (max <= 0) max = 1;
        double PlotX(double time) => ChartLeft + (ChartWidth - ChartLeft - ChartRight) * time / Math.Max(1, log.Length - 1);
        double PlotY(double value) => ChartTop + (ChartHeight - ChartTop - ChartBottom) * (1 - value / max);
        string Coordinate(double value) => value.ToString("F1", inv);
        string Points(double[] values) => string.Join(" ", values.Select((y, i) => $"{Coordinate(PlotX(i))},{Coordinate(PlotY(y))}"));

        html.Append($"<svg class=\"chart\" viewBox=\"0 0 {ChartWidth} {ChartHeight}\" role=\"img\">");
        for (var g = 0; g <= ChartGridLines; g++)
        {
            var value = max * g / ChartGridLines;
            html.Append($"<line class=\"axis\" x1=\"{ChartLeft}\" x2=\"{ChartWidth - ChartRight}\" y1=\"{Coordinate(PlotY(value))}\" y2=\"{Coordinate(PlotY(value))}\"/>");
            html.Append($"<text x=\"{ChartLeft - ChartLabelGap}\" y=\"{Coordinate(PlotY(value) + ChartLabelCenter)}\" text-anchor=\"end\">{Short(value)}</text>");
        }
        for (var t = 0; t <= duration; t += SimTime.SecondsPerMinute)
        {
            html.Append($"<text x=\"{Coordinate(PlotX(t))}\" y=\"{ChartHeight - ChartLabelGap}\" text-anchor=\"middle\">{t / SimTime.SecondsPerMinute}:00</text>");
        }
        html.Append($"<polyline fill=\"none\" stroke=\"var(--log)\" stroke-width=\"1.6\" points=\"{Points(log)}\"/>");
        html.Append($"<polyline fill=\"none\" stroke=\"var(--engine)\" stroke-width=\"1.6\" points=\"{Points(engine)}\"/>");
        html.Append("</svg>");
    }

    private static string Short(double value) => value >= MegaSuffixScale ? $"{value / MegaSuffixScale:0.#}M" : value >= KiloSuffixScale ? $"{value / KiloSuffixScale:0.#}k" : $"{value:0}";

    private static void RenderAbilityBreakdown(StringBuilder html, ReplayResult result, List<HitPair> engineHits, double duration)
    {
        var ids = result.LogDamage.Select(d => d.AbilityId).Union(engineHits.Select(h => h.AbilityId)).Distinct();
        var rows = ids.Select(id =>
        {
            var abilityLogHits = result.LogDamage.Where(d => d.AbilityId == id).ToList();
            var abilityEngineHits = engineHits.Where(h => h.AbilityId == id).ToList();
            var name = abilityLogHits.FirstOrDefault()?.AbilityName ?? abilityEngineHits.First().AbilityName;
            return new AbilityRow(id, name,
                abilityLogHits.Sum(d => d.UnblockedAmount), abilityEngineHits.Sum(h => h.EngineAmount),
                abilityLogHits.Count, abilityEngineHits.Count,
                abilityLogHits.Count(d => d.Crit), abilityEngineHits.Count(h => h.Crit),
                result.LogCasts.GetValueOrDefault(name), result.EngineCasts.GetValueOrDefault(name));
        }).OrderByDescending(x => x.LogDmg).ToList();
        var logTotal = rows.Sum(x => x.LogDmg);
        var engTotal = rows.Sum(x => x.EngDmg);

        string Diff(double eng, double log)
        {
            if (log <= 0) return "<td class=\"num\">-</td>";
            var difference = eng / log - 1;
            return $"<td class=\"num {(Math.Abs(difference) <= AbilityDiffShare ? "diff-ok" : "diff-bad")}\">{(Math.Abs(difference) < ShownZeroDiff ? 0 : difference):+0.0%;-0.0%;0.0%}</td>";
        }
        string Pct(int count, int of) => of == 0 ? "-" : $"{(double)count / of:P1}";
        string Avg(double dmg, int count) => count == 0 ? "-" : $"{dmg / count:N0}";
        string Casts(int count) => count == 0 ? "-" : count.ToString();

        html.Append("<h2>Damage by ability</h2><div class=\"panel scroll\"><table><thead><tr>");
        html.Append("<th>Ability</th><th class=\"num\">ID</th><th class=\"num\">Log damage</th><th class=\"num\">Engine damage</th><th class=\"num\">Diff</th><th class=\"num\">Share</th>");
        html.Append("<th class=\"num\">Log DPS</th><th class=\"num\">Engine DPS</th><th class=\"num\">Log hits</th><th class=\"num\">Engine hits</th>");
        html.Append("<th class=\"num\">Log crit</th><th class=\"num\">Engine crit</th><th class=\"num\">Log avg hit</th><th class=\"num\">Engine avg hit</th>");
        html.Append("<th class=\"num\">Log casts</th><th class=\"num\">Engine casts</th></tr></thead><tbody>");
        foreach (var row in rows)
        {
            html.Append($"<tr><td>{Html(row.Name)}</td><td class=\"num\">{row.Id}</td><td class=\"num\">{row.LogDmg:N0}</td><td class=\"num\">{row.EngDmg:N0}</td>{Diff(row.EngDmg, row.LogDmg)}");
            html.Append($"<td class=\"num\">{(logTotal > 0 ? row.LogDmg / logTotal : 0):P1}</td><td class=\"num\">{row.LogDmg / duration:N0}</td><td class=\"num\">{row.EngDmg / duration:N0}</td>");
            html.Append($"<td class=\"num\">{row.LogHits:N0}</td><td class=\"num\">{row.EngHits:N0}</td><td class=\"num\">{Pct(row.LogCrits, row.LogHits)}</td><td class=\"num\">{Pct(row.EngCrits, row.EngHits)}</td>");
            html.Append($"<td class=\"num\">{Avg(row.LogDmg, row.LogHits)}</td><td class=\"num\">{Avg(row.EngDmg, row.EngHits)}</td><td class=\"num\">{Casts(row.LogCasts)}</td><td class=\"num\">{Casts(row.EngCasts)}</td></tr>");
        }
        html.Append($"<tr class=\"total\"><td>Total</td><td></td><td class=\"num\">{logTotal:N0}</td><td class=\"num\">{engTotal:N0}</td>{Diff(engTotal, logTotal)}<td class=\"num\">100%</td>");
        html.Append($"<td class=\"num\">{logTotal / duration:N0}</td><td class=\"num\">{engTotal / duration:N0}</td><td class=\"num\">{rows.Sum(x => x.LogHits):N0}</td><td class=\"num\">{rows.Sum(x => x.EngHits):N0}</td>");
        html.Append($"<td class=\"num\">{Pct(rows.Sum(x => x.LogCrits), rows.Sum(x => x.LogHits))}</td><td class=\"num\">{Pct(rows.Sum(x => x.EngCrits), rows.Sum(x => x.EngHits))}</td><td></td><td></td><td></td><td></td></tr>");
        html.Append("</tbody></table></div>");
        html.Append("<div class=\"muted\">Engine crits follow the log for matched hits (the replay takes crits from the log); engine damage is the average roll, before the ±10% spread. Log damage is before absorbs and blocks.</div>");
    }

    private static void RenderStepDetail(StringBuilder html, ReplayStep step, bool open)
    {
        var status = !step.Modeled ? "skipped" : step.Passed ? $"<span class={OkClass}>pass</span>" : $"<span class={BadClass}>{step.Issues.Count} issue(s)</span>";
        html.Append($"<details class=\"panel\" id=\"step-{step.Index}\"{(open ? " open" : "")}><summary>Step {step.Index} · {step.Time:F3}s · {Html(step.Kind)} {Html(step.AbilityName)}{(step.Target != null ? $" → {Html(step.Target)}" : "")} · {status}</summary>");
        if (step.Note != null) html.Append($"<p class=\"muted\">{Html(step.Note)}</p>");
        if (step.Issues.Count > 0)
        {
            html.Append("<ul>");
            foreach (var issue in step.Issues) html.Append($"<li><span class=\"tag bad\">{issue.Category}</span>@ {issue.Time:F3}s — {Html(issue.Message)}{Html(RangeText(issue))}</li>");
            html.Append("</ul>");
        }

        html.Append("<div class=\"grid\">");
        if (step.Resources.Count > 0)
        {
            html.Append("<div><strong>Pre-cast resources</strong><table><tr><th>Resource</th><th class=num>Engine</th><th class=num>Log</th></tr>");
            foreach (var resource in step.Resources) html.Append($"<tr><td>{Html(resource.Resource)}</td><td class=num>{resource.Engine:0.##}</td><td class=\"num {(resource.Matches ? OkClass : BadClass)}\">{resource.Log:0.##}</td></tr>");
            html.Append("</table></div>");
        }
        if (step.Auras.Count > 0)
        {
            html.Append("<div><strong>Pre-cast tracked auras (stacks)</strong><table><tr><th>Aura</th><th class=num>Engine</th><th class=num>Log</th></tr>");
            foreach (var aura in step.Auras) html.Append($"<tr><td>{Html(aura.Aura)}</td><td class=num>{aura.EngineStacks}</td><td class=\"num {(aura.Matches ? OkClass : BadClass)}\">{aura.LogStacks}</td></tr>");
            html.Append("</table></div>");
        }
        html.Append("<div><strong>Context</strong><div class=\"muted\">");
        html.Append($"Active enemies: {step.ActiveEnemies}<br>");
        html.Append($"Engine haste {step.EngineHaste:P2}{(step.HasteSources.Count > 0 ? " from " + Html(string.Join("; ", step.HasteSources)) : "")}<br>");
        if (step.UntrackedLogAuras.Count > 0) html.Append($"Untracked log auras: {Html(string.Join(", ", step.UntrackedLogAuras))}<br>");
        if (step.ExternalAurasOnPlayer.Count > 0) html.Append($"Auras from others: {Html(string.Join(", ", step.ExternalAurasOnPlayer))}");
        html.Append("</div></div></div>");

        if (step.Hits.Count > 0)
        {
            html.Append("<div class=\"scroll\"><table><thead><tr><th class=num>Engine t</th><th class=num>Log t</th><th>Ability</th><th>Target</th><th>Crit</th><th class=num>Engine avg</th><th class=num>Expected low</th><th class=num>Expected high</th><th class=num>Log</th><th class=num>Deviation</th></tr></thead><tbody>");
            foreach (var hit in step.Hits)
            {
                var bad = !hit.WithinRange;
                html.Append($"<tr class=\"{(bad ? "fail" : "")}\"><td class=num>{hit.EngineTime:F3}</td><td class=num>{(hit.Log != null ? hit.Log.Time.ToString("F3") : "—")}</td><td>{Html(hit.AbilityName)}</td><td>{Html(hit.Target?.ToString() ?? "")}</td>");
                html.Append($"<td>{(hit.Log == null ? $"({hit.CritChance:P0})" : hit.Crit ? "crit" : "")}</td><td class=num>{hit.EngineAmount:F0}</td><td class=num>{hit.ExpectedLow:F0}</td><td class=num>{hit.ExpectedHigh:F0}</td>");
                html.Append($"<td class=num>{(hit.Log != null ? Html(hit.Log.ComparedAmountText()) : "none")}</td><td class=num>{(hit.Deviation == 0 ? "—" : hit.Deviation.ToString("+0;-0"))}</td></tr>");
            }
            html.Append("</tbody></table></div>");
        }
        html.Append("</details>");
    }

    private static string RangeText(ReplayIssue issue) =>
        issue.Expected is { } expected
            ? $" (expected {expected}, observed {(issue.Observed is { } observed ? ExpectedRange.Format(observed, expected.Unit) : "none")}{(issue.Deviation is { } deviation ? $", deviation {DeviationText(deviation, expected.Unit)}" : "")})"
            : "";

    private static string DeviationText(double deviation, string unit) => (deviation > 0 ? "+" : "") + ExpectedRange.Format(deviation, unit);

    private static void RenderCounts(StringBuilder html, string title, Dictionary<string, int> counts, string unit)
    {
        html.Append($"<div class=\"panel\"><strong>{Html(title)}</strong>");
        if (counts.Count == 0)
        {
            html.Append("<div class=\"muted\">None</div></div>");
            return;
        }
        html.Append("<ul>");
        foreach (var (name, count) in counts.OrderByDescending(kv => kv.Value)) html.Append($"<li>{Html(name)} <span class=\"muted\">({count} {unit})</span></li>");
        html.Append("</ul></div>");
    }

    private static string Html(string text) => WebUtility.HtmlEncode(text);

    public readonly record struct IndexedFight(ReplayResult Result, string File);

    public readonly record struct RatioMean(int Count, double Mean);

    private readonly record struct TimedAmount(double Time, double Amount);

    private readonly record struct AbilityRow(int Id, string Name, double LogDmg, double EngDmg, int LogHits, int EngHits, int LogCrits, int EngCrits,
        int LogCasts, int EngCasts);
}
