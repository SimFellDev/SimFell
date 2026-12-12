using static System.FormattableString;

namespace FellowshipSim.Engine.Replay;

public static class ReplayFindings
{
    public const double CalibrationTolerance = 0.02;
    public const double TargetDamageShare = 0.01;
    public const double HitCountTolerance = 0.02;

    private const double CalibrationStandardErrors = 3.0;
    private const double ScatterFactor = 1.5;
    private const double SplitMinimumDifference = 0.02;
    private const double SplitStandardErrors = 5.0;
    private const double SplitMinimumShare = 0.03;
    private const int SplitMinimumHits = 8;
    private const int SplitSides = 2;
    private const int SplitsShown = 3;
    private const string PartialTickCondition = "Partial tick";
    private const double PairingShare = 0.4;
    private const double PairingOutOfRangeShare = 0.1;
    private const double PairingScatterReduction = 3.0;
    private const int PairingMinimumReleases = 8;
    private const double CancellingShare = 0.25;
    private const int DriftAbilitiesShown = 3;
    private const double UniformVarianceDivisor = 3.0;
    private const double MedianFraction = 0.5, NinetiethPercentile = 0.9;
    private const int MinReleaseHits = 2;
    private const int MinSampleCount = 2;
    private const int SplitRatioDigits = 3;
    private const int CancellingPair = 2;
    private const int PreviousStepIndexOffset = 2;

    public static IReadOnlyList<Finding> From(ReplayResult result)
    {
        var issues = IssuesOf(result);
        var byEntity = issues.GroupBy(i => i.Entity.Key).ToDictionary(g => g.Key, g => g.ToList());
        var hitsById = result.AllHits.ToLookup(h => h.AbilityId);
        var logById = result.LogDamage.ToLookup(d => d.AbilityId);
        var logTotal = result.LogDamage.Sum(d => d.UnblockedAmount);

        var findings = new List<Finding>();
        foreach (var id in hitsById.Select(g => g.Key).Union(logById.Select(g => g.Key)))
        {
            var entity = IssueEntity.Damage(id, hitsById[id].FirstOrDefault()?.AbilityName ?? logById[id].First().AbilityName);
            byEntity.Remove(entity.Key, out var own);
            if (Damage(entity, hitsById[id].ToList(), logById[id].ToList(), own ?? [], logTotal, result.Options) is { } finding) findings.Add(finding);
        }
        foreach (var own in byEntity.Values)
        {
            var entity = own[0].Entity;
            findings.Add(entity.Kind switch
            {
                IssueEntityKind.DamageId => Damage(entity, [], [], own, logTotal, result.Options)!,
                IssueEntityKind.Resource => Drift(entity, FindingGroup.Resources, own, result, result.Steps.Sum(s => s.Resources.Count(c => c.Resource == entity.Name))),
                IssueEntityKind.Aura => Drift(entity, FindingGroup.Auras, own, result, result.Steps.Sum(s => s.Auras.Count(a => a.Aura == entity.Name))),
                IssueEntityKind.Proc => Proc(entity, own, result),
                _ => Plain(entity, FindingGroup.CastsAndCooldowns, own),
            });
        }
        return findings.OrderBy(f => f.Group).ThenByDescending(f => f.Impact ?? 0).ThenByDescending(f => f.Issues.Count).ToList();
    }

    public static IReadOnlyList<ReplayIssue> IssuesOf(ReplayResult result) => result.Issues.Count > 0 ? result.Issues : result.Steps.SelectMany(s => s.Issues).ToList();



    private static Finding? Damage(IssueEntity entity, List<HitPair> hits, List<LogDamage> logHits, List<ReplayIssue> issues, double logTotal, ReplayOptions options)
    {
        var matched = hits.Where(h => h.Ratio.HasValue).ToList();
        var normal = matched.Where(h => !h.Crit).ToList();
        var crit = matched.Where(h => h.Crit).ToList();
        var engineOnly = hits.Where(h => h.Log == null).ToList();
        var missing = hits.Where(h => h.Log != null && !h.Ratio.HasValue).ToList();
        var outOfRange = matched.Where(h => !h.WithinRange).ToList();

        var logDamage = logHits.Sum(d => d.UnblockedAmount);
        var share = logTotal > 0 ? logDamage / logTotal : 0;
        var calibrationImpact = (Stake(normal) + Stake(crit)) / Math.Max(1.0, logTotal);
        var countImpact = (missing.Sum(h => h.Log!.UnblockedAmount) + engineOnly.Sum(h => h.EngineAmount)) / Math.Max(1.0, logTotal);

        var inScope = share >= TargetDamageShare;
        var ratioDeviation = StandardDeviation(matched.Select(h => h.Ratio!.Value).ToList());
        var spreadDeviation = options.DamageSpread / Math.Sqrt(UniformVarianceDivisor);
        var scattered = ratioDeviation > spreadDeviation * ScatterFactor && outOfRange.Count > matched.Count * HitCountTolerance;
        var normalOff = inScope && IsOff(normal);
        var critOff = inScope && IsOff(crit);
        var calibrationOff = normalOff || critOff || inScope && scattered;
        var engineOnlyOff = inScope && engineOnly.Count > logHits.Count * HitCountTolerance;
        var missingOff = inScope && missing.Count > logHits.Count * HitCountTolerance;
        var countsOff = engineOnlyOff || missingOff;
        var ticks = issues.Where(i => i.Category == IssueCategory.Ticks).ToList();
        if (issues.Count == 0 && !calibrationOff && !countsOff) return null;

        var fits = ReleaseFits(outOfRange, hits, options);
        var totals = ReleaseTotals(matched);
        var totalsMean = totals.Count > 0 ? totals.Average() : 0;
        var totalsDeviation = StandardDeviation(totals);
        var mispaired = inScope && outOfRange.Count > matched.Count * PairingOutOfRangeShare && fits >= outOfRange.Count * PairingShare
            && totals.Count >= PairingMinimumReleases && Math.Abs(1.0 - totalsMean) <= CalibrationTolerance
            && totalsDeviation * PairingScatterReduction <= ratioDeviation;
        var group =
            matched.Count == 0 && missing.Count > 0 ? FindingGroup.UnmodeledContent
            : mispaired ? FindingGroup.ReplayPairing
            : calibrationOff && (!countsOff || calibrationImpact >= countImpact) ? FindingGroup.Calibration
            : countsOff ? FindingGroup.HitCounts
            : ticks.Count > 0 ? FindingGroup.Ticks
            : FindingGroup.WithinTargets;

        var name = hits.FirstOrDefault()?.AbilityName ?? logHits.FirstOrDefault()?.AbilityName ?? entity.Name;
        var headline = new List<string> { Invariant($"{share:0.0%} of log damage") };
        if (normal.Count > 0) headline.Add(Invariant($"normal {normal.Average(h => h.Ratio!.Value):F3} (n={normal.Count:N0})"));
        if (crit.Count > 0) headline.Add(Invariant($"crit {crit.Average(h => h.Ratio!.Value):F3} (n={crit.Count:N0})"));
        if (outOfRange.Count > 0) headline.Add(Invariant($"{outOfRange.Count:N0} of {matched.Count:N0} hits out of range"));
        if (engineOnly.Count > 0) headline.Add(Invariant($"{engineOnly.Count:N0} engine-only hits"));
        if (missing.Count > 0) headline.Add(Invariant($"{missing.Count:N0} missing hits"));
        if (ticks.Count > 0) headline.Add(Invariant($"{ticks.Count:N0} tick issues"));

        var engineOnlyGroups = Events(engineOnly.Select(h => h.EngineTime), options.GroupSecondsOf(entity.Id));
        var missingGroups = Events(missing.Select(h => h.Log!.Time), options.GroupSecondsOf(entity.Id));
        var tickOffsets = Ticks(ticks);
        var lags = matched.Select(h => h.Log!.Time - h.EngineTime).Order().ToList();
        var lagMedian = Percentile(lags, MedianFraction);
        var lagNinetiethPercentile = Percentile(lags, NinetiethPercentile);

        var facts = new List<string>();
        if (matched.Count > 1)
        {
            facts.Add(Invariant($"Ratio standard deviation {ratioDeviation:F3}; the damage spread alone gives {spreadDeviation:F3}."));
        }
        if (engineOnly.Count > 0 && logHits.Count > 0)
        {
            facts.Add(Invariant($"Engine-only hits: {(double)engineOnly.Count / logHits.Count:0.0%} of the ID's log hits, in {engineOnlyGroups:N0} groups."));
        }
        if (missing.Count > 0 && logHits.Count > 0)
        {
            facts.Add(Invariant($"Missing hits: {(double)missing.Count / logHits.Count:0.0%} of the ID's log hits, in {missingGroups:N0} groups."));
        }
        if (outOfRange.Count > 0)
        {
            facts.Add(Invariant($"{fits:N0} of the {outOfRange.Count:N0} hits out of range fit another engine hit of their release. Log hits land {lagMedian:F3}s after release at the median, {lagNinetiethPercentile:F3}s at the 90th percentile."));
        }
        if (totals.Count > 0)
        {
            facts.Add(Invariant($"Release totals over {totals.Count:N0} releases: mean log/engine {totalsMean:F3}, standard deviation {totalsDeviation:F3}."));
        }
        if (tickOffsets != null) facts.Add(TickFact(tickOffsets, options));

        var pairedStake = logDamage * Math.Abs(1.0 - totalsMean) / Math.Max(1.0, logTotal);
        var impact = group switch
        {
            FindingGroup.HitCounts or FindingGroup.UnmodeledContent => countImpact,
            FindingGroup.ReplayPairing => Math.Max(pairedStake, countImpact),
            _ => Math.Max(calibrationImpact, countImpact),
        };
        var splits = group == FindingGroup.ReplayPairing ? [] : Splits(matched);
        return new Finding(entity, name, group, impact, string.Join(" · ", headline), facts, splits, issues, Examples(issues))
        {
            Damage = new DamageMetrics(logDamage, share, logHits.Count, matched.Count, Stats(normal), Stats(crit), outOfRange.Count,
                engineOnly.Count, engineOnlyGroups, missing.Count, missingGroups, ratioDeviation, spreadDeviation, fits,
                new RatioStats(totals.Count, totalsMean, totalsDeviation), lagMedian, lagNinetiethPercentile, tickOffsets,
                new DamageGates(inScope, normalOff, critOff, inScope && scattered, engineOnlyOff, missingOff, mispaired)),
            SampleHits = Samples(normal, crit, engineOnly, missing),
        };
    }

    private static RatioStats Stats(List<HitPair> hits)
    {
        var ratios = hits.Select(h => h.Ratio!.Value).ToList();
        return new RatioStats(ratios.Count, ratios.Count > 0 ? ratios.Average() : 0, StandardDeviation(ratios));
    }

    private static List<HitPair> Samples(List<HitPair> normal, List<HitPair> crit, List<HitPair> engineOnly, List<HitPair> missing)
    {
        var samples = new List<HitPair>();
        foreach (var side in new[] { normal, crit }.Where(s => s.Count > 0))
        {
            samples.Add(side.OrderBy(h => h.Ratio!.Value).ElementAt(side.Count / 2));
            samples.Add(side.MaxBy(h => Math.Abs(1.0 - h.Ratio!.Value))!);
        }
        samples.AddRange(engineOnly.Take(1));
        samples.AddRange(missing.Take(1));
        return samples.Distinct().ToList();
    }

    private static List<double> ReleaseTotals(List<HitPair> matched) =>
        matched.GroupBy(h => h.EngineTime).Where(g => g.Count() >= MinReleaseHits)
            .Select(g => g.Sum(h => h.Log!.UnblockedAmount) / g.Sum(h => h.EngineAmount)).ToList();

    private static double Stake(List<HitPair> hits) =>
        hits.Count == 0 ? 0 : hits.Sum(h => h.Log!.UnblockedAmount) * Math.Abs(1.0 - hits.Average(h => h.Ratio!.Value));

    private static bool IsOff(List<HitPair> hits)
    {
        if (hits.Count < MinSampleCount) return false;
        var ratios = hits.Select(h => h.Ratio!.Value).ToList();
        var offset = Math.Abs(1.0 - ratios.Average());
        return offset > CalibrationTolerance && offset > CalibrationStandardErrors * StandardDeviation(ratios) / Math.Sqrt(ratios.Count);
    }

    private static int ReleaseFits(List<HitPair> outOfRange, List<HitPair> hits, ReplayOptions options)
    {
        var releases = hits.Where(h => h.EngineAmount > 0).ToLookup(h => h.EngineTime);
        return outOfRange.Count(h =>
        {
            var multiplier = h.State?.Hit?.CritMultiplier ?? 1.0;
            return releases[h.EngineTime].Any(other =>
            {
                if (ReferenceEquals(other, h)) return false;
                var otherNormal = other.Crit ? other.EngineAmount / (other.State?.Hit?.CritMultiplier ?? 1.0) : other.EngineAmount;
                var average = h.Crit ? otherNormal * multiplier : otherNormal;
                return Math.Abs(h.Log!.UnblockedAmount - average) <= average * options.DamageSpread;
            });
        });
    }

    private static int Events(IEnumerable<double> times, double windowSeconds)
    {
        var events = 0;
        var last = double.NegativeInfinity;
        foreach (var time in times.Order())
        {
            if (time - last > windowSeconds) events++;
            last = time;
        }
        return events;
    }

    private static List<DamageSplit> Splits(List<HitPair> matched)
    {
        var minimum = Math.Max(SplitMinimumHits, (int)(matched.Count * SplitMinimumShare));
        if (matched.Count < minimum * SplitSides) return [];
        var sides = new Dictionary<string, SideSums>();
        void Add(string condition, double ratio)
        {
            var (count, sum, squares) = sides.GetValueOrDefault(condition);
            sides[condition] = new SideSums(count + 1, sum + ratio, squares + ratio * ratio);
        }
        var totalSum = 0.0;
        var totalSquares = 0.0;
        foreach (var hit in matched)
        {
            var ratio = hit.Ratio!.Value;
            totalSum += ratio;
            totalSquares += ratio * ratio;
            if (hit.TickFraction < 1.0) Add(PartialTickCondition, ratio);
            if (hit.State is not { } state) continue;
            if (state.Target is { } target)
            {
                Add($"Enemy {target.Name}", ratio);
                foreach (var condition in AuraConditions(target.Auras, "on the target")) Add(condition, ratio);
            }
            foreach (var condition in AuraConditions(state.Hero.Auras, "on the hero")) Add(condition, ratio);
        }

        var splits = new List<WithinSplit>();
        foreach (var (condition, (count, sum, squares)) in sides)
        {
            var rest = matched.Count - count;
            if (count < minimum || rest < minimum) continue;
            var restSum = totalSum - sum;
            var restSquares = totalSquares - squares;
            var meanWith = sum / count;
            var meanWithout = restSum / rest;
            var varianceWith = Math.Max(0.0, squares / count - meanWith * meanWith);
            var varianceWithout = Math.Max(0.0, restSquares / rest - meanWithout * meanWithout);
            var difference = Math.Abs(meanWith - meanWithout);
            var standardError = Math.Sqrt(varianceWith / count + varianceWithout / rest);
            if (difference < SplitMinimumDifference || difference < SplitStandardErrors * standardError) continue;
            var within = Math.Sqrt((varianceWith * count + varianceWithout * rest) / matched.Count);
            splits.Add(new WithinSplit(new DamageSplit(condition, count, meanWith, rest, meanWithout), within));
        }
        return splits.OrderBy(s => s.Within)
            .DistinctBy(s => new SplitKey(s.Split.HitsWith, Math.Round(s.Split.RatioWith, SplitRatioDigits)))
            .Take(SplitsShown).Select(s => s.Split).ToList();
    }

    private static IEnumerable<string> AuraConditions(IReadOnlyList<EngineAura> auras, string where) =>
        auras.Select(a => a.LogId > 0 ? $"{a.Name} ({a.LogId}) {where}" : $"{a.Name} {where}").Distinct();

    private static TickOffsets? Ticks(List<ReplayIssue> ticks)
    {
        var offsets = ticks.Where(i => i.Subject?.StartsWith(ReplayVerifier.TickTimeSubject) == true).Select(i => Offset(i)).Order().ToList();
        return offsets.Count == 0 ? null : new TickOffsets(offsets.Count, Percentile(offsets, MedianFraction), (double)offsets.Count(o => o > 0) / offsets.Count);
    }

    private static string TickFact(TickOffsets ticks, ReplayOptions options) =>
        Invariant($"{ticks.Count:N0} log ticks outside the engine's tick time by {options.TickTimeToleranceSeconds * SimTime.MillisecondsPerSecond:F0}ms or more: median offset {ticks.MedianSeconds * SimTime.MillisecondsPerSecond:+0;-0;0}ms, {ticks.LateShare:0%} of them late.");

    private static Finding Drift(IssueEntity entity, FindingGroup group, List<ReplayIssue> issues, ReplayResult result, int checks)
    {
        var offsets = issues.Select(i => new IssueOffset(i, Offset(i))).ToList();
        var net = offsets.Sum(o => o.Offset);
        var gross = offsets.Sum(o => Math.Abs(o.Offset));
        var cancelling = 0;
        for (var i = 1; i < offsets.Count; i++)
        {
            var (before, after) = (offsets[i - 1], offsets[i]);
            var adjacent = after.Issue.Step - before.Issue.Step == 1 && before.Offset * after.Offset < 0;
            if (!adjacent || Math.Abs(before.Offset + after.Offset) > CancellingShare * Math.Max(Math.Abs(before.Offset), Math.Abs(after.Offset))) continue;
            cancelling += CancellingPair;
            i++;
        }

        var facts = new List<string>();
        if (cancelling > 0) facts.Add(Invariant($"{cancelling:N0} of them cancel on adjacent steps."));
        var abilities = offsets
            .Where(o => o.Issue.Step >= PreviousStepIndexOffset && o.Issue.Step - PreviousStepIndexOffset < result.Steps.Count)
            .GroupBy(o => result.Steps[o.Issue.Step - PreviousStepIndexOffset].AbilityName)
            .Select(g => new DriftAbility(g.Key, g.Count(), g.Sum(o => o.Offset)))
            .OrderByDescending(a => Math.Abs(a.Net)).Take(DriftAbilitiesShown).ToList();
        if (abilities.Count > 0)
        {
            facts.Add("Log minus engine after each ability: " + string.Join(", ", abilities.Select(a => Invariant($"{a.Ability} {a.Net:+0.##;-0.##;0} ({a.Steps:N0} steps)"))) + ".");
        }
        var headline = Invariant($"{issues.Count:N0} of {checks:N0} checks differ · log minus engine net {net:+0.##;-0.##;0}, gross {gross:0.##}");
        var name = entity.Id > 0 ? entity.Name.Replace($" ({entity.Id})", "") : entity.Name;
        return new Finding(entity, name, group, null, headline, facts, [], issues, Examples(issues))
        {
            Drift = new DriftMetrics(checks, net, gross, cancelling, abilities),
        };
    }

    private static Finding Plain(IssueEntity entity, FindingGroup group, List<ReplayIssue> issues) =>
        new(entity, entity.Name, group, null, Kinds(issues), [], [], issues, Examples(issues));

    private static Finding Proc(IssueEntity entity, List<ReplayIssue> issues, ReplayResult result)
    {
        var metrics = result.ProcStats.FirstOrDefault(p => p.Key == entity.Name) is { } stats ? new ProcMetrics(stats.Rolls, stats.ExpectedProcs, stats.Procs) : null;
        var facts = metrics == null ? new List<string>() : [Invariant($"{metrics.Rolls:N0} rolls, {metrics.ExpectedProcs:F1} expected procs, {metrics.Procs:N0} log procs.")];
        return new Finding(entity, entity.Name, FindingGroup.Procs, null, Kinds(issues), facts, [], issues, Examples(issues)) { Proc = metrics };
    }

    private static string Kinds(List<ReplayIssue> issues) =>
        string.Join(" · ", issues.GroupBy(i => Kind(i)).OrderByDescending(g => g.Count()).Select(g => Invariant($"{g.Count():N0} {g.Key}")));

    public static string Kind(ReplayIssue issue)
    {
        var subject = issue.Subject ?? issue.Category.ToString();
        var colon = subject.IndexOf(':');
        return colon > 0 ? subject[..colon] : subject;
    }

    private static double Offset(ReplayIssue issue) =>
        issue.Observed is { } observed && issue.Expected is { } expected ? observed - (expected.Low + expected.High) / 2 : 0.0;

    private static List<ReplayIssue> Examples(List<ReplayIssue> issues)
    {
        var examples = new List<ReplayIssue>();
        foreach (var kind in issues.GroupBy(i => Kind(i)))
        {
            var ranked = kind.OrderBy(i => Math.Abs(i.Deviation ?? 0)).ThenBy(i => i.Time).ToList();
            examples.Add(kind.MinBy(i => i.Time)!);
            examples.Add(ranked[ranked.Count / 2]);
            examples.Add(kind.Any(i => i.Deviation is > 0 or < 0) ? ranked[^1] : kind.MaxBy(i => i.Time)!);
        }
        return examples.Distinct().OrderBy(i => i.Time).ToList();
    }

    private static double StandardDeviation(List<double> values)
    {
        if (values.Count < MinSampleCount) return 0;
        var mean = values.Average();
        return Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / values.Count);
    }

    private static double Percentile(List<double> sorted, double fraction) =>
        sorted.Count == 0 ? 0 : sorted[Math.Min(sorted.Count - 1, (int)(sorted.Count * fraction))];

    private readonly record struct SideSums(int Count, double Sum, double Squares);

    private readonly record struct WithinSplit(DamageSplit Split, double Within);

    private readonly record struct SplitKey(int HitsWith, double RatioWith);

    private readonly record struct IssueOffset(ReplayIssue Issue, double Offset);
}
