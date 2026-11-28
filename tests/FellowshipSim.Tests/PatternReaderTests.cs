using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The pattern reader (<see cref="PatternReader"/>) over named whole-fight files of patch 0.5.1.0: the kinds it finds, their
/// hits and casts, the pattern's base damage a second against the log's, and the default list over every file of the
/// patch. Without the files a test does nothing.
/// </summary>
public class PatternReaderTests(ITestOutputHelper output)
{
    private static string? Path(string fight)
    {
        string path = System.IO.Path.Combine(TestPaths.RepositoryRoot, "data", "fights", $"{fight}.raw.json");
        return File.Exists(path) ? path : null;
    }

    // The log's base amount a second over the fight's seconds in combat, and the pattern's.
    private static (double Log, double Pattern) Rates(PatternReading reading)
    {
        double seconds = reading.Seconds(IncomingHitPhase.Any);
        return (reading.Groups.Sum(g => g.BaseAmount) / seconds,
            reading.Kinds().Sum(k => reading.PatternRate(k) * reading.Seconds(k.Phase)) / seconds);
    }

    [Theory]
    [InlineData("1cAfr4DvZKzMqV76_fight10")]
    [InlineData("2NwV9b6jdhFnzXJk_fight2")]
    [InlineData("Ab1yCxVcNBHPz6t8_fight3")]
    [InlineData("2FWA9pVC1MjLKTzv_fight3")]
    public void A_Fights_Pattern_Has_The_Logs_Base_Damage_A_Second(string fight)
    {
        if (Path(fight) is not { } path)
        {
            output.WriteLine($"No {fight}.");
            return;
        }
        var reading = PatternReader.Read(File.ReadAllBytes(path), fight: fight);
        var (log, pattern) = Rates(reading);
        output.WriteLine($"{fight}: boss {reading.BossSeconds:F1} s, trash {reading.TrashSeconds:F1} s; log {log:F2}, pattern {pattern:F2} ({pattern / log:F5})");
        foreach (var g in reading.Groups) output.WriteLine($"  {g.Phase} {g.Name} {g.Target} {g.Count}: {g.Hits} hits, {g.Casts} casts");
        foreach (var k in reading.Kinds()) output.WriteLine($"  {IncomingHitLine.Format(k)}");
        // By the rate match: the residue is the amount's rounding to 0.1 and the interval's to 0.001.
        Assert.InRange(pattern / log, 0.98, 1.02);
    }

    [Fact]
    public void The_Reader_Finds_The_Kinds_Of_1cAfr4DvZKzMqV76_Fight_10()
    {
        if (Path("1cAfr4DvZKzMqV76_fight10") is not { } path) return;
        var reading = PatternReader.Read(File.ReadAllBytes(path));
        var kinds = reading.Kinds();
        output.WriteLine(string.Join("\n", kinds.Select(IncomingHitLine.Format)));
        foreach (var g in reading.Groups) output.WriteLine($"{g.Phase} {g.Name} {g.Target} {g.Count}: {g.Hits} hits, {g.Casts} casts");
        // Its boss phase (Ruins of Regath) has no auto attack line; its trash phase has one.
        Assert.Contains(kinds, k => k is { Name: PatternReader.AutoAttack, Target: IncomingHitTarget.Tank, Phase: IncomingHitPhase.Trash });
        Assert.Contains(kinds, k => k is { Name: PatternReader.Aoe, Target: IncomingHitTarget.All, Phase: IncomingHitPhase.Boss });
        Assert.Contains(kinds, k => k is { Name: PatternReader.PhysicalHit, Target: IncomingHitTarget.Tank, Phase: IncomingHitPhase.Boss });
        Assert.All(kinds, k => Assert.Contains(k.Name, PatternReader.KindNames));
        Assert.All(kinds, k => Assert.NotEqual(IncomingHitPhase.Any, k.Phase));
        Assert.All(kinds.Where(k => k.Name == PatternReader.Dot), k => Assert.True(k.Periodic));
        Assert.All(kinds.Where(k => k.Name == PatternReader.Aoe), k => Assert.Equal(IncomingHitTarget.All, k.Target));
        Assert.All(kinds.Where(k => k.Name == PatternReader.TankBuster), k => Assert.True(k.Amount >= PatternReader.TankBusterBaseAmount));
    }

    [Theory]
    [InlineData("1cAfr4DvZKzMqV76_fight10",
        "Boss physical_hit Tank 1 46/46; Boss physical_hit NotTank 1 8/8; Boss spell Tank 1 28/28; Boss spell Random 2 10/5; "
        + "Boss spell NotTank 1 37/37; Boss aoe All 1 1019/257; Trash auto_attack Tank 1 1138/1138; Trash auto_attack NotTank 1 4/4; "
        + "Trash physical_hit Tank 1 42/42; Trash physical_hit NotTank 1 88/88; Trash spell Tank 1 4/4; Trash spell NotTank 1 3/3; "
        + "Trash dot Tank 1 45/13; Trash dot NotTank 1 3/2")]
    [InlineData("2NwV9b6jdhFnzXJk_fight2",
        "Boss auto_attack Tank 1 199/199; Boss auto_attack NotTank 1 19/19; Boss tank_buster Tank 1 4/4; Boss physical_hit Tank 1 22/22; "
        + "Boss spell Tank 1 1/1; Boss dot Tank 1 17/5; Boss dot All 1 65/2; Boss dot NotTank 1 31/11; Trash auto_attack Tank 1 1983/1983; "
        + "Trash auto_attack NotTank 1 9/9; Trash physical_hit Tank 1 127/127; Trash physical_hit Random 2 4/2; Trash physical_hit NotTank 1 82/82; "
        + "Trash aoe All 1 45/9; Trash dot Tank 1 30/8; Trash dot All 1 119/1; Trash dot NotTank 1 114/19")]
    public void A_Fights_Groups_Have_Their_Hits_And_Casts(string fight, string groups)
    {
        if (Path(fight) is not { } path) return;
        var reading = PatternReader.Read(File.ReadAllBytes(path));
        string found = string.Join("; ", reading.Groups.Select(g => $"{g.Phase} {g.Name} {g.Target} {g.Count} {g.Hits}/{g.Casts}"));
        output.WriteLine(found);
        Assert.Equal(groups, found);
    }

    [Theory]
    [InlineData("1cAfr4DvZKzMqV76_fight10",
        "Boss physical_hit Tank 0.55/0.77; Boss physical_hit NotTank 0.24/0.32; Boss spell Tank 2/0.81; Boss spell NotTank 1.21/1.27; Boss aoe All 2/0.11; "
        + "Trash auto_attack Tank 1.28/1.24; Trash physical_hit Tank 1.46/1.33; Trash physical_hit NotTank 2/1.23; Trash dot Tank 1.42/1.09")]
    [InlineData("2NwV9b6jdhFnzXJk_fight2",
        "Boss auto_attack Tank 2/1.17; Boss auto_attack NotTank 1.24/1.44; Boss tank_buster Tank 0.01/0; Boss physical_hit Tank 0.89/0.76; Boss dot Tank 2/0.95; "
        + "Boss dot All 2/; Boss dot NotTank 2/1.27; Trash auto_attack Tank 2/1.41; Trash physical_hit Tank 2/1.03; Trash aoe All 2/1.11; Trash dot NotTank 2/1.42")]
    public void A_Fights_Lines_Have_The_Spreads_Of_Its_Amounts_And_Gaps(string fight, string spreads)
    {
        if (Path(fight) is not { } path) return;
        var reading = PatternReader.Read(File.ReadAllBytes(path));
        var hosts = reading.Hosts();
        var kinds = reading.Kinds();
        foreach (var kind in kinds)
        {
            // Each line's spread and interval sigma are those of its group's and its folded groups' landed hits and gaps.
            var host = reading.Folded().Keys.Single(g => g.Name == kind.Name && g.Target == kind.Target && g.Phase == kind.Phase
                && (kind.Target is IncomingHitTarget.Tank or IncomingHitTarget.All || g.Count == kind.Count));
            var casts = hosts.Where(h => h.Value == host).SelectMany(h => h.Key.CastList).ToList();
            var landed = casts.SelectMany(c => c.Hits).Where(h => !h.Avoided).Select(h => h.Base).ToList();
            var gaps = casts.Select(c => c.PhaseSeconds).Order().Zip(casts.Select(c => c.PhaseSeconds).Order().Skip(1), (a, b) => b - a).ToList();
            double cv = PatternReading.CoefficientOfVariation(gaps);
            output.WriteLine($"{IncomingHitLine.Format(kind)}: {landed.Count} landed, amounts CV {PatternReading.CoefficientOfVariation(landed):F3}, {gaps.Count} gaps, CV {cv:F3}");
            // A damage over time with its duration as its interval has the amount of the logs' rate instead.
            if (!(kind.Periodic && kind.Interval == kind.Duration)) Assert.Equal(Math.Round(landed.Average(), 1), kind.Amount, 1);
            Assert.Equal(Math.Round(Math.Min(2, 2 * Math.Sqrt(3) * PatternReading.CoefficientOfVariation(landed)), 2), kind.Spread);
            Assert.Equal(gaps.Count >= 2 ? Math.Round(Math.Min(3, Math.Sqrt(Math.Log(1 + cv * cv))), 2) : null, kind.IntervalSigma);
        }
        string found = string.Join("; ", kinds.Select(k => $"{k.Phase} {k.Name} {k.Target} {k.Spread}/{k.IntervalSigma}"));
        output.WriteLine(found);
        Assert.Equal(spreads, found);
    }

    [Fact]
    public void FromFight_Writes_The_Lines_Beside_The_Dungeon_And_The_Party()
    {
        if (Path("1cAfr4DvZKzMqV76_fight10") is not { } path) return;
        byte[] raw = File.ReadAllBytes(path);
        int xavian = XavianDefensiveSimTests.XavianOf(raw).ActorId;
        var character = new SimcProfile(new CharacterBuild { Hero = "Xavian", Name = "x", PrimaryStat = 200, Stamina = 500 }, "actions=auto_attack\n");
        var profile = SimProfile.FromFight(character, new SimSettings(10, 300, IncomingDamage: true, Pattern: DamagePattern.Default with { Scale = 1.5 }), raw, xavian);
        string text = profile.Format();
        Assert.Empty(SimProfile.Problems(text));
        Assert.Equal(PatternReader.FromFight(raw, xavian), profile.Settings.Pattern!.Hits);
        Assert.Equal(1.5, profile.Settings.Pattern.Scale);
        Assert.Equal(profile.Settings.Pattern, SimProfile.Parse(text).Settings.Pattern);
        Assert.Equal(3, text.Split('\n').Count(l => l.StartsWith("party_member=")));
        Assert.Throws<ArgumentException>(() => PatternReader.FromFight(raw, 99_999));
    }

    [Fact]
    public void The_Default_List_Is_The_Readers_Over_Every_Whole_Fight_File_Of_The_Patch()
    {
        var readings = new List<PatternReading>();
        foreach (string path in WholeFightFiles.All())
        {
            byte[] raw = File.ReadAllBytes(path);
            using var summary = WholeFight.ToDungeonFight(raw);
            var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summary.RootElement.GetProperty("report_start_time").GetDouble()).UtcDateTime;
            if (!GamePatch.Current.Covers(start, null)) continue;
            readings.Add(PatternReader.Read(raw, fight: System.IO.Path.GetFileName(path)));
        }
        output.WriteLine($"{readings.Count} files of {GamePatch.Current.Name}");
        // The 41 files of the default list's measure; a new file of the patch is a new measure.
        if (readings.Count != 41) return;
        var all = PatternReading.Combine(readings);
        Assert.Equal((14_570, 25_435), ((int)Math.Round(all.BossSeconds), (int)Math.Round(all.TrashSeconds)));
        Assert.Equal(DamagePatternDefaults.Hits, all.Kinds());
    }
}
