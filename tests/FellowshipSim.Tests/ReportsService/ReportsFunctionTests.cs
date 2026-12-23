using System.Buffers.Text;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using FellowshipSim.Engine;
using FellowshipSim.ReportContracts;
using FellowshipSim.ReportsService;
using FellowshipSim.UI.Services;

namespace FellowshipSim.Tests.ReportsService;

public sealed class ReportsFunctionTests
{
    private sealed record ReportSummary(string Title, double MeanDps);

    private sealed record ReportSim(string Profile);

    private sealed record ReportBody(int Schema, string EngineVersion, ReportSummary Summary, ReportSim Sim);

    private const string Client = "simfell-client";

    private readonly MemoryReportIndex _index = new();
    private readonly MemoryReportStore _store = new();
    private readonly UserApi _users = new();
    private readonly SetClock _clock = new();
    private readonly List<string> _logs = [];
    private readonly ReportsFunction _function;

    public ReportsFunctionTests() => _function = new ReportsFunction(new FellowshipLogsUsers(new HttpClient(_users), new Uri("https://logs.example/user"), Client),
        new ReportLibrary(_index, _store, new UserLimits(3, 2), _clock), _logs.Add);

    private string TokenOf(long user, string audience = $"\"{Client}\"")
    {
        var token = $"header.{Base64Url.EncodeToString(Encoding.UTF8.GetBytes($$"""{"aud":{{audience}}}"""))}.signature{user}";
        _users.Users[token] = user;
        return token;
    }

    private static string IdOf(int number) => number.ToString("x32");

    private static byte[] Gzip(byte[] bytes)
    {
        using var stream = new MemoryStream();
        using (var gzip = new GZipStream(stream, CompressionLevel.Fastest)) gzip.Write(bytes);
        return stream.ToArray();
    }

    private static byte[] Report(string title = "Rime sim") =>
        Gzip(JsonSerializer.SerializeToUtf8Bytes(new ReportBody(1, "1.0.0", new ReportSummary(title, 100), new ReportSim("rime")), JsonSerializerOptions.Web));

    private Task<ApiResponse> Call(string route, string? token, string? id = null, byte[]? body = null) => _function.AnswerAsync(new ApiRequest(route,
        token == null ? null : new Dictionary<string, string> { ["authorization"] = $"Bearer {token}" },
        id == null ? null : new Dictionary<string, string> { ["id"] = id }, body == null ? null : Convert.ToBase64String(body), true));

    private async Task<int> Save(string? token, int number, byte[]? body = null)
    {
        _clock.Now += TimeSpan.FromMinutes(1);
        return (await Call("PUT /reports/{id}", token, IdOf(number), body ?? Report())).StatusCode;
    }

    private async Task<IReadOnlyList<SavedReport<SavedSimSummary>>> List(string token) =>
        JsonSerializer.Deserialize<SavedReportList<SavedSimSummary>>((await Call("GET /me/reports", token)).Body, JsonSerializerOptions.Web)!.Reports;

    private async Task<int> Edit(string token, int number, string json) => (await Call("PATCH /reports/{id}", token, IdOf(number), Encoding.UTF8.GetBytes(json))).StatusCode;

    private async Task<int> Delete(string token, int number) => (await Call("DELETE /reports/{id}", token, IdOf(number))).StatusCode;

    [Fact]
    public async Task The_Apps_Report_Is_Stored_As_Sent_And_Listed_With_Its_Summary()
    {
        var token = TokenOf(7);
        var result = new SimResult(100, 100, 100, 0, new Dictionary<string, double> { ["Bite"] = 100 }, 100, 60);
        var sim = new SavedSim(IdOf(1), "Rime sim", "Rime", "Main", "rime=\"Main\"", 1, result, _clock.Now.UtcDateTime);
        var gzip = SavedReportFile.Of(sim, "1.2.3").ToGzip();

        Assert.Equal(200, await Save(token, 1, gzip));
        Assert.Equal(gzip, _store.Reports[IdOf(1)]);
        var entry = Assert.Single(await List(token));
        Assert.Equal(_clock.Now.UtcDateTime, entry.SavedAt);
        Assert.Equal(SavedSimSummary.Of(sim), entry.ToSummary());
    }

    [Fact]
    public async Task A_Request_Needs_A_Token_FellowshipLogs_Accepts_Issued_To_SimFell()
    {
        Assert.Equal(401, await Save(null, 1));
        Assert.Equal(401, await Save("not-a-jwt", 1));
        Assert.Equal(401, await Save(TokenOf(7, "\"another-app\""), 1));
        Assert.Equal(401, await Save(TokenOf(7, "5"), 1));
        var refused = TokenOf(7);
        _users.Users.Clear();
        Assert.Equal(401, await Save(refused, 1));
        Assert.Empty(_store.Reports);
        Assert.Equal(200, await Save(TokenOf(7, $"[\"other\",\"{Client}\"]"), 1));
    }

    [Fact]
    public async Task A_FellowshipLogs_Outage_Is_A_503()
    {
        _users.Status = System.Net.HttpStatusCode.InternalServerError;
        Assert.Equal(503, await Save(TokenOf(7), 1));
        Assert.Empty(_store.Reports);
    }

    [Fact]
    public async Task A_Retry_Keeps_The_First_Report()
    {
        var token = TokenOf(7);
        await Save(token, 1, Report("First"));
        var first = _store.Reports[IdOf(1)];
        Assert.Equal(200, await Save(token, 1, Report("Second")));
        Assert.Same(first, _store.Reports[IdOf(1)]);
        Assert.Equal("First", Assert.Single(await List(token)).Title);
    }

    [Fact]
    public async Task A_Retry_After_A_Failed_Report_Write_Saves_The_Report()
    {
        var token = TokenOf(7);
        _store.Fails = true;
        Assert.Equal(500, await Save(token, 1));
        _store.Fails = false;
        Assert.Equal(200, await Save(token, 1));
        Assert.Contains(IdOf(1), _store.Reports);
    }

    [Fact]
    public async Task Another_Users_Report_Stays_Theirs()
    {
        var owner = TokenOf(7);
        var other = TokenOf(8);
        await Save(owner, 1);
        Assert.Equal(409, await Save(other, 1));
        Assert.Empty(await List(other));
        Assert.Equal(404, await Delete(other, 1));
        Assert.Equal(404, await Edit(other, 1, """{"title":"Mine"}"""));
        Assert.Contains(IdOf(1), _store.Reports);
    }

    [Fact]
    public async Task A_Save_Past_The_Limit_Deletes_The_Oldest_Report_And_Keeps_Favourites()
    {
        var token = TokenOf(7);
        await Save(token, 1);
        await Edit(token, 1, """{"favorite":true}""");
        foreach (var number in new[] { 2, 3, 4, 5 }) await Save(token, number);
        Assert.Equal([IdOf(5), IdOf(4), IdOf(3), IdOf(1)], (await List(token)).Select(report => report.Id));
        Assert.Contains(IdOf(1), _store.Reports);
        Assert.DoesNotContain(IdOf(2), _store.Reports);
    }

    [Fact]
    public async Task Favourites_Have_A_Limit()
    {
        var token = TokenOf(7);
        foreach (var number in new[] { 1, 2, 3 }) await Save(token, number);
        Assert.Equal(200, await Edit(token, 1, """{"favorite":true}"""));
        Assert.Equal(200, await Edit(token, 2, """{"favorite":true}"""));
        Assert.Equal(409, await Edit(token, 3, """{"favorite":true}"""));
    }

    [Fact]
    public async Task A_Report_Leaves_The_List_90_Days_After_Its_Save()
    {
        var token = TokenOf(7);
        await Save(token, 1);
        await Edit(token, 1, """{"favorite":true}""");
        var saved = _clock.Now;
        Assert.Equal(saved.AddDays(90), Assert.Single(_index.Expiries).Value);
        _clock.Now = saved.AddDays(89);
        Assert.Single(await List(token));
        _clock.Now = saved.AddDays(91);
        Assert.Empty(await List(token));
    }

    [Fact]
    public async Task An_Edit_Changes_The_List_Alone()
    {
        var token = TokenOf(7);
        await Save(token, 1);
        var saved = _store.Reports[IdOf(1)];
        Assert.Equal(200, await Edit(token, 1, """{"title":"Renamed"}"""));
        Assert.Equal("Renamed", Assert.Single(await List(token)).Title);
        Assert.Same(saved, _store.Reports[IdOf(1)]);
        foreach (var json in new[] { "", "[]", "{}", """{"title":""}""", """{"title":5}""", """{"favorite":"yes"}""" }) Assert.Equal(400, await Edit(token, 1, json));
    }

    [Fact]
    public async Task A_Delete_Removes_The_Report_And_Its_Row()
    {
        var token = TokenOf(7);
        await Save(token, 1);
        Assert.Equal(200, await Delete(token, 1));
        Assert.Empty(_store.Reports);
        Assert.Empty(_index.Rows);
    }

    [Fact]
    public async Task A_Malformed_ID_Or_Report_Is_A_400()
    {
        var token = TokenOf(7);
        foreach (var id in new[] { "../users/7/index", IdOf(10).ToUpperInvariant(), "abc" }) Assert.Equal(400, (await Call("PUT /reports/{id}", token, id, Report())).StatusCode);
        Assert.Equal(400, await Save(token, 1, "plain"u8.ToArray()));
        Assert.Equal(400, await Save(token, 1, []));
        Assert.Equal(400, await Save(token, 1, Gzip("""{"schema":1}"""u8.ToArray())));
        Assert.Equal(400, await Save(token, 1, Report(new string('x', 301))));
        Assert.Empty(_store.Reports);
        Assert.Empty(_index.Rows);
    }

    [Fact]
    public async Task A_Report_Over_The_Size_Limit_Is_A_413_Gzipped_Or_Unpacked()
    {
        var token = TokenOf(7);
        Assert.Equal(413, await Save(token, 1, new byte[4 * 1024 * 1024 + 1]));
        Assert.Equal(413, await Save(token, 1, Gzip(new byte[33 * 1024 * 1024])));
    }

    [Fact]
    public async Task No_Log_Line_Has_The_Token()
    {
        var token = TokenOf(7);
        await Save(token, 1);
        await List(token);
        _users.Status = System.Net.HttpStatusCode.InternalServerError;
        await Save(token, 2);
        Assert.Equal(3, _logs.Count);
        Assert.Contains("\"userId\":7", _logs[0]);
        Assert.All(_logs, line => Assert.DoesNotContain(token, line));
    }

    [Fact]
    public async Task An_API_Gateway_Event_Has_A_JSON_Response()
    {
        var token = TokenOf(7);
        var input = $$"""{"version":"2.0","routeKey":"GET /me/reports","headers":{"authorization":"Bearer {{token}}"},"requestContext":{"stage":"$default"},"isBase64Encoded":false}""";
        using var output = await _function.HandleAsync(new MemoryStream(Encoding.UTF8.GetBytes(input)));
        using var json = JsonDocument.Parse(output);
        Assert.Equal(200, json.RootElement.GetProperty("statusCode").GetInt32());
        Assert.Equal("""{"reports":[]}""", json.RootElement.GetProperty("body").GetString());
        Assert.Equal("no-store", json.RootElement.GetProperty("headers").GetProperty("cache-control").GetString());
    }
}
