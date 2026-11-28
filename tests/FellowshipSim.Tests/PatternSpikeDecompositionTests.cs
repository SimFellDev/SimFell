using System.Text;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The parts of the gap between a pattern's spikes and a log's, at level 1 (the unmitigated base amount), over every
/// whole-fight file of the patch with a slice of a tank or a healer (<see cref="PatternFidelityTests.Slices"/>). Each file's
/// own lines (<see cref="PatternReader"/>) run in a generator of the pattern's process alone (no hero, no member term) on
/// the log's boss and trash windows, in variants that each change one part:
/// <list type="bullet">
/// <item><c>today</c>: the reader's lines with each interval a uniform roll of their interval spread (the pattern's 0.2
/// for none), with no interval sigma: before the reader measured the spreads, the median amount and both spreads of 0.2.</item>
/// <item><c>mean</c>: the amount at the mean of the line's landed hits, the interval rate-matched to it.</item>
/// <item><c>amounts</c>: each hit's amount drawn from the line's landed hits, crits among them; <c>no crit</c> without them.</item>
/// <item><c>gaps</c>: <c>amounts</c>, and each interval drawn from the line's gaps between casts in its phase's time.</item>
/// <item><c>log times</c>: the log's own casts, members and times, each hit's amount drawn from its line's landed hits.</item>
/// <item><c>log times, mean</c>: the log's own casts at the line's mean amount.</item>
/// <item><c>log, no crit</c>: the log with each crit at its line's mean landed amount without crits.</item>
/// </list>
/// The spike is the 95th percentile of a member's 5 s sum, a window starting each second, over its max health, sim over log;
/// the median over the members of a role. <c>PATTERN_SPIKES=1</c> runs it; <c>PATTERN_SPIKES_RUNS</c> (default 40) sets the
/// runs a file.
/// </summary>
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

    // A line's casts in clusters: consecutive casts of one fight within `within` seconds of phase time. The mean casts of a
    // cluster, the median gap inside one, and the CV of the gaps from one cluster's start to the next's.
    private static (double Size, double Gap, double StartCv) Clusters(LineData line, double within)
    {
        var sizes = new List<double>();
        var inside = new List<double>();
        var starts = new List<double>();
        foreach (var fight in line.Casts.GroupBy(c => c.Fight))
        {
            var t = fight.Select(c => c.PhaseSeconds).Order().ToList();
            int size = 1;
            double start = t[0];
            for (int i = 1; i <= t.Count; i++)
            {
                if (i < t.Count && t[i] - t[i - 1] <= within)
                {
                    inside.Add(t[i] - t[i - 1]);
                    size++;
                    continue;
                }
                sizes.Add(size);
                if (i < t.Count)
                {
                    starts.Add(t[i] - start);
                    start = t[i];
                }
                size = 1;
            }
        }
        return (sizes.Average(), inside.Count > 0 ? PatternGroup.Median(inside) : 0, Cv(starts));
    }

    [Fact]
    public void The_Spike_Gap_By_Its_Parts()
    {
        if (Environment.GetEnvironmentVariable("PATTERN_SPIKES") != "1")
        {
            output.WriteLine("Set PATTERN_SPIKES=1, with the fights in data/fights.");
            return;
        }
        int runs = int.TryParse(Environment.GetEnvironmentVariable("PATTERN_SPIKES_RUNS"), out int n) ? n : 40;
        var text = new StringBuilder();
        // (role, variant, window, quantile) -> each member's ratio
        var ratios = new Dictionary<(Role, string, int, double), List<double>>();
        var cooccur = new Dictionary<(Role, string), List<(double Two, double Lines)>>();
        var named = new StringBuilder();
        var namedShapes = new StringBuilder();
        var files = PatternFidelityTests.Slices().Select(s => s.Path).Distinct().ToList();
        var namedFights = NamedSlices();
        foreach (string path in files)
        {
            byte[] raw = File.ReadAllBytes(path);
            string stem = Path.GetFileName(path)[..^".raw.json".Length];
            var reading = PatternReader.Read(raw, fight: stem);
            var lines = Lines(reading);
            var party = FightParty.Read(raw).Members;
            int? tank = party.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank)?.ActorId;
            var (boss, combat, seconds) = PatternReader.PhaseWindows(raw);
            var trash = Subtract(combat, boss);
            var log = LogSeries(lines, l => l.Base, party);
            var logNoCrit = LogSeries(lines, (l, h) => h.Crit ? l.MeanNoCrit : h.Base, party);
            var rng = new Random(stem.GetHashCode(StringComparison.Ordinal) & 0x7FFFFFFF);
            var series = new Dictionary<string, List<Dictionary<int, List<MemberHit>>>>();
            foreach (string v in Variants[..^1])
            {
                var list = new List<Dictionary<int, List<MemberHit>>>();
                for (int r = 0; r < runs; r++) list.Add(Generate(v, lines, party, tank, boss, trash, rng));
                series[v] = list;
            }
            series["log, no crit"] = [logNoCrit];
            foreach (var m in party)
            {
                var role = GameHeroData.ByName(m.Hero)?.Role ?? Role.Dps;
                var logHits = log.GetValueOrDefault(m.ActorId) ?? [];
                var row = new StringBuilder($"{stem,-26} {role,-6} {m.Hero,-8}");
                foreach (int window in new[] { 5, 2 })
                {
                    foreach (double q in new[] { 0.95, 0.99 })
                    {
                        double logSpike = Percentile(Windows(logHits, seconds, window), q);
                        foreach (var (v, runsOf) in series)
                        {
                            double simSpike = Percentile(runsOf.SelectMany(s => Windows(s.GetValueOrDefault(m.ActorId) ?? [], seconds, window)), q);
                            double ratio = logSpike > 0 ? simSpike / logSpike : double.NaN;
                            if (!double.IsFinite(ratio)) continue;
                            var key = (role, v, window, q);
                            if (!ratios.TryGetValue(key, out var listOf)) ratios[key] = listOf = [];
                            listOf.Add(ratio);
                            if (window == 5 && q == 0.95) row.Append($" {v} {ratio:F3};");
                        }
                    }
                }
                foreach (var (v, runsOf) in series.Where(s => s.Key is "today" or "log times").Append(new("log", [log])))
                {
                    var c = runsOf.Select(s => Cooccurrence(s.GetValueOrDefault(m.ActorId) ?? [], seconds)).ToList();
                    var key = (role, v);
                    if (!cooccur.TryGetValue(key, out var listOf)) cooccur[key] = listOf = [];
                    listOf.Add((c.Average(x => x.Two), c.Average(x => x.Lines)));
                }
                if (namedFights.Contains(stem)) named.AppendLine(row.ToString());
            }
            if (namedFights.Contains(stem)) namedShapes.Append(Shapes(reading, stem));
            output.WriteLine($"{stem}: {lines.Count} lines");
        }

        text.AppendLine($"Spike over the log's at level 1, median over the members of each role ({files.Count} files, {runs} runs a file):");
        foreach (int window in new[] { 5, 2 })
        {
            foreach (double q in new[] { 0.95, 0.99 })
            {
                text.AppendLine($"  p{q * 100:F0} of {window} s:");
                foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
                {
                    text.Append($"    {role,-6}");
                    foreach (string v in Variants)
                    {
                        if (!ratios.TryGetValue((role, v, window, q), out var listOf)) continue;
                        var sorted = listOf.Order().ToList();
                        text.Append($" {v} {PatternFidelityTests.Median(sorted):F3};");
                    }
                    text.AppendLine($" (n={ratios.GetValueOrDefault((role, "today", window, q))?.Count ?? 0})");
                }
            }
        }
        text.AppendLine();
        text.AppendLine("5 s windows with a hit: the share with hits of two lines or more, and the mean lines with a hit, mean over the members of a role:");
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            text.Append($"  {role,-6}");
            foreach (string v in new[] { "log", "today", "log times" })
            {
                if (!cooccur.TryGetValue((role, v), out var listOf)) continue;
                text.Append($" {v} {listOf.Average(x => x.Two):F3} / {listOf.Average(x => x.Lines):F2};");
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
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "pattern-spikes");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"decomposition-{Environment.GetEnvironmentVariable("PATTERN_SPIKES_LABEL") ?? "run"}.txt"), text.ToString());
    }

    /// <summary>Three tank slices and three healer slices, the first of each hero in <see cref="PatternFidelityTests.Slices"/>.</summary>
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

    // Each line of a reading with its host group's and folded groups' casts, the landed amounts and the gaps in phase time.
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
                var t = fight.Select(c => c.PhaseSeconds).Order().ToList();
                for (int i = 1; i < t.Count; i++) gaps.Add(t[i] - t[i - 1]);
            }
            lines.Add(new LineData(kind, rate, casts, landed, noCrit, [.. gaps]));
        }
        return lines;
    }

    private static Dictionary<int, List<MemberHit>> LogSeries(List<LineData> lines, Func<LineData, PatternCastHit, double> amount,
        IReadOnlyList<FightPartyMember> party)
    {
        var series = party.ToDictionary(m => m.ActorId, _ => new List<MemberHit>());
        for (int i = 0; i < lines.Count; i++)
        {
            foreach (var c in lines[i].Casts)
            {
                foreach (var h in c.Hits)
                {
                    if (series.TryGetValue(h.Target, out var list)) list.Add(new MemberHit(h.Seconds, amount(lines[i], h), i));
                }
            }
        }
        return series;
    }

    private static Dictionary<int, List<MemberHit>> LogSeries(List<LineData> lines, Func<PatternCastHit, double> amount, IReadOnlyList<FightPartyMember> party) =>
        LogSeries(lines, (_, h) => amount(h), party);

    // One run of a variant of the pattern's process on the log's windows.
    private static Dictionary<int, List<MemberHit>> Generate(string variant, List<LineData> lines, IReadOnlyList<FightPartyMember> party, int? tank,
        IReadOnlyList<(double Start, double End)> boss, IReadOnlyList<(double Start, double End)> trash, Random rng)
    {
        var series = party.ToDictionary(m => m.ActorId, _ => new List<MemberHit>());
        for (int li = 0; li < lines.Count; li++)
        {
            var line = lines[li];
            var kind = line.Kind;
            if (line.Landed.Length == 0) continue;
            double U(double spread) => spread <= 0 ? 1 : 1 + spread * (rng.NextDouble() - 0.5);
            double cvAmount = Cv(line.Landed), cvGap = line.Gaps.Length > 1 ? Cv(line.Gaps) : 0;
            double meanGap = line.Gaps.Length > 0 ? line.Gaps.Average() : 0;
            Func<double> amount = variant switch
            {
                "today" or "gaps, today's amounts" or "log-normal gaps, today's amounts" => () => kind.Amount * U(kind.Spread ?? DamagePattern.DefaultSpread),
                "mean" => () => line.Mean * U(kind.Spread ?? DamagePattern.DefaultSpread),
                "uniform at CV" or "gaps, uniform at CV" or "bursts 1 s, uniform at CV" or "bursts 2 s, uniform at CV" or "log-normal gaps, uniform at CV" =>
                    () => line.Mean * U(Math.Min(2, 2 * Math.Sqrt(3) * cvAmount)),
                "no crit" => () => line.LandedNoCrit.Length > 0 ? line.LandedNoCrit[rng.Next(line.LandedNoCrit.Length)] : line.Mean,
                "log times, mean" => () => line.Mean,
                _ => () => line.Landed[rng.Next(line.Landed.Length)],
            };
            double mean = variant switch
            {
                "today" or "gaps, today's amounts" or "log-normal gaps, today's amounts" => kind.Amount,
                "no crit" => line.MeanNoCrit,
                _ => line.Mean,
            };
            int burst = kind.Burst;
            double burstGap = kind.BurstGap, startCv = 0;
            if (variant.StartsWith("bursts", StringComparison.Ordinal) && !kind.Periodic)
            {
                var (size, inside, cv) = Clusters(line, variant.StartsWith("bursts 1", StringComparison.Ordinal) ? 1 : 2);
                burst = Math.Max(1, (int)Math.Round(size));
                burstGap = inside;
                startCv = cv;
            }
            if (variant is "log times" or "log times, mean")
            {
                foreach (var c in line.Casts)
                {
                    foreach (var h in c.Hits)
                    {
                        if (series.TryGetValue(h.Target, out var list)) list.Add(new MemberHit(h.Seconds, amount(), li));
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
            double interval = mean * members * kind.HitsAnEvent / kind.Burst * burst / line.Rate;
            Func<double> gap = variant switch
            {
                "uniform at CV" =>() => interval * U(Math.Min(2, 2 * Math.Sqrt(3) * cvGap)),
                "gaps" or "gaps, today's amounts" or "gaps, uniform at CV" when meanGap > 0 => () => line.Gaps[rng.Next(line.Gaps.Length)] * interval / meanGap,
                "log-normal gaps, today's amounts" or "log-normal gaps, uniform at CV" when cvGap > 0 => LogNormal(interval, Math.Sqrt(Math.Log(1 + cvGap * cvGap)), rng),
                _ when variant.StartsWith("bursts", StringComparison.Ordinal) && !kind.Periodic => () => interval * U(Math.Min(2, 2 * Math.Sqrt(3) * startCv)),
                _ => () => interval * U(kind.IntervalSpread ?? DamagePattern.DefaultSpread),
            };
            var windows = kind.Phase == IncomingHitPhase.Boss ? boss : trash;
            double total = windows.Sum(w => w.End - w.Start);
            var dots = new Dictionary<int, (double Next, double End)>();
            void Flush(int member, double upTo)
            {
                if (!dots.TryGetValue(member, out var d)) return;
                while (d.Next <= upTo && d.Next <= d.End + 1e-3)
                {
                    series[member].Add(new MemberHit(d.Next, amount(), li));
                    d.Next += kind.Period;
                }
                dots[member] = d;
            }
            void Cast(double t)
            {
                foreach (int member in Pick(kind, party, tank, rng))
                {
                    if (!kind.Periodic)
                    {
                        series[member].Add(new MemberHit(t, amount(), li));
                        continue;
                    }
                    Flush(member, t);
                    if (dots.TryGetValue(member, out var d) && d.Next <= d.End + 1e-3) dots[member] = (d.Next, t + kind.Duration);
                    else dots[member] = (t + kind.Period, t + kind.Duration);
                }
            }
            for (double a = kind.First ?? gap(); a < total; a += gap())
            {
                double t = Map(windows, a);
                for (int b = 0; b < burst; b++) Cast(t + b * burstGap);
            }
            foreach (int member in dots.Keys.ToList()) Flush(member, double.MaxValue);
        }
        return series;
    }

    // A log-normal draw of mean `mean` and log sigma `sigma` (Box-Muller).
    private static Func<double> LogNormal(double mean, double sigma, Random rng) => () =>
    {
        double z = Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
        return mean * Math.Exp(sigma * z - sigma * sigma / 2);
    };

    private static List<int> Pick(IncomingHitKind kind, IReadOnlyList<FightPartyMember> party, int? tank, Random rng)
    {
        switch (kind.Target)
        {
            case IncomingHitTarget.Tank: return tank is { } t ? [t] : [];
            case IncomingHitTarget.All: return [.. party.Select(m => m.ActorId)];
            default:
                var pool = party.Select(m => m.ActorId).Where(id => kind.Target != IncomingHitTarget.NotTank || id != tank).ToList();
                var picked = new List<int>();
                for (int i = 0; i < kind.Count && pool.Count > 0; i++)
                {
                    int at = rng.Next(pool.Count);
                    picked.Add(pool[at]);
                    pool.RemoveAt(at);
                }
                return picked;
        }
    }

    // The real time of an active time of a phase's windows.
    private static double Map(IReadOnlyList<(double Start, double End)> windows, double active)
    {
        foreach (var (start, end) in windows)
        {
            if (active <= end - start) return start + active;
            active -= end - start;
        }
        return windows.Count > 0 ? windows[^1].End : 0;
    }

    private static List<(double Start, double End)> Subtract(IReadOnlyList<(double Start, double End)> from, IReadOnlyList<(double Start, double End)> less)
    {
        var result = new List<(double Start, double End)>();
        foreach (var (start, end) in from)
        {
            double at = start;
            foreach (var (ls, le) in less.Where(l => l.End > start && l.Start < end).OrderBy(l => l.Start))
            {
                if (ls > at) result.Add((at, ls));
                at = Math.Max(at, le);
            }
            if (at < end) result.Add((at, end));
        }
        return result;
    }

    internal static double Cv(IReadOnlyCollection<double> values)
    {
        if (values.Count < 2) return 0;
        double mean = values.Average();
        return mean > 0 ? Math.Sqrt(values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1)) / mean : 0;
    }

    private static IEnumerable<double> Windows(List<MemberHit> hits, double seconds, int width)
    {
        var sorted = hits.OrderBy(h => h.At).ToList();
        int lo = 0, hi = 0;
        double sum = 0;
        for (double start = 0; start + width <= seconds; start += 1)
        {
            while (hi < sorted.Count && sorted[hi].At < start + width) sum += sorted[hi++].Amount;
            while (lo < hi && sorted[lo].At < start) sum -= sorted[lo++].Amount;
            yield return sum;
        }
    }

    // The share of 5 s windows with a hit that have hits of two lines or more, and their mean lines with a hit.
    private static (double Two, double Lines) Cooccurrence(List<MemberHit> hits, double seconds)
    {
        var sorted = hits.OrderBy(h => h.At).ToList();
        int lo = 0, hi = 0, withHit = 0, two = 0;
        double lineSum = 0;
        var counts = new Dictionary<int, int>();
        for (double start = 0; start + 5 <= seconds; start += 1)
        {
            while (hi < sorted.Count && sorted[hi].At < start + 5) { counts[sorted[hi].Line] = counts.GetValueOrDefault(sorted[hi].Line) + 1; hi++; }
            while (lo < hi && sorted[lo].At < start)
            {
                if (--counts[sorted[lo].Line] == 0) counts.Remove(sorted[lo].Line);
                lo++;
            }
            if (counts.Count == 0) continue;
            withHit++;
            lineSum += counts.Count;
            if (counts.Count >= 2) two++;
        }
        return withHit == 0 ? (0, 0) : ((double)two / withHit, lineSum / withHit);
    }

    private static double Percentile(IEnumerable<double> values, double q)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Count - 1, q * sorted.Count)];
    }

    // The amounts and the gaps of each line of the files together (the default list's lines when the files are the patch's 41).
    private static string DefaultListShapes()
    {
        static bool OfPatch(byte[] raw)
        {
            using var summary = WholeFight.ToDungeonFight(raw);
            var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summary.RootElement.GetProperty("report_start_time").GetDouble()).UtcDateTime;
            return Logs.GamePatch.Current.Covers(start, null);
        }
        var all = PatternReading.Combine(WholeFightFiles.All().Select(p => (Path: p, Raw: File.ReadAllBytes(p))).Where(f => OfPatch(f.Raw))
            .Select(f => PatternReader.Read(f.Raw, fight: Path.GetFileName(f.Path))));
        return Shapes(all, $"Lines of the patch's files together ({all.FightCount} files)");
    }

    // Each line's amounts and gaps against the pattern's.
    private static string Shapes(PatternReading all, string title)
    {
        var text = new StringBuilder($"{title}: amounts over the line's median landed amount, gaps in phase time over their mean\n");
        foreach (var line in Lines(all))
        {
            var sorted = line.Landed.Order().ToList();
            double median = PatternGroup.Median(sorted);
            string Q(IReadOnlyList<double> s, double q, double over) => (s[(int)Math.Min(s.Count - 1, q * s.Count)] / over).ToString("F2");
            int crits = line.Casts.SelectMany(c => c.Hits).Count(h => h.Crit);
            var gaps = line.Gaps.Order().ToList();
            double meanGap = gaps.Count > 0 ? gaps.Average() : 0;
            text.AppendLine($"  {IncomingHitLine.Format(line.Kind)}");
            text.AppendLine($"    amounts {sorted.Count}: mean/median {line.Mean / median:F3}, CV {Cv(sorted):F3} (no crit {Cv(line.LandedNoCrit):F3}), crits {crits} " +
                $"({(double)crits / Math.Max(1, sorted.Count):P1}), p10 {Q(sorted, 0.1, median)} p90 {Q(sorted, 0.9, median)} p95 {Q(sorted, 0.95, median)} p99 {Q(sorted, 0.99, median)} max {sorted[^1] / median:F2}");
            if (gaps.Count > 1)
                text.AppendLine($"    gaps {gaps.Count}: CV {Cv(gaps):F3}, p10 {Q(gaps, 0.1, meanGap)} p50 {Q(gaps, 0.5, meanGap)} p90 {Q(gaps, 0.9, meanGap)} p99 {Q(gaps, 0.99, meanGap)}; " +
                    $"clusters within 1 s {Clusters(line, 1).Size:F2} casts, gap {Clusters(line, 1).Gap:F2} s, start CV {Clusters(line, 1).StartCv:F3}; within 2 s {Clusters(line, 2).Size:F2}, {Clusters(line, 2).Gap:F2} s, {Clusters(line, 2).StartCv:F3}; " +
                    $"casts {line.Casts.Count} against the pattern's {line.Rate * all.Seconds(line.Kind.Phase) / (line.Kind.Amount * MembersOf(all, line.Kind) * line.Kind.HitsAnEvent):F0} at the median, {line.Rate * all.Seconds(line.Kind.Phase) / (line.Mean * MembersOf(all, line.Kind) * line.Kind.HitsAnEvent):F0} at the mean");
        }
        text.AppendLine("  The pattern's uniform spread s has a CV of s / (2 sqrt 3): 0.058 at 0.2, 0.577 at its most, 2.");
        return text.ToString();
    }

    private static double MembersOf(PatternReading reading, IncomingHitKind kind) => reading.MembersACast(kind.Target, kind.Count, kind.Phase);
}
