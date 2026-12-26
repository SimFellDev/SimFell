using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

internal sealed class HealthTally
{
    public readonly Dictionary<TakenKey, TakenTally> Taken = new();
    public readonly Dictionary<TallyName, HealTally> Healing = new();
    public long HeroDeaths, DeathFights;
    public double FirstDeathSeconds, DeadSeconds;
    public readonly Dictionary<TallyName, CauseTally> DeathCauses = new();
    public readonly Dictionary<TallyName, CauseTally> LethalCauses = new();
    public readonly Dictionary<TallyName, CauseTally> MissedDefensives = new();
    public readonly Dictionary<TakenKey, TakenTally> PartyByAbility = new();
    public readonly Dictionary<TallyName, TakenTally> PartyByMember = new();
    public readonly Dictionary<TallyName, long> MemberDeaths = new();
    public readonly Dictionary<TallyName, Dictionary<TallyName, CauseTally>> MemberDeathCauses = new();
    public readonly SecondsTally Deficit = new();
    public readonly Dictionary<TallyName, double> MemberDeficits = new();
    public double HeroDeficit;
    public long OtherMemberHits, HealthChangedFights, TankFights;

    public DpsMoments External, ExternalShare, Ehr;
    public readonly SecondsTally ExternalSeconds = new();
    public double SelfDamageAmount, SelfDamageAbsorbed, ActiveSeconds, HealingDeduction;

    public void AddEhr(double required, double lengthSeconds) => Ehr = Ehr.Merge(new DpsMoments(1, required / lengthSeconds, 0));

    public void AddExternal(double[] perSecond, int seconds, double lengthSeconds, double taken)
    {
        var amount = ExternalSeconds.Add(perSecond, seconds);
        var required = amount / lengthSeconds;
        External = External.Merge(new DpsMoments(1, required, 0));
        ExternalShare = ExternalShare.Merge(new DpsMoments(1, taken > 0 ? amount / taken : 0, 0));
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

    public void AddCause(TallyName name, int id) => Count(DeathCauses, name, id, 1);

    public void AddMemberCause(TallyName member, TallyName name, int id, long count = 1)
    {
        if (!MemberDeathCauses.TryGetValue(member, out var causes)) MemberDeathCauses[member] = causes = new();
        Count(causes, name, id, count);
    }

    public void AddMemberDeaths(TallyName member, long deaths) => MemberDeaths[member] = MemberDeaths.GetValueOrDefault(member) + deaths;

    public void AddMemberDeficit(TallyName member, double healing) => MemberDeficits[member] = MemberDeficits.GetValueOrDefault(member) + healing;

    public void AddLethal(TallyName name, int id) => Count(LethalCauses, name, id, 1);

    public void AddMissedDefensive(TallyName name, int id) => Count(MissedDefensives, name, id, 1);

    private static void Count(Dictionary<TallyName, CauseTally> causes, TallyName name, int id, long count)
    {
        if (!causes.TryGetValue(name, out var cause)) causes[name] = cause = new CauseTally(name.Name, id);
        cause.Deaths += count;
    }

    private static List<MonteCarloChunk.DeathCauseTotals> TotalsOf(Dictionary<TallyName, CauseTally> causes) =>
        causes.Values.Select(c => new MonteCarloChunk.DeathCauseTotals(c.Name, c.Id, c.Deaths)).ToList();

    private static List<DeathCauseReport> ReportOf(Dictionary<TallyName, CauseTally> causes, double fightCount) =>
        causes.Values.OrderByDescending(c => c.Deaths).Select(c => new DeathCauseReport(c.Name, c.Id, c.Deaths / fightCount)).ToList();

    private bool IsEmpty => Taken.Count == 0 && Healing.Count == 0 && HeroDeaths == 0 && PartyByAbility.Count == 0 && MemberDeaths.Count == 0
        && LethalCauses.Count == 0 && MissedDefensives.Count == 0
        && HealthChangedFights == 0 && TankFights == 0 && External.Count == 0 && Deficit.Fights.Count == 0 && FightHps.Count == 0 && Ehr.Count == 0 && SelfDamageAmount == 0
        && SelfDamageAbsorbed == 0 && ActiveSeconds == 0 && HealingDeduction == 0;

    public void Merge(HealthTally other)
    {
        foreach (var (key, row) in other.Taken) TakenRow(Taken, key, row.Name, row.Id, row.Creature).Add(row);
        foreach (var (name, row) in other.Healing) HealRow(name, row.Id).Add(row);
        HeroDeaths += other.HeroDeaths;
        DeathFights += other.DeathFights;
        FirstDeathSeconds += other.FirstDeathSeconds;
        DeadSeconds += other.DeadSeconds;
        foreach (var (name, cause) in other.DeathCauses) Count(DeathCauses, name, cause.Id, cause.Deaths);
        foreach (var (name, cause) in other.LethalCauses) Count(LethalCauses, name, cause.Id, cause.Deaths);
        foreach (var (name, cause) in other.MissedDefensives) Count(MissedDefensives, name, cause.Id, cause.Deaths);
        foreach (var (key, row) in other.PartyByAbility) TakenRow(PartyByAbility, key, row.Name, row.Id, row.Creature).Add(row);
        foreach (var (key, row) in other.PartyByMember) TakenRow(PartyByMember, key, row.Name, row.Id, row.Creature).Add(row);
        foreach (var (name, deaths) in other.MemberDeaths) AddMemberDeaths(name, deaths);
        foreach (var (member, causes) in other.MemberDeathCauses)
        {
            foreach (var (name, cause) in causes) AddMemberCause(member, name, cause.Id, cause.Deaths);
        }
        Deficit.Merge(other.Deficit.Sum, other.Deficit.Fights);
        HeroDeficit += other.HeroDeficit;
        foreach (var (name, healing) in other.MemberDeficits) AddMemberDeficit(name, healing);
        OtherMemberHits += other.OtherMemberHits;
        HealthChangedFights += other.HealthChangedFights;
        TankFights += other.TankFights;
        Ehr = Ehr.Merge(other.Ehr);
        SelfDamageAmount += other.SelfDamageAmount;
        SelfDamageAbsorbed += other.SelfDamageAbsorbed;
        ActiveSeconds += other.ActiveSeconds;
        HealingDeduction += other.HealingDeduction;
        if (other.External.Count > 0)
        {
            External = External.Merge(other.External);
            ExternalShare = ExternalShare.Merge(other.ExternalShare);
            ExternalSeconds.Merge(other.ExternalSeconds.Sum, other.ExternalSeconds.Fights);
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
            h.Overheal, h.HeroAmount, h.HeroOverheal, h.AbsorbApplications, h.AbsorbApplied, h.Absorbed, h.HeroAbsorbed, h.UndamagedHeals,
            h.UndamagedAmount, h.UndamagedOverheal, h.UndamagedAbsorbApplied)).ToList(),
        HeroDeaths = HeroDeaths,
        DeathFights = DeathFights,
        FirstDeathSeconds = FirstDeathSeconds,
        DeadSeconds = DeadSeconds,
        DeathCauses = TotalsOf(DeathCauses),
        LethalCauses = TotalsOf(LethalCauses),
        MissedDefensives = TotalsOf(MissedDefensives),
        PartyByAbility = PartyByAbility.Values.Select(t => t.ToTotals()).ToList(),
        PartyByMember = PartyByMember.Values.Select(t => t.ToTotals()).ToList(),
        MemberDeaths = MemberDeaths.Select(m => new MonteCarloChunk.MemberDeathTotals(m.Key.Name, m.Value,
            MemberDeathCauses.TryGetValue(m.Key, out var causes) ? TotalsOf(causes) : null)).ToList(),
        OtherMemberHits = OtherMemberHits,
        HealthChangedFights = HealthChangedFights,
        TankFights = TankFights,
        Ehr = Ehr,
        SelfDamageAmount = SelfDamageAmount,
        SelfDamageAbsorbed = SelfDamageAbsorbed,
        ActiveSeconds = ActiveSeconds,
        HealingDeduction = HealingDeduction,
        ExternalHealing = External.Count > 0
            ? new MonteCarloChunk.ExternalHealingTotals(External, ExternalShare, [.. ExternalSeconds.Sum], [.. ExternalSeconds.Fights])
            : null,
        HealingDeficit = Deficit.Fights.Count > 0
            ? new MonteCarloChunk.HealingDeficitTotals([.. Deficit.Sum], [.. Deficit.Fights], HeroDeficit,
                MemberDeficits.Select(m => new MonteCarloChunk.MemberDeficitTotals(m.Key.Name, m.Value)).ToList())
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
                UndamagedHeals = healing.UndamagedHeals, UndamagedAmount = healing.UndamagedAmount, UndamagedOverheal = healing.UndamagedOverheal,
                UndamagedAbsorbApplied = healing.UndamagedAbsorbApplied,
            };
        }
        tally.HeroDeaths = totals.HeroDeaths;
        tally.DeathFights = totals.DeathFights;
        tally.FirstDeathSeconds = totals.FirstDeathSeconds;
        tally.DeadSeconds = totals.DeadSeconds;
        foreach (var cause in totals.DeathCauses) Count(tally.DeathCauses, TallyName.Of(cause.Name), cause.Id, cause.Deaths);
        foreach (var cause in totals.LethalCauses) Count(tally.LethalCauses, TallyName.Of(cause.Name), cause.Id, cause.Deaths);
        foreach (var cause in totals.MissedDefensives) Count(tally.MissedDefensives, TallyName.Of(cause.Name), cause.Id, cause.Deaths);
        foreach (var taken in totals.PartyByAbility) tally.PartyByAbility[KeyOf(taken.Id, taken.Name, taken.Creature)] = TakenTally.From(taken);
        foreach (var taken in totals.PartyByMember) tally.PartyByMember[TallyName.Of(taken.Name)] = TakenTally.From(taken);
        foreach (var member in totals.MemberDeaths)
        {
            var name = TallyName.Of(member.Name);
            tally.AddMemberDeaths(name, member.Deaths);
            foreach (var cause in member.Causes ?? []) tally.AddMemberCause(name, TallyName.Of(cause.Name), cause.Id, cause.Deaths);
        }
        tally.OtherMemberHits = totals.OtherMemberHits;
        tally.HealthChangedFights = totals.HealthChangedFights;
        tally.TankFights = totals.TankFights;
        tally.Ehr = totals.Ehr;
        tally.SelfDamageAmount = totals.SelfDamageAmount;
        tally.SelfDamageAbsorbed = totals.SelfDamageAbsorbed;
        tally.ActiveSeconds = totals.ActiveSeconds;
        tally.HealingDeduction = totals.HealingDeduction;
        if (totals.ExternalHealing is { } external)
        {
            tally.External = external.Amount;
            tally.ExternalShare = external.Share;
            tally.ExternalSeconds.Merge(external.Sum, external.Fights);
        }
        if (totals.HealingDeficit is { } deficit)
        {
            tally.Deficit.Merge(deficit.Sum, deficit.Fights);
            tally.HeroDeficit = deficit.HeroAmount;
            foreach (var member in deficit.Members) tally.AddMemberDeficit(TallyName.Of(member.Name), member.Amount);
        }
        if (totals.Series is { } series) tally.MergeSeries(series.Healing, series.Taken, series.Mitigated, series.Self, series.Fights, series.FightHps);
        return tally;
    }

    public double? MeanDtps(double seconds) => Taken.Count == 0 ? null : Taken.Values.Sum(t => t.Amount) / seconds;

    public double? MeanUnmitigatedDtps(double seconds) => Taken.Count == 0 ? null : Taken.Values.Sum(t => t.WholeUnmitigated) / seconds;

    public double? MeanHps(double seconds) => Healing.Count == 0 ? null : Healing.Values.Sum(h => h.Amount + h.Absorbed) / seconds;

    public double? MeanRawHps(double seconds) => Healing.Count == 0 ? null : Healing.Values.Sum(h => h.Raw) / seconds;

    public double? OverhealShare() => ShareOf(Healing.Values.Sum(h => h.Overheal), Healing.Values.Sum(h => h.Raw));

    private static double? ShareOf(double part, double whole) => whole > 0 ? part / whole : null;

    public HealingByTarget? ByTarget(double seconds)
    {
        if (Healing.Count == 0) return null;
        var rows = Healing.Values;
        var selfOverheal = rows.Sum(h => h.HeroOverheal);
        var otherOverheal = rows.Sum(h => h.Overheal - h.HeroOverheal);
        return new HealingByTarget(rows.Sum(h => h.HeroAmount) / seconds, selfOverheal / seconds, rows.Sum(h => h.HeroAbsorbed) / seconds,
            rows.Sum(h => h.Amount - h.HeroAmount) / seconds, otherOverheal / seconds, rows.Sum(h => h.Absorbed - h.HeroAbsorbed) / seconds,
            rows.Sum(h => h.AbsorbApplied) / seconds, rows.Sum(h => h.UndamagedAmount) / seconds, rows.Sum(h => h.UndamagedOverheal) / seconds,
            rows.Sum(h => h.UndamagedAbsorbApplied) / seconds, ShareOf(selfOverheal, rows.Sum(h => h.HeroRaw)),
            ShareOf(otherOverheal, rows.Sum(h => h.Raw - h.HeroRaw)));
    }

    public TankReport? Tank(double seconds, int fights)
    {
        double fightCount = Math.Max(1, fights);
        if (TankFights == 0 || Taken.Count == 0) return null;
        var rows = Taken.Values;
        var amount = rows.Sum(t => t.Amount);
        var absorbed = rows.Sum(t => t.Absorbed);
        var selfHealing = Healing.Values.Sum(h => h.HeroAmount);
        var selfAbsorbed = Healing.Values.Sum(h => h.HeroAbsorbed);
        var mitigation = new MitigationReport(rows.Sum(t => t.WholeUnmitigated) / seconds, rows.Sum(t => t.Avoided) / seconds, rows.Sum(t => t.Armor) / seconds,
            rows.Sum(t => t.Avoidance) / seconds, rows.Sum(t => t.Blocked) / seconds, rows.Sum(t => t.DamageReduction) / seconds,
            rows.Sum(t => t.Debuffed) / seconds, absorbed / seconds, amount / seconds);
        return new TankReport(ShareOf(selfHealing + selfAbsorbed, amount + absorbed), selfHealing / seconds, Healing.Values.Sum(h => h.HeroOverheal) / seconds,
            selfAbsorbed / seconds, amount / seconds, absorbed / seconds, mitigation, LethalCauses.Values.Sum(c => c.Deaths) / fightCount,
            ReportOf(LethalCauses, fightCount), ReportOf(MissedDefensives, fightCount));
    }

    public DtpsTotals? DtpsTotals()
    {
        if (Taken.Count == 0) return null;
        var rows = Taken.Values;
        return new DtpsTotals(rows.Sum(t => t.Amount) + SelfDamageAmount, rows.Sum(t => t.Absorbed) + SelfDamageAbsorbed, rows.Sum(t => t.Staggered),
            rows.Sum(t => t.OthersAbsorbed), rows.Sum(t => t.Mitigated), SelfDamageAmount + SelfDamageAbsorbed, HealingDeduction, ActiveSeconds);
    }

    public DtpsReport? Dtps(double seconds) =>
        DtpsTotals() is { } totals ? DtpsReport.Of(totals, seconds, Ehr.Count > 0 ? Ehr.StandardDeviation : null) : null;

    public List<DamageTakenReport>? DamageTaken(int fights)
    {
        if (Taken.Count == 0) return null;
        double fightCount = Math.Max(1, fights);
        var total = Taken.Values.Sum(t => t.Amount);
        return Taken.Values
            .OrderByDescending(t => t.Amount)
            .Select(t => new DamageTakenReport(t.Name, t.Id, t.Creature ?? "", t.Hits / fightCount, t.WholeUnmitigated / fightCount, t.WholeMitigated / fightCount,
                t.Blocked / fightCount, t.Absorbed / fightCount, t.Amount / fightCount, t.Misses / fightCount, t.Dodges / fightCount, t.Parries / fightCount,
                t.Blocks / fightCount, t.Crits / fightCount, total > 0 ? t.Amount / total : 0, t.Avoided / fightCount, t.Debuffed / fightCount,
                t.Armor / fightCount, t.Avoidance / fightCount, t.DamageReduction / fightCount))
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
                (h.Overheal - h.HeroOverheal) / fightCount, h.AbsorbApplications / fightCount, h.AbsorbApplied / fightCount, h.Absorbed / fightCount, h.HeroAbsorbed / fightCount,
                h.UndamagedHeals / fightCount, h.UndamagedAmount / fightCount, h.UndamagedOverheal / fightCount, h.UndamagedAbsorbApplied / fightCount))
            .ToList();
    }

    public DeathsReport? Deaths(int fights)
    {
        if (Taken.Count == 0 && HeroDeaths == 0 && Deficit.Fights.Count == 0) return null;
        double fightCount = Math.Max(1, fights);
        return new DeathsReport(HeroDeaths / fightCount, DeathFights / fightCount, DeathFights > 0 ? FirstDeathSeconds / DeathFights : null, DeadSeconds / fightCount,
            ReportOf(DeathCauses, fightCount));
    }

    public PartyDeathsReport? PartyDeaths(int fights)
    {
        if (MemberDeaths.Count == 0) return null;
        double fightCount = Math.Max(1, fights);
        return new PartyDeathsReport(MemberDeaths.Select(m => new MemberDeathsReport(m.Key.Name, m.Value / fightCount,
            MemberDeathCauses.TryGetValue(m.Key, out var causes) ? ReportOf(causes, fightCount) : [])).ToList());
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

    public double[]? ExternalHealingTimeline() => External.Count == 0 ? null : ExternalSeconds.Mean();

    public HealingDeficitReport? HealingDeficit(double seconds) => Deficit.Fights.Count == 0
        ? null
        : new HealingDeficitReport((HeroDeficit + MemberDeficits.Values.Sum()) / seconds, HeroDeficit / seconds,
            MemberDeficits.Select(m => new MemberHealingDeficitReport(m.Key.Name, m.Value / seconds)).ToList(), Deficit.Mean());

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
        External.Count == 0 ? null : new TargetErrorMoments(Ehr, Taken.Values.Sum(t => t.Unmitigated), seconds);

    internal readonly record struct TakenKey(int Id, TallyName Name, TallyName Creature);

    internal sealed class TakenTally(string name, int id, string? creature)
    {
        public string Name { get; } = name;
        public int Id { get; } = id;
        public string? Creature { get; } = creature;
        public long Hits, Misses, Dodges, Parries, Blocks, Crits;
        public double Unmitigated, Mitigated, Blocked, Absorbed, Amount, Avoided, Debuffed, Armor, Avoidance, DamageReduction, Staggered, OthersAbsorbed;

        public double WholeUnmitigated => Unmitigated + Avoided + Debuffed;

        public double WholeMitigated => Mitigated + Avoided + Debuffed;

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
            Avoided += taken.Avoided;
            Debuffed += taken.Debuffed;
            Armor += taken.Armor;
            Avoidance += taken.Avoidance;
            DamageReduction += taken.DamageReduction;
            Staggered += taken.Staggered;
            OthersAbsorbed += taken.OthersAbsorbed;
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
            Avoided += other.Avoided;
            Debuffed += other.Debuffed;
            Armor += other.Armor;
            Avoidance += other.Avoidance;
            DamageReduction += other.DamageReduction;
            Staggered += other.Staggered;
            OthersAbsorbed += other.OthersAbsorbed;
        }

        public MonteCarloChunk.TakenTotals ToTotals() =>
            new(Name, Id, Creature, Hits, Unmitigated, Mitigated, Blocked, Absorbed, Amount, Misses, Dodges, Parries, Blocks, Crits, Avoided, Debuffed, Armor,
                Avoidance, DamageReduction, Staggered, OthersAbsorbed);

        public static TakenTally From(MonteCarloChunk.TakenTotals totals) => new(totals.Name, totals.Id, totals.Creature)
        {
            Hits = totals.Hits, Misses = totals.Misses, Dodges = totals.Dodges, Parries = totals.Parries, Blocks = totals.Blocks, Crits = totals.Crits,
            Unmitigated = totals.Unmitigated, Mitigated = totals.Mitigated, Blocked = totals.Blocked, Absorbed = totals.Absorbed, Amount = totals.Amount,
            Avoided = totals.Avoided, Debuffed = totals.Debuffed, Armor = totals.Armor, Avoidance = totals.Avoidance, DamageReduction = totals.DamageReduction,
            Staggered = totals.Staggered, OthersAbsorbed = totals.OthersAbsorbed,
        };
    }

    internal sealed class HealTally(TallyName source, int id)
    {
        public TallyName Source { get; } = source;
        public string Name => Source.Name;
        public int Id { get; } = id;
        public long Heals, HeroHeals, Crits, AbsorbApplications, UndamagedHeals;
        public double Amount, Overheal, HeroAmount, HeroOverheal, AbsorbApplied, Absorbed, HeroAbsorbed, UndamagedAmount, UndamagedOverheal, UndamagedAbsorbApplied;

        public double Raw => Amount + Overheal + Absorbed;

        public double HeroRaw => HeroAmount + HeroOverheal + HeroAbsorbed;

        public void Add(HealTally other)
        {
            UndamagedHeals += other.UndamagedHeals;
            UndamagedAmount += other.UndamagedAmount;
            UndamagedOverheal += other.UndamagedOverheal;
            UndamagedAbsorbApplied += other.UndamagedAbsorbApplied;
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
