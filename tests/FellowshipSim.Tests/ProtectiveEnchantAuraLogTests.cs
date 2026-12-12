using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class ProtectiveEnchantAuraLogTests(ITestOutputHelper output)
{
    private readonly record struct HitMoment(long Milliseconds, int AbilityId);

    [Fact]
    public async Task The_Defensive_Perk_Auras_Are_Up_At_The_Logs_Hits_Under_Them()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var duneLogId = LogIds.Effect(TheDune.BuffEffectId);
        var wolfLogId = LogIds.Effect(TheWolf.BuffEffectId);
        var under = new Dictionary<int, List<double>> { [duneLogId] = new(), [wolfLogId] = new() };
        var mismatched = new Dictionary<int, int> { [duneLogId] = 0, [wolfLogId] = 0 };
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero is "Vigour" or "Sylvie" or "Aeona"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var engineUp = new Dictionary<HitMoment, HashSet<int>>();
                hero.OnIncomingHit += (h, ctx) => engineUp[new HitMoment((long)Math.Round(ctx.CurrentTime.TotalSeconds * 1000), h.AbilityId)] =
                    hero.Auras.Active(ctx.CurrentTime).Select(a => a.LogId).Where(id => id == duneLogId || id == wolfLogId).ToHashSet();
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var logId in under.Keys)
                {
                    var events = script.Observations.Auras.Where(a => a.AbilityId == logId && a.Target.Id == playerId).OrderBy(a => a.Time).ToList();
                    if (events.Count == 0) continue;
                    foreach (var pair in result.HitsTaken)
                    {
                        var log = pair.Log;
                        if (!log.SumHolds || log.Overkill > 0 || pair.LogAfterMitigation < 20 || pair.EngineAfterMitigation <= 0) continue;
                        if (pair.Engine.Outcome != IncomingOutcomes.FromHitType(log.HitType)) continue;
                        if (logId == duneLogId && pair.School != DamageSchool.Magic) continue;
                        if (!engineUp.TryGetValue(new HitMoment((long)Math.Round(log.Time * 1000), log.AbilityId), out var up)) continue;
                        var last = events.LastOrDefault(a => a.Time <= log.Time - 0.001);
                        var logUp = last != null && last.IsGain;
                        if (logUp != up.Contains(logId)) mismatched[logId]++;
                        if (logUp) under[logId].Add(pair.EngineAfterMitigation / pair.LogAfterMitigation);
                    }
                }
            }
        }
        static double Median(List<double> values) => values.Count == 0 ? double.NaN : values.Order().ElementAt(values.Count / 2);
        foreach (var (id, ratios) in under)
            output.WriteLine($"{id}: hits under the log's aura {ratios.Count}, median {Median(ratios):F4}, at 2.0 {ratios.Count(r => r is > 1.9 and < 2.1)}; engine state off the log's {mismatched[id]}");
        if (under.Values.All(l => l.Count == 0)) return;
        Assert.Equal(1.0, Median(under[duneLogId]), 3);
        Assert.Equal(2, under[duneLogId].Count(r => r is > 1.9 and < 2.1));
        Assert.Equal(1.0, Median(under[wolfLogId]), 3);
        Assert.Equal(801, under[duneLogId].Count);
        Assert.Equal(944, under[wolfLogId].Count);
        Assert.Equal(3, mismatched[duneLogId]);
        Assert.Equal(2, mismatched[wolfLogId]);
    }
}
