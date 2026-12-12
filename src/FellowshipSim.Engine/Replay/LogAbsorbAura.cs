using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public class LogAbsorbAura
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("type")] public LogAuraType Type { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("source")] public int Source { get; set; }
    [JsonPropertyName("target")] public int Target { get; set; }
    [JsonPropertyName("absorb")] public double? Absorb { get; set; }
    [JsonPropertyName("duration_ms")] public double? DurationMs { get; set; }

    public bool IsApplication => Type == LogAuraType.ApplyBuff;
    public bool IsRemoval => Type == LogAuraType.RemoveBuff;
}
