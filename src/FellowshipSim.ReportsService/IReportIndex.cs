using System.Text.Json;
using FellowshipSim.ReportContracts;

namespace FellowshipSim.ReportsService;

public interface IReportIndex
{
    Task<IReadOnlyList<SavedReport<JsonElement>>> ListAsync(long userId);

    Task<bool> AddAsync(long userId, SavedReport<JsonElement> report, DateTimeOffset expires);

    Task<SavedReport<JsonElement>?> EditAsync(long userId, string id, SavedReportEdit edit);

    Task RemoveAsync(long userId, string id);
}
