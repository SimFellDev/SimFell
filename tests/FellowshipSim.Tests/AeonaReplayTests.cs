using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Replays every downloaded fight (data/fights) for its Aeona players alone, and prints per damage ID how the engine's hits
/// compare with the log's, and the replay's most common issues. With no such fight downloaded it does nothing. AEONA_FIGHT (a
/// report code, or report code and fight ID as "code_fight") limits it to one fight.
/// Run with: dotnet test --filter AeonaReplayTests
/// </summary>
public class AeonaReplayTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Aeona_Fights_Replay()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        string? only = Environment.GetEnvironmentVariable("AEONA_FIGHT");
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            if (only != null && only != reportCode && only != $"{reportCode}_{fightId}") continue;
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero == "Aeona"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.Character == null)
                {
                    output.WriteLine($"{player.Name} {reportCode} fight {fightId}: no character information");
                    continue;
                }
                // AEONA_PROFILE writes the imported character as a .simc profile, less the augmentations and glyphs the catalog
                // does not have (data/profiles/Aeona is PFtrX9RZJxmv1QfT fight 2's).
                if (Environment.GetEnvironmentVariable("AEONA_PROFILE") is { } profileFile && only != null)
                {
                    var build = script.Character!;
                    build.Augmentations = build.Augmentations.Where(t => FellowshipSim.Core.Catalog.CreateAugmentation(t.Id, t.Rank) != null).ToList();
                    build.Glyphs = build.Glyphs.Where(b => FellowshipSim.Core.Catalog.CreateGlyph(b.Id, b.Rank) != null).ToList();
                    File.WriteAllText(profileFile, new FellowshipSim.Core.Import.SimcProfile(build, "").Format());
                }
                // AEONA_CHARACTER writes the imported character as JSON (Fixtures/aeona_character.json is PFtrX9RZJxmv1QfT fight 2's).
                if (Environment.GetEnvironmentVariable("AEONA_CHARACTER") is { } characterFile && only != null)
                {
                    File.WriteAllText(characterFile, System.Text.Json.JsonSerializer.Serialize(script.Character,
                        new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                }
                var options = new ReplayOptions { StopOnFirstFailure = false };
                var hero = ReplayDriver.CreateHero(script);
                // AEONA_EFFECTS writes each staggered part and Stagger tick on Aeona's own member (time, log ID, amount).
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
                foreach (var group in result.Steps.SelectMany(s => s.Issues).GroupBy(i => (i.Category, i.Subject)).OrderByDescending(g => g.Count()).Take(20))
                {
                    output.WriteLine($"{group.Count(),5} [{group.Key.Category}] {group.Key.Subject}: {group.First().Message}");
                }
                // Each cast's Mana and Chrona against the log's: the casts more than 5% of the maximum apart, and the largest gap.
                foreach (var resource in new[] { FellowshipSim.Core.Heroes.Aeona.Aeona.Mana, FellowshipSim.Core.Heroes.Aeona.Aeona.Chrona })
                {
                    var gaps = result.Steps.SelectMany(s => s.Resources.Where(r => r.Resource == resource.Name)
                        .Select(r => (s.Time, s.AbilityName, Gap: r.Engine - r.Log))).ToList();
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
}
