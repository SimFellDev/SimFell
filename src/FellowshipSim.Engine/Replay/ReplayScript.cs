using System.Text.Json;
using System.Text.Json.Serialization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

public class ReplayScript
{
    public const string SchemaVersion = "fellowship-replay/2";

    [JsonPropertyName(ReplayScriptFields.Schema)] public string Schema { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.ReportCode)] public string ReportCode { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.FightId)] public int FightId { get; set; }
    [JsonPropertyName(ReplayScriptFields.FightName)] public string FightName { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.FightDate)] public DateTime? FightDate { get; set; }
    [JsonPropertyName(ReplayScriptFields.DurationSeconds)] public double DurationSeconds { get; set; }
    [JsonPropertyName(ReplayScriptFields.DungeonModifiers)] public List<int> DungeonModifierIds { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Difficulty)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Difficulty { get; set; }
    [JsonPropertyName(ReplayScriptFields.Player)] public ReplayPlayer Player { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Character)] public CharacterBuild? Character { get; set; }
    [JsonPropertyName(ReplayScriptFields.Players)] public Dictionary<string, ReplayPartyMember> Players { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Commands)] public List<ReplayCommand> Commands { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Observations)] public ReplayObservations Observations { get; set; } = new();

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
            var named = string.Equals(reader.GetString(), ReplayScriptFields.Schema, StringComparison.OrdinalIgnoreCase);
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
    [JsonPropertyName(ReplayScriptFields.Id)] public int Id { get; set; }
    [JsonPropertyName(ReplayScriptFields.Name)] public string Name { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.Hero)] public string Hero { get; set; } = string.Empty;
}

public class ReplayPartyMember
{
    [JsonPropertyName(ReplayScriptFields.Name)] public string? Name { get; set; }
    [JsonPropertyName(ReplayScriptFields.GearTraits)] public Dictionary<string, int> GearTraits { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.WeaponTraits)] public Dictionary<string, int> WeaponTraits { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Hero)] public string? Hero { get; set; }
    [JsonPropertyName(ReplayScriptFields.Stamina)] public double Stamina { get; set; }
    [JsonPropertyName(ReplayScriptFields.Armor)] public double Armor { get; set; }
    [JsonPropertyName(ReplayScriptFields.MaxHealth)] public double MaxHealth { get; set; }
    [JsonPropertyName(ReplayScriptFields.Talents)] public List<int> Talents { get; set; } = new();
}

public record UnitRef(
    [property: JsonPropertyName(ReplayScriptFields.Id)] int Id,
    [property: JsonPropertyName(ReplayScriptFields.Instance)] int Instance)
{
    public override string ToString() => $"{Id}.{Instance}";
}

public class ReplayCommand
{
    [JsonPropertyName(ReplayScriptFields.Time)] public double Time { get; set; }
    [JsonPropertyName(ReplayScriptFields.Kind)] public CommandKind Kind { get; set; }

    [JsonPropertyName(ReplayScriptFields.AbilityId)] public int AbilityId { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityName)] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.Target)] public UnitRef? Target { get; set; }
    [JsonPropertyName(ReplayScriptFields.InferredTime)] public bool InferredTime { get; set; }

    [JsonPropertyName(ReplayScriptFields.Enemy)] public UnitRef? Enemy { get; set; }
    [JsonPropertyName(ReplayScriptFields.Name)] public string? Name { get; set; }
    [JsonPropertyName(ReplayScriptFields.MaxHp)] public double MaxHp { get; set; }
    [JsonPropertyName(ReplayScriptFields.Hp)] public double Hp { get; set; }
    [JsonPropertyName(ReplayScriptFields.Reason)] public EnemyRemovalReason? Reason { get; set; }

    [JsonPropertyName(ReplayScriptFields.Type)] public LogAuraType AuraEventType { get; set; }
    [JsonPropertyName(ReplayScriptFields.Source)] public UnitRef? Source { get; set; }
    [JsonPropertyName(ReplayScriptFields.Stack)] public int? Stack { get; set; }
    [JsonPropertyName(ReplayScriptFields.DurationMs)] public double? DurationMs { get; set; }

    [JsonPropertyName(ReplayScriptFields.Member)] public int? Member { get; set; }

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
    [JsonPropertyName(ReplayScriptFields.Damage)] public List<LogDamage> Damage { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Auras)] public List<LogAura> Auras { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Resources)] public List<LogResourceSnapshot> Resources { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Channels)] public List<ReplayCommand> Channels { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.HitsTaken)] public List<LogHitTaken> HitsTaken { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Heals)] public List<LogHeal> Heals { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Absorbs)] public List<LogAbsorbAura> Absorbs { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.Absorbed)] public List<LogAbsorbed> Absorbed { get; set; } = new();
    [JsonPropertyName(ReplayScriptFields.SelfDamage)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<LogSelfDamage>? SelfDamage { get; set; }

    [JsonIgnore] public List<LogHitTaken> HitsFromPlayers { get; set; } = new();
}

public class LogDamage
{
    [JsonPropertyName(ReplayScriptFields.Time)] public double Time { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityId)] public int AbilityId { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityName)] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.Target)] public UnitRef Target { get; set; } = new(0, 1);
    [JsonPropertyName(ReplayScriptFields.Amount)] public double Amount { get; set; }
    [JsonPropertyName(ReplayScriptFields.Absorbed)] public double Absorbed { get; set; }
    [JsonPropertyName(ReplayScriptFields.Overkill)] public double Overkill { get; set; }
    [JsonPropertyName(ReplayScriptFields.Crit)] public bool Crit { get; set; }
    [JsonPropertyName(ReplayScriptFields.HitType)] public int? HitType { get; set; }
    [JsonPropertyName(ReplayScriptFields.Tick)] public bool Tick { get; set; }

    [JsonPropertyName(ReplayScriptFields.Blocked)] public double Blocked { get; set; }

    [JsonPropertyName(ReplayScriptFields.Mitigated)] public double Mitigated { get; set; }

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
    [JsonPropertyName(ReplayScriptFields.Time)] public double Time { get; set; }
    [JsonPropertyName(ReplayScriptFields.Type)] public LogAuraType Type { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityId)] public int AbilityId { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityName)] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.Source)] public UnitRef Source { get; set; } = new(0, 1);
    [JsonPropertyName(ReplayScriptFields.Target)] public UnitRef Target { get; set; } = new(0, 1);
    [JsonPropertyName(ReplayScriptFields.Stack)] public int? Stack { get; set; }
    [JsonPropertyName(ReplayScriptFields.DurationMs)] public double? DurationMs { get; set; }
    [JsonPropertyName(ReplayScriptFields.ExtraAbilityId)] public int? ExtraAbilityId { get; set; }

    public bool IsGain => Type is LogAuraType.ApplyBuff or LogAuraType.ApplyBuffStack or LogAuraType.ApplyDebuff or LogAuraType.ApplyDebuffStack
        or LogAuraType.RefreshBuff or LogAuraType.RefreshDebuff;
    public bool IsLoss => Type is LogAuraType.RemoveBuff or LogAuraType.RemoveBuffStack or LogAuraType.RemoveDebuff or LogAuraType.RemoveDebuffStack;
}

public class LogResourceSnapshot
{
    [JsonPropertyName(ReplayScriptFields.Time)] public double Time { get; set; }
    [JsonPropertyName(ReplayScriptFields.Event)] public LogEventType Event { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityId)] public int? AbilityId { get; set; }
    [JsonPropertyName(ReplayScriptFields.Activation)] public bool Activation { get; set; }
    [JsonPropertyName(ReplayScriptFields.Resources)] public Dictionary<string, LogResourceValue> Resources { get; set; } = new();
}

public class LogResourceValue
{
    [JsonPropertyName(ReplayScriptFields.Amount)] public double Amount { get; set; }
    [JsonPropertyName(ReplayScriptFields.Max)] public double Max { get; set; }
}
