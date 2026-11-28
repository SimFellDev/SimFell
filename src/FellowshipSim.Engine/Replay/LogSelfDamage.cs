using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// A party member's damage on itself of one of the hero's <see cref="Core.Domain.Hero.MemberEffectLogIds"/> (Aeona's Stagger
/// ticks): the member (actor ID), the amount, the part absorbs took and the member's absorb pool after it.
/// </summary>
public class LogSelfDamage
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("target")] public int Target { get; set; }
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("absorbed")] public double Absorbed { get; set; }

    /// <summary>The member's absorb pool after the damage (<c>targetResources.absorb</c>); null when the event has none.</summary>
    [JsonPropertyName("absorb_left")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? AbsorbLeft { get; set; }

    /// <summary>
    /// The damage before absorbs: <c>absorbed</c> plus the health lost (<see cref="LoggedHit.HealthLostOf"/>). The log's
    /// <c>amount</c> has the absorbed part in it, so <c>amount</c> + <c>absorbed</c> counts it twice.
    /// </summary>
    [JsonIgnore] public double BeforeAbsorbs => Absorbed + LoggedHit.HealthLostOf(Amount, Absorbed, AbsorbLeft ?? 0);
}
