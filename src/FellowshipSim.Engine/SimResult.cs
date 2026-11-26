using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine;

/// <summary>
/// A Monte Carlo sim's DPS: mean, lowest and highest fight, standard deviation, and each ability's mean DPS; with its
/// damage over time, each damage source's casts, hits and crits, each buff's and debuff's uptime, one typical fight's
/// casts and hits in order, Spirit Points over the fight, the DPS to bosses and the DPS to every enemy while a boss is in combat, each over the seconds a boss is in combat, and a dungeon's party DPS and the hero's share of the party's damage, the fights by DPS, and the target error a sim ran to.
/// Beside DPS it has the hero's damage taken, healing and absorbs, deaths and health over the fight, the party's damage
/// taken and deaths, and the typical fight's hits taken, heals and deaths (<see cref="MonteCarloResult"/>'s members of the
/// same names), each null for a sim with none of what it counts. A result saved before those were recorded has them null.
/// <see cref="TypicalFight"/> is the typical fight's index in the sim: its seed is the sim's first seed plus the index.
/// </summary>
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
    IReadOnlyList<DeathReport>? DeathEvents = null)
{
    /// <summary>The margin of error of <see cref="MeanDps"/> at 95% confidence, in DPS.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double Margin => DpsMoments.MarginOf(StandardDeviation, Iterations);

    /// <summary>The margin of error of <see cref="MeanDps"/> at 95% confidence, in percent of it; infinite for a mean of 0.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public double MarginPercent => DpsMoments.MarginPercentOf(StandardDeviation, Iterations, MeanDps);

    public static SimResult From(MonteCarloResult result) => new(result.MeanDps, result.MinDps, result.MaxDps,
        result.StandardDeviation, result.AbilityDpsBreakdown, result.Iterations, result.DurationSeconds,
        result.Timeline, result.Abilities, result.Buffs, result.PrimaryTargetDps, result.Casts, result.Spirit, result.BossDps,
        result.Hits, result.TypicalFight, result.PartyDps, result.GroupDamageShare, result.Distribution, result.TargetError, result.BossFightDps,
        result.GroupDamageShareBossFights, result.GroupDamageShareTrash, result.MeanDtps, result.MeanUnmitigatedDtps, result.MeanHps,
        result.MeanRawHps, result.OverhealShare, result.DamageTaken, result.Healing, result.Deaths, result.PartyDeaths,
        result.PartyDamageTaken, result.MeanPartyDtps, result.HealthTimeline, result.HitsTaken, result.Heals, result.DeathEvents);
}
