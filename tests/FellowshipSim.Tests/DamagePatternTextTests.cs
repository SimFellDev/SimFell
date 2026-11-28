using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

/// <summary>The damage pattern's settings in a profile's text: the <c>enemy=pattern</c> line, each setting's round trip and each problem.</summary>
public class DamagePatternTextTests
{
    [Theory]
    [InlineData("vigour", "tank_hit", "0.2")]
    [InlineData("vigour", "tank_hit_interval", "2.5")]
    [InlineData("vigour", "party_pulse", "0.05")]
    [InlineData("vigour", "party_pulse_interval", "8")]
    [InlineData("vigour", "member_hit", "0")]
    [InlineData("vigour", "member_hit_interval", "3")]
    [InlineData("helena", "auto_attack", "200")]
    [InlineData("helena", "auto_attack_interval", "2")]
    [InlineData("helena", "physical_hit", "400.5")]
    [InlineData("helena", "physical_hit_interval", "12")]
    [InlineData("helena", "magic_hit", "0")]
    [InlineData("helena", "magic_hit_interval", "3.5")]
    [InlineData("vigour", "damage_spread", "0")]
    [InlineData("helena", "damage_interval_spread", "0.5")]
    [InlineData("vigour", "damage_scale", "1.5")]
    public void Each_Setting_Round_Trips_Through_Its_Text(string hero, string key, string value)
    {
        string text = $"{hero}=\"h\"\nincoming_damage=true\n{key}={value}\n";
        var profile = SimProfile.Parse(text);

        Assert.Contains(key, SimProfile.SettingNames);
        Assert.Contains(key, SimProfile.PatternSettingNames);
        Assert.Contains(key, profile.SettingKeys);
        Assert.Contains($"{key}={value}", profile.Format());
        Assert.Equal(profile.Format(), SimProfile.Parse(profile.Format()).Format());
        Assert.Equal(profile.Settings, SimProfile.Parse(profile.Format()).Settings);
        Assert.Empty(SimProfile.Problems(text));
        Assert.Equal(double.Parse(value, System.Globalization.CultureInfo.InvariantCulture), Value(profile.Settings.Fight.Pattern, key));
    }

    private static double Value(DamagePattern p, string key) => key switch
    {
        "tank_hit" => p.TankHit,
        "tank_hit_interval" => p.TankHitInterval,
        "party_pulse" => p.PartyPulse,
        "party_pulse_interval" => p.PartyPulseInterval,
        "member_hit" => p.MemberHit,
        "member_hit_interval" => p.MemberHitInterval,
        "auto_attack" => p.AutoAttack,
        "auto_attack_interval" => p.AutoAttackInterval,
        "physical_hit" => p.PhysicalHit,
        "physical_hit_interval" => p.PhysicalHitInterval,
        "magic_hit" => p.MagicHit,
        "magic_hit_interval" => p.MagicHitInterval,
        "damage_spread" => p.Spread,
        "damage_interval_spread" => p.IntervalSpread,
        "damage_scale" => p.Scale,
        _ => throw new ArgumentException(key),
    };

    [Fact]
    public void The_Enemy_Pattern_Line_Parses_To_The_Settings_Of_A_Profile_Without_It_And_Format_Writes_No_Enemy_Line()
    {
        var profile = SimProfile.Parse("helena=\"h\"\nincoming_damage=true\nenemy=pattern\n");
        var plain = SimProfile.Parse("helena=\"h\"\nincoming_damage=true\n");
        Assert.Equal(plain.Settings, profile.Settings);
        Assert.Contains(SimProfile.Enemy, profile.SettingKeys);
        Assert.Same(DamagePattern.Default, profile.Settings.Fight.Pattern);
        Assert.Null(plain.Settings.Pattern);
        Assert.DoesNotContain("enemy=", profile.Format());
        // Any other value is a problem of its line.
        var problem = Assert.Single(SimProfile.Problems("helena=\"h\"\nenemy=128\n"));
        Assert.Equal((2, "'128' is not pattern"), (problem.Line, problem.Problem));
        // A line with a default value is no change: the text has no line for it.
        Assert.DoesNotContain("damage_scale", SimProfile.Parse("vigour=\"h\"\ndamage_scale=1\n").Format());
    }

    [Theory]
    [InlineData("tank_hit=-0.1", "'-0.1' is below 0")]
    [InlineData("tank_hit_interval=0", "'0' is not a number of seconds above 0")]
    [InlineData("damage_spread=2.5", "'2.5' is not a spread from 0 to 2")]
    [InlineData("damage_scale=lots", "'lots' is not a number")]
    public void A_Bad_Value_Is_A_Problem_Of_Its_Line(string line, string problem)
    {
        var found = Assert.Single(SimProfile.Problems($"vigour=\"h\"\nincoming_damage=true\n{line}\n"));
        Assert.Equal(3, found.Line);
        Assert.Equal(problem, found.Problem);
    }

    [Fact]
    public void A_Pattern_Setting_In_A_Dungeon_Fight_Is_A_Problem()
    {
        string text = "vigour=\"h\"\nincoming_damage=true\ndamage_scale=2\ndungeon=Test\npull.1=/duration=30,count=1,name=Imp,hit_points=900\n";
        var problem = Assert.Single(SimProfile.Problems(text));
        Assert.Equal(3, problem.Line);
        Assert.Equal(SimProfile.PatternDungeonProblem, problem.Problem);
    }

    [Theory]
    [InlineData("helena")]
    [InlineData("rime")]
    public void A_Healers_Setting_In_A_Sim_Of_Another_Role_Is_A_Problem(string hero)
    {
        var problems = SimProfile.Problems($"{hero}=\"h\"\ntank_hit=0.1\nmember_hit_interval=3\n");
        Assert.Equal([2, 3], problems.Select(p => p.Line));
        Assert.All(problems, p => Assert.Equal(SimProfile.HealerPatternProblem, p.Problem));
    }

    [Theory]
    [InlineData("vigour")]
    [InlineData("rime")]
    public void A_Tanks_Setting_In_A_Sim_Of_Another_Role_Is_A_Problem(string hero)
    {
        var problems = SimProfile.Problems($"{hero}=\"h\"\nauto_attack=100\nmagic_hit_interval=3\n");
        Assert.Equal([2, 3], problems.Select(p => p.Line));
        Assert.All(problems, p => Assert.Equal(SimProfile.TankPatternProblem, p.Problem));
        Assert.Throws<SimcLineException>(() => SimProfile.Parse($"{hero}=\"h\"\nauto_attack=100\n"));
        Assert.Empty(SimProfile.Problems("helena=\"h\"\nauto_attack=100\nmagic_hit_interval=3\n"));
    }

    [Fact]
    public void A_Text_Of_Settings_Alone_Has_No_Role_Problem()
    {
        Assert.Empty(SimProfile.Problems("tank_hit=0.1\nauto_attack=100\n"));
    }
}
