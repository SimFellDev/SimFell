using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace FellowshipSim.Logs;

public sealed record ReportSummary(string Code, string Title, long StartTime, IReadOnlyList<FightSummary> Fights, int? LogVersion = null);

public sealed record FightSummary(int Id, string Name, bool Kill, double DurationSeconds, IReadOnlyList<ReportPlayer> Players);

public sealed record ReportPlayer(int Id, string Name, string Hero);

public static class FellowshipLogsReports
{
    public const double MillisecondsPerSecond = 1000.0;

    private const string AllDataType = "All";

    private const string FriendliesHostility = "Friendlies";

    private const string DungeonStartFilter = "type = \"dungeonstart\"";

    private static readonly string[] PlayerRoles = ["tanks", "dps", "healers"];

    private static readonly DamageSide[] DamageSides = [new("DamageDone", "target"), new("DamageTaken", "source")];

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
        new(0, AllDataType, FriendliesHostility, "type = \"dungeonstart\" or type = \"combatantinfo\""),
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
        var fight = await ReportPartAsync(client, FightTimesQuery, new FightVariables(reportCode, [fightId]),
            r => r[FellowshipLogsFields.Fights]?.AsArray().FirstOrDefault() is { } first && first[FellowshipLogsFields.StartTime] is JsonValue && first[FellowshipLogsFields.EndTime] is JsonValue ? first : null,
            $"fight {fightId} of report '{reportCode}'", ct);
        var data = (await client.QueryAsync(CombatantInfoQuery, new CombatantInfoVariables(
            reportCode,
            [fightId],
            playerId,
            fight[FellowshipLogsFields.StartTime]!.GetValue<double>(),
            fight[FellowshipLogsFields.EndTime]!.GetValue<double>()), ct))[FellowshipLogsFields.ReportData]?[FellowshipLogsFields.Report]?[FellowshipLogsFields.Events]?[FellowshipLogsFields.Data]?.AsArray();
        return data?.FirstOrDefault(e => e?[RawFightFile.EventType]?.GetValue<string>() == RawFightFile.CombatantInfo && e[RawFightFile.EventSourceId]?.GetValue<int>() == playerId)
            ?.DeepClone().AsObject();
    }

    public static async Task<JsonObject> GetDungeonFightAsync(this FellowshipLogsClient client, string reportCode, int fightId,
        CancellationToken ct = default)
    {
        var report = await ReportPartAsync(client, DungeonFightQuery, new FightVariables(reportCode, [fightId]),
            r => r[FellowshipLogsFields.Fights]?.AsArray().FirstOrDefault() is { } first && first[FellowshipLogsFields.StartTime] is JsonValue && first[FellowshipLogsFields.EndTime] is JsonValue ? r : null,
            $"fight {fightId} of report '{reportCode}'", ct);
        var fight = report[FellowshipLogsFields.Fights]!.AsArray()[0]!;
        var entries = report[FellowshipLogsFields.Table]?[FellowshipLogsFields.Data]?[FellowshipLogsFields.Entries] as JsonArray
            ?? throw new FellowshipLogsException($"FellowshipLogs returned no enemy deaths for fight {fightId} of report '{reportCode}'.");
        var deaths = new JsonArray(entries
            .Where(e => e?[FellowshipLogsFields.Id] is JsonValue)
            .Select(e => (JsonNode)new JsonObject
            {
                [FellowshipLogsFields.Id] = e![FellowshipLogsFields.Id]!.GetValue<int>(),
                [FellowshipLogsFields.Instance] = e[FellowshipLogsFields.Instance]?.GetValue<int?>() ?? 1,
                [FellowshipLogsFields.GameId] = e[FellowshipLogsFields.Guid]?.GetValue<int?>() ?? 0,
                [FellowshipLogsFields.Name] = e[FellowshipLogsFields.Name]?.GetValue<string>() ?? "",
                [FellowshipLogsFields.Timestamp] = e[FellowshipLogsFields.Timestamp]?.GetValue<double>() ?? 0,
            })
            .ToArray());
        var player = ContactPlayer(report[FellowshipLogsFields.PlayerDetails]?[FellowshipLogsFields.Data]?[FellowshipLogsFields.PlayerDetails])
            ?? throw new FellowshipLogsException($"FellowshipLogs returned no players for fight {fightId} of report '{reportCode}'.");
        var enemies = (fight[FellowshipLogsFields.EnemyNpcs]?.AsArray() ?? []).Select(n => n?[FellowshipLogsFields.Id]?.GetValue<int>() ?? -1).ToHashSet();
        var contacts = await EnemyContactsAsync(client, reportCode, fightId, player.Id, fight[FellowshipLogsFields.StartTime]!.GetValue<double>(),
            fight[FellowshipLogsFields.EndTime]!.GetValue<double>(), enemies, ct);
        var dungeonStart = await DungeonStartAsync(client, reportCode, fightId, fight[FellowshipLogsFields.StartTime]!.GetValue<double>(),
            fight[FellowshipLogsFields.EndTime]!.GetValue<double>(), ct);
        var dungeonFight = fight.DeepClone().AsObject();
        if (dungeonStart?[FellowshipLogsFields.GameMode] is JsonValue gameMode) dungeonFight[FellowshipLogsFields.GameMode] = gameMode.DeepClone();
        return new JsonObject
        {
            [RawFightFile.ReportCode] = reportCode,
            [RawFightFile.ReportStartTime] = report[FellowshipLogsFields.StartTime]?.DeepClone(),
            [RawFightFile.LogVersion] = report[FellowshipLogsFields.MasterData]?[FellowshipLogsFields.LogVersion]?.DeepClone(),
            [RawFightFile.Fight] = dungeonFight,
            [FellowshipLogsFields.Affixes] = dungeonStart?[FellowshipLogsFields.Affixes] is JsonArray affixes ? affixes.DeepClone() : new JsonArray(),
            [DungeonFightFile.EnemyDeaths] = deaths,
            [DungeonFightFile.ContactPlayer] = new JsonObject { [FellowshipLogsFields.Id] = player.Id, [FellowshipLogsFields.Name] = player.Name, [DungeonFightFile.Hero] = player.Hero },
            [DungeonFightFile.EnemyContacts] = contacts,
        };
    }

    public static ReportPlayer? ContactPlayer(JsonNode? details) =>
        PlayerRoles
            .SelectMany(role => details?[role]?.AsArray() ?? [])
            .Where(p => p?[FellowshipLogsFields.Id] is JsonValue)
            .Select(p => new ReportPlayer(p![FellowshipLogsFields.Id]!.GetValue<int>(), p[FellowshipLogsFields.Name]?.GetValue<string>() ?? "?", p[FellowshipLogsFields.Type]?.GetValue<string>() ?? ""))
            .FirstOrDefault();

    private static async Task<JsonNode?> DungeonStartAsync(FellowshipLogsClient client, string reportCode, int fightId,
        double start, double end, CancellationToken ct)
    {
        var events = (await client.QueryAsync(EventsQuery, new EventsVariables(
            reportCode,
            [fightId],
            start,
            end,
            0,
            AllDataType,
            FriendliesHostility,
            DungeonStartFilter), ct))[FellowshipLogsFields.ReportData]?[FellowshipLogsFields.Report]?[FellowshipLogsFields.Events]?[FellowshipLogsFields.Data]?.AsArray();
        return events?.FirstOrDefault(e => e?[RawFightFile.EventType]?.GetValue<string>() == RawFightFile.DungeonStart);
    }

    private static async Task<JsonArray> EnemyContactsAsync(FellowshipLogsClient client, string reportCode, int fightId, int playerId,
        double start, double end, HashSet<int> enemies, CancellationToken ct)
    {
        var contacts = new Dictionary<EnemyInstance, EnemyContact>();
        foreach (var (dataType, enemySide) in DamageSides)
        {
            double? cursor = start;
            while (cursor is { } from && from < end)
            {
                var answer = await client.QueryUtf8Async(PlayerDamageQuery, new PlayerDamageVariables(
                    reportCode,
                    [fightId],
                    playerId,
                    dataType,
                    from,
                    end), ct);
                using var document = JsonDocument.Parse(answer);
                if (!(document.RootElement.TryGetProperty(FellowshipLogsFields.Data, out var data) && data.TryGetProperty(FellowshipLogsFields.ReportData, out var reportData)
                    && reportData.TryGetProperty(FellowshipLogsFields.Report, out var report) && report.TryGetProperty(FellowshipLogsFields.Events, out var events)
                    && events.ValueKind == JsonValueKind.Object))
                {
                    throw new FellowshipLogsException($"FellowshipLogs returned no damage events of player {playerId} in fight {fightId} of report '{reportCode}'.");
                }
                foreach (var damage in events.GetProperty(FellowshipLogsFields.Data).EnumerateArray())
                {
                    if (!damage.TryGetProperty($"{enemySide}ID", out var idValue) || !enemies.Contains(idValue.GetInt32())) continue;
                    var instance = damage.TryGetProperty($"{enemySide}Instance", out var instanceValue) ? instanceValue.GetInt32() : 1;
                    var timestamp = damage.GetProperty(FellowshipLogsFields.Timestamp).GetDouble();
                    var key = new EnemyInstance(idValue.GetInt32(), instance);
                    if (contacts.TryGetValue(key, out var known))
                    {
                        if (timestamp >= known.First)
                        {
                            contacts[key] = known with { Last = Math.Max(known.Last, timestamp) };
                            continue;
                        }
                    }
                    if (!damage.TryGetProperty($"{enemySide}Resources", out var resources) || !resources.TryGetProperty(FellowshipLogsFields.PositionX, out var positionX)) continue;
                    contacts[key] = new EnemyContact(timestamp, positionX.GetDouble(), resources.GetProperty(FellowshipLogsFields.PositionY).GetDouble(), Math.Max(known.Last, timestamp));
                }
                double? next = events.TryGetProperty(FellowshipLogsFields.NextPageTimestamp, out var nextValue) && nextValue.ValueKind == JsonValueKind.Number ? nextValue.GetDouble() : null;
                if (next is not { } after || after <= from) break;
                cursor = after;
            }
        }
        return new JsonArray(contacts
            .OrderBy(c => c.Value.First)
            .Select(c => (JsonNode)new JsonObject
            {
                [FellowshipLogsFields.Id] = c.Key.Id,
                [FellowshipLogsFields.Instance] = c.Key.Instance,
                [DungeonFightFile.First] = c.Value.First,
                [FellowshipLogsFields.PositionX] = c.Value.PositionX,
                [FellowshipLogsFields.PositionY] = c.Value.PositionY,
                [DungeonFightFile.Last] = c.Value.Last,
            })
            .ToArray());
    }

    public static async Task<ReportSummary> GetSummaryAsync(this FellowshipLogsClient client, string reportCode, CancellationToken ct = default)
    {
        var data = await client.QueryAsync(SummaryQuery, new ReportVariables(reportCode), ct);
        var report = data[FellowshipLogsFields.ReportData]?[FellowshipLogsFields.Report] ?? throw new FellowshipLogsException($"Report '{reportCode}' was not found.");
        var players = (report[FellowshipLogsFields.MasterData]?[FellowshipLogsFields.Actors]?.AsArray() ?? [])
            .Where(a => a != null)
            .ToDictionary(a => a![FellowshipLogsFields.Id]!.GetValue<int>(), a => new ReportPlayer(
                a![FellowshipLogsFields.Id]!.GetValue<int>(), a[FellowshipLogsFields.Name]?.GetValue<string>() ?? "?", a[FellowshipLogsFields.SubType]?.GetValue<string>() ?? ""));
        var fights = new List<FightSummary>();
        foreach (var fight in report[FellowshipLogsFields.Fights]?.AsArray() ?? [])
        {
            if (fight == null) continue;
            var ids = fight[FellowshipLogsFields.FriendlyPlayers]?.AsArray().Select(x => x!.GetValue<int>()) ?? [];
            fights.Add(new FightSummary(
                fight[FellowshipLogsFields.Id]!.GetValue<int>(),
                fight[FellowshipLogsFields.Name]?.GetValue<string>() ?? "",
                fight[FellowshipLogsFields.Kill]?.GetValue<bool?>() ?? false,
                (fight[FellowshipLogsFields.EndTime]!.GetValue<double>() - fight[FellowshipLogsFields.StartTime]!.GetValue<double>()) / MillisecondsPerSecond,
                ids.Where(players.ContainsKey).Select(id => players[id]).ToList()));
        }
        return new ReportSummary(reportCode, report[FellowshipLogsFields.Title]?.GetValue<string>() ?? reportCode,
            report[FellowshipLogsFields.StartTime]?.GetValue<long>() ?? 0, fights, report[FellowshipLogsFields.MasterData]?[FellowshipLogsFields.LogVersion]?.GetValue<int?>());
    }

    public static async Task DownloadFightAsync(this FellowshipLogsClient client, string reportCode, int fightId, int playerId,
        Stream output, IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var report = await ReportPartAsync(client, FightMetaQuery, new FightVariables(reportCode, [fightId]),
            r => r[FellowshipLogsFields.Fights]?.AsArray().FirstOrDefault() is { } first && first[FellowshipLogsFields.StartTime] is JsonValue && first[FellowshipLogsFields.EndTime] is JsonValue ? r : null,
            $"fight {fightId} of report '{reportCode}'", ct);
        var fight = report[FellowshipLogsFields.Fights]!.AsArray()[0]!;
        double start = fight[FellowshipLogsFields.StartTime]!.GetValue<double>(), end = fight[FellowshipLogsFields.EndTime]!.GetValue<double>();

        var held = new List<HeldEvent>();
        foreach (var stream in FightStreams)
        {
            await ReadEventsAsync(client, reportCode, fightId, stream, start, end, (answer, events) =>
            {
                foreach (var pageEvent in events)
                {
                    if (pageEvent.SourceId == playerId || pageEvent.TargetId == playerId) continue;
                    held.Add(new HeldEvent(pageEvent.Timestamp ?? start, answer.AsSpan(pageEvent.Start, pageEvent.Length).ToArray()));
                }
                return Task.CompletedTask;
            }, ct);
        }
        held = held.OrderBy(h => h.Timestamp).ToList();

        await using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString(RawFightFile.ReportCode, reportCode);
        Write(writer, RawFightFile.ReportStartTime, report[FellowshipLogsFields.StartTime]);
        Write(writer, RawFightFile.Fight, fight);
        Write(writer, RawFightFile.MasterData, report[FellowshipLogsFields.MasterData]);
        writer.WriteNull(RawFightFile.Character);
        writer.WriteStartArray(RawFightFile.Events);
        int written = 0, next = 0;
        await ReadEventsAsync(client, reportCode, fightId, new EventStream(playerId, AllDataType, FriendliesHostility, ""), start, end,
            async (answer, events) =>
            {
                foreach (var pageEvent in events)
                {
                    while (pageEvent.Timestamp is { } timestamp && next < held.Count && held[next].Timestamp < timestamp)
                    {
                        EventsPage.WriteEvent(held[next++].Value, writer);
                        written++;
                    }
                    EventsPage.WriteEvent(answer.AsSpan(pageEvent.Start, pageEvent.Length), writer);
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
        var report = await ReportPartAsync(client, PartyFightMetaQuery, new FightVariables(reportCode, [fightId]),
            r => r[FellowshipLogsFields.Fights]?.AsArray().FirstOrDefault() is { } first && first[FellowshipLogsFields.StartTime] is JsonValue && first[FellowshipLogsFields.EndTime] is JsonValue ? r : null,
            $"fight {fightId} of report '{reportCode}'", ct);
        var fight = report[FellowshipLogsFields.Fights]!.AsArray()[0]!;
        double start = fight[FellowshipLogsFields.StartTime]!.GetValue<double>(), end = fight[FellowshipLogsFields.EndTime]!.GetValue<double>();

        await using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteString(RawFightFile.ReportCode, reportCode);
        Write(writer, RawFightFile.ReportStartTime, report[FellowshipLogsFields.StartTime]);
        Write(writer, RawFightFile.Fight, fight);
        Write(writer, RawFightFile.MasterData, report[FellowshipLogsFields.MasterData]);
        Write(writer, FellowshipLogsFields.PlayerDetails, report[FellowshipLogsFields.PlayerDetails]);
        writer.WriteNull(RawFightFile.Character);
        writer.WriteStartArray(RawFightFile.Events);
        var written = 0;
        await ReadEventsAsync(client, reportCode, fightId, new EventStream(0, AllDataType, FriendliesHostility, ""), start, end,
            async (answer, events) =>
            {
                foreach (var pageEvent in events) EventsPage.WriteEvent(answer.AsSpan(pageEvent.Start, pageEvent.Length), writer);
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
            var answer = await client.QueryUtf8Async(EventsQuery, new EventsVariables(
                reportCode,
                [fightId],
                from,
                end,
                stream.SourceId,
                stream.DataType,
                stream.HostilityType,
                stream.FilterExpression), ct);
            var read = EventsPage.Read(answer)
                ?? throw new FellowshipLogsException($"FellowshipLogs returned no events for fight {fightId} of report '{reportCode}' from {(from - start) / MillisecondsPerSecond:F0}s.");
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
        var report = (await client.QueryAsync(query, variables, ct))[FellowshipLogsFields.ReportData]?[FellowshipLogsFields.Report];
        return report != null && part(report) is { } found ? found : throw new FellowshipLogsException($"FellowshipLogs returned no {what}.");
    }

    private readonly record struct DamageSide(string DataType, string EnemySide);

    private readonly record struct EnemyInstance(int Id, int Instance);

    private readonly record struct EnemyContact(double First, double PositionX, double PositionY, double Last);

    private readonly record struct HeldEvent(double Timestamp, byte[] Value);

    private sealed record ReportVariables(
        [property: JsonPropertyName("code")] string Code);

    private sealed record FightVariables(
        [property: JsonPropertyName("code")] string Code,
        [property: JsonPropertyName("fightIDs")] int[] FightIds);

    private sealed record CombatantInfoVariables(
        [property: JsonPropertyName("code")] string Code,
        [property: JsonPropertyName("fightIDs")] int[] FightIds,
        [property: JsonPropertyName("sourceID")] int SourceId,
        [property: JsonPropertyName("startTime")] double StartTime,
        [property: JsonPropertyName("endTime")] double EndTime);

    private sealed record PlayerDamageVariables(
        [property: JsonPropertyName("code")] string Code,
        [property: JsonPropertyName("fightIDs")] int[] FightIds,
        [property: JsonPropertyName("sourceID")] int SourceId,
        [property: JsonPropertyName("dataType")] string DataType,
        [property: JsonPropertyName("startTime")] double StartTime,
        [property: JsonPropertyName("endTime")] double EndTime);

    private sealed record EventsVariables(
        [property: JsonPropertyName("code")] string Code,
        [property: JsonPropertyName("fightIDs")] int[] FightIds,
        [property: JsonPropertyName("startTime")] double StartTime,
        [property: JsonPropertyName("endTime")] double EndTime,
        [property: JsonPropertyName("sourceID")] int SourceId,
        [property: JsonPropertyName("dataType")] string DataType,
        [property: JsonPropertyName("hostilityType")] string HostilityType,
        [property: JsonPropertyName("filterExpression")] string FilterExpression);
}
