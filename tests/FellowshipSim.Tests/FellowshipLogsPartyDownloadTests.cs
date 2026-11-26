using System.Text;
using System.Text.Json;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// A fight's party download (<see cref="FellowshipLogsReports.DownloadFightAsync(FellowshipLogsClient, string, int, Stream, IProgress{string}?, CancellationToken)"/>):
/// its events query, its fight and its pages, over <see cref="FellowshipLogsFromFight"/> answering from a whole-fight file.
/// No test calls a network address.
/// </summary>
public class FellowshipLogsPartyDownloadTests(ITestOutputHelper output)
{
    // A whole-fight file of five events, three at the time 200, with a fight as the party download's query returns it.
    private const string Fight = """
        {"report_code":"rf7qpV3tATCx86hN","report_start_time":1000,
         "fight":{"id":6,"startTime":100,"endTime":400,"name":"Cithrel's Fall","difficultyLevel":50,"gameZone":{"id":7,"name":"Cithrel's Fall"},
                  "friendlyPlayers":[1,2],"enemyNPCs":[],"dungeonPulls":[{"id":1,"name":"Cithrel","startTime":150,"endTime":390,"enemyNPCs":[]}]},
         "master_data":{"actors":[{"id":1,"gameID":1000000,"name":"Arck","type":"Player","subType":"Xavian","petOwner":null}],"abilities":[]},
         "playerDetails":{"data":{"playerDetails":{"tanks":[{"id":1,"name":"Arck","type":"Xavian"}],"healers":[],"dps":[]}}},
         "character":null,
         "events":[{"timestamp":100,"type":"dungeonstart"},{"timestamp":200,"type":"damage","sourceID":9,"targetID":1,"amount":5},
                   {"timestamp":200,"type":"heal","sourceID":2,"targetID":1,"amount":4,"overheal":1},{"timestamp":200,"type":"damage","sourceID":9,"targetID":1,"amount":6},
                   {"timestamp":300,"type":"death","targetID":9}]}
        """;

    // The requests of the client, in turn, then forwarded.
    private sealed class Recorded(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        public readonly List<JsonElement> Queries = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Content?.Headers.ContentType?.MediaType == "application/json")
            {
                using var body = JsonDocument.Parse(await request.Content.ReadAsStringAsync(ct));
                if (body.RootElement.TryGetProperty("variables", out var variables)) Queries.Add(variables.Clone());
            }
            return await base.SendAsync(request, ct);
        }
    }

    private static async Task<(JsonElement Download, Recorded Logs)> Download(string wholeFight, int pageSize)
    {
        var logs = new Recorded(new FellowshipLogsFromFight(Encoding.UTF8.GetBytes(wholeFight), pageSize));
        var stream = new MemoryStream();
        await new FellowshipLogsClient(new HttpClient(logs), "id", "secret").DownloadFightAsync("rf7qpV3tATCx86hN", 6, stream);
        return (JsonDocument.Parse(stream.ToArray()).RootElement, logs);
    }

    [Fact]
    public async Task A_Party_Download_Asks_For_Every_Event_Of_The_Fight_With_No_Source()
    {
        var (_, logs) = await Download(Fight, pageSize: 10000);

        var events = Assert.Single(logs.Queries, q => q.TryGetProperty("dataType", out _));
        Assert.Equal(("All", "Friendlies", 0, "", 100.0, 400.0), (events.GetProperty("dataType").GetString(), events.GetProperty("hostilityType").GetString(),
            events.GetProperty("sourceID").GetInt32(), events.GetProperty("filterExpression").GetString(), events.GetProperty("startTime").GetDouble(),
            events.GetProperty("endTime").GetDouble()));
    }

    [Fact]
    public async Task A_Party_Download_Has_The_Fights_Difficulty_Zone_Pulls_And_Player_Details()
    {
        var (download, _) = await Download(Fight, pageSize: 10000);
        var expected = JsonDocument.Parse(Fight).RootElement;

        foreach (string name in new[] { "report_code", "report_start_time", "fight", "master_data", "playerDetails", "character" })
        {
            Assert.Equal(JsonSerializer.Serialize(expected.GetProperty(name)), JsonSerializer.Serialize(download.GetProperty(name)));
        }
        Assert.Equal(50, download.GetProperty("fight").GetProperty("difficultyLevel").GetInt32());
        Assert.Equal(7, download.GetProperty("fight").GetProperty("gameZone").GetProperty("id").GetInt32());
        Assert.Single(download.GetProperty("fight").GetProperty("dungeonPulls").EnumerateArray());
    }

    [Theory]
    [InlineData(10000)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task A_Pages_Events_Repeated_At_The_Next_Pages_Start_Are_Downloaded_Once(int pageSize)
    {
        var (download, logs) = await Download(Fight, pageSize);

        Assert.Equal(JsonSerializer.Serialize(JsonDocument.Parse(Fight).RootElement.GetProperty("events")), JsonSerializer.Serialize(download.GetProperty("events")));
        output.WriteLine($"{logs.Queries.Count(q => q.TryGetProperty("dataType", out _))} events queries at {pageSize} events a page.");
    }

    [Fact]
    public async Task A_Party_Download_Equals_The_Whole_Fight_File_It_Reads_Event_For_Event()
    {
        // The smallest whole-fight file, at a page size that cuts it between events of one time many times over.
        string? path = WholeFightFiles.All().OrderBy(p => new FileInfo(p).Length).FirstOrDefault();
        if (path == null)
        {
            output.WriteLine("No whole-fight files in data/fights.");
            return;
        }
        byte[] file = await File.ReadAllBytesAsync(path);
        foreach (int pageSize in new[] { 777, 10000 })
        {
            var again = new MemoryStream();
            await new FellowshipLogsClient(new HttpClient(new FellowshipLogsFromFight(file, pageSize)), "id", "secret")
                .DownloadFightAsync("report", 1, again);

            using var expected = JsonDocument.Parse(file);
            using var actual = JsonDocument.Parse(again.ToArray());
            var expectedEvents = expected.RootElement.GetProperty("events").EnumerateArray().Select(e => e.GetRawText()).ToList();
            var actualEvents = actual.RootElement.GetProperty("events").EnumerateArray().Select(e => e.GetRawText()).ToList();
            Assert.Equal(expectedEvents.Count, actualEvents.Count);
            Assert.True(expectedEvents.SequenceEqual(actualEvents), $"{Path.GetFileName(path)} at {pageSize} events a page differs.");
            Assert.Equal(expected.RootElement.GetProperty("fight").GetRawText(), actual.RootElement.GetProperty("fight").GetRawText());
            Assert.Equal(expected.RootElement.GetProperty("master_data").GetRawText(), actual.RootElement.GetProperty("master_data").GetRawText());
            output.WriteLine($"{Path.GetFileName(path)}: {actualEvents.Count:N0} events equal at {pageSize} events a page.");
        }
    }

    [Fact]
    public async Task A_Party_Download_Is_A_Fight_Of_Its_Own_In_The_Replay_Library()
    {
        string data = Path.Combine(Path.GetTempPath(), "simfell-party-" + Guid.NewGuid().ToString("N"));
        try
        {
            var library = new ReplayLibrary(data);
            var client = new FellowshipLogsClient(new HttpClient(new FellowshipLogsFromFight(Encoding.UTF8.GetBytes(Fight))), "id", "secret");

            string path = await library.GetPartyFightFileAsync(client, "rf7qpV3tATCx86hN", 6);

            Assert.Equal("rf7qpV3tATCx86hN_fight6.raw.json", Path.GetFileName(path));
            Assert.True(library.HasPartyFight("rf7qpV3tATCx86hN", 6));
            Assert.Empty(library.ListDownloadedFights());
            Assert.Equal(path, await library.GetPartyFightFileAsync(null, "rf7qpV3tATCx86hN", 6));
        }
        finally
        {
            Directory.Delete(data, recursive: true);
        }
    }
}
