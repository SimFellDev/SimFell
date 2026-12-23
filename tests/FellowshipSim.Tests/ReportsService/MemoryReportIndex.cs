using System.Text.Json;
using FellowshipSim.ReportContracts;
using FellowshipSim.ReportsService;

namespace FellowshipSim.Tests.ReportsService;

internal sealed class MemoryReportIndex : IReportIndex
{
    public sealed record RowKey(long UserId, string Id);

    public Dictionary<RowKey, OnlineReport<JsonElement>> Rows { get; } = [];

    public Dictionary<RowKey, DateTimeOffset> Expiries { get; } = [];

    public Task<IReadOnlyList<OnlineReport<JsonElement>>> ListAsync(long userId) =>
        Task.FromResult<IReadOnlyList<OnlineReport<JsonElement>>>([.. Rows.Where(row => row.Key.UserId == userId).Select(row => row.Value)]);

    public Task<bool> AddAsync(long userId, OnlineReport<JsonElement> report, DateTimeOffset expires)
    {
        var key = new RowKey(userId, report.Id);
        if (!Rows.TryAdd(key, report)) return Task.FromResult(false);
        Expiries[key] = expires;
        return Task.FromResult(true);
    }

    public Task<OnlineReport<JsonElement>?> EditAsync(long userId, string id, OnlineReportEdit edit)
    {
        var key = new RowKey(userId, id);
        if (!Rows.TryGetValue(key, out var report)) return Task.FromResult<OnlineReport<JsonElement>?>(null);
        return Task.FromResult<OnlineReport<JsonElement>?>(Rows[key] = report with { Title = edit.Title ?? report.Title, Favorite = edit.Favorite ?? report.Favorite });
    }

    public Task RemoveAsync(long userId, string id)
    {
        Rows.Remove(new RowKey(userId, id));
        return Task.CompletedTask;
    }
}
