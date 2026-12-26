using System.Globalization;
using FellowshipSim.Cli;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class TextSummaryTests
{
    [Fact]
    public void A_Result_Has_A_Row_For_Each_Override_After_Its_Duration()
    {
        var result = new SimResult(100, 90, 110, 1, new Dictionary<string, double>(), 10, 300);
        AppliedOverride[] overrides =
        [
            new("override.ability.frost_bolt.coefficient", "Frost Bolt", "coefficient", 2.017, 2.2),
            new("override.ability.frost_bolt.cast_time", "Frost Bolt", "cast_time", 1.5, 1),
        ];

        var lines = TextSummary.Format(result with { Overrides = overrides }).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.StartsWith("Duration ", lines[5]);
        Assert.Equal(["Frost Bolt coefficient 2.2 (game 2.017)", "Frost Bolt cast time 1 (game 1.5)"], lines[6..].Select(l => l["Override".Length..].Trim()));
        Assert.All(lines[6..], l => Assert.StartsWith("Override ", l));
        Assert.DoesNotContain("Override", TextSummary.Format(result));
    }

    [Fact]
    public void The_Table_Has_A_Row_For_Each_Profile_With_The_Highest_Dps_First()
    {
        var report = SimProfileReportFixture.Report;

        var lines = TextSummary.Format(report).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(report.Rows.Count + 1, lines.Length);
        Assert.Equal(["Hero", "Role", "DPS", "HPS", "DTPS", "Mitigated", "EHRPS"], lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries));
        Assert.Equal(report.Rows.OrderByDescending(r => r.Dps).Select(r => r.Hero), lines.Skip(1).Select(l => l.Split(' ')[0]));
        Assert.All(lines, l => Assert.Equal(lines[0].Length, l.Length));
    }

    [Fact]
    public void The_Table_Has_A_Dash_For_A_Missing_Hps_Or_Dtps()
    {
        var report = SimProfileReportFixture.Report;
        var damage = report.Rows.First(r => r.Hps == null && r.Dtps == null);

        var line = TextSummary.Format(report).Split(Environment.NewLine).Single(l => l.StartsWith(damage.Hero + " ", StringComparison.Ordinal));

        Assert.Equal([TextSummary.Empty, TextSummary.Empty], line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^2..]);
    }

    [Fact]
    public void The_Table_Names_The_Profile_Of_Each_Row_Sharing_A_Hero()
    {
        var fixture = SimProfileReportFixture.Report;
        var first = fixture.Rows.First(r => r.Role == Role.Dps);
        var second = first with { ProfileName = "hr_second", Dps = first.Dps + 1 };
        var report = fixture with { Rows = [.. fixture.Rows, second] };

        var lines = TextSummary.Format(report).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Single(lines, l => l.StartsWith($"{first.Hero} ({first.ProfileName}) ", StringComparison.Ordinal));
        Assert.Single(lines, l => l.StartsWith($"{first.Hero} (hr_second) ", StringComparison.Ordinal));
        Assert.All(fixture.Rows.Where(r => r.Hero != first.Hero), r => Assert.Single(lines, l => l.StartsWith(r.Hero + "  ", StringComparison.Ordinal)));
    }

    [Fact]
    public void The_Table_Of_One_Row_Has_Its_Heading_And_The_Row()
    {
        var fixture = SimProfileReportFixture.Report;
        var tank = fixture.Rows.First(r => r.Role == Role.Tank);

        var lines = TextSummary.Format(fixture with { Rows = [tank] }).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(2, lines.Length);
        Assert.Equal([tank.Hero, "Tank", tank.Dps.ToString("N0", CultureInfo.InvariantCulture)], lines[1].Split(' ', StringSplitOptions.RemoveEmptyEntries)[..3]);
    }
}
