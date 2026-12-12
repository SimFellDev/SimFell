using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;

namespace FellowshipSim.Tests;

public class FreeDiceTargetTests
{
    [Fact]
    public async Task Vehement_Eruptions_Strike_The_Logged_Enemies()
    {
        if (await FreeDiceHits("Aeona", "3ZFzwxmn4JaYqR12", 3) is not { } hits) return;
        var (log, dice) = hits;
        var id = LogIds.Effect(FellowshipSim.Core.Customization.Glyphs.TheVehement.DamageEffectId);
        Assert.Equal(231, log(id));
        Assert.Equal(231, dice(id));
    }

    [Fact]
    public async Task Time_Shards_The_Log_Shows_Landing_Nowhere_Count_Nothing()
    {
        if (await FreeDiceHits("Aeona", "WcTBrQNX46m9axqP", 7) is not { } hits) return;
        var (log, dice) = hits;
        var shard = FellowshipSim.Core.Heroes.Aeona.Abilities.TimeShard.AbilityId;
        var eruption = LogIds.Effect(FellowshipSim.Core.Customization.Glyphs.TheVehement.DamageEffectId);
        Assert.Equal(165, log(shard));
        Assert.Equal(165, dice(shard));
        Assert.Equal(316, log(eruption));
        Assert.Equal(316, dice(eruption));
    }

    [Fact]
    public async Task Grand_Design_Soulbrands_Brand_The_Logged_Enemies()
    {
        if (await FreeDiceHits("Vigour", "YFXWfABdbaMRPV6Q", 6) is not { } hits) return;
        var (log, dice) = hits;
        var ticks = FellowshipSim.Core.Heroes.Vigour.Abilities.Soulbrand.DotLogId;
        var remnant = FellowshipSim.Core.Heroes.Vigour.Abilities.Soulbrand.RemnantLogId;
        Assert.Equal(1908, log(ticks));
        Assert.Equal(1891, dice(ticks));
        Assert.Equal(157, log(remnant));
        Assert.Equal(157, dice(remnant));
    }

    private readonly record struct HitCounts(Func<int, int> Log, Func<int, int> Dice);

    private static async Task<HitCounts?> FreeDiceHits(string hero, string reportCode, int fightId)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        foreach (var (report, fight, playerId) in library.ListDownloadedFights())
        {
            if (report != reportCode || fight != fightId) continue;
            var raw = await library.GetRawFightBytesAsync(null, report, fight, playerId);
            if (ReplayScriptBuilder.Players(raw).FirstOrDefault(p => p.Id == playerId && p.Hero == hero) is not { } player) continue;
            var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
            var hits = new Dictionary<int, int>();
            var heroUnit = ReplayDriver.CreateHero(script);
            heroUnit.OnDamageDealt += (in dmg) => hits[dmg.AbilityId] = hits.GetValueOrDefault(dmg.AbilityId) + 1;
            new ReplayDriver(heroUnit, script, new ReplayOptions { FreeDiceSeed = 1, StopOnFirstFailure = false, ForceCasts = true }).Run();
            var log = script.Observations.Damage.GroupBy(d => d.AbilityId).ToDictionary(g => g.Key, g => g.Count());
            return new HitCounts(id => log.GetValueOrDefault(id), id => hits.GetValueOrDefault(id));
        }
        return null;
    }
}
