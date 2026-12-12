using System.Text;
using System.Text.Json;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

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
        var label = Environment.GetEnvironmentVariable("ACCURACY_LABEL") ?? DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var iterations = int.TryParse(Environment.GetEnvironmentVariable("ACCURACY_FREEDICE_ITERATIONS"), out var configuredIterations) ? configuredIterations : 100;
        var threads = int.TryParse(Environment.GetEnvironmentVariable("ACCURACY_THREADS"), out var configuredThreads) ? configuredThreads : 8;
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));

        var fights = new List<FightAccuracy>();
        var results = new List<ReplayResult>();
        var freeDice = new List<FreeDiceReplay.Result>();
        var health = new List<HealthMeasure.Tables>();
        var only = Environment.GetEnvironmentVariable("ACCURACY_FIGHTS") is { Length: > 0 } list
            ? list.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal)
            : null;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            if (only != null && !only.Contains($"{reportCode}#{fightId}")) continue;
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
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

        var folder = Path.Combine(library.DataDirectory, "accuracy", hero);
        Directory.CreateDirectory(folder);
        var baselinePath = Path.Combine(folder, "baseline.json");
        var baseline = label != "baseline" && File.Exists(baselinePath)
            ? JsonSerializer.Deserialize<HeroAccuracy>(File.ReadAllText(baselinePath))
            : null;
        var text = Format(accuracy, baseline);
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
                var name = engineHits.FirstOrDefault()?.AbilityName ?? logHits.FirstOrDefault()?.AbilityName ?? diceRows.FirstOrDefault()?.Name ?? "?";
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
            .GroupBy(i => new ReplayIssueKind(i.Category, i.Subject))
            .OrderByDescending(g => g.Count())
            .Take(40)
            .Select(g => new IssueCount(g.Key.Category.ToString(), g.Key.Subject, g.Count(), g.First().Message))
            .ToList();

    private static string Format(HeroAccuracy accuracy, HeroAccuracy? baseline)
    {
        var builder = new StringBuilder();
        builder.AppendLine($"{accuracy.Hero} accuracy '{accuracy.Label}', patch {accuracy.Patch}: {accuracy.Fights} fights");
        Headline(builder, "hits matched", accuracy.LogHits == 0 ? 0 : (double)accuracy.MatchedHits / accuracy.LogHits, baseline is { LogHits: > 0 } hitsBaseline ? (double)hitsBaseline.MatchedHits / hitsBaseline.LogHits : null);
        Headline(builder, "exact replay damage / log", accuracy.LogDamage == 0 ? 0 : accuracy.ExactDamage / accuracy.LogDamage, baseline is { LogDamage: > 0 } exactBaseline ? exactBaseline.ExactDamage / exactBaseline.LogDamage : null);
        Headline(builder, "free dice mean / log", accuracy.FreeDiceLogDamage == 0 ? 0 : accuracy.FreeDiceMean / accuracy.FreeDiceLogDamage, baseline is { FreeDiceLogDamage: > 0 } freeDiceBaseline ? freeDiceBaseline.FreeDiceMean / freeDiceBaseline.FreeDiceLogDamage : null);
        Headline(builder, "mean log percentile in free dice", accuracy.MeanFreeDiceLogPercentile, baseline?.MeanFreeDiceLogPercentile);

        builder.AppendLine();
        builder.AppendLine("fight                              player            hits matched  exact/log  dice/log  log pct  clean steps  forced");
        foreach (var fightResult in accuracy.FightResults)
        {
            var fight = $"{fightResult.ReportCode}#{fightResult.FightId} {fightResult.FightName}".PadRight(34)[..34];
            builder.AppendLine($"{fight} {fightResult.PlayerName.PadRight(16)[..16]}  {Ratio(fightResult.MatchedHits, fightResult.LogHits),12:P1}  {Ratio(fightResult.ExactDamage, fightResult.LogDamage),9:P1}  " +
                          $"{Ratio(fightResult.FreeDiceMean, fightResult.LogDamage),8:P1}  {fightResult.FreeDiceLogPercentile,7:P0}  {fightResult.PassedSteps,5}/{fightResult.TotalSteps,-5}  {fightResult.ForcedCasts,6}");
        }

        builder.AppendLine();
        builder.AppendLine("id        ability               log hits  matched  engine-only  log dmg        exact/log  dice/log  normal (n)       crit (n)");
        foreach (var ability in accuracy.Abilities)
        {
            builder.AppendLine($"{ability.Id,-9} {ability.Name.PadRight(20)[..20]}  {ability.LogHits,8}  {ability.MatchedHits,7}  {ability.EngineOnlyHits,11}  {ability.LogDamage,13:N0}  " +
                          $"{Ratio(ability.ExactDamage, ability.LogDamage),9:P1}  {Ratio(ability.FreeDiceMean, ability.FreeDiceLogDamage),8:P1}  " +
                          $"{(ability.NormalN == 0 ? "-" : $"{ability.NormalRatio:F3} ({ability.NormalN})"),-15}  {(ability.CritN == 0 ? "-" : $"{ability.CritRatio:F3} ({ability.CritN})")}");
        }

        builder.AppendLine();
        builder.AppendLine("most common issues over all fights:");
        foreach (var issue in accuracy.Issues) builder.AppendLine($"{issue.Count,6} [{issue.Category}] {issue.Subject}: {issue.Example}");
        if (accuracy.UnmodeledAbilities.Count > 0)
        {
            builder.AppendLine();
            builder.AppendLine("unmodeled abilities: " + string.Join(", ", accuracy.UnmodeledAbilities.OrderByDescending(u => u.Value).Select(u => $"{u.Key} ({u.Value})")));
        }
        if (accuracy.UnmodeledCustomizations.Count > 0)
        {
            builder.AppendLine("unmodeled customizations: " + string.Join(", ", accuracy.UnmodeledCustomizations));
        }
        if (accuracy.Health != null) FormatHealth(builder, accuracy.Health);
        return builder.ToString();
    }

    internal static void FormatHealth(StringBuilder builder, HealthMeasure.Tables tables)
    {
        var takenTotal = tables.Taken.Sum(r => r.LogAmount);
        builder.AppendLine();
        builder.AppendLine("damage taken: each enemy ability's hits on the hero in exact replay; after mitigation, the log's T = absorbed + H; health lost, the log's H = 0 with an absorb pool left, else max(amount + overkill - the absorbs' parts, 0); calibration is after mitigation; compared: the hits whose log has unmitigated = amount + mitigated + absorbed");
        builder.AppendLine($"  hits with the log's rule of school and preset (an ID of no creature hit): {tables.Taken.Sum(r => r.ByLogRule):N0} of {tables.Taken.Sum(r => r.Hits):N0}, in {tables.Taken.Count(r => r.ByLogRule > 0)} rows");
        builder.AppendLine("id        ability               hits  compared  sum broken  log mitigated  engine mitigated   log absorbed  engine absorbed   log after mit  engine after mit  share   calibration  within 2%   log health  engine health  health cal");
        foreach (var row in tables.Taken)
        {
            builder.AppendLine($"{row.Id,-9} {row.Name.PadRight(20)[..20]}  {row.Hits,5}  {row.Compared,8}  {row.SumBroken,10}  {row.LogMitigated,13:N0}  {row.EngineMitigated,16:N0}  " +
                          $"{row.LogAbsorbed,13:N0}  {row.EngineAbsorbed,15:N0}  {row.LogAmount,14:N0}  {row.EngineAmount,16:N0}  {Ratio(row.LogAmount, takenTotal),5:P1}  " +
                          $"{Calibration(row.Calibration, row.LogAmount, takenTotal),11}  {row.WithinTwoPercent,9}  {row.LogHealthLoss,11:N0}  {row.EngineHealthLoss,13:N0}  {row.HealthCalibration,10:F3}");
        }
        builder.AppendLine($"  total after mitigation: engine {tables.Taken.Sum(r => r.EngineAmount):N0} against {takenTotal:N0}; health lost: engine {tables.Taken.Sum(r => r.EngineHealthLoss):N0} against {tables.Taken.Sum(r => r.LogHealthLoss):N0}");

        builder.AppendLine();
        builder.AppendLine("outcomes: the hits on the hero by outcome; exact expected: the sum of each hit's chance in exact replay; free dice expected: the same, the mean over the runs");
        builder.AppendLine("outcome   log count  exact expected  free dice expected");
        foreach (var row in tables.Outcomes)
        {
            builder.AppendLine($"{row.Outcome,-8}  {row.LogCount,9:N0}  {row.ExactExpected,14:N1}  {(row.FreeDiceExpected is { } freeDice ? freeDice.ToString("N1") : "-"),18}");
        }

        var healTotal = tables.Healing.Sum(r => r.LogRaw);
        builder.AppendLine();
        builder.AppendLine("healing: each heal ID of the hero's; raw is amount + overheal over the pairs of an engine heal and its log heal; then amount and overheal over every heal");
        builder.AppendLine("id        heal                  log heals  engine heals  pairs        log raw     engine raw  share   calibration  log crits  engine crits  within spread     log amount  engine amount   log overheal  engine overheal");
        foreach (var row in tables.Healing)
        {
            builder.AppendLine($"{row.Id,-9} {row.Name.PadRight(20)[..20]}  {row.LogHeals,9}  {row.EngineHeals,12}  {row.Paired,5}  {row.LogRaw,13:N0}  {row.EngineRaw,13:N0}  " +
                          $"{Ratio(row.LogRaw, healTotal),5:P1}  {Calibration(row.Calibration, row.LogRaw, healTotal),11}  {row.LogCrits,9}  {row.EngineCrits,12}  {row.WithinSpread,13}  " +
                          $"{row.LogAmount,13:N0}  {row.EngineAmount,13:N0}  {row.LogOverheal,13:N0}  {row.EngineOverheal,15:N0}");
        }

        var absorbTotal = tables.Absorbs.Where(r => r.ByHero).Sum(r => r.LogApplied);
        builder.AppendLine();
        builder.AppendLine("absorbs: each absorb ID, the hero's and other casters' on the hero (the log's amounts in the engine); calibration is the engine's applied amount over the log's");
        builder.AppendLine("id        absorb                caster  log applications  engine applications    log applied  engine applied  calibration   log absorbed  engine absorbed");
        foreach (var row in tables.Absorbs)
        {
            builder.AppendLine($"{row.Id,-9} {row.Name.PadRight(20)[..20]}  {(row.ByHero ? "hero" : "other"),-6}  {row.LogApplications,16}  {row.EngineApplications,19}  {row.LogApplied,13:N0}  " +
                          $"{row.EngineApplied,14:N0}  {(row.ByHero ? Calibration(row.Calibration, row.LogApplied, absorbTotal) : "-"),11}  {row.LogAbsorbed,13:N0}  {row.EngineAbsorbed,15:N0}");
        }

        if (tables.Effects is { Count: > 0 } effects)
        {
            builder.AppendLine();
            builder.AppendLine("member effects: each member effect ID of the hero's; on the hero: the log's absorbed parts of it and the hero's damage of it on itself before absorbs; calibration is the engine's amount over the log's");
            builder.AppendLine("id        effect                log count  engine count     log amount  engine amount  calibration");
            foreach (var row in effects)
            {
                builder.AppendLine($"{row.Id,-9} {row.Name.PadRight(20)[..20]}  {row.LogCount,9}  {row.EngineCount,12}  {row.LogAmount,13:N0}  {row.EngineAmount,13:N0}  " +
                              $"{(row.LogAmount > 0 ? $"{row.Calibration:F3}{(HealthMeasure.OnTarget(row.Calibration) ? "  " : " *")}" : "-"),11}");
            }
        }

        var health = tables.Health;
        builder.AppendLine();
        builder.AppendLine("health: the hero's health in the log at each hit taken and heal of another's, against the engine's nearer reading");
        builder.AppendLine($"  readings {health.Readings}, corrections {health.Corrections} ({health.CorrectionShare:P1} of {health.HitsTaken} hits taken{(tables.HealthOnTarget() ? "" : ", off target")}), " +
                      $"mean share difference {health.MeanShareDifference:+0.000;-0.000;0.000}, mean absolute share difference {health.MeanAbsoluteShareDifference:F3}, " +
                      $"mean max health engine/log {health.MeanMaxHealthRatio:F3}");
    }

    private static string Calibration(double calibration, double value, double total)
    {
        if (value <= 0) return "-";
        var targeted = total > 0 && value >= HealthMeasure.TargetShare * total;
        return $"{calibration:F3}{(targeted && !HealthMeasure.OnTarget(calibration) ? " *" : "  ")}";
    }

    private static void Headline(StringBuilder builder, string name, double value, double? baseline) =>
        builder.AppendLine($"  {name,-34} {value,8:P1}" + (baseline is { } baselineValue ? $"   baseline {baselineValue,8:P1}   change {value - baselineValue:+0.0%;-0.0%;0.0%}" : ""));

    private static double Ratio(double numerator, double denominator) => denominator == 0 ? 0 : numerator / denominator;
}
