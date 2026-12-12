using System.Text.Json;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

public static class WholeFight
{
    public static JsonDocument ToDungeonFight(ReadOnlyMemory<byte> wholeFight)
    {
        var head = RawFightHead.Read(wholeFight.Span);
        var fight = head[RawFightFile.Fight];
        if (fight.IsNull) throw new ArgumentException("The raw fight has no fight.");
        if (!head[RawFightFile.MasterData][FellowshipLogsFields.Actors].IsArray) throw new ArgumentException("The raw fight has no actors.");
        if (head.EventsStart < 0) throw new ArgumentException("The raw fight has no events.");
        var players = fight[FellowshipLogsFields.FriendlyPlayers].Items.Select(p => (int)Num(p)).ToHashSet();
        var creatureOf = fight[FellowshipLogsFields.EnemyNpcs].Items.ToDictionary(n => (int)Num(n[FellowshipLogsFields.Id]), n => Int(n[FellowshipLogsFields.GameId]) ?? 0);
        var names = head[RawFightFile.MasterData][FellowshipLogsFields.Actors].Items.ToDictionary(a => (int)Num(a[FellowshipLogsFields.Id]), a => Str(a[FellowshipLogsFields.Name]));

        var contacts = new Dictionary<EnemyInstance, EnemyContact>();
        var deaths = new List<EnemyDeath>();
        JsonDocument? start = null;
        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            switch (e.Type)
            {
                case RawEventType.DungeonStart when start == null:
                    start = JsonDocument.Parse(wholeFight[e.Start..(e.Start + e.Length)]);
                    break;
                case RawEventType.Death when e.TargetId is { } dead && creatureOf.ContainsKey(dead):
                    deaths.Add(new EnemyDeath(dead, e.TargetInstance, e.Timestamp));
                    break;
                case RawEventType.Damage when e.SourceId is { } source && e.TargetId is { } target:
                    if (players.Contains(source) && creatureOf.ContainsKey(target)) Contact(target, e.TargetInstance, e.TargetResources, e.Timestamp);
                    else if (players.Contains(target) && creatureOf.ContainsKey(source)) Contact(source, e.SourceInstance, e.SourceResources, e.Timestamp);
                    break;
            }
        });

        void Contact(int id, int instance, RawUnitResources enemy, double timestamp)
        {
            var key = new EnemyInstance(id, instance);
            if (contacts.TryGetValue(key, out var known))
            {
                if (timestamp >= known.First)
                {
                    contacts[key] = known with { Last = Math.Max(known.Last, timestamp) };
                    return;
                }
            }
            if (!enemy.HasPosition) return;
            contacts[key] = new EnemyContact(timestamp, enemy.PositionX, enemy.PositionY, Math.Max(known.Last, timestamp));
        }

        using var _ = start;
        var started = new RawFightValue(start?.RootElement ?? default);
        var difficultyLevel = Int(fight[FellowshipLogsFields.DifficultyLevel]) ?? Int(started[FellowshipLogsFields.Level])
            ?? throw new ArgumentException("The fight has no difficulty level or dungeonstart event.");
        var zoneId = Int(fight[FellowshipLogsFields.GameZone][FellowshipLogsFields.Id]) ?? Int(started[FellowshipLogsFields.EncounterId])
            ?? throw new ArgumentException("The fight has no game zone or dungeonstart event.");
        var zoneName = fight[FellowshipLogsFields.GameZone][FellowshipLogsFields.Name].IsNull ? Str(started[FellowshipLogsFields.Name]) : Str(fight[FellowshipLogsFields.GameZone][FellowshipLogsFields.Name]);

        var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output))
        {
            writer.WriteStartObject();
            writer.WriteString(RawFightFile.ReportCode, Str(head[RawFightFile.ReportCode]));
            writer.WriteNumber(RawFightFile.ReportStartTime, Num(head[RawFightFile.ReportStartTime]));
            writer.WriteNull(RawFightFile.LogVersion);
            writer.WriteStartObject(RawFightFile.Fight);
            writer.WriteNumber(FellowshipLogsFields.Id, Num(fight[FellowshipLogsFields.Id]));
            writer.WriteString(FellowshipLogsFields.Name, Str(fight[FellowshipLogsFields.Name]));
            writer.WriteNumber(FellowshipLogsFields.StartTime, Num(fight[FellowshipLogsFields.StartTime]));
            writer.WriteNumber(FellowshipLogsFields.EndTime, Num(fight[FellowshipLogsFields.EndTime]));
            writer.WriteNumber(FellowshipLogsFields.DifficultyLevel, difficultyLevel);
            if (Int(started[FellowshipLogsFields.GameMode]) is { } gameMode) writer.WriteNumber(FellowshipLogsFields.GameMode, gameMode);
            writer.WriteStartObject(FellowshipLogsFields.GameZone);
            writer.WriteNumber(FellowshipLogsFields.Id, zoneId);
            writer.WriteString(FellowshipLogsFields.Name, zoneName);
            writer.WriteEndObject();
            writer.WriteStartArray(FellowshipLogsFields.EnemyNpcs);
            foreach (var (id, gameId) in creatureOf)
            {
                writer.WriteStartObject();
                writer.WriteNumber(FellowshipLogsFields.Id, id);
                writer.WriteNumber(FellowshipLogsFields.GameId, gameId);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
            writer.WriteStartArray(FellowshipLogsFields.Affixes);
            foreach (var affix in started[FellowshipLogsFields.Affixes].Items) affix.Element.WriteTo(writer);
            writer.WriteEndArray();
            writer.WriteStartArray(DungeonFightFile.EnemyDeaths);
            foreach (var (id, instance, timestamp) in deaths)
            {
                writer.WriteStartObject();
                writer.WriteNumber(FellowshipLogsFields.Id, id);
                writer.WriteNumber(FellowshipLogsFields.Instance, instance);
                writer.WriteNumber(FellowshipLogsFields.GameId, creatureOf[id]);
                writer.WriteString(FellowshipLogsFields.Name, names.GetValueOrDefault(id, ""));
                writer.WriteNumber(FellowshipLogsFields.Timestamp, timestamp);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteNull(DungeonFightFile.ContactPlayer);
            writer.WriteStartArray(DungeonFightFile.EnemyContacts);
            foreach (var (key, contact) in contacts.OrderBy(c => c.Value.First))
            {
                writer.WriteStartObject();
                writer.WriteNumber(FellowshipLogsFields.Id, key.Id);
                writer.WriteNumber(FellowshipLogsFields.Instance, key.Instance);
                writer.WriteNumber(DungeonFightFile.First, contact.First);
                writer.WriteNumber(FellowshipLogsFields.PositionX, contact.PositionX);
                writer.WriteNumber(FellowshipLogsFields.PositionY, contact.PositionY);
                writer.WriteNumber(DungeonFightFile.Last, contact.Last);
                writer.WriteEndObject();
            }
            writer.WriteEndArray();
            writer.WriteEndObject();
        }
        return JsonDocument.Parse(output.ToArray());
    }

    private readonly record struct EnemyContact(double First, double PositionX, double PositionY, double Last);

    private readonly record struct EnemyDeath(int Id, int Instance, double Timestamp);
}
