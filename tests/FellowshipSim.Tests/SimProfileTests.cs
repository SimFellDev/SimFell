using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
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
        var settings = new SimSettings(2500, 240, TargetCount: 3, Seed: 7, DegreeOfParallelism: 6, LengthVariance: 0.15,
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
        var settings = new SimSettings(500, dungeon.TimeLimitSeconds, Seed: 3, Boss: false, Dungeon: dungeon);
        var character = new SimcProfile(Character().Build, "").Format();
        var text = string.Join(Environment.NewLine, Character().ActionList, "boss=false", DungeonText, "iterations=500", character, "seed=3");

        var read = SimProfile.Parse(text);

        Assert.Equal(settings with { Dungeon = null }, read.Settings with { Dungeon = null });
        Assert.Equal(dungeon.Format(), read.Settings.Dungeon!.Format());
        Assert.Equal(Character().ActionList, read.Profile.ActionList);
        Assert.Equal(character, new SimcProfile(read.Profile.Build, "").Format());
    }

    [Fact]
    public void The_Seed_Is_Empty_By_Default_And_A_Number_Or_A_Uuid_When_Given()
    {
        SimProfile Read(string line) => SimProfile.Parse(new SimcProfile(Character().Build, "").Format() + "\n" + line + "\n");
        Assert.Null(Read("").Settings.Seed);
        Assert.Null(Read("seed=").Settings.Seed);
        Assert.Equal(1, Read("seed=1").Settings.Seed);
        var uuid = RunSeed.New();
        Assert.Equal(uuid, Read($"seed={uuid}").Settings.Seed);
        Assert.ThrowsAny<FormatException>(() => Read("seed=frost"));
        foreach (var seed in new RunSeed?[] { null, 1, 7, uuid })
        {
            var text = new SimProfile(Character(), new SimSettings(500, 60, Seed: seed)).Format();
            Assert.Contains($"seed={seed}{Environment.NewLine}iterations=500", text);
            Assert.Equal(seed, SimProfile.Parse(text).Settings.Seed);
            Assert.Equal(text, SimProfile.Parse(text).Format());
        }
    }

    [Theory]
    [InlineData("1", "", null)]
    [InlineData("7", "", 7)]
    [InlineData("1", "seed=1\n", 1)]
    public void The_Seed_1_Every_Older_Profile_Has_Below_Its_Iterations_Is_No_Seed(string seed, string added, int? read)
    {
        var text = new SimProfile(Character(), new SimSettings(500, 60)).Format().ReplaceLineEndings("\n").Replace("seed=\n", "");
        foreach (var before in new[] { "iterations=500\n", "target_error=0.2\n", "threads=4\n" })
        {
            var old = text.Replace("iterations=500\n", $"iterations=500\n{(before.StartsWith("iterations") ? "" : before)}seed={seed}\n") + added;
            Assert.Equal((RunSeed?)read, SimProfile.Parse(old).Settings.Seed);
        }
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
}
