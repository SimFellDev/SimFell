using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class AbsorbedPairingTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("Helena", 75274, 75255)]
    [InlineData("Meiko", 17275, 17274)]
    [InlineData("Xavian", 77408, 77386)]
    [InlineData("Vigour", 17610, 17610)]
    [InlineData("Sylvie", 12395, 12395)]
    [InlineData("Aeona", 13812, 13812)]
    public async Task Each_Absorbed_Event_Of_An_Enemy_Pairs_With_Its_Hit(string heroName, int events, int paired)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var eventCount = 0;
        var pairedCount = 0;
        var over = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(x => x.Id == playerId && x.Hero.Equals(heroName, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null)) continue;
                var shares = HealthReplay.PairAbsorbed(script, new ReplayOptions().AbsorbedPairSeconds);
                var taken = shares.Values.SelectMany(s => s).ToHashSet(ReferenceEqualityComparer.Instance);
                foreach (var absorbedEvent in script.Observations.Absorbed.Where(a => a.Target == playerId && !script.Players.ContainsKey(a.Attacker.Id.ToString())))
                {
                    eventCount++;
                    if (taken.Contains(absorbedEvent)) pairedCount++;
                }
                over += shares.Count(s => !s.Key.MitigationUnlogged && s.Value.Sum(e => e.Amount) > s.Key.Absorbed + s.Value.Count + 1);
            }
        }
        output.WriteLine($"{heroName}: absorbed events of enemies {eventCount}, paired {pairedCount}");
        if (eventCount == 0) return;
        Assert.Equal(0, over);
        Assert.Equal(events, eventCount);
        Assert.Equal(paired, pairedCount);
    }
}
