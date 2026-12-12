using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public class LogSelfDamage
{
    [JsonPropertyName(ReplayScriptFields.Time)] public double Time { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityId)] public int AbilityId { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityName)] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.Target)] public int Target { get; set; }
    [JsonPropertyName(ReplayScriptFields.Amount)] public double Amount { get; set; }
    [JsonPropertyName(ReplayScriptFields.Absorbed)] public double Absorbed { get; set; }

    [JsonPropertyName(ReplayScriptFields.AbsorbLeft)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? AbsorbLeft { get; set; }

    [JsonIgnore] public double BeforeAbsorbs => Absorbed + LoggedHit.HealthLostOf(Amount, Absorbed, AbsorbLeft ?? 0);
}
