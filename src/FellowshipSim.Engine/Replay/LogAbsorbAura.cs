using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public class LogAbsorbAura
{
    private string _type = string.Empty;

    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("type")]
    public string Type
    {
        get => _type;
        set
        {
            _type = value;
            AuraType = LogAuraTypes.Of(value);
        }
    }

    [JsonIgnore] public LogAuraType AuraType { get; private set; }

    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("source")] public int Source { get; set; }
    [JsonPropertyName("target")] public int Target { get; set; }
    [JsonPropertyName("absorb")] public double? Absorb { get; set; }
    [JsonPropertyName("duration_ms")] public double? DurationMs { get; set; }

    public bool IsApplication => AuraType == LogAuraType.ApplyBuff;
    public bool IsRemoval => AuraType == LogAuraType.RemoveBuff;
}
