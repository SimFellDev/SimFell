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

public class DefaultListFitTests(ITestOutputHelper output)
{
    private sealed record MemberHit(double At, double Amount);

    internal readonly record struct SpikeWindow(string Name, int Seconds, double Quantile);

    private readonly record struct SpikeKey(Role Role, IncomingHitPhase Phase, int Spike);

    private readonly record struct CandidateSpikeKey(string Candidate, Role Role, IncomingHitPhase Phase, int Spike);

    internal readonly record struct PatchFile(string Path, byte[] Raw);

    private readonly record struct Candidate(string Name, IReadOnlyList<IncomingHitKind> Kinds);

    private readonly record struct TrainingProfile(string Hero, string Profile);

    internal static readonly SpikeWindow[] Spikes = [new("p95 5 s", 5, 0.95), new("p99 5 s", 5, 0.99), new("p95 2 s", 2, 0.95)];

    private static readonly Role[] Roles = [Role.Tank, Role.Healer, Role.Dps];

    private static readonly IncomingHitPhase[] Phases = [IncomingHitPhase.Boss, IncomingHitPhase.Trash, IncomingHitPhase.Any];

    [Fact]
    public void The_Default_Lists_Spike_Against_Each_File_Of_The_Patch_By_Candidate()
    {
        if (Environment.GetEnvironmentVariable("PATTERN_DEFAULT_FIT") != "1")
        {
            output.WriteLine("Set PATTERN_DEFAULT_FIT=1, with the fights in data/fights.");
            return;
        }
        var runs = int.TryParse(Environment.GetEnvironmentVariable("PATTERN_DEFAULT_FIT_RUNS"), out var configured) ? configured : 40;
        var files = PatchFiles();
        var candidates = Candidates(files);
        var text = new StringBuilder();
        text.AppendLine($"{files.Count} whole-fight files of {GamePatch.Current.Name}, {runs} runs a file and candidate.");
        text.AppendLine();
        text.AppendLine("Each candidate's lines (spread / interval_sigma):");
        foreach (var (name, kinds) in candidates)
            text.AppendLine($"  {name,-7} " + string.Join("; ", kinds.Select(k => $"{k.Phase} {k.Name} {k.Target} {k.Spread}/{k.IntervalSigma}")));
        text.AppendLine();

        var logs = new Dictionary<SpikeKey, List<double>>();
        var ratios = new Dictionary<CandidateSpikeKey, List<double>>();
        foreach (var (path, raw) in files)
        {
            var fight = Fight.Read(raw);
            var log = fight.LogSeries(raw);
            var rng = new Random(Path.GetFileName(path).GetHashCode(StringComparison.Ordinal) & 0x7FFFFFFF);
            var simmed = candidates.ToDictionary(c => c.Name, c => Enumerable.Range(0, runs).Select(_ => fight.Generate(c.Kinds, rng)).ToList());
            foreach (var member in fight.Party)
            {
                var role = GameHeroData.ByName(member.Hero)?.Role ?? Role.Dps;
                foreach (var phase in Phases)
                {
                    var windows = phase switch { IncomingHitPhase.Boss => fight.Boss, IncomingHitPhase.Trash => fight.Trash, _ => fight.Combat };
                    for (var s = 0; s < Spikes.Length; s++)
                    {
                        var (_, width, quantile) = Spikes[s];
                        var logSpike = Percentile(Sums(log.GetValueOrDefault(member.ActorId) ?? [], windows, width), quantile) * fight.Damage / member.MaxHealth;
                        if (!(logSpike > 0)) continue;
                        Add(logs, new SpikeKey(role, phase, s), logSpike);
                        foreach (var (name, runsOf) in simmed)
                        {
                            var sim = Percentile(runsOf.SelectMany(r => Sums(r.GetValueOrDefault(member.ActorId) ?? [], windows, width)), quantile) * fight.Damage / member.MaxHealth;
                            Add(ratios, new CandidateSpikeKey(name, role, phase, s), sim / logSpike);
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
                    $"{Spikes[s].Name} {Quartiles(logs.GetValueOrDefault(new SpikeKey(role, phase, s)) ?? [])}")));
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
                        $"{Spikes[s].Name} {Quartiles(ratios.GetValueOrDefault(new CandidateSpikeKey(name, role, phase, s)) ?? [])}")));
                    if (phase != IncomingHitPhase.Any && ratios.GetValueOrDefault(new CandidateSpikeKey(name, role, phase, 0)) is { Count: > 0 } ratioList) Add(score, name, Median(ratioList));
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
                foreach (var (hero, profile) in new TrainingProfile[] { new("Aeona", "levinhuk_chrono_trigger"), new("Sylvie", "onetoomany_unyielding_bloom"), new("Vigour", "uugg_lights_reverence") })
                    text.AppendLine($"  {name,-7} {hero,-7} {Training(hero, profile, kinds)}");
        }
        output.WriteLine(text.ToString());
        var dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "pattern-spikes");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"default-list-fit-{Environment.GetEnvironmentVariable("PATTERN_DEFAULT_FIT_LABEL") ?? "run"}.txt"), text.ToString());

        if (files.Count != 41) return;
        Assert.Equal(DamagePatternDefaults.Hits, candidates.Single(c => c.Name == "equal").Kinds);
        foreach (var role in Roles) Assert.InRange(Median(ratios[new CandidateSpikeKey("equal", role, IncomingHitPhase.Any, 0)]), 0.80, 1.20);
    }

    internal static List<PatchFile> PatchFiles()
    {
        var files = new List<PatchFile>();
        foreach (var path in WholeFightFiles.All())
        {
            var raw = File.ReadAllBytes(path);
            using var summary = WholeFight.ToDungeonFight(raw);
            var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summary.RootElement.GetProperty("report_start_time").GetDouble()).UtcDateTime;
            if (GamePatch.Current.Covers(start, null) && WholeFightFiles.DifficultyOf(summary) != null) files.Add(new PatchFile(path, raw));
        }
        return files;
    }

    private static List<Candidate> Candidates(List<PatchFile> files)
    {
        var readings = files.Select(f => PatternReader.Read(f.Raw, fight: Path.GetFileName(f.Path))).ToList();
        var all = PatternReading.Combine(readings);
        var lines = all.Kinds();
        string Key(IncomingHitKind kind) => $"{kind.Phase} {kind.Name} {kind.Target} {kind.Count}";
        var perFight = readings.SelectMany(r => r.Kinds()).GroupBy(Key).ToDictionary(g => g.Key, g => g.ToList());
        var hosts = all.Hosts();
        IncomingHitKind Pool(IncomingHitKind kind, Func<int, double> weight)
        {
            var host = all.Folded().Keys.Single(g => g.Name == kind.Name && g.Target == kind.Target && g.Phase == kind.Phase
                && (kind.Target is IncomingHitTarget.Tank or IncomingHitTarget.All || g.Count == kind.Count));
            var casts = hosts.Where(h => h.Value == host).SelectMany(h => h.Key.CastList).ToList();
            var amounts = new List<WeightedValue>();
            var gaps = new List<WeightedValue>();
            foreach (var fight in casts.GroupBy(c => c.Fight))
            {
                var landed = fight.SelectMany(c => c.Hits).Where(h => !h.Avoided).Select(h => h.Base).ToList();
                amounts.AddRange(landed.Select(a => new WeightedValue(a, weight(landed.Count))));
                var times = fight.Select(c => c.PhaseSeconds).Order().ToList();
                var own = times.Zip(times.Skip(1), (a, b) => b - a).ToList();
                if (own.Count > 0 && own.Average() is > 0 and var mean) gaps.AddRange(own.Select(g => new WeightedValue(g / mean, weight(own.Count))));
            }
            var coefficientOfVariation = PatternReading.WeightedCoefficientOfVariation(gaps);
            return kind with
            {
                Spread = Math.Round(Math.Min(PatternReading.SpreadOfCv * PatternReading.WeightedCoefficientOfVariation(amounts), PatternReading.MaxSpread), 2),
                IntervalSigma = gaps.Count >= PatternReading.MinGaps && coefficientOfVariation > 0 ? Math.Round(Math.Min(Math.Sqrt(Math.Log(1 + coefficientOfVariation * coefficientOfVariation)), IncomingHitLine.MaxIntervalSigma), 2) : null,
            };
        }
        var pooled = lines.Select(k => Pool(k, _ => 1)).ToList();
        var equal = lines.Select(k => Pool(k, count => 1.0 / count)).ToList();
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
        return [new("pooled", pooled), new("median", median), new("equal", equal)];
    }

    private static string Training(string hero, string profileName, IReadOnlyList<IncomingHitKind> kinds)
    {
        var path = Path.Combine(TestPaths.RepositoryRoot, "data", "profiles", hero, $"{profileName}.simc");
        if (!File.Exists(path)) return "no profile";
        var profile = SimcProfile.Load(path);
        var actions = DefaultActionLists.Read(hero, DefaultActionLists.DefaultName)!;
        var settings = new SimSettings(500, 300, DegreeOfParallelism: 4, IncomingDamage: true, Deaths: true);
        var options = settings.FightFor(profile with { ActionList = actions }) with { Pattern = DamagePattern.Default with { Hits = kinds } };
        var withDeath = new ConcurrentDictionary<object, byte>();
        var sim = new MonteCarloSimulator(() =>
        {
            var trainingHero = HeroImporter.Import(profile.Build);
            trainingHero.FightBegun += ctx =>
            {
                var fight = new object();
                ctx.Schedule(SimTime.Zero, c =>
                {
                    foreach (var member in c.Party) member.Died += (_, _) => withDeath.TryAdd(fight, 0);
                }, "Party deaths");
            };
            return trainingHero;
        }, AplParser.ParseScript(actions));
        var result = sim.Run(SimTime.FromSeconds(300), 500, 1, 1, 4, fight: options);
        var share = 1.0 - withDeath.Count / (double)result.Iterations;
        return $"no death in {share:P1}, deaths a fight {(result.Deaths?.Deaths ?? 0) + (result.PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0):F2}";
    }

    private sealed record Fight(IReadOnlyList<FightPartyMember> Party, int? Tank, List<TimeWindow> Boss, List<TimeWindow> Trash,
        List<TimeWindow> Combat, double Damage, double Start)
    {
        private readonly record struct DotTiming(double Next, double End);

        public static Fight Read(byte[] raw)
        {
            var party = FightParty.Read(raw).Members;
            var (boss, combat, _) = PatternReader.PhaseWindows(raw);
            using var summary = WholeFight.ToDungeonFight(raw);
            var head = RawFightHead.Read(raw);
            return new Fight(party, party.FirstOrDefault(m => GameHeroData.ByName(m.Hero)?.Role == Role.Tank)?.ActorId, [.. boss], Subtract(combat, boss), [.. combat],
                WholeFightFiles.DifficultyOf(summary)!.Damage, Num(head["fight"]["startTime"]));
        }

        public Dictionary<int, List<MemberHit>> LogSeries(byte[] raw)
        {
            var series = Party.ToDictionary(m => m.ActorId, _ => new List<MemberHit>());
            foreach (var hit in PatternReader.Hits(raw))
                if (series.TryGetValue(hit.Target, out var list)) list.Add(new MemberHit(hit.Time - Start / 1000, hit.Counted / Damage));
            return series;
        }

        public Dictionary<int, List<MemberHit>> Generate(IReadOnlyList<IncomingHitKind> kinds, Random rng)
        {
            var series = Party.ToDictionary(m => m.ActorId, _ => new List<MemberHit>());
            foreach (var kind in kinds)
            {
                var windows = kind.Phase == IncomingHitPhase.Boss ? Boss : Trash;
                var total = windows.Sum(w => w.End - w.Start);
                double Gap()
                {
                    if (kind.IntervalSigma is { } sigma && sigma > 0)
                    {
                        var standardNormal = Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
                        return kind.Interval * Math.Exp(sigma * standardNormal - sigma * sigma / 2);
                    }
                    var spread = kind.IntervalSpread ?? DamagePattern.DefaultSpread;
                    return kind.Interval * (1 + spread * (rng.NextDouble() - 0.5));
                }
                double Amount() => kind.Amount * (1 + (kind.Spread ?? DamagePattern.DefaultSpread) * (rng.NextDouble() - 0.5));
                var dots = new Dictionary<int, DotTiming>();
                void Flush(int member, double upTo)
                {
                    if (!dots.TryGetValue(member, out var dot)) return;
                    while (dot.Next <= upTo && dot.Next <= dot.End + 1e-3)
                    {
                        series[member].Add(new MemberHit(dot.Next, Amount()));
                        dot = dot with { Next = dot.Next + kind.Period };
                    }
                    dots[member] = dot;
                }
                for (var a = kind.First ?? Gap(); a < total; a += Gap())
                {
                    var burstStart = Map(windows, a);
                    for (var b = 0; b < kind.Burst; b++)
                    {
                        foreach (var member in Pick(kind, rng))
                        {
                            var at = burstStart + b * kind.BurstGap;
                            if (!kind.Periodic)
                            {
                                series[member].Add(new MemberHit(at, Amount()));
                                continue;
                            }
                            Flush(member, at);
                            if (dots.TryGetValue(member, out var dot) && dot.Next <= dot.End + 1e-3) dots[member] = new DotTiming(dot.Next, at + kind.Duration);
                            else dots[member] = new DotTiming(at + kind.Period, at + kind.Duration);
                        }
                    }
                }
                foreach (var member in dots.Keys.ToList()) Flush(member, double.MaxValue);
            }
            return series;
        }

        private List<int> Pick(IncomingHitKind kind, Random rng)
        {
            switch (kind.Target)
            {
                case IncomingHitTarget.Tank: return Tank is { } tank ? [tank] : [];
                case IncomingHitTarget.All: return [.. Party.Select(m => m.ActorId)];
                default:
                    var pool = Party.Select(m => m.ActorId).Where(id => kind.Target != IncomingHitTarget.NotTank || id != Tank).ToList();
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
    }

    private static double Map(List<TimeWindow> windows, double active)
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

    private static IEnumerable<double> Sums(List<MemberHit> hits, List<TimeWindow> windows, int width)
    {
        var sorted = hits.OrderBy(h => h.At).ToList();
        foreach (var (windowStart, windowEnd) in windows)
        {
            var low = sorted.FindIndex(h => h.At >= windowStart);
            if (low < 0) low = sorted.Count;
            var high = low;
            var sum = 0.0;
            for (var start = windowStart; start + width <= windowEnd; start += 1)
            {
                while (high < sorted.Count && sorted[high].At < start + width) sum += sorted[high++].Amount;
                while (low < high && sorted[low].At < start) sum -= sorted[low++].Amount;
                yield return sum;
            }
        }
    }

    private static void Add<TKey>(Dictionary<TKey, List<double>> into, TKey key, double value) where TKey : notnull
    {
        if (!into.TryGetValue(key, out var list)) into[key] = list = [];
        list.Add(value);
    }

    private static double Percentile(IEnumerable<double> values, double quantile)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Count - 1, quantile * sorted.Count)];
    }

    private static double Median(List<double> values) => PatternGroup.Median(values);

    private static string Quartiles(List<double> values)
    {
        if (values.Count == 0) return "n/a";
        var sorted = values.Order().ToList();
        return $"{PatternGroup.Median(sorted):F3} [{sorted[sorted.Count / 4]:F3}, {sorted[3 * sorted.Count / 4]:F3}] n={sorted.Count}";
    }
}
