using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Engine;
using FellowshipSim.Logs;
using FellowshipSim.ReportContracts;
using FellowshipSim.UI.Services;
using Microsoft.Extensions.DependencyInjection;

namespace FellowshipSim.Tests.Services;

public sealed class SavedReportsTests : IDisposable
{
    private const string Api = "https://api.example";
    private const string Reports = "https://reports.example/reports/";
    private const string Id = "0123456789abcdef0123456789abcdef";

    private readonly string _data = Path.Combine(Path.GetTempPath(), $"simfell-reports-{Guid.NewGuid():N}");
    private readonly Service _service = new();

    public SavedReportsTests() => Directory.CreateDirectory(_data);

    public void Dispose() => Directory.Delete(_data, recursive: true);

    private SavedReports Client(bool signedIn = true, SavedReportsOptions? options = null)
    {
        var library = new ReplayLibrary(_data);
        if (signedIn)
        {
            var token = new LogsUserToken("token", null, DateTime.UtcNow.AddDays(1));
            File.WriteAllText(Path.Combine(_data, DataFolderNames.SignInFile), JsonSerializer.Serialize(token, JsonSerializerOptions.Web));
        }
        var services = new ServiceCollection();
        services.AddHttpClient(SavedReports.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _service);
        var provider = services.BuildServiceProvider();
        var http = provider.GetRequiredService<IHttpClientFactory>();
        return new SavedReports(options ?? new SavedReportsOptions(Api, Reports, "1.2.3"), new LogsSignIn(library, http, provider), http)
        {
            RetryDelays = [TimeSpan.Zero, TimeSpan.Zero],
        };
    }

    private static SimResult Result(double dps) => new(dps, dps, dps, 0, new Dictionary<string, double> { ["Bite"] = dps }, 100, 60);

    private static SavedSim Sim(IReadOnlyList<SimRun>? runs = null, string title = "Rime sim") =>
        new(Id, title, "Rime", "Main", "rime=\"Main\"", 1, runs?[0].Result ?? Result(100), new DateTime(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc), runs);

    private static SimRun Run(string label, double dps) => new(label, "", "Rime", "Default", "default", "rime=\"Main\"", Result(dps));

    [Fact]
    public async Task A_Saved_Sim_Is_Gzipped_And_Opens_From_Its_Report()
    {
        var reports = Client();
        await reports.SaveAsync(Sim());

        Assert.Equal(ReportSaveState.Saved, reports.SaveOf(Id));
        var request = Assert.Single(_service.Requests);
        Assert.Equal(HttpMethod.Put, request.Method);
        Assert.Equal($"{Api}/reports/{Id}", request.Address);
        Assert.Equal("Bearer token", request.Authorization);
        Assert.Equal("application/gzip", request.ContentType);
        var json = JsonNode.Parse(Unzip(request.Body))!;
        Assert.Equal(1, json["schema"]!.GetValue<int>());
        Assert.Equal("1.2.3", json["engineVersion"]!.GetValue<string>());
        Assert.Equal("Rime sim", json["summary"]!["title"]!.GetValue<string>());

        _service.Reply = _ => Json(Unzip(request.Body));
        var opened = await reports.GetAsync(Id);
        Assert.Equal(100, opened!.Result.MeanDps);
        Assert.Equal("rime=\"Main\"", opened.Profile);
        Assert.Equal($"{Reports}{Id}.json", _service.Requests[^1].Address);
        Assert.Null(_service.Requests[^1].Authorization);
    }

    [Fact]
    public async Task A_Comparison_Has_Its_First_Result_Once_And_Opens_With_It()
    {
        var reports = Client();
        await reports.SaveAsync(Sim([Run("First", 100), Run("Second", 200)]));
        var json = Unzip(_service.Requests[0].Body);
        Assert.Null(JsonNode.Parse(json)!["sim"]!["result"]);

        _service.Reply = _ => Json(json);
        var opened = await reports.GetAsync(Id);
        Assert.Equal(100, opened!.Result.MeanDps);
        Assert.Equal([100, 200], opened.Runs!.Select(run => run.Result.MeanDps));
    }

    [Fact]
    public async Task A_Long_Title_Is_Cut_To_The_Services_Limit()
    {
        await Client().SaveAsync(Sim(title: new string('x', 400)));
        Assert.Equal(300, JsonNode.Parse(Unzip(_service.Requests[0].Body))!["summary"]!["title"]!.GetValue<string>().Length);
    }

    [Fact]
    public async Task A_Failed_Answer_Is_Tried_Again()
    {
        var reports = Client();
        _service.Reply = count => count < 3 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : Json("{}");
        await reports.SaveAsync(Sim());
        Assert.Equal(3, _service.Requests.Count);
        Assert.Equal(ReportSaveState.Saved, reports.SaveOf(Id));
    }

    [Fact]
    public async Task A_Service_That_Never_Answers_Is_A_Failed_Save()
    {
        var reports = Client();
        _service.Reply = _ => throw new HttpRequestException("no route");
        await reports.SaveAsync(Sim());
        Assert.Equal(3, _service.Requests.Count);
        Assert.Equal(ReportSaveState.Failed, reports.SaveOf(Id));
    }

    [Fact]
    public async Task A_Refused_Report_Is_Sent_Once()
    {
        var reports = Client();
        _service.Reply = _ => Json("{\"error\":\"Another report has this ID.\"}", HttpStatusCode.Conflict);
        await reports.SaveAsync(Sim());
        Assert.Single(_service.Requests);
        Assert.Equal(ReportSaveState.Failed, reports.SaveOf(Id));
    }

    [Fact]
    public async Task A_Refused_Token_Is_Sent_Once()
    {
        var reports = Client();
        _service.Reply = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);
        await reports.SaveAsync(Sim());
        Assert.Single(_service.Requests);
        Assert.Equal(ReportSaveState.Failed, reports.SaveOf(Id));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task A_Missing_Report_Is_Null(HttpStatusCode status)
    {
        _service.Reply = _ => new HttpResponseMessage(status);
        var reports = Client(signedIn: false);
        Assert.Null(await reports.GetAsync(Id));
        Assert.False(await reports.HasAsync(Id));
    }

    [Fact]
    public async Task A_Reports_Place_Is_Asked_Once_When_Online_And_Unknown_In_An_Outage()
    {
        var reports = Client(signedIn: false);
        _service.Reply = _ => new HttpResponseMessage(HttpStatusCode.BadGateway);
        Assert.Null(await reports.HasAsync(Id));
        _service.Reply = _ => Json("");
        Assert.True(await reports.HasAsync(Id));
        Assert.True(await reports.HasAsync(Id));
        Assert.Equal(2, _service.Requests.Count);
        Assert.All(_service.Requests, request => Assert.Equal(HttpMethod.Head, request.Method));
    }

    [Fact]
    public async Task An_Unreadable_Report_And_An_Outage_Are_Problems()
    {
        var reports = Client(signedIn: false);
        _service.Reply = _ => Json("{\"schema\":2}");
        await Assert.ThrowsAsync<SavedReportException>(() => reports.GetAsync(Id));
        _service.Reply = _ => new HttpResponseMessage(HttpStatusCode.BadGateway);
        await Assert.ThrowsAsync<SavedReportException>(() => reports.GetAsync(Id));
    }

    [Theory]
    [InlineData("../users/7/index")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF")]
    [InlineData("abc")]
    public async Task An_Id_Of_Another_Form_Sends_No_Request(string id)
    {
        Assert.Null(await Client().GetAsync(id));
        Assert.Empty(_service.Requests);
    }

    [Fact]
    public async Task The_List_Edit_And_Delete_Are_The_Signed_In_Users()
    {
        var reports = Client();
        _service.Reply = _ => Json($$$"""
            {"reports":[{"id":"{{{Id}}}","savedAt":"2026-12-23T00:00:00Z","favorite":true,"title":"Renamed",
            "summary":{"id":"{{{Id}}}","title":"Rime sim","hero":"Rime","meanDps":100,"createdAt":"2026-12-23T00:00:00Z"}}]}
            """);
        var summary = Assert.Single(await reports.ListAsync()).ToSummary();
        Assert.Equal("Renamed", summary.Title);
        Assert.True(summary.Favorite);
        Assert.Equal(100, summary.MeanDps);

        await reports.EditAsync(Id, new SavedReportEdit(Favorite: false));
        Assert.Equal(HttpMethod.Patch, _service.Requests[^1].Method);
        Assert.Equal("{\"favorite\":false}", Encoding.UTF8.GetString(_service.Requests[^1].Body));
        await reports.DeleteAsync(Id);
        Assert.Equal(HttpMethod.Delete, _service.Requests[^1].Method);
        Assert.All(_service.Requests, request => Assert.Equal("Bearer token", request.Authorization));
    }

    [Fact]
    public void Sims_Are_Saved_Online_For_A_Signed_In_User_Of_An_App_With_The_Service()
    {
        Assert.False(Client(signedIn: false).SavesSims);
        Assert.True(Client().SavesSims);
        Assert.False(Client(options: new SavedReportsOptions()).SavesSims);
    }

    [Fact]
    public void The_List_Has_Each_Sim_Once_With_Its_Online_Title()
    {
        var local = SavedSimSummary.Of(Sim());
        var other = local with { Id = "other", CreatedAt = local.CreatedAt.AddDays(1) };
        var report = new SavedReport<SavedSimSummary>(Id, local.CreatedAt, true, "Online", local);
        var list = SavedSimList.Of([local, other], [report]);
        Assert.Equal(["other", Id], list.Select(sim => sim.Id));
        Assert.Equal("Online", list[1].Title);
        Assert.True(list[1].Favorite);
    }

    private static HttpResponseMessage Json(string json, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    private static string Unzip(byte[] bytes)
    {
        using var reader = new StreamReader(new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress));
        return reader.ReadToEnd();
    }

    private sealed record SentRequest(HttpMethod Method, string Address, string? Authorization, string? ContentType, byte[] Body);

    private sealed class Service : HttpMessageHandler
    {
        public List<SentRequest> Requests { get; } = [];

        public Func<int, HttpResponseMessage> Reply { get; set; } = _ => Json("{}");

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(new SentRequest(request.Method, request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(),
                request.Content?.Headers.ContentType?.MediaType, request.Content == null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken)));
            return Reply(Requests.Count);
        }
    }
}
