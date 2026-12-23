using System.Text;

namespace FellowshipSim.ReportsService;

public sealed record ApiRequest(string? RouteKey, Dictionary<string, string>? Headers, Dictionary<string, string>? PathParameters, string? Body, bool IsBase64Encoded)
{
    private const string AuthorizationHeader = "authorization";

    private const string IdParameter = "id";

    public string? Authorization => Headers?.GetValueOrDefault(AuthorizationHeader);

    public string? Id => PathParameters?.GetValueOrDefault(IdParameter);

    public byte[] ReadBody() => Body is not { } body ? [] : IsBase64Encoded ? Convert.FromBase64String(body) : Encoding.UTF8.GetBytes(body);
}
