using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FellowshipSim.Logs;

namespace FellowshipSim.Tests;

internal sealed class FellowshipLogsFromFight(byte[] fight, int pageSize = 10000) : HttpMessageHandler
{
    private readonly JsonDocument _fight = JsonDocument.Parse(fight);

    private readonly record struct DataSelection(string DataType, string Hostility);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var root = _fight.RootElement;
        string body;
        if (request.RequestUri!.ToString() == FellowshipLogsClient.TokenUrl) body = """{ "access_token": "token", "expires_in": 3600 }""";
        else
        {
            using var query = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
            if (query.RootElement.GetProperty("query").GetString()!.Contains("events("))
            {
                var variables = query.RootElement.GetProperty("variables");
                var from = variables.GetProperty("startTime").GetDouble();
                var events = root.GetProperty("events").EnumerateArray().Where(Selects(root, variables)).ToList();
                var first = events.FindIndex(e => e.GetProperty("timestamp").GetDouble() >= from);
                if (first < 0) first = events.Count;
                var page = events.Skip(first).Take(pageSize).Select(e => e.GetRawText());
                var next = first + pageSize < events.Count ? events[first + pageSize].GetProperty("timestamp").GetRawText() : "null";
                body = """{"data":{"reportData":{"report":{"events":{"data":[""" + string.Join(",", page) + """],"nextPageTimestamp":""" + next + "}}}}}";
            }
            else
            {
                body = """{"data":{"reportData":{"report":{"startTime":""" + root.GetProperty("report_start_time").GetRawText() + ""","fights":[""" +
                       root.GetProperty("fight").GetRawText() + """],"masterData":""" + root.GetProperty("master_data").GetRawText() +
                       (root.TryGetProperty("playerDetails", out var details) ? ""","playerDetails":""" + details.GetRawText() : "") + "}}}}";
            }
        }
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private static Func<JsonElement, bool> Selects(JsonElement root, JsonElement variables)
    {
        var enemies = root.GetProperty("master_data").GetProperty("actors").EnumerateArray()
            .Where(a => a.GetProperty("type").GetString() == "NPC").Select(a => a.GetProperty("id").GetInt32()).ToHashSet();
        var attacks = root.GetProperty("master_data").GetProperty("abilities").EnumerateArray()
            .Where(a => a.GetProperty("name").GetString() == "Attack").Select(a => a.GetProperty("gameID").GetInt64()).ToHashSet();
        var source = variables.TryGetProperty("sourceID", out var sourceElement) ? sourceElement.GetInt32() : 0;
        var dataType = variables.TryGetProperty("dataType", out var dataTypeElement) ? dataTypeElement.GetString()! : "All";
        var hostility = variables.TryGetProperty("hostilityType", out var hostilityElement) ? hostilityElement.GetString()! : "Friendlies";
        var filter = variables.TryGetProperty("filterExpression", out var filterElement) ? filterElement.GetString()! : "";
        var types = Regex.Matches(filter, "type = \"([^\"]+)\"").Select(m => m.Groups[1].Value).ToHashSet();
        string[] buffs = ["applybuff", "applybuffstack", "removebuff", "removebuffstack", "refreshbuff"];
        string[] debuffs = ["applydebuff", "applydebuffstack", "removedebuff", "removedebuffstack", "refreshdebuff"];
        return e =>
        {
            var type = e.GetProperty("type").GetString()!;
            var from = Actor(e, "sourceID");
            var to = Actor(e, "targetID");
            var onEnemy = to is { } toId && enemies.Contains(toId);
            if (source != 0) return from == source || to == source;
            if (types.Count > 0) return types.Contains(type);
            return new DataSelection(dataType, hostility) switch
            {
                ("Debuffs", "Enemies") => debuffs.Contains(type) && onEnemy,
                ("Buffs", "Enemies") => buffs.Contains(type) && onEnemy,
                ("Deaths", "Enemies") => type == "death" && onEnemy,
                ("Casts", "Enemies") => type is "cast" or "begincast" && from is { } fromId && enemies.Contains(fromId)
                    && !(e.TryGetProperty("abilityGameID", out var abilityElement) && attacks.Contains(abilityElement.GetInt64())),
                _ => true,
            };
        };
    }

    private static int? Actor(JsonElement eventElement, string name) =>
        eventElement.TryGetProperty(name, out var id) && id.ValueKind == JsonValueKind.Number ? id.GetInt32() : null;
}
