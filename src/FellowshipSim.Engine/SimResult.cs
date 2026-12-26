using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine;

public sealed record SimResult(
    double MeanDps,
    double MinDps,
    double MaxDps,
    double StandardDeviation,
    IReadOnlyDictionary<string, double> AbilityDps,
    int Iterations,
    double DurationSeconds,
    SimTimeline? Timeline = null,
    IReadOnlyList<AbilityReport>? Abilities = null,
    IReadOnlyList<BuffReport>? Buffs = null,
    double? PrimaryTargetDps = null,
    IReadOnlyList<CastReport>? Casts = null,
    SpiritTimeline? Spirit = null,
    double? BossDps = null,
    IReadOnlyList<HitReport>? Hits = null,
    int? TypicalFight = null,
    double? PartyDps = null,
    double? GroupDamageShare = null,
    DpsDistribution? Distribution = null,
    double? TargetError = null,
    double? BossFightDps = null,
    double? GroupDamageShareBossFights = null,
    double? GroupDamageShareTrash = null,
    double? MeanDtps = null,
    double? MeanUnmitigatedDtps = null,
    double? MeanHps = null,
    double? MeanRawHps = null,
    double? OverhealShare = null,
    IReadOnlyList<DamageTakenReport>? DamageTaken = null,
    IReadOnlyList<HealingReport>? Healing = null,
    DeathsReport? Deaths = null,
    PartyDeathsReport? PartyDeaths = null,
    PartyDamageTakenReport? PartyDamageTaken = null,
    double? MeanPartyDtps = null,
    HealthTimeline? HealthTimeline = null,
    IReadOnlyList<HitTakenReport>? HitsTaken = null,
    IReadOnlyList<HealReport>? Heals = null,
    IReadOnlyList<DeathReport>? DeathEvents = null,
    double? MeanExternalHealingRequired = null,
    double? MeanExternalHealingRequiredShare = null,
    double? ExternalHealingRequiredStandardDeviation = null,
    double? ExternalHealingRequiredShareStandardDeviation = null,
    IReadOnlyList<double>? ExternalHealingTimeline = null,
    HeroSeries? HeroSeries = null,
    DpsDistribution? HpsDistribution = null,
    HealingByTarget? HealingByTarget = null,
    TankReport? Tank = null,
    DtpsReport? Dtps = null,
    HealingDeficitReport? HealingDeficit = null,
    IReadOnlyList<AppliedOverride>? Overrides = null)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public double Margin => DpsMoments.MarginOf(StandardDeviation, Iterations);

    [System.Text.Json.Serialization.JsonIgnore]
    public double MarginPercent => MeanExternalHealingRequired != null
        ? DpsMoments.MarginPercentOf(Dtps?.EhrpsStandardDeviation ?? 0, Iterations,
            Math.Max(Dtps?.Ehrps ?? 0, ExternalHealing.MarginFloorShare * (MeanUnmitigatedDtps ?? 0)))
        : DpsMoments.MarginPercentOf(StandardDeviation, Iterations, MeanDps);

    [System.Text.Json.Serialization.JsonIgnore]
    public double EhrpsMargin => DpsMoments.MarginOf(Dtps?.EhrpsStandardDeviation ?? 0, Iterations);

    [System.Text.Json.Serialization.JsonIgnore]
    public double? PartyDeathsAFight => HealingDeficit == null ? null : (Deaths?.Deaths ?? 0) + (PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0);

    public static SimResult From(MonteCarloResult result) => new(result.MeanDps, result.MinDps, result.MaxDps,
        result.StandardDeviation, result.AbilityDpsBreakdown, result.Iterations, result.DurationSeconds,
        result.Timeline, result.Abilities, result.Buffs, result.PrimaryTargetDps, result.Casts, result.Spirit, result.BossDps,
        result.Hits, result.TypicalFight, result.PartyDps, result.GroupDamageShare, result.Distribution, result.TargetError, result.BossFightDps,
        result.GroupDamageShareBossFights, result.GroupDamageShareTrash, result.MeanDtps, result.MeanUnmitigatedDtps, result.MeanHps,
        result.MeanRawHps, result.OverhealShare, result.DamageTaken, result.Healing, result.Deaths, result.PartyDeaths,
        result.PartyDamageTaken, result.MeanPartyDtps, result.HealthTimeline, result.HitsTaken, result.Heals, result.DeathEvents,
        result.MeanExternalHealingRequired, result.MeanExternalHealingRequiredShare, result.ExternalHealingRequiredStandardDeviation,
        result.ExternalHealingRequiredShareStandardDeviation, result.ExternalHealingTimeline,
        result.HeroSeries, result.HpsDistribution, result.HealingByTarget, result.Tank, result.Dtps, result.HealingDeficit);
}
