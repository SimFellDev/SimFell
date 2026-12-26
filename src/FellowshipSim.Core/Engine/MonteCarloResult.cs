namespace FellowshipSim.Core.Engine;

public class MonteCarloResult
{
    public FightSeeds Seeds { get; init; }
    public double MeanDps { get; init; }
    public double MinDps { get; init; }
    public double MaxDps { get; init; }
    public double StandardDeviation { get; init; }
    public double TotalMeanDamage { get; init; }
    public Dictionary<string, double> AbilityDpsBreakdown { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<double> IterationDamage { get; init; } = [];
    public DpsDistribution? Distribution { get; init; }
    public int Iterations { get; init; }
    public double? TargetError { get; init; }
    public double DurationSeconds { get; init; }
    public SimTimeline? Timeline { get; init; }
    public IReadOnlyList<AbilityReport> Abilities { get; init; } = [];
    public IReadOnlyList<BuffReport> Buffs { get; init; } = [];
    public IReadOnlyList<CastReport> Casts { get; init; } = [];
    public int? TypicalFight { get; init; }
    public IReadOnlyList<HitReport> Hits { get; init; } = [];
    public SpiritTimeline? Spirit { get; init; }
    public double PrimaryTargetDps { get; init; }
    public double BossDps { get; init; }
    public double BossFightDps { get; init; }
    public double? PartyDps { get; init; }
    public double? GroupDamageShare { get; init; }
    public double? GroupDamageShareBossFights { get; init; }
    public double? GroupDamageShareTrash { get; init; }

    public double? MeanDtps { get; init; }
    public double? MeanUnmitigatedDtps { get; init; }
    public double? MeanHps { get; init; }
    public double? MeanRawHps { get; init; }
    public double? OverhealShare { get; init; }
    public HealingByTarget? HealingByTarget { get; init; }
    public TankReport? Tank { get; init; }
    public DtpsReport? Dtps { get; init; }
    public IReadOnlyList<DamageTakenReport>? DamageTaken { get; init; }
    public IReadOnlyList<HealingReport>? Healing { get; init; }
    public DeathsReport? Deaths { get; init; }
    public PartyDeathsReport? PartyDeaths { get; init; }
    public PartyDamageTakenReport? PartyDamageTaken { get; init; }
    public double? MeanPartyDtps { get; init; }
    public HealthTimeline? HealthTimeline { get; init; }
    public IReadOnlyList<HitTakenReport>? HitsTaken { get; init; }
    public IReadOnlyList<HealReport>? Heals { get; init; }
    public IReadOnlyList<DeathReport>? DeathEvents { get; init; }

    public double? MeanExternalHealingRequired { get; init; }
    public double? MeanExternalHealingRequiredShare { get; init; }
    public double? ExternalHealingRequiredStandardDeviation { get; init; }
    public double? ExternalHealingRequiredShareStandardDeviation { get; init; }
    public IReadOnlyList<double>? ExternalHealingTimeline { get; init; }

    public HealingDeficitReport? HealingDeficit { get; init; }

    public HeroSeries? HeroSeries { get; init; }

    public DpsDistribution? HpsDistribution { get; init; }

    internal static Dictionary<string, double> DpsByName(IReadOnlyList<SourceDamage> damage, int fights, double seconds)
    {
        var dps = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (source, total) in damage) dps[source.Name] = (total / fights) / seconds;
        return dps;
    }
}
