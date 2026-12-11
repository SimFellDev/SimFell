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
        string path = Path.Combine(_folder, name);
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
        string output = Path.Combine(_folder, "out", "report.json");
        string[] args = [.. Profiles(paths), "--iterations", "2", "--threads", "1", "--format", "json", "--output", output];
        var options = CliOptions.Of(new SimfellCommand().Parse(args, SimfellCommand.ParserConfiguration));

        Assert.Equal(0, Run(args));

        string json = File.ReadAllText(output);
        Assert.Contains(Environment.NewLine + "  ", json);
        var report = JsonSerializer.Deserialize<SimProfileReport>(json, JsonSerializerOptions.Web)!;
        Assert.Equal(GamePatch.Current, report.Patch);
        Assert.Equal(DateTimeKind.Utc, report.CreatedAt.Kind);
        Assert.Equal(rows.Select(r => r.Hero), report.Rows.Select(r => r.Hero));
        var engine = new LocalSimEngine();
        for (int i = 0; i < rows.Count; i++)
        {
            var sim = options.Read(File.ReadAllText(paths[i]));
            var result = await engine.SimulateAsync(sim.Profile, sim.Settings, null);
            Assert.Equal(options.Text(rows[i].Profile), report.Rows[i].Profile);
            Assert.Equal(2, report.Rows[i].Iterations);
            Assert.Equal(result.MeanDps, report.Rows[i].Dps);
            Assert.Equal(report.Rows[i].Role is Role.Dps ? null : result.MeanHps, report.Rows[i].Hps);
            Assert.Equal(report.Rows[i].Role is Role.Tank ? result.MeanDtps : null, report.Rows[i].Dtps);
        }
    }

    [Fact]
    public async Task A_Sim_Of_A_Rows_Profile_Text_Has_The_Rows_Numbers()
    {
        string output = Path.Combine(_folder, "report.json");
        Assert.Equal(0, Run([.. Profiles(FilesOfEachRole()), "--iterations", "2", "--seed", "3", "--threads", "1", "--format", "json", "--output", output]));
        var report = JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(output), JsonSerializerOptions.Web)!;
        var engine = new LocalSimEngine();

        foreach (var row in report.Rows)
        {
            var sim = SimProfile.Parse(row.Profile);
            var result = await engine.SimulateAsync(sim.Profile, sim.Settings, null);

            Assert.Equal(row.Dps, result.MeanDps);
            Assert.Equal(row.Iterations, result.Iterations);
            if (row.Hps != null) Assert.Equal(row.Hps, result.MeanHps);
            if (row.Dtps != null) Assert.Equal(row.Dtps, result.MeanDtps);
        }
    }

    [Fact]
    public void Two_Runs_Of_One_Seed_Write_Equal_Rows()
    {
        string[] profiles = Profiles(FilesOfEachRole());
        string first = Path.Combine(_folder, "first.json"), second = Path.Combine(_folder, "second.json");

        Assert.Equal(0, Run([.. profiles, "--iterations", "2", "--threads", "1", "--format", "json", "--output", first]));
        Assert.Equal(0, Run([.. profiles, "--iterations", "2", "--threads", "1", "--format", "json", "--output", second]));

        Assert.Equal(JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(first), JsonSerializerOptions.Web)!.Rows,
            JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(second), JsonSerializerOptions.Web)!.Rows);
    }

    [Fact]
    public void Two_Files_Of_One_Hero_Are_Two_Rows_In_The_Order_Given()
    {
        string first = Write("first.simc", Character() + "seed=3\n"), second = Write("second.simc", Character() + "seed=4\n");
        string output = Path.Combine(_folder, "report.json");

        Assert.Equal(0, Run("--profile", second, "--profile", first, "--iterations", "2", "--threads", "1", "--format", "json", "--output", output));

        var rows = JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(output), JsonSerializerOptions.Web)!.Rows;
        Assert.Equal(["Rime", "Rime"], rows.Select(r => r.Hero));
        Assert.Contains("seed=4", rows[0].Profile);
        Assert.Contains("seed=3", rows[1].Profile);
        Assert.NotEqual(rows[0].Dps, rows[1].Dps);
    }

    [Fact]
    public void Several_Profiles_Write_The_Table_As_Text_And_The_Page_As_Html()
    {
        string[] profiles = Profiles(FilesOfEachRole());
        string json = Path.Combine(_folder, "report.json"), text = Path.Combine(_folder, "report.txt"), html = Path.Combine(_folder, "report.html");

        Assert.Equal(0, Run([.. profiles, "--iterations", "2", "--threads", "1", "--format", "json", "--output", json]));
        Assert.Equal(0, Run([.. profiles, "--iterations", "2", "--threads", "1", "--output", text]));
        Assert.Equal(0, Run([.. profiles, "--iterations", "2", "--threads", "1", "--format", "html", "--output", html]));

        var report = JsonSerializer.Deserialize<SimProfileReport>(File.ReadAllText(json), JsonSerializerOptions.Web)!;
        Assert.Equal(TextSummary.Format(report), File.ReadAllText(text));
        string page = File.ReadAllText(html);
        Assert.Equal(report.Rows.Count, Regex.Matches(page, "<tr class=\"hero-row\"").Count);
        Assert.All(report.Rows, r => Assert.Contains($"<pre>{WebUtility.HtmlEncode(r.Profile)}</pre>", page));
    }

    [Fact]
    public async Task One_Profile_Writes_Its_Summary_As_Text_Its_Sim_Result_As_Json_And_A_Page_Of_One_Row_As_Html()
    {
        string path = Write("rime.simc", Character());
        string json = Path.Combine(_folder, "result.json"), text = Path.Combine(_folder, "result.txt"), html = Path.Combine(_folder, "result.html");
        string[] args = ["--profile", path, "--iterations", "2", "--duration", "30", "--threads", "1"];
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
        string page = File.ReadAllText(html);
        Assert.Single(Regex.Matches(page, "<tr class=\"hero-row\" data-hero=\"Rime\""));
        Assert.Single(Regex.Matches(page, "<li class=\"bar\""));
        Assert.Contains($"<pre>{WebUtility.HtmlEncode(options.Text(Character()))}</pre>", page);
        Assert.Contains($"<span class=\"value\">{expected.MeanDps.ToString("N0", CultureInfo.InvariantCulture)}</span>", page);
    }

    [Fact]
    public void Print_Profile_Writes_The_Profile_The_Sim_Runs()
    {
        string path = Write("rime.simc", Character());
        string output = Path.Combine(_folder, "printed.simc");
        string[] args = ["--profile", path, "--iterations", "7", "--print-profile", "--output", output];

        Assert.Equal(0, Run(args));

        Assert.Equal(CliOptions.Of(new SimfellCommand().Parse(args, SimfellCommand.ParserConfiguration)).Read(Character()).Format(), File.ReadAllText(output));
    }

    [Fact]
    public void A_Missing_Or_Unreadable_Profile_Exits_With_1_Before_The_First_Sim()
    {
        string good = Write("good.simc", Character());
        string bad = Write("bad.simc", Character() + "iterations=many\n");
        string nobody = Write("nobody.simc", "nobody=\"x\"\nactions=frost_bolt\n");
        string output = Path.Combine(_folder, "report.txt");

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
        string character = new SimcProfile(BuildEditor.NewBuild("Rime"), "").Format();
        string path = Write("character.simc", character);
        string output = Path.Combine(_folder, "printed.simc");

        Assert.Equal(0, Run("--profile", path, "--iterations", "2", "--print-profile", "--output", output));

        Assert.Equal(SimcProfile.Parse($"{character}\n{DefaultActionLists.Read("Rime", DefaultActionLists.DefaultName)}").ActionList,
            SimProfile.Parse(File.ReadAllText(output)).Profile.ActionList);
    }

    [Theory]
    [InlineData("--profile a.simc --profile b.simc --print-profile")]
    [InlineData("--profile a.simc --profile b.simc --import-fight f.raw.json --player 66")]
    [InlineData("--profile a.simc --format xml")]
    [InlineData("--iterations 5")]
    [InlineData("--profile a.simc --bogus 1")]
    [InlineData("--profile a.simc --iterations abc")]
    [InlineData("--profile a.simc --iterations")]
    [InlineData("--profile a.simc --import-fight f.raw.json")]
    [InlineData("--profile a.simc b.simc")]
    [InlineData("--version")]
    [InlineData("--profile a.simc --version")]
    [InlineData("[suggest]")]
    [InlineData("[diagram]")]
    [InlineData("[suggest] --profile a.simc")]
    [InlineData("[diagram] --profile a.simc")]
    public void A_Usage_Error_Exits_With_2(string commandLine) => Assert.Equal(2, Run(commandLine.Split(' ')));

    [Fact]
    public void No_Argument_Is_A_Usage_Error_And_Exits_With_2() => Assert.Equal(2, Run());

    [Fact]
    public void A_Directive_Token_Before_A_Profile_Exits_With_2_And_Runs_No_Sim()
    {
        string path = Write("rime.simc", Character());
        string output = Path.Combine(_folder, "result.txt");

        Assert.Equal(2, Run("[suggest]", "--profile", path, "--iterations", "2", "--threads", "1", "--output", output));
        Assert.Equal(2, Run("[diagram]", "--profile", path, "--iterations", "2", "--threads", "1", "--output", output));
        Assert.False(File.Exists(output));
    }

    [Fact]
    public void A_Profile_Path_Starting_With_An_At_Sign_Is_A_File_Of_That_Name() => Assert.Equal(1, Run("--profile", "@missing.simc"));

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("--iterations abc --help")]
    [InlineData("[suggest] --help")]
    public void Help_Exits_With_0(string commandLine) => Assert.Equal(0, Run(commandLine.Split(' ')));

    [Fact]
    public void A_Missing_Fight_Exits_With_1_And_A_Player_Outside_The_Fight_With_2()
    {
        string profile = Write("xavian.simc", new SimcProfile(BuildEditor.NewBuild("Xavian"), "actions=auto_attack\n").Format());
        string fight = Write("fight.raw.json",
            """{"fight":{"id":7,"friendlyPlayers":[1]},"master_data":{"actors":[{"id":1,"name":"a","type":"Player","subType":"Xavian"}]},"events":[]}""");
        string output = Path.Combine(_folder, "printed.simc");

        Assert.Equal(1, Run("--profile", profile, "--import-fight", Path.Combine(_folder, "missing.raw.json"), "--player", "1", "--print-profile", "--output", output));
        Assert.Equal(2, Run("--profile", profile, "--import-fight", fight, "--player", "nobody", "--print-profile", "--output", output));
        Assert.Equal(2, Run("--profile", profile, "--import-fight", fight, "--player", "9", "--print-profile", "--output", output));
        Assert.Equal(1, Run("--profile", profile, "--import-fight", fight, "--player", "1", "--print-profile", "--output", output));
        Assert.False(File.Exists(output));
    }
}
