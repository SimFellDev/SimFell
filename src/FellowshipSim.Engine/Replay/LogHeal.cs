using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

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
    [JsonPropertyName("hp")] public double? Hp { get; set; }
    [JsonPropertyName("max_hp")] public double? MaxHp { get; set; }

    public double Raw => Amount + Overheal;

    public bool Crit => HitType is ReplayScriptBuilder.HitTypeCrit or ReplayScriptBuilder.HitTypeGrievousCrit;
}
