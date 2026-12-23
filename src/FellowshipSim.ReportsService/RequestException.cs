using System.Net;

namespace FellowshipSim.ReportsService;

public sealed class RequestException(HttpStatusCode status, string message) : Exception(message)
{
    public HttpStatusCode Status { get; } = status;
}
