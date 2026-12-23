using System.Text;
using System.Text.Json;
using FellowshipSim.ReportsService;

namespace FellowshipSim.Tests.ReportsService;

public sealed class SwitchFunctionTests
{
    private const string BudgetTopic = "arn:budget";
    private const string FloodTopic = "arn:flood";

    private readonly MemoryServiceSwitches _switches = new();
    private readonly SwitchFunction _function;

    public SwitchFunctionTests() => _function = new SwitchFunction(_switches, BudgetTopic, FloodTopic, _ => { });

    private async Task<string> Send(string json)
    {
        using var output = await _function.HandleAsync(new MemoryStream(Encoding.UTF8.GetBytes(json)));
        using var answer = JsonDocument.Parse(output);
        return answer.RootElement.GetProperty("state").GetString()!;
    }

    private Task<string> Notify(string topic) => Send($$$"""{"Records":[{"EventSource":"aws:sns","Sns":{"TopicArn":"{{{topic}}}","Message":"text"}}]}""");

    private Task<string> Act(string action) => Send($$"""{"action":"{{action}}"}""");

    [Fact]
    public async Task The_Budget_Switches_Saving_And_Viewing_Off_Until_The_New_Month()
    {
        Assert.Equal("off for the budget", await Notify(BudgetTopic));
        Assert.False(_switches.ApiOpen);
        Assert.False(_switches.DistributionOpen);
        Assert.Equal("off for the budget", await Act("open-after-flood"));
        Assert.False(_switches.ApiOpen);
        Assert.Equal("open", await Act("resume-all"));
        Assert.True(_switches.ApiOpen);
        Assert.True(_switches.DistributionOpen);
    }

    [Fact]
    public async Task A_Flood_Closes_The_API_Until_Its_Alarm_Clears()
    {
        Assert.Equal("closed for the flood", await Notify(FloodTopic));
        Assert.False(_switches.ApiOpen);
        Assert.True(_switches.DistributionOpen);
        _switches.Flooded = true;
        Assert.Equal("closed for the flood", await Act("open-after-flood"));
        Assert.False(_switches.ApiOpen);
        _switches.Flooded = false;
        Assert.Equal("open", await Act("open-after-flood"));
        Assert.True(_switches.ApiOpen);
    }

    [Fact]
    public async Task A_Failed_Part_Is_An_Error_And_The_Other_Part_Still_Switches_Off()
    {
        _switches.ApiFails = true;
        await Assert.ThrowsAsync<IOException>(() => Notify(BudgetTopic));
        Assert.False(_switches.DistributionOpen);
    }

    [Fact]
    public async Task An_Event_With_No_Known_Action_Is_An_Error()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Send("{}"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Notify("arn:other"));
    }
}
