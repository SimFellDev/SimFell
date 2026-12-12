using System.Text.Json;
using System.Text.Json.Serialization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

public class ReplayScript
{
    public const string SchemaVersion = "fellowship-replay/2";

    public const string SchemaProperty = "schema";

    [JsonPropertyName(SchemaProperty)] public string Schema { get; set; } = string.Empty;
    [JsonPropertyName("report_code")] public string ReportCode { get; set; } = string.Empty;
    [JsonPropertyName("fight_id")] public int FightId { get; set; }
    [JsonPropertyName("fight_name")] public string FightName { get; set; } = string.Empty;
    [JsonPropertyName("fight_date")] public DateTime? FightDate { get; set; }
    [JsonPropertyName("duration_s")] public double DurationSeconds { get; set; }
    [JsonPropertyName("dungeon_modifiers")] public List<int> DungeonModifierIds { get; set; } = new();
    [JsonPropertyName("difficulty")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Difficulty { get; set; }
    [JsonPropertyName("player")] public ReplayPlayer Player { get; set; } = new();
    [JsonPropertyName("character")] public CharacterBuild? Character { get; set; }
    [JsonPropertyName("players")] public Dictionary<string, ReplayPartyMember> Players { get; set; } = new();
    [JsonPropertyName("commands")] public List<ReplayCommand> Commands { get; set; } = new();
    [JsonPropertyName("observations")] public ReplayObservations Observations { get; set; } = new();

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static ReplayScript FromJson(ReadOnlySpan<byte> json)
    {
        if (SchemaOf(json) is { } schema && schema != SchemaVersion) throw Unsupported(schema);
        var script = JsonSerializer.Deserialize<ReplayScript>(json, Json)
                     ?? throw new InvalidOperationException("Failed to read replay script");
        if (script.Schema != SchemaVersion) throw Unsupported(script.Schema);
        var observations = script.Observations;
        if (observations.HitsTaken.Any(h => h.FromPlayer))
        {
            observations.HitsFromPlayers = observations.HitsTaken.Where(h => h.FromPlayer).ToList();
            observations.HitsTaken = observations.HitsTaken.Where(h => !h.FromPlayer).ToList();
        }
        return script;
    }

    public static ReplayScript Load(string path) => FromJson(File.ReadAllBytes(path));

    private static InvalidOperationException Unsupported(string? schema) =>
        new($"Unsupported replay schema '{schema}', expected '{SchemaVersion}'. Rebuild it with tools/replay/build_replay_script.py.");

    private static string? SchemaOf(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject) return null;
        var schema = string.Empty;
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var named = string.Equals(reader.GetString(), SchemaProperty, StringComparison.OrdinalIgnoreCase);
            reader.Read();
            if (named)
            {
                if (reader.TokenType is not (JsonTokenType.String or JsonTokenType.Null)) return null;
                schema = reader.GetString() ?? string.Empty;
            }
            reader.Skip();
        }
        return schema;
    }
}

public class ReplayPlayer
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("hero")] public string Hero { get; set; } = string.Empty;
}

public class ReplayPartyMember
{
    public const string NameField = "name";
    public const string GearTraitsField = "gear_traits";
    public const string WeaponTraitsField = "weapon_traits";
    public const string HeroField = "hero";
    public const string StaminaField = "stamina";
    public const string ArmorField = "armor";
    public const string MaxHealthField = "max_health";
    public const string TalentsField = "talents";

    [JsonPropertyName(NameField)] public string? Name { get; set; }
    [JsonPropertyName(GearTraitsField)] public Dictionary<string, int> GearTraits { get; set; } = new();
    [JsonPropertyName(WeaponTraitsField)] public Dictionary<string, int> WeaponTraits { get; set; } = new();
    [JsonPropertyName(HeroField)] public string? Hero { get; set; }
    [JsonPropertyName(StaminaField)] public double Stamina { get; set; }
    [JsonPropertyName(ArmorField)] public double Armor { get; set; }
    [JsonPropertyName(MaxHealthField)] public double MaxHealth { get; set; }
    [JsonPropertyName(TalentsField)] public List<int> Talents { get; set; } = new();
}

public record UnitRef(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("instance")] int Instance)
{
    public override string ToString() => $"{Id}.{Instance}";
}

public class ReplayCommand
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("kind")] public CommandKind Kind { get; set; }

    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("target")] public UnitRef? Target { get; set; }
    [JsonPropertyName("inferred_time")] public bool InferredTime { get; set; }

    [JsonPropertyName("enemy")] public UnitRef? Enemy { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("max_hp")] public double MaxHp { get; set; }
    [JsonPropertyName("hp")] public double Hp { get; set; }
    [JsonPropertyName("reason")] public EnemyRemovalReason? Reason { get; set; }

    [JsonPropertyName("type")] public LogAuraType AuraEventType { get; set; }
    [JsonPropertyName("source")] public UnitRef? Source { get; set; }
    [JsonPropertyName("stack")] public int? Stack { get; set; }
    [JsonPropertyName("duration_ms")] public double? DurationMs { get; set; }

    [JsonPropertyName("member")] public int? Member { get; set; }

    public bool IsPlayerAction => Kind is CommandKind.Cast or CommandKind.BeginCast;

    public override string ToString() => Kind switch
    {
        CommandKind.EnemyArise or CommandKind.EnemyDemise => $"{Time:F3} {Kind.LogText()} {Name} {Enemy}",
        CommandKind.ExternalAura => $"{Time:F3} {AuraEventType.LogText()} {AbilityName} ({Source} -> {Target})",
        _ => $"{Time:F3} {Kind.LogText()} {AbilityName}{(Target is { Id: > 0 } ? $" -> {Target}" : "")}"
    };
}

public class ReplayObservations
{
    [JsonPropertyName("damage")] public List<LogDamage> Damage { get; set; } = new();
    [JsonPropertyName("auras")] public List<LogAura> Auras { get; set; } = new();
    [JsonPropertyName("resources")] public List<LogResourceSnapshot> Resources { get; set; } = new();
    [JsonPropertyName("channels")] public List<ReplayCommand> Channels { get; set; } = new();
    [JsonPropertyName("hits_taken")] public List<LogHitTaken> HitsTaken { get; set; } = new();
    [JsonPropertyName("heals")] public List<LogHeal> Heals { get; set; } = new();
    [JsonPropertyName("absorbs")] public List<LogAbsorbAura> Absorbs { get; set; } = new();
    [JsonPropertyName("absorbed")] public List<LogAbsorbed> Absorbed { get; set; } = new();
    [JsonPropertyName("self_damage")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<LogSelfDamage>? SelfDamage { get; set; }

    [JsonIgnore] public List<LogHitTaken> HitsFromPlayers { get; set; } = new();
}

public class LogDamage
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("target")] public UnitRef Target { get; set; } = new(0, 1);
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("absorbed")] public double Absorbed { get; set; }
    [JsonPropertyName("overkill")] public double Overkill { get; set; }
    [JsonPropertyName("crit")] public bool Crit { get; set; }
    [JsonPropertyName("hit_type")] public int? HitType { get; set; }
    [JsonPropertyName("tick")] public bool Tick { get; set; }

    [JsonPropertyName("blocked")] public double Blocked { get; set; }

    [JsonPropertyName("mitigated")] public double Mitigated { get; set; }

    public double TotalAmount => Amount + Absorbed;

    public double UnblockedAmount => TotalAmount + Math.Max(Blocked, Mitigated);

    public double DealtAmount => TotalAmount + Blocked;

    public string ComparedAmountText()
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (Blocked > 0) return $"{UnblockedAmount.ToString("F0", inv)} ({Blocked.ToString("F0", inv)} blocked)";
        if (Mitigated > 0) return $"{UnblockedAmount.ToString("F0", inv)} ({Mitigated.ToString("F0", inv)} mitigated)";
        return TotalAmount.ToString("F0", inv);
    }
}

public class LogAura
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("type")] public LogAuraType Type { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("source")] public UnitRef Source { get; set; } = new(0, 1);
    [JsonPropertyName("target")] public UnitRef Target { get; set; } = new(0, 1);
    [JsonPropertyName("stack")] public int? Stack { get; set; }
    [JsonPropertyName("duration_ms")] public double? DurationMs { get; set; }
    [JsonPropertyName("extra_ability_id")] public int? ExtraAbilityId { get; set; }

    public bool IsGain => Type is LogAuraType.ApplyBuff or LogAuraType.ApplyBuffStack or LogAuraType.ApplyDebuff or LogAuraType.ApplyDebuffStack
        or LogAuraType.RefreshBuff or LogAuraType.RefreshDebuff;
    public bool IsLoss => Type is LogAuraType.RemoveBuff or LogAuraType.RemoveBuffStack or LogAuraType.RemoveDebuff or LogAuraType.RemoveDebuffStack;
}

public class LogResourceSnapshot
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("event")] public LogEventType Event { get; set; }
    [JsonPropertyName("ability_id")] public int? AbilityId { get; set; }
    [JsonPropertyName("activation")] public bool Activation { get; set; }
    [JsonPropertyName("resources")] public Dictionary<string, LogResourceValue> Resources { get; set; } = new();
}

public class LogResourceValue
{
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("max")] public double Max { get; set; }
}
