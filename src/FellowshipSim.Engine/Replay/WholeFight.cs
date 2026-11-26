using System.Text.Json;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

/// <summary>A whole-fight file: every party member's events of one fight (<see cref="FightParty"/>).</summary>
public static class WholeFight
{
    /// <summary>
    /// The document <see cref="DungeonReader.FromFight"/> reads, from a whole-fight file's UTF-8 JSON: its members are those
    /// of <c>FellowshipLogsReports.GetDungeonFightAsync</c>'s document, and <c>contact_player</c> is JSON null (the contacts
    /// are every party member's).
    /// <list type="bullet">
    /// <item><c>enemy_contacts</c>: each enemy instance's first damage event with any party member, dealt or taken, with the
    /// enemy's <c>x</c> and <c>y</c> there, and its last such event. An event with no enemy position starts no contact.</item>
    /// <item><c>enemy_deaths</c>: each <c>death</c> event on an enemy of the fight's <c>enemyNPCs</c>.</item>
    /// <item><c>fight.difficultyLevel</c> and <c>fight.gameZone</c>: the file's, or in a file with neither the
    /// <c>dungeonstart</c> event's <c>level</c> and its <c>encounterID</c> with its <c>name</c>. The <c>encounterID</c> is the
    /// dungeon's game data ID, the ID of a <c>gameZone</c> (Cithrel's Fall: 7 in both).</item>
    /// <item><c>affixes</c>: the <c>dungeonstart</c> event's.</item>
    /// </list>
    /// A file with no fight, actors or events, or with no difficulty level or zone, throws <see cref="ArgumentException"/>.
    /// </summary>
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
            contacts[key] = (t, enemy.X, enemy.Y, Math.Max(known.Last, t));
        }

        using var _ = start;
        var started = new RawFightValue(start?.RootElement ?? default);
        int difficultyLevel = Int(fight["difficultyLevel"]) ?? Int(started["level"])
            ?? throw new ArgumentException("The fight has no difficulty level or dungeonstart event.");
        int zoneId = Int(fight["gameZone"]["id"]) ?? Int(started["encounterID"])
            ?? throw new ArgumentException("The fight has no game zone or dungeonstart event.");
        string zoneName = fight["gameZone"]["name"].IsNull ? Str(started["name"]) : Str(fight["gameZone"]["name"]);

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
