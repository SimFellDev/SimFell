using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

internal sealed class HealthTally
{
    public readonly Dictionary<TakenKey, TakenTally> Taken = new();
    public readonly Dictionary<TallyName, HealTally> Healing = new();
    public long HeroDeaths, DeathFights;
    public double FirstDeathSeconds, DeadSeconds;
    public readonly Dictionary<TallyName, CauseTally> DeathCauses = new();
    public readonly Dictionary<TakenKey, TakenTally> PartyByAbility = new();
    public readonly Dictionary<TallyName, TakenTally> PartyByMember = new();
    public readonly Dictionary<TallyName, long> MemberDeaths = new();
    public long EveryMemberDeadFights, OtherMemberHits, HealthChangedFights;

    public DpsMoments External, ExternalShare;
    public double ExternalInterval;
    public double[] ExternalSum = [];
    public int[] ExternalFights = [];

    public void AddExternal(double[] perSecond, int seconds, double lengthSeconds, double maxHealth, double interval)
    {
        var amount = 0.0;
        for (var i = 0; i < seconds; i++) amount += perSecond[i];
        var required = amount / lengthSeconds;
        External = External.Merge(new DpsMoments(1, required, 0));
        ExternalShare = ExternalShare.Merge(new DpsMoments(1, maxHealth > 0 ? required / maxHealth : 0, 0));
        ExternalInterval = interval;
        Grow(ref ExternalSum, ref ExternalFights, seconds);
        for (var i = 0; i < seconds; i++)
        {
            ExternalSum[i] += perSecond[i];
            ExternalFights[i]++;
        }
    }

    public double[] HealingSum = [], TakenSum = [], MitigatedSum = [], SelfSum = [];
    public int[] SeriesFights = [];
    public readonly List<double> FightHps = [];

    public void AddSeries(double[] healing, double[] taken, double[] mitigated, double[] self, int seconds, double lengthSeconds)
    {
        GrowSeries(seconds);
        var healed = 0.0;
        for (var i = 0; i < seconds; i++)
        {
            HealingSum[i] += healing[i];
            TakenSum[i] += taken[i];
            MitigatedSum[i] += mitigated[i];
            SelfSum[i] += self[i];
            SeriesFights[i]++;
            healed += healing[i];
        }
        FightHps.Add(healed / lengthSeconds);
    }

    private void GrowSeries(int seconds)
    {
        if (SeriesFights.Length >= seconds) return;
        Array.Resize(ref HealingSum, seconds);
        Array.Resize(ref TakenSum, seconds);
        Array.Resize(ref MitigatedSum, seconds);
        Array.Resize(ref SelfSum, seconds);
        Array.Resize(ref SeriesFights, seconds);
    }

    private static void Grow(ref double[] sum, ref int[] fights, int seconds)
    {
        if (sum.Length >= seconds) return;
        Array.Resize(ref sum, seconds);
        Array.Resize(ref fights, seconds);
    }

    public static TakenKey KeyOf(int id, string name, string? creature) => new(id, TallyName.Of(name), TallyName.Of(creature ?? ""));

    public TakenTally TakenRow<TKey>(Dictionary<TKey, TakenTally> rows, TKey key, string name, int id, string? creature) where TKey : notnull
    {
        if (!rows.TryGetValue(key, out var row)) rows[key] = row = new TakenTally(name, id, creature);
        return row;
    }

    public HealTally HealRow(TallyName name, int id)
    {
        if (!Healing.TryGetValue(name, out var row)) Healing[name] = row = new HealTally(name, id);
        return row;
    }

    public void AddCause(TallyName name, int id)
    {
        if (!DeathCauses.TryGetValue(name, out var cause)) DeathCauses[name] = cause = new CauseTally(name.Name, id);
        cause.Deaths++;
    }

    private bool IsEmpty => Taken.Count == 0 && Healing.Count == 0 && HeroDeaths == 0 && PartyByAbility.Count == 0 && MemberDeaths.Count == 0
        && HealthChangedFights == 0 && External.Count == 0 && FightHps.Count == 0;

    public void Merge(HealthTally other)
    {
        foreach (var (key, row) in other.Taken) TakenRow(Taken, key, row.Name, row.Id, row.Creature).Add(row);
        foreach (var (name, row) in other.Healing) HealRow(name, row.Id).Add(row);
        HeroDeaths += other.HeroDeaths;
        DeathFights += other.DeathFights;
        FirstDeathSeconds += other.FirstDeathSeconds;
        DeadSeconds += other.DeadSeconds;
        foreach (var (name, cause) in other.DeathCauses)
        {
            if (!DeathCauses.TryGetValue(name, out var mine)) DeathCauses[name] = mine = new CauseTally(name.Name, cause.Id);
            mine.Deaths += cause.Deaths;
        }
        foreach (var (key, row) in other.PartyByAbility) TakenRow(PartyByAbility, key, row.Name, row.Id, row.Creature).Add(row);
        foreach (var (key, row) in other.PartyByMember) TakenRow(PartyByMember, key, row.Name, row.Id, row.Creature).Add(row);
        foreach (var (name, deaths) in other.MemberDeaths)
        {
            MemberDeaths.TryGetValue(name, out var mine);
            MemberDeaths[name] = mine + deaths;
        }
        EveryMemberDeadFights += other.EveryMemberDeadFights;
        OtherMemberHits += other.OtherMemberHits;
        HealthChangedFights += other.HealthChangedFights;
        if (other.External.Count > 0)
        {
            External = External.Merge(other.External);
            ExternalShare = ExternalShare.Merge(other.ExternalShare);
            ExternalInterval = other.ExternalInterval;
            Grow(ref ExternalSum, ref ExternalFights, other.ExternalSum.Length);
            for (var i = 0; i < other.ExternalSum.Length; i++)
            {
                ExternalSum[i] += other.ExternalSum[i];
                ExternalFights[i] += other.ExternalFights[i];
            }
        }
        MergeSeries(other.HealingSum, other.TakenSum, other.MitigatedSum, other.SelfSum, other.SeriesFights, other.FightHps);
    }

    private void MergeSeries(double[] healing, double[] taken, double[] mitigated, double[] self, int[] fights, IEnumerable<double> fightHps)
    {
        GrowSeries(fights.Length);
        for (var i = 0; i < fights.Length; i++)
        {
            HealingSum[i] += healing[i];
            TakenSum[i] += taken[i];
            MitigatedSum[i] += mitigated[i];
            SelfSum[i] += self[i];
            SeriesFights[i] += fights[i];
        }
        FightHps.AddRange(fightHps);
    }

    public MonteCarloChunk.HealthTotals? ToTotals() => IsEmpty ? null : new()
    {
        Taken = Taken.Values.Select(t => t.ToTotals()).ToList(),
        Healing = Healing.Values.Select(h => new MonteCarloChunk.HealingTotals(h.Name, h.Id, h.Heals, h.HeroHeals, h.Crits, h.Amount,
            h.Overheal, h.HeroAmount, h.HeroOverheal, h.AbsorbApplications, h.AbsorbApplied, h.Absorbed, h.HeroAbsorbed)).ToList(),
        HeroDeaths = HeroDeaths,
        DeathFights = DeathFights,
        FirstDeathSeconds = FirstDeathSeconds,
        DeadSeconds = DeadSeconds,
        DeathCauses = DeathCauses.Values.Select(c => new MonteCarloChunk.DeathCauseTotals(c.Name, c.Id, c.Deaths)).ToList(),
        PartyByAbility = PartyByAbility.Values.Select(t => t.ToTotals()).ToList(),
        PartyByMember = PartyByMember.Values.Select(t => t.ToTotals()).ToList(),
        MemberDeaths = MemberDeaths.Select(m => new MonteCarloChunk.MemberDeathTotals(m.Key.Name, m.Value)).ToList(),
        EveryMemberDeadFights = EveryMemberDeadFights,
        OtherMemberHits = OtherMemberHits,
        HealthChangedFights = HealthChangedFights,
        ExternalHealing = External.Count > 0
            ? new MonteCarloChunk.ExternalHealingTotals(ExternalInterval, External, ExternalShare, [.. ExternalSum], [.. ExternalFights])
            : null,
        Series = FightHps.Count > 0
            ? new MonteCarloChunk.HeroSeriesTotals([.. HealingSum], [.. TakenSum], [.. MitigatedSum], [.. SelfSum], [.. SeriesFights], [.. FightHps])
            : null,
    };

    public static HealthTally From(MonteCarloChunk.HealthTotals? totals)
    {
        var tally = new HealthTally();
        if (totals == null) return tally;
        foreach (var taken in totals.Taken) tally.Taken[KeyOf(taken.Id, taken.Name, taken.Creature)] = TakenTally.From(taken);
        foreach (var healing in totals.Healing)
        {
            var source = TallyName.Of(healing.Name);
            tally.Healing[source] = new HealTally(source, healing.Id)
            {
                Heals = healing.Heals, HeroHeals = healing.HeroHeals, Crits = healing.Crits, Amount = healing.Amount, Overheal = healing.Overheal,
                HeroAmount = healing.HeroAmount, HeroOverheal = healing.HeroOverheal, AbsorbApplications = healing.AbsorbApplications,
                AbsorbApplied = healing.AbsorbApplied, Absorbed = healing.Absorbed, HeroAbsorbed = healing.HeroAbsorbed,
            };
        }
        tally.HeroDeaths = totals.HeroDeaths;
        tally.DeathFights = totals.DeathFights;
        tally.FirstDeathSeconds = totals.FirstDeathSeconds;
        tally.DeadSeconds = totals.DeadSeconds;
        foreach (var cause in totals.DeathCauses) tally.DeathCauses[TallyName.Of(cause.Name)] = new CauseTally(cause.Name, cause.Id) { Deaths = cause.Deaths };
        foreach (var taken in totals.PartyByAbility) tally.PartyByAbility[KeyOf(taken.Id, taken.Name, taken.Creature)] = TakenTally.From(taken);
        foreach (var taken in totals.PartyByMember) tally.PartyByMember[TallyName.Of(taken.Name)] = TakenTally.From(taken);
        foreach (var member in totals.MemberDeaths) tally.MemberDeaths[TallyName.Of(member.Name)] = member.Deaths;
        tally.EveryMemberDeadFights = totals.EveryMemberDeadFights;
        tally.OtherMemberHits = totals.OtherMemberHits;
        tally.HealthChangedFights = totals.HealthChangedFights;
        if (totals.ExternalHealing is { } external)
        {
            tally.External = external.Amount;
            tally.ExternalShare = external.Share;
            tally.ExternalInterval = external.Interval;
            tally.ExternalSum = [.. external.Sum];
            tally.ExternalFights = [.. external.Fights];
        }
        if (totals.Series is { } series) tally.MergeSeries(series.Healing, series.Taken, series.Mitigated, series.Self, series.Fights, series.FightHps);
        return tally;
    }

    public double? MeanDtps(double seconds) => Taken.Count == 0 ? null : Taken.Values.Sum(t => t.Amount) / seconds;

    public double? MeanUnmitigatedDtps(double seconds) => Taken.Count == 0 ? null : Taken.Values.Sum(t => t.Unmitigated) / seconds;

    public double? MeanHps(double seconds) => Healing.Count == 0 ? null : Healing.Values.Sum(h => h.Amount + h.Absorbed) / seconds;

    public double? MeanRawHps(double seconds) =>
        Healing.Count == 0 ? null : Healing.Values.Sum(h => h.Amount + h.Overheal + h.AbsorbApplied) / seconds;

    public double? OverhealShare()
    {
        var overheal = Healing.Values.Sum(h => h.Overheal);
        var raw = Healing.Values.Sum(h => h.Amount + h.Overheal);
        return raw > 0 ? overheal / raw : null;
    }

    public List<DamageTakenReport>? DamageTaken(int fights)
    {
        if (Taken.Count == 0) return null;
        double fightCount = Math.Max(1, fights);
        var total = Taken.Values.Sum(t => t.Amount);
        return Taken.Values
            .OrderByDescending(t => t.Amount)
            .Select(t => new DamageTakenReport(t.Name, t.Id, t.Creature ?? "", t.Hits / fightCount, t.Unmitigated / fightCount, t.Mitigated / fightCount, t.Blocked / fightCount,
                t.Absorbed / fightCount, t.Amount / fightCount, t.Misses / fightCount, t.Dodges / fightCount, t.Parries / fightCount, t.Blocks / fightCount, t.Crits / fightCount,
                total > 0 ? t.Amount / total : 0))
            .ToList();
    }

    public List<HealingReport>? HealingRows(int fights, Func<TallyName, long> casts)
    {
        if (Healing.Count == 0) return null;
        double fightCount = Math.Max(1, fights);
        return Healing.Values
            .OrderByDescending(h => h.Amount + h.Absorbed)
            .Select(h => new HealingReport(h.Name, h.Id, casts(h.Source) / fightCount, h.Heals / fightCount, h.Crits / fightCount, h.Amount / fightCount, h.Overheal / fightCount,
                h.HeroHeals / fightCount, h.HeroAmount / fightCount, h.HeroOverheal / fightCount, (h.Heals - h.HeroHeals) / fightCount, (h.Amount - h.HeroAmount) / fightCount,
                (h.Overheal - h.HeroOverheal) / fightCount, h.AbsorbApplications / fightCount, h.AbsorbApplied / fightCount, h.Absorbed / fightCount, h.HeroAbsorbed / fightCount))
            .ToList();
    }

    public DeathsReport? Deaths(int fights)
    {
        if (Taken.Count == 0 && HeroDeaths == 0) return null;
        double fightCount = Math.Max(1, fights);
        return new DeathsReport(HeroDeaths / fightCount, DeathFights / fightCount, DeathFights > 0 ? FirstDeathSeconds / DeathFights : null, DeadSeconds / fightCount,
            DeathCauses.Values.OrderByDescending(c => c.Deaths).Select(c => new DeathCauseReport(c.Name, c.Id, c.Deaths / fightCount)).ToList());
    }

    public PartyDeathsReport? PartyDeaths(int fights)
    {
        if (MemberDeaths.Count == 0) return null;
        double fightCount = Math.Max(1, fights);
        return new PartyDeathsReport(MemberDeaths.Select(m => new MemberDeathsReport(m.Key.Name, m.Value / fightCount)).ToList(), EveryMemberDeadFights / fightCount);
    }

    public PartyDamageTakenReport? PartyDamageTaken(int fights, double seconds)
    {
        if (OtherMemberHits == 0) return null;
        double fightCount = Math.Max(1, fights);
        PartyDamageTakenRow Row(TakenTally taken) =>
            new(taken.Name, taken.Id, taken.Creature, taken.Hits / fightCount, taken.Unmitigated / fightCount, taken.Absorbed / fightCount, taken.Amount / fightCount, taken.Amount / seconds);
        return new PartyDamageTakenReport(PartyByAbility.Values.OrderByDescending(t => t.Amount).Select(Row).ToList(),
            PartyByMember.Values.Select(Row).ToList());
    }

    public double? MeanPartyDtps(double seconds) => OtherMemberHits == 0 ? null : PartyByMember.Values.Sum(t => t.Amount) / seconds;

    public double[]? ExternalHealingTimeline()
    {
        if (External.Count == 0) return null;
        var mean = new double[ExternalSum.Length];
        for (var i = 0; i < mean.Length; i++) mean[i] = ExternalFights[i] > 0 ? ExternalSum[i] / ExternalFights[i] : 0;
        return mean;
    }

    public HeroSeries? Series()
    {
        if (FightHps.Count == 0) return null;
        double[] Mean(double[] sum)
        {
            var mean = new double[SeriesFights.Length];
            for (var i = 0; i < mean.Length; i++) mean[i] = SeriesFights[i] > 0 ? sum[i] / SeriesFights[i] : 0;
            return mean;
        }
        return new HeroSeries(Mean(HealingSum), Mean(TakenSum), Mean(MitigatedSum), Mean(SelfSum));
    }

    public TargetErrorMoments? ExternalErrorMoments(double seconds) =>
        External.Count == 0 ? null : new TargetErrorMoments(External, Taken.Values.Sum(t => t.Unmitigated), seconds);

    internal readonly record struct TakenKey(int Id, TallyName Name, TallyName Creature);

    internal sealed class TakenTally(string name, int id, string? creature)
    {
        public string Name { get; } = name;
        public int Id { get; } = id;
        public string? Creature { get; } = creature;
        public long Hits, Misses, Dodges, Parries, Blocks, Crits;
        public double Unmitigated, Mitigated, Blocked, Absorbed, Amount;

        public void Add(in DamageTaken taken)
        {
            Hits++;
            switch (taken.Outcome)
            {
                case IncomingHitOutcome.Miss: Misses++; break;
                case IncomingHitOutcome.Dodge: Dodges++; break;
                case IncomingHitOutcome.Parry: Parries++; break;
                case IncomingHitOutcome.Block: Blocks++; break;
                case IncomingHitOutcome.Crit: Crits++; break;
            }
            Unmitigated += taken.Unmitigated;
            Mitigated += taken.Mitigated;
            Blocked += taken.Blocked;
            Absorbed += taken.Absorbed;
            Amount += taken.Amount;
        }

        public void Add(TakenTally other)
        {
            Hits += other.Hits;
            Misses += other.Misses;
            Dodges += other.Dodges;
            Parries += other.Parries;
            Blocks += other.Blocks;
            Crits += other.Crits;
            Unmitigated += other.Unmitigated;
            Mitigated += other.Mitigated;
            Blocked += other.Blocked;
            Absorbed += other.Absorbed;
            Amount += other.Amount;
        }

        public MonteCarloChunk.TakenTotals ToTotals() =>
            new(Name, Id, Creature, Hits, Unmitigated, Mitigated, Blocked, Absorbed, Amount, Misses, Dodges, Parries, Blocks, Crits);

        public static TakenTally From(MonteCarloChunk.TakenTotals totals) => new(totals.Name, totals.Id, totals.Creature)
        {
            Hits = totals.Hits, Misses = totals.Misses, Dodges = totals.Dodges, Parries = totals.Parries, Blocks = totals.Blocks, Crits = totals.Crits,
            Unmitigated = totals.Unmitigated, Mitigated = totals.Mitigated, Blocked = totals.Blocked, Absorbed = totals.Absorbed, Amount = totals.Amount,
        };
    }

    internal sealed class HealTally(TallyName source, int id)
    {
        public TallyName Source { get; } = source;
        public string Name => Source.Name;
        public int Id { get; } = id;
        public long Heals, HeroHeals, Crits, AbsorbApplications;
        public double Amount, Overheal, HeroAmount, HeroOverheal, AbsorbApplied, Absorbed, HeroAbsorbed;

        public void Add(HealTally other)
        {
            Heals += other.Heals;
            HeroHeals += other.HeroHeals;
            Crits += other.Crits;
            AbsorbApplications += other.AbsorbApplications;
            Amount += other.Amount;
            Overheal += other.Overheal;
            HeroAmount += other.HeroAmount;
            HeroOverheal += other.HeroOverheal;
            AbsorbApplied += other.AbsorbApplied;
            Absorbed += other.Absorbed;
            HeroAbsorbed += other.HeroAbsorbed;
        }
    }

    internal sealed class CauseTally(string name, int id)
    {
        public string Name { get; } = name;
        public int Id { get; } = id;
        public long Deaths;
    }
}
