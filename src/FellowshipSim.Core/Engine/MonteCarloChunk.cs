namespace FellowshipSim.Core.Engine;

/// <summary>
/// One chunk of a Monte Carlo run's fights (<see cref="MonteCarloSimulator.RunChunk"/>): its running totals, which
/// <see cref="MonteCarloSimulator.Combine"/> merges in chunk order to the run's result. Every member survives a JSON
/// round trip to the last bit (with named floating-point literals allowed: an empty chunk's Min and Max are infinite), so
/// a run's chunks can run in other processes, such as the browser app's workers, and still give the same result.
/// </summary>
public sealed class MonteCarloChunk
{
    public int Index { get; init; }

    /// <summary>Fights, and the running mean and sum of squared deviations of their DPS (Welford's).</summary>
    public long Count { get; init; }
    public double Mean { get; init; }
    public double M2 { get; init; }
    public double Min { get; init; }
    public double Max { get; init; }

    /// <summary>The fights' damage and lengths in seconds, added up.</summary>
    public double DamageSum { get; init; }
    public double LengthSum { get; init; }

    public Dictionary<string, double> AbilityDamage { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Each of the chunk's fights' damage, in fight order, when the run keeps it; else empty.</summary>
    public double[] FightDamage { get; init; } = [];

    /// <summary>Each of the chunk's fights' DPS, in fight order.</summary>
    public double[] FightDps { get; init; } = [];

    /// <summary>The fights' report: damage over time, sources, auras and the sampled fights.</summary>
    public ReportTotals Report { get; init; } = new();

    /// <summary>
    /// The chunk's fights' values <c>target_error</c> reads (<see cref="TargetErrorMoments"/>): their DPS, or external
    /// healing required in a tank's sim. A process that merges chunks in order (the browser app's page) reads them alone.
    /// </summary>
    public TargetErrorMoments ErrorMoments { get; init; }

    public sealed class ReportTotals
    {
        public int Fights { get; init; }
        public double[] DamageSum { get; init; } = [];
        public List<BandFight> Band { get; init; } = [];
        public List<SampleFight> Samples { get; init; } = [];
        public double[] SpiritSum { get; init; } = [];
        public int[] SpiritFights { get; init; } = [];
        public double SpiritMax { get; init; }
        /// <summary>Each damage source, in the order the fights first met it.</summary>
        public List<SourceTotals> Sources { get; init; } = [];
        /// <summary>Each aura, in the order the fights first met it.</summary>
        public List<AuraTotals> Auras { get; init; } = [];
        public double PrimaryDamage { get; init; }
        public double BossDamage { get; init; }
        /// <summary>The damage to every enemy while a boss is in combat, added up.</summary>
        public double BossFightDamage { get; init; }
        public double BossSeconds { get; init; }
        public double TargetSeconds { get; init; }
        /// <summary>The whole seconds of the longest fight.</summary>
        public int LongestSeconds { get; init; }
        /// <summary>A dungeon's party damage each second, added up; empty for training dummies.</summary>
        public double[] PartyDamageSum { get; init; } = [];
        /// <summary>The party's damage, and the hero's damage to each enemy up to the health it lost, added up.</summary>
        public double PartyDamage { get; init; }
        public double HeroPartyDamage { get; init; }
        /// <summary>The party's damage and the hero's to the boss fights' enemies, added up.</summary>
        public double PartyBossFightDamage { get; init; }
        public double HeroPartyBossFightDamage { get; init; }
        /// <summary>The party's damage taken, the hero's healing and the deaths; null for fights with none of them.</summary>
        public HealthTotals? Health { get; init; }
    }

    /// <summary>
    /// The fights' damage taken, healing, absorbs and deaths (<see cref="FightRecorder"/>'s health tallies), each added up,
    /// rows in the order the fights first met them.
    /// </summary>
    public sealed class HealthTotals
    {
        /// <summary>The hero's damage taken by enemy ability.</summary>
        public List<TakenTotals> Taken { get; init; } = [];
        /// <summary>The hero's healing and absorbs by source.</summary>
        public List<HealingTotals> Healing { get; init; } = [];
        public long HeroDeaths { get; init; }
        /// <summary>The fights with a death of the hero.</summary>
        public long DeathFights { get; init; }
        /// <summary>The seconds of each such fight's first death, added up.</summary>
        public double FirstDeathSeconds { get; init; }
        public double DeadSeconds { get; init; }
        public List<DeathCauseTotals> DeathCauses { get; init; } = [];
        /// <summary>Every member's damage taken by enemy ability, and by member.</summary>
        public List<TakenTotals> PartyByAbility { get; init; } = [];
        public List<TakenTotals> PartyByMember { get; init; } = [];
        /// <summary>The deaths of each member other than the hero that took a hit or died.</summary>
        public List<MemberDeathTotals> MemberDeaths { get; init; } = [];
        /// <summary>The fights with every member dead at one time.</summary>
        public long EveryMemberDeadFights { get; init; }
        /// <summary>The hits on members other than the hero.</summary>
        public long OtherMemberHits { get; init; }
        /// <summary>The fights in which the hero's health changed.</summary>
        public long HealthChangedFights { get; init; }
        /// <summary>The external healing of a tank's sim (<see cref="Engine.ExternalHealing"/>); null for fights of no tank's sim.</summary>
        public ExternalHealingTotals? ExternalHealing { get; init; }
    }

    /// <summary>
    /// The fights' external healing: their interval, each fight's external healing required a second and its share of the
    /// hero's max health a second (count, mean and squared deviations), and the external healing at each second, added up,
    /// with the fights going at each second.
    /// </summary>
    public sealed record ExternalHealingTotals(double Interval, DpsMoments Amount, DpsMoments Share, double[] Sum, int[] Fights);

    /// <summary>One enemy ability's hits (or one member's, with ID 0 and no creature), added up.</summary>
    public sealed record TakenTotals(string Name, int Id, string? Creature, long Hits, double Unmitigated, double Mitigated, double Blocked,
        double Absorbed, double Amount, long Misses, long Dodges, long Parries, long Blocks, long Crits);

    /// <summary>One source's heals and absorbs, added up.</summary>
    public sealed record HealingTotals(string Name, int Id, long Heals, long HeroHeals, long Crits, double Amount, double Overheal,
        double HeroAmount, double HeroOverheal, long AbsorbApplications, double AbsorbApplied, double Absorbed);

    public sealed record DeathCauseTotals(string Name, int Id, long Deaths);

    public sealed record MemberDeathTotals(string Name, long Deaths);

    /// <summary>One of the first fights' damage each second, for the band of the damage over time.</summary>
    public sealed record BandFight(int Fight, float[] Damage);

    /// <summary>
    /// A sampled fight: its damage, aura spans, casts and Spirit Points, for the typical fight, and the hero's health share
    /// at the start of each second (null for a fight at full health throughout).
    /// </summary>
    public sealed record SampleFight(int Fight, double Damage, List<AuraSpans> Spans, List<CastReport> Casts, double[] Spirit, double[]? Health = null);

    public sealed record AuraSpans(string Name, bool OnTarget, List<double> Spans);

    public sealed record SourceTotals(string Name, double Damage, double Crits, long Casts, long Hits, int Id, string? Group = null);

    public sealed record AuraTotals(string Name, bool OnTarget, double UpSeconds, double StackSeconds, double AtMaxSeconds,
        double GapSeconds, long Applications, long Refreshes, long Gaps, int MaxStacks, int StackCap, int LogId);
}
