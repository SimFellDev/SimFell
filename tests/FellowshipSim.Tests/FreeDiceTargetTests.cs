using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;

namespace FellowshipSim.Tests;

/// <summary>
/// Free dice's targets and missed hits against the log, one free dice run (seed 1) of a downloaded fight. Each test does
/// nothing without its fight in data/fights.
/// </summary>
public class FreeDiceTargetTests
{
    /// <summary>
    /// A multi-target hit strikes the enemies of the log's group of its damage ID (<see cref="HitLedger.ClaimGroup"/>).
    /// The Vehement's eruption lands with Time Shard: 0.2 s after the cast in the log and at the cast in free dice, so the
    /// cast's window of engaged enemies held 6 of the eruption's 23 (3ZFzwxmn4JaYqR12 fight 3 @ 43.322). Before, the run
    /// had 87 eruption hits of the log's 231.
    /// </summary>
    [Fact]
    public async Task Vehement_Eruptions_Strike_The_Logged_Enemies()
    {
        if (await FreeDiceHits("Aeona", "3ZFzwxmn4JaYqR12", 3) is not { } hits) return;
        var (log, dice) = hits;
        int id = LogIds.Effect(FellowshipSim.Core.Customization.Glyphs.TheVehement.DamageEffectId);
        Assert.Equal(231, log(id));
        Assert.Equal(231, dice(id));
    }

    /// <summary>
    /// A Grand Design's Soulbrand brands the first 4 of the enemies the outcome source keeps, so free dice brands the log's
    /// enemies of the cast. Before, it filled its 4 places from the enemies in their list order and kept the engaged ones:
    /// YFXWfABdbaMRPV6Q fight 6 had a mean of 699 brand ticks over 10 runs, of the log's 1,908.
    /// </summary>
    [Fact]
    public async Task Grand_Design_Soulbrands_Brand_The_Logged_Enemies()
    {
        if (await FreeDiceHits("Vigour", "YFXWfABdbaMRPV6Q", 6) is not { } hits) return;
        var (log, dice) = hits;
        int ticks = FellowshipSim.Core.Heroes.Vigour.Abilities.Soulbrand.DotLogId;
        int remnant = FellowshipSim.Core.Heroes.Vigour.Abilities.Soulbrand.RemnantLogId;
        Assert.Equal(1908, log(ticks));
        Assert.Equal(1800, dice(ticks));
        Assert.Equal(157, log(remnant));
        Assert.Equal(151, dice(remnant));
    }

    /// <summary>The log's hits and one free dice run's hits by damage ID, for the hero's slice of the fight.</summary>
    private static async Task<(Func<int, int> Log, Func<int, int> Dice)?> FreeDiceHits(string hero, string reportCode, int fightId)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        foreach (var (report, fight, playerId) in library.ListDownloadedFights())
        {
            if (report != reportCode || fight != fightId) continue;
            byte[] raw = await library.GetRawFightBytesAsync(null, report, fight, playerId);
            if (ReplayScriptBuilder.Players(raw).FirstOrDefault(p => p.Id == playerId && p.Hero == hero) is not { } player) continue;
            var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
            var hits = new Dictionary<int, int>();
            var heroUnit = ReplayDriver.CreateHero(script);
            heroUnit.OnDamageDealt += (in dmg) => hits[dmg.AbilityId] = hits.GetValueOrDefault(dmg.AbilityId) + 1;
            new ReplayDriver(heroUnit, script, new ReplayOptions { FreeDiceSeed = 1, StopOnFirstFailure = false, ForceCasts = true }).Run();
            var log = script.Observations.Damage.GroupBy(d => d.AbilityId).ToDictionary(g => g.Key, g => g.Count());
            return (id => log.GetValueOrDefault(id), id => hits.GetValueOrDefault(id));
        }
        return null;
    }
}
