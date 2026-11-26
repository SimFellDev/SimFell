using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// A thread's fights' damage taken, healing, absorbs and deaths (<see cref="HealthRecorder"/>), added up; merged when the
/// run ends, and in a chunk's form <see cref="MonteCarloChunk.HealthTotals"/>. Rows keep the order the fights first met
/// them, so the chunks of a run merge to the run's totals in the same order.
/// </summary>
internal sealed class HealthTally
{
    /// <summary>The hero's damage taken by enemy ability (<see cref="TakenKey"/>).</summary>
    public readonly Dictionary<string, TakenTally> Taken = new(StringComparer.Ordinal);
    /// <summary>The hero's healing and absorbs by source name.</summary>
    public readonly Dictionary<string, HealTally> Healing = new(StringComparer.Ordinal);
    public long HeroDeaths, DeathFights;
    public double FirstDeathSeconds, DeadSeconds;
    /// <summary>The hero's deaths by the name of the enemy ability whose hit killed it.</summary>
    public readonly Dictionary<string, CauseTally> DeathCauses = new(StringComparer.Ordinal);
    /// <summary>Every member's damage taken by enemy ability (<see cref="TakenKey"/>), and by member name.</summary>
    public readonly Dictionary<string, TakenTally> PartyByAbility = new(StringComparer.Ordinal);
    public readonly Dictionary<string, TakenTally> PartyByMember = new(StringComparer.Ordinal);
    /// <summary>The deaths of each member other than the hero that took a hit or died, by name.</summary>
    public readonly Dictionary<string, long> MemberDeaths = new(StringComparer.Ordinal);
    public long EveryMemberDeadFights, OtherMemberHits, HealthChangedFights;

    /// <summary>
    /// The fights of a tank's sim (<see cref="ExternalHealing"/>): each fight's external healing required a second, and as a
    /// share of the hero's max health a second.
    /// </summary>
    public DpsMoments External, ExternalShare;
    /// <summary>Those fights' interval (<see cref="ExternalHealing.IntervalSeconds"/>).</summary>
    public double ExternalInterval;
    /// <summary>Those fights' external healing at each second, added up, and the fights going at each second.</summary>
    public double[] ExternalSum = [];
    public int[] ExternalFights = [];

    /// <summary>
    /// Adds a fight of a tank's sim: its external healing at each second up to <paramref name="seconds"/>, and over the
    /// fight's <paramref name="lengthSeconds"/>, of the hero's <paramref name="maxHealth"/>.
    /// </summary>
    public void AddExternal(double[] perSecond, int seconds, double lengthSeconds, double maxHealth, double interval)
    {
        double amount = 0;
        for (int i = 0; i < seconds; i++) amount += perSecond[i];
        double required = amount / lengthSeconds;
        External = External.Merge(new DpsMoments(1, required, 0));
        ExternalShare = ExternalShare.Merge(new DpsMoments(1, maxHealth > 0 ? required / maxHealth : 0, 0));
        ExternalInterval = interval;
        Grow(ref ExternalSum, ref ExternalFights, seconds);
        for (int i = 0; i < seconds; i++)
        {
            ExternalSum[i] += perSecond[i];
            ExternalFights[i]++;
        }
    }

    private static void Grow(ref double[] sum, ref int[] fights, int seconds)
    {
        if (sum.Length >= seconds) return;
        Array.Resize(ref sum, seconds);
        Array.Resize(ref fights, seconds);
    }

    /// <summary>The key of an enemy ability's row: its ID, name and creature.</summary>
    public static string TakenKey(int id, string name, string? creature) => $"{id}\u001f{name}\u001f{creature}";

    public TakenTally TakenRow(Dictionary<string, TakenTally> rows, string key, string name, int id, string? creature)
    {
        if (!rows.TryGetValue(key, out var row)) rows[key] = row = new TakenTally(name, id, creature);
        return row;
    }

    public HealTally HealRow(string name, int id)
    {
        if (!Healing.TryGetValue(name, out var row)) Healing[name] = row = new HealTally(name, id);
        return row;
    }

    public void AddCause(string name, int id)
    {
        if (!DeathCauses.TryGetValue(name, out var cause)) DeathCauses[name] = cause = new CauseTally(name, id);
        cause.Deaths++;
    }

    private bool IsEmpty => Taken.Count == 0 && Healing.Count == 0 && HeroDeaths == 0 && PartyByAbility.Count == 0 && MemberDeaths.Count == 0
        && HealthChangedFights == 0 && External.Count == 0;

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
            if (!DeathCauses.TryGetValue(name, out var mine)) DeathCauses[name] = mine = new CauseTally(name, cause.Id);
            mine.Deaths += cause.Deaths;
        }
        foreach (var (key, row) in other.PartyByAbility) TakenRow(PartyByAbility, key, row.Name, row.Id, row.Creature).Add(row);
        foreach (var (key, row) in other.PartyByMember) TakenRow(PartyByMember, key, row.Name, row.Id, row.Creature).Add(row);
        foreach (var (name, deaths) in other.MemberDeaths)
        {
            MemberDeaths.TryGetValue(name, out long mine);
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
            for (int i = 0; i < other.ExternalSum.Length; i++)
            {
                ExternalSum[i] += other.ExternalSum[i];
                ExternalFights[i] += other.ExternalFights[i];
            }
        }
    }

    /// <summary>These totals in a chunk's form; null when the fights had no hit, heal, absorb or death.</summary>
    public MonteCarloChunk.HealthTotals? ToTotals() => IsEmpty ? null : new()
    {
        Taken = Taken.Values.Select(t => t.ToTotals()).ToList(),
        Healing = Healing.Values.Select(h => new MonteCarloChunk.HealingTotals(h.Name, h.Id, h.Heals, h.HeroHeals, h.Crits, h.Amount,
            h.Overheal, h.HeroAmount, h.HeroOverheal, h.AbsorbApplications, h.AbsorbApplied, h.Absorbed)).ToList(),
        HeroDeaths = HeroDeaths,
        DeathFights = DeathFights,
        FirstDeathSeconds = FirstDeathSeconds,
        DeadSeconds = DeadSeconds,
        DeathCauses = DeathCauses.Values.Select(c => new MonteCarloChunk.DeathCauseTotals(c.Name, c.Id, c.Deaths)).ToList(),
        PartyByAbility = PartyByAbility.Values.Select(t => t.ToTotals()).ToList(),
        PartyByMember = PartyByMember.Values.Select(t => t.ToTotals()).ToList(),
        MemberDeaths = MemberDeaths.Select(m => new MonteCarloChunk.MemberDeathTotals(m.Key, m.Value)).ToList(),
        EveryMemberDeadFights = EveryMemberDeadFights,
        OtherMemberHits = OtherMemberHits,
        HealthChangedFights = HealthChangedFights,
        ExternalHealing = External.Count > 0
            ? new MonteCarloChunk.ExternalHealingTotals(ExternalInterval, External, ExternalShare, [.. ExternalSum], [.. ExternalFights])
            : null,
    };

    /// <summary>The totals of a chunk's form (none for null).</summary>
    public static HealthTally From(MonteCarloChunk.HealthTotals? totals)
    {
        var tally = new HealthTally();
        if (totals == null) return tally;
        foreach (var t in totals.Taken) tally.Taken[TakenKey(t.Id, t.Name, t.Creature)] = TakenTally.From(t);
        foreach (var h in totals.Healing)
        {
            tally.Healing[h.Name] = new HealTally(h.Name, h.Id)
            {
                Heals = h.Heals, HeroHeals = h.HeroHeals, Crits = h.Crits, Amount = h.Amount, Overheal = h.Overheal,
                HeroAmount = h.HeroAmount, HeroOverheal = h.HeroOverheal, AbsorbApplications = h.AbsorbApplications,
                AbsorbApplied = h.AbsorbApplied, Absorbed = h.Absorbed,
            };
        }
        tally.HeroDeaths = totals.HeroDeaths;
        tally.DeathFights = totals.DeathFights;
        tally.FirstDeathSeconds = totals.FirstDeathSeconds;
        tally.DeadSeconds = totals.DeadSeconds;
        foreach (var c in totals.DeathCauses) tally.DeathCauses[c.Name] = new CauseTally(c.Name, c.Id) { Deaths = c.Deaths };
        foreach (var t in totals.PartyByAbility) tally.PartyByAbility[TakenKey(t.Id, t.Name, t.Creature)] = TakenTally.From(t);
        foreach (var t in totals.PartyByMember) tally.PartyByMember[t.Name] = TakenTally.From(t);
        foreach (var m in totals.MemberDeaths) tally.MemberDeaths[m.Name] = m.Deaths;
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
        return tally;
    }

    // ------------------------------------------------------------------ the result's members

    /// <summary>The hero's damage taken amount over the fights' <paramref name="seconds"/>; null for fights with no hit on the hero.</summary>
    public double? MeanDtps(double seconds) => Taken.Count == 0 ? null : Taken.Values.Sum(t => t.Amount) / seconds;

    public double? MeanUnmitigatedDtps(double seconds) => Taken.Count == 0 ? null : Taken.Values.Sum(t => t.Unmitigated) / seconds;

    /// <summary>The hero's healing amount and absorbed amount over <paramref name="seconds"/>; null for fights with no heal or absorb.</summary>
    public double? MeanHps(double seconds) => Healing.Count == 0 ? null : Healing.Values.Sum(h => h.Amount + h.Absorbed) / seconds;

    /// <summary>The hero's healing with overhealing, and absorbs applied, over <paramref name="seconds"/>.</summary>
    public double? MeanRawHps(double seconds) =>
        Healing.Count == 0 ? null : Healing.Values.Sum(h => h.Amount + h.Overheal + h.AbsorbApplied) / seconds;

    /// <summary>Overhealing over healing with overhealing; null for fights with no heal.</summary>
    public double? OverhealShare()
    {
        double overheal = Healing.Values.Sum(h => h.Overheal), raw = Healing.Values.Sum(h => h.Amount + h.Overheal);
        return raw > 0 ? overheal / raw : null;
    }

    /// <summary>The hero's damage taken rows a fight, most amount first; null for fights with no hit on the hero.</summary>
    public List<DamageTakenReport>? DamageTaken(int fights)
    {
        if (Taken.Count == 0) return null;
        double n = Math.Max(1, fights), total = Taken.Values.Sum(t => t.Amount);
        return Taken.Values
            .OrderByDescending(t => t.Amount)
            .Select(t => new DamageTakenReport(t.Name, t.Id, t.Creature ?? "", t.Hits / n, t.Unmitigated / n, t.Mitigated / n, t.Blocked / n,
                t.Absorbed / n, t.Amount / n, t.Misses / n, t.Dodges / n, t.Parries / n, t.Blocks / n, t.Crits / n,
                total > 0 ? t.Amount / total : 0))
            .ToList();
    }

    /// <summary>
    /// The hero's healing rows a fight, most amount and absorbed first, with the casts of each source's ability
    /// (<paramref name="casts"/> by name); null for fights with no heal or absorb.
    /// </summary>
    public List<HealingReport>? HealingRows(int fights, Func<string, long> casts)
    {
        if (Healing.Count == 0) return null;
        double n = Math.Max(1, fights);
        return Healing.Values
            .OrderByDescending(h => h.Amount + h.Absorbed)
            .Select(h => new HealingReport(h.Name, h.Id, casts(h.Name) / n, h.Heals / n, h.Crits / n, h.Amount / n, h.Overheal / n,
                h.HeroHeals / n, h.HeroAmount / n, h.HeroOverheal / n, (h.Heals - h.HeroHeals) / n, (h.Amount - h.HeroAmount) / n,
                (h.Overheal - h.HeroOverheal) / n, h.AbsorbApplications / n, h.AbsorbApplied / n, h.Absorbed / n))
            .ToList();
    }

    /// <summary>The hero's deaths a fight; null for fights with no hit on the hero and no death of it.</summary>
    public DeathsReport? Deaths(int fights)
    {
        if (Taken.Count == 0 && HeroDeaths == 0) return null;
        double n = Math.Max(1, fights);
        return new DeathsReport(HeroDeaths / n, DeathFights / n, DeathFights > 0 ? FirstDeathSeconds / DeathFights : null, DeadSeconds / n,
            DeathCauses.Values.OrderByDescending(c => c.Deaths).Select(c => new DeathCauseReport(c.Name, c.Id, c.Deaths / n)).ToList());
    }

    /// <summary>The other members' deaths a fight; null for fights with no hit on another member and no death of one.</summary>
    public PartyDeathsReport? PartyDeaths(int fights)
    {
        if (MemberDeaths.Count == 0) return null;
        double n = Math.Max(1, fights);
        return new PartyDeathsReport(MemberDeaths.Select(m => new MemberDeathsReport(m.Key, m.Value / n)).ToList(), EveryMemberDeadFights / n);
    }

    /// <summary>The party's damage taken rows; null for fights with no hit on a member other than the hero.</summary>
    public PartyDamageTakenReport? PartyDamageTaken(int fights, double seconds)
    {
        if (OtherMemberHits == 0) return null;
        double n = Math.Max(1, fights);
        PartyDamageTakenRow Row(TakenTally t) =>
            new(t.Name, t.Id, t.Creature, t.Hits / n, t.Unmitigated / n, t.Absorbed / n, t.Amount / n, t.Amount / seconds);
        return new PartyDamageTakenReport(PartyByAbility.Values.OrderByDescending(t => t.Amount).Select(Row).ToList(),
            PartyByMember.Values.Select(Row).ToList());
    }

    /// <summary>The amount every member takes over <paramref name="seconds"/>; null where <see cref="PartyDamageTaken"/> is.</summary>
    public double? MeanPartyDtps(double seconds) => OtherMemberHits == 0 ? null : PartyByMember.Values.Sum(t => t.Amount) / seconds;

    /// <summary>The mean external healing at each second over the fights going then; null for fights of no tank's sim.</summary>
    public double[]? ExternalHealingTimeline()
    {
        if (External.Count == 0) return null;
        var mean = new double[ExternalSum.Length];
        for (int i = 0; i < mean.Length; i++) mean[i] = ExternalFights[i] > 0 ? ExternalSum[i] / ExternalFights[i] : 0;
        return mean;
    }

    /// <summary>
    /// The fights' values <c>target_error</c> reads in a tank's sim: external healing required a second, with the hero's
    /// unmitigated damage taken over <paramref name="seconds"/> for the margin's floor; null for fights of no tank's sim.
    /// </summary>
    public TargetErrorMoments? ExternalErrorMoments(double seconds) =>
        External.Count == 0 ? null : new TargetErrorMoments(External, Taken.Values.Sum(t => t.Unmitigated), seconds);

    /// <summary>One row of hits: an enemy ability's, or a member's.</summary>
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

        public static TakenTally From(MonteCarloChunk.TakenTotals t) => new(t.Name, t.Id, t.Creature)
        {
            Hits = t.Hits, Misses = t.Misses, Dodges = t.Dodges, Parries = t.Parries, Blocks = t.Blocks, Crits = t.Crits,
            Unmitigated = t.Unmitigated, Mitigated = t.Mitigated, Blocked = t.Blocked, Absorbed = t.Absorbed, Amount = t.Amount,
        };
    }

    /// <summary>One source's heals and absorbs.</summary>
    internal sealed class HealTally(string name, int id)
    {
        public string Name { get; } = name;
        public int Id { get; } = id;
        public long Heals, HeroHeals, Crits, AbsorbApplications;
        public double Amount, Overheal, HeroAmount, HeroOverheal, AbsorbApplied, Absorbed;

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
        }
    }

    /// <summary>The hero's deaths from one enemy ability.</summary>
    internal sealed class CauseTally(string name, int id)
    {
        public string Name { get; } = name;
        public int Id { get; } = id;
        public long Deaths;
    }
}
