using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

/// <summary>The damage pattern in a profile's text: the <c>incoming_hit</c> lines and the pattern's settings, each round trip and each problem.</summary>
public class DamagePatternTextTests
{
    private const string Line = "incoming_hit=spike,target=tank,school=physical,preset=EnemyPhysicalDirect,amount=500,interval=12";

    [Theory]
    [InlineData(Line)]
    [InlineData("incoming_hit=aoe,target=all,school=magic,preset=EnemyMagicalArea,amount=59.8,interval=2.675,phase=boss")]
    [InlineData("incoming_hit=spell,target=random,count=2,school=magic,preset=EnemyMagicalDirect,amount=140.7,interval=13.4")]
    [InlineData("incoming_hit=spell,target=not_tank,count=3,school=magic,preset=EnemyMagicalDirect,amount=140.7,interval=13.4,phase=trash")]
    [InlineData("incoming_hit=volley,target=all,school=physical,preset=EnemyPhysicalArea,amount=80,interval=20,first=5,burst=3,burst_gap=1.5")]
    [InlineData("incoming_hit=dot,target=not_tank,school=physical,preset=EnemyPhysicalOT,amount=67.2,interval=23,period=1.2,duration=5")]
    [InlineData("incoming_hit=swing,target=tank,school=physical,preset=EnemyPhysicalAutoAttack,amount=163.4,interval=0.8,spread=0,interval_spread=0.5")]
    [InlineData("incoming_hit=bolt,target=not_tank,school=magic,preset=EnemyMagicalDirect,amount=230.6,interval=19.1,phase=boss,spread=1.71,interval_sigma=1.27")]
    public void Each_Line_Round_Trips_Through_Its_Text(string line)
    {
        string text = $"helena=\"h\"\nincoming_damage=true\n{line}\n";
        var profile = SimProfile.Parse(text);

        Assert.Contains(SimProfile.IncomingHit, profile.SettingKeys);
        Assert.Contains(line, profile.Format().Split('\n').Select(l => l.Trim()));
        Assert.Equal(profile.Format(), SimProfile.Parse(profile.Format()).Format());
        Assert.Equal(profile.Settings.Pattern, SimProfile.Parse(profile.Format()).Settings.Pattern);
        Assert.Empty(SimProfile.Problems(text));
        Assert.Single(profile.Settings.Fight.Pattern.Kinds);
    }

    [Fact]
    public void A_Lines_Fields_Are_Its_Kinds()
    {
        var kind = IncomingHitLine.Parse("volley,target=not_tank,count=2,school=magic,preset=EnemyMagicalOT,amount=80,interval=20,first=5,burst=3,"
            + "burst_gap=1.5,period=2,duration=6,phase=trash,spread=0.1,interval_spread=0.3");
        Assert.Equal(new IncomingHitKind("volley", IncomingHitTarget.NotTank, DamageSchool.Magic, "EnemyMagicalOT", 80, 20, 2, 5, 3, 1.5, 2, 6,
            IncomingHitPhase.Trash, 0.1, 0.3), kind);
        Assert.Equal(EffectCalculationPresets.EnemyMagicalOT.Flags, kind.Flags);
        Assert.Null(kind.IntervalSigma);
        var clustered = IncomingHitLine.Parse("bolt,target=tank,school=magic,preset=EnemyMagicalDirect,amount=80,interval=20,interval_sigma=1.4");
        Assert.Equal((1.4, (double?)null), (clustered.IntervalSigma!.Value, clustered.IntervalSpread));
        // 3 casts of 3 ticks each.
        Assert.Equal(9, kind.HitsAnEvent);
        Assert.Equal(["tank", "all", "random", "not_tank"], IncomingHitLine.TargetNames);
        Assert.Equal(["any", "boss", "trash"], IncomingHitLine.PhaseNames);
        Assert.Equal(["physical", "magic"], IncomingHitLine.SchoolNames);
    }

    [Fact]
    public void Several_Lines_Keep_Their_Order_And_None_Is_A_Pattern_Of_No_Hit()
    {
        string two = $"{Line}\nincoming_hit=pulse,target=all,school=magic,preset=EnemyMagicalArea,amount=60,interval=3\n";
        var profile = SimProfile.Parse("vigour=\"h\"\nincoming_damage=true\n" + two);
        Assert.Equal(["spike", "pulse"], profile.Settings.Pattern!.Hits!.Select(k => k.Name));

        var none = SimProfile.Parse("vigour=\"h\"\nincoming_damage=true\nincoming_hit=none\n");
        Assert.Empty(none.Settings.Pattern!.Hits!);
        Assert.Empty(none.Settings.Fight.Pattern.Kinds);
        Assert.Contains("incoming_hit=none", none.Format());
        Assert.Equal(none.Format(), SimProfile.Parse(none.Format()).Format());
    }

    [Fact]
    public void A_Profile_With_No_Line_Has_The_Default_List_And_Writes_No_Line()
    {
        var profile = SimProfile.Parse("helena=\"h\"\nincoming_damage=true\n");
        Assert.Null(profile.Settings.Pattern);
        Assert.Same(DamagePattern.Default, profile.Settings.Fight.Pattern);
        Assert.Equal(DamagePatternDefaults.Hits, profile.Settings.Fight.Pattern.Kinds);
        Assert.DoesNotContain("incoming_hit", profile.Format());
        // A setting at its default writes no line.
        Assert.DoesNotContain("damage_scale", SimProfile.Parse("vigour=\"h\"\ndamage_scale=1\n").Format());
    }

    [Theory]
    [InlineData("damage_spread", "0")]
    [InlineData("damage_interval_spread", "0.5")]
    [InlineData("damage_scale", "1.5")]
    public void Each_Setting_Round_Trips_Through_Its_Text(string key, string value)
    {
        string text = $"vigour=\"h\"\nincoming_damage=true\n{key}={value}\n";
        var profile = SimProfile.Parse(text);

        Assert.Contains(key, SimProfile.SettingNames);
        Assert.Contains(key, SimProfile.PatternSettingNames);
        Assert.Contains($"{key}={value}", profile.Format());
        Assert.Equal(profile.Settings, SimProfile.Parse(profile.Format()).Settings);
        Assert.Empty(SimProfile.Problems(text));
        var p = profile.Settings.Fight.Pattern;
        double read = key switch { "damage_spread" => p.Spread, "damage_interval_spread" => p.IntervalSpread, _ => p.Scale };
        Assert.Equal(double.Parse(value, System.Globalization.CultureInfo.InvariantCulture), read);
        // The settings keep the default list.
        Assert.Null(p.Hits);
    }

    [Theory]
    [InlineData("incoming_hit=,target=tank,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1", "an incoming hit needs a name")]
    [InlineData("incoming_hit=a,target=tank,school=physical,preset=EnemyPhysicalDirect,amount=5", "an incoming hit needs interval=")]
    [InlineData("incoming_hit=a,target=boss,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1", "'boss' is not a target (tank, all, random, not_tank)")]
    [InlineData("incoming_hit=a,target=tank,school=fire,preset=EnemyPhysicalDirect,amount=5,interval=1", "'fire' is not a school (physical, magic)")]
    [InlineData("incoming_hit=a,target=tank,school=physical,preset=EnemyPhysicalDirect,amount=-5,interval=1", "'-5' is below 0")]
    [InlineData("incoming_hit=a,target=tank,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=0", "'0' is not a number of seconds above 0")]
    [InlineData("incoming_hit=a,target=tank,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1,phase=boss,phase=trash", "'phase' is given twice")]
    [InlineData("incoming_hit=a,target=tank,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1,colour=red", "'colour' is not an incoming hit key (target, count, school, preset, amount, interval, first, burst, burst_gap, period, duration, phase, spread, interval_spread, interval_sigma)")]
    [InlineData("incoming_hit=a,target=tank,count=2,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1", IncomingHitLine.CountTargetProblem)]
    [InlineData("incoming_hit=a,target=random,count=0,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1", "'0' is not a whole number of at least 1")]
    [InlineData("incoming_hit=a,target=all,school=physical,preset=EnemyPhysicalOT,amount=5,interval=1,period=1", IncomingHitLine.PeriodProblem)]
    [InlineData("incoming_hit=a,target=all,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1,spread=2.5", "'2.5' is not a spread from 0 to 2")]
    [InlineData("incoming_hit=a,target=all,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1,phase=pull", "'pull' is not a phase (any, boss, trash)")]
    [InlineData("incoming_hit=a,target=all,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1,interval_sigma=3.5", "'3.5' is not an interval sigma from 0 to 3")]
    [InlineData("incoming_hit=a,target=all,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1,interval_sigma=-1", "'-1' is not an interval sigma from 0 to 3")]
    [InlineData("incoming_hit=a,target=all,school=physical,preset=EnemyPhysicalDirect,amount=5,interval=1,interval_spread=0.5,interval_sigma=1", IncomingHitLine.IntervalShapeProblem)]
    [InlineData("damage_scale=lots", "'lots' is not a number")]
    public void A_Bad_Line_Is_A_Problem_Of_Its_Line(string line, string problem)
    {
        var found = Assert.Single(SimProfile.Problems($"vigour=\"h\"\nincoming_damage=true\n{line}\n"));
        Assert.Equal((3, problem), (found.Line, found.Problem));
    }

    [Fact]
    public void A_Preset_No_Row_Has_Is_A_Problem_That_Names_The_Rows()
    {
        var found = Assert.Single(SimProfile.Problems("vigour=\"h\"\nincoming_hit=a,target=all,school=magic,preset=Fire,amount=5,interval=1\n"));
        Assert.StartsWith("'Fire' is not a preset (HeroPhysicalAutoAttack, ", found.Problem);
        Assert.Contains("EnemyMagicalArea", found.Problem);
    }

    [Fact]
    public void Each_Bad_Line_Has_Its_Own_Problem()
    {
        var problems = SimProfile.Problems($"vigour=\"h\"\nincoming_hit=a,target=x\n{Line}\nincoming_hit=b\n");
        Assert.Equal([2, 4], problems.Select(p => p.Line));
        // None beside another kind.
        var none = Assert.Single(SimProfile.Problems($"vigour=\"h\"\n{Line}\nincoming_hit=none\n"));
        Assert.Equal((3, "'none' is a pattern of no hit and has no other kinds"), (none.Line, none.Problem));
    }

    [Fact]
    public void A_Line_In_A_Sim_Of_A_Dps_Hero_Is_A_Problem_Of_Each_Line()
    {
        var problems = SimProfile.Problems($"rime=\"h\"\n{Line}\n{Line.Replace("spike", "spike2")}\n");
        Assert.Equal([2, 3], problems.Select(p => p.Line));
        Assert.All(problems, p => Assert.Equal(SimProfile.IncomingHitDpsProblem, p.Problem));
        Assert.Throws<SimcLineException>(() => SimProfile.Parse($"rime=\"h\"\n{Line}\n"));
        Assert.Empty(SimProfile.Problems($"helena=\"h\"\n{Line}\n"));
        Assert.Empty(SimProfile.Problems($"vigour=\"h\"\n{Line}\n"));
    }

    [Fact]
    public void A_Line_In_A_Dungeon_Fight_Has_No_Problem()
    {
        string text = $"vigour=\"h\"\nincoming_damage=true\n{Line}\ndamage_scale=2\ndungeon=Test\npull.1=/duration=30,count=1,name=Imp,hit_points=900\n";
        Assert.Empty(SimProfile.Problems(text));
        Assert.Single(SimProfile.Parse(text).Settings.Fight.Pattern.Kinds);
    }

    [Fact]
    public void A_Text_Of_Settings_Alone_Has_No_Role_Problem()
    {
        Assert.Empty(SimProfile.Problems($"{Line}\ndamage_scale=2\n"));
        Assert.False(SimProfile.IsCharacterLine(Line));
        Assert.True(SimProfile.IsIncomingHitLine(Line));
    }
}
