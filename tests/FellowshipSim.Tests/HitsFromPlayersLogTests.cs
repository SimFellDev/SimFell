using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The hits on a tank from players in data/fights (<see cref="ReplayObservations.HitsFromPlayers"/>), which the replay deals
/// from the log: Aeona's Stagger ticks (1002696, on the tank as their source), Xavian's Aura of Solace transfers (1002666,
/// his own), the tank's own ability IDs on itself in two Wraithtide Vault fights (3ZFzwxmn4JaYqR12 fight 1,
/// CwmX2Tb8GA6hyc1v fight 8), a Sylvie's or a Vigour's on the tank (WnrgRFNvqPAhGVLD fight 7), and the tank's effect
/// 1002942 on itself in Xul, The Blood Monolith fights (qfDZWM96TFN4tpca fight 5). Each hit's <c>absorbed</c> events pair with it as an enemy hit's do. The events left unpaired
/// are those of a hit the log has no damage event of, of a hit whose <c>absorbed</c> field is missing, and of a transfer
/// whose events another transfer of the same millisecond took. Without the fights it does nothing.
/// </summary>
public class HitsFromPlayersLogTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("Helena", 690, 0, 87, 1049, 244)]
    [InlineData("Meiko", 1513, 0, 80, 801, 42)]
    [InlineData("Xavian", 1658, 6726, 899, 7064, 1427)]
    public async Task The_Replay_Has_Each_Hit_From_A_Player(string heroName, int staggerTicks, int transfers, int others, int absorbedEvents, int unpaired)
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        int stagger = 0, transfer = 0, other = 0, lonely = 0, total = 0, fights = 0;
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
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
        Assert.Equal((staggerTicks, transfers, others, absorbedEvents, unpaired), (stagger, transfer, other, total, lonely));
    }
}
