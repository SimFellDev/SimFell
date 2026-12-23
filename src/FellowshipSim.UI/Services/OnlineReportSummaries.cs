using FellowshipSim.ReportContracts;

namespace FellowshipSim.UI.Services;

public static class OnlineReportSummaries
{
    public static SavedSimSummary ToSummary(this OnlineReport<SavedSimSummary> report) =>
        report.Summary with { Id = report.Id, Title = report.Title, Favorite = report.Favorite };
}
