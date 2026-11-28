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

/// <summary>
/// The fidelity of an imported pattern (<see cref="PatternReader"/>), by level, over every whole-fight file of the patch
/// with a slice of a tank or a healer player: a dungeon sim of the fight with that player (its <c>combatantinfo</c>
/// character and its hero's default action list), the log's party (<see cref="PartyReader"/>), the fight's dungeon
/// (<see cref="DungeonReader"/>), the fight's own pattern and <c>deaths=false</c>, beside the log's members
/// (<see cref="PartyLevels"/>). Each member's levels a second, sim over log:
/// <list type="number">
/// <item>Unmitigated: an avoided hit at its hit's amount in the sim, at the mean of its ability's landed hits in the log
/// (<see cref="LoggedHit.Counted"/>).</item>
/// <item>After the member's mitigation, before every absorb and heal: the sim's <see cref="DamageTaken.Amount"/> +
/// <see cref="DamageTaken.Absorbed"/> over the member's <see cref="PartyMember.Sustain"/>; the log's <c>amount</c> +
/// <c>absorbed</c>.</item>
/// <item>The damage the simulated hero's role answers: level 2 less the heals and absorbs of every source the sim has no cast
/// of. In the sim a member's level 2 × its sustain, a tank hero's level 2 less its external healing required; in the log
/// level 2 less the heals and absorbs of every player but the simulated one.</item>
/// <item>Health lost (the log's <see cref="LoggedHit.HealthLost"/>), and deaths a fight: the log's <c>death</c> events, the
/// sim's falls to 1 health (a member at 1 health falls again once it is above 1).</item>
/// </list>
/// The spike is the 95th percentile of a member's level 2 in a 5 s window starting each second, over its max health.
/// <c>PATTERN_FIDELITY=1</c> runs it; <c>PATTERN_FIDELITY_FIGHTS</c> (default 50) sets the fights a slice,
/// <c>PATTERN_FIDELITY_LABEL</c> names the text in data/research/tank-healer/pattern-spikes/.
/// </summary>
public class PatternFidelityTests(ITestOutputHelper output)
{
    /// <summary>A member's levels of one side: sums over its seconds, its deaths and its spike.</summary>
    internal sealed record Levels(double L1, double L2, double L3, double L4, double Deaths, double Spike)
    {
        /// <summary>The level 2 spikes over max health: the 95th and 99th percentiles of 5 s, then of 2 s (<see cref="SpikeNames"/>).</summary>
        public double[] Spikes { get; init; } = [];
    }

    /// <summary>The spikes of <see cref="Levels.Spikes"/>: window seconds and percentile.</summary>
    internal static readonly (int Seconds, double Quantile)[] SpikeNames = [(5, 0.95), (5, 0.99), (2, 0.95), (2, 0.99)];

    /// <summary>One member of one slice: its fight, simulated hero, member hero and role, and both sides a second.</summary>
    internal sealed record Row(string Fight, string Simulated, string Hero, Role Role, bool IsHero, Levels Log, Levels Sim);

    private static readonly List<(string Hero, double[] Log, double[] Sim)> Classes = [];

    [Fact]
    public void Each_Tank_And_Healer_Slice_Of_The_Patch_Beside_Its_Log()
    {
        if (Environment.GetEnvironmentVariable("PATTERN_FIDELITY") != "1")
        {
            output.WriteLine("Set PATTERN_FIDELITY=1, with the fights in data/fights.");
            return;
        }
        int fights = int.TryParse(Environment.GetEnvironmentVariable("PATTERN_FIDELITY_FIGHTS"), out int f) ? f : 50;
        string label = Environment.GetEnvironmentVariable("PATTERN_FIDELITY_LABEL") ?? "run";
        var only = Environment.GetEnvironmentVariable("PATTERN_FIDELITY_HERO");
        var rows = new List<Row>();
        var text = new StringBuilder();
        foreach (var (path, player, hero) in Slices())
        {
            if (only != null && !hero.Equals(only, StringComparison.OrdinalIgnoreCase)) continue;
            byte[] raw = File.ReadAllBytes(path);
            string fight = Path.GetFileName(path)[..^".raw.json".Length];
            var found = Compare(raw, fight, player, hero, fights);
            rows.AddRange(found);
            foreach (var r in found) text.AppendLine(Format(r));
            output.WriteLine($"{fight} p{player} {hero}: {found.Count} members");
        }
        text.AppendLine();
        text.Append(Table(rows));
        text.Append(SpikeTable(rows));
        text.AppendLine("tank heroes by class (auto attack, physical, magic): level 1 a second and level 2 over level 1, sim / log, over the slices");
        foreach (var g in Classes.GroupBy(c => c.Hero))
        {
            double[] l = new double[6], s = new double[6];
            foreach (var (_, lv, sv) in g) for (int i = 0; i < 6; i++) { l[i] += lv[i]; s[i] += sv[i]; }
            text.AppendLine($"{g.Key,-8} " + string.Join("  ", Enumerable.Range(0, 3).Select(c =>
                $"{(DamageTakenClass)c}: L1 {s[c] / g.Count():F0}/{l[c] / g.Count():F0}, L2/L1 {(s[c] > 0 ? s[3 + c] / s[c] : 0):F3}/{(l[c] > 0 ? l[3 + c] / l[c] : 0):F3}")));
        }
        output.WriteLine(text.ToString());
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "pattern-spikes");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"fidelity-levels-{label}.txt"), text.ToString());
        if (only != null) return;
        // The tolerances, each on the median over every slice's members of a role. Over the 41 files of 0.5.1.0 with the
        // heroes' terms (pattern-model/fidelity-levels-hero-terms.txt): level 1 0.990 (tank members), 0.968 (DPS members),
        // 0.975 (tank heroes), 0.974 (healer heroes); level 2 1.023 and 0.956, level 3 0.995 and 0.976 for the tank and
        // DPS members. A hero's own level 2 (1.113 tank heroes, 1.206 healer heroes) is the hero's formula and action list,
        // printed alone.
        double Pooled(Func<Row, bool> which, Func<Levels, double> level) =>
            Median([.. rows.Where(which).Select(r => Ratio(level(r.Sim), level(r.Log))).Where(double.IsFinite).Order()]);
        foreach (var role in new[] { Role.Tank, Role.Healer, Role.Dps })
        {
            foreach (bool isHero in new[] { false, true })
            {
                bool Which(Row r) => r.Role == role && r.IsHero == isHero;
                if (!rows.Any(Which)) continue;
                double l1 = Pooled(Which, l => l.L1);
                output.WriteLine($"{role} {(isHero ? "hero" : "member")}: level 1 {l1:F3}, level 2 {Pooled(Which, l => l.L2):F3}, level 3 {Pooled(Which, l => l.L3):F3}, "
                    + $"p95 of 5 s {SpikeRatio(rows, role, isHero, 0):F3}");
                Assert.InRange(l1, 0.95, 1.05);
                if (isHero) continue;
                Assert.InRange(Pooled(Which, l => l.L2), 0.90, 1.10);
                Assert.InRange(Pooled(Which, l => l.L3), 0.85, 1.15);
                // The spike of the members: with each line's spread and interval sigma from its log (PatternReading.Kinds), the
                // 95th percentile of 5 s over max health is 0.897 (tank members) and 0.891 (DPS members) of the logs'
                // (pattern-spikes/fidelity-levels-psp-after.txt); with the uniform spreads of 0.2 it was 0.665 and 0.624
                // (fidelity-levels-psp-before.txt). The heroes' own spikes are their formulas and action lists, printed alone.
                Assert.InRange(SpikeRatio(rows, role, isHero, 0), 0.80, 1.20);
            }
        }
    }

    /// <summary>Each whole-fight file of the patch, with each of its players of a tank or healer hero that has a slice.</summary>
    internal static IEnumerable<(string Path, int Player, string Hero)> Slices()
    {
        foreach (string path in WholeFightFiles.All())
        {
            byte[] raw = File.ReadAllBytes(path);
            using var summary = WholeFight.ToDungeonFight(raw);
            var start = DateTimeOffset.FromUnixTimeMilliseconds((long)summary.RootElement.GetProperty("report_start_time").GetDouble()).UtcDateTime;
            if (!GamePatch.Current.Covers(start, null)) continue;
            var slices = WholeFightFiles.SlicesOf(path).Select(Path.GetFileName).ToHashSet();
            string stem = Path.GetFileName(path)[..^".raw.json".Length];
            foreach (var m in FightParty.Read(raw).Members)
            {
                if (!m.HasCombatantInfo || GameHeroData.ByName(m.Hero)?.Role is not (Role.Tank or Role.Healer)) continue;
                if (slices.Contains($"{stem}_p{m.ActorId}.raw.json")) yield return (path, m.ActorId, m.Hero);
            }
        }
    }

    private static string Format(Row r) =>
        $"{r.Fight,-26} {r.Simulated,-8} {r.Role,-6} {r.Hero,-8}{(r.IsHero ? "*" : " ")} "
        + $"L1 {r.Sim.L1,8:F0}/{r.Log.L1,8:F0} ({Ratio(r.Sim.L1, r.Log.L1):F3})  L2 {r.Sim.L2,7:F0}/{r.Log.L2,7:F0} ({Ratio(r.Sim.L2, r.Log.L2):F3})  "
        + $"L3 {r.Sim.L3,7:F0}/{r.Log.L3,7:F0} ({Ratio(r.Sim.L3, r.Log.L3):F3})  L4 {r.Sim.L4,7:F0}/{r.Log.L4,7:F0} ({Ratio(r.Sim.L4, r.Log.L4):F3})  "
        + $"deaths {r.Sim.Deaths:F2}/{r.Log.Deaths:F0}  spike {r.Sim.Spike:F3}/{r.Log.Spike:F3} ({Ratio(r.Sim.Spike, r.Log.Spike):F3})";

    private static double Ratio(double sim, double log) => log > 0 ? sim / log : double.NaN;

    /// <summary>By simulated hero and member role: each level's ratio's median and range over the slices.</summary>
    internal static string Table(IReadOnlyList<Row> rows)
    {
        var text = new StringBuilder("simulated hero, member role: median [min, max] of sim over log, slices\n");
        foreach (var g in rows.GroupBy(r => (r.Simulated, r.Role, r.IsHero)).OrderBy(g => g.Key.Simulated).ThenBy(g => g.Key.Role))
        {
            string Cell(Func<Levels, double> level)
            {
                var ratios = g.Select(r => Ratio(level(r.Sim), level(r.Log))).Where(double.IsFinite).Order().ToList();
                return ratios.Count == 0 ? "n/a" : $"{Median(ratios):F3} [{ratios[0]:F3}, {ratios[^1]:F3}]";
            }
            text.AppendLine($"{g.Key.Simulated,-8} {g.Key.Role,-6}{(g.Key.IsHero ? " (hero)" : "       ")} n={g.Count(),-3} L1 {Cell(l => l.L1)}  L2 {Cell(l => l.L2)}  "
                + $"L3 {Cell(l => l.L3)}  L4 {Cell(l => l.L4)}  spike {Cell(l => l.Spike)}  deaths sim {g.Average(r => r.Sim.Deaths):F2} log {g.Average(r => r.Log.Deaths):F2}");
        }
        return text.ToString();
    }

    /// <summary>The members of a role, the simulated hero apart: tank, healer and DPS members, then the tank and healer heroes.</summary>
    internal static readonly (Role Role, bool IsHero, string Name)[] SpikeRoles =
        [(Role.Tank, false, "tank member"), (Role.Healer, false, "healer member"), (Role.Dps, false, "DPS member"), (Role.Tank, true, "tank hero"), (Role.Healer, true, "healer hero")];

    /// <summary>The median over a role's members of sim over log of each spike of <see cref="SpikeNames"/>.</summary>
    internal static double SpikeRatio(IReadOnlyList<Row> rows, Role role, bool isHero, int spike) =>
        rows.Where(r => r.Role == role && r.IsHero == isHero).Select(r => Ratio(r.Sim.Spikes[spike], r.Log.Spikes[spike]))
            .Where(double.IsFinite).Order().ToList() is { Count: > 0 } ratios ? Median(ratios) : double.NaN;

    /// <summary>By role: the median over its members of sim over log of each spike, with its range and the rows.</summary>
    internal static string SpikeTable(IReadOnlyList<Row> rows)
    {
        var text = new StringBuilder("spike at level 2 over max health, sim over log: median [min, max] over the role's members\n");
        foreach (var (role, isHero, name) in SpikeRoles)
        {
            var of = rows.Where(r => r.Role == role && r.IsHero == isHero).ToList();
            if (of.Count == 0) continue;
            text.Append($"{name,-14} n={of.Count,-3}");
            for (int i = 0; i < SpikeNames.Length; i++)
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

    /// <summary>The members of one slice's sim beside the log.</summary>
    internal static List<Row> Compare(byte[] raw, string fight, int player, string hero, int fights)
    {
        var (members, seconds) = PartyLevels.Read(raw, player);
        var party = FightParty.Read(raw);
        var sim = Sim(raw, player, fights);
        var rows = new List<Row>();
        foreach (var m in members)
        {
            var log = new Levels(m.Unmitigated / seconds, m.BeforeAbsorbs / seconds, m.Answered / seconds, m.HealthLost / seconds, m.Deaths,
                Percentile(Windows(m.Hits, seconds, m.MaxHealth), 0.95))
            {
                Spikes = [.. SpikeNames.Select(s => Percentile(Windows(m.Hits, seconds, m.MaxHealth, s.Seconds), s.Quantile))],
            };
            string name = party.Members.Single(p => p.ActorId == m.ActorId).Name;
            var simmed = sim.Members.Where(s => s.IsHero ? m.Simulated : !m.Simulated && s.ActorName == name).ToList();
            if (simmed.Count == 0) continue;
            double simSeconds = simmed.Sum(s => s.Seconds);
            double l2 = simmed.Sum(s => s.L2) / simSeconds;
            double l3 = m.Simulated && m.Role == Role.Tank ? l2 - (sim.External ?? 0) : simmed.Sum(s => s.L3) / simSeconds;
            var simLevels = new Levels(simmed.Sum(s => s.L1) / simSeconds, l2, l3, simmed.Sum(s => s.L4) / simSeconds, simmed.Average(s => s.Falls),
                Percentile(simmed.SelectMany(s => Windows(s.Hits, s.Seconds, s.MaxHealth)), 0.95))
            {
                Spikes = [.. SpikeNames.Select(w => Percentile(simmed.SelectMany(s => Windows(s.Hits, s.Seconds, s.MaxHealth, w.Seconds)), w.Quantile))],
            };
            rows.Add(new Row(fight, hero, m.Hero, m.Role, m.Simulated, log, simLevels));
            if (m.Simulated && m.Role == Role.Tank)
            {
                double[] s = new double[6];
                foreach (var x in simmed) for (int i = 0; i < 6; i++) s[i] += x.ByClass[i] / simSeconds;
                Classes.Add((hero, [.. m.UnmitigatedByClass.Select(v => v / seconds), .. m.BeforeAbsorbsByClass.Select(v => v / seconds)], s));
            }
        }
        return rows;
    }

    // A member's level 2 in each window of `width` seconds starting each second, over its max health.
    private static IEnumerable<double> Windows(List<(double At, double Amount)> hits, double seconds, double maxHealth, int width = 5)
    {
        var sorted = hits.OrderBy(h => h.At).ToList();
        int lo = 0, hi = 0;
        double sum = 0;
        for (double start = 0; start + width <= seconds; start += 1)
        {
            while (hi < sorted.Count && sorted[hi].At < start + width) sum += sorted[hi++].Amount;
            while (lo < hi && sorted[lo].At < start) sum -= sorted[lo++].Amount;
            yield return sum / maxHealth;
        }
    }

    private static double Percentile(IEnumerable<double> values, double q)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Count - 1, q * sorted.Count)];
    }

    /// <summary>One member of one sim fight: its name and its sums.</summary>
    internal sealed class SimMember(bool isHero, string actorName, double maxHealth)
    {
        public bool IsHero { get; } = isHero;
        public string ActorName { get; } = actorName;
        public double MaxHealth { get; } = maxHealth;
        public double L1, L2, L3, L4, Seconds;
        public int Falls;
        public bool AtOne;
        public List<(double At, double Amount)> Hits { get; } = [];

        /// <summary>Level 1 by class, then level 2 by class.</summary>
        public double[] ByClass { get; } = new double[6];
    }

    /// <summary>The sim's members over its fights, and a tank hero's external healing required a second.</summary>
    internal sealed record SimRun(List<SimMember> Members, double? External);

    // The player's combatantinfo event, parsed alone.
    private static JsonObject CombatantInfo(byte[] raw, int player)
    {
        var head = RawFightHead.Read(raw);
        (int Start, int Length)? at = null;
        RawEvents.ForEach(raw, head.EventsStart, (in RawEvent e) =>
        {
            if (at == null && e.Type == RawEventType.CombatantInfo && e.SourceId == player) at = (e.Start, e.Length);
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
        var hero0 = HeroImporter.Import(build);
        var options = new FightOptions(Dungeon: dungeon)
        {
            IncomingDamage = true,
            Deaths = false,
            Party = [.. PartyReader.FromFight(raw, player)
                .Select(l => Environment.GetEnvironmentVariable("PATTERN_FIDELITY_TERMS") == "default" ? l with { DamageTaken = null, Sustain = null } : l)
                .Select(l => l.Resolve(hero0.Stats.TotalStamina, hero0.Stats.Armor))],
            Pattern = DamagePattern.Default with { Hits = PatternReader.FromFight(raw, player) },
        };
        var recorded = new List<(SimulationContext Ctx, List<SimMember> Members)>();
        var monteCarlo = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.FightBegun += ctx =>
            {
                var members = new List<SimMember>();
                lock (recorded) recorded.Add((ctx, members));
                ctx.ScheduleAt(SimTime.Zero, c =>
                {
                    foreach (var member in c.Party)
                    {
                        var into = new SimMember(member.IsHero, member.Spec.Name, member.Health.Max);
                        if (!member.TakesDamage) continue;
                        members.Add(into);
                        member.DamageTaken += (m, taken, hit, cc) =>
                        {
                            bool avoided = taken.Outcome is IncomingHitOutcome.Miss or IncomingHitOutcome.Dodge or IncomingHitOutcome.Parry;
                            double raw1 = avoided ? hit.Amount : taken.Unmitigated;
                            into.L1 += raw1;
                            double after = taken.Amount + taken.Absorbed;
                            double before = after / m.Sustain;
                            int c = (int)DamageTakenShares.ClassOf(hit.School, hit.Flags);
                            into.ByClass[c] += raw1;
                            into.ByClass[3 + c] += before;
                            into.L2 += before;
                            into.L3 += after;
                            into.L4 += taken.Amount;
                            if (before > 0) into.Hits.Add((cc.CurrentTime.TotalSeconds, before));
                            if (m.Health.Current <= 1 && !into.AtOne) { into.Falls++; into.AtOne = true; }
                            else if (m.Health.Current > 1) into.AtOne = false;
                        };
                    }
                }, "Record");
            };
            return hero;
        }, AplParser.ParseScript(DefaultActionLists.Read(self.Hero, DefaultActionLists.Names(self.Hero)[0])!));
        var result = monteCarlo.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), fights, degreeOfParallelism: 4, fight: options);
        foreach (var (ctx, members) in recorded) foreach (var m in members) m.Seconds = ctx.CurrentTime.TotalSeconds;
        return new SimRun([.. recorded.SelectMany(r => r.Members)], result.MeanExternalHealingRequired);
    }
}
