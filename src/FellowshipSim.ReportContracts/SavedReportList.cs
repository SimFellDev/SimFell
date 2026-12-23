namespace FellowshipSim.ReportContracts;

public sealed record SavedReportList<TSummary>(IReadOnlyList<SavedReport<TSummary>> Reports);
