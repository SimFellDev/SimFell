using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// A hit on the player from an actor that is no player (a <c>damage</c> event): its enemy, its ability and the ability's
/// FellowshipLogs type, the log's <c>unmitigatedAmount</c>, <c>amount</c>, <c>mitigated</c>, <c>absorbed</c>,
/// <c>blocked</c> and <c>overkill</c>, its <c>hitType</c> (<see cref="RawHitType"/>), whether it is a periodic tick, and the
/// player's health in the event (<c>targetResources</c>, before or after the hit).
/// </summary>
public class LogHitTaken
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("source")] public UnitRef Source { get; set; } = new(0, 1);
    /// <summary>The ability's <c>type</c> in the report's <c>master_data.abilities</c>; null when the report has none.</summary>
    [JsonPropertyName("ability_type")] public int? AbilityType { get; set; }
    [JsonPropertyName("unmitigated")] public double Unmitigated { get; set; }
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("mitigated")] public double Mitigated { get; set; }
    [JsonPropertyName("absorbed")] public double Absorbed { get; set; }
    [JsonPropertyName("blocked")] public double Blocked { get; set; }
    [JsonPropertyName("overkill")] public double Overkill { get; set; }
    [JsonPropertyName("hit_type")] public int? HitType { get; set; }
    [JsonPropertyName("tick")] public bool Tick { get; set; }
    /// <summary>The player's health in the event: before the hit or after it, as the log has it. Null when the event has none.</summary>
    [JsonPropertyName("hp")] public double? Hp { get; set; }
    [JsonPropertyName("max_hp")] public double? MaxHp { get; set; }

    /// <summary>
    /// The hit's amount to health with no cap at the health left: <c>amount</c> + <c>overkill</c>. The log caps its amount
    /// at the player's health and has the rest as overkill, and the engine's amount has no cap (<see cref="Core.Domain.DamageTaken"/>).
    /// </summary>
    public double HealthAmount => Amount + Overkill;

    /// <summary>The player's absorb pool after the hit (<c>targetResources.absorb</c>); null when the event has none.</summary>
    [JsonPropertyName("absorb_left")] public double? AbsorbLeft { get; set; }

    /// <summary>
    /// The player's absorb pool before the hit: the <c>absorb</c> of the player's resources at the player's latest event before
    /// it (an enemy's cast event aside, which has the resources after its hit); null when no event before has one.
    /// </summary>
    [JsonPropertyName("absorb_before")] public double? AbsorbBefore { get; set; }

    /// <summary>
    /// The share of its maximum of each resource the replay sets at hits taken (<see cref="LogResources.LogResource.AtHitsTaken"/>),
    /// by log resource type: in the hit's <c>targetResources</c>. Null when the hero has no such resource.
    /// </summary>
    [JsonPropertyName("resource_shares")] public Dictionary<int, double>? ResourceSharesAt { get; set; }

    /// <summary>
    /// True for a hit from a player (another hero's Stagger ticks, Xavian's Aura of Solace transfers, a player's own abilities
    /// in a dungeon that turns them on the player): <see cref="ReplayObservations.HitsFromPlayers"/>.
    /// </summary>
    [JsonPropertyName("from_player")] public bool FromPlayer { get; set; }

    /// <summary>The same shares at the player's latest event before the hit with them (an enemy's cast event aside).</summary>
    [JsonPropertyName("resource_shares_before")] public Dictionary<int, double>? ResourceSharesBefore { get; set; }

    /// <summary>
    /// The share of resource <paramref name="logType"/> the hit reads: the higher of the hit's reading and the reading before
    /// it. Helena's Toughness tier at a hit is that of the higher one (HelenaToughnessTierLogTests).
    /// </summary>
    public double? ResourceShare(int logType)
    {
        double? at = ResourceSharesAt != null && ResourceSharesAt.TryGetValue(logType, out double a) ? a : null;
        double? before = ResourceSharesBefore != null && ResourceSharesBefore.TryGetValue(logType, out double b) ? b : null;
        return at is { } x && before is { } y ? Math.Max(x, y) : at ?? before;
    }

    /// <summary>
    /// True when <c>unmitigated</c> = <see cref="HealthAmount"/> + <c>mitigated</c> + <c>absorbed</c>, to within 1. The logged
    /// amount subtracts the absorb left after the hit (game serializer 0x145275470, builder 0x145296FB0), and FellowshipLogs'
    /// <c>mitigated</c> is its own number, which breaks the sum on 6.1% of the enemies' hits on players.
    /// </summary>
    public bool SumHolds => Math.Abs(Unmitigated - (HealthAmount + Mitigated + Absorbed)) <= 1.0;
}
