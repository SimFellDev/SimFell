using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

/// <summary>
/// The party's hits taken of one logged fight or of several (<see cref="PatternReader.Read"/>, <see cref="Combine"/>): a
/// <see cref="PatternGroup"/> for each line, and the seconds and party members of each phase. <see cref="Kinds"/> are the
/// lines.
/// </summary>
public sealed class PatternReading
{
    private readonly Dictionary<(string, IncomingHitTarget, int, IncomingHitPhase), PatternGroup> _groups = [];

    /// <summary>The groups, in the order of <see cref="PatternReader.KindNames"/>, then target, count and phase.</summary>
    public IReadOnlyList<PatternGroup> Groups => [.. _groups.Values
        .OrderBy(g => g.Phase).ThenBy(g => PatternReader.KindNames.ToList().IndexOf(g.Name)).ThenBy(g => g.Target).ThenBy(g => g.Count)];

    /// <summary>The seconds with a boss in combat.</summary>
    public double BossSeconds { get; private set; }

    /// <summary>The seconds with enemies in combat and no boss.</summary>
    public double TrashSeconds { get; private set; }

    /// <summary>The party's members × the seconds of each phase: <see cref="Members"/> over the seconds.</summary>
    private double _bossMemberSeconds, _trashMemberSeconds;

    /// <summary>The fights read.</summary>
    public int FightCount { get; private set; }

    /// <summary>The seconds of <paramref name="phase"/>: a boss's, trash's, or both for <see cref="IncomingHitPhase.Any"/>.</summary>
    public double Seconds(IncomingHitPhase phase) => phase switch
    {
        IncomingHitPhase.Boss => BossSeconds,
        IncomingHitPhase.Trash => TrashSeconds,
        _ => BossSeconds + TrashSeconds,
    };

    /// <summary>The mean party members over the seconds of <paramref name="phase"/>.</summary>
    public double Members(IncomingHitPhase phase)
    {
        double seconds = Seconds(phase);
        double memberSeconds = phase switch
        {
            IncomingHitPhase.Boss => _bossMemberSeconds,
            IncomingHitPhase.Trash => _trashMemberSeconds,
            _ => _bossMemberSeconds + _trashMemberSeconds,
        };
        return seconds > 0 ? memberSeconds / seconds : 0;
    }

    /// <summary>The group of a line, new when there is none.</summary>
    internal PatternGroup Group(string name, IncomingHitTarget target, int count, IncomingHitPhase phase)
    {
        var key = (name, target, count, phase);
        if (!_groups.TryGetValue(key, out var group)) _groups[key] = group = new PatternGroup(name, target, count, phase);
        return group;
    }

    /// <summary>Adds a fight's phases: its seconds and its party's members.</summary>
    internal void AddFight(double bossSeconds, double trashSeconds, int members)
    {
        FightCount++;
        BossSeconds += bossSeconds;
        TrashSeconds += trashSeconds;
        _bossMemberSeconds += bossSeconds * members;
        _trashMemberSeconds += trashSeconds * members;
    }

    /// <summary>The readings of several fights as one: each group's casts and hits, and each phase's seconds and members.</summary>
    public static PatternReading Combine(IEnumerable<PatternReading> readings)
    {
        var all = new PatternReading();
        foreach (var reading in readings)
        {
            all.FightCount += reading.FightCount;
            all.BossSeconds += reading.BossSeconds;
            all.TrashSeconds += reading.TrashSeconds;
            all._bossMemberSeconds += reading._bossMemberSeconds;
            all._trashMemberSeconds += reading._trashMemberSeconds;
            foreach (var group in reading._groups.Values) all.Group(group.Name, group.Target, group.Count, group.Phase).Add(group);
        }
        return all;
    }

    /// <summary>The logs' base amount a second of <paramref name="group"/> over its phase's seconds.</summary>
    public double BaseRate(PatternGroup group) => Seconds(group.Phase) is > 0 and var s ? group.BaseAmount / s : 0;

    /// <summary>
    /// The members one cast of a kind of <paramref name="target"/> and <paramref name="count"/> hits in <paramref name="phase"/>:
    /// 1 for <see cref="IncomingHitTarget.Tank"/>, the phase's <see cref="Members"/> for <see cref="IncomingHitTarget.All"/>,
    /// <paramref name="count"/> for the others.
    /// </summary>
    public double MembersACast(IncomingHitTarget target, int count, IncomingHitPhase phase) => target switch
    {
        IncomingHitTarget.Tank => 1,
        IncomingHitTarget.All => Members(phase),
        _ => count,
    };

    /// <summary>
    /// The base amount a second of <paramref name="kind"/> over its phase's seconds: its amount × the members a cast hits ×
    /// its hits a member an event, over its interval.
    /// </summary>
    public double PatternRate(IncomingHitKind kind) => kind.Amount * MembersACast(kind.Target, kind.Count, kind.Phase) * kind.HitsAnEvent / kind.Interval;

    /// <summary>
    /// The lines of the groups with a landed hit (<see cref="PatternReader"/> has the rules), each named after its group:
    /// <list type="bullet">
    /// <item><c>amount</c>: the mean of the base amounts of the landed hits of the line's group and the groups folded into it,
    /// crits among them, since the sim rolls no crit of an enemy (<see cref="DamageTakenFormula.EnemyCritChance"/>).</item>
    /// <item><c>spread</c>: <see cref="SpreadOfCv"/> × the coefficient of variation of those base amounts, each fight of equal
    /// weight (<see cref="WeightedCoefficientOfVariation"/>), at most <see cref="MaxSpread"/>. The spread roll has a mean of 1,
    /// so the amount stays the mean hit.</item>
    /// <item><c>interval_sigma</c>: the log-normal sigma of the coefficient of variation c of the gaps between those groups'
    /// casts in each fight's phase time in combat, each over its fight's mean gap and each fight of equal weight,
    /// sqrt(ln(1 + c²)), at most <see cref="IncomingHitLine.MaxIntervalSigma"/>; none for fewer than <see cref="MinGaps"/>
    /// gaps. The roll has a mean of 1, so the interval stays the mean gap. Over the 41 whole-fight files of 0.5.1.0 the
    /// default list with these spreads has the logs' 5 s spikes within 0.78 to 1.16 by role and phase, nearer 1 than a pool
    /// of every hit and gap or the median of the fights' own (DefaultListFitTests, pattern-spikes/default-list-fit.txt).</item>
    /// <item><c>interval</c>: the amount × the members a cast hits (<see cref="MembersACast"/>) × the hits a member takes of
    /// an event (<c>burst</c> × a damage over time's ticks), over the group's base amount a second in its phase's seconds. The
    /// line therefore has the logs' base damage a second.</item>
    /// <item>A damage over time whose interval comes out under its duration has the duration as its interval and the
    /// amount that keeps the logs' rate: one refreshed damage over time on a member has at most one tick a period.</item>
    /// <item><c>burst</c> and <c>burst_gap</c>: the median burst and the median gap within bursts, for a median burst of 2
    /// casts or more.</item>
    /// <item><c>school</c>: the plurality of the hits'; <c>preset</c>: the plurality of the hits' of that school.</item>
    /// </list>
    /// </summary>
    public IReadOnlyList<IncomingHitKind> Kinds()
    {
        var kinds = new List<IncomingHitKind>();
        var rates = Folded();
        var hosts = Hosts();
        foreach (var group in Groups)
        {
            if (!rates.TryGetValue(group, out double rate)) continue;
            if (group.Amounts.Count == 0 || rate <= 0) continue;
            var casts = hosts.Where(h => h.Value == group).SelectMany(h => h.Key.CastList).ToList();
            var landed = casts.SelectMany(c => c.Hits).Where(h => !h.Avoided).Select(h => h.Base).ToList();
            double amount = landed.Average();
            // Each fight's landed hits and gaps weigh 1 / their count, so each fight weighs the same in the spreads, and a
            // fight's gaps are over that fight's mean gap: the line's rate differs from fight to fight, and the interval has
            // the rate of every fight together. A reading of one fight weighs each hit and gap the same.
            var amounts = new List<(double Value, double Weight)>();
            var gaps = new List<(double Value, double Weight)>();
            foreach (var fight in casts.GroupBy(c => c.Fight))
            {
                var own = fight.SelectMany(c => c.Hits).Where(h => !h.Avoided).Select(h => h.Base).ToList();
                amounts.AddRange(own.Select(a => (a, 1.0 / own.Count)));
                var times = fight.Select(c => c.PhaseSeconds).Order().ToList();
                var between = times.Zip(times.Skip(1), (a, b) => b - a).ToList();
                if (between.Count > 0 && between.Average() is > 0 and var mean) gaps.AddRange(between.Select(g => (g / mean, 1.0 / between.Count)));
            }
            double spread = Math.Round(Math.Min(SpreadOfCv * WeightedCoefficientOfVariation(amounts), MaxSpread), 2);
            double? sigma = gaps.Count >= MinGaps && WeightedCoefficientOfVariation(gaps) is > 0 and var cv
                ? Math.Round(Math.Min(Math.Sqrt(Math.Log(1 + cv * cv)), IncomingHitLine.MaxIntervalSigma), 2) : null;
            int burst = 1;
            double burstGap = 0;
            if (group.Bursts.Count > 0 && PatternGroup.Median(group.Bursts.Select(b => (double)b).ToList()) is >= 2 and var median)
            {
                burst = (int)Math.Round(median);
                burstGap = Math.Round(PatternGroup.Median(group.BurstGaps), 2);
            }
            double period = 0, duration = 0;
            if (group.Periods.Count > 0)
            {
                period = Math.Round(PatternGroup.Median(group.Periods), 1);
                duration = Math.Max(period, Math.Round(PatternGroup.Median(group.Durations), 1));
            }
            var school = group.Schools.MaxBy(s => s.Value).Key;
            // The preset of the most hits of the line's school, so the two agree.
            string preset = group.SchoolPresets.Where(p => p.Key.School == school).OrderByDescending(p => p.Value)
                .ThenBy(p => p.Key.Preset, StringComparer.Ordinal).First().Key.Preset;
            var kind = new IncomingHitKind(group.Name, group.Target, school, preset, Math.Round(amount, 1), 1,
                group.Target is IncomingHitTarget.Random or IncomingHitTarget.NotTank ? group.Count : 1,
                Burst: burst, BurstGap: burstGap, Period: period, Duration: duration, Phase: group.Phase, Spread: spread, IntervalSigma: sigma);
            double interval = kind.Amount * MembersACast(kind.Target, kind.Count, kind.Phase) * kind.HitsAnEvent / rate;
            if (kind.Periodic && interval < duration)
            {
                kind = kind with { Amount = Math.Round(rate * duration / (MembersACast(kind.Target, kind.Count, kind.Phase) * kind.HitsAnEvent), 1) };
                interval = duration;
            }
            kinds.Add(kind with { Interval = Math.Round(interval, 3) });
        }
        return kinds;
    }

    /// <summary>
    /// The spread of a coefficient of variation: a spread roll of s is uniform over 1 ± s / 2 (<see cref="IncomingRolls.Spread"/>),
    /// of standard deviation s / (2 sqrt 3).
    /// </summary>
    public static readonly double SpreadOfCv = 2 * Math.Sqrt(3);

    /// <summary>The highest spread of a line: a roll of 1 ± 1 is never below 0.</summary>
    public const double MaxSpread = 2;

    /// <summary>The fewest gaps between a line's casts that give it an <c>interval_sigma</c>: a coefficient of variation needs two.</summary>
    public const int MinGaps = 2;

    /// <summary>
    /// The coefficient of variation of weighted <paramref name="values"/>: the weighted standard deviation × sqrt(n / (n − 1))
    /// over the weighted mean, so values of one weight have their sample coefficient (<see cref="CoefficientOfVariation"/>);
    /// 0 for fewer than two or a mean of 0.
    /// </summary>
    public static double WeightedCoefficientOfVariation(IReadOnlyCollection<(double Value, double Weight)> values)
    {
        double total = values.Sum(v => v.Weight);
        if (values.Count < 2 || total <= 0) return 0;
        double mean = values.Sum(v => v.Value * v.Weight) / total;
        double variance = values.Sum(v => v.Weight * (v.Value - mean) * (v.Value - mean)) / total * values.Count / (values.Count - 1);
        return mean > 0 ? Math.Sqrt(variance) / mean : 0;
    }

    /// <summary>The sample coefficient of variation of <paramref name="values"/>: 0 for fewer than two or a mean of 0.</summary>
    public static double CoefficientOfVariation(IReadOnlyCollection<double> values)
    {
        if (values.Count < 2) return 0;
        double mean = values.Average();
        return mean > 0 ? Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1)) / mean : 0;
    }

    /// <summary>
    /// The share of its phase's base amount below which a group folds into another (<see cref="Folded"/>): a group under 1% of
    /// its phase's damage is no line of its own, so a list has a line for each kind of hit that matters to a healer.
    /// </summary>
    public const double FoldShare = 0.01;

    /// <summary>
    /// Each line's group with its base amount a second, the folded groups' rates in their hosts'. A group with a landed hit
    /// under <see cref="FoldShare"/> of its phase's base amount folds into its phase's group of the same target and name with the
    /// most base amount, else of the same target with the most, else of the same name with the most; with none it keeps its
    /// line. The logs' rate of each phase is kept whole, and a target's rate with it whenever the target has a line.
    /// </summary>
    public IReadOnlyDictionary<PatternGroup, double> Folded()
    {
        var rates = new Dictionary<PatternGroup, double>();
        foreach (var (group, host) in Hosts()) rates[host] = rates.GetValueOrDefault(host) + BaseRate(group);
        return rates;
    }

    /// <summary>Each group's line: its own, or the host it folds into (<see cref="Folded"/>). A group of no line is left out.</summary>
    public IReadOnlyDictionary<PatternGroup, PatternGroup> Hosts()
    {
        var hosts = new Dictionary<PatternGroup, PatternGroup>();
        foreach (var phase in Groups.Where(g => BaseRate(g) > 0).GroupBy(g => g.Phase))
        {
            var groups = phase.ToList();
            double total = groups.Sum(BaseRate);
            bool Big(PatternGroup g) => g.Amounts.Count > 0 && BaseRate(g) >= FoldShare * total;
            foreach (var g in groups)
            {
                var host = Big(g) ? g
                    : groups.Where(h => Big(h) && h.Target == g.Target && h.Name == g.Name).MaxBy(BaseRate)
                      ?? groups.Where(h => Big(h) && h.Target == g.Target).MaxBy(BaseRate)
                      ?? groups.Where(h => Big(h) && h.Name == g.Name).MaxBy(BaseRate)
                      ?? (g.Amounts.Count > 0 ? g : null);
                if (host != null) hosts[g] = host;
            }
        }
        return hosts;
    }
}
