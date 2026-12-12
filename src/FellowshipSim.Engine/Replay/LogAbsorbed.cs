using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public class LogAbsorbed
{
    [JsonPropertyName(ReplayScriptFields.Time)] public double Time { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityId)] public int AbilityId { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityName)] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.Source)] public int Source { get; set; }
    [JsonPropertyName(ReplayScriptFields.Target)] public int Target { get; set; }
    [JsonPropertyName(ReplayScriptFields.Attacker)] public UnitRef Attacker { get; set; } = new(0, 1);
    [JsonPropertyName(ReplayScriptFields.Amount)] public double Amount { get; set; }
    [JsonPropertyName(ReplayScriptFields.HitAbilityId)] public int? HitAbilityId { get; set; }
}
