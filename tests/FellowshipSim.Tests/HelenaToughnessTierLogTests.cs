using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The Toughness tier of a hit on Helena against the combat logs, over the Helena slices of data/fights. A hit's event has
/// her Toughness (resource type 3) in its <c>targetResources</c>, and her event before it has the reading before. Where the
/// two readings are of different tiers, the hit's reduction is the higher tier's: the exact replay's damage after mitigation
/// over the log's is 1.000 at the median, with the hit taking the higher reading (<see cref="LogHitTaken.ResourceShare"/>),
/// on the 463 hits whose reading at the hit is the higher and on the 1,457 whose reading before it is (21,490 have one
/// tier). Before the replay took the readings at hits, its tier came from the Toughness of her latest cast less her hits
/// since, and the hits of a tier below the log's read 1.10 to 1.33
/// (data/research/tank-healer/tank-residue/Helena-mit-before.txt). Without the fights it does nothing.
/// </summary>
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
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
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
                    double ratio = pair.EngineAfterMitigation / pair.LogAfterMitigation;
                    int tierAt = Helena.ToughnessTier(at), tierBefore = Helena.ToughnessTier(before);
                    (tierAt > tierBefore ? atHigher : tierBefore > tierAt ? beforeHigher : same).Add(ratio);
                }
            }
        }
        static double Median(List<double> l) => l.Order().ElementAt(l.Count / 2);
        output.WriteLine($"tier at the hit higher: {atHigher.Count}, median {(atHigher.Count > 0 ? Median(atHigher) : 0):F4}; before higher: {beforeHigher.Count}, median {(beforeHigher.Count > 0 ? Median(beforeHigher) : 0):F4}; same tier: {same.Count}");
        if (same.Count == 0) return;
        Assert.Equal(1.0, Median(atHigher), 3);
        Assert.Equal(1.0, Median(beforeHigher), 3);
        Assert.Equal(1.0, Median(same), 3);
        Assert.Equal((463, 1457, 21490), (atHigher.Count, beforeHigher.Count, same.Count));
    }
}
