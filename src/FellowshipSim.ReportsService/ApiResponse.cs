namespace FellowshipSim.ReportsService;

public sealed record ApiResponse(int StatusCode, Dictionary<string, string> Headers, string Body);
