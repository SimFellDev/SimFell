using FellowshipSim.Cli;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.UI.Build;

namespace FellowshipSim.Tests;

public class CliOptionsTests
{
    // A character profile with no sim settings.
    private static string Character() => new SimcProfile(BuildEditor.NewBuild("Rime"), "actions=frost_bolt\n").Format();

    [Fact]
    public void Profile_Alone_Gets_The_Default_Settings_And_Text()
    {
        var options = CliOptions.Parse(["--profile", "rime.simc"])!;

        Assert.Equal("rime.simc", options.ProfilePath);
        Assert.Empty(options.Lines);
        Assert.Equal(CliOptions.DefaultSettings, options.Read(Character()).Settings);
        Assert.Equal(CliOutputFormat.Text, options.Format);
    }

    [Fact]
    public void Every_Option_Sets_Its_Setting()
    {
        var options = CliOptions.Parse(["--profile", "rime.simc", "--iterations", "200", "--duration=90.5", "--targets", "3",
            "--seed", "-7", "--threads", "2", "--format", "json"])!;

        Assert.Equal(new SimSettings(200, 90.5, TargetCount: 3, FirstSeed: -7, DegreeOfParallelism: 2), options.Read(Character()).Settings);
        Assert.Equal(CliOutputFormat.Json, options.Format);
    }

    [Fact]
    public void Options_Replace_The_Profiles_Settings()
    {
        var profileSettings = new SimSettings(750, 200, TargetCount: 2, FirstSeed: 4, LengthVariance: 0.2, Boss: false);
        string profile = new SimProfile(new SimcProfile(BuildEditor.NewBuild("Rime"), "actions=frost_bolt\n"), profileSettings).Format();
        var options = CliOptions.Parse(["--profile", "rime.simc", "--iterations", "50", "--reactions", "off"])!;

        Assert.Equal(profileSettings with { Iterations = 50, ReactionDelays = false }, options.Read(profile).Settings);
    }

    [Fact]
    public void Dungeon_Option_Replaces_The_Profiles_Dungeon()
    {
        var mine = DefaultDungeons.Default with { Name = "Mine", TimeLimitSeconds = 600 };
        string profile = new SimProfile(new SimcProfile(BuildEditor.NewBuild("Rime"), "actions=frost_bolt\n"), new SimSettings(10, 600, Dungeon: mine)).Format();
        var options = CliOptions.Parse(["--profile", "rime.simc", "--dungeon", DefaultDungeons.DefaultName])!;

        var settings = options.Read(profile).Settings;

        Assert.Equal(DefaultDungeons.Default.Format(), settings.Dungeon!.Format());
        Assert.Equal(DefaultDungeons.Default.TimeLimitSeconds, settings.DurationSeconds);
    }

    [Fact]
    public void Import_Options_Name_The_Fight_The_Player_And_The_Print()
    {
        var options = CliOptions.Parse(["--profile", "x.simc", "--import-fight", "f.raw.json", "--player=Baiqi", "--print-profile", "--iterations", "3"])!;

        Assert.Equal(("f.raw.json", "Baiqi", true), (options.ImportFightPath, options.Player, options.PrintProfile));
        Assert.Equal(["iterations=3"], options.Lines);
        var plain = CliOptions.Parse(["--profile", "x.simc"])!;
        Assert.Equal((null, null, false), (plain.ImportFightPath, plain.Player, plain.PrintProfile));
    }

    [Fact]
    public async Task An_Import_Has_The_Fights_Dungeon_Party_And_Pattern_With_The_Options()
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "1cAfr4DvZKzMqV76_fight10.raw.json");
        if (!File.Exists(path)) return;
        byte[] raw = File.ReadAllBytes(path);
        var xavian = Engine.Replay.FightParty.Read(raw).Members.Single(m => m.Hero == "Xavian");
        string character = new SimcProfile(BuildEditor.NewBuild("Xavian"), "actions=auto_attack\n").Format()
            + "party_member=Gwen,role=healer\nincoming_hit=none\n";
        var options = CliOptions.Parse(["--profile", "x.simc", "--import-fight", path, "--player", xavian.Name.ToUpperInvariant(), "--iterations", "3", "--seed", "9"])!;

        var (sim, currentPatch) = await options.ImportAsync(character, new LocalSimEngine());

        Assert.True(currentPatch);
        Assert.Equal(xavian.ActorId, CliOptions.PlayerId(raw, xavian.ActorId.ToString()));
        var read = options.Read(character);
        var expected = SimProfile.FromFight(read.Profile, read.Settings with { IncomingDamage = true }, raw, xavian.ActorId);
        Assert.Equal(expected.Format(), sim.Format());
        Assert.Equal((3, 9, true), (sim.Settings.Iterations, sim.Settings.FirstSeed, sim.Settings.IncomingDamage));
        Assert.Equal(3, sim.Settings.Party!.Count);
        Assert.NotEmpty(sim.Settings.Pattern!.Hits!);
        Assert.Throws<CliUsageException>(() => CliOptions.PlayerId(raw, "nobody"));
        Assert.Throws<CliUsageException>(() => CliOptions.PlayerId(raw, "9999"));
    }

    [Fact]
    public async Task A_Profile_With_No_Import_Is_Read_As_Before()
    {
        var options = CliOptions.Parse(["--profile", "rime.simc", "--iterations", "7"])!;

        var (sim, currentPatch) = await options.ImportAsync(Character(), new LocalSimEngine());

        Assert.True(currentPatch);
        Assert.Equal(options.Read(Character()).Format(), sim.Format());
    }

    [Fact]
    public async Task An_Import_Of_A_File_With_No_Party_Is_Its_Problem()
    {
        string path = Path.Combine(Path.GetTempPath(), $"cli-import-{Guid.NewGuid():N}.raw.json");
        await File.WriteAllTextAsync(path, """{"fight":{"id":7,"friendlyPlayers":[1]},"master_data":{"actors":[{"id":1,"name":"a","type":"Player","subType":"Xavian"}]},"events":[]}""");
        try
        {
            var options = CliOptions.Parse(["--profile", "x.simc", "--import-fight", path, "--player", "1"])!;
            string character = new SimcProfile(BuildEditor.NewBuild("Xavian"), "actions=auto_attack\n").Format();
            await Assert.ThrowsAsync<SimEngineException>(() => options.ImportAsync(character, new LocalSimEngine()));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    public void Help_Is_Null(string flag)
    {
        Assert.Null(CliOptions.Parse(["--iterations", "5", flag]));
    }

    [Theory]
    [InlineData("--iterations 5")]
    [InlineData("--profile")]
    [InlineData("--profile --iterations 5")]
    [InlineData("--profile a.simc --iterations 0")]
    [InlineData("--profile a.simc --duration -1")]
    [InlineData("--profile a.simc --threads two")]
    [InlineData("--profile a.simc --format xml")]
    [InlineData("--profile a.simc --bogus 1")]
    [InlineData("a.simc")]
    [InlineData("--profile a.simc --import-fight f.raw.json")]
    [InlineData("--profile a.simc --player 66")]
    [InlineData("--profile a.simc --import-fight f.raw.json --player 66 --dungeon Default")]
    [InlineData("--profile a.simc --import-fight")]
    public void Malformed_Command_Line_Is_A_Usage_Error(string commandLine)
    {
        Assert.Throws<CliUsageException>(() => CliOptions.Parse(commandLine.Split(' ')));
    }
}
