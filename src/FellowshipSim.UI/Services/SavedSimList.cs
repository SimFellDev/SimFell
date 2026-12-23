using FellowshipSim.ReportContracts;

namespace FellowshipSim.UI.Services;

public static class SavedSimList
{
    public static IReadOnlyList<SavedSimSummary> Of(IReadOnlyList<SavedSimSummary> browser, IReadOnlyList<SavedReport<SavedSimSummary>> reports)
    {
        var ids = reports.Select(report => report.Id).ToHashSet();
        return reports.Select(report => report.ToSummary())
            .Concat(browser.Where(sim => !ids.Contains(sim.Id)))
            .OrderByDescending(sim => sim.CreatedAt)
            .ToList();
    }
}
