using FellowshipSim.ReportContracts;

namespace FellowshipSim.UI.Services;

public static class SavedSimList
{
    public static IReadOnlyList<SavedSimSummary> Of(IReadOnlyList<SavedSimSummary> browser, IReadOnlyList<OnlineReport<SavedSimSummary>> online)
    {
        var ids = online.Select(report => report.Id).ToHashSet();
        return online.Select(report => report.ToSummary())
            .Concat(browser.Where(sim => !ids.Contains(sim.Id)))
            .OrderByDescending(sim => sim.CreatedAt)
            .ToList();
    }
}
