using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// Replays every downloaded fight (data/fights) for its Sylvie players alone, and prints per damage ID how the engine's hits
/// compare with the log's, each heal ID's calibration, and the replay's most common issues. With no such fight downloaded it
/// does nothing. SYLVIE_FIGHT (a report code, or report code and fight ID as "code_fight") limits it to one fight;
/// SYLVIE_HEAL_ID prints that heal ID's pairs with Sylvie's state at each heal; SYLVIE_PROFILE writes the imported character
/// as a .simc profile.
/// Run with: dotnet test --filter SylvieReplayTests
/// </summary>
public class SylvieReplayTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Sylvie_Fights_Replay()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        string? only = Environment.GetEnvironmentVariable("SYLVIE_FIGHT");
        int? healId = int.TryParse(Environment.GetEnvironmentVariable("SYLVIE_HEAL_ID"), out int h) ? h : null;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            if (only != null && only != reportCode && only != $"{reportCode}_{fightId}") continue;
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero == "Sylvie"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.Character == null)
                {
                    output.WriteLine($"{player.Name} {reportCode} fight {fightId}: no character information");
                    continue;
                }
                if (Environment.GetEnvironmentVariable("SYLVIE_PROFILE") is { } profileFile)
                {
                    var build = script.Character!;
                    build.Augmentations = build.Augmentations.Where(t => FellowshipSim.Core.Catalog.CreateAugmentation(t.Id, t.Rank) != null).ToList();
                    build.Glyphs = build.Glyphs.Where(b => FellowshipSim.Core.Catalog.CreateGlyph(b.Id, b.Rank) != null).ToList();
                    File.WriteAllText(profileFile, new FellowshipSim.Core.Import.SimcProfile(build, "").Format());
                }
                var options = new ReplayOptions { StopOnFirstFailure = false };
                var hero = (Sylvie)ReplayDriver.CreateHero(script);
                var states = new List<string>();
                if (healId != null)
                {
                    hero.OnHealingDone += (done, ability, member, ctx) =>
                    {
                        var now = ctx.CurrentTime;
                        states.Add($"vines {hero.Garden.Vines(now)} embrace {hero.Auras.HasAura(FluttercallProtect.Embrace, now)} " +
                                   $"haven {member.Actor.Auras.HasAura(SafeHaven.Buff, now)} hp {(member.Health.Current - done.Amount) / member.Health.Max:F2} inc {ctx.MemberStat(member, StatType.IncomingHealMultiplier):F2} " +
                                   $"int {hero.PrimaryAttribute(now):F1} exp {hero.Expertise(now):F3} crit {done.IsCrit}");
                    };
                }
                var result = new ReplayDriver(hero, script, options).Run();
                var (engineDamage, logDamage) = ReplayReportWriter.DamageTotals(result);
                output.WriteLine($"{player.Name} {reportCode} fight {fightId} ({script.FightDate:yyyy-MM-dd}): {result.MatchedLogHits}/{result.LogHits} hits, " +
                                 $"damage {engineDamage / logDamage:P1} of log, {result.PassedSteps}/{result.Steps.Count} clean steps, " +
                                 $"{result.ForcedCasts.Count} forced casts");
                foreach (var group in result.Heals.Where(p => p.Log != null).GroupBy(p => p.Id).OrderByDescending(g => g.Sum(p => p.Log!.Raw)))
                {
                    double log = group.Sum(p => p.Log!.Raw), engine = group.Sum(p => p.Engine.Raw);
                    output.WriteLine($"  heal {group.Key,8} {group.First().Name,-28} pairs {group.Count(),6} log raw {log,14:N0} engine/log {engine / log:F3}");
                    // The pairs by the log's crit and the engine's crit: a log crit paired with an engine non-crit reads about 0.5.
                    foreach (var kind in group.GroupBy(p => (Log: p.Log!.Crit, Engine: p.Engine.IsCrit)).OrderBy(k => k.Key.Log).ThenBy(k => k.Key.Engine))
                        output.WriteLine($"    log {(kind.Key.Log ? "crit" : "hit "),-4} engine {(kind.Key.Engine ? "crit" : "hit "),-4} pairs {kind.Count(),6} " +
                                         $"engine/log {kind.Sum(p => p.Engine.Raw) / kind.Sum(p => p.Log!.Raw):F3}");
                }
                if (healId != null)
                {
                    int shown = 0;
                    for (int i = 0; i < result.Heals.Count && i < states.Count && shown < 400; i++)
                    {
                        var p = result.Heals[i];
                        if (p.Id != healId || p.Time > 75) continue;
                        shown++;
                        output.WriteLine($"  {p.Time,8:F3} t{p.Target} log {p.Log?.Raw ?? 0,8:F0}{(p.Log?.Crit == true ? "c" : " ")} engine {p.Engine.Raw,8:F0}{(p.Engine.IsCrit ? "c" : " ")} " +
                                         $"ratio {p.Engine.Raw / (p.Log?.Raw ?? 1):F3} | {states[i]}");
                    }
                }
                ExactReplayAssertions.Hold(result);
            }
        }
    }
}
