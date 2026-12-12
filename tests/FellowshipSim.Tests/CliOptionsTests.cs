using System.Globalization;
using FellowshipSim.Cli;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.UI.Build;

namespace FellowshipSim.Tests;

public class CliOptionsTests
{
    private static string Character() => new SimcProfile(BuildEditor.NewBuild("Rime"), "actions=frost_bolt\n").Format();

    private static CliOptions Options(params string[] args)
    {
        var parse = new SimfellCommand().Parse(args, SimfellCommand.ParserConfiguration);
        Assert.Empty(parse.Errors);
        return CliOptions.Of(parse);
    }

    [Fact]
    public void Profile_Alone_Gets_The_Default_Settings_And_Text()
    {
        var options = Options("--profile", "rime.simc");

        Assert.Equal(["rime.simc"], options.ProfilePaths);
        Assert.Null(options.OutputPath);
        Assert.Empty(options.Lines);
        Assert.Equal(CliOptions.DefaultSettings, options.Read(Character()).Settings);
        Assert.Equal(CliOutputFormat.Text, options.Format);
    }

    [Fact]
    public void Every_Option_Sets_Its_Setting()
    {
        var options = Options("--profile", "rime.simc", "--iterations", "200", "--duration=90.5", "--targets", "3",
            "--seed", "-7", "--threads", "2", "--format", "json");

        Assert.Equal(new SimSettings(200, 90.5, TargetCount: 3, FirstSeed: -7, DegreeOfParallelism: 2), options.Read(Character()).Settings);
        Assert.Equal(CliOutputFormat.Json, options.Format);
    }

    [Fact]
    public void Each_Sim_Setting_Option_Is_A_Line_In_The_Options_Order()
    {
        var options = Options("--proc-reaction", "150", "--reactions", "off", "--threads", "2", "--seed", "-7", "--targets", "3", "--dungeon", DefaultDungeons.DefaultName,
            "--duration", "90.5", "--target-error", "2", "--iterations", "200", "--profile", "rime.simc");

        Assert.Equal(["iterations=200", "target_error=2", "duration=90.5", DefaultDungeons.Default.Format(), "targets=3", "seed=-7", "threads=2", "reaction_delays=false", "proc_reaction=0.15"],
            options.Lines);
    }

    [Fact]
    public void A_Repeated_Option_Has_Its_Last_Value()
    {
        var options = Options("--profile", "rime.simc", "--iterations", "5", "--format", "json", "--output", "a.txt", "--iterations", "7", "--format", "html", "--output", "b.txt");

        Assert.Equal(["iterations=7"], options.Lines);
        Assert.Equal(CliOutputFormat.Html, options.Format);
        Assert.Equal("b.txt", options.OutputPath);
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("sv-SE")]
    public void A_Number_Reads_The_Same_In_Every_Culture(string culture)
    {
        var current = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            Assert.Equal(["duration=90.5", "seed=-7", "proc_reaction=0.15"], Options("--profile", "rime.simc", "--duration", "90.5", "--seed", "-7", "--proc-reaction", "150").Lines);
        }
        finally
        {
            CultureInfo.CurrentCulture = current;
        }
    }

    [Fact]
    public void Options_Replace_The_Profiles_Settings()
    {
        var profileSettings = new SimSettings(750, 200, TargetCount: 2, FirstSeed: 4, LengthVariance: 0.2, Boss: false);
        var profile = new SimProfile(new SimcProfile(BuildEditor.NewBuild("Rime"), "actions=frost_bolt\n"), profileSettings).Format();
        var options = Options("--profile", "rime.simc", "--iterations", "50", "--reactions", "off");

        Assert.Equal(profileSettings with { Iterations = 50, ReactionDelays = false }, options.Read(profile).Settings);
    }

    [Fact]
    public void Dungeon_Option_Replaces_The_Profiles_Dungeon()
    {
        var mine = DefaultDungeons.Default with { Name = "Mine", TimeLimitSeconds = 600 };
        var profile = new SimProfile(new SimcProfile(BuildEditor.NewBuild("Rime"), "actions=frost_bolt\n"), new SimSettings(10, 600, Dungeon: mine)).Format();
        var options = Options("--profile", "rime.simc", "--dungeon", DefaultDungeons.DefaultName);

        var settings = options.Read(profile).Settings;

        Assert.Equal(DefaultDungeons.Default.Format(), settings.Dungeon!.Format());
        Assert.Equal(DefaultDungeons.Default.TimeLimitSeconds, settings.DurationSeconds);
    }

    [Fact]
    public void Import_Options_Name_The_Fight_The_Player_And_The_Print()
    {
        var options = Options("--profile", "x.simc", "--import-fight", "f.raw.json", "--player=Baiqi", "--print-profile", "--iterations", "3");

        Assert.Equal("f.raw.json", options.ImportFightPath);
        Assert.Equal("Baiqi", options.Player);
        Assert.True(options.PrintProfile);
        Assert.Equal(["iterations=3"], options.Lines);
        var plain = Options("--profile", "x.simc");
        Assert.Null(plain.ImportFightPath);
        Assert.Null(plain.Player);
        Assert.False(plain.PrintProfile);
    }

    [Fact]
    public async Task An_Import_Has_The_Fights_Dungeon_Party_And_Pattern_With_The_Options()
    {
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "PCyzqnLDHxkdfwFB_fight15.raw.json");
        if (!File.Exists(path)) return;
        var raw = File.ReadAllBytes(path);
        var xavian = Engine.Replay.FightParty.Read(raw).Members.Single(m => m.Hero == "Xavian");
        var character = new SimcProfile(BuildEditor.NewBuild("Xavian"), "actions=auto_attack\n").Format()
            + "party_member=Gwen,role=healer\nincoming_hit=none\n";
        var options = Options("--profile", "x.simc", "--import-fight", path, "--player", xavian.Name.ToUpperInvariant(), "--iterations", "3", "--seed", "9");

        var (sim, currentPatch) = await options.ImportAsync(character, new LocalSimEngine());

        Assert.True(currentPatch);
        Assert.Equal(xavian.ActorId, CliOptions.PlayerId(raw, xavian.ActorId.ToString()));
        var read = options.Read(character);
        var expected = SimProfile.FromFight(read.Profile, read.Settings with { IncomingDamage = true }, raw, xavian.ActorId);
        Assert.Equal(expected.Format(), sim.Format());
        Assert.Equal(3, sim.Settings.Iterations);
        Assert.Equal(9, sim.Settings.FirstSeed);
        Assert.True(sim.Settings.IncomingDamage);
        Assert.Equal(3, sim.Settings.Party!.Count);
        Assert.NotEmpty(sim.Settings.Pattern!.Hits!);
        Assert.Throws<CliUsageException>(() => CliOptions.PlayerId(raw, "nobody"));
        Assert.Throws<CliUsageException>(() => CliOptions.PlayerId(raw, "9999"));
    }

    [Fact]
    public async Task A_Profile_With_No_Import_Is_Read_As_Before()
    {
        var options = Options("--profile", "rime.simc", "--iterations", "7");

        var (sim, currentPatch) = await options.ImportAsync(Character(), new LocalSimEngine());

        Assert.True(currentPatch);
        Assert.Equal(options.Read(Character()).Format(), sim.Format());
    }

    [Fact]
    public async Task An_Import_Of_A_File_With_No_Party_Is_Its_Problem()
    {
        var path = Path.Combine(Path.GetTempPath(), $"cli-import-{Guid.NewGuid():N}.raw.json");
        await File.WriteAllTextAsync(path, """{"fight":{"id":7,"friendlyPlayers":[1]},"master_data":{"actors":[{"id":1,"name":"a","type":"Player","subType":"Xavian"}]},"events":[]}""");
        try
        {
            var options = Options("--profile", "x.simc", "--import-fight", path, "--player", "1");
            var character = new SimcProfile(BuildEditor.NewBuild("Xavian"), "actions=auto_attack\n").Format();
            await Assert.ThrowsAsync<SimEngineException>(() => options.ImportAsync(character, new LocalSimEngine()));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Several_Profiles_Are_The_Profile_Paths_In_The_Order_Given()
    {
        var options = Options("--profile", "b.simc", "--iterations", "200", "--profile=a.simc", "--threads", "2", "--profile", "b.simc");

        Assert.Equal(["b.simc", "a.simc", "b.simc"], options.ProfilePaths);
        Assert.Equal(["iterations=200", "threads=2"], options.Lines);
    }

    [Theory]
    [InlineData("--profile a.simc", "text", CliOutputFormat.Text)]
    [InlineData("--profile a.simc", "json", CliOutputFormat.Json)]
    [InlineData("--profile a.simc", "html", CliOutputFormat.Html)]
    [InlineData("--profile a.simc --profile b.simc", "text", CliOutputFormat.Text)]
    [InlineData("--profile a.simc --profile b.simc", "json", CliOutputFormat.Json)]
    [InlineData("--profile a.simc --profile b.simc", "html", CliOutputFormat.Html)]
    public void Format_Names_The_Format_Of_One_Profile_And_Of_Several(string profiles, string value, CliOutputFormat expected) =>
        Assert.Equal(expected, Options([.. profiles.Split(' '), "--format", value]).Format);

    [Theory]
    [InlineData("--profile a.simc")]
    [InlineData("--profile a.simc --profile b.simc")]
    public void Output_Names_The_Output_Path(string profiles) =>
        Assert.Equal("out/hr.txt", Options([.. profiles.Split(' '), "--output", "out/hr.txt"]).OutputPath);

    [Theory]
    [InlineData("")]
    [InlineData("--iterations 7")]
    [InlineData("--target-error 2")]
    [InlineData("--duration 90 --targets 3 --seed 5 --threads 2")]
    [InlineData("--dungeon Default --reactions off")]
    public void A_Profiles_Text_Parses_To_The_Sim_Profile_One_Profile_Reads(string commandLine)
    {
        string[] args = ["--profile", "rime.simc", .. commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries)];
        var options = Options(args);

        var text = options.Text(Character());

        Assert.StartsWith(Character(), text);
        Assert.Equal(options.Read(Character()).Format(), SimProfile.Parse(text).Format());
        Assert.Equal(options.Read(Character()).Settings.Iterations, SimProfile.Parse(text).Settings.Iterations);
    }

    [Fact]
    public void A_Profiles_Text_Has_The_Profiles_Own_Settings_Without_Their_Options()
    {
        var profile = Character() + "iterations=750\nduration=200\n";
        var options = Options("--profile", "rime.simc", "--seed", "4");

        Assert.Equal(profile + "\nseed=4", options.Text(profile));
    }
}
