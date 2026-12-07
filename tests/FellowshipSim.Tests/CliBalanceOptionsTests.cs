using FellowshipSim.Cli;
using FellowshipSim.Engine.Balance;

namespace FellowshipSim.Tests;

public class CliBalanceOptionsTests
{
    [Fact]
    public void No_Options_Have_The_Defaults()
    {
        var options = BalanceOptions.Parse([])!;

        Assert.Equal(new BalanceSettings(1000), options.Settings);
        Assert.Empty(options.Replacements);
        Assert.Equal(BalanceFormat.Text, options.Format);
        Assert.Null(options.OutputPath);
    }

    [Fact]
    public void Every_Option_Sets_Its_Setting()
    {
        var options = BalanceOptions.Parse(["--iterations", "200", "--target-error=1.5", "--seed", "-7", "--threads", "2", "--format", "html", "--output", "out/balance.html"])!;

        Assert.Equal(new BalanceSettings(200, 1.5, -7, 2), options.Settings);
        Assert.Equal(BalanceFormat.Html, options.Format);
        Assert.Equal("out/balance.html", options.OutputPath);
    }

    [Theory]
    [InlineData("text", BalanceFormat.Text)]
    [InlineData("json", BalanceFormat.Json)]
    [InlineData("html", BalanceFormat.Html)]
    public void Format_Names_Its_Format(string value, BalanceFormat expected) =>
        Assert.Equal(expected, BalanceOptions.Parse(["--format", value])!.Format);

    [Theory]
    [InlineData("-h")]
    [InlineData("--help")]
    public void Help_Has_No_Options(string help) => Assert.Null(BalanceOptions.Parse(["--iterations", "5", help]));

    [Fact]
    public void Usage_Names_Every_Option()
    {
        foreach (string option in new[] { "--iterations", "--target-error", "--seed", "--threads", "--profile", "--format", "--output", "--help" })
            Assert.Contains(option, BalanceOptions.Usage);
        Assert.Contains("simfell balance", CliOptions.Usage);
    }

    [Theory]
    [InlineData("--iterations", "0")]
    [InlineData("--iterations", "many")]
    [InlineData("--target-error", "-1")]
    [InlineData("--target-error", "x")]
    [InlineData("--seed", "1.5")]
    [InlineData("--threads", "0")]
    [InlineData("--format", "xml")]
    public void A_Bad_Value_Is_A_Usage_Error(string option, string value) =>
        Assert.Throws<CliUsageException>(() => BalanceOptions.Parse([option, value]));

    [Theory]
    [InlineData("--iterations")]
    [InlineData("--output")]
    public void An_Option_Without_A_Value_Is_A_Usage_Error(string option) =>
        Assert.Throws<CliUsageException>(() => BalanceOptions.Parse([option]));

    [Fact]
    public void An_Unknown_Option_Or_A_Bare_Argument_Is_A_Usage_Error()
    {
        Assert.Throws<CliUsageException>(() => BalanceOptions.Parse(["--duration", "90"]));
        Assert.Throws<CliUsageException>(() => BalanceOptions.Parse(["rime"]));
    }

    [Fact]
    public void Profile_Is_A_Replacement_Named_After_Its_File()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}-mine.simc");
        File.WriteAllText(path, "actions=frost_bolt\n");
        try
        {
            var options = BalanceOptions.Parse(["--profile", $"rime={path}"])!;

            var entry = Assert.Single(options.Replacements);
            Assert.Equal(("Rime", Path.GetFileNameWithoutExtension(path), "actions=frost_bolt\n"), (entry.Hero, entry.ProfileName, entry.ProfileText));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Profile_Of_An_Unknown_Hero_Is_A_Usage_Error()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.simc");
        File.WriteAllText(path, "actions=frost_bolt\n");
        try
        {
            var e = Assert.Throws<CliUsageException>(() => BalanceOptions.Parse(["--profile", $"Nobody={path}"]));

            Assert.Contains("Nobody", e.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Profile_Of_A_Missing_File_Is_A_Usage_Error()
    {
        string path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.simc");

        var e = Assert.Throws<CliUsageException>(() => BalanceOptions.Parse(["--profile", $"Rime={path}"]));

        Assert.Contains(path, e.Message);
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("=file.simc")]
    [InlineData("Rime=")]
    public void Profile_Without_A_Hero_And_A_File_Is_A_Usage_Error(string value) =>
        Assert.Throws<CliUsageException>(() => BalanceOptions.Parse(["--profile", value]));

    [Fact]
    public void The_Text_Table_Has_A_Row_For_Each_Hero_With_The_Highest_Dps_First()
    {
        var report = BalanceFixture.Report;

        string[] lines = BalanceTextTable.Format(report).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(report.Rows.Count + 1, lines.Length);
        Assert.Equal(["Hero", "Role", "DPS", "HPS", "DTPS"], lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(report.Rows.OrderByDescending(r => r.Dps).Select(r => r.Hero), lines.Skip(1).Select(l => l.Split(' ')[0]));
        Assert.All(lines, l => Assert.Equal(lines[0].Length, l.Length));
    }

    [Fact]
    public void The_Text_Table_Has_A_Dash_For_A_Missing_Hps_Or_Dtps()
    {
        var report = BalanceFixture.Report;
        var damage = report.Rows.First(r => r.Hps == null && r.Dtps == null);

        string line = BalanceTextTable.Format(report).Split(Environment.NewLine).Single(l => l.StartsWith(damage.Hero + " ", StringComparison.Ordinal));

        Assert.Equal([BalanceTextTable.Empty, BalanceTextTable.Empty], line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^2..]);
    }

    [Fact]
    public void Json_Is_The_Indented_Report_And_Html_Is_The_Page()
    {
        var report = BalanceFixture.Report;

        string json = BalanceCommand.Format(report, BalanceFormat.Json);

        Assert.Contains(Environment.NewLine + "  ", json);
        Assert.Equal(report.Rows.Select(r => r.Hero), System.Text.Json.JsonSerializer.Deserialize<BalanceReport>(json, System.Text.Json.JsonSerializerOptions.Web)!.Rows.Select(r => r.Hero));
        Assert.Equal(BalanceReportWriter.Write(report), BalanceCommand.Format(report, BalanceFormat.Html));
    }
}
