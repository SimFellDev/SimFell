using System.Text.Json;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

public static class WholeFight
{
    public static JsonDocument ToDungeonFight(ReadOnlyMemory<byte> wholeFight)
    {
        var head = RawFightHead.Read(wholeFight.Span);
        var fight = head["fight"];
        if (fight.IsNull) throw new ArgumentException("The raw fight has no fight.");
        if (!head["master_data"]["actors"].IsArray) throw new ArgumentException("The raw fight has no actors.");
        if (head.EventsStart < 0) throw new ArgumentException("The raw fight has no events.");
        var players = fight["friendlyPlayers"].Items.Select(p => (int)Num(p)).ToHashSet();
        var creatureOf = fight["enemyNPCs"].Items.ToDictionary(n => (int)Num(n["id"]), n => Int(n["gameID"]) ?? 0);
        var names = head["master_data"]["actors"].Items.ToDictionary(a => (int)Num(a["id"]), a => Str(a["name"]));

        var contacts = new Dictionary<(int Id, int Instance), (double First, double X, double Y, double Last)>();
        var deaths = new List<(int Id, int Instance, double Timestamp)>();
        JsonDocument? start = null;
        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            switch (e.Type)
            {
                case RawEventType.DungeonStart when start == null:
                    start = JsonDocument.Parse(wholeFight[e.Start..(e.Start + e.Length)]);
                    break;
                case RawEventType.Death when e.TargetId is { } dead && creatureOf.ContainsKey(dead):
                    deaths.Add((dead, e.TargetInstance, e.Timestamp));
                    break;
                case RawEventType.Damage when e.SourceId is { } source && e.TargetId is { } target:
                    if (players.Contains(source) && creatureOf.ContainsKey(target)) Contact(target, e.TargetInstance, e.TargetResources, e.Timestamp);
                    else if (players.Contains(target) && creatureOf.ContainsKey(source)) Contact(source, e.SourceInstance, e.SourceResources, e.Timestamp);
                    break;
            }
        });

        void Contact(int id, int instance, RawUnitResources enemy, double t)
        {
            var key = (id, instance);
            if (contacts.TryGetValue(key, out var known))
            {
                if (t >= known.First)
                {
                    contacts[key] = known with { Last = Math.Max(known.Last, t) };
                    return;
                }
            }
            if (!enemy.HasPosition) return;
            contacts[key] = (t, enemy.PositionX, enemy.PositionY, Math.Max(known.Last, t));
        }

        using var _ = start;
        var started = new RawFightValue(start?.RootElement ?? default);
        var difficultyLevel = Int(fight["difficultyLevel"]) ?? Int(started["level"])
            ?? throw new ArgumentException("The fight has no difficulty level or dungeonstart event.");
        var zoneId = Int(fight["gameZone"]["id"]) ?? Int(started["encounterID"])
            ?? throw new ArgumentException("The fight has no game zone or dungeonstart event.");
        var zoneName = fight["gameZone"]["name"].IsNull ? Str(started["name"]) : Str(fight["gameZone"]["name"]);

        var output = new MemoryStream();
        using (var w = new Utf8JsonWriter(output))
        {
            w.WriteStartObject();
            w.WriteString("report_code", Str(head["report_code"]));
            w.WriteNumber("report_start_time", Num(head["report_start_time"]));
            w.WriteNull("log_version");
            w.WriteStartObject("fight");
            w.WriteNumber("id", Num(fight["id"]));
            w.WriteString("name", Str(fight["name"]));
            w.WriteNumber("startTime", Num(fight["startTime"]));
            w.WriteNumber("endTime", Num(fight["endTime"]));
            w.WriteNumber("difficultyLevel", difficultyLevel);
            if (Int(started["gameMode"]) is { } gameMode) w.WriteNumber("gameMode", gameMode);
            w.WriteStartObject("gameZone");
            w.WriteNumber("id", zoneId);
            w.WriteString("name", zoneName);
            w.WriteEndObject();
            w.WriteStartArray("enemyNPCs");
            foreach (var (id, gameId) in creatureOf)
            {
                w.WriteStartObject();
                w.WriteNumber("id", id);
                w.WriteNumber("gameID", gameId);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
            w.WriteStartArray("affixes");
            foreach (var affix in started["affixes"].Items) affix.Element.WriteTo(w);
            w.WriteEndArray();
            w.WriteStartArray("enemy_deaths");
            foreach (var (id, instance, timestamp) in deaths)
            {
                w.WriteStartObject();
                w.WriteNumber("id", id);
                w.WriteNumber("instance", instance);
                w.WriteNumber("gameID", creatureOf[id]);
                w.WriteString("name", names.GetValueOrDefault(id, ""));
                w.WriteNumber("timestamp", timestamp);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteNull("contact_player");
            w.WriteStartArray("enemy_contacts");
            foreach (var (key, c) in contacts.OrderBy(c => c.Value.First))
            {
                w.WriteStartObject();
                w.WriteNumber("id", key.Id);
                w.WriteNumber("instance", key.Instance);
                w.WriteNumber("first", c.First);
                w.WriteNumber("x", c.X);
                w.WriteNumber("y", c.Y);
                w.WriteNumber("last", c.Last);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        return JsonDocument.Parse(output.ToArray());
    }
}
