using System.Buffers.Text;
using System.Text.Json;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Tests.EnemyAccuracy;

/// <summary>
/// The log's side of the measure, from one whole-fight file (<see cref="Read"/>):
/// <list type="bullet">
/// <item>An enemy is an NPC actor's instance; its creature is the actor's gameID (0 for the Environment). A member is a
/// player of <see cref="FightParty"/>, with its hero record's role (<see cref="GameHeroData"/>). A player with no
/// <c>combatantinfo</c> (the hero <c>Unknown</c>) is no member, and its hits are left out.</item>
/// <item>An instance's first event is its first damage event with a member, either way, or its first <c>begincast</c> or
/// <c>cast</c> at a member. Its time in combat runs from there to its <c>death</c>, or to its last damage event with a
/// member.</item>
/// <item>A cast is a <c>cast</c> event of an instance in combat that is not <c>fake</c>. A <c>begincast</c> completes with
/// the instance's next <c>cast</c> of the ability. It is stopped by an <c>interrupt</c> on the instance naming the
/// ability (<c>extraAbilityGameID</c>), by the player's role, or by the instance's next <c>begincast</c>. A cast in
/// progress at the instance's death is neither.</item>
/// <item>A hit is a <c>damage</c> event of an NPC on a member. Its row is its creature's slot of the log ID
/// (<see cref="EnemySlotMap"/>), or the log ID for no slot. A hit of hit type 1 (Hit) with an
/// <c>unmitigatedAmount</c> is a sample of the ability's hit size, periodic with <c>tick</c>. A hit with no
/// <c>unmitigatedAmount</c> (a miss, dodge or parry) counts the median of the row's hit size in the fight in its
/// unmitigated damage, so the damage is the enemies' whatever the members avoid.</item>
/// <item>A cast's hits are an instance's hits of the ability that are not periodic, within
/// <see cref="CastHitMilliseconds"/> of the first of them.</item>
/// </list>
/// </summary>
public sealed class EnemyLog
{
    /// <summary>The most milliseconds from a cast's first hit to its last: a source's hits within 100 ms are one cast's.</summary>
    public const double CastHitMilliseconds = 100;

    /// <summary>The log's <c>hitType</c> of a hit that lands in full (<see cref="RawHitType"/> Hit).</summary>
    public const int HitTypeHit = 1;

    /// <summary>The <c>dungeonstart</c> event's <c>name</c>.</summary>
    public string Dungeon { get; private set; } = "";

    /// <summary>The <c>dungeonstart</c> event's <c>level</c>: the game's difficulty number.</summary>
    public int Level { get; private set; }

    /// <summary>The members by actor ID, in the party's order, with their hero and role.</summary>
    public IReadOnlyList<(int ActorId, string Name, string Hero, Role Role)> Members { get; private init; } = [];

    public EnemySideTally Side { get; } = new();

    /// <summary>Each log ID's hits, <see cref="EnemyAbilityTally.Taken"/> and role hits, over every NPC source.</summary>
    public Dictionary<int, EnemyAbilityTally> ByLogId { get; } = [];

    /// <summary>The log's side of a whole-fight file's UTF-8 JSON.</summary>
    public static EnemyLog Read(ReadOnlyMemory<byte> wholeFight)
    {
        var head = RawFightHead.Read(wholeFight.Span);
        var fight = head["fight"];
        double start = Num(fight["startTime"]), end = Num(fight["endTime"]);
        var players = fight["friendlyPlayers"].Items.Select(p => (int)Num(p)).ToHashSet();
        var actors = head["master_data"]["actors"].Items.ToDictionary(a => (int)Num(a["id"]), a => (Type: Str(a["type"]), GameId: Int(a["gameID"]) ?? 0, Name: Str(a["name"])));
        var abilities = new Dictionary<int, (string Name, int Type)>();
        foreach (var a in head["master_data"]["abilities"].Items) abilities.TryAdd(Int(a["gameID"]) ?? 0, (Str(a["name"]), AbilityType(a["type"])));
        var members = FightParty.Read(wholeFight).Members
            .Select(m => (m.ActorId, m.Name, m.Hero, Role: GameHeroData.ByName(m.Hero)?.Role))
            .Where(m => m.Role != null)
            .Select(m => (m.ActorId, m.Name, m.Hero, Role: m.Role!.Value))
            .ToList();
        var memberIndex = members.Select((m, i) => (m.ActorId, i)).ToDictionary(x => x.ActorId, x => x.i);

        string dungeon = "";
        int level = 0;
        var log = new EnemyLog { Members = members };
        log.Side.Seconds = (end - start) / 1000;
        var instances = new Dictionary<(int, int), Instance>();
        var span = wholeFight;

        bool IsNpc(int? id) => id is { } a && !players.Contains(a) && actors.TryGetValue(a, out var actor) && actor.Type == "NPC";
        Instance InstanceOf(int actor, int instance)
        {
            if (!instances.TryGetValue((actor, instance), out var i))
            {
                var (_, gameId, name) = actors[actor];
                instances[(actor, instance)] = i = new Instance(gameId, log.Side.Creature(gameId, name));
            }
            return i;
        }
        EnemyAbilityTally Row(Instance instance, int logId)
        {
            var slot = EnemySlotMap.SlotOf(instance.GameId, logId);
            int row = slot?.AbilityId ?? logId;
            if (instance.Creature.Abilities.TryGetValue(row, out var tally)) return tally;
            var (name, type) = abilities.GetValueOrDefault(row, abilities.GetValueOrDefault(logId, ($"Ability {row}", 0)));
            tally = instance.Creature.Ability(row, slot?.AbilityName ?? name);
            tally.HasSlot = slot != null;
            tally.Class = slot != null ? EnemySlotMap.ClassOf(slot) : type == PhysicalAbilityType ? EnemyDamageClass.Physical : EnemyDamageClass.Magic;
            return tally;
        }

        RawEvents.ForEach(wholeFight, head.EventsStart, (in RawEvent e) =>
        {
            switch (e.Type)
            {
                case RawEventType.DungeonStart when dungeon.Length == 0:
                    using (var document = JsonDocument.Parse(span[e.Start..(e.Start + e.Length)]))
                    {
                        var started = new RawFightValue(document.RootElement);
                        dungeon = Str(started["name"]);
                        level = Int(started["level"]) ?? 0;
                    }
                    break;
                case RawEventType.Damage when IsNpc(e.SourceId) && e.TargetId is { } target && memberIndex.TryGetValue(target, out int member):
                {
                    var instance = InstanceOf(e.SourceId!.Value, e.SourceInstance);
                    instance.Contact(e.Timestamp);
                    int logId = (int)e.AbilityGameId;
                    var row = Row(instance, logId);
                    int role = (int)members[member].Role;
                    double taken = Number(e.Amount, span.Span) + Number(e.Absorbed, span.Span);
                    Count(row, role, taken);
                    if (!log.ByLogId.TryGetValue(logId, out var byId)) log.ByLogId[logId] = byId = new EnemyAbilityTally { Name = abilities.GetValueOrDefault(logId).Name ?? "" };
                    Count(byId, role, taken);
                    if (!e.UnmitigatedAmount.IsNone)
                    {
                        double unmitigated = Number(e.UnmitigatedAmount, span.Span);
                        row.RoleUnmitigated[role] += unmitigated;
                        if (e.HitType == HitTypeHit) (e.Tick ? row.PeriodicHits : row.DirectHits).Add(unmitigated);
                    }
                    else instance.Avoided(row, e.Tick)[role]++;
                    if (!e.Tick) instance.Hit(row, e.Timestamp, member);
                    break;
                }
                case RawEventType.Damage when IsNpc(e.TargetId) && e.SourceId is { } source && memberIndex.ContainsKey(source):
                    InstanceOf(e.TargetId!.Value, e.TargetInstance).Contact(e.Timestamp);
                    break;
                case RawEventType.Cast when !e.Fake && IsNpc(e.SourceId):
                {
                    var instance = InstanceOf(e.SourceId!.Value, e.SourceInstance);
                    if (e.TargetId is { } target && memberIndex.ContainsKey(target)) instance.Enter(e.Timestamp);
                    if (!instance.InCombat) break;
                    instance.Cast(Row(instance, (int)e.AbilityGameId), e.Timestamp);
                    break;
                }
                case RawEventType.BeginCast when IsNpc(e.SourceId):
                {
                    var instance = InstanceOf(e.SourceId!.Value, e.SourceInstance);
                    if (e.TargetId is { } target && memberIndex.ContainsKey(target)) instance.Enter(e.Timestamp);
                    if (!instance.InCombat) break;
                    instance.Begin(Row(instance, (int)e.AbilityGameId), e.Timestamp);
                    break;
                }
                case RawEventType.Other when e.TypeText.Of(span.Span).SequenceEqual("\"interrupt\""u8)
                                             && IsNpc(e.TargetId) && e.SourceId is { } source && memberIndex.TryGetValue(source, out int by):
                {
                    var instance = InstanceOf(e.TargetId!.Value, e.TargetInstance);
                    int logId = (int)Number(e.ExtraAbilityGameId, span.Span);
                    instance.Interrupted(EnemySlotMap.RowOf(instance.GameId, logId), e.Timestamp, members[by].Role == Role.Dps);
                    break;
                }
                case RawEventType.Death when IsNpc(e.TargetId):
                    InstanceOf(e.TargetId!.Value, e.TargetInstance).Died(e.Timestamp);
                    break;
            }
        });

        foreach (var instance in instances.Values) instance.End();
        log.Dungeon = dungeon;
        log.Level = level;
        return log;
    }

    /// <summary>The master data's ability <c>type</c> of a physical ability (<c>1</c>); every other type is magic.</summary>
    public const int PhysicalAbilityType = 1;

    /// <summary>
    /// The master data's ability <c>type</c>: the whole-fight files have it as a string (<c>"type":"1"</c> for Peck, 1002137,
    /// <c>"1024"</c> for Celestial Burst, 457), a number in the text. 0 for none.
    /// </summary>
    internal static int AbilityType(RawFightValue type) =>
        type.Element.ValueKind == JsonValueKind.String && int.TryParse(type.Element.GetString(), out int parsed) ? parsed : (int)Num(type);

    private static void Count(EnemyAbilityTally tally, int role, double taken)
    {
        tally.Hits++;
        tally.RoleHits[role]++;
        tally.Taken += taken;
    }

    private static double Number(RawSlice value, ReadOnlySpan<byte> raw) =>
        value.Token == JsonTokenType.Number && Utf8Parser.TryParse(value.Of(raw), out double d, out _) ? d : 0;

    /// <summary>The median of <paramref name="values"/> by nearest rank (the value at index n / 2 of the sorted values); 0 for none.</summary>
    public static double Median(IReadOnlyList<double> values) => Percentile(values, 0.5);

    /// <summary>The value at index ⌊n × <paramref name="share"/>⌋ of the sorted values (nearest rank, as variance.cs); 0 for none.</summary>
    public static double Percentile(IReadOnlyList<double> values, double share)
    {
        if (values.Count == 0) return 0;
        var sorted = values.Order().ToList();
        return sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * share))];
    }

    /// <summary>One enemy instance as the log is read.</summary>
    private sealed class Instance(int gameId, EnemyCreatureTally creature)
    {
        public readonly int GameId = gameId;
        public readonly EnemyCreatureTally Creature = creature;
        private double _first = double.NaN, _lastContact = double.NaN, _death = double.NaN;
        private readonly Dictionary<EnemyAbilityTally, double> _lastCast = new(ReferenceEqualityComparer.Instance);
        private EnemyAbilityTally? _open;
        private double _openAt;
        private readonly Dictionary<EnemyAbilityTally, (double Start, int Members)> _groups = new(ReferenceEqualityComparer.Instance);
        private readonly Dictionary<(EnemyAbilityTally, bool), long[]> _avoided = [];

        public bool InCombat => !double.IsNaN(_first) && double.IsNaN(_death);

        public void Enter(double t)
        {
            if (double.IsNaN(_first)) _first = t;
        }

        public void Contact(double t)
        {
            Enter(t);
            _lastContact = t;
        }

        public void Cast(EnemyAbilityTally row, double t)
        {
            row.Casts++;
            if (_lastCast.TryGetValue(row, out double last)) row.Intervals.Add((t - last) / 1000);
            else row.FirstCasts.Add((t - _first) / 1000);
            _lastCast[row] = t;
            if (ReferenceEquals(_open, row))
            {
                row.Begun++;
                _open = null;
            }
        }

        public void Begin(EnemyAbilityTally row, double t)
        {
            if (_open != null) Stop(_open, t, dps: false);
            _open = row;
            _openAt = t;
        }

        public void Interrupted(int rowId, double t, bool dps)
        {
            if (_open == null || !Creature.Abilities.TryGetValue(rowId, out var row) || !ReferenceEquals(row, _open)) return;
            Stop(row, t, dps);
        }

        private void Stop(EnemyAbilityTally row, double t, bool dps)
        {
            row.Begun++;
            row.Stopped++;
            if (dps)
            {
                row.DpsStopped++;
                row.DpsStopSeconds.Add((t - _openAt) / 1000);
            }
            _open = null;
        }

        public void Died(double t)
        {
            if (!double.IsNaN(_death)) return;
            _death = t;
            _open = null;
        }

        public long[] Avoided(EnemyAbilityTally row, bool periodic)
        {
            if (!_avoided.TryGetValue((row, periodic), out var counts)) _avoided[(row, periodic)] = counts = new long[EnemyAbilityTally.RoleCount];
            return counts;
        }

        public void Hit(EnemyAbilityTally row, double t, int member)
        {
            if (_groups.TryGetValue(row, out var group) && t - group.Start <= CastHitMilliseconds)
            {
                _groups[row] = group with { Members = group.Members | 1 << member };
                return;
            }
            if (_groups.ContainsKey(row)) Close(row, group.Members);
            _groups[row] = (t, 1 << member);
        }

        private static void Close(EnemyAbilityTally row, int members)
        {
            row.HitCasts++;
            row.HitCastMembers += System.Numerics.BitOperations.PopCount((uint)members);
        }

        // The fight's end: the open casts are dropped, the hit groups close, the avoided hits count the row's median hit,
        // and the instance's time in combat goes to its creature.
        public void End()
        {
            foreach (var (row, group) in _groups) Close(row, group.Members);
            _groups.Clear();
            foreach (var ((row, periodic), counts) in _avoided)
            {
                double median = Median(periodic ? row.PeriodicHits : row.DirectHits);
                for (int r = 0; r < counts.Length; r++) row.RoleUnmitigated[r] += counts[r] * median;
            }
            if (double.IsNaN(_first)) return;
            double exit = !double.IsNaN(_death) ? _death : !double.IsNaN(_lastContact) ? _lastContact : _first;
            Creature.Seconds += Math.Max(0, exit - _first) / 1000;
        }
    }
}
