using System.Text;
using System.Text.Json;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The engine's accuracy for one hero over every downloaded fight (data/fights) of the patch it models
/// (<see cref="GamePatch.Current"/>): an exact replay and a free-dice run of each of the hero's players, then the totals,
/// the calibration per damage ID, and the most common issues. ACCURACY_HERO names the hero; without it the test does
/// nothing. The result is saved as data/accuracy/&lt;Hero&gt;/&lt;label&gt;.txt and .json, the label from ACCURACY_LABEL
/// (default: the time). With a saved baseline.json beside it, the headline numbers print next to the baseline's.
/// ACCURACY_FREEDICE_ITERATIONS sets the free-dice runs per fight (default 100, 0 for none), on ACCURACY_THREADS threads
/// (default 8).
/// Run with: ACCURACY_HERO=Rime ACCURACY_LABEL=baseline dotnet test -c Release --filter HeroAccuracyTests
/// </summary>
public class HeroAccuracyTests(ITestOutputHelper output)
{
    public sealed record FightAccuracy(
        string ReportCode, int FightId, string FightName, DateTime? FightDate, string PlayerName,
        int LogHits, int MatchedHits, double LogDamage, double ExactDamage, int PassedSteps, int TotalSteps, int ForcedCasts,
        int FreeDiceRuns, double FreeDiceMean, double FreeDiceLogPercentile);

    public sealed record AbilityAccuracy(
        int Id, string Name, int LogHits, int MatchedHits, int EngineOnlyHits, double LogDamage, double ExactDamage,
        int NormalN, double NormalRatio, int CritN, double CritRatio, double FreeDiceLogDamage, double FreeDiceMean);

    public sealed record IssueCount(string Category, string? Subject, int Count, string Example);

    public sealed record ProcAccuracy(string Key, int Rolls, double ExpectedProcs, int Procs);

    public sealed record HeroAccuracy(
        string Hero, string Label, string Patch, DateTime CreatedAt,
        int Fights, int LogHits, int MatchedHits, double LogDamage, double ExactDamage, double FreeDiceLogDamage, double FreeDiceMean,
        double MeanFreeDiceLogPercentile, IReadOnlyList<FightAccuracy> FightResults, IReadOnlyList<AbilityAccuracy> Abilities,
        IReadOnlyList<IssueCount> Issues, IReadOnlyDictionary<string, int> UnmodeledAbilities, IReadOnlyList<string> UnmodeledCustomizations,
        IReadOnlyList<ProcAccuracy>? Procs = null, HealthMeasure.Tables? Health = null);

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    [Fact]
    public async Task Hero_Accuracy_Over_Current_Patch_Fights()
    {
        if (Environment.GetEnvironmentVariable("ACCURACY_HERO") is not { Length: > 0 } hero)
        {
            output.WriteLine("ACCURACY_HERO is not set; nothing to measure.");
            return;
        }
        string label = Environment.GetEnvironmentVariable("ACCURACY_LABEL") ?? DateTime.Now.ToString("yyyyMMdd-HHmmss");
        int iterations = int.TryParse(Environment.GetEnvironmentVariable("ACCURACY_FREEDICE_ITERATIONS"), out int n) ? n : 100;
        int threads = int.TryParse(Environment.GetEnvironmentVariable("ACCURACY_THREADS"), out int t) ? t : 8;
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));

        var fights = new List<FightAccuracy>();
        var results = new List<ReplayResult>();
        var freeDice = new List<FreeDiceReplay.Result>();
        var health = new List<HealthMeasure.Tables>();
        // ACCURACY_FIGHTS: a comma-separated list of <report>#<fight> to measure those fights alone.
        var only = Environment.GetEnvironmentVariable("ACCURACY_FIGHTS") is { Length: > 0 } list
            ? list.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal)
            : null;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            if (only != null && !only.Contains($"{reportCode}#{fightId}")) continue;
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(hero, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;

                var result = new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var (exactDamage, logDamage) = ReplayReportWriter.DamageTotals(result);
                var dice = iterations > 0 ? FreeDiceReplay.Run(script, iterations, maxThreads: threads) : null;
                if (dice != null) freeDice.Add(dice);
                results.Add(result);
                health.Add(HealthMeasure.From(result, dice?.ExpectedOutcomes));
                fights.Add(new FightAccuracy(reportCode, fightId, script.FightName, script.FightDate, result.PlayerName,
                    result.LogHits, result.MatchedLogHits, logDamage, exactDamage, result.PassedSteps, result.Steps.Count,
                    result.ForcedCasts.Count, dice?.EngineTotals.Count ?? 0, dice?.Mean ?? 0, dice?.LogPercentile ?? 0));
            }
        }
        if (fights.Count == 0)
        {
            output.WriteLine($"No {hero} fight of patch {GamePatch.Current.Name} in {library.FightsDirectory}; run tools/fetch-fights.cs first.");
            return;
        }

        var accuracy = new HeroAccuracy(hero, label, GamePatch.Current.Name, DateTime.UtcNow,
            fights.Count, fights.Sum(f => f.LogHits), fights.Sum(f => f.MatchedHits), fights.Sum(f => f.LogDamage),
            fights.Sum(f => f.ExactDamage), freeDice.Sum(d => d.LogDamage), freeDice.Sum(d => d.Mean),
            freeDice.Count == 0 ? 0 : freeDice.Average(d => d.LogPercentile),
            fights, Abilities(results, freeDice), Issues(results),
            results.SelectMany(r => r.UnmodeledAbilities).GroupBy(a => a.Key, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Sum(a => a.Value), StringComparer.OrdinalIgnoreCase),
            results.SelectMany(r => r.UnmodeledCustomizations).Distinct().Order().ToList(),
            results.SelectMany(r => r.ProcStats).GroupBy(p => p.Key).OrderBy(g => g.Key)
                .Select(g => new ProcAccuracy(g.Key, g.Sum(p => p.Rolls), g.Sum(p => p.ExpectedProcs), g.Sum(p => p.Procs))).ToList(),
            HealthMeasure.Merge(health));

        string folder = Path.Combine(library.DataDirectory, "accuracy", hero);
        Directory.CreateDirectory(folder);
        string baselinePath = Path.Combine(folder, "baseline.json");
        var baseline = label != "baseline" && File.Exists(baselinePath)
            ? JsonSerializer.Deserialize<HeroAccuracy>(File.ReadAllText(baselinePath))
            : null;
        string text = Format(accuracy, baseline);
        File.WriteAllText(Path.Combine(folder, $"{label}.txt"), text);
        File.WriteAllText(Path.Combine(folder, $"{label}.json"), JsonSerializer.Serialize(accuracy, Indented));
        output.WriteLine(text);
        output.WriteLine($"-> {Path.Combine(folder, label)}.txt");
        Assert.True(accuracy.MatchedHits > 0);
    }

    private static List<AbilityAccuracy> Abilities(List<ReplayResult> results, List<FreeDiceReplay.Result> freeDice)
    {
        var log = results.SelectMany(r => r.LogDamage).GroupBy(h => h.AbilityId).ToDictionary(g => g.Key, g => g.ToList());
        var engine = results.SelectMany(r => r.AllHits).GroupBy(h => h.AbilityId).ToDictionary(g => g.Key, g => g.ToList());
        var dice = freeDice.SelectMany(d => d.Abilities).GroupBy(a => a.Id).ToDictionary(g => g.Key, g => g.ToList());
        return log.Keys.Union(engine.Keys).Union(dice.Keys)
            .Select(id =>
            {
                var logHits = log.GetValueOrDefault(id) ?? [];
                var engineHits = engine.GetValueOrDefault(id) ?? [];
                var diceRows = dice.GetValueOrDefault(id) ?? [];
                var normal = engineHits.Where(h => h.Ratio.HasValue && !h.Crit).Select(h => h.Ratio!.Value).ToList();
                var crit = engineHits.Where(h => h.Ratio.HasValue && h.Crit).Select(h => h.Ratio!.Value).ToList();
                string name = engineHits.FirstOrDefault()?.AbilityName ?? logHits.FirstOrDefault()?.AbilityName ?? diceRows.FirstOrDefault()?.Name ?? "?";
                return new AbilityAccuracy(id, name, logHits.Count, engineHits.Count(h => h.Log != null && h.LandedTime.HasValue), engineHits.Count(h => h.Log == null),
                    logHits.Sum(h => h.UnblockedAmount), engineHits.Sum(h => h.EngineAmount),
                    normal.Count, normal.Count == 0 ? 0 : normal.Average(), crit.Count, crit.Count == 0 ? 0 : crit.Average(),
                    diceRows.Sum(a => a.LogDamage), diceRows.Sum(a => a.EngineMean));
            })
            .OrderByDescending(a => Math.Max(a.LogDamage, a.ExactDamage))
            .ToList();
    }

    private static List<IssueCount> Issues(List<ReplayResult> results) =>
        results.SelectMany(r => r.Steps.SelectMany(s => s.Issues))
            .GroupBy(i => (i.Category, i.Subject))
            .OrderByDescending(g => g.Count())
            .Take(40)
            .Select(g => new IssueCount(g.Key.Category.ToString(), g.Key.Subject, g.Count(), g.First().Message))
            .ToList();

    private static string Format(HeroAccuracy a, HeroAccuracy? baseline)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"{a.Hero} accuracy '{a.Label}', patch {a.Patch}: {a.Fights} fights");
        Headline(sb, "hits matched", a.LogHits == 0 ? 0 : (double)a.MatchedHits / a.LogHits, baseline is { LogHits: > 0 } b1 ? (double)b1.MatchedHits / b1.LogHits : null);
        Headline(sb, "exact replay damage / log", a.LogDamage == 0 ? 0 : a.ExactDamage / a.LogDamage, baseline is { LogDamage: > 0 } b2 ? b2.ExactDamage / b2.LogDamage : null);
        Headline(sb, "free dice mean / log", a.FreeDiceLogDamage == 0 ? 0 : a.FreeDiceMean / a.FreeDiceLogDamage, baseline is { FreeDiceLogDamage: > 0 } b3 ? b3.FreeDiceMean / b3.FreeDiceLogDamage : null);
        Headline(sb, "mean log percentile in free dice", a.MeanFreeDiceLogPercentile, baseline?.MeanFreeDiceLogPercentile);

        sb.AppendLine();
        sb.AppendLine("fight                              player            hits matched  exact/log  dice/log  log pct  clean steps  forced");
        foreach (var f in a.FightResults)
        {
            string fight = $"{f.ReportCode}#{f.FightId} {f.FightName}".PadRight(34)[..34];
            sb.AppendLine($"{fight} {f.PlayerName.PadRight(16)[..16]}  {Ratio(f.MatchedHits, f.LogHits),12:P1}  {Ratio(f.ExactDamage, f.LogDamage),9:P1}  " +
                          $"{Ratio(f.FreeDiceMean, f.LogDamage),8:P1}  {f.FreeDiceLogPercentile,7:P0}  {f.PassedSteps,5}/{f.TotalSteps,-5}  {f.ForcedCasts,6}");
        }

        sb.AppendLine();
        sb.AppendLine("id        ability               log hits  matched  engine-only  log dmg        exact/log  dice/log  normal (n)       crit (n)");
        foreach (var x in a.Abilities)
        {
            sb.AppendLine($"{x.Id,-9} {x.Name.PadRight(20)[..20]}  {x.LogHits,8}  {x.MatchedHits,7}  {x.EngineOnlyHits,11}  {x.LogDamage,13:N0}  " +
                          $"{Ratio(x.ExactDamage, x.LogDamage),9:P1}  {Ratio(x.FreeDiceMean, x.FreeDiceLogDamage),8:P1}  " +
                          $"{(x.NormalN == 0 ? "-" : $"{x.NormalRatio:F3} ({x.NormalN})"),-15}  {(x.CritN == 0 ? "-" : $"{x.CritRatio:F3} ({x.CritN})")}");
        }

        sb.AppendLine();
        sb.AppendLine("most common issues over all fights:");
        foreach (var issue in a.Issues) sb.AppendLine($"{issue.Count,6} [{issue.Category}] {issue.Subject}: {issue.Example}");
        if (a.UnmodeledAbilities.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("unmodeled abilities: " + string.Join(", ", a.UnmodeledAbilities.OrderByDescending(u => u.Value).Select(u => $"{u.Key} ({u.Value})")));
        }
        if (a.UnmodeledCustomizations.Count > 0)
        {
            sb.AppendLine("unmodeled customizations: " + string.Join(", ", a.UnmodeledCustomizations));
        }
        if (a.Health != null) FormatHealth(sb, a.Health);
        return sb.ToString();
    }

    /// <summary>
    /// The sections of the damage the hero takes, its outcomes, the hero's heals and absorbs and its health
    /// (<see cref="HealthMeasure"/>), after the damage sections. docs/REPLAY_ACCURACY.md has their columns and targets.
    /// </summary>
    internal static void FormatHealth(StringBuilder sb, HealthMeasure.Tables t)
    {
        double takenTotal = t.Taken.Sum(r => r.LogAmount);
        sb.AppendLine();
        sb.AppendLine("damage taken: each enemy ability's hits on the hero in exact replay; after mitigation, the log's T = absorbed + H; health lost, the log's H = 0 with an absorb pool left, else max(amount + overkill - the absorbs' parts, 0); calibration is after mitigation; compared: the hits whose log has unmitigated = amount + mitigated + absorbed");
        sb.AppendLine($"  hits with the log's rule of school and preset (an ID of no creature hit): {t.Taken.Sum(r => r.ByLogRule):N0} of {t.Taken.Sum(r => r.Hits):N0}, in {t.Taken.Count(r => r.ByLogRule > 0)} rows");
        sb.AppendLine("id        ability               hits  compared  sum broken  log mitigated  engine mitigated   log absorbed  engine absorbed   log after mit  engine after mit  share   calibration  within 2%   log health  engine health  health cal");
        foreach (var r in t.Taken)
        {
            sb.AppendLine($"{r.Id,-9} {r.Name.PadRight(20)[..20]}  {r.Hits,5}  {r.Compared,8}  {r.SumBroken,10}  {r.LogMitigated,13:N0}  {r.EngineMitigated,16:N0}  " +
                          $"{r.LogAbsorbed,13:N0}  {r.EngineAbsorbed,15:N0}  {r.LogAmount,14:N0}  {r.EngineAmount,16:N0}  {Ratio(r.LogAmount, takenTotal),5:P1}  " +
                          $"{Calibration(r.Calibration, r.LogAmount, takenTotal),11}  {r.WithinTwoPercent,9}  {r.LogHealthLoss,11:N0}  {r.EngineHealthLoss,13:N0}  {r.HealthCalibration,10:F3}");
        }
        sb.AppendLine($"  total after mitigation: engine {t.Taken.Sum(r => r.EngineAmount):N0} against {takenTotal:N0}; health lost: engine {t.Taken.Sum(r => r.EngineHealthLoss):N0} against {t.Taken.Sum(r => r.LogHealthLoss):N0}");

        sb.AppendLine();
        sb.AppendLine("outcomes: the hits on the hero by outcome; exact expected: the sum of each hit's chance in exact replay; free dice expected: the same, the mean over the runs");
        sb.AppendLine("outcome   log count  exact expected  free dice expected");
        foreach (var r in t.Outcomes)
        {
            sb.AppendLine($"{r.Outcome,-8}  {r.LogCount,9:N0}  {r.ExactExpected,14:N1}  {(r.FreeDiceExpected is { } f ? f.ToString("N1") : "-"),18}");
        }

        double healTotal = t.Healing.Sum(r => r.LogRaw);
        sb.AppendLine();
        sb.AppendLine("healing: each heal ID of the hero's; raw is amount + overheal over the pairs of an engine heal and its log heal; then amount and overheal over every heal");
        sb.AppendLine("id        heal                  log heals  engine heals  pairs        log raw     engine raw  share   calibration  log crits  engine crits  within spread     log amount  engine amount   log overheal  engine overheal");
        foreach (var r in t.Healing)
        {
            sb.AppendLine($"{r.Id,-9} {r.Name.PadRight(20)[..20]}  {r.LogHeals,9}  {r.EngineHeals,12}  {r.Paired,5}  {r.LogRaw,13:N0}  {r.EngineRaw,13:N0}  " +
                          $"{Ratio(r.LogRaw, healTotal),5:P1}  {Calibration(r.Calibration, r.LogRaw, healTotal),11}  {r.LogCrits,9}  {r.EngineCrits,12}  {r.WithinSpread,13}  " +
                          $"{r.LogAmount,13:N0}  {r.EngineAmount,13:N0}  {r.LogOverheal,13:N0}  {r.EngineOverheal,15:N0}");
        }

        double absorbTotal = t.Absorbs.Where(r => r.ByHero).Sum(r => r.LogApplied);
        sb.AppendLine();
        sb.AppendLine("absorbs: each absorb ID, the hero's and other casters' on the hero (the log's amounts in the engine); calibration is the engine's applied amount over the log's");
        sb.AppendLine("id        absorb                caster  log applications  engine applications    log applied  engine applied  calibration   log absorbed  engine absorbed");
        foreach (var r in t.Absorbs)
        {
            sb.AppendLine($"{r.Id,-9} {r.Name.PadRight(20)[..20]}  {(r.ByHero ? "hero" : "other"),-6}  {r.LogApplications,16}  {r.EngineApplications,19}  {r.LogApplied,13:N0}  " +
                          $"{r.EngineApplied,14:N0}  {(r.ByHero ? Calibration(r.Calibration, r.LogApplied, absorbTotal) : "-"),11}  {r.LogAbsorbed,13:N0}  {r.EngineAbsorbed,15:N0}");
        }

        if (t.Effects is { Count: > 0 } effects)
        {
            sb.AppendLine();
            sb.AppendLine("member effects: each member effect ID of the hero's; on the hero: the log's absorbed parts of it and the hero's damage of it on itself before absorbs; calibration is the engine's amount over the log's");
            sb.AppendLine("id        effect                log count  engine count     log amount  engine amount  calibration");
            foreach (var r in effects)
            {
                sb.AppendLine($"{r.Id,-9} {r.Name.PadRight(20)[..20]}  {r.LogCount,9}  {r.EngineCount,12}  {r.LogAmount,13:N0}  {r.EngineAmount,13:N0}  " +
                              $"{(r.LogAmount > 0 ? $"{r.Calibration:F3}{(HealthMeasure.OnTarget(r.Calibration) ? "  " : " *")}" : "-"),11}");
            }
        }

        var h = t.Health;
        sb.AppendLine();
        sb.AppendLine("health: the hero's health in the log at each hit taken and heal of another's, against the engine's nearer reading");
        sb.AppendLine($"  readings {h.Readings}, corrections {h.Corrections} ({h.CorrectionShare:P1} of {h.HitsTaken} hits taken{(t.HealthOnTarget() ? "" : ", off target")}), " +
                      $"mean share difference {h.MeanShareDifference:+0.000;-0.000;0.000}, mean absolute share difference {h.MeanAbsoluteShareDifference:F3}, " +
                      $"mean max health engine/log {h.MeanMaxHealthRatio:F3}");
    }

    /// <summary>A row's calibration, marked when the row has 1% of its section's total or more and is off 0.98 to 1.02.</summary>
    private static string Calibration(double calibration, double value, double total)
    {
        if (value <= 0) return "-";
        bool targeted = total > 0 && value >= HealthMeasure.TargetShare * total;
        return $"{calibration:F3}{(targeted && !HealthMeasure.OnTarget(calibration) ? " *" : "  ")}";
    }

    private static void Headline(StringBuilder sb, string name, double value, double? baseline) =>
        sb.AppendLine($"  {name,-34} {value,8:P1}" + (baseline is { } b ? $"   baseline {b,8:P1}   change {value - b:+0.0%;-0.0%;0.0%}" : ""));

    private static double Ratio(double a, double b) => b == 0 ? 0 : a / b;
}
