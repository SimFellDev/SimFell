using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// A heal of the player's or on the player (a <c>heal</c> event): its ability, caster and target (actor IDs), the log's
/// <c>amount</c> and <c>overheal</c>, its <c>hitType</c>, whether it is a periodic tick, and the target's health in the event.
/// </summary>
public class LogHeal
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("source")] public int Source { get; set; }
    [JsonPropertyName("target")] public int Target { get; set; }
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("overheal")] public double Overheal { get; set; }
    [JsonPropertyName("hit_type")] public int? HitType { get; set; }
    [JsonPropertyName("tick")] public bool Tick { get; set; }
    /// <summary>The target's health in the event, before or after the heal. Null when the event has none.</summary>
    [JsonPropertyName("hp")] public double? Hp { get; set; }
    [JsonPropertyName("max_hp")] public double? MaxHp { get; set; }

    /// <summary>The heal before the target's missing health limits it: <c>amount</c> + <c>overheal</c>.</summary>
    public double Raw => Amount + Overheal;

    /// <summary>True for a crit: <see cref="ReplayScriptBuilder.HitTypeCrit"/> or <see cref="ReplayScriptBuilder.HitTypeGrievousCrit"/>.</summary>
    public bool Crit => HitType is ReplayScriptBuilder.HitTypeCrit or ReplayScriptBuilder.HitTypeGrievousCrit;
}
