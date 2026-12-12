using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public class LogHitTaken
{
    [JsonPropertyName("t")] public double Time { get; set; }
    [JsonPropertyName("ability_id")] public int AbilityId { get; set; }
    [JsonPropertyName("ability_name")] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName("source")] public UnitRef Source { get; set; } = new(0, 1);
    [JsonPropertyName("ability_type")] public int? AbilityType { get; set; }
    [JsonPropertyName("unmitigated")] public double Unmitigated { get; set; }
    [JsonPropertyName("amount")] public double Amount { get; set; }
    [JsonPropertyName("mitigated")] public double Mitigated { get; set; }
    [JsonPropertyName("absorbed")] public double Absorbed { get; set; }
    [JsonPropertyName("blocked")] public double Blocked { get; set; }
    [JsonPropertyName("overkill")] public double Overkill { get; set; }
    [JsonPropertyName("hit_type")] public int? HitType { get; set; }
    [JsonPropertyName("tick")] public bool Tick { get; set; }
    [JsonPropertyName("hp")] public double? Hp { get; set; }
    [JsonPropertyName("max_hp")] public double? MaxHp { get; set; }

    [JsonIgnore] public bool Immune => HitType == (int)RawHitType.Immune;

    public double HealthAmount => Amount + Overkill;

    [JsonPropertyName("absorb_left")] public double? AbsorbLeft { get; set; }

    [JsonPropertyName("absorb_before")] public double? AbsorbBefore { get; set; }

    [JsonPropertyName("resource_shares")] public Dictionary<int, double>? ResourceSharesAt { get; set; }

    [JsonPropertyName("from_player")] public bool FromPlayer { get; set; }

    [JsonPropertyName("mitigation_unlogged")] public bool MitigationUnlogged { get; set; }

    [JsonPropertyName("resource_shares_before")] public Dictionary<int, double>? ResourceSharesBefore { get; set; }

    public double? ResourceShare(int logType)
    {
        double? at = ResourceSharesAt != null && ResourceSharesAt.TryGetValue(logType, out var atShare) ? atShare : null;
        double? before = ResourceSharesBefore != null && ResourceSharesBefore.TryGetValue(logType, out var beforeShare) ? beforeShare : null;
        return at is { } atValue && before is { } beforeValue ? Math.Max(atValue, beforeValue) : at ?? before;
    }

    public bool SumHolds => Math.Abs(Unmitigated - (HealthAmount + Mitigated + Absorbed)) <= 1.0;
}
