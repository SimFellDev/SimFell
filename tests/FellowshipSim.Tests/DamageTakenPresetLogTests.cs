using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class DamageTakenPresetLogTests(ITestOutputHelper output)
{
    private sealed record Row(string Hero, int AbilityId, bool Tick, double Ratio, bool Lake);

    private static readonly Lazy<Task<List<Row>>> Rows = new(ReadRows);

    private static async Task<List<Row>> ReadRows()
    {
        var library = new ReplayLibrary(Path.Combine(TestPaths.RepositoryRoot, "data"));
        var rows = new List<Row>();
        foreach (var (reportCode, fightId, playerId) in library.ListDownloadedFights())
        {
            var raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero is "Vigour" or "Sylvie" or "Aeona"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                var lake = hero.PassiveAuras.Contains(TheLake.Buff);
                foreach (var pair in result.HitsTaken)
                {
                    var log = pair.Log;
                    if (!log.SumHolds || log.Overkill > 0 || pair.LogAfterMitigation < 20 || pair.EngineAfterMitigation <= 0) continue;
                    if (pair.Engine.Outcome != IncomingOutcomes.FromHitType(log.HitType)) continue;
                    rows.Add(new Row(player.Hero, log.AbilityId, log.Tick, pair.EngineAfterMitigation / pair.LogAfterMitigation, lake));
                }
            }
        }
        return rows;
    }

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? double.NaN : sorted[sorted.Count / 2];
    }

    private void Print(string label, List<double> ratios) =>
        output.WriteLine($"{label}: hits {ratios.Count}, median {Median(ratios):F4}, within 2% {ratios.Count(r => Math.Abs(r - 1) <= 0.02)}, at 1.15 or more {ratios.Count(r => r >= 1.15)}");

    [Fact]
    public async Task Arcane_Volleys_Direct_Hits_Take_The_Area_Presets_Avoidance()
    {
        var rows = await Rows.Value;
        var volley = rows.Where(r => r.AbilityId == 749 && !r.Tick).ToList();
        if (volley.Count == 0) return;
        var lake = volley.Where(r => r.Lake).Select(r => r.Ratio).ToList();
        var noLake = volley.Where(r => !r.Lake).Select(r => r.Ratio).ToList();
        Print("749 with The Lake", lake);
        Print("749 without The Lake", noLake);
        Assert.Equal(1.0, Median(lake), 3);
        Assert.Equal(1.0, Median(noLake), 3);
        Assert.Equal(140, lake.Count);
        Assert.Equal(128, lake.Count(r => Math.Abs(r - 1) <= 0.02));
        Assert.Equal(32, noLake.Count);
        Assert.Equal(31, noLake.Count(r => Math.Abs(r - 1) <= 0.02));
    }

    [Fact]
    public async Task A_Magic_Hit_Of_A_Physical_Area_Preset_Takes_No_School_Pair()
    {
        var rows = await Rows.Value;
        var tide = rows.Where(r => r.AbilityId is 598 or 1529).Select(r => r.Ratio).ToList();
        if (tide.Count == 0) return;
        Print("598 and 1529", tide);
        Assert.Equal(1.0, Median(tide), 3);
        Assert.Equal(258, tide.Count);
        Assert.Equal(218, tide.Count(r => Math.Abs(r - 1) <= 0.02));
    }

    [Fact]
    public async Task The_School_Is_The_Effects_Tag()
    {
        var rows = await Rows.Value;
        var tagged = rows.Where(r => r.AbilityId is 1834 or 2204).Select(r => r.Ratio).ToList();
        if (tagged.Count == 0) return;
        Print("1834 and 2204", tagged);
        Assert.Equal(1.0, Median(tagged), 3);
        Assert.Equal(40, tagged.Count);
        Assert.Equal(36, tagged.Count(r => Math.Abs(r - 1) <= 0.02));
    }
}
