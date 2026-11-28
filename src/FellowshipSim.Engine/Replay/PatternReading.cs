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
    /// <item><c>amount</c>: the median of the landed hits' base amounts.</item>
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
        foreach (var group in Groups)
        {
            if (!rates.TryGetValue(group, out double rate)) continue;
            if (group.Amounts.Count == 0 || rate <= 0) continue;
            double amount = PatternGroup.Median(group.Amounts);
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
                Burst: burst, BurstGap: burstGap, Period: period, Duration: duration, Phase: group.Phase);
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
