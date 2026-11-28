using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The absorbed events on the hero paired with its hits (<c>HealthReplay.PairAbsorbed</c>), over the slices of the six tanks
/// and healers in data/fights: the events whose attacker is no player, and those of them paired with a hit. A hit's events
/// straddle a millisecond, and the pairing takes them nearest first within the hit's <c>absorbed</c>. Each hit's paired
/// events sum to its <c>absorbed</c> within 1 + 1 for each event. Without the fights it does nothing.
/// </summary>
public class AbsorbedPairingTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("Helena", 75274, 75255)]
    [InlineData("Meiko", 34172, 34157)]
    [InlineData("Xavian", 77408, 77386)]
    [InlineData("Vigour", 17610, 17610)]
    [InlineData("Sylvie", 10315, 10315)]
    [InlineData("Aeona", 13812, 13812)]
    public async Task Each_Absorbed_Event_Of_An_Enemy_Pairs_With_Its_Hit(string heroName, int events, int paired)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int n = 0, p = 0, over = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(x => x.Id == playerId && x.Hero.Equals(heroName, StringComparison.OrdinalIgnoreCase)))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null)) continue;
                var shares = HealthReplay.PairAbsorbed(script, new ReplayOptions().AbsorbedPairSeconds);
                var taken = shares.Values.SelectMany(s => s).ToHashSet(ReferenceEqualityComparer.Instance);
                foreach (var a in script.Observations.Absorbed.Where(a => a.Target == playerId && !script.Players.ContainsKey(a.Attacker.Id.ToString())))
                {
                    n++;
                    if (taken.Contains(a)) p++;
                }
                over += shares.Count(s => s.Value.Sum(e => e.Amount) > s.Key.Absorbed + s.Value.Count + 1);
            }
        }
        output.WriteLine($"{heroName}: absorbed events of enemies {n}, paired {p}");
        if (n == 0) return;
        Assert.Equal(0, over);
        Assert.Equal(events, n);
        Assert.Equal(paired, p);
    }
}
