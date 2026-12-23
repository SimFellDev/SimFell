using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using FellowshipSim.ReportContracts;

namespace FellowshipSim.ReportsService;

public sealed class ReportsFunction(FellowshipLogsUsers users, ReportLibrary library, Action<string> log)
{
    private const string ListRoute = "GET /me/reports";

    private const string SaveRoute = "PUT /reports/{id}";

    private const string EditRoute = "PATCH /reports/{id}";

    private const string DeleteRoute = "DELETE /reports/{id}";

    private const string Failure = "The report service failed. Try again.";

    private const string ContentTypeHeader = "content-type";

    private const string CacheControlHeader = "cache-control";

    public async Task<Stream> HandleAsync(Stream input)
    {
        var request = (await JsonSerializer.DeserializeAsync(input, ServiceJson.Default.ApiRequest))!;
        var response = await AnswerAsync(request);
        return new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(response, ServiceJson.Default.ApiResponse));
    }

    public async Task<ApiResponse> AnswerAsync(ApiRequest request)
    {
        long? userId = null;
        try
        {
            if (request.RouteKey is not (ListRoute or SaveRoute or EditRoute or DeleteRoute)) throw new RequestException(HttpStatusCode.NotFound, "Not found.");
            if (request.RouteKey != ListRoute && !OnlineReportId.IsValid(request.Id))
            {
                throw new RequestException(HttpStatusCode.BadRequest, "A report ID is 32 lowercase hex characters.");
            }
            var user = await users.UserOfAsync(request.Authorization);
            userId = user;
            var response = await RouteAsync(request, user);
            Log(new RequestLog(request.RouteKey, userId, request.Id, response.StatusCode));
            return response;
        }
        catch (RequestException exception)
        {
            Log(new RequestLog(request.RouteKey, userId, request.Id, (int)exception.Status, exception.Message));
            return Reply(exception.Status, new ErrorAnswer(exception.Message), ServiceJson.Default.ErrorAnswer);
        }
        catch (Exception exception)
        {
            Log(new RequestLog(request.RouteKey, userId, request.Id, (int)HttpStatusCode.InternalServerError, $"{exception.GetType().Name}: {exception.Message}"));
            return Reply(HttpStatusCode.InternalServerError, new ErrorAnswer(Failure), ServiceJson.Default.ErrorAnswer);
        }
    }

    private async Task<ApiResponse> RouteAsync(ApiRequest request, long userId)
    {
        if (request.RouteKey == ListRoute) return Reply(HttpStatusCode.OK, await library.ListAsync(userId), ServiceJson.Default.OnlineReportListJsonElement);
        var id = request.Id!;
        if (request.RouteKey == EditRoute) return Reply(HttpStatusCode.OK, await library.EditAsync(userId, id, EditOf(request)), ServiceJson.Default.OnlineReportJsonElement);
        if (request.RouteKey == SaveRoute) await library.SaveAsync(userId, id, UploadedReport.Read(request.ReadBody()));
        else await library.DeleteAsync(userId, id);
        return Reply(HttpStatusCode.OK, new IdAnswer(id), ServiceJson.Default.IdAnswer);
    }

    private static OnlineReportEdit EditOf(ApiRequest request)
    {
        OnlineReportEdit? edit;
        try
        {
            edit = JsonSerializer.Deserialize(request.ReadBody(), ServiceJson.Default.OnlineReportEdit);
        }
        catch (JsonException)
        {
            edit = null;
        }
        if (edit is null or { Title: null, Favorite: null } || (edit.Title != null && !UploadedReport.IsTitle(edit.Title)))
        {
            throw new RequestException(HttpStatusCode.BadRequest, "Send a title, a favorite or both.");
        }
        return edit;
    }

    private void Log(RequestLog line) => log(JsonSerializer.Serialize(line, ServiceJson.Default.RequestLog));

    private static ApiResponse Reply<TBody>(HttpStatusCode status, TBody body, JsonTypeInfo<TBody> type) => new((int)status, new Dictionary<string, string>
    {
        [ContentTypeHeader] = "application/json",
        [CacheControlHeader] = "no-store",
    }, JsonSerializer.Serialize(body, type));
}
