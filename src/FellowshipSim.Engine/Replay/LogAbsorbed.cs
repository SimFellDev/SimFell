using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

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
