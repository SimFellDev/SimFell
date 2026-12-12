using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public class LogAbsorbAura
{
    [JsonPropertyName(ReplayScriptFields.Time)] public double Time { get; set; }
    [JsonPropertyName(ReplayScriptFields.Type)] public LogAuraType Type { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityId)] public int AbilityId { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityName)] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.Source)] public int Source { get; set; }
    [JsonPropertyName(ReplayScriptFields.Target)] public int Target { get; set; }
    [JsonPropertyName(ReplayScriptFields.Absorb)] public double? Absorb { get; set; }
    [JsonPropertyName(ReplayScriptFields.DurationMs)] public double? DurationMs { get; set; }

    public bool IsApplication => Type == LogAuraType.ApplyBuff;
    public bool IsRemoval => Type == LogAuraType.RemoveBuff;
}
