using System.Text.Json;
using System.Text.Json.Serialization;
using FellowshipSim.Core.Import;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// A hero-agnostic replay script produced by tools/replay/build_replay_script.py.
/// <see cref="Commands"/> drive the engine; <see cref="Observations"/> are only used to verify it.
/// </summary>
public class ReplayScript
{
    public const string SchemaVersion = "fellowship-replay/2";

    [JsonPropertyName("schema")] public string Schema { get; set; } = string.Empty;
    [JsonPropertyName("report_code")] public string ReportCode { get; set; } = string.Empty;
    [JsonPropertyName("fight_id")] public int FightId { get; set; }
    [JsonPropertyName("fight_name")] public string FightName { get; set; } = string.Empty;
    /// <summary>When the fight was logged (UTC): balance changes in force then apply.</summary>
    [JsonPropertyName("fight_date")] public DateTime? FightDate { get; set; }
    [JsonPropertyName("duration_s")] public double DurationSeconds { get; set; }
    /// <summary>The run's dungeon modifiers (the dungeonstart event's affixes), see <see cref="FellowshipSim.Core.Dungeons.Affixes.DungeonAffix.ApplyToHero"/>.</summary>
    [JsonPropertyName("dungeon_modifiers")] public List<int> DungeonModifierIds { get; set; } = new();
    /// <summary>
    /// The run's difficulty (the dungeonstart event's <c>level</c>), for a hero whose damage or heals read an enemy's
    /// difficulty (<see cref="Hero.ReplayReadsDifficulty"/>); null for any other hero, and left out of the JSON then.
    /// </summary>
    [JsonPropertyName("difficulty")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Difficulty { get; set; }
    [JsonPropertyName("player")] public ReplayPlayer Player { get; set; } = new();
    [JsonPropertyName("character")] public CharacterBuild? Character { get; set; }
    /// <summary>Every player's augmentation ranks, by player ID (buffs they give scale with their rank).</summary>
    [JsonPropertyName("players")] public Dictionary<string, ReplayPartyMember> Players { get; set; } = new();
    [JsonPropertyName("commands")] public List<ReplayCommand> Commands { get; set; } = new();
    [JsonPropertyName("observations")] public ReplayObservations Observations { get; set; } = new();

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>The script in its UTF-8 JSON.</summary>
    public static ReplayScript FromJson(ReadOnlySpan<byte> json)
    {
        var script = JsonSerializer.Deserialize<ReplayScript>(json, Json)
                     ?? throw new InvalidOperationException("Failed to read replay script");
        if (script.Schema != SchemaVersion)
        {
            throw new InvalidOperationException($"Unsupported replay schema '{script.Schema}', expected '{SchemaVersion}'. Rebuild it with tools/replay/build_replay_script.py.");
        }
        var observations = script.Observations;
        if (observations.HitsTaken.Any(h => h.FromPlayer))
        {
            observations.HitsFromPlayers = observations.HitsTaken.Where(h => h.FromPlayer).ToList();
            observations.HitsTaken = observations.HitsTaken.Where(h => !h.FromPlayer).ToList();
        }
        return script;
    }

    public static ReplayScript Load(string path) => FromJson(File.ReadAllBytes(path));
}

public class ReplayPlayer
{
    [JsonPropertyName("id")] public int Id { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = string.Empty;
    [JsonPropertyName("hero")] public string Hero { get; set; } = string.Empty;
}

public class ReplayPartyMember
{
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("gear_traits")] public Dictionary<string, int> GearTraits { get; set; } = new();
    /// <summary>Weapon-tree points by log augmentation ID (3,000,000 + game augmentation ID).</summary>
    [JsonPropertyName("weapon_traits")] public Dictionary<string, int> WeaponTraits { get; set; } = new();
    /// <summary>The player's hero (<c>master_data.actors[].subType</c>).</summary>
    [JsonPropertyName("hero")] public string? Hero { get; set; }
    /// <summary>The combatantinfo's Stamina, Armor and maximum health (<c>health</c>).</summary>
    [JsonPropertyName("stamina")] public double Stamina { get; set; }
    [JsonPropertyName("armor")] public double Armor { get; set; }
    [JsonPropertyName("max_health")] public double MaxHealth { get; set; }
    /// <summary>The game talent IDs of the combatantinfo's talents (each 2,000,000 + the game ID there).</summary>
    [JsonPropertyName("talents")] public List<int> Talents { get; set; } = new();
}

public record UnitRef(
    [property: JsonPropertyName("id")] int Id,
    [property: JsonPropertyName("instance")] int Instance)
{
    public override string ToString() => $"{Id}.{Instance}";
}

public static class CommandKind
{
    public const string EnemyArise = "enemy_arise";
    public const string EnemyDemise = "enemy_demise";
    public const string EnemyHealth = "enemy_health";
    public const string ExternalAura = "external_aura";
    public const string Cast = "cast";
    public const string BeginCast = "begin_cast";
    public const string CompleteCast = "complete_cast";
    public const string CancelCast = "cancel_cast";
    public const string StopChannel = "stop_channel";
    public const string PlayerDeath = "player_death";
    public const string PlayerRevive = "player_revive";
    public const string MemberHealth = "member_health";
    public const string MemberDeath = "member_death";
    public const string MemberRevive = "member_revive";
}

public class ReplayCommand
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("kind")] public string Kind { get; set; } = string.Empty;

    // casts
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("target")] public UnitRef? Target { get; set; }
    [JsonPropertyName("inferred_time")] public bool InferredTime { get; set; }

    // enemies
    [JsonPropertyName("enemy")] public UnitRef? Enemy { get; set; }
    [JsonPropertyName("name")] public string? Name { get; set; }
    [JsonPropertyName("max_hp")] public double MaxHp { get; set; }
    [JsonPropertyName("hp")] public double Hp { get; set; }
    [JsonPropertyName("reason")] public string? Reason { get; set; }

    // external auras
    [JsonPropertyName("type")] public string? AuraEventType { get; set; }
    [JsonPropertyName("source")] public UnitRef? Source { get; set; }
    [JsonPropertyName("stack")] public int? Stack { get; set; }
    [JsonPropertyName("duration_ms")] public double? DurationMs { get; set; }

    // the other players
    /// <summary>The player of a member_health, member_death or member_revive command.</summary>
    [JsonPropertyName("member")] public int? Member { get; set; }

    public bool IsPlayerAction => Kind is CommandKind.Cast or CommandKind.BeginCast;

    public override string ToString() => Kind switch
    {
        CommandKind.EnemyArise or CommandKind.EnemyDemise => $"{Time:F3} {Kind} {Name} {Enemy}",
        CommandKind.ExternalAura => $"{Time:F3} {AuraEventType} {AbilityName} ({Source} -> {Target})",
        _ => $"{Time:F3} {Kind} {AbilityName}{(Target is { Id: > 0 } ? $" -> {Target}" : "")}"
    };
}

public class ReplayObservations
{
    [JsonPropertyName("damage")] public List<LogDamage> Damage { get; set; } = new();
    [JsonPropertyName("auras")] public List<LogAura> Auras { get; set; } = new();
    [JsonPropertyName("resources")] public List<LogResourceSnapshot> Resources { get; set; } = new();
    [JsonPropertyName("channels")] public List<ReplayCommand> Channels { get; set; } = new();
    /// <summary>Each hit on the player from an actor that is no player.</summary>
    [JsonPropertyName("hits_taken")] public List<LogHitTaken> HitsTaken { get; set; } = new();
    /// <summary>Each heal of the player's, and each heal on the player.</summary>
    [JsonPropertyName("heals")] public List<LogHeal> Heals { get; set; } = new();
    /// <summary>Each absorb's application, refresh and removal with the player as caster or target.</summary>
    [JsonPropertyName("absorbs")] public List<LogAbsorbAura> Absorbs { get; set; } = new();
    /// <summary>Each part of a hit an absorb with the player as caster or target took.</summary>
    [JsonPropertyName("absorbed")] public List<LogAbsorbed> Absorbed { get; set; } = new();
    /// <summary>Each party member's damage on itself of the hero's member effect IDs; null for a hero with none.</summary>
    [JsonPropertyName("self_damage")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<LogSelfDamage>? SelfDamage { get; set; }

    /// <summary>
    /// Each hit on the player from a player, the hero's own member effects aside: the script has them in <c>hits_taken</c>
    /// with <c>from_player</c>, and <see cref="ReplayScript.FromJson"/> moves them here.
    /// </summary>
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
    /// <summary>The log's hit type (<see cref="ReplayScriptBuilder.HitTypeCrit"/>, <see cref="ReplayScriptBuilder.HitTypeGrievousCrit"/>).</summary>
    [JsonPropertyName("hit_type")] public int? HitType { get; set; }
    [JsonPropertyName("tick")] public bool Tick { get; set; }

    /// <summary>Damage the enemy's block took off the hit (hit type 4).</summary>
    [JsonPropertyName("blocked")] public double Blocked { get; set; }

    /// <summary>
    /// Damage the enemy's damage reduction took off the hit, the block included: the log's <c>mitigated</c>. On a blocked hit
    /// it is the blocked part and 1 (Fc8v6yWxD14GQMnV fight 19 @ 32.008: blocked 29,604, mitigated 29,605), and amount and
    /// mitigated make up the log's unmitigated amount.
    /// </summary>
    [JsonPropertyName("mitigated")] public double Mitigated { get; set; }

    /// <summary>Damage the hit dealt before absorbs.</summary>
    public double TotalAmount => Amount + Absorbed;

    /// <summary>
    /// The hit's damage before absorbs, the block and the enemy's damage reduction: what the engine's hit compares with,
    /// since the engine has neither blocks nor an enemy's damage reduction. Combat logs (gd6ByNrf81jc9aWw fight 3, Silken
    /// Hollow): 1,104 of the Mara player's 16,995 hits have 45% to 55% mitigated with no block, on every enemy hit at 260 to
    /// 280 s, 300 to 320 s, 360 to 380 s and 420 to 440 s, and the engine's hits there match the amount and the mitigated part.
    /// On an enemy with a damage taken reduction from <see cref="PartyBuffs"/> (Greed's Embrace), the script has no mitigated
    /// part, because the engine's hit already has the reduction (pWmcV42K39GHTLQX fight 23 @ 41061874: amount 1,022, mitigated
    /// 4,087).
    /// </summary>
    public double UnblockedAmount => TotalAmount + Math.Max(Blocked, Mitigated);

    /// <summary>
    /// The damage an exact replay's hit deals: the hit's damage before absorbs and the block, after the enemy's damage
    /// reduction. A crit's damage over time reads it: in gd6ByNrf81jc9aWw fight 3's windows above, Amethyst Splinter and Vexira's
    /// Venom ticks match a share of this amount (1.000 and 1.001 over the fight) and are 0.944 and 0.952 of a share of
    /// <see cref="UnblockedAmount"/>.
    /// </summary>
    public double DealtAmount => TotalAmount + Blocked;

    /// <summary>The amount a hit check compares, for display: the unblocked amount, with the part the enemy took off when there is one.</summary>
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
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("source")] public UnitRef Source { get; set; } = new(0, 1);
    [JsonPropertyName("target")] public UnitRef Target { get; set; } = new(0, 1);
    [JsonPropertyName("stack")] public int? Stack { get; set; }
    [JsonPropertyName("duration_ms")] public double? DurationMs { get; set; }
    /// <summary>The ability the log names as the aura's cause (its extraAbilityGameID), if any.</summary>
    [JsonPropertyName("extra_ability_id")] public int? ExtraAbilityId { get; set; }

    public bool IsGain => Type is "applybuff" or "applybuffstack" or "applydebuff" or "applydebuffstack" or "refreshbuff" or "refreshdebuff";
    public bool IsLoss => Type is "removebuff" or "removebuffstack" or "removedebuff" or "removedebuffstack";
}

public class LogResourceSnapshot
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("event")] public string Event { get; set; } = string.Empty;
    [JsonPropertyName("ability_id")] public int? AbilityId { get; set; }
    /// <summary>
    /// The event is the activation of an ability (a cast event the log marks activation: an instant cast, or the cast
    /// logged with a begincast), not a cast-time ability's completion.
    /// </summary>
    [JsonPropertyName("activation")] public bool Activation { get; set; }
    [JsonPropertyName("resources")] public Dictionary<string, LogResourceValue> Resources { get; set; } = new();
}

public class LogResourceValue
{
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("max")] public double Max { get; set; }
}
