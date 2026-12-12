using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class AeonaReplayTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Aeona_Fights_Replay()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var only = Environment.GetEnvironmentVariable("AEONA_FIGHT");
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            if (only != null && only != reportCode && only != $"{reportCode}_{fightId}") continue;
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero == "Aeona"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.Character == null)
                {
                    output.WriteLine($"{player.Name} {reportCode} fight {fightId}: no character information");
                    continue;
                }
                if (Environment.GetEnvironmentVariable("AEONA_PROFILE") is { } profileFile && only != null)
                {
                    var build = script.Character!;
                    build.Augmentations = build.Augmentations.Where(t => FellowshipSim.Core.Catalog.CreateAugmentation(t.Id, t.Rank) != null).ToList();
                    build.Glyphs = build.Glyphs.Where(b => FellowshipSim.Core.Catalog.CreateGlyph(b.Id, b.Rank) != null).ToList();
                    File.WriteAllText(profileFile, new FellowshipSim.Core.Import.SimcProfile(build, "").Format());
                }
                if (Environment.GetEnvironmentVariable("AEONA_CHARACTER") is { } characterFile && only != null)
                {
                    File.WriteAllText(characterFile, System.Text.Json.JsonSerializer.Serialize(script.Character,
                        new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                }
                var options = new ReplayOptions { StopOnFirstFailure = false };
                var hero = ReplayDriver.CreateHero(script);
                var effects = new List<string>();
                if (Environment.GetEnvironmentVariable("AEONA_EFFECTS") is { } effectsFile)
                {
                    hero.OnMemberEffect += (id, member, amount, c) =>
                    {
                        if (member == c.HeroMember) effects.Add(FormattableString.Invariant($"{c.CurrentTime.TotalSeconds:F3},{id},{amount:F0}"));
                    };
                }
                var result = new ReplayDriver(hero, script, options).Run();
                if (Environment.GetEnvironmentVariable("AEONA_EFFECTS") is { } file) File.WriteAllLines(file, effects);
                var (engineDamage, logDamage) = ReplayReportWriter.DamageTotals(result);
                output.WriteLine($"{player.Name} {reportCode} fight {fightId} ({script.FightDate:yyyy-MM-dd}): {result.MatchedLogHits}/{result.LogHits} hits, " +
                                 $"damage {engineDamage / logDamage:P1} of log, {result.PassedSteps}/{result.Steps.Count} clean steps, " +
                                 $"{result.ForcedCasts.Count} forced casts");
                foreach (var group in result.Steps.SelectMany(s => s.Issues).GroupBy(i => new ReplayIssueKind(i.Category, i.Subject)).OrderByDescending(g => g.Count()).Take(20))
                {
                    output.WriteLine($"{group.Count(),5} [{group.Key.Category}] {group.Key.Subject}: {group.First().Message}");
                }
                foreach (var resource in new[] { FellowshipSim.Core.Heroes.Aeona.Aeona.Mana, FellowshipSim.Core.Heroes.Aeona.Aeona.Chrona })
                {
                    var gaps = result.Steps.SelectMany(s => s.Resources.Where(r => r.Resource == resource.Name)
                        .Select(r => new ResourceGap(s.Time, s.AbilityName, r.Engine - r.Log))).ToList();
                    if (gaps.Count == 0) continue;
                    var worst = gaps.MaxBy(g => Math.Abs(g.Gap));
                    output.WriteLine(FormattableString.Invariant(
                        $"{resource.Name}: {gaps.Count} casts, {gaps.Count(g => Math.Abs(g.Gap) > 0.05 * resource.Max)} more than 5% of {resource.Max} apart; largest {worst.Gap:+0.0;-0.0} at {worst.Time:F3} ({worst.AbilityName})"));
                }
                foreach (var unmodeled in result.UnmodeledAbilities) output.WriteLine($"unmodeled ability {unmodeled.Key}: {unmodeled.Value}");
                foreach (var unmodeled in result.UnmodeledCustomizations) output.WriteLine($"unmodeled {unmodeled}");
                ExactReplayAssertions.Hold(result);
            }
        }
    }

    private readonly record struct ResourceGap(double Time, string AbilityName, double Gap);
}
