using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Replays every downloaded fight (data/fights) for its Vigour players alone, and prints per damage ID how the engine's
/// hits compare with the log's, and the replay's most common issues. With no such fight downloaded it does nothing.
/// VIGOUR_FIGHT (a report code, or report code and fight ID as "code_fight") limits it to one fight.
/// Run with: dotnet test --filter VigourReplayTests
/// </summary>
public class VigourReplayTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Vigour_Fights_Replay()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        string? only = Environment.GetEnvironmentVariable("VIGOUR_FIGHT");
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            if (only != null && only != reportCode && only != $"{reportCode}_{fightId}") continue;
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero == "Vigour"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                // A fight with no character information for its Vigour has no build to replay.
                if (script.Character == null)
                {
                    output.WriteLine($"{player.Name} {reportCode} fight {fightId}: no character information");
                    continue;
                }
                // VIGOUR_CHARACTER_JSON writes the imported character (the smoke tests' fixture is 1cAfr4DvZKzMqV76 fight 10's).
                if (Environment.GetEnvironmentVariable("VIGOUR_CHARACTER_JSON") is { } characterFile)
                {
                    File.WriteAllText(characterFile, System.Text.Json.JsonSerializer.Serialize(script.Character,
                        new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                }
                // VIGOUR_PROFILE writes it as a .simc profile, less the augmentations and glyphs the catalog does not have
                // (data/profiles/Vigour is 1cAfr4DvZKzMqV76 fight 10's).
                if (Environment.GetEnvironmentVariable("VIGOUR_PROFILE") is { } profileFile)
                {
                    var build = script.Character!;
                    build.Augmentations = build.Augmentations.Where(t => FellowshipSim.Core.Catalog.CreateAugmentation(t.Id, t.Rank) != null).ToList();
                    build.Glyphs = build.Glyphs.Where(b => FellowshipSim.Core.Catalog.CreateGlyph(b.Id, b.Rank) != null).ToList();
                    File.WriteAllText(profileFile, new FellowshipSim.Core.Import.SimcProfile(build, "").Format());
                }
                var options = new ReplayOptions { StopOnFirstFailure = false };
                var result = new ReplayDriver(ReplayDriver.CreateHero(script), script, options).Run();
                var (engineDamage, logDamage) = ReplayReportWriter.DamageTotals(result);
                output.WriteLine($"{player.Name} {reportCode} fight {fightId} ({script.FightDate:yyyy-MM-dd}): {result.MatchedLogHits}/{result.LogHits} hits, " +
                                 $"damage {engineDamage / logDamage:P1} of log, {result.PassedSteps}/{result.Steps.Count} clean steps, " +
                                 $"{result.ForcedCasts.Count} forced casts");
                Report(result, options);
                ExactReplayAssertions.Hold(result);
            }
        }
    }

    /// <summary>The exact replay of the Vigour slice of <paramref name="reportCode"/> fight <paramref name="fightId"/>; null when it is not downloaded.</summary>
    private static async Task<ReplayResult?> Replay(string reportCode, int fightId)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        foreach (var (code, fight, playerId) in library.ListDownloadedFights())
        {
            if (code != reportCode || fight != fightId) continue;
            byte[] raw = await library.GetRawFightBytesAsync(null, code, fight, playerId);
            if (!ReplayScriptBuilder.Players(raw).Any(p => p.Id == playerId && p.Hero == "Vigour")) continue;
            var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, playerId));
            return new ReplayDriver(ReplayDriver.CreateHero(script), script, new ReplayOptions { StopOnFirstFailure = false }).Run();
        }
        return null;
    }

    /// <summary>
    /// Each Dawnbreaker Orb hit of the log proves a touch's hit on its own enemy (<c>StrikesProofEnemy</c>). Before it, a hit
    /// went to the enemy drawn: D1fBhVPkwYKXWbpr fight 1 left 181 of 1,231 log hits without an engine hit, and
    /// XyGpcHjNaAzgk7mW fight 22 576 of 2,064.
    /// </summary>
    [Theory]
    [InlineData("D1fBhVPkwYKXWbpr", 1, 1231, 11)]
    [InlineData("XyGpcHjNaAzgk7mW", 22, 2064, 7)]
    public async Task Dawnbreaker_Orb_Hits_Strike_The_Logged_Enemy(string reportCode, int fightId, int logHits, int unmatchedAtMost)
    {
        if (await Replay(reportCode, fightId) is not { } result) return;
        int orb = FellowshipSim.Core.Heroes.Vigour.Abilities.DawnbreakerOrb.AbilityId;
        var matched = result.AllHits.Where(h => h.AbilityId == orb && h.Log != null && h.LandedTime.HasValue).Select(h => h.Log!).ToHashSet();
        var log = result.LogDamage.Where(h => h.AbilityId == orb).ToList();
        Assert.Equal(logHits, log.Count);
        Assert.InRange(log.Count(h => !matched.Contains(h)), 0, unmatchedAtMost);
    }

    private void Report(ReplayResult result, ReplayOptions options)
    {
        output.WriteLine("id        name                  log hits  matched  engine-only  log dmg      engine dmg   in spread  ratio(log/engine)");
        var logById = result.LogDamage.GroupBy(h => h.AbilityId).ToDictionary(g => g.Key, g => g.ToList());
        var engineById = result.AllHits.GroupBy(h => h.AbilityId).ToDictionary(g => g.Key, g => g.ToList());
        foreach (int id in logById.Keys.Union(engineById.Keys).OrderByDescending(id => logById.GetValueOrDefault(id)?.Sum(h => h.TotalAmount) ?? 0))
        {
            var log = logById.GetValueOrDefault(id) ?? [];
            var engine = engineById.GetValueOrDefault(id) ?? [];
            var matched = engine.Where(h => h.Log != null && h.LandedTime.HasValue).ToList();
            double ratio = matched.Sum(h => h.EngineAmount) > 0 ? matched.Sum(h => h.Log!.TotalAmount) / matched.Sum(h => h.EngineAmount) : 0;
            string name = (engine.FirstOrDefault()?.AbilityName ?? log.FirstOrDefault()?.AbilityName ?? "?").PadRight(20)[..20];
            output.WriteLine($"{id,-9} {name}  {log.Count,8}  {matched.Count,7}  {engine.Count - matched.Count,11}  {log.Sum(h => h.TotalAmount),11:N0}  {engine.Sum(h => h.EngineAmount),11:N0}  " +
                             $"{matched.Count(h => h.WithinRange),9}  {ratio,6:F3}");
        }
        foreach (var group in result.Steps.SelectMany(s => s.Issues).GroupBy(i => (i.Category, i.Subject)).OrderByDescending(g => g.Count()).Take(30))
        {
            output.WriteLine($"{group.Count(),5} [{group.Key.Category}] {group.Key.Subject}: {group.First().Message}");
        }
        // VIGOUR_ISSUE prints the first issues whose subject contains it, with their times.
        if (Environment.GetEnvironmentVariable("VIGOUR_ISSUE") is { } subject)
        {
            foreach (var issue in result.Steps.SelectMany(s => s.Issues).Where(i => i.Subject?.Contains(subject) == true).Take(15))
            {
                output.WriteLine($"  {issue.Time:F3} {issue.Message}");
            }
        }
        foreach (var unmodeled in result.UnmodeledAbilities) output.WriteLine($"unmodeled ability {unmodeled.Key}: {unmodeled.Value}");
        foreach (var unmodeled in result.UnmodeledCustomizations) output.WriteLine($"unmodeled {unmodeled}");
        foreach (var proc in result.ProcStats) output.WriteLine($"proc {proc.Key}: {proc.Procs}/{proc.Rolls} (expected {proc.ExpectedProcs:F1})");
        foreach (var forced in result.ForcedCasts.GroupBy(f => f.Split(':')[0][8..]).OrderByDescending(g => g.Count()).Take(12))
        {
            output.WriteLine($"forced {forced.Count()}: {forced.First()}");
        }
        output.WriteLine("");
        // VIGOUR_STEPS writes each step's time, ability, Mana (engine and log), the engine's haste and Spirit (engine and log).
        if (Environment.GetEnvironmentVariable("VIGOUR_STEPS") is { } steps)
        {
            File.WriteAllLines(steps, result.Steps.Select(s =>
            {
                var mana = s.Resources.FirstOrDefault(r => r.Resource == "Mana");
                var spirit = s.Resources.FirstOrDefault(r => r.Resource == "Spirit");
                return FormattableString.Invariant($"{s.Time:F3},{s.AbilityName},{mana?.Engine:F1},{mana?.Log:F1},{s.EngineHaste:F3},{spirit?.Engine:F1},{spirit?.Log:F1}");
            }));
        }
        if (Environment.GetEnvironmentVariable("VIGOUR_ORB") != null) ReportOrb(result);
        if (Environment.GetEnvironmentVariable("VIGOUR_HITS_CSV") is not { } dump) return;
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        File.WriteAllLines(dump, result.AllHits.Select(h => string.Format(inv, "{0:F3},{1},{2},{3:F1},{4},{5},{6},{7:F3},{8},{9:F3}",
            h.EngineTime, h.AbilityId, h.Target == null ? "" : $"{h.Target.Id}.{h.Target.Instance}", h.EngineAmount, h.Crit ? 1 : 0,
            h.Log == null ? "" : h.Log.TotalAmount.ToString("F0", inv), h.Log == null ? "" : h.Log.Time.ToString("F3", inv), h.TickFraction,
            h.State == null ? "" : string.Join(" ", h.State.Hero.Auras.Select(a => a.LogId > 0 ? a.LogId.ToString(inv) : a.Name.Replace(" ", "_"))),
            h.TargetHealthFraction)));
    }

    /// <summary>
    /// VIGOUR_ORB: Dawnbreaker Orb's log hits no engine hit matched, by their seconds after the orb's last cast, with the
    /// log's hits and the engine's matched hits of their touch (0.1 s).
    /// </summary>
    private void ReportOrb(ReplayResult result)
    {
        int orb = FellowshipSim.Core.Heroes.Vigour.Abilities.DawnbreakerOrb.AbilityId;
        var casts = result.Steps.Where(s => s.AbilityId == orb).Select(s => s.Time).OrderBy(t => t).ToList();
        var matched = result.AllHits.Where(h => h.AbilityId == orb && h.Log != null && h.LandedTime.HasValue).Select(h => h.Log!).ToHashSet();
        var log = result.LogDamage.Where(h => h.AbilityId == orb).OrderBy(h => h.Time).ToList();
        var bins = new SortedDictionary<string, (int Log, int Unmatched)>();
        var lines = new List<string>();
        foreach (var hit in log)
        {
            int i = casts.FindLastIndex(t => t <= hit.Time + 0.05);
            double after = i < 0 ? -1 : hit.Time - casts[i];
            string bin = after < 0 ? "before any cast" : after < 2.75 ? "a 0-2.75" : after < 4.25 ? "b 2.75-4.25" : after < 7.25 ? "c 4.25-7.25"
                : after < 7.6 ? "d 7.25-7.6" : "e 7.6+";
            int touchLog = log.Count(h => Math.Abs(h.Time - hit.Time) <= 0.05);
            int touchMatched = log.Count(h => Math.Abs(h.Time - hit.Time) <= 0.05 && matched.Contains(h));
            if (!matched.Contains(hit))
            {
                bin += touchMatched > 0 ? " (touch has a match)" : " (touch has none)";
                if (lines.Count < 40) lines.Add($"  {hit.Time:F3} +{after:F3} target {hit.Target.Id}.{hit.Target.Instance} touch log {touchLog} matched {touchMatched}");
            }
            var b = bins.GetValueOrDefault(bin);
            bins[bin] = (b.Log + 1, b.Unmatched + (matched.Contains(hit) ? 0 : 1));
        }
        output.WriteLine($"orb: {log.Count} log hits, {log.Count - log.Count(matched.Contains)} unmatched, {casts.Count} casts");
        foreach (var (bin, n) in bins) output.WriteLine($"  {bin}: {n.Log} log, {n.Unmatched} unmatched");
        foreach (var line in lines) output.WriteLine(line);
    }
}
