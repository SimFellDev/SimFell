using System.Collections.Concurrent;
using System.Text;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

using static FellowshipSim.Engine.Replay.RawFightValue;

namespace FellowshipSim.Tests;

/// <summary>
/// The default list's spike against each whole-fight file of the patch, at level 1 (the unmitigated amount over max health),
/// by member role and phase. A generator of the pattern alone (no hero, no member term) runs the default list's boss lines
/// in each file's boss windows and its trash lines in its trash windows, at the file's difficulty, so only the lines differ
/// from the log. The spike is a percentile of a member's sum over windows inside the phase, a window starting each second;
/// each file's member has sim over log, and a role's value is the median over the files' members.
/// <para>
/// The candidates differ in each line's <c>spread</c> and <c>interval_sigma</c> alone: <c>pooled</c> is the reader's
/// combined statistic (<see cref="PatternReading.Kinds"/>), <c>median</c> the median over the fights of each fight's own
/// line, <c>equal</c> a pool with each fight's hits and gaps of equal weight a fight.
/// </para>
/// <c>PATTERN_DEFAULT_FIT=1</c> runs it (<c>PATTERN_DEFAULT_FIT_RUNS</c>, default 40 runs a file);
/// <c>PATTERN_DEFAULT_FIT_TRAINING=1</c> also runs each candidate's healer training fights (500 fights of 300 s).
/// </summary>
public class DefaultListFitTests(ITestOutputHelper output)
{
    private sealed record MemberHit(double At, double Amount);

    internal static readonly (string Name, int Seconds, double Quantile)[] Spikes = [("p95 5 s", 5, 0.95), ("p99 5 s", 5, 0.99), ("p95 2 s", 2, 0.95)];

    private static readonly Role[] Roles = [Role.Tank, Role.Healer, Role.Dps];

    // Boss windows, trash windows, and every window in combat (Any).
    private static readonly IncomingHitPhase[] Phases = [IncomingHitPhase.Boss, IncomingHitPhase.Trash, IncomingHitPhase.Any];

    [Fact]
    public void The_Default_Lists_Spike_Against_Each_File_Of_The_Patch_By_Candidate()
    {
        if (Environment.GetEnvironmentVariable("PATTERN_DEFAULT_FIT") != "1")
        {
            output.WriteLine("Set PATTERN_DEFAULT_FIT=1, with the fights in data/fights.");
            return;
        }
        int runs = int.TryParse(Environment.GetEnvironmentVariable("PATTERN_DEFAULT_FIT_RUNS"), out int n) ? n : 40;
        var files = PatchFiles();
        var candidates = Candidates(files);
        var text = new StringBuilder();
        text.AppendLine($"{files.Count} whole-fight files of {GamePatch.Current.Name}, {runs} runs a file and candidate.");
        text.AppendLine();
        text.AppendLine("Each candidate's lines (spread / interval_sigma):");
        foreach (var (name, kinds) in candidates)
            text.AppendLine($"  {name,-7} " + string.Join("; ", kinds.Select(k => $"{k.Phase} {k.Name} {k.Target} {k.Spread}/{k.IntervalSigma}")));
        text.AppendLine();

        // (role, phase, spike) -> the log's spike of each file's member; (candidate, role, phase, spike) -> sim over log.
        var logs = new Dictionary<(Role, IncomingHitPhase, int), List<double>>();
        var ratios = new Dictionary<(string, Role, IncomingHitPhase, int), List<double>>();
        foreach (var (path, raw) in files)
        {
            var fight = Fight.Read(raw);
            var log = fight.LogSeries(raw);
            var rng = new Random(Path.GetFileName(path).GetHashCode(StringComparison.Ordinal) & 0x7FFFFFFF);
            var simmed = candidates.ToDictionary(c => c.Name, c => Enumerable.Range(0, runs).Select(_ => fight.Generate(c.Kinds, rng)).ToList());
            foreach (var m in fight.Party)
            {
                var role = GameHeroData.ByName(m.Hero)?.Role ?? Role.Dps;
                foreach (var phase in Phases)
                {
                    var windows = phase switch { IncomingHitPhase.Boss => fight.Boss, IncomingHitPhase.Trash => fight.Trash, _ => fight.Combat };
                    for (int s = 0; s < Spikes.Length; s++)
                    {
                        var (_, width, q) = Spikes[s];
                        double logSpike = Percentile(Sums(log.GetValueOrDefault(m.ActorId) ?? [], windows, width), q) * fight.Damage / m.MaxHealth;
                        if (!(logSpike > 0)) continue;
                        Add(logs, (role, phase, s), logSpike);
                        foreach (var (name, runsOf) in simmed)
                        {
                            double sim = Percentile(runsOf.SelectMany(r => Sums(r.GetValueOrDefault(m.ActorId) ?? [], windows, width)), q) * fight.Damage / m.MaxHealth;
                            Add(ratios, (name, role, phase, s), sim / logSpike);
                        }
                    }
                }
            }
            output.WriteLine($"{Path.GetFileName(path)}: done");
        }

        text.AppendLine("The logs' spike at level 1 over max health, median [quartiles] over the files' members:");
        foreach (var phase in Phases)
            foreach (var role in Roles)
                text.AppendLine($"  {phase,-5} {role,-6} " + string.Join("  ", Enumerable.Range(0, Spikes.Length).Select(s =>
                    $"{Spikes[s].Name} {Quartiles(logs.GetValueOrDefault((role, phase, s)) ?? [])}")));
        text.AppendLine();
        text.AppendLine("The default list's spike over the log's, median [quartiles] over the files' members:");
        var score = new Dictionary<string, List<double>>();
        foreach (var (name, _) in candidates)
        {
            text.AppendLine($"  {name}:");
            foreach (var phase in Phases)
                foreach (var role in Roles)
                {
                    text.AppendLine($"    {phase,-5} {role,-6} " + string.Join("  ", Enumerable.Range(0, Spikes.Length).Select(s =>
                        $"{Spikes[s].Name} {Quartiles(ratios.GetValueOrDefault((name, role, phase, s)) ?? [])}")));
                    if (phase != IncomingHitPhase.Any && ratios.GetValueOrDefault((name, role, phase, 0)) is { Count: > 0 } r) Add(score, name, Median(r));
                }
        }
        text.AppendLine();
        text.AppendLine("Each candidate's p95 of 5 s medians over the six roles and phases: their range and their largest distance from 1:");
        foreach (var (name, medians) in score)
            text.AppendLine($"  {name,-7} [{medians.Min():F3}, {medians.Max():F3}], largest |median − 1| {medians.Max(m => Math.Abs(m - 1)):F3}, mean |median − 1| {medians.Average(m => Math.Abs(m - 1)):F3}");

        if (Environment.GetEnvironmentVariable("PATTERN_DEFAULT_FIT_TRAINING") == "1")
        {
            text.AppendLine();
            text.AppendLine("The healers' training fights (500 fights of 300 s with deaths, the gated tests' profiles), by candidate, for information:");
            foreach (var (name, kinds) in candidates)
                foreach (var (hero, profile) in new[] { ("Aeona", "levinhuk_chrono_trigger"), ("Sylvie", "onetoomany_unyielding_bloom"), ("Vigour", "uugg_lights_reverence") })
                    text.AppendLine($"  {name,-7} {hero,-7} {Training(hero, profile, kinds)}");
        }
        output.WriteLine(text.ToString());
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "pattern-spikes");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"default-list-fit-{Environment.GetEnvironmentVariable("PATTERN_DEFAULT_FIT_LABEL") ?? "run"}.txt"), text.ToString());

        // The default list against the logs: each role's median over the files' members of the p95 of 5 s over every window
        // in combat. Over the 41 files of 0.5.1.0 (pattern-spikes/default-list-fit.txt) it is within the band below; the
        // phases apart are printed.
        if (files.Count != 41) return;
        Assert.Equal(DamagePatternDefaults.Hits, candidates.Single(c => c.Name == "equal").Kinds);
        foreach (var role in Roles) Assert.InRange(Median(ratios[("equal", role, IncomingHitPhase.Any, 0)]), 0.80, 1.20);
    }

    /// <summary>The whole-fight files of the patch.</summary>
    internal static List<(string Path, byte[] Raw)> PatchFiles()
    {
        var files = new List<(string, byte[])>();
        foreach (string path in WholeFightFiles.All())
        {
            byte[] raw = File.ReadAllBytes(path);
            using var summary = WholeFight.ToDungeonFight(raw);
            var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summary.RootElement.GetProperty("report_start_time").GetDouble()).UtcDateTime;
            if (GamePatch.Current.Covers(start, null)) files.Add((path, raw));
        }
        return files;
    }

    // The candidates: the reader's lines over the files, with each line's spread and sigma by each statistic.
    private static List<(string Name, IReadOnlyList<IncomingHitKind> Kinds)> Candidates(List<(string Path, byte[] Raw)> files)
    {
        var readings = files.Select(f => PatternReader.Read(f.Raw, fight: Path.GetFileName(f.Path))).ToList();
        var all = PatternReading.Combine(readings);
        var lines = all.Kinds();
        string Key(IncomingHitKind k) => $"{k.Phase} {k.Name} {k.Target} {k.Count}";
        var perFight = readings.SelectMany(r => r.Kinds()).GroupBy(Key).ToDictionary(g => g.Key, g => g.ToList());
        var hosts = all.Hosts();
        // A line's spread and sigma with each landed hit and gap of weight `weight(count of the fight's)`.
        IncomingHitKind Pool(IncomingHitKind k, Func<int, double> weight)
        {
            var host = all.Folded().Keys.Single(g => g.Name == k.Name && g.Target == k.Target && g.Phase == k.Phase
                && (k.Target is IncomingHitTarget.Tank or IncomingHitTarget.All || g.Count == k.Count));
            var casts = hosts.Where(h => h.Value == host).SelectMany(h => h.Key.CastList).ToList();
            var amounts = new List<(double Value, double Weight)>();
            var gaps = new List<(double Value, double Weight)>();
            foreach (var fight in casts.GroupBy(c => c.Fight))
            {
                var landed = fight.SelectMany(c => c.Hits).Where(h => !h.Avoided).Select(h => h.Base).ToList();
                amounts.AddRange(landed.Select(a => (a, weight(landed.Count))));
                var t = fight.Select(c => c.PhaseSeconds).Order().ToList();
                var own = t.Zip(t.Skip(1), (a, b) => b - a).ToList();
                if (own.Count > 0 && own.Average() is > 0 and var mean) gaps.AddRange(own.Select(g => (g / mean, weight(own.Count))));
            }
            double cv = PatternReading.WeightedCoefficientOfVariation(gaps);
            return k with
            {
                Spread = Math.Round(Math.Min(PatternReading.SpreadOfCv * PatternReading.WeightedCoefficientOfVariation(amounts), PatternReading.MaxSpread), 2),
                IntervalSigma = gaps.Count >= PatternReading.MinGaps && cv > 0 ? Math.Round(Math.Min(Math.Sqrt(Math.Log(1 + cv * cv)), IncomingHitLine.MaxIntervalSigma), 2) : null,
            };
        }
        var pooled = lines.Select(k => Pool(k, _ => 1)).ToList();
        var equal = lines.Select(k => Pool(k, count => 1.0 / count)).ToList();
        // The reader's combined statistic is the equal weight a fight's.
        Assert.Equal(equal, lines);
        var median = lines.Select(k =>
        {
            var own = perFight.GetValueOrDefault(Key(k)) ?? [];
            var sigmas = own.Where(o => o.IntervalSigma != null).Select(o => o.IntervalSigma!.Value).ToList();
            var spreads = own.Where(o => o.Spread != null).Select(o => o.Spread!.Value).ToList();
            return k with
            {
                Spread = spreads.Count > 0 ? Math.Round(PatternGroup.Median(spreads), 2) : k.Spread,
                IntervalSigma = sigmas.Count > 0 ? Math.Round(PatternGroup.Median(sigmas), 2) : k.IntervalSigma,
            };
        }).ToList();
        return [("pooled", pooled), ("median", median), ("equal", equal)];
    }

    // One candidate's training fights of a healer: the gated test's settings with the candidate's lines.
    private static string Training(string hero, string profileName, IReadOnlyList<IncomingHitKind> kinds)
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "profiles", hero, $"{profileName}.simc");
        if (!File.Exists(path)) return "no profile";
        var profile = SimcProfile.Load(path);
        string actions = DefaultActionLists.Read(hero, DefaultActionLists.DefaultName)!;
        var settings = new SimSettings(500, 300, DegreeOfParallelism: 4, IncomingDamage: true, Deaths: true);
        var options = settings.FightFor(profile with { ActionList = actions }) with { Pattern = DamagePattern.Default with { Hits = kinds } };
        var withDeath = new ConcurrentDictionary<object, byte>();
        var sim = new MonteCarloSimulator(() =>
        {
            var h = HeroImporter.Import(profile.Build);
            h.FightBegun += ctx =>
            {
                var fight = new object();
                ctx.Schedule(SimTime.Zero, c =>
                {
                    foreach (var member in c.Party) member.Died += (_, _) => withDeath.TryAdd(fight, 0);
                }, "Party deaths");
            };
            return h;
        }, AplParser.ParseScript(actions));
        var result = sim.Run(SimTime.FromSeconds(300), 500, 1, 1, 4, fight: options);
        double share = 1.0 - withDeath.Count / (double)result.Iterations;
        return $"no death in {share:P1}, deaths a fight {(result.Deaths?.Deaths ?? 0) + (result.PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0):F2}";
    }

    /// <summary>A file's party, its boss and trash windows in seconds from its start, its damage scale and its counted hits.</summary>
    private sealed record Fight(IReadOnlyList<FightPartyMember> Party, int? Tank, List<(double Start, double End)> Boss, List<(double Start, double End)> Trash,
        List<(double Start, double End)> Combat, double Damage, double Start)
    {
        public static Fight Read(byte[] raw)
        {
            var party = FightParty.Read(raw).Members;
            var (boss, combat, _) = PatternReader.PhaseWindows(raw);
            using var summary = WholeFight.ToDungeonFight(raw);
            int level = Int(new RawFightValue(summary.RootElement)["fight"]["difficultyLevel"]) ?? 0;
            var head = RawFightHead.Read(raw);
            return new Fight(party, party.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank)?.ActorId, [.. boss], Subtract(combat, boss), [.. combat],
                DifficultyScaling.WithDifficulty(level)!.Damage, Num(head["fight"]["startTime"]));
        }

        /// <summary>Each member's counted hits in base amounts (the hit's amount over the damage scale), seconds from the start.</summary>
        public Dictionary<int, List<MemberHit>> LogSeries(byte[] raw)
        {
            var series = Party.ToDictionary(m => m.ActorId, _ => new List<MemberHit>());
            foreach (var h in PatternReader.Hits(raw))
                if (series.TryGetValue(h.Target, out var list)) list.Add(new MemberHit(h.Time - Start / 1000, h.Counted / Damage));
            return series;
        }

        /// <summary>One run of <paramref name="kinds"/> on the file's windows: each member's hits in base amounts.</summary>
        public Dictionary<int, List<MemberHit>> Generate(IReadOnlyList<IncomingHitKind> kinds, Random rng)
        {
            var series = Party.ToDictionary(m => m.ActorId, _ => new List<MemberHit>());
            foreach (var kind in kinds)
            {
                var windows = kind.Phase == IncomingHitPhase.Boss ? Boss : Trash;
                double total = windows.Sum(w => w.End - w.Start);
                double Gap()
                {
                    if (kind.IntervalSigma is { } sigma && sigma > 0)
                    {
                        double z = Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
                        return kind.Interval * Math.Exp(sigma * z - sigma * sigma / 2);
                    }
                    double s = kind.IntervalSpread ?? DamagePattern.DefaultSpread;
                    return kind.Interval * (1 + s * (rng.NextDouble() - 0.5));
                }
                double Amount() => kind.Amount * (1 + (kind.Spread ?? DamagePattern.DefaultSpread) * (rng.NextDouble() - 0.5));
                var dots = new Dictionary<int, (double Next, double End)>();
                void Flush(int member, double upTo)
                {
                    if (!dots.TryGetValue(member, out var d)) return;
                    while (d.Next <= upTo && d.Next <= d.End + 1e-3)
                    {
                        series[member].Add(new MemberHit(d.Next, Amount()));
                        d.Next += kind.Period;
                    }
                    dots[member] = d;
                }
                for (double a = kind.First ?? Gap(); a < total; a += Gap())
                {
                    double t = Map(windows, a);
                    for (int b = 0; b < kind.Burst; b++)
                    {
                        foreach (int member in Pick(kind, rng))
                        {
                            double at = t + b * kind.BurstGap;
                            if (!kind.Periodic)
                            {
                                series[member].Add(new MemberHit(at, Amount()));
                                continue;
                            }
                            Flush(member, at);
                            if (dots.TryGetValue(member, out var d) && d.Next <= d.End + 1e-3) dots[member] = (d.Next, at + kind.Duration);
                            else dots[member] = (at + kind.Period, at + kind.Duration);
                        }
                    }
                }
                foreach (int member in dots.Keys.ToList()) Flush(member, double.MaxValue);
            }
            return series;
        }

        private List<int> Pick(IncomingHitKind kind, Random rng)
        {
            switch (kind.Target)
            {
                case IncomingHitTarget.Tank: return Tank is { } t ? [t] : [];
                case IncomingHitTarget.All: return [.. Party.Select(m => m.ActorId)];
                default:
                    var pool = Party.Select(m => m.ActorId).Where(id => kind.Target != IncomingHitTarget.NotTank || id != Tank).ToList();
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
    }

    private static double Map(List<(double Start, double End)> windows, double active)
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

    // A member's sum in each window of `width` seconds inside one of `windows`, a window starting each second.
    private static IEnumerable<double> Sums(List<MemberHit> hits, List<(double Start, double End)> windows, int width)
    {
        var sorted = hits.OrderBy(h => h.At).ToList();
        foreach (var (wStart, wEnd) in windows)
        {
            int lo = sorted.FindIndex(h => h.At >= wStart);
            if (lo < 0) lo = sorted.Count;
            int hi = lo;
            double sum = 0;
            for (double start = wStart; start + width <= wEnd; start += 1)
            {
                while (hi < sorted.Count && sorted[hi].At < start + width) sum += sorted[hi++].Amount;
                while (lo < hi && sorted[lo].At < start) sum -= sorted[lo++].Amount;
                yield return sum;
            }
        }
    }

    private static void Add<TKey>(Dictionary<TKey, List<double>> into, TKey key, double value) where TKey : notnull
    {
        if (!into.TryGetValue(key, out var list)) into[key] = list = [];
        list.Add(value);
    }

    private static double Percentile(IEnumerable<double> values, double q)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Count - 1, q * sorted.Count)];
    }

    private static double Median(List<double> values) => PatternGroup.Median(values);

    private static string Quartiles(List<double> values)
    {
        if (values.Count == 0) return "n/a";
        var s = values.Order().ToList();
        return $"{PatternGroup.Median(s):F3} [{s[s.Count / 4]:F3}, {s[3 * s.Count / 4]:F3}] n={s.Count}";
    }
}
