using FellowshipSim.ReportsService;

namespace FellowshipSim.Tests.ReportsService;

internal sealed class MemoryServiceSwitches : IServiceSwitches
{
    public bool ApiOpen { get; private set; } = true;

    public bool DistributionOpen { get; private set; } = true;

    public bool Flooded { get; set; }

    public bool ApiFails { get; set; }

    public async Task SetApiAsync(bool open)
    {
        await Task.Yield();
        if (ApiFails) throw new IOException("API Gateway failed");
        ApiOpen = open;
    }

    public Task SetDistributionAsync(bool open)
    {
        DistributionOpen = open;
        return Task.CompletedTask;
    }

    public Task<bool> IsDistributionOpenAsync() => Task.FromResult(DistributionOpen);

    public Task<bool> IsFloodedAsync() => Task.FromResult(Flooded);
}
