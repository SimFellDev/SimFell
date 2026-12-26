using System.Text.Json.Serialization;

namespace FellowshipSim.Core.Engine;

public sealed class MonteCarloChunk
{
    public int Index { get; init; }

    public long Count { get; init; }
    public double Mean { get; init; }
    [JsonPropertyName("m2")]
    public double SquaredDeviations { get; init; }
    public double Min { get; init; }
    public double Max { get; init; }

    public double DamageSum { get; init; }
    public double LengthSum { get; init; }

    public Dictionary<string, double> AbilityDamage { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    public double[] FightDamage { get; init; } = [];

    public double[] FightDps { get; init; } = [];

    public ReportTotals Report { get; init; } = new();

    public TargetErrorMoments ErrorMoments { get; init; }

    internal static Dictionary<string, double> DamageByName(IReadOnlyList<SourceDamage> damage)
    {
        var byName = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var (source, total) in damage) byName[source.Name] = total;
        return byName;
    }

    public sealed class ReportTotals
    {
        public int Fights { get; init; }
        public double[] DamageSum { get; init; } = [];
        public List<BandFight> Band { get; init; } = [];
        public List<SampleFight> Samples { get; init; } = [];
        public double[] SpiritSum { get; init; } = [];
        public int[] SpiritFights { get; init; } = [];
        public double SpiritMax { get; init; }
        public List<SourceTotals> Sources { get; init; } = [];
        public List<AuraTotals> Auras { get; init; } = [];
        public double PrimaryDamage { get; init; }
        public double BossDamage { get; init; }
        public double BossFightDamage { get; init; }
        public double BossSeconds { get; init; }
        public double TargetSeconds { get; init; }
        public int LongestSeconds { get; init; }
        public double[] PartyDamageSum { get; init; } = [];
        public double PartyDamage { get; init; }
        public double HeroPartyDamage { get; init; }
        public double PartyBossFightDamage { get; init; }
        public double HeroPartyBossFightDamage { get; init; }
        public HealthTotals? Health { get; init; }
    }

    public sealed class HealthTotals
    {
        public List<TakenTotals> Taken { get; init; } = [];
        public List<HealingTotals> Healing { get; init; } = [];
        public long HeroDeaths { get; init; }
        public long DeathFights { get; init; }
        public double FirstDeathSeconds { get; init; }
        public double DeadSeconds { get; init; }
        public List<DeathCauseTotals> DeathCauses { get; init; } = [];
        public List<DeathCauseTotals> LethalCauses { get; init; } = [];
        public List<DeathCauseTotals> MissedDefensives { get; init; } = [];
        public List<TakenTotals> PartyByAbility { get; init; } = [];
        public List<TakenTotals> PartyByMember { get; init; } = [];
        public List<MemberDeathTotals> MemberDeaths { get; init; } = [];
        public long OtherMemberHits { get; init; }
        public long HealthChangedFights { get; init; }
        public long TankFights { get; init; }
        public DpsMoments Ehr { get; init; }
        public double SelfDamageAmount { get; init; }
        public double SelfDamageAbsorbed { get; init; }
        public double ActiveSeconds { get; init; }
        public double HealingDeduction { get; init; }
        public ExternalHealingTotals? ExternalHealing { get; init; }
        public HealingDeficitTotals? HealingDeficit { get; init; }
        public HeroSeriesTotals? Series { get; init; }
    }

    public sealed record HeroSeriesTotals(double[] Healing, double[] Taken, double[] Mitigated, double[] Self, int[] Fights, double[] FightHps);

    public sealed record ExternalHealingTotals(DpsMoments Amount, DpsMoments Share, double[] Sum, int[] Fights);

    public sealed record HealingDeficitTotals(double[] Sum, int[] Fights, double HeroAmount, List<MemberDeficitTotals> Members);

    public sealed record MemberDeficitTotals(string Name, double Amount);

    public sealed record TakenTotals(string Name, int Id, string? Creature, long Hits, double Unmitigated, double Mitigated, double Blocked,
        double Absorbed, double Amount, long Misses, long Dodges, long Parries, long Blocks, long Crits, double Avoided = 0, double Debuffed = 0,
        double Armor = 0, double Avoidance = 0, double DamageReduction = 0, double Staggered = 0, double OthersAbsorbed = 0);

    public sealed record HealingTotals(string Name, int Id, long Heals, long HeroHeals, long Crits, double Amount, double Overheal,
        double HeroAmount, double HeroOverheal, long AbsorbApplications, double AbsorbApplied, double Absorbed, double HeroAbsorbed = 0, long UndamagedHeals = 0, double UndamagedAmount = 0,
        double UndamagedOverheal = 0, double UndamagedAbsorbApplied = 0);

    public sealed record DeathCauseTotals(string Name, int Id, long Deaths);

    public sealed record MemberDeathTotals(string Name, long Deaths, List<DeathCauseTotals>? Causes = null);

    public sealed record BandFight(int Fight, float[] Damage);

    public sealed record SampleFight(int Fight, double Damage, List<AuraSpans> Spans, List<CastReport> Casts, double[] Spirit, double[]? Health = null);

    public sealed record AuraSpans(string Name, bool OnTarget, List<double> Spans);

    public sealed record SourceTotals(string Name, double Damage, double Crits, long Casts, long Hits, int Id, string? Group = null);

    public sealed record AuraTotals(string Name, bool OnTarget, double UpSeconds, double StackSeconds, double AtMaxSeconds,
        double GapSeconds, long Applications, long Refreshes, long Gaps, int MaxStacks, int StackCap, int LogId);
}
