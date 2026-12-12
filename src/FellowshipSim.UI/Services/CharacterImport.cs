using System.Text.Json;
using System.Text.Json.Nodes;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;

namespace FellowshipSim.UI.Services;

public sealed class CharacterImport(ReplayLibrary library, LogsSettingsStore settings)
{
    public async Task<CharacterBuild> ReadAsync(string reportCode, int fightId, FightPlayer player,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        var combatant = await CombatantInfoAsync(reportCode, fightId, player.Id, progress, ct)
            ?? throw new InvalidOperationException($"Fight {fightId} has no character information for {player.Name}.");
        return CharacterReader.FromCombatantInfo(combatant, player.Name, BuildHeroes.Find(player.Hero) ?? player.Hero);
    }

    private async Task<JsonObject?> CombatantInfoAsync(string reportCode, int fightId, int playerId,
        IProgress<string>? progress, CancellationToken ct)
    {
        if (library.HasRawFight(reportCode, fightId, playerId))
        {
            using var fight = await library.GetRawFightDocumentAsync(null, reportCode, fightId, playerId, progress, ct);
            if (!fight.RootElement.TryGetProperty(RawFightFile.Events, out var events) || events.ValueKind != JsonValueKind.Array) return null;
            foreach (var logEvent in events.EnumerateArray())
            {
                if (logEvent.ValueKind == JsonValueKind.Object
                    && logEvent.TryGetProperty(RawFightFile.EventType, out var type) && type.ValueEquals(RawFightFile.CombatantInfo)
                    && logEvent.TryGetProperty(RawFightFile.EventSourceId, out var source) && source.ValueKind == JsonValueKind.Number
                    && source.TryGetInt32(out var id) && id == playerId)
                {
                    return JsonNode.Parse(logEvent.GetRawText())!.AsObject();
                }
            }
            return null;
        }
        var client = await settings.CreateClientAsync(ct)
            ?? throw new FellowshipLogsException("Sign in with FellowshipLogs to import characters.");
        progress?.Report("Reading the character from FellowshipLogs");
        return await client.GetCombatantInfoAsync(reportCode, fightId, playerId, ct);
    }
}
