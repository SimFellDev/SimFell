using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// A party member's damage on itself of one of the hero's <see cref="Core.Domain.Hero.MemberEffectLogIds"/> (Aeona's Stagger
/// ticks): the member (actor ID), the amount and the part absorbs took.
/// </summary>
public class LogSelfDamage
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("target")] public int Target { get; set; }
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("absorbed")] public double Absorbed { get; set; }

    /// <summary>The log's <c>amount</c> + <c>absorbed</c>.</summary>
    [JsonIgnore] public double BeforeAbsorbs => Amount + Absorbed;
}
