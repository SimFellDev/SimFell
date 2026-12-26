using System.Text.Json;
using FellowshipSim.Cli;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Import;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Simc;
using FellowshipSim.UI.Build;
using FellowshipSim.UI.Pages;

namespace FellowshipSim.Tests;

public class SimProfileFileTests
{
    private const string Example = """
        override.ability.frost_bolt.coefficient=2.2

        rime="Base"
        talents=avalanche/coalescing_frost
        override.ability.ice_comet.damage_multiplier=1.1
        actions+=/frost_bolt

        copy="Longer blitz"
        override.ability.ice_blitz.cooldown=90

        copy="No blitz change",Base
        talents=avalanche/chilling_finesse
        """;

    private const string FrostBolt = "override.ability.frost_bolt.coefficient=2.2", IceComet = "override.ability.ice_comet.damage_multiplier=1.1",
        IceBlitz = "override.ability.ice_blitz.cooldown=90";

    private static string Lines(params string[] lines) => string.Join('\n', lines);

    private static List<SimProfile> Read(string text) => [.. SimProfileFile.Parse(text).Profiles.Select(p => SimProfile.Parse(p.Text))];

    private static string[] Names(IEnumerable<SimProfile> profiles) => [.. profiles.Select(p => p.Profile.Build.Name)];

    private static string[] Overrides(SimProfile profile) => [.. (profile.Settings.Overrides ?? []).Select(EngineOverrideLine.Format)];

    private static string[] Talents(SimProfile profile) => [.. profile.Profile.Build.Talents.Select(t => AplNames.Slug(BuildHeroes.TalentName("Rime", t)!))];

    private static string[] Actions(SimProfile profile) => profile.Profile.ActionList.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void Same(SimProfile expected, SimProfile actual) => Assert.Equal(expected.Format(), actual.Format());

    [Fact]
    public void The_Example_Gives_Each_Profile_Its_Overrides()
    {
        var profiles = Read(Example);

        Assert.Empty(SimProfileFile.Problems(Example));
        Assert.Equal(["Base", "Longer blitz", "No blitz change"], Names(profiles));
        Assert.Equal([FrostBolt, IceComet], Overrides(profiles[0]));
        Assert.Equal([FrostBolt, IceComet, IceBlitz], Overrides(profiles[1]));
        Assert.Equal([FrostBolt, IceComet], Overrides(profiles[2]));
        Assert.Equal(["avalanche", "coalescing_frost"], Talents(profiles[1]));
        Assert.Equal(["avalanche", "chilling_finesse"], Talents(profiles[2]));
        Assert.All(profiles, p => Assert.Equal(["actions+=/frost_bolt"], Actions(p)));
    }

    [Fact]
    public void A_Copy_Has_The_Lines_Of_The_Profile_Above_Or_Of_Its_Named_Source()
    {
        var profiles = Read(Lines("rime=\"Base\"", "crit_rating=10", "copy=One", "crit_rating=20", IceBlitz, "copy=Two", "haste_rating=5",
            "copy=\"Three, last\" , \"One\"", "spirit_rating=7", "override.ability.iceblitz.cooldown=60"));

        Assert.Equal(["Base", "One", "Two", "Three, last"], Names(profiles));
        Assert.Equal([10, 20, 20, 20], profiles.Select(p => p.Profile.Build.CritRating));
        Assert.Equal([0, 0, 5, 0], profiles.Select(p => p.Profile.Build.HasteRating));
        Assert.Equal([0, 0, 0, 7], profiles.Select(p => p.Profile.Build.SpiritRating));
        Assert.Equal([IceBlitz], Overrides(profiles[2]));
        Assert.Equal(["override.ability.iceblitz.cooldown=60"], Overrides(profiles[3]));
    }

    [Fact]
    public void A_Line_Replaces_Or_Adds_To_The_Sources_Lines_Of_Its_Key()
    {
        var profiles = Read(Lines("rime=\"Base\"", "talents=avalanche", "actions=/frost_bolt", "actions+=/call_action_list,name=burst", "actions.burst=/ice_comet", "",
            "copy=Adds", "talents+=coalescing_frost", "# Blitz last", "actions+=/ice_blitz", "",
            "copy=Replaces", "talents=chilling_finesse", "actions=/ice_blitz", "actions+=/frost_bolt"));

        Assert.Equal(["avalanche", "coalescing_frost"], Talents(profiles[1]));
        Assert.Equal(["actions=/frost_bolt", "actions+=/call_action_list,name=burst", "actions.burst=/ice_comet", "# Blitz last", "actions+=/ice_blitz"], Actions(profiles[1]));
        Assert.Equal(["chilling_finesse"], Talents(profiles[2]));
        Assert.Equal(["actions.burst=/ice_comet", "actions=/ice_blitz", "actions+=/frost_bolt"], Actions(profiles[2]));
    }

    [Fact]
    public void Settings_Party_And_Dungeon_Below_A_Copy_Line_Are_Every_Profiles()
    {
        var profiles = Read(Lines("rime=\"Base\"", "seed=3", "party_member=A", "role=tank", "party_member=B", "role=healer", "copy=One", "crit_rating=20", "seed=7",
            "party_member=C", "damage_scale=2", DefaultDungeons.Default.Format(), "copy=Two", "stamina=9"));

        Assert.All(profiles, p => Assert.Equal(7, p.Settings.FirstSeed));
        Assert.All(profiles, p => Assert.Equal(2, p.Settings.Pattern!.Scale));
        Assert.All(profiles, p => Assert.Equal(DefaultDungeons.Default.Format(), p.Settings.Dungeon!.Format()));
        Assert.All(profiles, p => Assert.Equal(["A", "B", "C"], p.Settings.Party!.Select(m => m.Name)));
        Assert.Equal([0, 0, 9], profiles.Select(p => p.Profile.Build.Stamina));
    }

    [Theory]
    [InlineData("copy=One\nrime=\"Base\"", 1, "a copy goes below the profile it copies")]
    [InlineData("rime=\"Base\"\n\ncopy=One,Bass\ncrit_rating=1", 3, "there is no profile 'Bass' above this line")]
    [InlineData("rime=\"Base\"\ncopy=One,Two\ncopy=Two", 2, "there is no profile 'Two' above this line")]
    [InlineData("rime=\"Base\"\ncopy=\"Base\"", 2, "'Base' is already a profile of this file")]
    [InlineData("rime=\"Base\"\nrime=\"Other\"", 2, "a file has one hero line; copy=<name> starts another profile")]
    [InlineData("rime=\"Base\"\ncopy=One\nardeos=\"Other\"", 3, "a file has one hero line; copy=<name> starts another profile")]
    [InlineData("rime=\"Base\"\ncopy=\ncrit_rating=1", 2, "a copy is copy=<name> or copy=<name>,<source>")]
    [InlineData("rime=\"Base\"\ncrit_rating=1\ncopy=One\ncrit_rating+=1", 4, "crit_rating has one value, and crit_rating=<value> replaces it")]
    [InlineData("rime=\"Base\"\ntalents=nothing\ncopy=One\ncopy=Two", 2, "no talent 'nothing'")]
    [InlineData("rime=\"Base\"\ncopy=One\ntalents=nothing\ncopy=Two\ntalents=avalanche", 3, "no talent 'nothing'")]
    [InlineData("rime=\"Base\"\ncopy=One\nseed=many\ncopy=Two", 3, "'many' is not a whole number")]
    [InlineData("rime=\"Base\"\ncopy=One\nrole=tank", 3, SimProfile.MemberKeyProblem)]
    [InlineData("rime=\"Base\"\ncopy=One\nparty_member=A\nparty_member=B\nparty_member=C\ntalents=avalanche", 6, SimProfile.HeroLineAfterPartyProblem)]
    public void A_Problem_Is_Once_On_Its_Line_Of_The_File(string text, int line, string problem)
    {
        Assert.Equal([new SimProfileProblem(line, problem)], WithoutPlaces(SimProfileFile.Problems(text)));
        Assert.Equal([new SimProfileProblem(line, problem)], WithoutPlaces(new SimcLanguage().Check(null, text)!.Problems));
        var thrown = Assert.Throws<SimcLineException>(() => Read(text));
        Assert.Equal(line, thrown.Line);
        Assert.Equal(problem, thrown.Problem);
    }

    [Fact]
    public void One_Profiles_Text_With_A_Copy_Line_Has_A_Problem_On_It() =>
        Assert.Equal([new SimProfileProblem(2, SimProfile.CopyInOneProfileProblem)], SimProfile.Problems("rime=\"Base\"\ncopy=One\ncrit_rating=1"));

    [Fact]
    public void An_Override_Is_Left_Out_Of_The_Profiles_With_No_Use_For_It()
    {
        const string invictus = "override.ability.invictus.damage_multiplier=2";
        string[] file = [invictus, "xavian=\"Base\"", "copy=One", "talents=invictus"];
        var profiles = Read(Lines(file));

        Assert.Empty(SimProfileFile.Problems(Lines(file)));
        Assert.Empty(Overrides(profiles[0]));
        Assert.Equal([invictus], Overrides(profiles[1]));
        Assert.Equal([new SimProfileProblem(1, "Xavian has no ability 'invictus'")], WithoutPlaces(SimProfileFile.Problems(Lines(file[..3]))));
        Assert.Equal([new SimProfileProblem(3, "Xavian has no ability 'invictus'")], WithoutPlaces(SimProfileFile.Problems(Lines("xavian=\"Base\"", "copy=One", invictus, "copy=Two,Base", "talents=invictus"))));
    }

    [Fact]
    public void Each_Line_Of_A_Profiles_Text_Has_Its_Line_Of_The_File()
    {
        var file = Example.Split('\n').Select(l => l.TrimEnd('\r')).ToList();

        Assert.All(SimProfileFile.Parse(Example).Profiles, p =>
        {
            var lines = p.Text.Split('\n');
            Assert.Equal(lines.Length, p.FileLines.Count);
            for (var i = 0; i < lines.Length; i++) Assert.Equal(lines[i].StartsWith("rime=") ? "rime=\"Base\"" : lines[i], p.FileLines[i] == 0 ? "" : file[p.FileLines[i] - 1]);
        });
    }

    [Fact]
    public void A_Text_With_No_Copy_Line_Is_Its_Own_Profile()
    {
        var text = Example[..Example.IndexOf("copy=", StringComparison.Ordinal)];
        var file = SimProfileFile.Parse(text);

        Assert.Equal(text, Assert.Single(file.Profiles).Text);
        Assert.Equal(SimProfile.Parse(text).Format(), file.Format(SimProfile.Parse(text)));
    }

    [Theory]
    [InlineData(Example)]
    [InlineData("override.ability.invictus.damage_multiplier=2\nxavian=\"Base\"\ncrit_rating=4\nactions=/auto_attack\n# End\n\ncopy=One\ntalents=invictus\nactions+=/invictus\nseed=4\ncopy=Two,Base\ncrit_rating=5\ncopy=\"Three, last\",One\nactions=/auto_attack\n")]
    public void Format_Reads_Back_To_The_Same_Profiles(string text)
    {
        var file = SimProfileFile.Parse(text);
        var profiles = Read(text);
        var formatted = file.Format(profiles[0]);
        var again = Read(formatted);

        Assert.Equal(profiles.Count, again.Count);
        for (var i = 0; i < profiles.Count; i++) Same(profiles[i], again[i]);
        Assert.Equal(formatted, SimProfileFile.Parse(formatted).Format(again[0]));
    }

    [Fact]
    public async Task The_Profiles_Result_Is_Its_Result_Alone()
    {
        const string settings = "\niterations=3\nduration=30\nthreads=1\n";
        var alone = SimProfile.Parse(Example[..Example.IndexOf("copy=", StringComparison.Ordinal)] + settings);
        var inFile = Read(Example + settings)[0];
        var engine = new LocalSimEngine();

        Assert.Equal(JsonSerializer.Serialize(await engine.SimulateAsync(alone.Profile, alone.Settings, null)),
            JsonSerializer.Serialize(await engine.SimulateAsync(inFile.Profile, inFile.Settings, null)));
    }

    [Fact]
    public void The_Command_Line_Has_A_Row_For_Each_Profile_And_Prints_The_File()
    {
        var folder = Directory.CreateTempSubdirectory("simfell-").FullName;
        try
        {
            var path = Path.Combine(folder, "example.simc");
            var output = Path.Combine(folder, "report.json");
            var printed = Path.Combine(folder, "printed.simc");
            File.WriteAllText(path, Example);

            Assert.Equal(0, Run("--profile", path, "--iterations", "2", "--duration", "30", "--threads", "1", "--format", "json", "--output", output));
            Assert.Equal(0, Run("--profile", path, "--iterations", "2", "--print-profile", "--output", printed));

            var report = JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(output), JsonSerializerOptions.Web)!;
            Assert.Equal(["Base", "Longer blitz", "No blitz change"], report.Rows.Select(r => r.ProfileName));
            Assert.All(report.Rows, r => Assert.Equal(2, r.Iterations));
            var profiles = Read(File.ReadAllText(printed));
            Assert.Equal(["Base", "Longer blitz", "No blitz change"], Names(profiles));
            Assert.All(profiles, p => Assert.Equal(2, p.Settings.Iterations));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Print_Profile_Keeps_The_Actions_Of_A_Copy_Of_A_Profile_With_None()
    {
        const string text = "rime=\"Base\"\ncopy=One\nactions+=/frost_bolt\nactions+=/ice_comet\n";
        var file = SimProfileFile.Parse(text);
        var withList = SimProfile.Parse(CliOptions.WithDefaultActionList(null, file.Profiles[0].Text));

        var printed = Read(file.Format(withList));

        Assert.Equal(withList.Profile.ActionList, printed[0].Profile.ActionList);
        Assert.Equal(["actions=/frost_bolt", "actions+=/ice_comet"], Actions(printed[1]).Where(l => l.StartsWith("actions=") || l.StartsWith("actions+=")));
    }

    [Fact]
    public void An_Import_Has_A_Compare_Row_For_The_Profile_And_For_Each_Copy()
    {
        var state = new SimPageState { ProfileText = Example };
        state.CompareRows.Add(new CompareRow { ListValue = "own/Rime/Mine" });

        state.ImportProfile();

        Assert.Equal("", state.ImportStatus.Text);
        Assert.Equal("Base", state.Build.Name);
        Assert.Equal(SimExtra.Compare, state.Extra);
        Assert.Equal([null, "Longer blitz", "No blitz change"], state.CompareRows.Select(r => r.Copy?.Build.Name));
        Assert.Equal([[], [new EngineOverride(OverrideKind.Ability, "ice_blitz", "cooldown", 90)], []], state.CompareRows.Select(r => r.Overrides));
        Assert.All(state.CompareRows, r => Assert.Equal("actions+=/frost_bolt", state.OwnListText(r)!.Trim()));
        var row = state.CompareRows[1];
        var run = SimProfile.Parse(state.SimProfileText(row.Copy!.Build, state.OwnListText(row)!, row.Overrides));
        Assert.Equal("Longer blitz", run.Profile.Build.Name);
        Assert.Equal([FrostBolt, IceComet, IceBlitz], Overrides(run));
        Assert.Equal([FrostBolt, IceComet], state.Overrides.Select(EngineOverrideLine.Format));
    }

    [Fact]
    public void An_Import_With_No_Copy_Leaves_The_Compare_Rows()
    {
        var row = new CompareRow { ListValue = "own/Rime/Mine" };
        var state = new SimPageState { ProfileText = "rime=\"Base\"\nactions=/frost_bolt" };
        state.CompareRows.Add(row);

        state.ImportProfile();

        Assert.Same(row, Assert.Single(state.CompareRows));
        Assert.Equal(SimExtra.None, state.Extra);
    }

    [Fact]
    public void A_Copy_In_A_File_With_No_Actions_Has_The_Pages_List()
    {
        var state = new SimPageState { ProfileText = "rime=\"Base\"\ncopy=One" };
        state.ImportProfile();
        Assert.All(state.CompareRows, r => Assert.Equal(state.ActionListValue, r.ListValue));

        state = new SimPageState { ProfileText = "rime=\"Base\"\ncopy=One", ActionListValue = "", ActionListText = "actions=/ice_comet" };
        state.ImportProfile();
        Assert.All(state.CompareRows, r => Assert.Equal("actions=/ice_comet", state.OwnListText(r)));
    }

    private static IEnumerable<SimProfileProblem> WithoutPlaces(IEnumerable<SimProfileProblem> problems) => problems.Select(p => p with { At = null });

    private static int Run(params string[] args) => (int)typeof(CliOptions).Assembly.EntryPoint!.Invoke(null, [args])!;
}
