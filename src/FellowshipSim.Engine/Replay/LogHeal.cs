using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public class LogHeal
{
    [JsonPropertyName(ReplayScriptFields.Time)] public double Time { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityId)] public int AbilityId { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityName)] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.Source)] public int Source { get; set; }
    [JsonPropertyName(ReplayScriptFields.Target)] public int Target { get; set; }
    [JsonPropertyName(ReplayScriptFields.Amount)] public double Amount { get; set; }
    [JsonPropertyName(ReplayScriptFields.Overheal)] public double Overheal { get; set; }
    [JsonPropertyName(ReplayScriptFields.HitType)] public int? HitType { get; set; }
    [JsonPropertyName(ReplayScriptFields.Tick)] public bool Tick { get; set; }
    [JsonPropertyName(ReplayScriptFields.Hp)] public double? Hp { get; set; }
    [JsonPropertyName(ReplayScriptFields.MaxHp)] public double? MaxHp { get; set; }

    public double Raw => Amount + Overheal;

    public bool Crit => HitType is ReplayScriptBuilder.HitTypeCrit or ReplayScriptBuilder.HitTypeGrievousCrit;
}
