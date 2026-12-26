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
    public void Each_Override_Option_Is_A_Line_At_The_Top_Of_The_File()
    {
        var options = Options("--profile", "rime.simc", "--override", "ability.frost_bolt.coefficient=2.2", "--override", "ability.ice_blitz.cooldown=90");

        var file = options.WithOverrides("override.ability.ice_blitz.cooldown=60\n" + Character() + "copy=One\n");

        Assert.StartsWith("override.ability.frost_bolt.coefficient=2.2\noverride.ability.ice_blitz.cooldown=90\noverride", file);
        Assert.Empty(options.Lines);
        var profiles = SimProfileFile.Parse(file).Profiles.Select(p => SimProfile.Parse(p.Text)).ToList();
        Assert.Equal(2, profiles.Count);
        Assert.All(profiles, p => Assert.Equal([2.2, 90, 60], p.Settings.Overrides!.Select(o => o.Amount)));
        Assert.Equal(Character(), Options("--profile", "rime.simc").WithOverrides(Character()));
    }

    [Theory]
    [InlineData("ability.frost_bolt=2.2")]
    [InlineData("ability.frost_bolt.coefficient")]
    [InlineData("ability.frost_bolt.coefficient=much")]
    [InlineData("abilty.frost_bolt.coefficient=2")]
    public void An_Override_Option_That_Does_Not_Read_Is_A_Usage_Error(string value)
    {
        var parse = new SimfellCommand().Parse(["--profile", "rime.simc", "--override", value], SimfellCommand.ParserConfiguration);

        Assert.Contains($"not '{value}'", Assert.Single(parse.Errors).Message);
    }

    [Fact]
    public void A_Problem_Has_Its_Line_Of_The_File_Or_Its_Override_Option()
    {
        var options = Options("--profile", "rime.simc", "--override", "ability.nothing.cooldown=1");
        string Problem(CliOptions given, string file) =>
            given.ProblemText(Assert.Throws<SimcLineException>(() => given.Read(SimProfileFile.Parse(given.WithOverrides(file)).Profiles[0].Text)));

        Assert.Equal("--override ability.nothing.cooldown=1: Rime has no ability 'nothing'.", Problem(options, Character()));
        Assert.Equal(Problem(Options("--profile", "rime.simc"), "rime=\"x\"\nseed=many"), Problem(options, "rime=\"x\"\nseed=many"));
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
    public async Task An_Import_Has_The_Fights_Dungeon_Party_And_Pattern_With_The_Options()
    {
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", "PCyzqnLDHxkdfwFB_fight15.raw.json");
        if (!File.Exists(path)) return;
        var raw = File.ReadAllBytes(path);
        var xavian = Engine.Replay.FightParty.Read(raw).Members.Single(m => m.Hero == "Xavian");
        var character = new SimcProfile(BuildEditor.NewBuild("Xavian"), "actions=auto_attack\n").Format()
            + "party_member=Gwen,role=healer\nparty_member=Ada\nparty_member=Bo\nincoming_hit=none\n";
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
    public void Several_Profiles_Are_The_Profile_Paths_In_The_Order_Given()
    {
        var options = Options("--profile", "b.simc", "--iterations", "200", "--profile=a.simc", "--threads", "2", "--profile", "b.simc");

        Assert.Equal(["b.simc", "a.simc", "b.simc"], options.ProfilePaths);
        Assert.Equal(["iterations=200", "threads=2"], options.Lines);
    }

    [Theory]
    [InlineData("")]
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
