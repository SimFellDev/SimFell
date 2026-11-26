using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The part of a hit an absorb took (an <c>absorbed</c> event): the absorb's log ID, its caster and target (actor IDs), the
/// hit's attacker and ability (<c>extraAbilityGameID</c>), and the amount.
/// </summary>
public class LogAbsorbed
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("source")] public int Source { get; set; }
    [JsonPropertyName("target")] public int Target { get; set; }
    [JsonPropertyName("attacker")] public UnitRef Attacker { get; set; } = new(0, 1);
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("hit_ability_id")] public int? HitAbilityId { get; set; }
}
