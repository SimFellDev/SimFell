using System.Text.Json.Serialization;

namespace FellowshipSim.Logs;

public static class FellowshipLogsCharacters
{
    public const int RecentReports = 5;

    private const string CharacterQuery = """
        query($id: Int!, $limit: Int!) {
          characterData {
            character(id: $id) {
              id name
              recentReports(limit: $limit) {
                data {
                  code startTime
                  fights { id name kill startTime endTime friendlyPlayers }
                  masterData { logVersion actors(type: "Player") { id name subType } }
                }
              }
            }
          }
        }
        """;

    public static async Task<LoggedCharacter> GetCharacterAsync(this FellowshipLogsClient client, int characterId, CancellationToken ct = default)
    {
        var character = (await client.QueryAsync(CharacterQuery, new CharacterVariables(characterId, RecentReports), ct))
            [FellowshipLogsFields.CharacterData]?[FellowshipLogsFields.Character]
            ?? throw new FellowshipLogsException($"FellowshipLogs has no character {characterId}.");
        var name = character[FellowshipLogsFields.Name]?.GetValue<string>() ?? "";
        var fights = new List<CharacterFight>();
        foreach (var report in character[FellowshipLogsFields.RecentReports]?[FellowshipLogsFields.Data]?.AsArray() ?? [])
        {
            if (report == null) continue;
            var players = (report[FellowshipLogsFields.MasterData]?[FellowshipLogsFields.Actors]?.AsArray() ?? [])
                .Where(a => a?[FellowshipLogsFields.Name]?.GetValue<string>() == name)
                .ToDictionary(a => a![FellowshipLogsFields.Id]!.GetValue<int>(), a => new ReportPlayer(a![FellowshipLogsFields.Id]!.GetValue<int>(), name, a[FellowshipLogsFields.SubType]?.GetValue<string>() ?? ""));
            foreach (var fight in report[FellowshipLogsFields.Fights]?.AsArray() ?? [])
            {
                if (fight == null) continue;
                var player = (fight[FellowshipLogsFields.FriendlyPlayers]?.AsArray() ?? []).Select(x => x!.GetValue<int>())
                    .Where(players.ContainsKey).Select(id => players[id]).FirstOrDefault();
                if (player == null) continue;
                var start = fight[FellowshipLogsFields.StartTime]!.GetValue<double>();
                var end = fight[FellowshipLogsFields.EndTime]!.GetValue<double>();
                fights.Add(new CharacterFight(
                    report[FellowshipLogsFields.Code]!.GetValue<string>(), report[FellowshipLogsFields.StartTime]?.GetValue<long>() ?? 0,
                    report[FellowshipLogsFields.MasterData]?[FellowshipLogsFields.LogVersion]?.GetValue<int?>(), fight[FellowshipLogsFields.Id]!.GetValue<int>(), fight[FellowshipLogsFields.Name]?.GetValue<string>() ?? "",
                    fight[FellowshipLogsFields.Kill]?.GetValue<bool?>() ?? false, (end - start) / FellowshipLogsReports.MillisecondsPerSecond, end, player));
            }
        }
        return new LoggedCharacter(character[FellowshipLogsFields.Id]?.GetValue<int>() ?? characterId, name,
            fights.OrderByDescending(f => f.ReportStartTime + f.EndTime).ToList());
    }

    private sealed record CharacterVariables(
        [property: JsonPropertyName("id")] int Id,
        [property: JsonPropertyName("limit")] int Limit);
}
