using System.Text.Json;
using System.Text.Json.Nodes;

namespace FellowshipSim.Logs;

public sealed record ReportSummary(string Code, string Title, long StartTime, IReadOnlyList<FightSummary> Fights, int? LogVersion = null);

public sealed record FightSummary(int Id, string Name, bool Kill, double DurationSeconds, IReadOnlyList<ReportPlayer> Players);

public sealed record ReportPlayer(int Id, string Name, string Hero);

public static class FellowshipLogsReports
{
    private const string SummaryQuery = """
        query($code: String!) {
          reportData {
            report(code: $code) {
              title startTime
              fights { id name kill startTime endTime friendlyPlayers }
              masterData { logVersion actors(type: "Player") { id name subType } }
            }
          }
        }
        """;

    private const string FightMetaQuery = """
        query($code: String!, $fightIDs: [Int]!) {
          reportData {
            report(code: $code) {
              startTime
              fights(fightIDs: $fightIDs) {
                id startTime endTime name friendlyPlayers enemyNPCs { id gameID instanceCount }
                dungeonPulls { id name startTime endTime enemyNPCs { id gameID minimumInstanceID maximumInstanceID } }
              }
              masterData {
                actors { id gameID name type subType petOwner }
                abilities { gameID name type icon }
              }
            }
          }
        }
        """;

    private const string PartyFightMetaQuery = """
        query($code: String!, $fightIDs: [Int]!) {
          reportData {
            report(code: $code) {
              startTime
              fights(fightIDs: $fightIDs) {
                id startTime endTime name difficultyLevel gameZone { id name } friendlyPlayers enemyNPCs { id gameID instanceCount }
                dungeonPulls { id name startTime endTime enemyNPCs { id gameID minimumInstanceID maximumInstanceID } }
              }
              masterData {
                actors { id gameID name type subType petOwner }
                abilities { gameID name type icon }
              }
              playerDetails(fightIDs: $fightIDs)
            }
          }
        }
        """;

    private const string EventsQuery = """
        query($code: String!, $fightIDs: [Int]!, $startTime: Float!, $endTime: Float!, $sourceID: Int!, $dataType: EventDataType!,
              $hostilityType: HostilityType!, $filterExpression: String!) {
          reportData {
            report(code: $code) {
              events(fightIDs: $fightIDs, startTime: $startTime, endTime: $endTime, sourceID: $sourceID, dataType: $dataType,
                     hostilityType: $hostilityType, filterExpression: $filterExpression, limit: 10000, includeResources: true) {
                data nextPageTimestamp
              }
            }
          }
        }
        """;

    private static readonly EventStream[] FightStreams =
    [
        new(0, "Debuffs", "Enemies", ""),
        new(0, "Buffs", "Enemies", ""),
        new(0, "Deaths", "Enemies", ""),
        new(0, "Casts", "Enemies", ""),
        new(0, "All", "Friendlies", "type = \"dungeonstart\" or type = \"combatantinfo\""),
    ];

    private const string FightTimesQuery = """
        query($code: String!, $fightIDs: [Int]!) {
          reportData { report(code: $code) { fights(fightIDs: $fightIDs) { startTime endTime } } }
        }
        """;

    private const string DungeonFightQuery = """
        query($code: String!, $fightIDs: [Int]!) {
          reportData {
            report(code: $code) {
              startTime
              masterData { logVersion }
              fights(fightIDs: $fightIDs) {
                id name startTime endTime difficultyLevel gameZone { id name } enemyNPCs { id gameID }
              }
              table(fightIDs: $fightIDs, dataType: Deaths, hostilityType: Enemies)
              playerDetails(fightIDs: $fightIDs)
            }
          }
        }
        """;

    private const string PlayerDamageQuery = """
        query($code: String!, $fightIDs: [Int]!, $sourceID: Int!, $dataType: EventDataType!, $startTime: Float!, $endTime: Float!) {
          reportData {
            report(code: $code) {
              events(fightIDs: $fightIDs, dataType: $dataType, sourceID: $sourceID, startTime: $startTime, endTime: $endTime,
                limit: 10000, includeResources: true) {
                data nextPageTimestamp
              }
            }
          }
        }
        """;

    private const string CombatantInfoQuery = """
        query($code: String!, $fightIDs: [Int]!, $sourceID: Int!, $startTime: Float!, $endTime: Float!) {
          reportData {
            report(code: $code) {
              events(fightIDs: $fightIDs, dataType: CombatantInfo, sourceID: $sourceID, startTime: $startTime, endTime: $endTime, limit: 10) {
                data
              }
            }
          }
        }
        """;

    public static async Task<JsonObject?> GetCombatantInfoAsync(this FellowshipLogsClient client, string reportCode, int fightId,
        int playerId, CancellationToken ct = default)
    {
        var fight = await ReportPartAsync(client, FightTimesQuery, new { code = reportCode, fightIDs = new[] { fightId } },
            r => r["fights"]?.AsArray().FirstOrDefault() is { } f && f["startTime"] is JsonValue && f["endTime"] is JsonValue ? f : null,
            $"fight {fightId} of report '{reportCode}'", ct);
        var data = (await client.QueryAsync(CombatantInfoQuery, new
        {
            code = reportCode,
            fightIDs = new[] { fightId },
            sourceID = playerId,
            startTime = fight["startTime"]!.GetValue<double>(),
            endTime = fight["endTime"]!.GetValue<double>(),
        }, ct))["reportData"]?["report"]?["events"]?["data"]?.AsArray();
        return data?.FirstOrDefault(e => e?["type"]?.GetValue<string>() == "combatantinfo" && e["sourceID"]?.GetValue<int>() == playerId)
            ?.DeepClone().AsObject();
    }

    public static async Task<JsonObject> GetDungeonFightAsync(this FellowshipLogsClient client, string reportCode, int fightId,
        CancellationToken ct = default)
    {
        var report = await ReportPartAsync(client, DungeonFightQuery, new { code = reportCode, fightIDs = new[] { fightId } },
            r => r["fights"]?.AsArray().FirstOrDefault() is { } f && f["startTime"] is JsonValue && f["endTime"] is JsonValue ? r : null,
            $"fight {fightId} of report '{reportCode}'", ct);
        var fight = report["fights"]!.AsArray()[0]!;
        var entries = report["table"]?["data"]?["entries"] as JsonArray
            ?? throw new FellowshipLogsException($"FellowshipLogs returned no enemy deaths for fight {fightId} of report '{reportCode}'.");
        var deaths = new JsonArray(entries
            .Where(e => e?["id"] is JsonValue)
            .Select(e => (JsonNode)new JsonObject
            {
                ["id"] = e!["id"]!.GetValue<int>(),
                ["instance"] = e["instance"]?.GetValue<int?>() ?? 1,
                ["gameID"] = e["guid"]?.GetValue<int?>() ?? 0,
                ["name"] = e["name"]?.GetValue<string>() ?? "",
                ["timestamp"] = e["timestamp"]?.GetValue<double>() ?? 0,
            })
            .ToArray());
        var player = ContactPlayer(report["playerDetails"]?["data"]?["playerDetails"])
            ?? throw new FellowshipLogsException($"FellowshipLogs returned no players for fight {fightId} of report '{reportCode}'.");
        var enemies = (fight["enemyNPCs"]?.AsArray() ?? []).Select(n => n?["id"]?.GetValue<int>() ?? -1).ToHashSet();
        var contacts = await EnemyContactsAsync(client, reportCode, fightId, player.Id, fight["startTime"]!.GetValue<double>(),
            fight["endTime"]!.GetValue<double>(), enemies, ct);
        var dungeonStart = await DungeonStartAsync(client, reportCode, fightId, fight["startTime"]!.GetValue<double>(),
            fight["endTime"]!.GetValue<double>(), ct);
        var dungeonFight = fight.DeepClone().AsObject();
        if (dungeonStart?["gameMode"] is JsonValue gameMode) dungeonFight["gameMode"] = gameMode.DeepClone();
        return new JsonObject
        {
            ["report_code"] = reportCode,
            [RawFightFile.ReportStartTime] = report["startTime"]?.DeepClone(),
            [RawFightFile.LogVersion] = report["masterData"]?["logVersion"]?.DeepClone(),
            ["fight"] = dungeonFight,
            ["affixes"] = dungeonStart?["affixes"] is JsonArray affixes ? affixes.DeepClone() : new JsonArray(),
            ["enemy_deaths"] = deaths,
            ["contact_player"] = new JsonObject { ["id"] = player.Id, ["name"] = player.Name, ["hero"] = player.Hero },
            ["enemy_contacts"] = contacts,
        };
    }

    public static ReportPlayer? ContactPlayer(JsonNode? details) =>
        new[] { "tanks", "dps", "healers" }
            .SelectMany(role => details?[role]?.AsArray() ?? [])
            .Where(p => p?["id"] is JsonValue)
            .Select(p => new ReportPlayer(p!["id"]!.GetValue<int>(), p["name"]?.GetValue<string>() ?? "?", p["type"]?.GetValue<string>() ?? ""))
            .FirstOrDefault();

    private static async Task<JsonNode?> DungeonStartAsync(FellowshipLogsClient client, string reportCode, int fightId,
        double start, double end, CancellationToken ct)
    {
        var events = (await client.QueryAsync(EventsQuery, new
        {
            code = reportCode,
            fightIDs = new[] { fightId },
            startTime = start,
            endTime = end,
            sourceID = 0,
            dataType = "All",
            hostilityType = "Friendlies",
            filterExpression = "type = \"dungeonstart\"",
        }, ct))["reportData"]?["report"]?["events"]?["data"]?.AsArray();
        return events?.FirstOrDefault(e => e?["type"]?.GetValue<string>() == "dungeonstart");
    }

    private static async Task<JsonArray> EnemyContactsAsync(FellowshipLogsClient client, string reportCode, int fightId, int playerId,
        double start, double end, HashSet<int> enemies, CancellationToken ct)
    {
        var contacts = new Dictionary<(int Id, int Instance), (double First, double X, double Y, double Last)>();
        foreach (var (dataType, enemySide) in new[] { ("DamageDone", "target"), ("DamageTaken", "source") })
        {
            double? cursor = start;
            while (cursor is { } from && from < end)
            {
                var answer = await client.QueryUtf8Async(PlayerDamageQuery, new
                {
                    code = reportCode,
                    fightIDs = new[] { fightId },
                    sourceID = playerId,
                    dataType,
                    startTime = from,
                    endTime = end,
                }, ct);
                using var document = JsonDocument.Parse(answer);
                if (!(document.RootElement.TryGetProperty("data", out var data) && data.TryGetProperty("reportData", out var reportData)
                    && reportData.TryGetProperty("report", out var report) && report.TryGetProperty("events", out var events)
                    && events.ValueKind == JsonValueKind.Object))
                {
                    throw new FellowshipLogsException($"FellowshipLogs returned no damage events of player {playerId} in fight {fightId} of report '{reportCode}'.");
                }
                foreach (var e in events.GetProperty("data").EnumerateArray())
                {
                    if (!e.TryGetProperty($"{enemySide}ID", out var idValue) || !enemies.Contains(idValue.GetInt32())) continue;
                    var instance = e.TryGetProperty($"{enemySide}Instance", out var i) ? i.GetInt32() : 1;
                    var t = e.GetProperty("timestamp").GetDouble();
                    var key = (idValue.GetInt32(), instance);
                    if (contacts.TryGetValue(key, out var known))
                    {
                        if (t >= known.First)
                        {
                            contacts[key] = known with { Last = Math.Max(known.Last, t) };
                            continue;
                        }
                    }
                    if (!e.TryGetProperty($"{enemySide}Resources", out var resources) || !resources.TryGetProperty("x", out var x)) continue;
                    contacts[key] = (t, x.GetDouble(), resources.GetProperty("y").GetDouble(), Math.Max(known.Last, t));
                }
                double? next = events.TryGetProperty("nextPageTimestamp", out var n) && n.ValueKind == JsonValueKind.Number ? n.GetDouble() : null;
                if (next is not { } after || after <= from) break;
                cursor = after;
            }
        }
        return new JsonArray(contacts
            .OrderBy(c => c.Value.First)
            .Select(c => (JsonNode)new JsonObject
            {
                ["id"] = c.Key.Id,
                ["instance"] = c.Key.Instance,
                ["first"] = c.Value.First,
                ["x"] = c.Value.X,
                ["y"] = c.Value.Y,
                ["last"] = c.Value.Last,
            })
            .ToArray());
    }

    public static async Task<ReportSummary> GetSummaryAsync(this FellowshipLogsClient client, string reportCode, CancellationToken ct = default)
    {
        var data = await client.QueryAsync(SummaryQuery, new { code = reportCode }, ct);
        var report = data["reportData"]?["report"] ?? throw new FellowshipLogsException($"Report '{reportCode}' was not found.");
        var players = (report["masterData"]?["actors"]?.AsArray() ?? [])
            .Where(a => a != null)
            .ToDictionary(a => a!["id"]!.GetValue<int>(), a => new ReportPlayer(
                a!["id"]!.GetValue<int>(), a["name"]?.GetValue<string>() ?? "?", a["subType"]?.GetValue<string>() ?? ""));
        var fights = new List<FightSummary>();
        foreach (var f in report["fights"]?.AsArray() ?? [])
        {
            if (f == null) continue;
            var ids = f["friendlyPlayers"]?.AsArray().Select(x => x!.GetValue<int>()) ?? [];
            fights.Add(new FightSummary(
                f["id"]!.GetValue<int>(),
                f["name"]?.GetValue<string>() ?? "",
                f["kill"]?.GetValue<bool?>() ?? false,
                (f["endTime"]!.GetValue<double>() - f["startTime"]!.GetValue<double>()) / 1000.0,
                ids.Where(players.ContainsKey).Select(id => players[id]).ToList()));
        }
        return new ReportSummary(reportCode, report["title"]?.GetValue<string>() ?? reportCode,
            report["startTime"]?.GetValue<long>() ?? 0, fights, report["masterData"]?["logVersion"]?.GetValue<int?>());
    }

    public static async Task DownloadFightAsync(this FellowshipLogsClient client, string reportCode, int fightId, int playerId,
        Stream output, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var report = await ReportPartAsync(client, FightMetaQuery, new { code = reportCode, fightIDs = new[] { fightId } },
            r => r["fights"]?.AsArray().FirstOrDefault() is { } f && f["startTime"] is JsonValue && f["endTime"] is JsonValue ? r : null,
            $"fight {fightId} of report '{reportCode}'", ct);
        var fight = report["fights"]!.AsArray()[0]!;
        double start = fight["startTime"]!.GetValue<double>(), end = fight["endTime"]!.GetValue<double>();

        var held = new List<(double Timestamp, byte[] Value)>();
        foreach (var stream in FightStreams)
        {
            await ReadEventsAsync(client, reportCode, fightId, stream, start, end, (answer, events) =>
            {
                foreach (var e in events)
                {
                    if (e.SourceId == playerId || e.TargetId == playerId) continue;
                    held.Add((e.Timestamp ?? start, answer.AsSpan(e.Start, e.Length).ToArray()));
                }
                return Task.CompletedTask;
            }, ct);
        }
        held = held.OrderBy(h => h.Timestamp).ToList();

        await using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString("report_code", reportCode);
        Write(writer, RawFightFile.ReportStartTime, report["startTime"]);
        Write(writer, "fight", fight);
        Write(writer, "master_data", report["masterData"]);
        writer.WriteNull("character");
        writer.WriteStartArray(RawFightFile.Events);
        int written = 0, next = 0;
        await ReadEventsAsync(client, reportCode, fightId, new EventStream(playerId, "All", "Friendlies", ""), start, end,
            async (answer, events) =>
            {
                foreach (var e in events)
                {
                    while (e.Timestamp is { } t && next < held.Count && held[next].Timestamp < t)
                    {
                        EventsPage.WriteEvent(held[next++].Value, writer);
                        written++;
                    }
                    EventsPage.WriteEvent(answer.AsSpan(e.Start, e.Length), writer);
                    written++;
                }
                await writer.FlushAsync(ct);
                progress?.Report($"Downloaded {written:N0} events");
            }, ct);
        for (; next < held.Count; next++, written++) EventsPage.WriteEvent(held[next].Value, writer);
        writer.WriteEndArray();
        writer.WriteEndObject();
        await writer.FlushAsync(ct);
    }

    public static async Task DownloadFightAsync(this FellowshipLogsClient client, string reportCode, int fightId, Stream output,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var report = await ReportPartAsync(client, PartyFightMetaQuery, new { code = reportCode, fightIDs = new[] { fightId } },
            r => r["fights"]?.AsArray().FirstOrDefault() is { } f && f["startTime"] is JsonValue && f["endTime"] is JsonValue ? r : null,
            $"fight {fightId} of report '{reportCode}'", ct);
        var fight = report["fights"]!.AsArray()[0]!;
        double start = fight["startTime"]!.GetValue<double>(), end = fight["endTime"]!.GetValue<double>();

        await using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString("report_code", reportCode);
        Write(writer, RawFightFile.ReportStartTime, report["startTime"]);
        Write(writer, "fight", fight);
        Write(writer, "master_data", report["masterData"]);
        Write(writer, "playerDetails", report["playerDetails"]);
        writer.WriteNull("character");
        writer.WriteStartArray(RawFightFile.Events);
        var written = 0;
        await ReadEventsAsync(client, reportCode, fightId, new EventStream(0, "All", "Friendlies", ""), start, end,
            async (answer, events) =>
            {
                foreach (var e in events) EventsPage.WriteEvent(answer.AsSpan(e.Start, e.Length), writer);
                written += events.Count;
                await writer.FlushAsync(ct);
                progress?.Report($"Downloaded {written:N0} events");
            }, ct, dropRepeatedTail: true);
        writer.WriteEndArray();
        writer.WriteEndObject();
        await writer.FlushAsync(ct);
    }

    private static async Task ReadEventsAsync(FellowshipLogsClient client, string reportCode, int fightId, EventStream stream,
        double start, double end, Func<byte[], List<PageEvent>, Task> page, CancellationToken ct, bool dropRepeatedTail = false)
    {
        double? cursor = start;
        var repeated = 0;
        while (cursor is { } from && from < end)
        {
            var answer = await client.QueryUtf8Async(EventsQuery, new
            {
                code = reportCode,
                fightIDs = new[] { fightId },
                startTime = from,
                endTime = end,
                sourceID = stream.SourceId,
                dataType = stream.DataType,
                hostilityType = stream.HostilityType,
                filterExpression = stream.FilterExpression,
            }, ct);
            var read = EventsPage.Read(answer)
                ?? throw new FellowshipLogsException($"FellowshipLogs returned no events for fight {fightId} of report '{reportCode}' from {(from - start) / 1000:F0}s.");
            var events = read.Events(answer);
            await page(answer, repeated > 0 ? events.Skip(repeated).ToList() : events);
            if (read.NextPageTimestamp is not { } next || next <= from) break;
            repeated = 0;
            if (dropRepeatedTail)
            {
                for (var i = events.Count - 1; i >= 0 && events[i].Timestamp == next; i--) repeated++;
            }
            cursor = next;
        }
    }

    private static void Write(Utf8JsonWriter writer, string name, JsonNode? value)
    {
        writer.WritePropertyName(name);
        if (value == null) writer.WriteNullValue();
        else value.WriteTo(writer);
    }

    private static async Task<JsonNode> ReportPartAsync(FellowshipLogsClient client, string query, object variables,
        Func<JsonNode, JsonNode?> part, string what, CancellationToken ct)
    {
        var report = (await client.QueryAsync(query, variables, ct))["reportData"]?["report"];
        return report != null && part(report) is { } found ? found : throw new FellowshipLogsException($"FellowshipLogs returned no {what}.");
    }
}
