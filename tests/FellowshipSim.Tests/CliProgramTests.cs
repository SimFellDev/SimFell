using FellowshipSim.Core.Engine;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using FellowshipSim.Cli;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Logs;
using FellowshipSim.UI.Build;

namespace FellowshipSim.Tests;

public sealed class CliProgramTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"simfell-{Guid.NewGuid():N}");

    public CliProgramTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static string Character() => new SimcProfile(BuildEditor.NewBuild("Rime"), "actions=frost_bolt\n").Format();

    private static int Run(params string[] args) => (int)typeof(CliOptions).Assembly.EntryPoint!.Invoke(null, [args])!;

    private string Write(string name, string text)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    private List<string> FilesOfEachRole() => [.. SimProfileReportFixture.OneRowOfEachRole.Select(r => Write(r.Hero + ".simc", r.Profile))];

    private static string[] Profiles(IEnumerable<string> paths) => [.. paths.SelectMany(p => new[] { "--profile", p })];

    [Fact]
    public async Task Several_Profiles_Write_A_Row_For_Each_File_With_The_Numbers_Of_Its_Own_Sim()
    {
        var rows = SimProfileReportFixture.OneRowOfEachRole;
        var paths = FilesOfEachRole();
        var output = Path.Combine(_folder, "out", "report.json");
        string[] args = [.. Profiles(paths), "--iterations", "2", "--threads", "1", "--seed", "1", "--format", "json", "--output", output];
        var options = CliOptions.Of(new SimfellCommand().Parse(args, SimfellCommand.ParserConfiguration));

        Assert.Equal(0, Run(args));

        var json = File.ReadAllText(output);
        Assert.Contains(Environment.NewLine + "  ", json);
        var report = JsonSerializer.Deserialize<SimProfileReport>(json, JsonSerializerOptions.Web)!;
        Assert.Equal(GamePatch.Current, report.Patch);
        Assert.Equal(DateTimeKind.Utc, report.CreatedAt.Kind);
        Assert.Equal(rows.Select(r => r.Hero), report.Rows.Select(r => r.Hero));
        var engine = new LocalSimEngine();
        for (var i = 0; i < rows.Count; i++)
        {
            var sim = options.Read(File.ReadAllText(paths[i]));
            var result = await engine.SimulateAsync(sim.Profile, sim.Settings with { Seeds = new FightSeeds(1, Build: i) }, null);
            Assert.Equal(options.Text(rows[i].Profile), report.Rows[i].Profile);
            Assert.Equal(2, report.Rows[i].Iterations);
            Assert.Equal(result.MeanDps, report.Rows[i].Dps);
            Assert.Equal(report.Rows[i].Role is Role.Dps ? null : result.MeanHps, report.Rows[i].Hps);
            Assert.Equal(report.Rows[i].Role is Role.Tank ? result.Dtps?.Dtps : null, report.Rows[i].Dtps);
        }
    }

    [Fact]
    public void Several_Profiles_Write_The_Table_As_Text_And_The_Page_As_Html()
    {
        var profiles = Profiles(FilesOfEachRole());
        var json = Path.Combine(_folder, "report.json");
        var text = Path.Combine(_folder, "report.txt");
        var html = Path.Combine(_folder, "report.html");

        Assert.Equal(0, Run([.. profiles, "--iterations", "2", "--threads", "1", "--seed", "1", "--format", "json", "--output", json]));
        Assert.Equal(0, Run([.. profiles, "--iterations", "2", "--threads", "1", "--seed", "1", "--output", text]));
        Assert.Equal(0, Run([.. profiles, "--iterations", "2", "--threads", "1", "--seed", "1", "--format", "html", "--output", html]));

        var report = JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(json), JsonSerializerOptions.Web)!;
        Assert.Equal(TextSummary.Format(report), File.ReadAllText(text));
        var page = File.ReadAllText(html);
        Assert.Equal(report.Rows.Count, Regex.Matches(page, "<tr class=\"hero-row\"").Count);
        Assert.All(report.Rows, r => Assert.Contains($"<pre>{WebUtility.HtmlEncode(r.Profile)}</pre>", page));
    }

    [Fact]
    public void Profiles_With_No_Seed_Are_One_Run_Of_Its_Own_Seed()
    {
        SimProfileReport Report(string name)
        {
            var path = Path.Combine(_folder, name);
            Assert.Equal(0, Run([.. Profiles(FilesOfEachRole()), "--iterations", "2", "--threads", "1", "--format", "json", "--output", path]));
            return JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(path), JsonSerializerOptions.Web)!;
        }
        var (first, second) = (Report("first.json"), Report("second.json"));
        Assert.NotEqual(Assert.Single(first.Rows.Select(r => r.Seed).Distinct()), Assert.Single(second.Rows.Select(r => r.Seed).Distinct()));
        Assert.NotEqual(first.Rows.Select(r => r.Dps), second.Rows.Select(r => r.Dps));
    }

    [Fact]
    public async Task One_Profile_Writes_Its_Summary_As_Text_Its_Sim_Result_As_Json_And_A_Page_Of_One_Row_As_Html()
    {
        var path = Write("rime.simc", Character());
        var json = Path.Combine(_folder, "result.json");
        var text = Path.Combine(_folder, "result.txt");
        var html = Path.Combine(_folder, "result.html");
        string[] args = ["--profile", path, "--iterations", "2", "--duration", "30", "--threads", "1", "--seed", "1"];
        var options = CliOptions.Of(new SimfellCommand().Parse(args, SimfellCommand.ParserConfiguration));
        var sim = options.Read(Character());
        var expected = await new LocalSimEngine().SimulateAsync(sim.Profile, sim.Settings, null);

        Assert.Equal(0, Run([.. args, "--output", text]));
        Assert.Equal(0, Run([.. args, "--format", "json", "--output", json]));
        Assert.Equal(0, Run([.. args, "--format", "html", "--output", html]));

        Assert.Equal(TextSummary.Format(expected), File.ReadAllText(text));
        var result = JsonSerializer.Deserialize<SimResult>(File.ReadAllText(json), JsonSerializerOptions.Web)!;
        Assert.Equal(expected.MeanDps, result.MeanDps);
        Assert.Equal(2, result.Iterations);
        var page = File.ReadAllText(html);
        Assert.Single(Regex.Matches(page, "<tr class=\"hero-row\" data-hero=\"Rime\""));
        Assert.Single(Regex.Matches(page, "<li class=\"bar\""));
        Assert.Contains($"<pre>{WebUtility.HtmlEncode(options.Text(Character()))}</pre>", page);
        Assert.Contains($"<span class=\"value\">{expected.MeanDps.ToString("N0", CultureInfo.InvariantCulture)}</span>", page);
    }

    [Fact]
    public void Print_Profile_Writes_The_Profile_The_Sim_Runs()
    {
        var path = Write("rime.simc", Character());
        var output = Path.Combine(_folder, "printed.simc");
        string[] args = ["--profile", path, "--iterations", "7", "--print-profile", "--output", output];

        Assert.Equal(0, Run(args));

        Assert.Equal(CliOptions.Of(new SimfellCommand().Parse(args, SimfellCommand.ParserConfiguration)).Read(Character()).Format(), File.ReadAllText(output));
    }

    [Fact]
    public void A_Missing_Or_Unreadable_Profile_Exits_With_1_Before_The_First_Sim()
    {
        var good = Write("good.simc", Character());
        var bad = Write("bad.simc", Character() + "iterations=many\n");
        var nobody = Write("nobody.simc", "nobody=\"x\"\nactions=frost_bolt\n");
        var output = Path.Combine(_folder, "report.txt");

        Assert.Equal(1, Run("--profile", good, "--profile", Path.Combine(_folder, "missing.simc"), "--iterations", "2", "--output", output));
        Assert.Equal(1, Run("--profile", good, "--profile", bad, "--output", output));
        Assert.Equal(1, Run("--profile", good, "--profile", nobody, "--iterations", "2", "--output", output));
        Assert.Equal(1, Run("--profile", Path.Combine(_folder, "missing.simc")));
        Assert.Equal(1, Run("--profile", bad));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_Profile_With_No_Actions_Line_Sims_Its_Heros_Default_Action_List()
    {
        var character = new SimcProfile(BuildEditor.NewBuild("Rime"), "").Format();
        var path = Write("character.simc", character);
        var output = Path.Combine(_folder, "printed.simc");

        Assert.Equal(0, Run("--profile", path, "--iterations", "2", "--print-profile", "--output", output));

        Assert.Equal(SimcProfile.Parse($"{character}\n{DefaultActionLists.Read("Rime", DefaultActionLists.DefaultName)}").ActionList,
            SimProfile.Parse(File.ReadAllText(output)).Profile.ActionList);
    }

    [Theory]
    [InlineData("--profile a.simc --format xml")]
    public void A_Usage_Error_Exits_With_2(string commandLine) => Assert.Equal(2, Run(commandLine.Split(' ')));

    [Fact]
    public void A_Directive_Token_Before_A_Profile_Exits_With_2_And_Runs_No_Sim()
    {
        var path = Write("rime.simc", Character());
        var output = Path.Combine(_folder, "result.txt");

        Assert.Equal(2, Run("[suggest]", "--profile", path, "--iterations", "2", "--threads", "1", "--output", output));
        Assert.Equal(2, Run("[diagram]", "--profile", path, "--iterations", "2", "--threads", "1", "--output", output));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_Profile_Path_Starting_With_An_At_Sign_Is_A_File_Of_That_Name() => Assert.Equal(1, Run("--profile", "@missing.simc"));

    [Theory]
    [InlineData("[suggest] --help")]
    public void Help_Exits_With_0(string commandLine) => Assert.Equal(0, Run(commandLine.Split(' ')));

    [Fact]
    public void A_Missing_Fight_Exits_With_1_And_A_Player_Outside_The_Fight_With_2()
    {
        var profile = Write("xavian.simc", new SimcProfile(BuildEditor.NewBuild("Xavian"), "actions=auto_attack\n").Format());
        var fight = Write("fight.raw.json",
            """{"fight":{"id":7,"friendlyPlayers":[1]},"master_data":{"actors":[{"id":1,"name":"a","type":"Player","subType":"Xavian"}]},"events":[]}""");
        var output = Path.Combine(_folder, "printed.simc");

        Assert.Equal(1, Run("--profile", profile, "--import-fight", Path.Combine(_folder, "missing.raw.json"), "--player", "1", "--print-profile", "--output", output));
        Assert.Equal(2, Run("--profile", profile, "--import-fight", fight, "--player", "nobody", "--print-profile", "--output", output));
        Assert.Equal(2, Run("--profile", profile, "--import-fight", fight, "--player", "9", "--print-profile", "--output", output));
        Assert.Equal(1, Run("--profile", profile, "--import-fight", fight, "--player", "1", "--print-profile", "--output", output));
        Assert.False(File.Exists(output));
    }
}
