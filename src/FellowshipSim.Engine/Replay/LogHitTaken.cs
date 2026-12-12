using System.Text.Json.Serialization;

namespace FellowshipSim.Engine.Replay;

public class LogHitTaken
{
    [JsonPropertyName(ReplayScriptFields.Time)] public double Time { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityId)] public int AbilityId { get; set; }
    [JsonPropertyName(ReplayScriptFields.AbilityName)] public string AbilityName { get; set; } = string.Empty;
    [JsonPropertyName(ReplayScriptFields.Source)] public UnitRef Source { get; set; } = new(0, 1);
    [JsonPropertyName(ReplayScriptFields.AbilityType)] public int? AbilityType { get; set; }
    [JsonPropertyName(ReplayScriptFields.Unmitigated)] public double Unmitigated { get; set; }
    [JsonPropertyName(ReplayScriptFields.Amount)] public double Amount { get; set; }
    [JsonPropertyName(ReplayScriptFields.Mitigated)] public double Mitigated { get; set; }
    [JsonPropertyName(ReplayScriptFields.Absorbed)] public double Absorbed { get; set; }
    [JsonPropertyName(ReplayScriptFields.Blocked)] public double Blocked { get; set; }
    [JsonPropertyName(ReplayScriptFields.Overkill)] public double Overkill { get; set; }
    [JsonPropertyName(ReplayScriptFields.HitType)] public int? HitType { get; set; }
    [JsonPropertyName(ReplayScriptFields.Tick)] public bool Tick { get; set; }
    [JsonPropertyName(ReplayScriptFields.Hp)] public double? Hp { get; set; }
    [JsonPropertyName(ReplayScriptFields.MaxHp)] public double? MaxHp { get; set; }

    [JsonIgnore] public bool Immune => HitType == (int)RawHitType.Immune;

    public double HealthAmount => Amount + Overkill;

    [JsonPropertyName(ReplayScriptFields.AbsorbLeft)] public double? AbsorbLeft { get; set; }

    [JsonPropertyName(ReplayScriptFields.AbsorbBefore)] public double? AbsorbBefore { get; set; }

    [JsonPropertyName(ReplayScriptFields.ResourceShares)] public Dictionary<int, double>? ResourceSharesAt { get; set; }

    [JsonPropertyName(ReplayScriptFields.FromPlayer)] public bool FromPlayer { get; set; }

    [JsonPropertyName(ReplayScriptFields.MitigationUnlogged)] public bool MitigationUnlogged { get; set; }

    [JsonPropertyName(ReplayScriptFields.ResourceSharesBefore)] public Dictionary<int, double>? ResourceSharesBefore { get; set; }

    public double? ResourceShare(int logType)
    {
        double? at = ResourceSharesAt != null && ResourceSharesAt.TryGetValue(logType, out var atShare) ? atShare : null;
        double? before = ResourceSharesBefore != null && ResourceSharesBefore.TryGetValue(logType, out var beforeShare) ? beforeShare : null;
        return at is { } atValue && before is { } beforeValue ? Math.Max(atValue, beforeValue) : at ?? before;
    }

    public bool SumHolds => Math.Abs(Unmitigated - (HealthAmount + Mitigated + Absorbed)) <= 1.0;
}
