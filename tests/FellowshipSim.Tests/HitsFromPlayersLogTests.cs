using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class HitsFromPlayersLogTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("Helena", 690, 0, 87, 1049, 244)]
    [InlineData("Meiko", 2291, 0, 1320, 837, 45)]
    [InlineData("Xavian", 1658, 6726, 899, 7064, 1427)]
    public async Task The_Replay_Has_Each_Hit_From_A_Player(string heroName, int staggerTicks, int transfers, int others, int absorbedEvents, int unpaired)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var stagger = 0;
        var transfer = 0;
        var other = 0;
        var lonely = 0;
        var total = 0;
        var fights = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero.Equals(heroName, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                fights++;
                foreach (var hit in script.Observations.HitsFromPlayers)
                {
                    if (hit.AbilityId == 1002696) stagger++;
                    else if (hit.AbilityId == 1002666) transfer++;
                    else other++;
                }
                var players = script.Players.Keys.Select(int.Parse).ToHashSet();
                var paired = HealthReplay.PairAbsorbed(script, new ReplayOptions().AbsorbedPairSeconds).Values.SelectMany(v => v).ToHashSet(ReferenceEqualityComparer.Instance);
                var events = script.Observations.Absorbed.Where(a => a.Target == playerId && players.Contains(a.Attacker.Id)).ToList();
                total += events.Count;
                lonely += events.Count(a => !paired.Contains(a));
            }
        }
        if (fights == 0) return;
        output.WriteLine($"{heroName}: Stagger ticks {stagger}, Aura of Solace transfers {transfer}, others {other}; absorbed events of players' hits {total}, unpaired {lonely}");
        Assert.Equal(staggerTicks, stagger);
        Assert.Equal(transfers, transfer);
        Assert.Equal(others, other);
        Assert.Equal(absorbedEvents, total);
        Assert.Equal(unpaired, lonely);
    }
}
