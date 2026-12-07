using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class SimProfileReportTests
{
    private static readonly JsonSerializerOptions Web = JsonSerializerOptions.Web;

    [Fact]
    public void A_Report_Reads_Back_From_Its_Json()
    {
        var report = SimProfileReportFixture.Report;
        Assert.NotEmpty(report.Rows);

        string json = JsonSerializer.Serialize(report, Web);

        var read = JsonSerializer.Deserialize<SimProfileReport>(json, Web)!;
        Assert.Equal(json, JsonSerializer.Serialize(read, Web));
        Assert.Equal(report.Patch, read.Patch);
        Assert.Equal(report.CreatedAt, read.CreatedAt);
        Assert.Equal(report.Rows, read.Rows);
    }

    [Fact]
    public void A_Rows_Role_Is_Its_Name_In_The_Json()
    {
        var report = SimProfileReportFixture.Report;

        using var json = JsonDocument.Parse(JsonSerializer.Serialize(report, Web));

        Assert.Equal(report.Rows.Select(r => r.Role.ToString()), json.RootElement.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("role").GetString()));
    }

    [Fact]
    public void A_Rows_Label_Is_Its_Hero_And_Has_Its_Profile_Name_When_Another_Row_Has_The_Hero()
    {
        var fixture = SimProfileReportFixture.Report;
        var first = fixture.Rows.First(r => r.Role == Role.Dps);
        var second = first with { ProfileName = "hr_second" };
        var report = fixture with { Rows = [.. fixture.Rows, second] };

        Assert.All(fixture.Rows, r => Assert.False(fixture.SharesHero(r)));
        Assert.All(fixture.Rows, r => Assert.Equal(r.Hero, fixture.LabelOf(r)));
        Assert.True(report.SharesHero(first));
        Assert.Equal($"{first.Hero} ({first.ProfileName})", report.LabelOf(first));
        Assert.Equal($"{first.Hero} (hr_second)", report.LabelOf(second));
        Assert.All(fixture.Rows.Where(r => r.Hero != first.Hero), r => Assert.Equal(r.Hero, report.LabelOf(r)));
    }
}
