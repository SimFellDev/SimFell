using FellowshipSim.ReportContracts;

namespace FellowshipSim.UI.Services;

public static class SavedReportSummaries
{
    public static SavedSimSummary ToSummary(this SavedReport<SavedSimSummary> report) =>
        report.Summary with { Id = report.Id, Title = report.Title, Favorite = report.Favorite };
}
