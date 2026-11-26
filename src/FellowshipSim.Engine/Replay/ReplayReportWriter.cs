using System.Net;
using System.Text;

namespace FellowshipSim.Engine.Replay;

/// <summary>Renders a <see cref="ReplayResult"/> as a self-contained HTML review page and a short text summary.</summary>
public static class ReplayReportWriter
{

    private const int SummaryFindings = 8;

    public static string Summary(ReplayResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Replay {r.ReportCode} fight {r.FightId} ({r.FightName}) - {r.PlayerName} ({r.Hero})");
        sb.AppendLine(r.HaltedAt == null
            ? $"Replayed all {r.Steps.Count} steps: {r.PassedSteps} passed, {r.Steps.Count - r.PassedSteps} failed"
            : $"HALTED at step {r.HaltedAt.Index}/{r.TotalSteps} ({r.HaltedAt.AbilityName} @ {r.HaltedAt.Time:F3}s); {r.Steps.Count(s => s.Index < r.HaltedAt.Index)} steps passed before it");
        if (r.ForcedCasts.Count > 0) sb.AppendLine($"  casts forced to follow the log: {r.ForcedCasts.Count}");
        if (r.HaltedAt == null && r.PassedSteps < r.Steps.Count)
        {
            var first = r.Steps.First(s => !s.Passed);
            sb.AppendLine($"  first failing step: {first.Index} ({first.AbilityName} @ {first.Time:F3}s)");
        }
        var findings = ReplayFindings.From(r);
        foreach (var group in findings.GroupBy(f => f.Group))
        {
            sb.AppendLine($"  {group.Key}: {group.Count()} findings");
            foreach (var f in group.Take(SummaryFindings))
            {
                string first = f.Issues.Count > 0 ? $" (first at step {f.Issues.Min(i => i.Step)})" : "";
                string impact = f.Impact is { } share ? $"impact {share:0.00%}, " : "";
                string id = f.Entity.Id > 0 ? $" ({f.Entity.Id})" : "";
                sb.AppendLine($"      {f.Name}{id}: {impact}{f.Issues.Count} issues{first}: {f.Headline}");
                foreach (var split in f.Splits)
                {
                    sb.AppendLine($"          {split.Condition}: {split.RatioWith:F3} with (n={split.HitsWith}), {split.RatioWithout:F3} without (n={split.HitsWithout})");
                }
            }
            if (group.Count() > SummaryFindings) sb.AppendLine($"      and {group.Count() - SummaryFindings} more");
        }
        if (r.AllHits.Count > 0)
        {
            sb.AppendLine("  calibration (mean log/engine over matched hits; spread averages out to 1.000):");
            foreach (var row in Calibration(r))
            {
                sb.AppendLine($"    {row.Name,-26} {row.Id,8}  normal {Fmt(row.Normal)}  crit {Fmt(row.Crit)}");
            }
        }
        foreach (var i in r.HaltIssues) sb.AppendLine($"  {i}");
        sb.AppendLine($"  log hits matched: {r.MatchedLogHits}/{r.LogHits}; dealt by the replay: {r.LoggedHitsDealt}");
        return sb.ToString();
    }

    public static void Write(ReplayResult r, string path, string? navigation = null) => File.WriteAllText(path, Render(r, navigation));

    /// <summary>
    /// Engine and log damage totals of a replay: <see cref="ReplayResult.EngineTotalDamage"/> and the log hits' damage
    /// before absorbs and blocks (what the replay deals).
    /// </summary>
    public static (double Engine, double Log) DamageTotals(ReplayResult r) =>
        (r.EngineTotalDamage, r.LogDamage.Sum(d => d.UnblockedAmount));

    /// <summary>True for an engine hit; false for a log hit no engine hit matched.</summary>
    private static bool IsEngineHit(HitPair h) => h.Log == null || h.LandedTime.HasValue;

    /// <summary>An index page linking the review page of every replayed fight, with headline numbers.</summary>
    public static string RenderIndex(IReadOnlyList<(ReplayResult Result, string File)> fights)
    {
        var sb = new StringBuilder();
        sb.Append(Head("Replay Reviews"));
        sb.Append("<h1>Replay reviews</h1><div class=\"muted\">Every fight replayed through the engine (survey mode: the whole fight, casts follow the log). Click a fight for its full review.</div>");
        sb.Append("<div class=\"panel scroll\"><table><thead><tr><th>Fight</th><th>Player</th><th>Report</th><th class=\"num\">Steps passed</th><th class=\"num\">Log hits matched</th><th class=\"num\">Log DPS</th><th class=\"num\">Engine DPS</th><th class=\"num\">Engine vs log</th><th class=\"num\">Forced casts</th></tr></thead><tbody>");
        foreach (var (r, file) in fights)
        {
            var (eng, log) = DamageTotals(r);
            double d = log > 0 ? eng / log - 1 : 0;
            double dur = Math.Max(1, r.DurationSeconds);
            string cls = Math.Abs(d) <= 0.03 ? "diff-ok" : "diff-bad";
            sb.Append($"<tr><td><a href=\"{E(file)}\">{E(r.FightName)}</a></td><td>{E(r.PlayerName)}</td><td>{E(r.ReportCode)} #{r.FightId}</td>");
            sb.Append($"<td class=\"num\">{r.PassedSteps} / {r.Steps.Count}</td><td class=\"num\">{(r.LogHits > 0 ? (double)r.MatchedLogHits / r.LogHits : 0):P1}</td>");
            sb.Append($"<td class=\"num\">{log / dur:N0}</td><td class=\"num\">{eng / dur:N0}</td><td class=\"num {cls}\">{d:+0.0%;-0.0%;0.0%}</td><td class=\"num\">{r.ForcedCasts.Count}</td></tr>");
        }
        sb.Append("</tbody></table></div></main></body></html>");
        return sb.ToString();
    }

    public sealed record CalibrationRow(string Name, int Id, (int N, double Mean) Normal, (int N, double Mean) Crit);

    /// <summary>Per damage ID: mean log/engine ratio of matched hits, separately for normal hits and crits.</summary>
    public static IEnumerable<CalibrationRow> Calibration(ReplayResult r) =>
        r.AllHits.Where(h => h.Ratio.HasValue)
            .GroupBy(h => h.AbilityId)
            .Select(g => new CalibrationRow(g.First().AbilityName, g.Key, Mean(g.Where(h => !h.Crit)), Mean(g.Where(h => h.Crit))))
            .OrderByDescending(row => row.Normal.N + row.Crit.N);

    private static (int, double) Mean(IEnumerable<HitPair> hits)
    {
        var ratios = hits.Select(h => h.Ratio!.Value).ToList();
        return (ratios.Count, ratios.Count == 0 ? 0 : ratios.Average());
    }

    private static string Fmt((int N, double Mean) v) => v.N == 0 ? "     -      " : $"{v.Mean:F3} (n={v.N,-4})";

    public static string Render(ReplayResult r, string? navigation = null)
    {
        var sb = new StringBuilder();
        sb.Append(Head("Replay Parity Review"));
        if (navigation != null) sb.Append(navigation);
        return RenderBody(sb, r);
    }

    internal static string Head(string title)
    {
        var sb = new StringBuilder();
        sb.Append("""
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
        return sb.ToString().Replace("<title>Replay Parity Review</title>", $"<title>{title}</title>");
    }

    private static string RenderBody(StringBuilder sb, ReplayResult r)
    {
        sb.Append($"<h1>Replay parity review</h1><div class=\"muted\">{E(r.FightName)} · report {E(r.ReportCode)} fight {r.FightId} · {E(r.PlayerName)} ({E(r.Hero)})</div>");

        if (r.HaltedAt != null)
        {
            sb.Append($"<div class=\"panel halt\"><strong>Halted at step {r.HaltedAt.Index} of {r.TotalSteps}</strong> — {E(r.HaltedAt.AbilityName)} at {r.HaltedAt.Time:F3}s. ");
            sb.Append($"{r.Steps.Count(s => s.Index < r.HaltedAt.Index)} steps passed before it.<ul>");
            foreach (var i in r.HaltIssues) sb.Append($"<li><span class=\"tag bad\">{i.Category}</span>step {i.Step} @ {i.Time:F3}s — {E(i.Message)}{E(RangeText(i))}</li>");
            sb.Append("</ul></div>");
        }
        else
        {
            string cls = r.Completed ? "done" : "halt";
            sb.Append($"<div class=\"panel {cls}\"><strong>Replayed all {r.Steps.Count} steps</strong> — {r.PassedSteps} passed, {r.Steps.Count - r.PassedSteps} failed.</div>");
        }

        sb.Append($"<div class=\"muted\">Log hits matched by the engine: {r.MatchedLogHits:N0} of {r.LogHits:N0}</div>");
        if (r.ForcedCasts.Count > 0)
        {
            sb.Append($"<details class=\"panel\"><summary>{r.ForcedCasts.Count} casts forced to follow the log (the engine would have refused them)</summary><ul>");
            foreach (var f in r.ForcedCasts) sb.Append($"<li>{E(f)}</li>");
            sb.Append("</ul></details>");
        }
        RenderDamageOverview(sb, r);
        var findings = ReplayFindings.From(r);
        var exampleSteps = FindingsSection.Render(sb, findings, r);
        if (r.HaltedAt != null) exampleSteps.Add(r.HaltedAt.Index);

        // The steps of the findings' examples, collapsed (the halted step open); the examples and the "All steps" table link to them.
        var detailed = r.Steps.Where(s => exampleSteps.Contains(s.Index)).ToList();
        if (detailed.Count > 0)
        {
            sb.Append($"<details class=\"panel\"><summary>Steps of the examples ({detailed.Count:N0})</summary>");
            foreach (var s in detailed) RenderStepDetail(sb, s, open: s.Index == r.HaltedAt?.Index);
            sb.Append("</details>");
        }

        sb.Append("<h2>All steps</h2><div class=\"panel scroll\"><table><thead><tr><th class=\"num\">#</th><th class=\"num\">Time</th><th>Action</th><th>Ability</th><th class=\"num\">Enemies</th><th class=\"num\">Hits</th><th class=\"num\">Log dmg / engine</th><th>State</th><th>Result</th></tr></thead><tbody>");
        foreach (var s in r.Steps)
        {
            var matched = s.Hits.Where(h => h.Log != null && h.LandedTime.HasValue).ToList();
            double engineSum = matched.Sum(h => h.EngineAmount), logSum = matched.Sum(h => h.Log!.UnblockedAmount);
            bool stateOk = s.Resources.All(c => c.Matches) && s.Auras.All(a => a.Matches);
            string cls = !s.Passed ? "fail" : !s.Modeled ? "skip" : "";
            string index = exampleSteps.Contains(s.Index) ? $"<a href=\"#step-{s.Index}\">{s.Index}</a>" : s.Index.ToString();
            sb.Append($"<tr class=\"{cls}\"><td class=\"num\">{index}</td><td class=\"num\">{s.Time:F3}</td><td>{E(s.Kind)}</td><td>{E(s.AbilityName)}</td><td class=\"num\">{s.ActiveEnemies}</td>");
            sb.Append($"<td class=\"num\">{matched.Count}/{s.Hits.Count}</td><td class=\"num\">{(engineSum > 0 ? (logSum / engineSum).ToString("F3") : "—")}</td>");
            sb.Append($"<td>{(stateOk ? "<span class=ok>match</span>" : "<span class=bad>differs</span>")}</td>");
            sb.Append($"<td>{(!s.Modeled ? "skipped (no model)" : s.Passed ? "<span class=ok>pass</span>" : $"<span class=bad>{s.Issues.Count} issue(s)</span>")}</td></tr>");
        }
        sb.Append("</tbody></table></div>");

        sb.Append("<h2>Coverage</h2><div class=\"grid\">");
        RenderCounts(sb, "Abilities the engine does not model (skipped)", r.UnmodeledAbilities, "casts");
        RenderCounts(sb, "Player auras in the log with no engine model (not checked)", r.UntrackedLogAuras, "steps active");
        RenderCounts(sb, "Auras from other players on the player (no engine effect)", r.UnmodeledExternalAuras, "applications");
        sb.Append("</div>");

        if (r.ProcStats.Count > 0)
        {
            sb.Append("<h2>Proc rolls</h2><div class=\"panel scroll\"><table><thead><tr><th>Proc</th><th class=\"num\">Rolls</th><th class=\"num\">Expected procs</th><th class=\"num\">Log procs</th></tr></thead><tbody>");
            foreach (var p in r.ProcStats) sb.Append($"<tr><td>{E(p.Key)}</td><td class=\"num\">{p.Rolls}</td><td class=\"num\">{p.ExpectedProcs:F1}</td><td class=\"num\">{p.Procs}</td></tr>");
            sb.Append("</tbody></table><div class=\"muted\">Expected procs is the sum of the engine's chances; a large gap to the log count means the proc chance or its trigger is wrong.</div></div>");
        }

        RenderHealth(sb, HealthMeasure.From(r));

        sb.Append("</main></body></html>");
        return sb.ToString();
    }

    /// <summary>
    /// The tables of <see cref="HealthMeasure"/>, in the layout of "Damage by ability": damage taken, outcomes, healing, absorbs
    /// and health. A calibration off target on a row with 1% of its section's total or more is marked bad.
    /// </summary>
    private static void RenderHealth(StringBuilder sb, HealthMeasure.Tables t)
    {
        if (t.Taken.Count == 0 && t.Healing.Count == 0 && t.Absorbs.Count == 0) return;
        string Cal(double calibration, double value, double total)
        {
            if (value <= 0) return "<td class=\"num\">-</td>";
            bool targeted = total > 0 && value >= HealthMeasure.TargetShare * total;
            string cls = !targeted ? "" : HealthMeasure.OnTarget(calibration) ? " diff-ok" : " diff-bad";
            return $"<td class=\"num{cls}\">{calibration:F3}</td>";
        }

        if (t.Taken.Count > 0)
        {
            double total = t.Taken.Sum(r => r.LogAmount);
            sb.Append("<h2>Damage taken</h2><div class=\"panel scroll\"><table><thead><tr><th>Ability</th><th class=\"num\">ID</th><th class=\"num\">Hits</th>");
            sb.Append("<th class=\"num\">Compared</th><th class=\"num\">Sum broken</th><th class=\"num\">Log mitigated</th><th class=\"num\">Engine mitigated</th>");
            sb.Append("<th class=\"num\">Log absorbed</th><th class=\"num\">Engine absorbed</th><th class=\"num\">Log amount</th><th class=\"num\">Engine amount</th>");
            sb.Append("<th class=\"num\">Share</th><th class=\"num\">Calibration</th><th class=\"num\">Within 2%</th></tr></thead><tbody>");
            foreach (var r in t.Taken)
            {
                sb.Append($"<tr><td>{E(r.Name)}</td><td class=\"num\">{r.Id}</td><td class=\"num\">{r.Hits:N0}</td><td class=\"num\">{r.Compared:N0}</td><td class=\"num\">{r.SumBroken:N0}</td>");
                sb.Append($"<td class=\"num\">{r.LogMitigated:N0}</td><td class=\"num\">{r.EngineMitigated:N0}</td><td class=\"num\">{r.LogAbsorbed:N0}</td><td class=\"num\">{r.EngineAbsorbed:N0}</td>");
                sb.Append($"<td class=\"num\">{r.LogAmount:N0}</td><td class=\"num\">{r.EngineAmount:N0}</td><td class=\"num\">{(total > 0 ? r.LogAmount / total : 0):P1}</td>");
                sb.Append($"{Cal(r.Calibration, r.LogAmount, total)}<td class=\"num\">{r.WithinTwoPercent:N0}</td></tr>");
            }
            sb.Append("</tbody></table></div>");
            sb.Append("<div class=\"muted\">Each logged hit on the hero goes through the engine's damage taken formula with the log's unmitigated amount and outcome. The log's amount has its overkill; compared hits are those whose log has unmitigated = amount + mitigated + absorbed. Calibration is the engine's amount over the log's.</div>");

            sb.Append("<h2>Outcomes</h2><div class=\"panel scroll\"><table><thead><tr><th>Outcome</th><th class=\"num\">Log count</th><th class=\"num\">Engine expected</th></tr></thead><tbody>");
            foreach (var r in t.Outcomes) sb.Append($"<tr><td>{E(r.Outcome)}</td><td class=\"num\">{r.LogCount:N0}</td><td class=\"num\">{r.ExactExpected:N1}</td></tr>");
            sb.Append("</tbody></table><div class=\"muted\">Engine expected is the sum of each hit's chance of the outcome.</div></div>");
        }

        if (t.Healing.Count > 0)
        {
            double total = t.Healing.Sum(r => r.LogRaw);
            sb.Append("<h2>Healing</h2><div class=\"panel scroll\"><table><thead><tr><th>Heal</th><th class=\"num\">ID</th><th class=\"num\">Log heals</th><th class=\"num\">Engine heals</th>");
            sb.Append("<th class=\"num\">Pairs</th><th class=\"num\">Log raw</th><th class=\"num\">Engine raw</th><th class=\"num\">Calibration</th><th class=\"num\">Log crits</th>");
            sb.Append("<th class=\"num\">Engine crits</th><th class=\"num\">Within spread</th><th class=\"num\">Log amount</th><th class=\"num\">Engine amount</th>");
            sb.Append("<th class=\"num\">Log overheal</th><th class=\"num\">Engine overheal</th></tr></thead><tbody>");
            foreach (var r in t.Healing)
            {
                sb.Append($"<tr><td>{E(r.Name)}</td><td class=\"num\">{r.Id}</td><td class=\"num\">{r.LogHeals:N0}</td><td class=\"num\">{r.EngineHeals:N0}</td><td class=\"num\">{r.Paired:N0}</td>");
                sb.Append($"<td class=\"num\">{r.LogRaw:N0}</td><td class=\"num\">{r.EngineRaw:N0}</td>{Cal(r.Calibration, r.LogRaw, total)}<td class=\"num\">{r.LogCrits:N0}</td>");
                sb.Append($"<td class=\"num\">{r.EngineCrits:N0}</td><td class=\"num\">{r.WithinSpread:N0}</td><td class=\"num\">{r.LogAmount:N0}</td><td class=\"num\">{r.EngineAmount:N0}</td>");
                sb.Append($"<td class=\"num\">{r.LogOverheal:N0}</td><td class=\"num\">{r.EngineOverheal:N0}</td></tr>");
            }
            sb.Append("</tbody></table></div>");
            sb.Append("<div class=\"muted\">Raw is amount + overheal over the pairs of an engine heal and its log heal; amount and overheal are over every heal.</div>");
        }

        if (t.Absorbs.Count > 0)
        {
            double total = t.Absorbs.Where(r => r.ByHero).Sum(r => r.LogApplied);
            sb.Append("<h2>Absorbs</h2><div class=\"panel scroll\"><table><thead><tr><th>Absorb</th><th class=\"num\">ID</th><th>Caster</th><th class=\"num\">Log applications</th>");
            sb.Append("<th class=\"num\">Engine applications</th><th class=\"num\">Log applied</th><th class=\"num\">Engine applied</th><th class=\"num\">Calibration</th>");
            sb.Append("<th class=\"num\">Log absorbed</th><th class=\"num\">Engine absorbed</th></tr></thead><tbody>");
            foreach (var r in t.Absorbs)
            {
                sb.Append($"<tr><td>{E(r.Name)}</td><td class=\"num\">{r.Id}</td><td>{(r.ByHero ? "hero" : "other")}</td><td class=\"num\">{r.LogApplications:N0}</td>");
                sb.Append($"<td class=\"num\">{r.EngineApplications:N0}</td><td class=\"num\">{r.LogApplied:N0}</td><td class=\"num\">{r.EngineApplied:N0}</td>");
                sb.Append($"{(r.ByHero ? Cal(r.Calibration, r.LogApplied, total) : "<td class=\"num\">-</td>")}<td class=\"num\">{r.LogAbsorbed:N0}</td><td class=\"num\">{r.EngineAbsorbed:N0}</td></tr>");
            }
            sb.Append("</tbody></table></div>");
            sb.Append("<div class=\"muted\">An absorb of another caster's on the hero has the log's amount and takes the log's part of each hit.</div>");
        }

        var h = t.Health;
        sb.Append("<h2>Health</h2><div class=\"grid\">");
        sb.Append($"<div class=\"panel\"><div class=\"muted\">Readings</div><strong>{h.Readings:N0}</strong></div>");
        sb.Append($"<div class=\"panel\"><div class=\"muted\">Corrections (share of {h.HitsTaken:N0} hits taken)</div><strong class=\"{(t.HealthOnTarget() ? "ok" : "bad")}\">{h.Corrections:N0}</strong> · {h.CorrectionShare:P1}</div>");
        sb.Append($"<div class=\"panel\"><div class=\"muted\">Mean health share, engine less log</div><strong>{h.MeanShareDifference:+0.000;-0.000;0.000}</strong> · absolute {h.MeanAbsoluteShareDifference:F3}</div>");
        sb.Append($"<div class=\"panel\"><div class=\"muted\">Max health, engine over log</div><strong>{h.MeanMaxHealthRatio:F3}</strong></div></div>");
    }

    private const double DpsWindowSeconds = 10.0;

    /// <summary>Damage over time and DPS charts (engine vs log), then a per-ability breakdown.</summary>
    private static void RenderDamageOverview(StringBuilder sb, ReplayResult r)
    {
        var engineHits = r.AllHits.Where(IsEngineHit).ToList();
        double duration = Math.Max(r.DurationSeconds,
            Math.Max(r.LogDamage.Select(d => d.Time).DefaultIfEmpty(0).Max(), engineHits.Select(h => h.LandedTime ?? h.EngineTime).DefaultIfEmpty(0).Max()));
        if (duration <= 0) return;
        int bins = (int)Math.Ceiling(duration);

        double[] Bin(IEnumerable<(double T, double Amount)> hits)
        {
            var b = new double[bins];
            foreach (var (t, a) in hits) b[Math.Clamp((int)t, 0, bins - 1)] += a;
            return b;
        }
        var logBins = Bin(r.LogDamage.Select(d => (d.Time, d.UnblockedAmount)));
        var engBins = Bin(engineHits.Select(h => (h.LandedTime ?? h.EngineTime, h.EngineAmount)));

        double[] Cumulative(double[] b)
        {
            var c = new double[b.Length];
            double sum = 0;
            for (int i = 0; i < b.Length; i++) c[i] = sum += b[i];
            return c;
        }
        double[] Rolling(double[] b)
        {
            int w = (int)DpsWindowSeconds;
            var d = new double[b.Length];
            double sum = 0;
            for (int i = 0; i < b.Length; i++)
            {
                sum += b[i];
                if (i >= w) sum -= b[i - w];
                d[i] = sum / Math.Min(w, i + 1);
            }
            return d;
        }

        double logTotal = logBins.Sum(), engTotal = engBins.Sum();
        sb.Append("<h2>Damage overview</h2>");
        sb.Append($"<div class=\"grid\"><div class=\"panel\"><div class=\"muted\">Log damage</div><strong>{logTotal:N0}</strong> · {logTotal / duration:N0} DPS</div>");
        sb.Append($"<div class=\"panel\"><div class=\"muted\">Engine damage (average rolls of every engine hit)</div><strong>{engTotal:N0}</strong> · {engTotal / duration:N0} DPS</div>");
        sb.Append($"<div class=\"panel\"><div class=\"muted\">Engine vs log</div><strong>{(logTotal > 0 ? engTotal / logTotal - 1 : 0):+0.0%;-0.0%;0.0%}</strong> over {duration:F0}s</div></div>");

        sb.Append("<div class=\"panel\"><div class=\"legend\"><span><i style=\"background:var(--log)\"></i>Log</span><span><i style=\"background:var(--engine)\"></i>Engine</span></div>");
        sb.Append("<strong>Damage done</strong>");
        Chart(sb, Cumulative(logBins), Cumulative(engBins), duration);
        sb.Append($"<strong>DPS</strong> <span class=\"muted\">({DpsWindowSeconds:F0}s)</span>");
        Chart(sb, Rolling(logBins), Rolling(engBins), duration);
        sb.Append("</div>");

        RenderAbilityBreakdown(sb, r, engineHits, duration);
    }

    private static void Chart(StringBuilder sb, double[] log, double[] engine, double duration)
    {
        const double W = 1100, H = 240, L = 64, R = 12, T = 10, B = 26;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        double max = Math.Max(log.DefaultIfEmpty(0).Max(), engine.DefaultIfEmpty(0).Max());
        if (max <= 0) max = 1;
        double X(double t) => L + (W - L - R) * t / Math.Max(1, log.Length - 1);
        double Y(double v) => T + (H - T - B) * (1 - v / max);
        string F(double v) => v.ToString("F1", inv);
        string Points(double[] v) => string.Join(" ", v.Select((y, i) => $"{F(X(i))},{F(Y(y))}"));

        sb.Append($"<svg class=\"chart\" viewBox=\"0 0 {W} {H}\" role=\"img\">");
        for (int g = 0; g <= 4; g++)
        {
            double v = max * g / 4;
            sb.Append($"<line class=\"axis\" x1=\"{L}\" x2=\"{W - R}\" y1=\"{F(Y(v))}\" y2=\"{F(Y(v))}\"/>");
            sb.Append($"<text x=\"{L - 6}\" y=\"{F(Y(v) + 4)}\" text-anchor=\"end\">{Short(v)}</text>");
        }
        for (int t = 0; t <= duration; t += 60)
        {
            sb.Append($"<text x=\"{F(X(t))}\" y=\"{H - 6}\" text-anchor=\"middle\">{t / 60}:00</text>");
        }
        sb.Append($"<polyline fill=\"none\" stroke=\"var(--log)\" stroke-width=\"1.6\" points=\"{Points(log)}\"/>");
        sb.Append($"<polyline fill=\"none\" stroke=\"var(--engine)\" stroke-width=\"1.6\" points=\"{Points(engine)}\"/>");
        sb.Append("</svg>");
    }

    private static string Short(double v) => v >= 1e6 ? $"{v / 1e6:0.#}M" : v >= 1e3 ? $"{v / 1e3:0.#}k" : $"{v:0}";

    private static void RenderAbilityBreakdown(StringBuilder sb, ReplayResult r, List<HitPair> engineHits, double duration)
    {
        var ids = r.LogDamage.Select(d => d.AbilityId).Union(engineHits.Select(h => h.AbilityId)).Distinct();
        var rows = ids.Select(id =>
        {
            var lh = r.LogDamage.Where(d => d.AbilityId == id).ToList();
            var eh = engineHits.Where(h => h.AbilityId == id).ToList();
            string name = lh.FirstOrDefault()?.AbilityName ?? eh.First().AbilityName;
            return (Id: id, Name: name,
                LogDmg: lh.Sum(d => d.UnblockedAmount), EngDmg: eh.Sum(h => h.EngineAmount),
                LogHits: lh.Count, EngHits: eh.Count,
                LogCrits: lh.Count(d => d.Crit), EngCrits: eh.Count(h => h.Crit),
                LogCasts: r.LogCasts.GetValueOrDefault(name), EngCasts: r.EngineCasts.GetValueOrDefault(name));
        }).OrderByDescending(x => x.LogDmg).ToList();
        double logTotal = rows.Sum(x => x.LogDmg), engTotal = rows.Sum(x => x.EngDmg);

        string Diff(double eng, double log)
        {
            if (log <= 0) return "<td class=\"num\">-</td>";
            double d = eng / log - 1;
            return $"<td class=\"num {(Math.Abs(d) <= 0.05 ? "diff-ok" : "diff-bad")}\">{(Math.Abs(d) < 0.0005 ? 0 : d):+0.0%;-0.0%;0.0%}</td>";
        }
        string Pct(int n, int of) => of == 0 ? "-" : $"{(double)n / of:P1}";
        string Avg(double dmg, int n) => n == 0 ? "-" : $"{dmg / n:N0}";
        string Casts(int n) => n == 0 ? "-" : n.ToString();

        sb.Append("<h2>Damage by ability</h2><div class=\"panel scroll\"><table><thead><tr>");
        sb.Append("<th>Ability</th><th class=\"num\">ID</th><th class=\"num\">Log damage</th><th class=\"num\">Engine damage</th><th class=\"num\">Diff</th><th class=\"num\">Share</th>");
        sb.Append("<th class=\"num\">Log DPS</th><th class=\"num\">Engine DPS</th><th class=\"num\">Log hits</th><th class=\"num\">Engine hits</th>");
        sb.Append("<th class=\"num\">Log crit</th><th class=\"num\">Engine crit</th><th class=\"num\">Log avg hit</th><th class=\"num\">Engine avg hit</th>");
        sb.Append("<th class=\"num\">Log casts</th><th class=\"num\">Engine casts</th></tr></thead><tbody>");
        foreach (var x in rows)
        {
            sb.Append($"<tr><td>{E(x.Name)}</td><td class=\"num\">{x.Id}</td><td class=\"num\">{x.LogDmg:N0}</td><td class=\"num\">{x.EngDmg:N0}</td>{Diff(x.EngDmg, x.LogDmg)}");
            sb.Append($"<td class=\"num\">{(logTotal > 0 ? x.LogDmg / logTotal : 0):P1}</td><td class=\"num\">{x.LogDmg / duration:N0}</td><td class=\"num\">{x.EngDmg / duration:N0}</td>");
            sb.Append($"<td class=\"num\">{x.LogHits:N0}</td><td class=\"num\">{x.EngHits:N0}</td><td class=\"num\">{Pct(x.LogCrits, x.LogHits)}</td><td class=\"num\">{Pct(x.EngCrits, x.EngHits)}</td>");
            sb.Append($"<td class=\"num\">{Avg(x.LogDmg, x.LogHits)}</td><td class=\"num\">{Avg(x.EngDmg, x.EngHits)}</td><td class=\"num\">{Casts(x.LogCasts)}</td><td class=\"num\">{Casts(x.EngCasts)}</td></tr>");
        }
        sb.Append($"<tr class=\"total\"><td>Total</td><td></td><td class=\"num\">{logTotal:N0}</td><td class=\"num\">{engTotal:N0}</td>{Diff(engTotal, logTotal)}<td class=\"num\">100%</td>");
        sb.Append($"<td class=\"num\">{logTotal / duration:N0}</td><td class=\"num\">{engTotal / duration:N0}</td><td class=\"num\">{rows.Sum(x => x.LogHits):N0}</td><td class=\"num\">{rows.Sum(x => x.EngHits):N0}</td>");
        sb.Append($"<td class=\"num\">{Pct(rows.Sum(x => x.LogCrits), rows.Sum(x => x.LogHits))}</td><td class=\"num\">{Pct(rows.Sum(x => x.EngCrits), rows.Sum(x => x.EngHits))}</td><td></td><td></td><td></td><td></td></tr>");
        sb.Append("</tbody></table></div>");
        sb.Append("<div class=\"muted\">Engine crits follow the log for matched hits (the replay takes crits from the log); engine damage is the average roll, before the ±10% spread. Log damage is before absorbs and blocks.</div>");
    }

    private static void RenderStepDetail(StringBuilder sb, ReplayStep s, bool open)
    {
        string status = !s.Modeled ? "skipped" : s.Passed ? "<span class=ok>pass</span>" : $"<span class=bad>{s.Issues.Count} issue(s)</span>";
        sb.Append($"<details class=\"panel\" id=\"step-{s.Index}\"{(open ? " open" : "")}><summary>Step {s.Index} · {s.Time:F3}s · {E(s.Kind)} {E(s.AbilityName)}{(s.Target != null ? $" → {E(s.Target)}" : "")} · {status}</summary>");
        if (s.Note != null) sb.Append($"<p class=\"muted\">{E(s.Note)}</p>");
        if (s.Issues.Count > 0)
        {
            sb.Append("<ul>");
            foreach (var i in s.Issues) sb.Append($"<li><span class=\"tag bad\">{i.Category}</span>@ {i.Time:F3}s — {E(i.Message)}{E(RangeText(i))}</li>");
            sb.Append("</ul>");
        }

        sb.Append("<div class=\"grid\">");
        if (s.Resources.Count > 0)
        {
            sb.Append("<div><strong>Pre-cast resources</strong><table><tr><th>Resource</th><th class=num>Engine</th><th class=num>Log</th></tr>");
            foreach (var c in s.Resources) sb.Append($"<tr><td>{E(c.Resource)}</td><td class=num>{c.Engine:0.##}</td><td class=\"num {(c.Matches ? "ok" : "bad")}\">{c.Log:0.##}</td></tr>");
            sb.Append("</table></div>");
        }
        if (s.Auras.Count > 0)
        {
            sb.Append("<div><strong>Pre-cast tracked auras (stacks)</strong><table><tr><th>Aura</th><th class=num>Engine</th><th class=num>Log</th></tr>");
            foreach (var a in s.Auras) sb.Append($"<tr><td>{E(a.Aura)}</td><td class=num>{a.EngineStacks}</td><td class=\"num {(a.Matches ? "ok" : "bad")}\">{a.LogStacks}</td></tr>");
            sb.Append("</table></div>");
        }
        sb.Append("<div><strong>Context</strong><div class=\"muted\">");
        sb.Append($"Active enemies: {s.ActiveEnemies}<br>");
        sb.Append($"Engine haste {s.EngineHaste:P2}{(s.HasteSources.Count > 0 ? " from " + E(string.Join("; ", s.HasteSources)) : "")}<br>");
        if (s.UntrackedLogAuras.Count > 0) sb.Append($"Untracked log auras: {E(string.Join(", ", s.UntrackedLogAuras))}<br>");
        if (s.ExternalAurasOnPlayer.Count > 0) sb.Append($"Auras from others: {E(string.Join(", ", s.ExternalAurasOnPlayer))}");
        sb.Append("</div></div></div>");

        if (s.Hits.Count > 0)
        {
            sb.Append("<div class=\"scroll\"><table><thead><tr><th class=num>Engine t</th><th class=num>Log t</th><th>Ability</th><th>Target</th><th>Crit</th><th class=num>Engine avg</th><th class=num>Expected low</th><th class=num>Expected high</th><th class=num>Log</th><th class=num>Deviation</th></tr></thead><tbody>");
            foreach (var h in s.Hits)
            {
                bool bad = !h.WithinRange;
                sb.Append($"<tr class=\"{(bad ? "fail" : "")}\"><td class=num>{h.EngineTime:F3}</td><td class=num>{(h.Log != null ? h.Log.Time.ToString("F3") : "—")}</td><td>{E(h.AbilityName)}</td><td>{E(h.Target?.ToString() ?? "")}</td>");
                sb.Append($"<td>{(h.Log == null ? $"({h.CritChance:P0})" : h.Crit ? "crit" : "")}</td><td class=num>{h.EngineAmount:F0}</td><td class=num>{h.ExpectedLow:F0}</td><td class=num>{h.ExpectedHigh:F0}</td>");
                sb.Append($"<td class=num>{(h.Log != null ? E(h.Log.ComparedAmountText()) : "none")}</td><td class=num>{(h.Deviation == 0 ? "—" : h.Deviation.ToString("+0;-0"))}</td></tr>");
            }
            sb.Append("</tbody></table></div>");
        }
        sb.Append("</details>");
    }

    /// <summary>The expected range, observed value and deviation of an issue with a numeric check, for a line of text.</summary>
    private static string RangeText(ReplayIssue i) =>
        i.Expected is { } e
            ? $" (expected {e}, observed {(i.Observed is { } o ? ExpectedRange.Format(o, e.Unit) : "none")}{(i.Deviation is { } d ? $", deviation {DeviationText(d, e.Unit)}" : "")})"
            : "";

    private static string DeviationText(double deviation, string unit) => (deviation > 0 ? "+" : "") + ExpectedRange.Format(deviation, unit);

    private static void RenderCounts(StringBuilder sb, string title, Dictionary<string, int> counts, string unit)
    {
        sb.Append($"<div class=\"panel\"><strong>{E(title)}</strong>");
        if (counts.Count == 0)
        {
            sb.Append("<div class=\"muted\">None</div></div>");
            return;
        }
        sb.Append("<ul>");
        foreach (var (k, v) in counts.OrderByDescending(kv => kv.Value)) sb.Append($"<li>{E(k)} <span class=\"muted\">({v} {unit})</span></li>");
        sb.Append("</ul></div>");
    }

    private static string E(string s) => WebUtility.HtmlEncode(s);
}
