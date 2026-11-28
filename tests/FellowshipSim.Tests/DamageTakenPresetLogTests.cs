using FellowshipSim.Core.Customization.ProtectiveEnchants;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// A logged hit's target terms are its damage effect's preset flags and its school tag (binary 0x1450DB100 and 0x145107A70,
/// build 26320967), against the combat logs: the hits on the Vigour, Sylvie and Aeona slices of data/fights, engine over log
/// damage after mitigation of each compared hit (the log's sum holds, the outcome is the log's, no overkill). Without the
/// fights each test does nothing.
/// </summary>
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
            byte[] raw = await library.GetRawFightBytesAsync(null, reportCode, fightId, playerId);
            foreach (var player in ReplayScriptBuilder.Players(raw).Where(p => p.Id == playerId && p.Hero is "Vigour" or "Sylvie" or "Aeona"))
            {
                var script = ReplayScript.FromJson(ReplayScriptBuilder.Build(raw, player.Id));
                if (script.FightDate is not { } date || !GamePatch.Current.Covers(date, null) || script.Character == null) continue;
                var hero = ReplayDriver.CreateHero(script);
                var result = new ReplayDriver(hero, script, new ReplayOptions { StopOnFirstFailure = false }).Run();
                bool lake = hero.PassiveAuras.Contains(TheLake.Buff);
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
        var l = values.Order().ToList();
        return l.Count == 0 ? double.NaN : l[l.Count / 2];
    }

    private void Print(string label, List<double> ratios) =>
        output.WriteLine($"{label}: hits {ratios.Count}, median {Median(ratios):F4}, within 2% {ratios.Count(r => Math.Abs(r - 1) <= 0.02)}, at 1.15 or more {ratios.Count(r => r >= 1.15)}");

    /// <summary>
    /// Arcane Volley (ability 749): a hit logged under 749 is effect 909, preset EnemyMagicalArea, with the Avoidance flag. The
    /// replay read the slot's first damaging effect, 908 (the DoT, EnemyMagicalOT, no Avoidance), and was 1.339 (Vigour), 1.319
    /// (Sylvie) and 1.152 (Aeona) of the log at 6a1cad6e. With 909's flags the hits of a hero with The Lake (Avoidance + 0.2,
    /// effect 2853) and of one without both sit at 1.000: 97 of 140 hits with The Lake within 2%, 10 at 1.15 or more, and 10
/// of 10 without it.
    /// </summary>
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
        Assert.Equal((140, 97, 10, 10),(lake.Count, lake.Count(r => Math.Abs(r - 1) <= 0.02), noLake.Count, noLake.Count(r => Math.Abs(r - 1) <= 0.02)));
    }

    /// <summary>
    /// High Tide (ability 598, effect 716) and Shatter (ability 1529, effect 2218): preset EnemyPhysicalArea, school tags
    /// EffectType.Magic.Water and EffectType.Magic.Earth. The magic pair needs its own flags, which the preset has clear, and
    /// the effects have no physical tag: the hits take neither pair. With the magic pair the replay was 0.859 (Vigour), 0.850
    /// (Sylvie) and 0.891 (Aeona) of the log on High Tide at 6a1cad6e. With neither pair, 185 of 250 hits are within 2% and 16
/// at 1.15 or more.
    /// </summary>
    [Fact]
    public async Task A_Magic_Hit_Of_A_Physical_Area_Preset_Takes_No_School_Pair()
    {
        var rows = await Rows.Value;
        var tide = rows.Where(r => r.AbilityId is 598 or 1529).Select(r => r.Ratio).ToList();
        if (tide.Count == 0) return;
        Print("598 and 1529", tide);
        Assert.Equal(1.0, Median(tide), 3);
        Assert.Equal((250, 185),(tide.Count, tide.Count(r => Math.Abs(r - 1) <= 0.02)));
    }

    /// <summary>
    /// The school is the damage effect's tag, Physical tested first, where the export's <c>schools</c> text differs: Winter
    /// Cataclysm (ability 1834, effect 2529, text Magic, tag EffectType.Physical) and Sanguine Maelstrom (ability 2204, effect
    /// 3076, text Physical, tag EffectType.Magic.Blood). By the text the replay was 0.900 (Aeona, 1834) and 1.127 (Sylvie,
    /// 2204) of the log at 6a1cad6e.
    /// </summary>
    [Fact]
    public async Task The_School_Is_The_Effects_Tag()
    {
        var rows = await Rows.Value;
        var tagged = rows.Where(r => r.AbilityId is 1834 or 2204).Select(r => r.Ratio).ToList();
        if (tagged.Count == 0) return;
        Print("1834 and 2204", tagged);
        Assert.Equal(1.0, Median(tagged), 3);
        Assert.Equal((34, 29), (tagged.Count, tagged.Count(r => Math.Abs(r - 1) <= 0.02)));
    }
}
