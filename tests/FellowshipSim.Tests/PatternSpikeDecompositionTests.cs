using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class PatternSpikeDecompositionTests(ITestOutputHelper output)
{
    private sealed record MemberHit(double At, double Amount, int Line);

    private sealed record LineData(IncomingHitKind Kind, double Rate, List<PatternCast> Casts, double[] Landed, double[] LandedNoCrit, double[] Gaps)
    {
        public double Mean => Landed.Average();
        public double MeanNoCrit => LandedNoCrit.Length > 0 ? LandedNoCrit.Average() : Mean;
    }

    private static readonly string[] Variants = ["today", "mean", "uniform at CV", "amounts", "no crit", "gaps", "gaps, today's amounts", "gaps, uniform at CV",
        "bursts 1 s, uniform at CV", "bursts 2 s, uniform at CV", "bursts 1 s, amounts", "bursts 2 s, amounts", "log-normal gaps, today's amounts", "log-normal gaps, uniform at CV", "log times", "log times, mean", "log, no crit"];

    private readonly record struct ClusterShape(double Size, double Gap, double StartCv);

    private readonly record struct RatioKey(Role Role, string Variant, int Window, double Quantile);

    private readonly record struct VariantKey(Role Role, string Variant);

    private readonly record struct CooccurrenceShare(double SeveralLineShare, double MeanLines);

    private readonly record struct DotWindow(double Next, double End);

    private readonly record struct FightFile(string Path, byte[] Raw);

    private static ClusterShape Clusters(LineData line, double within)
    {
        var sizes = new List<double>();
        var inside = new List<double>();
        var starts = new List<double>();
        foreach (var fight in line.Casts.GroupBy(c => c.Fight))
        {
            var phaseSeconds = fight.Select(c => c.PhaseSeconds).Order().ToList();
            var size = 1;
            var start = phaseSeconds[0];
            for (var i = 1; i <= phaseSeconds.Count; i++)
            {
                if (i < phaseSeconds.Count && phaseSeconds[i] - phaseSeconds[i - 1] <= within)
                {
                    inside.Add(phaseSeconds[i] - phaseSeconds[i - 1]);
                    size++;
                    continue;
                }
                sizes.Add(size);
                if (i < phaseSeconds.Count)
                {
                    starts.Add(phaseSeconds[i] - start);
                    start = phaseSeconds[i];
                }
                size = 1;
            }
        }
        return new ClusterShape(sizes.Average(), inside.Count > 0 ? PatternGroup.Median(inside) : 0, CoefficientOfVariation(starts));
    }

    [Fact]
    public void The_Spike_Gap_By_Its_Parts()
    {
        if (Environment.GetEnvironmentVariable("PATTERN_SPIKES") != "1")
        {
            output.WriteLine("Set PATTERN_SPIKES=1, with the fights in data/fights.");
            return;
        }
        var runs = int.TryParse(Environment.GetEnvironmentVariable("PATTERN_SPIKES_RUNS"), out var parsed) ? parsed : 40;
        var text = new StringBuilder();
        var ratios = new Dictionary<RatioKey, List<double>>();
        var cooccur = new Dictionary<VariantKey, List<CooccurrenceShare>>();
        var named = new StringBuilder();
        var namedShapes = new StringBuilder();
        var files = PatternFidelityTests.Slices().Select(s => s.Path).Distinct().ToList();
        var namedFights = NamedSlices();
        foreach (var path in files)
        {
            var raw = File.ReadAllBytes(path);
            var stem = Path.GetFileName(path)[..^".raw.json".Length];
            var reading = PatternReader.Read(raw, fight: stem);
            var lines = Lines(reading);
            var party = FightParty.Read(raw).Members;
            var tank = party.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank)?.ActorId;
            var (boss, combat, seconds) = PatternReader.PhaseWindows(raw);
            var trash = Subtract(combat, boss);
            var log = LogSeries(lines, l => l.Base, party);
            var logNoCrit = LogSeries(lines, (l, h) => h.Crit ? l.MeanNoCrit : h.Base, party);
            var rng = new Random(stem.GetHashCode(StringComparison.Ordinal) & 0x7FFFFFFF);
            var series = new Dictionary<string, List<Dictionary<int, List<MemberHit>>>>();
            foreach (var variant in Variants[..^1])
            {
                var list = new List<Dictionary<int, List<MemberHit>>>();
                for (var r = 0; r < runs; r++) list.Add(Generate(variant, lines, party, tank, boss, trash, rng));
                series[variant] = list;
            }
            series["log, no crit"] = [logNoCrit];
            foreach (var member in party)
            {
                var role = GameHeroData.ByName(member.Hero)?.Role ?? Role.Dps;
                var logHits = log.GetValueOrDefault(member.ActorId) ?? [];
                var row = new StringBuilder($"{stem,-26} {role,-6} {member.Hero,-8}");
                foreach (var window in new[] { 5, 2 })
                {
                    foreach (var quantile in new[] { 0.95, 0.99 })
                    {
                        var logSpike = Percentile(Windows(logHits, seconds, window), quantile);
                        foreach (var (variant, runsOf) in series)
                        {
                            var simSpike = Percentile(runsOf.SelectMany(s => Windows(s.GetValueOrDefault(member.ActorId) ?? [], seconds, window)), quantile);
                            var ratio = logSpike > 0 ? simSpike / logSpike : double.NaN;
                            if (!double.IsFinite(ratio)) continue;
                            var key = new RatioKey(role, variant, window, quantile);
                            if (!ratios.TryGetValue(key, out var listOf)) ratios[key] = listOf = [];
                            listOf.Add(ratio);
                            if (window == 5 && quantile == 0.95) row.Append($" {variant} {ratio:F3};");
                        }
                    }
                }
                foreach (var (variant, runsOf) in series.Where(s => s.Key is "today" or "log times").Append(new("log", [log])))
                {
                    var shares = runsOf.Select(s => Cooccurrence(s.GetValueOrDefault(member.ActorId) ?? [], seconds)).ToList();
                    var key = new VariantKey(role, variant);
                    if (!cooccur.TryGetValue(key, out var listOf)) cooccur[key] = listOf = [];
                    listOf.Add(new CooccurrenceShare(shares.Average(x => x.SeveralLineShare), shares.Average(x => x.MeanLines)));
                }
                if (namedFights.Contains(stem)) named.AppendLine(row.ToString());
            }
            if (namedFights.Contains(stem)) namedShapes.Append(Shapes(reading, stem));
            output.WriteLine($"{stem}: {lines.Count} lines");
        }

        text.AppendLine($"Spike over the log's at level 1, median over the members of each role ({files.Count} files, {runs} runs a file):");
        foreach (var window in new[] { 5, 2 })
        {
            foreach (var quantile in new[] { 0.95, 0.99 })
            {
                text.AppendLine($"  p{quantile * 100:F0} of {window} s:");
                foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
                {
                    text.Append($"    {role,-6}");
                    foreach (var variant in Variants)
                    {
                        if (!ratios.TryGetValue(new RatioKey(role, variant, window, quantile), out var listOf)) continue;
                        var sorted = listOf.Order().ToList();
                        text.Append($" {variant} {PatternFidelityTests.Median(sorted):F3};");
                    }
                    text.AppendLine($" (n={ratios.GetValueOrDefault(new RatioKey(role, "today", window, quantile))?.Count ?? 0})");
                }
            }
        }
        text.AppendLine();
        text.AppendLine("5 s windows with a hit: the share with hits of two lines or more, and the mean lines with a hit, mean over the members of a role:");
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            text.Append($"  {role,-6}");
            foreach (var variant in new[] { "log", "today", "log times" })
            {
                if (!cooccur.TryGetValue(new VariantKey(role, variant), out var listOf)) continue;
                text.Append($" {variant} {listOf.Average(x => x.SeveralLineShare):F3} / {listOf.Average(x => x.MeanLines):F2};");
            }
            text.AppendLine();
        }
        text.AppendLine();
        text.AppendLine("Named slices' members, p95 of 5 s, sim over log by variant:");
        text.Append(named);
        text.AppendLine();
        text.Append(DefaultListShapes());
        text.AppendLine();
        text.Append(namedShapes);
        output.WriteLine(text.ToString());
        var dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "pattern-spikes");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"decomposition-{Environment.GetEnvironmentVariable("PATTERN_SPIKES_LABEL") ?? "run"}.txt"), text.ToString());
    }

    internal static HashSet<string> NamedSlices()
    {
        var picked = new HashSet<string>();
        var seen = new HashSet<string>();
        foreach (var (path, _, hero) in PatternFidelityTests.Slices())
        {
            if (!seen.Add(hero)) continue;
            picked.Add(Path.GetFileName(path)[..^".raw.json".Length]);
        }
        return picked;
    }

    private static List<LineData> Lines(PatternReading reading)
    {
        var kinds = reading.Kinds();
        var hosts = reading.Hosts();
        var rates = reading.Folded();
        var lines = new List<LineData>();
        foreach (var (host, rate) in rates)
        {
            var kind = kinds.FirstOrDefault(k => k.Name == host.Name && k.Target == host.Target && k.Phase == host.Phase
                && (k.Target is IncomingHitTarget.Tank or IncomingHitTarget.All || k.Count == host.Count));
            if (kind == null) continue;
            var casts = hosts.Where(h => h.Value == host).SelectMany(h => h.Key.CastList).OrderBy(c => c.Seconds).ToList();
            double[] landed = [.. casts.SelectMany(c => c.Hits).Where(h => !h.Avoided).Select(h => h.Base)];
            double[] noCrit = [.. casts.SelectMany(c => c.Hits).Where(h => !h.Avoided && !h.Crit).Select(h => h.Base)];
            var gaps = new List<double>();
            foreach (var fight in casts.GroupBy(c => c.Fight))
            {
                var phaseSeconds = fight.Select(c => c.PhaseSeconds).Order().ToList();
                for (var i = 1; i < phaseSeconds.Count; i++) gaps.Add(phaseSeconds[i] - phaseSeconds[i - 1]);
            }
            lines.Add(new LineData(kind, rate, casts, landed, noCrit, [.. gaps]));
        }
        return lines;
    }

    private static Dictionary<int, List<MemberHit>> LogSeries(List<LineData> lines, Func<LineData, PatternCastHit, double> amount,
        IReadOnlyList<FightPartyMember> party)
    {
        var series = party.ToDictionary(m => m.ActorId, _ => new List<MemberHit>());
        for (var i = 0; i < lines.Count; i++)
        {
            foreach (var cast in lines[i].Casts)
            {
                foreach (var hit in cast.Hits)
                {
                    if (series.TryGetValue(hit.Target, out var list)) list.Add(new MemberHit(hit.Seconds, amount(lines[i], hit), i));
                }
            }
        }
        return series;
    }

    private static Dictionary<int, List<MemberHit>> LogSeries(List<LineData> lines, Func<PatternCastHit, double> amount, IReadOnlyList<FightPartyMember> party) =>
        LogSeries(lines, (_, h) => amount(h), party);

    private static Dictionary<int, List<MemberHit>> Generate(string variant, List<LineData> lines, IReadOnlyList<FightPartyMember> party, int? tank,
        IReadOnlyList<TimeWindow> boss, IReadOnlyList<TimeWindow> trash, Random rng)
    {
        var series = party.ToDictionary(m => m.ActorId, _ => new List<MemberHit>());
        for (var li = 0; li < lines.Count; li++)
        {
            var line = lines[li];
            var kind = line.Kind;
            if (line.Landed.Length == 0) continue;
            double Uniform(double spread) => spread <= 0 ? 1 : 1 + spread * (rng.NextDouble() - 0.5);
            var amountVariation = CoefficientOfVariation(line.Landed);
            var gapVariation = line.Gaps.Length > 1 ? CoefficientOfVariation(line.Gaps) : 0;
            var meanGap = line.Gaps.Length > 0 ? line.Gaps.Average() : 0;
            Func<double> amount = variant switch
            {
                "today" or "gaps, today's amounts" or "log-normal gaps, today's amounts" => () => kind.Amount * Uniform(kind.Spread ?? DamagePattern.DefaultSpread),
                "mean" => () => line.Mean * Uniform(kind.Spread ?? DamagePattern.DefaultSpread),
                "uniform at CV" or "gaps, uniform at CV" or "bursts 1 s, uniform at CV" or "bursts 2 s, uniform at CV" or "log-normal gaps, uniform at CV" =>
                    () => line.Mean * Uniform(Math.Min(2, 2 * Math.Sqrt(3) * amountVariation)),
                "no crit" => () => line.LandedNoCrit.Length > 0 ? line.LandedNoCrit[rng.Next(line.LandedNoCrit.Length)] : line.Mean,
                "log times, mean" => () => line.Mean,
                _ => () => line.Landed[rng.Next(line.Landed.Length)],
            };
            var mean = variant switch
            {
                "today" or "gaps, today's amounts" or "log-normal gaps, today's amounts" => kind.Amount,
                "no crit" => line.MeanNoCrit,
                _ => line.Mean,
            };
            var burst = kind.Burst;
            var burstGap = kind.BurstGap;
            var startCv = 0.0;
            if (variant.StartsWith("bursts", StringComparison.Ordinal) && !kind.Periodic)
            {
                var (size, inside, startVariation) = Clusters(line, variant.StartsWith("bursts 1", StringComparison.Ordinal) ? 1 : 2);
                burst = Math.Max(1, (int)Math.Round(size));
                burstGap = inside;
                startCv = startVariation;
            }
            if (variant is "log times" or "log times, mean")
            {
                foreach (var cast in line.Casts)
                {
                    foreach (var hit in cast.Hits)
                    {
                        if (series.TryGetValue(hit.Target, out var list)) list.Add(new MemberHit(hit.Seconds, amount(), li));
                    }
                }
                continue;
            }
            double members = kind.Target switch
            {
                IncomingHitTarget.Tank => 1,
                IncomingHitTarget.All => party.Count,
                _ => kind.Count,
            };
            var interval = mean * members * kind.HitsAnEvent / kind.Burst * burst / line.Rate;
            var gap = variant switch
            {
                "uniform at CV" =>() => interval * Uniform(Math.Min(2, 2 * Math.Sqrt(3) * gapVariation)),
                "gaps" or "gaps, today's amounts" or "gaps, uniform at CV" when meanGap > 0 => () => line.Gaps[rng.Next(line.Gaps.Length)] * interval / meanGap,
                "log-normal gaps, today's amounts" or "log-normal gaps, uniform at CV" when gapVariation > 0 => LogNormal(interval, Math.Sqrt(Math.Log(1 + gapVariation * gapVariation)), rng),
                _ when variant.StartsWith("bursts", StringComparison.Ordinal) && !kind.Periodic => () => interval * Uniform(Math.Min(2, 2 * Math.Sqrt(3) * startCv)),
                _ => () => interval * Uniform(kind.IntervalSpread ?? DamagePattern.DefaultSpread),
            };
            var windows = kind.Phase == IncomingHitPhase.Boss ? boss : trash;
            var total = windows.Sum(w => w.End - w.Start);
            var dots = new Dictionary<int, DotWindow>();
            void Flush(int member, double upTo)
            {
                if (!dots.TryGetValue(member, out var dot)) return;
                while (dot.Next <= upTo && dot.Next <= dot.End + 1e-3)
                {
                    series[member].Add(new MemberHit(dot.Next, amount(), li));
                    dot = dot with { Next = dot.Next + kind.Period };
                }
                dots[member] = dot;
            }
            void Cast(double castAt)
            {
                foreach (var member in Pick(kind, party, tank, rng))
                {
                    if (!kind.Periodic)
                    {
                        series[member].Add(new MemberHit(castAt, amount(), li));
                        continue;
                    }
                    Flush(member, castAt);
                    if (dots.TryGetValue(member, out var dot) && dot.Next <= dot.End + 1e-3) dots[member] = new DotWindow(dot.Next, castAt + kind.Duration);
                    else dots[member] = new DotWindow(castAt + kind.Period, castAt + kind.Duration);
                }
            }
            for (var a = kind.First ?? gap(); a < total; a += gap())
            {
                var eventAt = Map(windows, a);
                for (var b = 0; b < burst; b++) Cast(eventAt + b * burstGap);
            }
            foreach (var member in dots.Keys.ToList()) Flush(member, double.MaxValue);
        }
        return series;
    }

    private static Func<double> LogNormal(double mean, double sigma, Random rng) => () =>
    {
        var standardNormal = Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
        return mean * Math.Exp(sigma * standardNormal - sigma * sigma / 2);
    };

    private static List<int> Pick(IncomingHitKind kind, IReadOnlyList<FightPartyMember> party, int? tank, Random rng)
    {
        switch (kind.Target)
        {
            case IncomingHitTarget.Tank: return tank is { } tankId ? [tankId] : [];
            case IncomingHitTarget.All: return [.. party.Select(m => m.ActorId)];
            default:
                var pool = party.Select(m => m.ActorId).Where(id => kind.Target != IncomingHitTarget.NotTank || id != tank).ToList();
                var picked = new List<int>();
                for (var i = 0; i < kind.Count && pool.Count > 0; i++)
                {
                    var at = rng.Next(pool.Count);
                    picked.Add(pool[at]);
                    pool.RemoveAt(at);
                }
                return picked;
        }
    }

    private static double Map(IReadOnlyList<TimeWindow> windows, double active)
    {
        foreach (var (start, end) in windows)
        {
            if (active <= end - start) return start + active;
            active -= end - start;
        }
        return windows.Count > 0 ? windows[^1].End : 0;
    }

    private static List<TimeWindow> Subtract(IReadOnlyList<TimeWindow> from, IReadOnlyList<TimeWindow> less)
    {
        var result = new List<TimeWindow>();
        foreach (var (start, end) in from)
        {
            var at = start;
            foreach (var (lessStart, lessEnd) in less.Where(l => l.End > start && l.Start < end).OrderBy(l => l.Start))
            {
                if (lessStart > at) result.Add(new TimeWindow(at, lessStart));
                at = Math.Max(at, lessEnd);
            }
            if (at < end) result.Add(new TimeWindow(at, end));
        }
        return result;
    }

    internal static double CoefficientOfVariation(IReadOnlyCollection<double> values)
    {
        if (values.Count < 2) return 0;
        var mean = values.Average();
        return mean > 0 ? Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1)) / mean : 0;
    }

    private static IEnumerable<double> Windows(List<MemberHit> hits, double seconds, int width)
    {
        var sorted = hits.OrderBy(h => h.At).ToList();
        var low = 0;
        var high = 0;
        var sum = 0.0;
        for (var start = 0.0; start + width <= seconds; start += 1)
        {
            while (high < sorted.Count && sorted[high].At < start + width) sum += sorted[high++].Amount;
            while (low < high && sorted[low].At < start) sum -= sorted[low++].Amount;
            yield return sum;
        }
    }

    private static CooccurrenceShare Cooccurrence(List<MemberHit> hits, double seconds)
    {
        var sorted = hits.OrderBy(h => h.At).ToList();
        var low = 0;
        var high = 0;
        var withHit = 0;
        var severalLines = 0;
        var lineSum = 0.0;
        var counts = new Dictionary<int, int>();
        for (var start = 0.0; start + 5 <= seconds; start += 1)
        {
            while (high < sorted.Count && sorted[high].At < start + 5) { counts[sorted[high].Line] = counts.GetValueOrDefault(sorted[high].Line) + 1; high++; }
            while (low < high && sorted[low].At < start)
            {
                if (--counts[sorted[low].Line] == 0) counts.Remove(sorted[low].Line);
                low++;
            }
            if (counts.Count == 0) continue;
            withHit++;
            lineSum += counts.Count;
            if (counts.Count >= 2) severalLines++;
        }
        return withHit == 0 ? new CooccurrenceShare(0, 0) : new CooccurrenceShare((double)severalLines / withHit, lineSum / withHit);
    }

    private static double Percentile(IEnumerable<double> values, double quantile)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Count - 1, quantile * sorted.Count)];
    }

    private static string DefaultListShapes()
    {
        static bool OfPatch(byte[] raw)
        {
            using var summary = WholeFight.ToDungeonFight(raw);
            var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summary.RootElement.GetProperty("report_start_time").GetDouble()).UtcDateTime;
            return Logs.GamePatch.Current.Covers(start, null);
        }
        var all = PatternReading.Combine(WholeFightFiles.All().Select(p => new FightFile(p, File.ReadAllBytes(p))).Where(f => OfPatch(f.Raw))
            .Select(f => PatternReader.Read(f.Raw, fight: Path.GetFileName(f.Path))));
        return Shapes(all, $"Lines of the patch's files together ({all.FightCount} files)");
    }

    private static string Shapes(PatternReading all, string title)
    {
        var text = new StringBuilder($"{title}: amounts over the line's median landed amount, gaps in phase time over their mean\n");
        foreach (var line in Lines(all))
        {
            var sorted = line.Landed.Order().ToList();
            var median = PatternGroup.Median(sorted);
            string QuantileOver(IReadOnlyList<double> values, double quantile, double over) => (values[(int)Math.Min(values.Count - 1, quantile * values.Count)] / over).ToString("F2");
            var crits = line.Casts.SelectMany(c => c.Hits).Count(h => h.Crit);
            var gaps = line.Gaps.Order().ToList();
            var meanGap = gaps.Count > 0 ? gaps.Average() : 0;
            text.AppendLine($"  {IncomingHitLine.Format(line.Kind)}");
            text.AppendLine($"    amounts {sorted.Count}: mean/median {line.Mean / median:F3}, CV {CoefficientOfVariation(sorted):F3} (no crit {CoefficientOfVariation(line.LandedNoCrit):F3}), crits {crits} " +
                $"({(double)crits / Math.Max(1, sorted.Count):P1}), p10 {QuantileOver(sorted, 0.1, median)} p90 {QuantileOver(sorted, 0.9, median)} p95 {QuantileOver(sorted, 0.95, median)} p99 {QuantileOver(sorted, 0.99, median)} max {sorted[^1] / median:F2}");
            if (gaps.Count > 1)
                text.AppendLine($"    gaps {gaps.Count}: CV {CoefficientOfVariation(gaps):F3}, p10 {QuantileOver(gaps, 0.1, meanGap)} p50 {QuantileOver(gaps, 0.5, meanGap)} p90 {QuantileOver(gaps, 0.9, meanGap)} p99 {QuantileOver(gaps, 0.99, meanGap)}; " +
                    $"clusters within 1 s {Clusters(line, 1).Size:F2} casts, gap {Clusters(line, 1).Gap:F2} s, start CV {Clusters(line, 1).StartCv:F3}; within 2 s {Clusters(line, 2).Size:F2}, {Clusters(line, 2).Gap:F2} s, {Clusters(line, 2).StartCv:F3}; " +
                    $"casts {line.Casts.Count} against the pattern's {line.Rate * all.Seconds(line.Kind.Phase) / (line.Kind.Amount * MembersOf(all, line.Kind) * line.Kind.HitsAnEvent):F0} at the median, {line.Rate * all.Seconds(line.Kind.Phase) / (line.Mean * MembersOf(all, line.Kind) * line.Kind.HitsAnEvent):F0} at the mean");
        }
        text.AppendLine("  The pattern's uniform spread s has a CV of s / (2 sqrt 3): 0.058 at 0.2, 0.577 at its most, 2.");
        return text.ToString();
    }

    private static double MembersOf(PatternReading reading, IncomingHitKind kind) => reading.MembersACast(kind.Target, kind.Count, kind.Phase);
}
