using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.UI.Build;

namespace FellowshipSim.Tests;

public class SimProfileTests
{
    private const string ActionList = """
        # The opener
        actions=frost_bolt
        actions+=/cold_snap
        # Last line
        """;

    private const string DungeonText = """
        # A dungeon's comment
        dungeon=Quick
        difficulty=10
        time_limit=900
        # A pull's comment
        pull.1=/duration=45
        # A group's comment
        pull.1+=/count=5,name=Imp,spirit_points=3,hit_points=7857
        pull.last_boss=/final=1,duration=90
        pull.last_boss+=/boss.1,name="Ancient Koros",spirit_points=45,hit_points=64029
        """;

    private static SimcProfile Character() => new(BuildEditor.NewBuild("Rime"), ActionList.ReplaceLineEndings() + Environment.NewLine);

    [Fact]
    public void Training_Dummy_Profile_Reads_Back_Its_Settings()
    {
        var settings = new SimSettings(2500, 240, TargetCount: 3, FirstSeed: 7, DegreeOfParallelism: 6, LengthVariance: 0.15,
            HealthFollowsTime: false, StartingSpirit: 80, Boss: false, ReactionDelays: false);
        var text = new SimProfile(Character(), settings).Format();

        var read = SimProfile.Parse(text);

        Assert.Equal(settings, read.Settings);
        Assert.Equal(Character().ActionList, read.Profile.ActionList);
        Assert.Equal(text, read.Format());
        Assert.DoesNotContain(SimProfile.Dungeon, read.SettingKeys);
    }

    [Fact]
    public void Dungeon_Profile_Keeps_The_Dungeons_And_The_Action_Lists_Comments()
    {
        var dungeon = DungeonProfile.Parse(DungeonText);
        var settings = new SimSettings(500, dungeon.TimeLimitSeconds, LengthVariance: 0.2, Dungeon: dungeon);
        var text = new SimProfile(Character(), settings).Format();

        var read = SimProfile.Parse(text);

        Assert.Equal(dungeon.Format(), read.Settings.Dungeon!.Format());
        Assert.Equal(900, read.Settings.DurationSeconds);
        Assert.Equal(Character().ActionList, read.Profile.ActionList);
        Assert.Equal(text, read.Format());
        Assert.Contains(SimProfile.Dungeon, read.SettingKeys);
        Assert.DoesNotContain(SimProfile.Duration, read.SettingKeys);
    }

    [Fact]
    public void Lines_Are_In_Any_Order()
    {
        var dungeon = DungeonProfile.Parse(DungeonText);
        var settings = new SimSettings(500, dungeon.TimeLimitSeconds, FirstSeed: 3, Boss: false, Dungeon: dungeon);
        var character = new SimcProfile(Character().Build, "").Format();
        var text = string.Join(Environment.NewLine, Character().ActionList, "boss=false", DungeonText, "iterations=500", character, "seed=3");

        var read = SimProfile.Parse(text);

        Assert.Equal(settings with { Dungeon = null }, read.Settings with { Dungeon = null });
        Assert.Equal(dungeon.Format(), read.Settings.Dungeon!.Format());
        Assert.Equal(Character().ActionList, read.Profile.ActionList);
        Assert.Equal(character, new SimcProfile(read.Profile.Build, "").Format());
    }

    [Fact]
    public void Last_Line_Of_A_Setting_Is_The_Setting()
    {
        var text = new SimProfile(Character(), new SimSettings(2500, 240, Boss: true)).Format() + "iterations=10\nboss=false\niterations=20\n";

        var read = SimProfile.Parse(text);

        Assert.Equal(20, read.Settings.Iterations);
        Assert.False(read.Settings.Boss);
    }

    [Fact]
    public void Last_Dungeon_Replaces_The_Ones_Before()
    {
        var first = DungeonProfile.Parse(DungeonText);
        var text = new SimProfile(Character(), new SimSettings(10, first.TimeLimitSeconds, Dungeon: first)).Format()
                      + "\n" + DefaultDungeons.Default.Format();

        var read = SimProfile.Parse(text);

        Assert.Equal(DefaultDungeons.Default.Format(), read.Settings.Dungeon!.Format());
        Assert.Equal(DefaultDungeons.Default.TimeLimitSeconds, read.Settings.DurationSeconds);
    }

    [Fact]
    public void Character_Profile_Has_No_Settings()
    {
        var read = SimProfile.Parse(new SimcProfile(BuildEditor.NewBuild("Rime"), "actions=frost_bolt\n").Format());

        Assert.Empty(read.SettingKeys);
        Assert.Equal(SimProfile.DefaultIterations, read.Settings.Iterations);
        Assert.Equal(SimProfile.DefaultDurationSeconds, read.Settings.DurationSeconds);
    }

    [Theory]
    [InlineData("iterations=0")]
    [InlineData("boss=maybe")]
    [InlineData("speed=2")]
    public void Bad_Setting_Names_Its_Line(string line)
    {
        var character = new SimcProfile(BuildEditor.NewBuild("Rime"), "").Format();
        var lineNumber = character.TrimEnd().Split('\n').Length + 1;

        var exception = Assert.ThrowsAny<FormatException>(() => SimProfile.Parse(character + line + "\n"));

        Assert.StartsWith($"Profile line {lineNumber} ", exception.Message);
    }

    private static IEnumerable<SimProfileProblem> WithoutPlaces(IEnumerable<SimProfileProblem> problems) => problems.Select(p => p with { At = null });

    private static string WithOverrides(string hero, params string[] lines) =>
        $"{hero.ToLowerInvariant()}=\"x\"\nprimary_stat=500\n{string.Join('\n', lines)}\n";

    [Theory]
    [InlineData("Rime", "override.abilty.x.cooldown=1", "'abilty' is no kind of override (ability, hero, talent, aspect, sigil, protective_enchant, glyph, relic, weapon, legendary, gem)")]
    [InlineData("Rime", "override.ability.cooldown=1", "an override is override.<kind>.<record>.<value>=<number>")]
    [InlineData("Rime", "override.ability.frost_bolt.cast.time=1", "an override is override.<kind>.<record>.<value>=<number>")]
    [InlineData("Rime", "override.ability.fros_bolt.cooldown=1", "Rime has no ability 'fros_bolt'")]
    [InlineData("Rime", "override.ability.frost_bolt.speed=1", "'speed' is no value of frost_bolt (coefficient, cast_time, damage_multiplier, intellect_coefficient, resource_gain)")]
    [InlineData("Rime", "override.ability.bursting_ice.cooldown+=1", "'cooldown+' is no value of bursting_ice (coefficient, cast_time, cooldown, charges, damage_multiplier, aoe_damage_intellect_coefficient, aoe_duration, aoe_pulse_period, buff_while_active_damage_scale_other_abilities, damage_scaling_target_count_threshold, resource_gain_per_hit)")]
    [InlineData("Rime", "override.ability.bursting_ice.cooldown=-1", "'-1' is not a number of at least 0")]
    [InlineData("Rime", "override.ability.bursting_ice.charges=0", "'0' is not a whole number from 1 to 10000")]
    [InlineData("Rime", "override.ability.bursting_ice.charges=2.5", "'2.5' is not a whole number from 1 to 10000")]
    [InlineData("Rime", "override.ability.bursting_ice.cooldown=soon", "'soon' is not a number")]
    [InlineData("Rime", "override.ability.bursting_ice.cooldown=Infinity", "'Infinity' is not a number")]
    [InlineData("Rime", "override.ability.frost_bolt.cooldown=1", "Frost Bolt has no cooldown in this build")]
    [InlineData("Rime", "override.ability.frost_bolt.charges=2", "Frost Bolt has no charges in this build")]
    [InlineData("Rime", "override.ability.talon_strike.cast_time=1", "Talon Strike has no cast time in this build")]
    [InlineData("Vigour", "override.ability.soulbrand.cast_time=1", "Soulbrand has no cast time in this build")]
    [InlineData("Ardeos", "override.ability.incinerate.coefficient=1", "Incinerate has several coefficients (3.2015, 0.3895)")]
    [InlineData("Rime", "override.ability.ice_dash.damage_multiplier=2", "Ice Dash deals no damage of its own")]
    [InlineData("Gunde", "override.ability.rend.damage_multiplier=2", "Rend deals no damage of its own")]
    [InlineData("Rime", "override.talent.avalanche.multi_strike_chance_to_strike_twice=0.3", "Avalanche is not in this build")]
    [InlineData("Rime", "override.talent.avalanch.multi_strike_chance_to_strike_twice=0.3", "there is no talent 'avalanch'")]
    [InlineData("Rime", "override.protective_enchant.the_oat.armor_multiplier=2", "there is no protective enchant 'the_oat'")]
    [InlineData("Rime", "override.hero.ardeos.base_health=1", "Ardeos is not in this build")]
    [InlineData("Rime", "override.hero.rime.speed=1", "'speed' is no value of rime (anima_per_winter_orb, balancing_damage_aura, base_health, max_winter_orbs, spirit_points_per_refund, stamina_to_max_health_multiplier, swallows_per_winter_orb)")]
    [InlineData("Rime", "override.hero.rime.max_winter_orbs=2.5", "'2.5' is not a whole number")]
    [InlineData("Rime", "override.hero.rime.max_winter_orbs=-1", "'-1' is not a whole number from 0 to 10000")]
    [InlineData("Rime", "override.hero.rime.max_winter_orbs=10001", "'10001' is not a whole number from 0 to 10000")]
    [InlineData("Rime", "override.hero.rime.base_health=-1", "'-1' is not a number of at least 0")]
    [InlineData("Ardeos", "override.ability.incinerate.target_count_damage_scaling_threshold=2.5", "'2.5' is not a whole number")]
    [InlineData("Rime", "override.ability.bursting_ice.charges=10001", "'10001' is not a whole number from 1 to 10000")]
    [InlineData("Rime", "override.hero.rime.anima_per_winter_orb=-1", "'-1' is not a number of at least 0")]
    public void A_Bad_Override_Has_A_Problem_On_Its_Line(string hero, string line, string problem)
    {
        var text = WithOverrides(hero, "seed=3", line, "actions=frost_bolt");

        Assert.Equal([new SimProfileProblem(4, problem)], WithoutPlaces(SimProfile.Problems(text)));
        Assert.Equal(4, Assert.Throws<SimcLineException>(() => SimProfile.Parse(text)).Line);
        Assert.Equal([new SimProfileProblem(1, problem)], WithoutPlaces(SimProfile.Problems($"{line}\n{WithOverrides(hero)}")));
    }

    [Fact]
    public void Every_Bad_Override_Of_A_Profile_Has_Its_Problem()
    {
        var text = WithOverrides("Rime", "override.ability.frost_bolt.cooldown=1", "override.ability.frost_bolt.coefficient=2.2",
            "override.ability.frost_bolt=1", "override.ability.fros_bolt.cooldown=1");

        Assert.Equal([5, 3, 6], SimProfile.Problems(text).Select(p => p.Line!.Value));
    }

    [Fact]
    public void Override_Lines_With_No_Hero_Line_Have_The_Problems_Of_Their_Form_Alone()
    {
        Assert.Empty(SimProfile.Problems("override.ability.fros_bolt.cooldown=1"));
        Assert.Equal([new SimProfileProblem(1, "'abilty' is no kind of override (ability, hero, talent, aspect, sigil, protective_enchant, glyph, relic, weapon, legendary, gem)")], WithoutPlaces(SimProfile.Problems("override.abilty.x.cooldown=1")));
    }

    [Fact]
    public void Invictuss_Burst_Has_A_Damage_Multiplier_And_No_Coefficient()
    {
        const string character = "xavian=\"x\"\nprimary_stat=500\ntalents=invictus\n";

        Assert.Empty(SimProfile.Problems(character + "override.ability.invictus.damage_multiplier=2\n"));
        Assert.Equal([new SimProfileProblem(4, "Invictus has no coefficient in this build")],
            WithoutPlaces(SimProfile.Problems(character + "override.ability.invictus.coefficient=2\n")));
        Assert.Equal([new SimProfileProblem(3, "Xavian has no ability 'invictus'")],
            WithoutPlaces(SimProfile.Problems(WithOverrides("Xavian", "override.ability.invictus.damage_multiplier=2"))));
    }

    [Fact]
    public void Overrides_Above_And_Below_The_Hero_Line_Format_And_Read_Back_In_Order()
    {
        EngineOverride[] overrides =
        [
            new(OverrideKind.Ability, "frost_bolt", "coefficient", 2.2), new(OverrideKind.Ability, "bursting_ice", "charges", 3),
            new(OverrideKind.Ability, "frostbolt", "coefficient", 2.5),
        ];
        const string party = "party_member=A\nparty_member=B\nparty_member=C\n";
        var read = SimProfile.Parse("override.ability.frost_bolt.coefficient = 2.2\n"
            + WithOverrides("Rime", "override.ability.bursting_ice.charges=3") + party + "override.ability.frostbolt.coefficient=2.5\n");

        Assert.Equal(overrides, read.Settings.Overrides);
        Assert.Contains(SimProfile.Override, read.SettingKeys);
        var text = read.Format();
        var again = SimProfile.Parse(text);
        Assert.Equal(overrides, again.Settings.Overrides);
        Assert.Equal(text, again.Format());
        Assert.Contains(SimProfile.Override, new SimProfile(read.Profile, read.Settings).SettingKeys);
        var lines = text.Split('\n').ToList();
        var first = lines.FindIndex(SimProfile.IsOverrideLine);
        Assert.Equal(["override.ability.frost_bolt.coefficient=2.2", "override.ability.bursting_ice.charges=3", "override.ability.frostbolt.coefficient=2.5"],
            lines.Skip(first).Take(3).Select(l => l.TrimEnd()));
        Assert.True(lines.FindIndex(l => l.StartsWith("proc_reaction=")) < first);
        Assert.True(first < lines.FindIndex(SimProfile.IsPartyLine));
        Assert.False(SimProfile.IsCharacterLine(lines[first]));
    }

    [Fact]
    public void A_Profile_With_No_Override_Has_None_In_Its_Settings_Or_Text()
    {
        var read = SimProfile.Parse(WithOverrides("Rime", "seed=3"));

        Assert.Null(read.Settings.Overrides);
        Assert.DoesNotContain(SimProfile.Override, read.SettingKeys);
        Assert.DoesNotContain(read.Format().Split('\n'), SimProfile.IsOverrideLine);
    }

    [Fact]
    public void A_Field_And_A_Tuned_Value_That_Both_Set_The_Coefficient_Are_A_Problem_Of_The_Fields_Line()
    {
        const string coefficient = "override.ability.frost_bolt.coefficient=2.2", tuned = "override.ability.frost_bolt.intellect_coefficient=3";
        Assert.Equal([new SimProfileProblem(3, "coefficient and intellect_coefficient set the same value")], WithoutPlaces(SimProfile.Problems(WithOverrides("Rime", coefficient, tuned))));
        Assert.Equal([new SimProfileProblem(4, "coefficient and intellect_coefficient set the same value")], WithoutPlaces(SimProfile.Problems(WithOverrides("Rime", tuned, coefficient))));
        Assert.Empty(SimProfile.Problems(WithOverrides("Rime", "override.ability.frost_bolt.cast_time=1", tuned)));
        Assert.Empty(SimProfile.Problems(WithOverrides("Rime", coefficient, "override.ability.frost_bolt.resource_gain=4")));
        Assert.Empty(SimProfile.Problems(WithOverrides("Rime", coefficient, "override.hero.rime.anima_per_winter_orb=0")));
    }

    [Fact]
    public void A_Copys_Tuned_Value_Takes_The_Place_Of_The_Profiles_Coefficient()
    {
        const string file = "rime=\"Base\"\noverride.ability.frost_bolt.coefficient=2.2\ncopy=One\noverride.ability.frost_bolt.intellect_coefficient=3\n";
        Assert.Empty(SimProfileFile.Problems(file));
        var profiles = SimProfileFile.Parse(file).Profiles.Select(p => SimProfile.Parse(p.Text)).ToList();
        Assert.Equal(["coefficient"], profiles[0].Settings.Overrides!.Select(o => o.Value));
        Assert.Equal(["intellect_coefficient"], profiles[1].Settings.Overrides!.Select(o => o.Value));
    }

    [Fact]
    public void A_Count_Takes_At_Most_10000_And_Every_Other_Number_Has_No_Most()
    {
        const string rime = "rime=\"x\"\nprimary_stat=500\n";
        Assert.Empty(SimProfile.Problems(rime + "override.hero.rime.max_winter_orbs=10000\noverride.hero.rime.base_health=17111.5\noverride.ability.bursting_ice.charges=10000\noverride.hero.rime.anima_per_winter_orb=10001\n"));
        var values = OverrideNames.Of(SimProfile.Parse(rime).Profile.Build);
        Assert.Equal(new OverrideValueName("base_health", 1711), values.Values(OverrideKind.Hero, "rime").Single(v => v.Name == "base_health"));
        Assert.Equal(new OverrideValueName("max_winter_orbs", 5, 0, 10000, IsWhole: true), values.Values(OverrideKind.Hero, "rime").Single(v => v.Name == "max_winter_orbs"));
        Assert.Equal(new OverrideValueName("anima_per_winter_orb", 9), values.Values(OverrideKind.Hero, "rime").Single(v => v.Name == "anima_per_winter_orb"));
        Assert.Equal(new OverrideValueName("charges", 1, 0, 10000, IsWhole: true), values.Values(OverrideKind.Ability, "bursting_ice").Single(v => v.Name == "charges"));
    }
}
