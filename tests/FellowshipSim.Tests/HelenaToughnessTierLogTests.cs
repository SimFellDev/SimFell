using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class HelenaToughnessTierLogTests(ITestOutputHelper output)
{
    [Fact]
    public async Task A_Hit_Takes_The_Tier_Of_The_Higher_Of_Its_Two_Readings()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var atHigher = new List<double>();
        var beforeHigher = new List<double>();
        var same = new List<double>();
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals("Helena", StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                foreach (var pair in result.HitsTaken)
                {
                    var log = pair.Log;
                    if (!log.SumHolds || log.Overkill > 0 || pair.LogAfterMitigation < 20 || pair.EngineAfterMitigation <= 0) continue;
                    if (pair.Engine.Outcome != IncomingOutcomes.FromHitType(log.HitType)) continue;
                    if (log.ResourceSharesAt?.GetValueOrDefault(3) is not { } at || log.ResourceSharesBefore?.GetValueOrDefault(3) is not { } before) continue;
                    var ratio = pair.EngineAfterMitigation / pair.LogAfterMitigation;
                    var tierAt = Helena.ToughnessTier(at);
                    var tierBefore = Helena.ToughnessTier(before);
                    (tierAt > tierBefore ? atHigher : tierBefore > tierAt ? beforeHigher : same).Add(ratio);
                }
            }
        }
        static double Median(List<double> ratios) => ratios.Order().ElementAt(ratios.Count / 2);
        output.WriteLine($"tier at the hit higher: {atHigher.Count}, median {(atHigher.Count > 0 ? Median(atHigher) : 0):F4}; before higher: {beforeHigher.Count}, median {(beforeHigher.Count > 0 ? Median(beforeHigher) : 0):F4}; same tier: {same.Count}");
        if (same.Count == 0) return;
        Assert.Equal(1.0, Median(atHigher), 3);
        Assert.Equal(1.0, Median(beforeHigher), 3);
        Assert.Equal(1.0, Median(same), 3);
        Assert.Equal(463, atHigher.Count);
        Assert.Equal(1457, beforeHigher.Count);
        Assert.Equal(21490, same.Count);
    }
}
