using System.Text;
using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using FellowshipSim.Logs;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

public class PatternFidelityTests(ITestOutputHelper output)
{
    internal sealed record Levels(double Level1, double Level2, double Level3, double Level4, double Deaths, double Spike)
    {
        public double[] Spikes { get; init; } = [];
    }

    internal readonly record struct SpikeWindow(int Seconds, double Quantile);

    internal readonly record struct SpikeRole(Role Role, bool IsHero, string Name);

    private readonly record struct RowGroupKey(string Simulated, Role Role, bool IsHero);

    private readonly record struct ClassLevels(string Hero, double[] Log, double[] Sim);

    private readonly record struct CombatantInfoSpan(int Start, int Length);

    private readonly record struct RecordedFight(SimulationContext Context, List<SimMember> Members);

    internal static readonly SpikeWindow[] SpikeNames = [new(5, 0.95), new(5, 0.99), new(2, 0.95), new(2, 0.99)];

    internal sealed record Row(string Fight, string Simulated, string Hero, Role Role, bool IsHero, Levels Log, Levels Sim);

    private static readonly List<ClassLevels> Classes = [];

    [Fact]
    public void Each_Tank_And_Healer_Slice_Of_The_Patch_Beside_Its_Log()
    {
        if (Environment.GetEnvironmentVariable("PATTERN_FIDELITY") != "1")
        {
            output.WriteLine("Set PATTERN_FIDELITY=1, with the fights in data/fights.");
            return;
        }
        var fights = int.TryParse(Environment.GetEnvironmentVariable("PATTERN_FIDELITY_FIGHTS"), out var parsed) ? parsed : 50;
        var label = Environment.GetEnvironmentVariable("PATTERN_FIDELITY_LABEL") ?? "run";
        var only = Environment.GetEnvironmentVariable("PATTERN_FIDELITY_HERO");
        var rows = new List<Row>();
        var text = new StringBuilder();
        foreach (var (path, player, hero) in Slices())
        {
            if (only != null && !hero.Equals(only, StringComparison.OrdinalIgnoreCase)) continue;
            var raw = File.ReadAllBytes(path);
            var fight = Path.GetFileName(path)[..^".raw.json".Length];
            var found = Compare(raw, fight, player, hero, fights);
            rows.AddRange(found);
            foreach (var row in found) text.AppendLine(Format(row));
            output.WriteLine($"{fight} p{player} {hero}: {found.Count} members");
        }
        text.AppendLine();
        text.Append(Table(rows));
        text.Append(SpikeTable(rows));
        text.AppendLine("tank heroes by class (auto attack, physical, magic): level 1 a second and level 2 over level 1, sim / log, over the slices");
        foreach (var byHero in Classes.GroupBy(c => c.Hero))
        {
            var logTotals = new double[6];
            var simTotals = new double[6];
            foreach (var (_, logClassLevels, simClassLevels) in byHero) for (var i = 0; i < 6; i++) { logTotals[i] += logClassLevels[i]; simTotals[i] += simClassLevels[i]; }
            text.AppendLine($"{byHero.Key,-8} " + string.Join("  ", Enumerable.Range(0, 3).Select(c =>
                $"{(DamageTakenClass)c}: L1 {simTotals[c] / byHero.Count():F0}/{logTotals[c] / byHero.Count():F0}, L2/L1 {(simTotals[c] > 0 ? simTotals[3 + c] / simTotals[c] : 0):F3}/{(logTotals[c] > 0 ? logTotals[3 + c] / logTotals[c] : 0):F3}")));
        }
        output.WriteLine(text.ToString());
        var dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "pattern-spikes");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"fidelity-levels-{label}.txt"), text.ToString());
        if (only != null) return;
        double Pooled(Func<Row, bool> which, Func<Levels, double> level) =>
            Median([.. rows.Where(which).Select(r => Ratio(level(r.Sim), level(r.Log))).Where(double.IsFinite).Order()]);
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            foreach (var isHero in new[] { false, true })
            {
                bool Which(Row row) => row.Role == role && row.IsHero == isHero;
                if (!rows.Any(Which)) continue;
                var firstLevel = Pooled(Which, l => l.Level1);
                output.WriteLine($"{role} {(isHero ? "hero" : "member")}: level 1 {firstLevel:F3}, level 2 {Pooled(Which, l => l.Level2):F3}, level 3 {Pooled(Which, l => l.Level3):F3}, "
                    + $"p95 of 5 s {SpikeRatio(rows, role, isHero, 0):F3}");
                Assert.InRange(firstLevel, 0.95, 1.05);
                if (isHero) continue;
                Assert.InRange(Pooled(Which, l => l.Level2), 0.90, 1.10);
                Assert.InRange(Pooled(Which, l => l.Level3), 0.85, 1.15);
                Assert.InRange(SpikeRatio(rows, role, isHero, 0), 0.80, 1.20);
            }
        }
    }

    internal static IEnumerable<FightSlice> Slices()
    {
        foreach (var path in WholeFightFiles.All())
        {
            var raw = File.ReadAllBytes(path);
            using var summary = WholeFight.ToDungeonFight(raw);
            var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summary.RootElement.GetProperty("report_start_time").GetDouble()).UtcDateTime;
            if (!GamePatch.Current.Covers(start, null) || WholeFightFiles.DifficultyOf(summary) == null) continue;
            var slices = WholeFightFiles.SlicesOf(path).Select(Path.GetFileName).ToHashSet();
            var stem = Path.GetFileName(path)[..^".raw.json".Length];
            foreach (var member in FightParty.Read(raw).Members)
            {
                if (!member.HasCombatantInfo || GameHeroData.ByName(member.Hero)?.Role is not (Role.Tank or Role.Healer)) continue;
                if (slices.Contains($"{stem}_p{member.ActorId}.raw.json")) yield return new FightSlice(path, member.ActorId, member.Hero);
            }
        }
    }

    private static string Format(Row row) =>
        $"{row.Fight,-26} {row.Simulated,-8} {row.Role,-6} {row.Hero,-8}{(row.IsHero ? "*" : " ")} "
        + $"L1 {row.Sim.Level1,8:F0}/{row.Log.Level1,8:F0} ({Ratio(row.Sim.Level1, row.Log.Level1):F3})  L2 {row.Sim.Level2,7:F0}/{row.Log.Level2,7:F0} ({Ratio(row.Sim.Level2, row.Log.Level2):F3})  "
        + $"L3 {row.Sim.Level3,7:F0}/{row.Log.Level3,7:F0} ({Ratio(row.Sim.Level3, row.Log.Level3):F3})  L4 {row.Sim.Level4,7:F0}/{row.Log.Level4,7:F0} ({Ratio(row.Sim.Level4, row.Log.Level4):F3})  "
        + $"deaths {row.Sim.Deaths:F2}/{row.Log.Deaths:F0}  spike {row.Sim.Spike:F3}/{row.Log.Spike:F3} ({Ratio(row.Sim.Spike, row.Log.Spike):F3})";

    private static double Ratio(double sim, double log) => log > 0 ? sim / log : double.NaN;

    internal static string Table(IReadOnlyList<Row> rows)
    {
        var text = new StringBuilder("simulated hero, member role: median [min, max] of sim over log, slices\n");
        foreach (var rowGroup in rows.GroupBy(r => new RowGroupKey(r.Simulated, r.Role, r.IsHero)).OrderBy(g => g.Key.Simulated).ThenBy(g => g.Key.Role))
        {
            string Cell(Func<Levels, double> level)
            {
                var ratios = rowGroup.Select(r => Ratio(level(r.Sim), level(r.Log))).Where(double.IsFinite).Order().ToList();
                return ratios.Count == 0 ? "n/a" : $"{Median(ratios):F3} [{ratios[0]:F3}, {ratios[^1]:F3}]";
            }
            text.AppendLine($"{rowGroup.Key.Simulated,-8} {rowGroup.Key.Role,-6}{(rowGroup.Key.IsHero ? " (hero)" : "       ")} n={rowGroup.Count(),-3} L1 {Cell(l => l.Level1)}  L2 {Cell(l => l.Level2)}  "
                + $"L3 {Cell(l => l.Level3)}  L4 {Cell(l => l.Level4)}  spike {Cell(l => l.Spike)}  deaths sim {rowGroup.Average(r => r.Sim.Deaths):F2} log {rowGroup.Average(r => r.Log.Deaths):F2}");
        }
        return text.ToString();
    }

    internal static readonly SpikeRole[] SpikeRoles =
        [new(Role.Tank, false, "tank member"), new(Role.Healer, false, "healer member"), new(Role.Dps, false, "DPS member"), new(Role.Tank, true, "tank hero"), new(Role.Healer, true, "healer hero")];

    internal static double SpikeRatio(IReadOnlyList<Row> rows, Role role, bool isHero, int spike) =>
        rows.Where(r => r.Role == role && r.IsHero == isHero).Select(r => Ratio(r.Sim.Spikes[spike], r.Log.Spikes[spike]))
            .Where(double.IsFinite).Order().ToList() is { Count: > 0 } ratios ? Median(ratios) : double.NaN;

    internal static string SpikeTable(IReadOnlyList<Row> rows)
    {
        var text = new StringBuilder("spike at level 2 over max health, sim over log: median [min, max] over the role's members\n");
        foreach (var (role, isHero, name) in SpikeRoles)
        {
            var of = rows.Where(r => r.Role == role && r.IsHero == isHero).ToList();
            if (of.Count == 0) continue;
            text.Append($"{name,-14} n={of.Count,-3}");
            for (var i = 0; i < SpikeNames.Length; i++)
            {
                var ratios = of.Select(r => Ratio(r.Sim.Spikes[i], r.Log.Spikes[i])).Where(double.IsFinite).Order().ToList();
                text.Append($"  p{SpikeNames[i].Quantile * 100:F0} {SpikeNames[i].Seconds} s {Median(ratios):F3} [{ratios[0]:F3}, {ratios[^1]:F3}]");
            }
            text.AppendLine();
        }
        return text.ToString();
    }

    internal static double Median(IReadOnlyList<double> sorted) =>
        sorted.Count % 2 == 1 ? sorted[sorted.Count / 2] : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2;

    internal static List<Row> Compare(byte[] raw, string fight, int player, string hero, int fights)
    {
        var (members, seconds) = PartyLevels.Read(raw, player);
        var party = FightParty.Read(raw);
        var sim = Sim(raw, player, fights);
        var rows = new List<Row>();
        foreach (var member in members)
        {
            var log = new Levels(member.Unmitigated / seconds, member.BeforeAbsorbs / seconds, member.Answered / seconds, member.HealthLost / seconds, member.Deaths,
                Percentile(Windows(member.Hits, seconds, member.MaxHealth), 0.95))
            {
                Spikes = [.. SpikeNames.Select(s => Percentile(Windows(member.Hits, seconds, member.MaxHealth, s.Seconds), s.Quantile))],
            };
            var name = party.Members.Single(p => p.ActorId == member.ActorId).Name;
            var simmed = sim.Members.Where(s => s.IsHero ? member.Simulated : !member.Simulated && s.ActorName == name).ToList();
            if (simmed.Count == 0) continue;
            var simSeconds = simmed.Sum(s => s.Seconds);
            var secondLevel = simmed.Sum(s => s.Level2) / simSeconds;
            var thirdLevel = member.Simulated && member.Role == Role.Tank ? secondLevel - (sim.External ?? 0) : simmed.Sum(s => s.Level3) / simSeconds;
            var simLevels = new Levels(simmed.Sum(s => s.Level1) / simSeconds, secondLevel, thirdLevel, simmed.Sum(s => s.Level4) / simSeconds, simmed.Average(s => s.Falls),
                Percentile(simmed.SelectMany(s => Windows(s.Hits, s.Seconds, s.MaxHealth)), 0.95))
            {
                Spikes = [.. SpikeNames.Select(w => Percentile(simmed.SelectMany(s => Windows(s.Hits, s.Seconds, s.MaxHealth, w.Seconds)), w.Quantile))],
            };
            rows.Add(new Row(fight, hero, member.Hero, member.Role, member.Simulated, log, simLevels));
            if (member.Simulated && member.Role == Role.Tank)
            {
                var simClassTotals = new double[6];
                foreach (var simMember in simmed) for (var i = 0; i < 6; i++) simClassTotals[i] += simMember.ByClass[i] / simSeconds;
                Classes.Add(new ClassLevels(hero, [.. member.UnmitigatedByClass.Select(v => v / seconds), .. member.BeforeAbsorbsByClass.Select(v => v / seconds)], simClassTotals));
            }
        }
        return rows;
    }

    private static IEnumerable<double> Windows(List<TimedHit> hits, double seconds, double maxHealth, int width = 5)
    {
        var sorted = hits.OrderBy(h => h.At).ToList();
        var low = 0;
        var high = 0;
        var sum = 0.0;
        for (var start = 0.0; start + width <= seconds; start += 1)
        {
            while (high < sorted.Count && sorted[high].At < start + width) sum += sorted[high++].Amount;
            while (low < high && sorted[low].At < start) sum -= sorted[low++].Amount;
            yield return sum / maxHealth;
        }
    }

    private static double Percentile(IEnumerable<double> values, double quantile)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Count - 1, quantile * sorted.Count)];
    }

    internal sealed class SimMember(bool isHero, string actorName, double maxHealth)
    {
        public bool IsHero { get; } = isHero;
        public string ActorName { get; } = actorName;
        public double MaxHealth { get; } = maxHealth;
        public double Level1, Level2, Level3, Level4, Seconds;
        public int Falls;
        public bool AtOne;
        public List<TimedHit> Hits { get; } = [];

        public double[] ByClass { get; } = new double[6];
    }

    internal sealed record SimRun(List<SimMember> Members, double? External);

    private static JsonObject CombatantInfo(byte[] raw, int player)
    {
        var head = RawFightHead.Read(raw);
        CombatantInfoSpan? at = null;
        RawEvents.ForEach(raw, head.EventsStart, (in RawEvent e) =>
        {
            if (at == null && e.Type == RawEventType.CombatantInfo && e.SourceId == player) at = new CombatantInfoSpan(e.Start, e.Length);
        });
        var (start, length) = at ?? throw new ArgumentException($"player {player} has no combatantinfo");
        return JsonNode.Parse(raw.AsSpan(start, length))!.AsObject();
    }

    internal static SimRun Sim(byte[] raw, int player, int fights)
    {
        var self = FightParty.Read(raw).Members.Single(m => m.ActorId == player);
        var info = CombatantInfo(raw, player);
        var build = CharacterReader.FromCombatantInfo(info, self.Name, self.Hero);
        using var document = WholeFight.ToDungeonFight(raw);
        var dungeon = DungeonReader.FromFight(document.RootElement);
        var importedHero = HeroImporter.Import(build);
        var options = new FightOptions(Dungeon: dungeon)
        {
            IncomingDamage = true,
            Deaths = false,
            Party = [.. PartyReader.FromFight(raw, player)
                .Select(l => Environment.GetEnvironmentVariable("PATTERN_FIDELITY_TERMS") == "default" ? l with { DamageTaken = null, Sustain = null } : l)
                .Select(l => l.Resolve(importedHero.Stats.TotalStamina, importedHero.Stats.Armor))],
            Pattern = DamagePattern.Default with { Hits = PatternReader.FromFight(raw, player) },
            Composition = PatternReader.CompositionOf(FightParty.Read(raw)),
        };
        var recorded = new List<RecordedFight>();
        var monteCarlo = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.FightBegun += ctx =>
            {
                var members = new List<SimMember>();
                lock (recorded) recorded.Add(new RecordedFight(ctx, members));
                ctx.ScheduleAt(SimTime.Zero, c =>
                {
                    foreach (var member in c.Party)
                    {
                        var into = new SimMember(member.IsHero, member.Spec.Name, member.Health.Max);
                        if (!member.TakesDamage) continue;
                        members.Add(into);
                        member.DamageTaken += (m, taken, hit, cc) =>
                        {
                            var avoided = taken.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry;
                            var rawAmount = avoided ? hit.Amount : taken.Unmitigated;
                            into.Level1 += rawAmount;
                            var after = taken.Amount + taken.Absorbed;
                            var before = after / m.Sustain;
                            var damageClass = (int)DamageTakenShares.ClassOf(hit.School, hit.Flags);
                            into.ByClass[damageClass] += rawAmount;
                            into.ByClass[3 + damageClass] += before;
                            into.Level2 += before;
                            into.Level3 += after;
                            into.Level4 += taken.Amount;
                            if (before > 0) into.Hits.Add(new TimedHit(cc.CurrentTime.TotalSeconds, before));
                            if (m.Health.Current <= 1 && !into.AtOne) { into.Falls++; into.AtOne = true; }
                            else if (m.Health.Current > 1) into.AtOne = false;
                        };
                    }
                }, "Record");
            };
            return hero;
        }, AplParser.ParseScript(DefaultActionLists.Read(self.Hero, DefaultActionLists.Names(self.Hero)[0])!));
        var result = monteCarlo.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), fights, degreeOfParallelism: 4, fight: options, seeds: FightSeeds.Of(1));
        foreach (var (ctx, members) in recorded) foreach (var simMember in members) simMember.Seconds = ctx.CurrentTime.TotalSeconds;
        return new SimRun([.. recorded.SelectMany(r => r.Members)], result.MeanExternalHealingRequired);
    }
}
