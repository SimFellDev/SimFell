using System.Net;

namespace FellowshipSim.Tests.ReportsService;

internal sealed class UserApi : HttpMessageHandler
{
    public Dictionary<string, long> Users { get; } = [];

    public HttpStatusCode? Status { get; set; }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var known = Users.TryGetValue(request.Headers.Authorization!.Parameter!, out var user);
        var status = Status ?? (known ? HttpStatusCode.OK : HttpStatusCode.Unauthorized);
        var body = $"{{\"data\":{{\"userData\":{{\"currentUser\":{{\"id\":{user}}}}}}}}}";
        return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
    }
}
