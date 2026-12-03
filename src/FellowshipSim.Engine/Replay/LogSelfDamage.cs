using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public class LogSelfDamage
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("target")] public int Target { get; set; }
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("absorbed")] public double Absorbed { get; set; }

    [JsonPropertyName("absorb_left")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? AbsorbLeft { get; set; }

    [JsonIgnore] public double BeforeAbsorbs => Absorbed + LoggedHit.HealthLostOf(Amount, Absorbed, AbsorbLeft ?? 0);
}
