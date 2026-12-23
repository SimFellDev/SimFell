using System.Text.Json;
using FellowshipSim.ReportContracts;

namespace FellowshipSim.ReportsService;

public interface IReportIndex
{
    Task<IReadOnlyList<OnlineReport<JsonElement>>> ListAsync(long userId);

    Task<bool> AddAsync(long userId, OnlineReport<JsonElement> report, DateTimeOffset expires);

    Task<OnlineReport<JsonElement>?> EditAsync(long userId, string id, OnlineReportEdit edit);

    Task RemoveAsync(long userId, string id);
}
