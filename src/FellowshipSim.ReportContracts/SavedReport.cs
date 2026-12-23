namespace FellowshipSim.ReportContracts;

public sealed record SavedReport<TSummary>(string Id, DateTime SavedAt, bool Favorite, string Title, TSummary Summary);
