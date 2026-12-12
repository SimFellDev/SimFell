using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Engine.Replay;

public static class ReplayScriptBuilder
{
    public const int HitTypeMiss = 0;
    public const int HitTypeDodge = 7;
    public const int HitTypeCrit = 2;
    public const int HitTypeGrievousCrit = 22;

    public const string EnvironmentActorName = "Environment";

    public const string Schema = FellowshipSim.Engine.Replay.ReplayScript.SchemaVersion;

    private const double HealthSampleStep = 0.01;

    private const double LoneCastBeforeBeginCastMs = 500;

    private const int LoneCastLookahead = 5;

    private const double MaxCastWindowMs = 6000;

    private const double LastSeenBeforeEndMs = 2000;

    public static IReadOnlyList<ReportPlayer> Players(ReadOnlySpan<byte> rawFight) => Players(RawFightHead.Read(rawFight));

    private static List<ReportPlayer> Players(RawFightHead raw)
    {
        var friendly = raw[RawFightFile.Fight][FellowshipLogsFields.FriendlyPlayers].Items.Select(x => (int)Num(x)).ToHashSet();
        return raw[RawFightFile.MasterData][FellowshipLogsFields.Actors].Items
            .Where(a => Str(a[FellowshipLogsFields.Type]) == LogActorTypes.Player && friendly.Contains((int)Num(a[FellowshipLogsFields.Id])))
            .Select(a => new ReportPlayer((int)Num(a[FellowshipLogsFields.Id]), a[FellowshipLogsFields.Name].IsNull ? "?" : Str(a[FellowshipLogsFields.Name]), Str(a[FellowshipLogsFields.SubType])))
            .ToList();
    }

    public static byte[] Build(ReadOnlyMemory<byte> rawFight, int playerId) => new Builder(rawFight, playerId).Build();

    public static byte[] Build(RawFightHolder rawFight, int playerId) => Build(rawFight.Take(), playerId);

    private enum KindOrder
    {
        EnemyArise = 0, EnemyHealth = 1, ExternalAura = 1, PlayerRevive = 1, MemberHealth = 1, MemberRevive = 1, CancelCast = 2, StopChannel = 3,
        BeginCast = 4, CompleteCast = 4, Cast = 4, PlayerDeath = 8, MemberDeath = 8, EnemyDemise = 9,
    }

    private enum Section { EnemyLifetimes, EnemyHealth, PlayerDeaths, PlayerActions, Auras, Members }

    private readonly record struct CommandEntry(double Time, KindOrder Order, Section Section, int Sequence, long Start, int Length);

    private sealed class EnemyLifetime(double firstSeen)
    {
        public double FirstSeen = firstSeen, LastSeen = firstSeen, MaxHp;
        public double? DeathAt;
    }

    private sealed class Builder
    {
        private const int LargeBufferBytes = 1 << 16;

        private const int TimeDigits = 3;

        private const int ResourceNameBytes = 16;

        private readonly ReadOnlyMemory<byte> _raw;
        private readonly int _playerId;
        private readonly RawFightHead _head;
        private double _f0, _fightEnd;

        private readonly Dictionary<int, RawFightValue> _actors = new();
        private readonly Dictionary<int, JsonEncodedText> _enemyNames = new();
        private readonly Dictionary<long, JsonEncodedText> _abilityNames = new();

        private readonly ScriptBuffer _commandBytes = new(LargeBufferBytes);
        private readonly List<CommandEntry> _commands = new();
        private readonly Utf8JsonWriter _command;
        private int _sequence;

        private readonly ScriptBuffer _damageBytes = new(LargeBufferBytes), _auraBytes = new(LargeBufferBytes), _resourceBytes = new(LargeBufferBytes);
        private readonly ScriptBuffer _channelBytes = new(), _ignoredBytes = new();
        private readonly Utf8JsonWriter _damage, _auras, _resources, _channels, _ignored;
        private readonly ScriptBuffer _takenBytes = new(LargeBufferBytes), _healBytes = new(LargeBufferBytes), _absorbBytes = new(), _absorbedBytes = new(LargeBufferBytes);
        private readonly Utf8JsonWriter _taken, _heals, _absorbs, _absorbed;

        private readonly HashSet<int> _players = new();
        private readonly HashSet<long> _memberAuraIds = new();
        private readonly HashSet<long> _memberEffectIds = new();
        private readonly ScriptBuffer _selfDamageBytes = new();
        private Utf8JsonWriter? _selfDamage;
        private readonly Dictionary<long, int> _abilityTypes = new();

        private readonly Dictionary<int, double> _memberFraction = new();
        private readonly HashSet<int> _deadMembers = new();

        private readonly List<EnemyInstance> _enemyOrder = new();
        private readonly Dictionary<EnemyInstance, EnemyLifetime> _lifetimes = new();

        private readonly Dictionary<EnemyInstance, double> _lastFraction = new();

        private static readonly HashSet<long> DamageTakenReductionLogIds = PartyBuffs.All
            .Where(b => b.Aura.Modifiers.Any(m => m.Type == StatType.IncomingDamageMultiplier && m.Value < 1))
            .Select(b => (long)b.LogId)
            .ToHashSet();
        private readonly HashSet<EnemyInstance> _damageTakenReduced = new();

        private bool _dead;

        private readonly List<RawEvent> _playerActions = new();

        private readonly List<JsonDocument> _combatantInfos = new();
        private bool _dungeonStarted;
        private RawSlice _affixes;
        private RawSlice _level;
        private int? _gameMode;
        private bool _writesDifficulty;

        private readonly List<ResourceSnapshot> _snapshot = new();

        public Builder(ReadOnlyMemory<byte> raw, int playerId)
        {
            _raw = raw;
            _playerId = playerId;
            _head = RawFightHead.Read(raw.Span);
            _command = new Utf8JsonWriter(_commandBytes);
            _damage = new Utf8JsonWriter(_damageBytes);
            _auras = new Utf8JsonWriter(_auraBytes);
            _resources = new Utf8JsonWriter(_resourceBytes);
            _channels = new Utf8JsonWriter(_channelBytes);
            _ignored = new Utf8JsonWriter(_ignoredBytes);
            _taken = new Utf8JsonWriter(_takenBytes);
            _heals = new Utf8JsonWriter(_healBytes);
            _absorbs = new Utf8JsonWriter(_absorbBytes);
            _absorbed = new Utf8JsonWriter(_absorbedBytes);
        }

        private ReadOnlySpan<byte> Raw => _raw.Span;

        private double Rel(double ts) => Math.Round((ts - _f0) / SimTime.MillisecondsPerSecond, TimeDigits);

        private bool IsEnemy(int? id) => id is { } enemyId && _enemyNames.ContainsKey(enemyId);

        private JsonEncodedText AbilityName(long id) =>
            _abilityNames.TryGetValue(id, out var name) ? name : JsonEncodedText.Encode($"ability_{id}");

        public byte[] Build()
        {
            var fight = _head[RawFightFile.Fight];
            if (fight.Element.ValueKind != JsonValueKind.Object) throw new ArgumentException("The raw fight has no fight.");
            _f0 = Num(fight[FellowshipLogsFields.StartTime]);
            _fightEnd = Num(fight[FellowshipLogsFields.EndTime]);
            if (!_head[RawFightFile.MasterData][FellowshipLogsFields.Actors].IsArray) throw new ArgumentException("The raw fight has no actors.");
            foreach (var actor in _head[RawFightFile.MasterData][FellowshipLogsFields.Actors].Items) _actors[(int)Num(actor[FellowshipLogsFields.Id])] = actor;
            foreach (var (id, actor) in _actors)
            {
                if (Str(actor[FellowshipLogsFields.Type]) == LogActorTypes.Npc && Str(actor[FellowshipLogsFields.Name]) != EnvironmentActorName) _enemyNames[id] = JsonEncodedText.Encode(Str(actor[FellowshipLogsFields.Name]));
            }
            foreach (var ability in _head[RawFightFile.MasterData][FellowshipLogsFields.Abilities].Items)
            {
                _abilityNames[(long)Num(ability[FellowshipLogsFields.GameId])] = JsonEncodedText.Encode(Str(ability[FellowshipLogsFields.Name]));
                if (int.TryParse(Str(ability[FellowshipLogsFields.Type]), NumberStyles.Integer, CultureInfo.InvariantCulture, out var type)) _abilityTypes[(long)Num(ability[FellowshipLogsFields.GameId])] = type;
            }
            foreach (var friendly in fight[FellowshipLogsFields.FriendlyPlayers].Items) _players.Add((int)Num(friendly));
            if (_actors.TryGetValue(_playerId, out var playerActor) && !playerActor[FellowshipLogsFields.SubType].IsNull
                && Core.Catalog.HasHero(Str(playerActor[FellowshipLogsFields.SubType])))
            {
                var playerHero = Core.Catalog.CreateHero(Str(playerActor[FellowshipLogsFields.SubType]));
                foreach (var aura in playerHero.MemberAuras) _memberAuraIds.Add(aura.LogId);
                foreach (var id in playerHero.MemberEffectLogIds) _memberEffectIds.Add(id);
                _writesDifficulty = playerHero.ReplayReadsDifficulty;
            }
            foreach (var logged in LogResources.All.Where(l => l.AtHitsTaken)) _hitResourceTypes.Add(logged.LogResourceType);
            if (_memberEffectIds.Count > 0)
            {
                _selfDamage = new Utf8JsonWriter(_selfDamageBytes);
                _selfDamage.WriteStartArray();
            }
            if (_head.EventsStart < 0) throw new ArgumentException("The raw fight has no events.");

            _damage.WriteStartArray();
            _auras.WriteStartArray();
            _resources.WriteStartArray();
            _channels.WriteStartArray();
            _ignored.WriteStartArray();
            _taken.WriteStartArray();
            _heals.WriteStartArray();
            _absorbs.WriteStartArray();
            _absorbed.WriteStartArray();
            ReadEvents();

            var combatantEvent = _combatantInfos.FirstOrDefault(c => Int(new RawFightValue(c.RootElement)[RawFightFile.EventSourceId]) == _playerId)
                ?? throw new ArgumentException($"Fight {Num(fight[FellowshipLogsFields.Id])} has no character information (combatantinfo) for player {_playerId}.");
            var combatant = (JsonObject)JsonNode.Parse(combatantEvent.RootElement.GetRawText())!;

            AddEnemyLifetimes(out var enemies);
            AddPlayerActions();

            _damage.WriteEndArray();
            _auras.WriteEndArray();
            _resources.WriteEndArray();
            _channels.WriteEndArray();
            _ignored.WriteEndArray();
            _taken.WriteEndArray();
            _heals.WriteEndArray();
            _absorbs.WriteEndArray();
            _absorbed.WriteEndArray();
            foreach (var writer in new[] { _damage, _auras, _resources, _channels, _ignored, _taken, _heals, _absorbs, _absorbed, _command }) writer.Flush();
            _selfDamage?.WriteEndArray();
            _selfDamage?.Flush();

            var head = Head(combatant, enemies);
            return Script(head);
        }

        private void ReadEvents()
        {
            var offset = _head.EventsStart;
            var reader = new Utf8JsonReader(Raw[offset..]);
            reader.Read();
            var atTimestamp = new List<EventSpan>();
            var timestamp = double.NegativeInfinity;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType is JsonTokenType.StartArray) reader.Skip();
                if (reader.TokenType != JsonTokenType.StartObject) continue;
                var rawEvent = RawEvent.Read(ref reader, offset);
                if (rawEvent.Timestamp < timestamp) throw new ArgumentException($"The raw fight's events are out of time order at timestamp {rawEvent.Timestamp}.");
                if (rawEvent.Timestamp != timestamp)
                {
                    atTimestamp.Clear();
                    timestamp = rawEvent.Timestamp;
                }
                var text = Raw.Slice(rawEvent.Start, rawEvent.Length);
                var seen = false;
                foreach (var (start, length) in atTimestamp)
                {
                    if (Raw.Slice(start, length).SequenceEqual(text))
                    {
                        seen = true;
                        break;
                    }
                }
                if (seen) continue;
                atTimestamp.Add(new EventSpan(rawEvent.Start, rawEvent.Length));
                Read(in rawEvent);
            }
        }

        private void Read(in RawEvent rawEvent)
        {
            switch (rawEvent.Type)
            {
                case RawEventType.CombatantInfo:
                    _combatantInfos.Add(JsonDocument.Parse(_raw.Slice(rawEvent.Start, rawEvent.Length)));
                    break;
                case RawEventType.DungeonStart when !_dungeonStarted:
                    _dungeonStarted = true;
                    _affixes = rawEvent.Affixes;
                    _level = rawEvent.Level;
                    _gameMode = rawEvent.GameMode;
                    break;
            }
            SeeEnemies(in rawEvent);
            SampleEnemyHealth(in rawEvent);
            FollowPlayerDeath(in rawEvent);
            FollowMembers(in rawEvent);
            AddHealthEvents(in rawEvent);
            if (_selfDamage != null) AddSelfDamage(in rawEvent);
            if (rawEvent.SourceId == _playerId && rawEvent.Type is RawEventType.BeginCast or RawEventType.Cast or RawEventType.BeginChannel or RawEventType.EndChannel)
            {
                _playerActions.Add(rawEvent);
            }
            AddAuraDamageResources(in rawEvent);
        }

        private void SeeEnemies(in RawEvent rawEvent)
        {
            See(rawEvent.SourceId, rawEvent.SourceInstance, rawEvent.Timestamp, in rawEvent.SourceResources);
            See(rawEvent.TargetId, rawEvent.TargetInstance, rawEvent.Timestamp, in rawEvent.TargetResources);
            if (rawEvent.Type == RawEventType.Death && IsEnemy(rawEvent.TargetId))
            {
                var lifetime = _lifetimes[new EnemyInstance(rawEvent.TargetId!.Value, rawEvent.TargetInstance)];
                lifetime.DeathAt ??= rawEvent.Timestamp;
            }
        }

        private void See(int? id, int instance, double ts, in RawUnitResources resources)
        {
            if (!IsEnemy(id)) return;
            var key = new EnemyInstance(id!.Value, instance);
            if (!_lifetimes.TryGetValue(key, out var lifetime))
            {
                _lifetimes[key] = lifetime = new EnemyLifetime(ts);
                _enemyOrder.Add(key);
            }
            lifetime.LastSeen = ts;
            if (resources.HasMaxHitPoints && resources.MaxHitPoints > 0) lifetime.MaxHp = Math.Max(lifetime.MaxHp, resources.MaxHitPoints);
        }

        private void AddEnemyLifetimes(out ScriptBuffer enemies)
        {
            enemies = new ScriptBuffer();
            using var writer = new Utf8JsonWriter(enemies);
            writer.WriteStartArray();
            foreach (var key in _enemyOrder)
            {
                var lifetime = _lifetimes[key];
                var died = lifetime.DeathAt.HasValue;
                var endT = lifetime.DeathAt ?? lifetime.LastSeen;
                var name = _enemyNames[key.Id];
                writer.WriteStartObject();
                writer.WriteNumber("id"u8, key.Id);
                writer.WriteNumber("instance"u8, key.Instance);
                writer.WriteString("name"u8, name);
                writer.WriteNumber("max_hp"u8, lifetime.MaxHp);
                writer.WriteNumber("arise_t"u8, Rel(lifetime.FirstSeen));
                writer.WriteNumber("demise_t"u8, Rel(endT));
                writer.WriteString("demise_reason"u8, (died ? EnemyRemovalReason.Death : EnemyRemovalReason.LastSeen).LogText());
                writer.WriteEndObject();

                var command = BeginCommand();
                command.WriteNumber("t"u8, Rel(lifetime.FirstSeen));
                command.WriteString("kind"u8, CommandKind.EnemyArise.LogText());
                WriteUnit(command, "enemy"u8, key.Id, key.Instance);
                command.WriteString("name"u8, name);
                command.WriteNumber("max_hp"u8, lifetime.MaxHp);
                EndCommand(Rel(lifetime.FirstSeen), KindOrder.EnemyArise, Section.EnemyLifetimes);
                if (died || endT < _fightEnd - LastSeenBeforeEndMs)
                {
                    command = BeginCommand();
                    command.WriteNumber("t"u8, Rel(endT));
                    command.WriteString("kind"u8, CommandKind.EnemyDemise.LogText());
                    WriteUnit(command, "enemy"u8, key.Id, key.Instance);
                    command.WriteString("reason"u8, (died ? EnemyRemovalReason.Death : EnemyRemovalReason.LastSeen).LogText());
                    EndCommand(Rel(endT), KindOrder.EnemyDemise, Section.EnemyLifetimes);
                }
            }
            writer.WriteEndArray();
        }

        private void SampleEnemyHealth(in RawEvent rawEvent)
        {
            SampleEnemyHealth(rawEvent.SourceId, rawEvent.SourceInstance, rawEvent.Timestamp, in rawEvent.SourceResources);
            SampleEnemyHealth(rawEvent.TargetId, rawEvent.TargetInstance, rawEvent.Timestamp, in rawEvent.TargetResources);
        }

        private void SampleEnemyHealth(int? id, int instance, double timestamp, in RawUnitResources res)
        {
            if (!IsEnemy(id)) return;
            if (!res.HasHitPoints || !res.HasMaxHitPoints || res.MaxHitPoints == 0) return;
            double hp = res.HitPoints, maxNow = res.MaxHitPoints;
            if (hp > maxNow) hp = 0;
            var key = new EnemyInstance(id!.Value, instance);
            var fraction = hp / maxNow;
            if (_lastFraction.TryGetValue(key, out var last) && Math.Abs(fraction - last) < HealthSampleStep) return;
            _lastFraction[key] = fraction;
            var time = Rel(timestamp);
            var command = BeginCommand();
            command.WriteNumber("t"u8, time);
            command.WriteString("kind"u8, CommandKind.EnemyHealth.LogText());
            WriteUnit(command, "enemy"u8, key.Id, key.Instance);
            command.WriteNumber("hp"u8, hp);
            command.WritePropertyName("max_hp"u8);
            res.MaxHitPointsText.WriteTo(command, Raw);
            EndCommand(time, KindOrder.EnemyHealth, Section.EnemyHealth);
        }

        private static bool Alive(in RawUnitResources resources) =>
            resources.HasHitPoints && resources.HasMaxHitPoints && resources.HitPoints > 0 && resources.HitPoints <= resources.MaxHitPoints;

        private void FollowPlayerDeath(in RawEvent rawEvent)
        {
            bool onPlayer = rawEvent.TargetId == _playerId, byPlayer = rawEvent.SourceId == _playerId;
            if (!_dead)
            {
                if (rawEvent.Type != RawEventType.Death || !onPlayer) return;
                _dead = true;
                AddMoment(Rel(rawEvent.Timestamp), CommandKind.PlayerDeath, KindOrder.PlayerDeath);
                return;
            }
            if ((rawEvent.Type == RawEventType.Resurrect && onPlayer) || (byPlayer && Alive(in rawEvent.SourceResources)) || (onPlayer && Alive(in rawEvent.TargetResources)))
            {
                _dead = false;
                AddMoment(Rel(rawEvent.Timestamp), CommandKind.PlayerRevive, KindOrder.PlayerRevive);
            }
        }

        private void AddMoment(double time, CommandKind kind, KindOrder order)
        {
            var command = BeginCommand();
            command.WriteNumber("t"u8, time);
            command.WriteString("kind"u8, kind.LogText());
            EndCommand(time, order, Section.PlayerDeaths);
        }

        private bool IsMember(int? id) => id is { } memberId && memberId != _playerId && _players.Contains(memberId);

        private void FollowMembers(in RawEvent rawEvent)
        {
            if (IsMember(rawEvent.TargetId) && rawEvent.Type == RawEventType.Death && _deadMembers.Add(rawEvent.TargetId!.Value))
            {
                AddMemberMoment(Rel(rawEvent.Timestamp), rawEvent.TargetId.Value, CommandKind.MemberDeath, KindOrder.MemberDeath);
                return;
            }
            FollowMember(rawEvent.SourceId, in rawEvent.SourceResources, rawEvent.Timestamp, resurrected: false);
            FollowMember(rawEvent.TargetId, in rawEvent.TargetResources, rawEvent.Timestamp, rawEvent.Type == RawEventType.Resurrect);
        }

        private void FollowMember(int? id, in RawUnitResources resources, double timestamp, bool resurrected)
        {
            if (!IsMember(id)) return;
            var member = id!.Value;
            if (_deadMembers.Contains(member))
            {
                if (!resurrected && !Alive(in resources)) return;
                _deadMembers.Remove(member);
                _memberFraction.Remove(member);
                AddMemberMoment(Rel(timestamp), member, CommandKind.MemberRevive, KindOrder.MemberRevive);
            }
            if (!Alive(in resources)) return;
            var fraction = resources.HitPoints / resources.MaxHitPoints;
            if (_memberFraction.TryGetValue(member, out var last) && Math.Abs(fraction - last) < HealthSampleStep) return;
            _memberFraction[member] = fraction;
            var time = Rel(timestamp);
            var command = BeginCommand();
            command.WriteNumber("t"u8, time);
            command.WriteString("kind"u8, CommandKind.MemberHealth.LogText());
            command.WriteNumber("member"u8, member);
            command.WriteNumber("hp"u8, resources.HitPoints);
            command.WritePropertyName("max_hp"u8);
            resources.MaxHitPointsText.WriteTo(command, Raw);
            EndCommand(time, KindOrder.MemberHealth, Section.Members);
        }

        private void AddMemberMoment(double time, int member, CommandKind kind, KindOrder order)
        {
            var command = BeginCommand();
            command.WriteNumber("t"u8, time);
            command.WriteString("kind"u8, kind.LogText());
            command.WriteNumber("member"u8, member);
            EndCommand(time, order, Section.Members);
        }

        private void AddHealthEvents(in RawEvent rawEvent)
        {
            int? src = rawEvent.SourceId, tgt = rawEvent.TargetId;
            bool byPlayer = src == _playerId, onPlayer = tgt == _playerId;
            if (!byPlayer && !onPlayer) return;
            FollowPlayerAbsorb(in rawEvent, onPlayer);
        }

        private double? _playerAbsorb, _playerAbsorbBefore;

        private void FollowPlayerAbsorb(in RawEvent rawEvent, bool onPlayer)
        {
            _playerAbsorbBefore = _playerAbsorb;
            ref readonly var resources = ref onPlayer ? ref rawEvent.TargetResources : ref rawEvent.SourceResources;
            if (_hitResourceTypes.Count > 0)
            {
                foreach (var (type, share) in _hitResourceShares) _hitResourceSharesBefore[type] = share;
                _hitResourceSharesNow.Clear();
                ReadShares(in resources, _hitResourceSharesNow);
            }
            WriteHealthEvent(in rawEvent, onPlayer);
            if (rawEvent.Type == RawEventType.Cast && rawEvent.SourceId is { } caster && !_players.Contains(caster)) return;
            if (resources.HasAbsorb) _playerAbsorb = resources.Absorb;
            foreach (var (type, share) in _hitResourceSharesNow) _hitResourceShares[type] = share;
        }

        private readonly HashSet<int> _hitResourceTypes = new();
        private readonly Dictionary<int, double> _hitResourceSharesNow = new(), _hitResourceSharesBefore = new(), _hitResourceShares = new();

        private void ReadShares(in RawUnitResources resources, Dictionary<int, double> into)
        {
            if (resources.Resources.IsNone) return;
            var slice = resources.Resources;
            var reader = new Utf8JsonReader(slice.Of(Raw));
            reader.Read();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType != JsonTokenType.StartObject)
                {
                    if (reader.TokenType == JsonTokenType.StartArray) reader.Skip();
                    continue;
                }
                int? type = null;
                double amount = 0, max = 0;
                while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                {
                    if (reader.ValueTextEquals("type"u8)) { reader.Read(); type = RawEvent.Int(ref reader); }
                    else if (reader.ValueTextEquals("amount"u8)) { reader.Read(); if (reader.TokenType == JsonTokenType.Number) amount = reader.GetDouble(); }
                    else if (reader.ValueTextEquals("max"u8)) { reader.Read(); if (reader.TokenType == JsonTokenType.Number) max = reader.GetDouble(); }
                    else reader.Read();
                    if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray) reader.Skip();
                }
                if (type is { } resourceType && max > 0 && _hitResourceTypes.Contains(resourceType)) into[resourceType] = amount / max;
            }
        }

        private static void WriteShares(Utf8JsonWriter writer, ReadOnlySpan<byte> name, Dictionary<int, double> shares)
        {
            if (shares.Count == 0) return;
            writer.WriteStartObject(name);
            foreach (var (type, share) in shares) writer.WriteNumber(type.ToString(CultureInfo.InvariantCulture), share);
            writer.WriteEndObject();
        }

        private void WriteHealthEvent(in RawEvent rawEvent, bool onPlayer)
        {
            var src = rawEvent.SourceId;
            switch (rawEvent.Type)
            {
                case RawEventType.Damage when onPlayer && src is { } source && !_players.Contains(source):
                    WriteHitTaken(in rawEvent);
                    break;
                case RawEventType.Damage when onPlayer && src is { } source && !_memberEffectIds.Contains((int)rawEvent.AbilityGameId):
                    WriteHitTaken(in rawEvent, fromPlayer: true);
                    break;
                case RawEventType.Heal:
                    WriteHeal(in rawEvent);
                    break;
                case RawEventType.Absorbed:
                    WriteAbsorbed(in rawEvent);
                    break;
                case RawEventType.ApplyBuff or RawEventType.RefreshBuff or RawEventType.RemoveBuff when !rawEvent.Absorb.IsNone || IsAbsorbAura(in rawEvent):
                    WriteAbsorbAura(in rawEvent);
                    break;
            }
        }

        private readonly HashSet<AbsorbAura> _absorbAuras = new();

        private bool IsAbsorbAura(in RawEvent rawEvent) => _absorbAuras.Contains(new AbsorbAura((long)rawEvent.AbilityGameId, rawEvent.SourceId, rawEvent.TargetId));

        private void WriteHitTaken(in RawEvent rawEvent, bool fromPlayer = false)
        {
            var gid = (long)rawEvent.AbilityGameId;
            var writer = _taken;
            writer.WriteStartObject();
            writer.WriteNumber("t"u8, Rel(rawEvent.Timestamp));
            writer.WriteNumber("ability_id"u8, gid);
            writer.WriteString("ability_name"u8, AbilityName(gid));
            WriteUnit(writer, "source"u8, rawEvent.SourceId, rawEvent.SourceInstance);
            if (_abilityTypes.TryGetValue(gid, out var type)) writer.WriteNumber("ability_type"u8, type);
            else writer.WriteNull("ability_type"u8);
            WriteOrZero(writer, "unmitigated"u8, rawEvent.UnmitigatedAmount);
            WriteOrZero(writer, "amount"u8, rawEvent.Amount);
            WriteOrZero(writer, "mitigated"u8, rawEvent.Mitigated);
            WriteOrZero(writer, "absorbed"u8, rawEvent.Absorbed);
            WriteOrZero(writer, "blocked"u8, rawEvent.Blocked);
            WriteOrZero(writer, "overkill"u8, rawEvent.Overkill);
            writer.WritePropertyName("hit_type"u8);
            rawEvent.HitTypeText.WriteTo(writer, Raw);
            writer.WriteBoolean("tick"u8, rawEvent.Tick);
            WriteHealth(writer, in rawEvent.TargetResources);
            if (rawEvent.TargetResources.HasAbsorb) writer.WriteNumber("absorb_left"u8, rawEvent.TargetResources.Absorb);
            if (_playerAbsorbBefore is { } before) writer.WriteNumber("absorb_before"u8, before);
            WriteShares(writer, "resource_shares"u8, _hitResourceSharesNow);
            WriteShares(writer, "resource_shares_before"u8, _hitResourceSharesBefore);
            if (fromPlayer) writer.WriteBoolean("from_player"u8, true);
            if (fromPlayer && rawEvent.UnmitigatedAmount.IsNone && rawEvent.Absorbed.IsNone) writer.WriteBoolean("mitigation_unlogged"u8, true);
            writer.WriteEndObject();
        }

        private void WriteHeal(in RawEvent rawEvent)
        {
            var gid = (long)rawEvent.AbilityGameId;
            var writer = _heals;
            writer.WriteStartObject();
            writer.WriteNumber("t"u8, Rel(rawEvent.Timestamp));
            writer.WriteNumber("ability_id"u8, gid);
            writer.WriteString("ability_name"u8, AbilityName(gid));
            writer.WriteNumber("source"u8, rawEvent.SourceId ?? -1);
            writer.WriteNumber("target"u8, rawEvent.TargetId ?? -1);
            WriteOrZero(writer, "amount"u8, rawEvent.Amount);
            WriteOrZero(writer, "overheal"u8, rawEvent.Overheal);
            writer.WritePropertyName("hit_type"u8);
            rawEvent.HitTypeText.WriteTo(writer, Raw);
            writer.WriteBoolean("tick"u8, rawEvent.Tick);
            WriteHealth(writer, in rawEvent.TargetResources);
            writer.WriteEndObject();
        }

        private void WriteAbsorbAura(in RawEvent rawEvent)
        {
            var gid = (long)rawEvent.AbilityGameId;
            if (rawEvent.Type == RawEventType.ApplyBuff) _absorbAuras.Add(new AbsorbAura(gid, rawEvent.SourceId, rawEvent.TargetId));
            var writer = _absorbs;
            writer.WriteStartObject();
            writer.WriteNumber("t"u8, Rel(rawEvent.Timestamp));
            writer.WritePropertyName("type"u8);
            rawEvent.TypeText.WriteString(writer, Raw);
            writer.WriteNumber("ability_id"u8, gid);
            writer.WriteString("ability_name"u8, AbilityName(gid));
            writer.WriteNumber("source"u8, rawEvent.SourceId ?? -1);
            writer.WriteNumber("target"u8, rawEvent.TargetId ?? -1);
            writer.WritePropertyName("absorb"u8);
            rawEvent.Absorb.WriteTo(writer, Raw);
            writer.WritePropertyName("duration_ms"u8);
            rawEvent.Duration.WriteTo(writer, Raw);
            writer.WriteEndObject();
        }

        private void AddSelfDamage(in RawEvent rawEvent)
        {
            if (rawEvent.Type != RawEventType.Damage || rawEvent.SourceId is not { } src || src != rawEvent.TargetId) return;
            if (src != _playerId && !IsMember(src)) return;
            var gid = (long)rawEvent.AbilityGameId;
            if (!_memberEffectIds.Contains(gid)) return;
            var writer = _selfDamage!;
            writer.WriteStartObject();
            writer.WriteNumber("t"u8, Rel(rawEvent.Timestamp));
            writer.WriteNumber("ability_id"u8, gid);
            writer.WriteString("ability_name"u8, AbilityName(gid));
            writer.WriteNumber("target"u8, src);
            WriteOrZero(writer, "amount"u8, rawEvent.Amount);
            WriteOrZero(writer, "absorbed"u8, rawEvent.Absorbed);
            if (rawEvent.TargetResources.HasAbsorb) writer.WriteNumber("absorb_left"u8, rawEvent.TargetResources.Absorb);
            writer.WriteEndObject();
        }

        private void WriteAbsorbed(in RawEvent rawEvent)
        {
            var gid = (long)rawEvent.AbilityGameId;
            var writer = _absorbed;
            writer.WriteStartObject();
            writer.WriteNumber("t"u8, Rel(rawEvent.Timestamp));
            writer.WriteNumber("ability_id"u8, gid);
            writer.WriteString("ability_name"u8, AbilityName(gid));
            writer.WriteNumber("source"u8, rawEvent.SourceId ?? -1);
            writer.WriteNumber("target"u8, rawEvent.TargetId ?? -1);
            WriteUnit(writer, "attacker"u8, rawEvent.AttackerId, rawEvent.AttackerInstance);
            WriteOrZero(writer, "amount"u8, rawEvent.Amount);
            writer.WritePropertyName("hit_ability_id"u8);
            rawEvent.ExtraAbilityGameId.WriteTo(writer, Raw);
            writer.WriteEndObject();
        }

        private static void WriteHealth(Utf8JsonWriter writer, in RawUnitResources resources)
        {
            if (resources.HasHitPoints && resources.HasMaxHitPoints && resources.MaxHitPoints > 0)
            {
                writer.WriteNumber("hp"u8, resources.HitPoints > resources.MaxHitPoints ? 0 : resources.HitPoints);
                writer.WriteNumber("max_hp"u8, resources.MaxHitPoints);
                return;
            }
            writer.WriteNull("hp"u8);
            writer.WriteNull("max_hp"u8);
        }

        private void AddPlayerActions()
        {
            RawEvent? openCast = null;
            double? firstActionSinceOpen = null;
            void CancelOpen(double fallbackT)
            {
                var time = firstActionSinceOpen ?? fallbackT;
                var command = BeginCommand();
                WriteAction(command, openCast!.Value, time);
                command.WriteString("kind"u8, CommandKind.CancelCast.LogText());
                command.WriteBoolean("inferred_time"u8, true);
                EndCommand(time, KindOrder.CancelCast, Section.PlayerActions);
            }
            void Add(in RawEvent rawEvent, double time, CommandKind kind, KindOrder order)
            {
                var command = BeginCommand();
                WriteAction(command, rawEvent, time);
                command.WriteString("kind"u8, kind.LogText());
                EndCommand(time, order, Section.PlayerActions);
            }

            for (var i = 0; i < _playerActions.Count; i++)
            {
                var rawEvent = _playerActions[i];
                var gid = (long)rawEvent.AbilityGameId;
                var time = Rel(rawEvent.Timestamp);
                switch (rawEvent.Type)
                {
                    case RawEventType.BeginCast:
                        if (openCast != null) CancelOpen(time);
                        openCast = rawEvent;
                        firstActionSinceOpen = null;
                        Add(in rawEvent, time, CommandKind.BeginCast, KindOrder.BeginCast);
                        break;

                    case RawEventType.Cast:
                        if (rawEvent.Fake) break;
                        if (openCast != null && (long)openCast.Value.AbilityGameId == gid)
                        {
                            Add(in rawEvent, time, CommandKind.CompleteCast, KindOrder.CompleteCast);
                            openCast = null;
                            break;
                        }
                        if (openCast != null && rawEvent.Timestamp - openCast.Value.Timestamp > MaxCastWindowMs)
                        {
                            CancelOpen(time);
                            openCast = null;
                        }
                        if (openCast != null) firstActionSinceOpen ??= time;
                        if (IsLoneCast(i, gid, rawEvent.Timestamp))
                        {
                            _ignored.WriteStartObject();
                            WriteAction(_ignored, rawEvent, time);
                            _ignored.WriteString("reason"u8, "cast event right before its own begincast"u8);
                            _ignored.WriteEndObject();
                            break;
                        }
                        Add(in rawEvent, time, CommandKind.Cast, KindOrder.Cast);
                        break;

                    case RawEventType.BeginChannel:
                        _channels.WriteStartObject();
                        WriteAction(_channels, rawEvent, time);
                        _channels.WriteString("kind"u8, CommandKind.BeginChannel.LogText());
                        _channels.WriteEndObject();
                        break;

                    case RawEventType.EndChannel:
                        _channels.WriteStartObject();
                        WriteAction(_channels, rawEvent, time);
                        _channels.WriteString("kind"u8, CommandKind.EndChannel.LogText());
                        _channels.WriteEndObject();
                        Add(in rawEvent, time, CommandKind.StopChannel, KindOrder.StopChannel);
                        break;
                }
            }
            if (openCast != null) CancelOpen(Rel(_fightEnd));
        }

        private bool IsLoneCast(int index, long gid, double timestamp)
        {
            for (var j = index + 1; j < _playerActions.Count && j <= index + LoneCastLookahead; j++)
            {
                var next = _playerActions[j];
                if (next.Type == RawEventType.BeginCast && (long)next.AbilityGameId == gid && next.Timestamp - timestamp <= LoneCastBeforeBeginCastMs) return true;
            }
            return false;
        }

        private void WriteAction(Utf8JsonWriter writer, in RawEvent rawEvent, double time)
        {
            var gid = (long)rawEvent.AbilityGameId;
            writer.WriteNumber("t"u8, time);
            writer.WriteNumber("ability_id"u8, gid);
            writer.WriteString("ability_name"u8, AbilityName(gid));
            WriteUnit(writer, "target"u8, rawEvent.TargetId ?? -1, rawEvent.TargetInstance);
        }

        private void AddAuraDamageResources(in RawEvent rawEvent)
        {
            int? src = rawEvent.SourceId, tgt = rawEvent.TargetId;
            if (rawEvent.IsAura)
            {
                if (tgt == _playerId && src == _playerId) WriteAura(_auras, in rawEvent);
                else if (tgt == _playerId || (IsEnemy(tgt) && src != _playerId))
                {
                    var time = Rel(rawEvent.Timestamp);
                    var command = BeginCommand();
                    WriteAuraFields(command, in rawEvent);
                    command.WriteString("kind"u8, CommandKind.ExternalAura.LogText());
                    EndCommand(time, KindOrder.ExternalAura, Section.Auras);
                    if (IsEnemy(tgt) && DamageTakenReductionLogIds.Contains((long)rawEvent.AbilityGameId))
                    {
                        var key = new EnemyInstance(tgt!.Value, rawEvent.TargetInstance);
                        if (rawEvent.Type is RawEventType.ApplyBuff or RawEventType.ApplyDebuff) _damageTakenReduced.Add(key);
                        else if (rawEvent.Type is RawEventType.RemoveBuff or RawEventType.RemoveDebuff) _damageTakenReduced.Remove(key);
                    }
                }
                else if (IsEnemy(tgt) && src == _playerId) WriteAura(_auras, in rawEvent);
                else if (src == _playerId && IsMember(tgt) && _memberAuraIds.Contains((long)rawEvent.AbilityGameId)) WriteAura(_auras, in rawEvent);
            }
            else if (rawEvent.Type == RawEventType.Damage && src == _playerId && IsEnemy(tgt))
            {
                var gid = (long)rawEvent.AbilityGameId;
                var writer = _damage;
                writer.WriteStartObject();
                writer.WriteNumber("t"u8, Rel(rawEvent.Timestamp));
                writer.WriteNumber("ability_id"u8, gid);
                writer.WriteString("ability_name"u8, AbilityName(gid));
                WriteUnit(writer, "target"u8, tgt, rawEvent.TargetInstance);
                WriteOrZero(writer, "amount"u8, rawEvent.Amount);
                writer.WritePropertyName("unmitigated"u8);
                rawEvent.UnmitigatedAmount.WriteTo(writer, Raw);
                WriteOrZero(writer, "absorbed"u8, rawEvent.Absorbed);
                WriteOrZero(writer, "blocked"u8, rawEvent.Blocked);
                if (_damageTakenReduced.Contains(new EnemyInstance(tgt!.Value, rawEvent.TargetInstance))) writer.WriteNumber("mitigated"u8, 0);
                else WriteOrZero(writer, "mitigated"u8, rawEvent.Mitigated);
                WriteOrZero(writer, "overkill"u8, rawEvent.Overkill);
                writer.WriteBoolean("crit"u8, rawEvent.HitType is HitTypeCrit or HitTypeGrievousCrit);
                writer.WritePropertyName("hit_type"u8);
                rawEvent.HitTypeText.WriteTo(writer, Raw);
                writer.WriteBoolean("tick"u8, rawEvent.Tick);
                writer.WriteEndObject();
            }

            if (src == _playerId && !rawEvent.SourceResources.Resources.IsNone) WriteResources(in rawEvent);
        }

        private void WriteAura(Utf8JsonWriter writer, in RawEvent rawEvent)
        {
            writer.WriteStartObject();
            WriteAuraFields(writer, in rawEvent);
            writer.WriteEndObject();
        }

        private void WriteAuraFields(Utf8JsonWriter writer, in RawEvent rawEvent)
        {
            var gid = (long)rawEvent.AbilityGameId;
            writer.WriteNumber("t"u8, Rel(rawEvent.Timestamp));
            writer.WritePropertyName("type"u8);
            rawEvent.TypeText.WriteString(writer, Raw);
            writer.WriteNumber("ability_id"u8, gid);
            writer.WriteString("ability_name"u8, AbilityName(gid));
            WriteUnit(writer, "source"u8, rawEvent.SourceId, rawEvent.SourceInstance);
            WriteUnit(writer, "target"u8, rawEvent.TargetId, rawEvent.TargetInstance);
            writer.WritePropertyName("stack"u8);
            rawEvent.Stack.WriteTo(writer, Raw);
            writer.WritePropertyName("duration_ms"u8);
            rawEvent.Duration.WriteTo(writer, Raw);
            writer.WritePropertyName("extra_ability_id"u8);
            rawEvent.ExtraAbilityGameId.WriteTo(writer, Raw);
        }

        private void WriteResources(in RawEvent rawEvent)
        {
            var slice = rawEvent.SourceResources.Resources;
            var reader = new Utf8JsonReader(slice.Of(Raw));
            reader.Read();
            _snapshot.Clear();
            var any = false;
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                any = true;
                if (reader.TokenType == JsonTokenType.Null) continue;
                int? type = null;
                RawSlice amount = default, max = default;
                if (reader.TokenType == JsonTokenType.StartObject)
                {
                    while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
                    {
                        if (reader.ValueTextEquals("type"u8)) { reader.Read(); type = RawEvent.Int(ref reader); }
                        else if (reader.ValueTextEquals("amount"u8)) { reader.Read(); amount = RawSlice.Read(ref reader, slice.Start); }
                        else if (reader.ValueTextEquals("max"u8)) { reader.Read(); max = RawSlice.Read(ref reader, slice.Start); }
                        else reader.Read();
                        if (reader.TokenType is JsonTokenType.StartObject or JsonTokenType.StartArray) reader.Skip();
                    }
                }
                else if (reader.TokenType == JsonTokenType.StartArray) reader.Skip();
                var key = type ?? 0;
                var at = _snapshot.Count - 1;
                while (at >= 0 && _snapshot[at].Type != key) at--;
                if (at >= 0) _snapshot[at] = new ResourceSnapshot(key, amount, max);
                else _snapshot.Add(new ResourceSnapshot(key, amount, max));
            }
            if (!any) return;

            var writer = _resources;
            writer.WriteStartObject();
            writer.WriteNumber("t"u8, Rel(rawEvent.Timestamp));
            writer.WritePropertyName("event"u8);
            rawEvent.TypeText.WriteString(writer, Raw);
            writer.WritePropertyName("ability_id"u8);
            rawEvent.AbilityGameIdText.WriteTo(writer, Raw);
            writer.WriteBoolean("activation"u8, rawEvent.Activation);
            writer.WriteStartObject("resources"u8);
            Span<byte> name = stackalloc byte[ResourceNameBytes];
            foreach (var (type, amount, max) in _snapshot)
            {
                type.TryFormat(name, out var written, default, CultureInfo.CurrentCulture);
                writer.WriteStartObject(name[..written]);
                writer.WritePropertyName("amount"u8);
                amount.WriteTo(writer, Raw);
                writer.WritePropertyName("max"u8);
                max.WriteTo(writer, Raw);
                writer.WriteEndObject();
            }
            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        private long _commandStart;

        private Utf8JsonWriter BeginCommand()
        {
            _command.Reset(_commandBytes);
            _commandStart = _commandBytes.Length;
            _command.WriteStartObject();
            return _command;
        }

        private void EndCommand(double time, KindOrder order, Section section)
        {
            _command.WriteEndObject();
            _command.Flush();
            _commands.Add(new CommandEntry(time, order, section, _sequence++, _commandStart, (int)(_commandBytes.Length - _commandStart)));
        }

        private static void WriteUnit(Utf8JsonWriter writer, ReadOnlySpan<byte> name, int? id, int instance)
        {
            writer.WriteStartObject(name);
            if (id is { } unitId) writer.WriteNumber("id"u8, unitId);
            else writer.WriteNull("id"u8);
            writer.WriteNumber("instance"u8, instance);
            writer.WriteEndObject();
        }

        private void WriteOrZero(Utf8JsonWriter writer, ReadOnlySpan<byte> name, RawSlice value)
        {
            writer.WritePropertyName(name);
            if (value.IsNone) writer.WriteNumberValue(0);
            else value.WriteTo(writer, Raw);
        }

        private ScriptBuffer Head(JsonObject combatant, ScriptBuffer enemies)
        {
            var fight = _head[RawFightFile.Fight];
            _actors.TryGetValue(_playerId, out var player);
            var playerName = player[FellowshipLogsFields.Name].IsNull ? null : Str(player[FellowshipLogsFields.Name]);
            var hero = player[FellowshipLogsFields.SubType].IsNull ? null : Str(player[FellowshipLogsFields.SubType]);

            var head = new ScriptBuffer();
            using var writer = new Utf8JsonWriter(head);
            writer.WriteStartObject();
            writer.WriteString("schema"u8, Schema);
            WriteNode(writer, "report_code"u8, Copy(_head[RawFightFile.ReportCode]));
            WriteNode(writer, "fight_id"u8, Copy(fight[FellowshipLogsFields.Id]));
            WriteNode(writer, "fight_name"u8, Copy(fight[FellowshipLogsFields.Name]));
            if (FightDate() is { } date) writer.WriteString("fight_date"u8, date);
            else writer.WriteNull("fight_date"u8);
            writer.WriteNumber("duration_s"u8, Rel(_fightEnd));
            writer.WritePropertyName("dungeon_modifiers"u8);
            if (_affixes.IsNone)
            {
                writer.WriteStartArray();
                writer.WriteEndArray();
            }
            else _affixes.WriteTo(writer, Raw);
            if (_writesDifficulty && int.TryParse(_level.Of(Raw), out var level) && LoggedDifficulty.RowOf(level, _gameMode) != null)
            {
                writer.WriteNumber("difficulty"u8, level);
            }
            writer.WriteStartObject("player"u8);
            writer.WriteNumber("id"u8, _playerId);
            writer.WriteString("name"u8, playerName);
            writer.WriteString("hero"u8, hero);
            writer.WriteEndObject();
            writer.WritePropertyName("combatant_info"u8);
            combatant.WriteTo(writer);
            writer.WritePropertyName("players"u8);
            PlayersNode().WriteTo(writer);
            writer.WritePropertyName("character"u8);
            JsonSerializer.Serialize(writer, CharacterReader.FromCombatantInfo(combatant, playerName ?? "player", hero ?? ""));
            writer.WritePropertyName("enemies"u8);
            writer.Flush();
            var enemyBytes = new byte[enemies.Length];
            enemies.CopyTo(enemyBytes);
            writer.WriteRawValue(enemyBytes, skipInputValidation: true);
            writer.Flush();
            return head;
        }

        private static void WriteNode(Utf8JsonWriter writer, ReadOnlySpan<byte> name, JsonNode? value)
        {
            writer.WritePropertyName(name);
            if (value is null) writer.WriteNullValue();
            else value.WriteTo(writer);
        }

        private JsonObject PlayersNode()
        {
            var players = new JsonObject();
            foreach (var info in _combatantInfos)
            {
                var combatant = new RawFightValue(info.RootElement);
                var gearTraits = new Dictionary<string, int>();
                foreach (var item in combatant[CombatantInfoFields.Gear].Items)
                {
                    foreach (var tr in item[CombatantInfoFields.Traits].Items)
                    {
                        var name = Str(tr[FellowshipLogsFields.Name]);
                        gearTraits[name] = gearTraits.GetValueOrDefault(name) + (Int(tr[CombatantInfoFields.Rank]) ?? 1);
                    }
                }
                var weaponTraits = new JsonObject();
                foreach (var trait in combatant[CombatantInfoFields.WeaponTraits].Items) weaponTraits[(Int(trait[FellowshipLogsFields.Id]) ?? 0).ToString()] = Int(trait[CombatantInfoFields.Points]) ?? 0;
                var talents = new JsonArray();
                foreach (var talent in combatant[CombatantInfoFields.Talents].Items) if (Int(talent[FellowshipLogsFields.Id]) is { } logId) talents.Add(logId - LogIds.TalentOffset);
                var sid = Int(combatant[RawFightFile.EventSourceId]) ?? 0;
                players[sid.ToString()] = new JsonObject
                {
                    [ReplayPartyMember.NameField] = _actors.TryGetValue(sid, out var who) ? Copy(who[FellowshipLogsFields.Name]) : null,
                    [ReplayPartyMember.HeroField] = _actors.TryGetValue(sid, out var actor) ? Copy(actor[FellowshipLogsFields.SubType]) : null,
                    [ReplayPartyMember.StaminaField] = Num(combatant[CombatantInfoFields.Stamina]),
                    [ReplayPartyMember.ArmorField] = Num(combatant[CombatantInfoFields.Armor]),
                    [ReplayPartyMember.MaxHealthField] = Num(combatant[CombatantInfoFields.Health]),
                    [ReplayPartyMember.GearTraitsField] = new JsonObject(gearTraits.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))),
                    [ReplayPartyMember.WeaponTraitsField] = weaponTraits,
                    [ReplayPartyMember.TalentsField] = talents,
                };
            }
            return players;
        }

        private string? FightDate()
        {
            if (_head[RawFightFile.ReportStartTime] is not { IsNull: false } start) return null;
            var ms = Num(start) + Num(_head[RawFightFile.Fight][FellowshipLogsFields.StartTime]);
            return DateTimeOffset.FromUnixTimeMilliseconds((long)ms).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ");
        }

        private byte[] Script(ScriptBuffer head)
        {
            _commands.Sort(static (a, b) =>
            {
                var order = a.Time.CompareTo(b.Time);
                if (order == 0) order = a.Order.CompareTo(b.Order);
                if (order == 0) order = a.Section.CompareTo(b.Section);
                return order != 0 ? order : a.Sequence.CompareTo(b.Sequence);
            });
            ReadOnlySpan<byte> commandsName = ",\"commands\":["u8, ignoredName = "],\"ignored_casts\":"u8,
                damageName = ",\"observations\":{\"damage\":"u8, aurasName = ",\"auras\":"u8, resourcesName = ",\"resources\":"u8,
                channelsName = ",\"channels\":"u8, takenName = ",\"hits_taken\":"u8, healsName = ",\"heals\":"u8,
                absorbsName = ",\"absorbs\":"u8, absorbedName = ",\"absorbed\":"u8, selfDamageName = ",\"self_damage\":"u8, end = "}}"u8;
            var length = head.Length + commandsName.Length + _commandBytes.Length + Math.Max(0, _commands.Count - 1)
                + ignoredName.Length + _ignoredBytes.Length + damageName.Length + _damageBytes.Length + aurasName.Length
                + _auraBytes.Length + resourcesName.Length + _resourceBytes.Length + channelsName.Length + _channelBytes.Length
                + takenName.Length + _takenBytes.Length + healsName.Length + _healBytes.Length + absorbsName.Length + _absorbBytes.Length
                + absorbedName.Length + _absorbedBytes.Length + end.Length
                + (_selfDamage != null ? selfDamageName.Length + _selfDamageBytes.Length : 0);
            var script = new byte[length];
            var rest = script.AsSpan();
            void Put(ReadOnlySpan<byte> bytes, ref Span<byte> rest)
            {
                bytes.CopyTo(rest);
                rest = rest[bytes.Length..];
            }
            void PutBuffer(ScriptBuffer buffer, ref Span<byte> rest)
            {
                buffer.CopyTo(rest);
                rest = rest[(int)buffer.Length..];
            }
            PutBuffer(head, ref rest);
            Put(commandsName, ref rest);
            for (var i = 0; i < _commands.Count; i++)
            {
                if (i > 0) Put(","u8, ref rest);
                var entry = _commands[i];
                _commandBytes.CopyTo(entry.Start, rest[..entry.Length]);
                rest = rest[entry.Length..];
            }
            Put(ignoredName, ref rest);
            PutBuffer(_ignoredBytes, ref rest);
            Put(damageName, ref rest);
            PutBuffer(_damageBytes, ref rest);
            Put(aurasName, ref rest);
            PutBuffer(_auraBytes, ref rest);
            Put(resourcesName, ref rest);
            PutBuffer(_resourceBytes, ref rest);
            Put(channelsName, ref rest);
            PutBuffer(_channelBytes, ref rest);
            Put(takenName, ref rest);
            PutBuffer(_takenBytes, ref rest);
            Put(healsName, ref rest);
            PutBuffer(_healBytes, ref rest);
            Put(absorbsName, ref rest);
            PutBuffer(_absorbBytes, ref rest);
            Put(absorbedName, ref rest);
            PutBuffer(_absorbedBytes, ref rest);
            if (_selfDamage != null)
            {
                Put(selfDamageName, ref rest);
                PutBuffer(_selfDamageBytes, ref rest);
            }
            Put(end, ref rest);
            return script;
        }

        private readonly record struct EventSpan(int Start, int Length);

        private readonly record struct ResourceSnapshot(int Type, RawSlice Amount, RawSlice Max);

        private readonly record struct AbsorbAura(long Id, int? Source, int? Target);
    }
}
