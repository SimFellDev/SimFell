using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class SylvieReplayTests(ITestOutputHelper output)
{
    private readonly record struct HitCrit(bool Log, bool Engine);

    [Fact]
    public async Task Sylvie_Fights_Replay()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var only = Environment.GetEnvironmentVariable("SYLVIE_FIGHT");
        int? healId = int.TryParse(Environment.GetEnvironmentVariable("SYLVIE_HEAL_ID"), out var parsedHealId) ? parsedHealId : null;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            if (only != null && only != reportCode && only != $"{reportCode}_{fightId}") continue;
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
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
                    var log = group.Sum(p => p.Log!.Raw);
                    var engine = group.Sum(p => p.Engine.Raw);
                    output.WriteLine($"  heal {group.Key,8} {group.First().Name,-28} pairs {group.Count(),6} log raw {log,14:N0} engine/log {engine / log:F3}");
                    foreach (var kind in group.GroupBy(p => new HitCrit(p.Log!.Crit, p.Engine.IsCrit)).OrderBy(k => k.Key.Log).ThenBy(k => k.Key.Engine))
                        output.WriteLine($"    log {(kind.Key.Log ? "crit" : "hit "),-4} engine {(kind.Key.Engine ? "crit" : "hit "),-4} pairs {kind.Count(),6} " +
                                         $"engine/log {kind.Sum(p => p.Engine.Raw) / kind.Sum(p => p.Log!.Raw):F3}");
                }
                if (healId != null)
                {
                    var shown = 0;
                    for (var i = 0; i < result.Heals.Count && i < states.Count && shown < 400; i++)
                    {
                        var heal = result.Heals[i];
                        if (heal.Id != healId || heal.Time > 75) continue;
                        shown++;
                        output.WriteLine($"  {heal.Time,8:F3} t{heal.Target} log {heal.Log?.Raw ?? 0,8:F0}{(heal.Log?.Crit == true ? "c" : " ")} engine {heal.Engine.Raw,8:F0}{(heal.Engine.IsCrit ? "c" : " ")} " +
                                         $"ratio {heal.Engine.Raw / (heal.Log?.Raw ?? 1):F3} | {states[i]}");
                    }
                }
                ExactReplayAssertions.Hold(result);
            }
        }
    }
}
