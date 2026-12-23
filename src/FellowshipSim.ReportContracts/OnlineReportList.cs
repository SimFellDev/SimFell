namespace FellowshipSim.ReportContracts;

public sealed record OnlineReportList<TSummary>(IReadOnlyList<OnlineReport<TSummary>> Reports);
