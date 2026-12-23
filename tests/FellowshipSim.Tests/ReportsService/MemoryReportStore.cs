using FellowshipSim.ReportsService;

namespace FellowshipSim.Tests.ReportsService;

internal sealed class MemoryReportStore : IReportStore
{
    public Dictionary<string, byte[]> Reports { get; } = [];

    public bool Fails { get; set; }

    public Task<bool> CreateAsync(string id, byte[] gzip) => Fails ? throw new IOException("S3 failed") : Task.FromResult(Reports.TryAdd(id, gzip));

    public Task DeleteAsync(string id)
    {
        Reports.Remove(id);
        return Task.CompletedTask;
    }
}
