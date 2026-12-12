using System.Net;
using System.Text;
using System.Text.Json;
using FellowshipSim.Logs;

namespace FellowshipSim.Tests;

public class FellowshipLogsDownloadTests
{
    private readonly record struct QueryFilter(string? DataType, string? FilterExpression);

    private readonly record struct EventsQuery(string? DataType, string? HostilityType, int SourceId, string? FilterExpression);

    private readonly record struct EventRow(int Timestamp, string? Type, int SourceId);

    private const string Meta = """
        { "data": { "reportData": { "report": { "startTime": 1000,
          "fights": [ { "id": 6, "startTime": 100, "endTime": 200, "name": "Wraithtide Vault", "friendlyPlayers": [1], "enemyNPCs": [], "dungeonPulls": [] } ],
          "masterData": { "actors": [], "abilities": [] } } } } }
        """;

    private const string NoEvents = """{ "data": { "reportData": { "report": { "events": null } } } }""";
    private const string NoReport = """{ "data": { "reportData": { "report": null } } }""";
    private const string Events = """
        { "data": { "reportData": { "report": { "events": { "data": [ { "timestamp": 100, "type": "dungeonstart" }, { "timestamp": 150, "type": "death" } ], "nextPageTimestamp": null } } } } }
        """;

    private static string Page(string events) => """{"data":{"reportData":{"report":{"events":{"data":""" + events + ""","nextPageTimestamp":null}}}}}""";

    private static bool PlayerStream(JsonElement variables) => variables.GetProperty("sourceID").GetInt32() != 0;

    private sealed class FellowshipLogs(Func<JsonElement, string> events) : HttpMessageHandler
    {
        public readonly List<JsonElement> EventsQueries = [];

        public FellowshipLogs(params string[] eventsAnswers) : this(InTurn(eventsAnswers)) { }

        private static Func<JsonElement, string> InTurn(string[] answers)
        {
            var queue = new Queue<string>(answers);
            return _ => queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        }

        public string Answer = Meta;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string body;
            var content = request.Content == null ? "" : await request.Content.ReadAsStringAsync(ct);
            if (request.RequestUri!.ToString() == FellowshipLogsClient.TokenUrl) body = """{ "access_token": "token", "expires_in": 3600 }""";
            else if (content.Contains("events("))
            {
                var variables = JsonDocument.Parse(content).RootElement.GetProperty("variables").Clone();
                EventsQueries.Add(variables);
                body = events(variables);
            }
            else body = Answer;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    [Fact]
    public async Task A_Page_Without_Events_Is_A_FellowshipLogs_Error()
    {
        foreach (var answer in new[] { NoEvents, NoReport })
        {
            var logs = new FellowshipLogs(answer, Events);
            var client = new FellowshipLogsClient(new HttpClient(logs), "id", "secret");

            var exception = await Assert.ThrowsAsync<FellowshipLogsException>(() => client.DownloadFightAsync("rf7qpV3tATCx86hN", 6, 1, new MemoryStream()));
            Assert.Equal("FellowshipLogs returned no events for fight 6 of report 'rf7qpV3tATCx86hN' from 0s.", exception.Message);
            Assert.Single(logs.EventsQueries);
        }
    }

    [Fact]
    public async Task A_Download_Merges_The_Players_Events_With_The_Fights_Other_Events_In_Time_Order()
    {
        var logs = new FellowshipLogs(v => PlayerStream(v)
            ? Page("""[{"timestamp":120,"type":"cast","sourceID":1},{"timestamp":160,"type":"damage","sourceID":9,"targetID":1}]""")
            : new QueryFilter(v.GetProperty("dataType").GetString(), v.GetProperty("filterExpression").GetString()) switch
            {
                ("Debuffs", _) => Page("""[{"timestamp":110,"type":"applydebuff","sourceID":2,"targetID":9},{"timestamp":120,"type":"applydebuff","sourceID":2,"targetID":9},{"timestamp":130,"type":"applydebuff","sourceID":1,"targetID":9}]"""),
                ("Deaths", _) => Page("""[{"timestamp":150,"type":"death","sourceID":2,"targetID":9}]"""),
                ("All", "type = \"dungeonstart\" or type = \"combatantinfo\"") => Page("""[{"timestamp":100,"type":"dungeonstart"}]"""),
                _ => Page("[]"),
            });
        var raw = new MemoryStream();
        await new FellowshipLogsClient(new HttpClient(logs), "id", "secret").DownloadFightAsync("rf7qpV3tATCx86hN", 6, 1, raw);

        Assert.Equal(
            [new EventsQuery("Debuffs", "Enemies", 0, ""), new EventsQuery("Buffs", "Enemies", 0, ""), new EventsQuery("Deaths", "Enemies", 0, ""), new EventsQuery("Casts", "Enemies", 0, ""),
             new EventsQuery("All", "Friendlies", 0, "type = \"dungeonstart\" or type = \"combatantinfo\""),
             new EventsQuery("All", "Friendlies", 1, "")],
            logs.EventsQueries.Select(v => new EventsQuery(v.GetProperty("dataType").GetString(), v.GetProperty("hostilityType").GetString(),
                v.GetProperty("sourceID").GetInt32(), v.GetProperty("filterExpression").GetString())));
        var fight = JsonDocument.Parse(raw.ToArray()).RootElement;
        Assert.Equal("rf7qpV3tATCx86hN", fight.GetProperty("report_code").GetString());
        Assert.Equal(1000, fight.GetProperty("report_start_time").GetInt32());
        Assert.Equal(6, fight.GetProperty("fight").GetProperty("id").GetInt32());
        Assert.Equal(JsonValueKind.Array, fight.GetProperty("master_data").GetProperty("actors").ValueKind);
        Assert.Equal(JsonValueKind.Null, fight.GetProperty("character").ValueKind);
        Assert.Equal(
            [new EventRow(100, "dungeonstart", 0), new EventRow(110, "applydebuff", 2), new EventRow(120, "cast", 1), new EventRow(120, "applydebuff", 2), new EventRow(150, "death", 2), new EventRow(160, "damage", 9)],
            fight.GetProperty("events").EnumerateArray().Select(e => new EventRow(e.GetProperty("timestamp").GetInt32(), e.GetProperty("type").GetString(),
                e.TryGetProperty("sourceID", out var sourceElement) ? sourceElement.GetInt32() : 0)));
    }

    [Fact]
    public async Task A_Dungeon_Fight_Without_Its_Deaths_Table_Is_A_FellowshipLogs_Error()
    {
        var client = new FellowshipLogsClient(new HttpClient(new FellowshipLogs(Events)), "id", "secret");

        var exception = await Assert.ThrowsAsync<FellowshipLogsException>(() => client.GetDungeonFightAsync("rf7qpV3tATCx86hN", 6));
        Assert.Equal("FellowshipLogs returned no enemy deaths for fight 6 of report 'rf7qpV3tATCx86hN'.", exception.Message);
    }

    private const string DungeonFight = """
        { "data": { "reportData": { "report": { "startTime": 1000, "masterData": { "logVersion": 4 },
          "fights": [ { "id": 6, "startTime": 100, "endTime": 900, "name": "Cithrel's Fall", "difficultyLevel": 50,
                        "gameZone": { "id": 7, "name": "Cithrel's Fall" }, "enemyNPCs": [ { "id": 5, "gameID": 164 } ] } ],
          "table": { "data": { "entries": [ { "id": 5, "instance": 1, "guid": 164, "name": "Icewyrm Sentinel", "timestamp": 800 } ] } },
          "playerDetails": { "data": { "playerDetails": {
            "dps": [ { "id": 2, "name": "sbt", "type": "Mara" } ], "tanks": [ { "id": 3, "name": "Arck", "type": "Xavian" } ] } } } } } } }
        """;

    private const string TankDamageDone = """
        { "data": { "reportData": { "report": { "events": { "data": [
          { "timestamp": 300, "type": "damage", "sourceID": 3, "targetID": 5, "targetInstance": 1, "targetResources": { "x": 10, "y": 20 } },
          { "timestamp": 500, "type": "damage", "sourceID": 3, "targetID": 5, "targetInstance": 1, "targetResources": { "x": 90, "y": 90 } } ],
          "nextPageTimestamp": null } } } } }
        """;

    private const string TankDamageTaken = """
        { "data": { "reportData": { "report": { "events": { "data": [
          { "timestamp": 200, "type": "damage", "sourceID": 5, "sourceInstance": 1, "targetID": 3, "sourceResources": { "x": -7, "y": -8 } },
          { "timestamp": 250, "type": "damage", "sourceID": 4, "targetID": 3, "sourceResources": { "x": 1, "y": 1 } } ],
          "nextPageTimestamp": null } } } } }
        """;

    private const string DungeonStart = """
        { "data": { "reportData": { "report": { "events": { "data": [
          { "timestamp": 100, "type": "dungeonstart", "affixes": [4, 6, 24, 25, 22], "gameMode": 5 } ],
          "nextPageTimestamp": null } } } } }
        """;

    [Fact]
    public async Task A_Dungeon_Fight_Has_Its_Tanks_First_And_Last_Contact_With_Each_Enemy()
    {
        var logs = new FellowshipLogs(TankDamageDone, TankDamageTaken, DungeonStart) { Answer = DungeonFight };
        var fight = await new FellowshipLogsClient(new HttpClient(logs), "id", "secret").GetDungeonFightAsync("T2qLPpmMkrAtJ9B1", 6);

        Assert.Equal(3, logs.EventsQueries.Count);
        Assert.Equal("type = \"dungeonstart\"", logs.EventsQueries[2].GetProperty("filterExpression").GetString());
        Assert.Equal([4, 6, 24, 25, 22], fight["affixes"]!.AsArray().Select(a => a!.GetValue<int>()));
        Assert.Equal(5, fight["fight"]!["gameMode"]!.GetValue<int>());
        Assert.Equal(3, fight["contact_player"]!["id"]!.GetValue<int>());
        var contact = Assert.Single(fight["enemy_contacts"]!.AsArray())!;
        Assert.Equal(5, contact["id"]!.GetValue<int>());
        Assert.Equal(1, contact["instance"]!.GetValue<int>());
        Assert.Equal(200.0, contact["first"]!.GetValue<double>());
        Assert.Equal(-7.0, contact["x"]!.GetValue<double>());
        Assert.Equal(-8.0, contact["y"]!.GetValue<double>());
        Assert.Equal(500.0, contact["last"]!.GetValue<double>());
        Assert.Equal(800, Assert.Single(fight["enemy_deaths"]!.AsArray())!["timestamp"]!.GetValue<double>());
    }

    [Fact]
    public async Task A_Page_Formatted_For_Reading_Downloads_Compact()
    {
        const string formatted = "{ \"data\": { \"reportData\": { \"report\": { \"events\": {\n  \"data\": [\n    {\n      \"timestamp\": 100,\n      \"type\": \"dungeonstart\"\n    }\n  ],\n  \"nextPageTimestamp\": null } } } } }";
        var raw = new MemoryStream();
        await new FellowshipLogsClient(new HttpClient(new FellowshipLogs(v => PlayerStream(v) ? formatted : Page("[]"))), "id", "secret")
            .DownloadFightAsync("rf7qpV3tATCx86hN", 6, 1, raw);

        Assert.EndsWith("\"events\":[{\"timestamp\":100,\"type\":\"dungeonstart\"}]}", Encoding.UTF8.GetString(raw.ToArray()));
    }

    [Fact]
    public async Task A_Compact_Page_Downloads_As_FellowshipLogs_Has_It()
    {
        const string events = """[{"timestamp":100,"type":"dungeonstart","name":"Cithrel's Fall"},null,{"timestamp":150,"type":"death"}]""";
        var raw = new MemoryStream();
        await new FellowshipLogsClient(new HttpClient(new FellowshipLogs(v => Page(PlayerStream(v) ? events : "[]"))), "id", "secret")
            .DownloadFightAsync("rf7qpV3tATCx86hN", 6, 1, raw);

        Assert.EndsWith($"\"events\":{events}}}", Encoding.UTF8.GetString(raw.ToArray()));
    }

    [Theory]
    [InlineData("""{ "errors": [ { "message": "Too many points" } ], "data": null }""", "FellowshipLogs API error: [{\"message\":\"Too many points\"}]")]
    [InlineData("""{ "data": null }""", "FellowshipLogs API response has no data.")]
    [InlineData("null", "FellowshipLogs API returned an empty response.")]
    public async Task An_Answer_With_Errors_Or_No_Data_Is_A_FellowshipLogs_Error(string answer, string message)
    {
        var client = new FellowshipLogsClient(new HttpClient(new FellowshipLogs(answer)), "id", "secret");

        var download = await Assert.ThrowsAsync<FellowshipLogsException>(() => client.DownloadFightAsync("rf7qpV3tATCx86hN", 6, 1, new MemoryStream()));
        var query = await Assert.ThrowsAsync<FellowshipLogsException>(() => client.QueryAsync("events(", null));
        Assert.Equal(message, download.Message);
        Assert.Equal(message, query.Message);
    }
}
