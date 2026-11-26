using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// An absorb's <c>applybuff</c>, <c>refreshbuff</c> or <c>removebuff</c> with the player as caster or target: its log ID, its
/// caster and target (actor IDs), its <c>absorb</c> (the amount at an application, the amount left at a removal, none at a
/// refresh) and its duration.
/// </summary>
public class LogAbsorbAura
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("type")] public string Type { get; set; } = string.Empty;
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("source")] public int Source { get; set; }
    [JsonPropertyName("target")] public int Target { get; set; }
    [JsonPropertyName("absorb")] public double? Absorb { get; set; }
    [JsonPropertyName("duration_ms")] public double? DurationMs { get; set; }

    public bool IsApplication => Type == "applybuff";
    public bool IsRemoval => Type == "removebuff";
}
