namespace FellowshipSim.ReportContracts;

public sealed record OnlineReport<TSummary>(string Id, DateTime SavedAt, bool Favorite, string Title, TSummary Summary);
