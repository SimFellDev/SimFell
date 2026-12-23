using System.Text.Json;

namespace FellowshipSim.ReportsService;

public sealed class SwitchFunction(IServiceSwitches switches, string budgetTopic, string floodTopic, Action<string> log)
{
    public const string StopAll = "stop-all";

    public const string StopSaving = "stop-saving";

    public const string OpenAfterFlood = "open-after-flood";

    public const string ResumeAll = "resume-all";

    public const string Open = "open";

    public const string OffForBudget = "off for the budget";

    public const string ClosedForFlood = "closed for the flood";

    public async Task<Stream> HandleAsync(Stream input)
    {
        var request = (await JsonSerializer.DeserializeAsync(input, ServiceJson.Default.SwitchEvent))!;
        var answer = await SwitchAsync(request);
        return new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(answer, ServiceJson.Default.SwitchAnswer));
    }

    public async Task<SwitchAnswer> SwitchAsync(SwitchEvent request)
    {
        var action = request.Action ?? ActionOf(request.Topic);
        var state = action switch
        {
            StopAll => await SetAllAsync(false, OffForBudget),
            StopSaving => await StopSavingAsync(),
            OpenAfterFlood => await OpenAfterFloodAsync(),
            ResumeAll => await SetAllAsync(true, Open),
            _ => throw new InvalidOperationException("The event names no action."),
        };
        log(JsonSerializer.Serialize(new SwitchLog(action, state), ServiceJson.Default.SwitchLog));
        return new SwitchAnswer(state);
    }

    private string? ActionOf(string? topic) => topic == null ? null : topic == budgetTopic ? StopAll : topic == floodTopic ? StopSaving : null;

    private async Task<string> SetAllAsync(bool open, string state)
    {
        await Task.WhenAll(switches.SetApiAsync(open), switches.SetDistributionAsync(open));
        return state;
    }

    private async Task<string> StopSavingAsync()
    {
        await switches.SetApiAsync(false);
        return ClosedForFlood;
    }

    private async Task<string> OpenAfterFloodAsync()
    {
        if (!await switches.IsDistributionOpenAsync()) return OffForBudget;
        if (await switches.IsFloodedAsync()) return ClosedForFlood;
        await switches.SetApiAsync(true);
        return Open;
    }
}
