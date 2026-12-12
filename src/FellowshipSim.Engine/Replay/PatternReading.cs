using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Engine.Replay;

public sealed class PatternReading
{
    private const int SpreadDigits = 2, SigmaDigits = 2, BurstGapDigits = 2, IntervalDigits = 3;

    private const int MinBurst = 2;

    private const int MinSampleCount = 2;

    private readonly Dictionary<GroupKey, PatternGroup> _groups = [];

    public IReadOnlyList<PatternGroup> Groups => [.. _groups.Values
        .OrderBy(g => g.Phase).ThenBy(g => PatternReader.KindNames.ToList().IndexOf(g.Name)).ThenBy(g => g.Target).ThenBy(g => g.Count)];

    public double BossSeconds { get; private set; }

    public double TrashSeconds { get; private set; }

    private double _bossMemberSeconds, _trashMemberSeconds;

    public int FightCount { get; private set; }

    public double Seconds(IncomingHitPhase phase) => phase switch
    {
        IncomingHitPhase.Boss => BossSeconds,
        IncomingHitPhase.Trash => TrashSeconds,
        _ => BossSeconds + TrashSeconds,
    };

    public double Members(IncomingHitPhase phase)
    {
        var seconds = Seconds(phase);
        var memberSeconds = phase switch
        {
            IncomingHitPhase.Boss => _bossMemberSeconds,
            IncomingHitPhase.Trash => _trashMemberSeconds,
            _ => _bossMemberSeconds + _trashMemberSeconds,
        };
        return seconds > 0 ? memberSeconds / seconds : 0;
    }

    internal PatternGroup Group(string name, IncomingHitTarget target, int count, IncomingHitPhase phase)
    {
        var key = new GroupKey(name, target, count, phase);
        if (!_groups.TryGetValue(key, out var group)) _groups[key] = group = new PatternGroup(name, target, count, phase);
        return group;
    }

    internal void AddFight(double bossSeconds, double trashSeconds, int members)
    {
        FightCount++;
        BossSeconds += bossSeconds;
        TrashSeconds += trashSeconds;
        _bossMemberSeconds += bossSeconds * members;
        _trashMemberSeconds += trashSeconds * members;
    }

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

    public double BaseRate(PatternGroup group) => Seconds(group.Phase) is > 0 and var seconds ? group.BaseAmount / seconds : 0;

    public double MembersACast(IncomingHitTarget target, int count, IncomingHitPhase phase) => target switch
    {
        IncomingHitTarget.Tank => 1,
        IncomingHitTarget.All => Members(phase),
        _ => count,
    };

    public double PatternRate(IncomingHitKind kind) => kind.Amount * MembersACast(kind.Target, kind.Count, kind.Phase) * kind.HitsAnEvent / kind.Interval;

    public IReadOnlyList<IncomingHitKind> Kinds()
    {
        var kinds = new List<IncomingHitKind>();
        var rates = Folded();
        var hosts = Hosts();
        foreach (var group in Groups)
        {
            if (!rates.TryGetValue(group, out var rate)) continue;
            if (group.Amounts.Count == 0 || rate <= 0) continue;
            var casts = hosts.Where(h => h.Value == group).SelectMany(h => h.Key.CastList).ToList();
            var landed = casts.SelectMany(c => c.Hits).Where(h => !h.Avoided).Select(h => h.Base).ToList();
            var amount = landed.Average();
            var amounts = new List<WeightedValue>();
            var gaps = new List<WeightedValue>();
            foreach (var fight in casts.GroupBy(c => c.Fight))
            {
                var own = fight.SelectMany(c => c.Hits).Where(h => !h.Avoided).Select(h => h.Base).ToList();
                amounts.AddRange(own.Select(a => new WeightedValue(a, 1.0 / own.Count)));
                var times = fight.Select(c => c.PhaseSeconds).Order().ToList();
                var between = times.Zip(times.Skip(1), (a, b) => b - a).ToList();
                if (between.Count > 0 && between.Average() is > 0 and var mean) gaps.AddRange(between.Select(g => new WeightedValue(g / mean, 1.0 / between.Count)));
            }
            var spread = Math.Round(Math.Min(SpreadOfCv * WeightedCoefficientOfVariation(amounts), MaxSpread), SpreadDigits);
            double? sigma = gaps.Count >= MinGaps && WeightedCoefficientOfVariation(gaps) is > 0 and var variation
                ? Math.Round(Math.Min(Math.Sqrt(Math.Log(1 + variation * variation)), IncomingHitLine.MaxIntervalSigma), SigmaDigits) : null;
            var burst = 1;
            var burstGap = 0.0;
            if (group.Bursts.Count > 0 && PatternGroup.Median(group.Bursts.Select(b => (double)b).ToList()) is >= MinBurst and var median)
            {
                burst = (int)Math.Round(median);
                burstGap = Math.Round(PatternGroup.Median(group.BurstGaps), BurstGapDigits);
            }
            var period = 0.0;
            var duration = 0.0;
            if (group.Periods.Count > 0)
            {
                period = Math.Round(PatternGroup.Median(group.Periods), 1);
                duration = Math.Max(period, Math.Round(PatternGroup.Median(group.Durations), 1));
            }
            var school = group.Schools.MaxBy(s => s.Value).Key;
            var preset = group.SchoolPresets.Where(p => p.Key.School == school).OrderByDescending(p => p.Value)
                .ThenBy(p => p.Key.Preset, StringComparer.Ordinal).First().Key.Preset;
            var kind = new IncomingHitKind(group.Name, group.Target, school, preset, Math.Round(amount, 1), 1,
                group.Target is IncomingHitTarget.Random or IncomingHitTarget.NotTank ? group.Count : 1,
                Burst: burst, BurstGap: burstGap, Period: period, Duration: duration, Phase: group.Phase, Spread: spread, IntervalSigma: sigma);
            var interval = kind.Amount * MembersACast(kind.Target, kind.Count, kind.Phase) * kind.HitsAnEvent / rate;
            if (kind.Periodic && interval < duration)
            {
                kind = kind with { Amount = Math.Round(rate * duration / (MembersACast(kind.Target, kind.Count, kind.Phase) * kind.HitsAnEvent), 1) };
                interval = duration;
            }
            kinds.Add(kind with { Interval = Math.Round(interval, IntervalDigits) });
        }
        return kinds;
    }

    public static readonly double SpreadOfCv = 2 * Math.Sqrt(3);

    public const double MaxSpread = IncomingHitLine.MaxSpread;

    public const int MinGaps = 2;

    public static double WeightedCoefficientOfVariation(IReadOnlyCollection<WeightedValue> values)
    {
        var total = values.Sum(v => v.Weight);
        if (values.Count < MinSampleCount || total <= 0) return 0;
        var mean = values.Sum(v => v.Value * v.Weight) / total;
        var variance = values.Sum(v => v.Weight * (v.Value - mean) * (v.Value - mean)) / total * values.Count / (values.Count - 1);
        return mean > 0 ? Math.Sqrt(variance) / mean : 0;
    }

    public static double CoefficientOfVariation(IReadOnlyCollection<double> values)
    {
        if (values.Count < MinSampleCount) return 0;
        var mean = values.Average();
        return mean > 0 ? Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1)) / mean : 0;
    }

    public const double FoldShare = 0.01;

    public IReadOnlyDictionary<PatternGroup, double> Folded()
    {
        var rates = new Dictionary<PatternGroup, double>();
        foreach (var (group, host) in Hosts()) rates[host] = rates.GetValueOrDefault(host) + BaseRate(group);
        return rates;
    }

    public IReadOnlyDictionary<PatternGroup, PatternGroup> Hosts()
    {
        var hosts = new Dictionary<PatternGroup, PatternGroup>();
        foreach (var phase in Groups.Where(g => BaseRate(g) > 0).GroupBy(g => g.Phase))
        {
            var groups = phase.ToList();
            var total = groups.Sum(BaseRate);
            bool Big(PatternGroup candidate) => candidate.Amounts.Count > 0 && BaseRate(candidate) >= FoldShare * total;
            foreach (var group in groups)
            {
                var host = Big(group) ? group
                    : groups.Where(h => Big(h) && h.Target == group.Target && h.Name == group.Name).MaxBy(BaseRate)
                      ?? groups.Where(h => Big(h) && h.Target == group.Target).MaxBy(BaseRate)
                      ?? groups.Where(h => Big(h) && h.Name == group.Name).MaxBy(BaseRate)
                      ?? (group.Amounts.Count > 0 ? group : null);
                if (host != null) hosts[group] = host;
            }
        }
        return hosts;
    }

    private readonly record struct GroupKey(string Name, IncomingHitTarget Target, int Count, IncomingHitPhase Phase);
}
