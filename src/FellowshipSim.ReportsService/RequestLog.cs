namespace FellowshipSim.ReportsService;

public sealed record RequestLog(string? Route, long? UserId, string? Id, int Status, string? Error = null);
