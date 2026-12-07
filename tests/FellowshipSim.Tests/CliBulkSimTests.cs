using System.Text.Json;
using FellowshipSim.Cli;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.BulkSim;
using FellowshipSim.UI.Build;

namespace FellowshipSim.Tests;

public class CliBulkSimTests
{
    private static string Character() => new SimcProfile(BuildEditor.NewBuild("Rime"), "actions=frost_bolt\n").Format();

    [Fact]
    public void One_Profile_Is_The_Profile_Path_With_No_Output_Path()
    {
        var options = CliOptions.Parse(["--profile", "rime.simc"])!;

        Assert.Equal(["rime.simc"], options.ProfilePaths);
        Assert.Equal("rime.simc", options.ProfilePath);
        Assert.Equal(CliOutputFormat.Text, options.Format);
        Assert.Null(options.OutputPath);
    }

    [Fact]
    public void Several_Profiles_Are_The_Profile_Paths_In_The_Order_Given()
    {
        var options = CliOptions.Parse(["--profile", "b.simc", "--iterations", "200", "--profile=a.simc", "--threads", "2", "--profile", "b.simc"])!;

        Assert.Equal(["b.simc", "a.simc", "b.simc"], options.ProfilePaths);
        Assert.Equal(["iterations=200", "threads=2"], options.Lines);
    }

    [Theory]
    [InlineData("text", CliOutputFormat.Text)]
    [InlineData("json", CliOutputFormat.Json)]
    [InlineData("html", CliOutputFormat.Html)]
    public void Format_Names_The_Format_Of_Several_Profiles(string value, CliOutputFormat expected) =>
        Assert.Equal(expected, CliOptions.Parse(["--profile", "a.simc", "--profile", "b.simc", "--format", value])!.Format);

    [Theory]
    [InlineData("text", CliOutputFormat.Text)]
    [InlineData("json", CliOutputFormat.Json)]
    public void Format_Names_The_Format_Of_One_Profile(string value, CliOutputFormat expected) =>
        Assert.Equal(expected, CliOptions.Parse(["--profile", "a.simc", "--format", value])!.Format);

    [Theory]
    [InlineData("--profile a.simc")]
    [InlineData("--profile a.simc --profile b.simc")]
    public void Output_Names_The_Output_Path(string profiles) =>
        Assert.Equal("out/hr.txt", CliOptions.Parse([.. profiles.Split(' '), "--output", "out/hr.txt"])!.OutputPath);

    [Theory]
    [InlineData("--profile a.simc --format html")]
    [InlineData("--profile a.simc --profile b.simc --format xml")]
    [InlineData("--profile a.simc --output")]
    [InlineData("--profile a.simc --profile b.simc --print-profile")]
    [InlineData("--profile a.simc --profile b.simc --import-fight f.raw.json --player 66")]
    [InlineData("--profile a.simc --profile b.simc --player 66")]
    [InlineData("--profile a.simc --profile")]
    [InlineData("--profile a.simc b.simc")]
    public void Malformed_Command_Line_Is_A_Usage_Error(string commandLine) =>
        Assert.Throws<CliUsageException>(() => CliOptions.Parse(commandLine.Split(' ')));

    [Fact]
    public void Usage_Names_The_Options_Of_A_Bulk_Sim()
    {
        foreach (string option in new[] { "--profile", "--format <text|json|html>", "--output" }) Assert.Contains(option, CliOptions.Usage);
    }

    [Theory]
    [InlineData("")]
    [InlineData("--iterations 7")]
    [InlineData("--target-error 2")]
    [InlineData("--duration 90 --targets 3 --seed 5 --threads 2")]
    [InlineData("--dungeon Default --reactions off")]
    public void A_Profiles_Text_Parses_To_The_Sim_Profile_One_Profile_Reads(string commandLine)
    {
        string[] args = ["--profile", "rime.simc", .. commandLine.Split(' ', StringSplitOptions.RemoveEmptyEntries)];
        var options = CliOptions.Parse(args)!;

        string text = options.Text(Character());

        Assert.StartsWith(Character(), text);
        Assert.Equal(options.Read(Character()).Format(), SimProfile.Parse(text).Format());
        Assert.Equal(options.Read(Character()).Settings.Iterations, new BulkSimEntry(text).Sim().Settings.Iterations);
    }

    [Fact]
    public void A_Profiles_Text_Has_The_Profiles_Own_Settings_Without_Their_Options()
    {
        string profile = Character() + "iterations=750\nduration=200\n";
        var options = CliOptions.Parse(["--profile", "rime.simc", "--seed", "4"])!;

        Assert.Equal(profile + "\nseed=4", options.Text(profile));
    }

    [Fact]
    public void The_Text_Table_Has_A_Row_For_Each_Profile_With_The_Highest_Dps_First()
    {
        var report = BulkSimFixture.Report;

        string[] lines = BulkSimTextTable.Format(report).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(report.Rows.Count + 1, lines.Length);
        Assert.Equal(["Hero", "Role", "DPS", "HPS", "DTPS"], lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(report.Rows.OrderByDescending(r => r.Dps).Select(r => r.Hero), lines.Skip(1).Select(l => l.Split(' ')[0]));
        Assert.All(lines, l => Assert.Equal(lines[0].Length, l.Length));
    }

    [Fact]
    public void The_Text_Table_Has_A_Dash_For_A_Missing_Hps_Or_Dtps()
    {
        var report = BulkSimFixture.Report;
        var damage = report.Rows.First(r => r.Hps == null && r.Dtps == null);

        string line = BulkSimTextTable.Format(report).Split(Environment.NewLine).Single(l => l.StartsWith(damage.Hero + " ", StringComparison.Ordinal));

        Assert.Equal([BulkSimTextTable.Empty, BulkSimTextTable.Empty], line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^2..]);
    }

    [Fact]
    public void The_Text_Table_Names_The_Profile_Of_Each_Row_Sharing_A_Hero()
    {
        var fixture = BulkSimFixture.Report;
        var first = fixture.Rows.First(r => r.Role == Role.Dps);
        var second = first with { ProfileName = "hr_second", Dps = first.Dps + 1 };
        var report = fixture with { Rows = [.. fixture.Rows, second] };

        string[] lines = BulkSimTextTable.Format(report).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Single(lines, l => l.StartsWith($"{first.Hero} ({first.ProfileName}) ", StringComparison.Ordinal));
        Assert.Single(lines, l => l.StartsWith($"{first.Hero} (hr_second) ", StringComparison.Ordinal));
        Assert.All(fixture.Rows.Where(r => r.Hero != first.Hero), r => Assert.Single(lines, l => l.StartsWith(r.Hero + "  ", StringComparison.Ordinal)));
    }

    [Fact]
    public void Json_Is_The_Indented_Report_And_Html_Is_The_Page()
    {
        var report = BulkSimFixture.Report;

        string json = BulkSimCommand.Format(report, CliOutputFormat.Json);

        Assert.Contains(Environment.NewLine + "  ", json);
        Assert.Equal(report.Rows, JsonSerializer.Deserialize<BulkSimReport>(json, JsonSerializerOptions.Web)!.Rows);
        Assert.Equal(BulkSimReportWriter.Write(report), BulkSimCommand.Format(report, CliOutputFormat.Html));
        Assert.Equal(BulkSimTextTable.Format(report), BulkSimCommand.Format(report, CliOutputFormat.Text));
    }

    [Fact]
    public async Task A_Bulk_Sim_Writes_A_Row_For_Each_Profile_File_With_The_Numbers_Of_Its_Own_Sim()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"bulk-sim-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            var rows = BulkSimFixture.Report.Rows.GroupBy(r => r.Role).Select(g => g.First()).ToList();
            var paths = rows.Select(r => Path.Combine(folder, r.Hero + ".simc")).ToList();
            for (int i = 0; i < rows.Count; i++) File.WriteAllText(paths[i], rows[i].Profile);
            string output = Path.Combine(folder, "out", "report.json");
            var options = CliOptions.Parse([.. paths.SelectMany(p => new[] { "--profile", p }), "--iterations", "2", "--threads", "1", "--format", "json", "--output", output])!;

            int exit = await BulkSimCommand.RunAsync(options, CancellationToken.None);

            Assert.Equal(0, exit);
            var report = JsonSerializer.Deserialize<BulkSimReport>(File.ReadAllText(output), JsonSerializerOptions.Web)!;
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
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_Bulk_Sim_Of_A_Missing_Or_Unreadable_Profile_Exits_With_1()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"bulk-sim-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            string good = Path.Combine(folder, "good.simc"), bad = Path.Combine(folder, "bad.simc"), silent = Path.Combine(folder, "silent.simc");
            File.WriteAllText(good, Character());
            File.WriteAllText(bad, Character() + "iterations=many\n");
            File.WriteAllText(silent, new SimcProfile(BuildEditor.NewBuild("Rime"), "").Format());

            Assert.Equal(1, await BulkSimCommand.RunAsync(CliOptions.Parse(["--profile", good, "--profile", Path.Combine(folder, "missing.simc")])!, CancellationToken.None));
            Assert.Equal(1, await BulkSimCommand.RunAsync(CliOptions.Parse(["--profile", good, "--profile", bad])!, CancellationToken.None));
            Assert.Equal(1, await BulkSimCommand.RunAsync(CliOptions.Parse(["--profile", good, "--profile", silent])!, CancellationToken.None));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public async Task A_Cancelled_Bulk_Sim_Exits_With_130()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"bulk-sim-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        try
        {
            string path = Path.Combine(folder, "rime.simc");
            File.WriteAllText(path, Character());
            using var cancel = new CancellationTokenSource();
            await cancel.CancelAsync();

            Assert.Equal(130, await BulkSimCommand.RunAsync(CliOptions.Parse(["--profile", path, "--profile", path, "--iterations", "2"])!, cancel.Token));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
