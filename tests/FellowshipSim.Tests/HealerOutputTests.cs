using System.Text;
using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// A healer hero's own output, sim beside log, a second, over every healer slice of the patch
/// (<see cref="PatternFidelityTests.Slices"/>): a dungeon sim of each slice with the logged character, its hero's default
/// action list, the log's party and dungeon and the fight's own pattern, with deaths; and a training fight of 300 s on the
/// default list with the first slice's character and the standard party. By ability: effective healing, overhealing, absorbs
/// applied and absorbs used (each ability with 5% or more of either side's healing and absorbs used), and casts a minute; the
/// hero's mana at the end and its share of time under 1% of its max; members' deaths a fight; and damage dealt. The log's
/// side is the logged player's: its <c>heal</c> events (<c>amount</c>, <c>overheal</c>), its shields' <c>absorb</c> at
/// <c>applybuff</c> and <c>refreshbuff</c>, its <c>absorbed</c> events, its <c>cast</c> events that are no fake, its mana in
/// its events' <c>sourceResources</c>, the members' <c>death</c> events and its <c>damage</c> on the enemies.
/// <c>HEALER_OUTPUT=1</c> runs it (<c>HEALER_OUTPUT_FIGHTS</c>, default 40); the text goes to
/// data/research/tank-healer/pattern-model/healer-output.txt.
/// </summary>
public class HealerOutputTests(ITestOutputHelper output)
{
    /// <summary>One side's sums over its seconds: by ability name heals, overheal, absorbs applied, absorbs used and casts.</summary>
    private sealed class Side
    {
        public readonly Dictionary<string, double[]> Abilities = [];
        public double Seconds, Fights, Deaths, Damage, ManaEnd, ManaEmpty;

        public double[] Of(string name) => Abilities.TryGetValue(name, out var v) ? v : Abilities[name] = new double[5];
    }

    [Fact]
    public void A_Healers_Output_Beside_The_Logged_Players()
    {
        if (Environment.GetEnvironmentVariable("HEALER_OUTPUT") != "1") return;
        int fights = int.TryParse(Environment.GetEnvironmentVariable("HEALER_OUTPUT_FIGHTS"), out int f) ? f : 40;
        var text = new StringBuilder();
        foreach (var hero in PatternFidelityTests.Slices().Where(s => GameHeroData.ByName(s.Hero)?.Role == Role.Healer).GroupBy(s => s.Hero).OrderBy(g => g.Key))
        {
            var log = new Side();
            var sim = new Side();
            Side? training = null;
            foreach (var (path, player, _) in hero)
            {
                byte[] raw = File.ReadAllBytes(path);
                Log(raw, player, log);
                Sim(raw, player, fights, sim, dungeon: true);
                if (training == null) Sim(raw, player, fights, training = new Side(), dungeon: false);
            }
            text.AppendLine($"=== {hero.Key}: {hero.Count()} slices");
            Write(text, log, sim, "imported fights");
            Write(text, log, training!, "training fight of 300 s, default list");
        }
        output.WriteLine(text.ToString());
        string dir = Path.Combine(TestPaths.RepositoryRoot, "data", "research", "tank-healer", "pattern-model");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "healer-output.txt"), text.ToString());
    }

    private static void Write(StringBuilder text, Side log, Side sim, string what)
    {
        text.AppendLine($"  -- {what}: sim {sim.Fights:F0} fights of {sim.Seconds / Math.Max(1, sim.Fights):F0} s, log {log.Fights:F0} fights of {log.Seconds / Math.Max(1, log.Fights):F0} s");
        double Rate(Side s, string name, int i) => s.Abilities.TryGetValue(name, out var v) ? v[i] / s.Seconds : 0;
        double Total(Side s) => s.Abilities.Values.Sum(v => v[0] + v[3]) / s.Seconds;
        var names = log.Abilities.Keys.Union(sim.Abilities.Keys).ToList();
        text.AppendLine($"  healing and absorbs used a second: sim {Total(sim):F0}, log {Total(log):F0}");
        text.AppendLine($"  {"ability",-26} {"heal s/l",17} {"overheal s/l",17} {"absorb applied s/l",19} {"absorb used s/l",17} {"casts/min s/l",15}");
        foreach (string name in names.OrderByDescending(n => Rate(log, n, 0) + Rate(log, n, 3)))
        {
            bool big = (Rate(sim, name, 0) + Rate(sim, name, 3)) >= 0.05 * Total(sim) || (Rate(log, name, 0) + Rate(log, name, 3)) >= 0.05 * Total(log);
            bool cast = Rate(sim, name, 4) * 60 >= 0.5 || Rate(log, name, 4) * 60 >= 0.5;
            if (!big && !cast) continue;
            text.AppendLine($"  {name,-26} {Rate(sim, name, 0),8:F0}/{Rate(log, name, 0),-8:F0} {Rate(sim, name, 1),8:F0}/{Rate(log, name, 1),-8:F0} "
                + $"{Rate(sim, name, 2),9:F0}/{Rate(log, name, 2),-9:F0} {Rate(sim, name, 3),8:F0}/{Rate(log, name, 3),-8:F0} {Rate(sim, name, 4) * 60,7:F2}/{Rate(log, name, 4) * 60,-7:F2}");
        }
        text.AppendLine($"  mana at the end {sim.ManaEnd / Math.Max(1, sim.Fights):P0} / {log.ManaEnd / Math.Max(1, log.Fights):P0}; time under 1% of max {sim.ManaEmpty / sim.Seconds:P1} / {log.ManaEmpty / log.Seconds:P1}");
        text.AppendLine($"  members' deaths a fight {sim.Deaths / Math.Max(1, sim.Fights):F2} / {log.Deaths / Math.Max(1, log.Fights):F2}; damage dealt a second {sim.Damage / sim.Seconds:F0} / {log.Damage / log.Seconds:F0}");
        // A shield's absorbs are its casting ability's in the sim and its absorb effect's in the log: they compare as one total.
        string Top(Side s) => string.Join(", ", s.Abilities.Where(a => a.Value[3] > 0).OrderByDescending(a => a.Value[3]).Take(3).Select(a => $"{a.Key} {a.Value[3] / s.Seconds:F0}"));
        text.AppendLine($"  absorbs used a second: sim {sim.Abilities.Values.Sum(v => v[3]) / sim.Seconds:F0} ({Top(sim)}), log {log.Abilities.Values.Sum(v => v[3]) / log.Seconds:F0} ({Top(log)})");
        foreach (var (label, i, scale) in new[] { ("casts a minute", 4, 60.0), ("healing a second", 0, 1.0) })
        {
            double Value(Side s, string n) => Rate(s, n, i) * scale;
            var top = names.OrderByDescending(n => Math.Abs(Value(sim, n) - Value(log, n))).Take(3)
                .Select(n => $"{n} {Value(sim, n):F1} against {Value(log, n):F1}");
            text.AppendLine($"  largest differences in {label}: {string.Join("; ", top)}");
        }
    }

    // The logged player's output into the side.
    private static void Log(byte[] raw, int player, Side side)
    {
        var party = FightParty.Read(raw).Members.Select(m => m.ActorId).ToHashSet();
        var names = new Dictionary<long, string>();
        var root = JsonNode.Parse(raw)!;
        foreach (var a in root["master_data"]!["abilities"]!.AsArray()) names[(long)(double)a!["gameID"]!] = (string?)a["name"] ?? "";
        double start = (double)root["fight"]!["startTime"]!, end = (double)root["fight"]!["endTime"]!;
        double? manaAt = null, mana = null, max = null;
        side.Seconds += (end - start) / 1000;
        side.Fights++;
        foreach (var e in root["events"]!.AsArray())
        {
            string type = (string)e!["type"]!;
            int source = (int?)e["sourceID"] ?? -1, target = (int?)e["targetID"] ?? -1;
            double t = (double)e["timestamp"]!;
            string name = names.GetValueOrDefault((long)((double?)e["abilityGameID"] ?? 0), "?");
            if (source == player && e["sourceResources"]?["resources"] is JsonArray resources && resources.Count > 0)
            {
                var pool = resources.OrderByDescending(r => (double?)r!["max"] ?? 0).First()!;
                if (mana is { } m && max is { } mx && manaAt is { } at && m < 0.01 * mx) side.ManaEmpty += (t - at) / 1000;
                mana = (double?)pool["amount"];
                max = (double?)pool["max"];
                manaAt = t;
            }
            switch (type)
            {
                case "heal" when source == player && party.Contains(target):
                    side.Of(name)[0] += (double?)e["amount"] ?? 0;
                    side.Of(name)[1] += (double?)e["overheal"] ?? 0;
                    break;
                case "applybuff" or "refreshbuff" when source == player && party.Contains(target) && e["absorb"] is { } absorb:
                    side.Of(name)[2] += (double)absorb;
                    break;
                case "absorbed" when source == player && party.Contains(target):
                    side.Of(name)[3] += (double?)e["amount"] ?? 0;
                    break;
                case "cast" when source == player && e["fake"] is null:
                    side.Of(name)[4]++;
                    break;
                case "death" when party.Contains(target):
                    side.Deaths++;
                    break;
                case "damage" when source == player && !party.Contains(target):
                    side.Damage += (double?)e["amount"] ?? 0;
                    break;
            }
        }
        if (mana is { } last && max is > 0 and var full) side.ManaEnd += last / full;
    }

    // A sim of the slice's player into the side: a dungeon fight of the log, or a training fight of 300 s.
    private static void Sim(byte[] raw, int player, int fights, Side side, bool dungeon)
    {
        var self = FightParty.Read(raw).Members.Single(m => m.ActorId == player);
        var head = RawFightHead.Read(raw);
        (int Start, int Length)? at = null;
        RawEvents.ForEach(raw, head.EventsStart, (in RawEvent e) =>
        {
            if (at == null && e.Type == RawEventType.CombatantInfo && e.SourceId == player) at = (e.Start, e.Length);
        });
        var info = JsonNode.Parse(raw.AsSpan(at!.Value.Start, at.Value.Length))!.AsObject();
        var build = CharacterReader.FromCombatantInfo(info, self.Name, self.Hero);
        var hero0 = HeroImporter.Import(build);
        FightOptions options;
        SimTime duration;
        if (dungeon)
        {
            using var document = WholeFight.ToDungeonFight(raw);
            var fight = DungeonReader.FromFight(document.RootElement);
            options = new FightOptions(Dungeon: fight)
            {
                IncomingDamage = true,
                Party = [.. PartyReader.FromFight(raw, player).Select(l => l.Resolve(hero0.Stats.TotalStamina, hero0.Stats.Armor))],
                Pattern = DamagePattern.Default with { Hits = PatternReader.FromFight(raw, player) },
            };
            duration = SimTime.FromSeconds(fight.TimeLimitSeconds);
        }
        else
        {
            options = new FightOptions
            {
                IncomingDamage = true,
                Party = [.. StandardParty.For(Role.Healer, self.Hero).Select(l => l.Resolve(hero0.Stats.TotalStamina, hero0.Stats.Armor))],
            };
            duration = SimTime.FromSeconds(300);
        }
        var casts = new System.Collections.Concurrent.ConcurrentDictionary<string, int>();
        var mana = new List<double[]>();
        var monteCarlo = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            var pool = hero.GetType().GetField("Mana")?.GetValue(null) as ResourceDef;
            hero.OnCastCompleted += (ability, _, _) => casts.AddOrUpdate(ability.Name, 1, (_, n) => n + 1);
            hero.FightBegun += ctx =>
            {
                if (pool == null) return;
                var state = new double[2];
                lock (mana) mana.Add(state);
                void Sample(SimulationContext c)
                {
                    double now = hero.ResourceAmount(pool);
                    if (now < 0.01 * pool.Max) state[1]++;
                    state[0] = now / pool.Max;
                    c.Schedule(SimTime.FromSeconds(1), Sample, "Mana sample");
                }
                ctx.ScheduleAt(SimTime.Zero, Sample, "Mana sample");
            };
            return hero;
        }, AplParser.ParseScript(DefaultActionLists.Read(self.Hero, DefaultActionLists.Names(self.Hero)[0])!));
        var r = monteCarlo.Run(duration, fights, degreeOfParallelism: 4, fight: options);
        side.Fights += r.Iterations;
        side.Seconds += r.DurationSeconds * r.Iterations;
        foreach (var h in r.Healing ?? [])
        {
            var v = side.Of(h.Name);
            v[0] += h.Amount * r.Iterations;
            v[1] += h.Overheal * r.Iterations;
            v[2] += h.AbsorbApplied * r.Iterations;
            v[3] += h.Absorbed * r.Iterations;
        }
        foreach (var (name, n) in casts) side.Of(name)[4] += n;
        side.Damage += r.MeanDps * r.DurationSeconds * r.Iterations;
        side.Deaths += ((r.Deaths?.Deaths ?? 0) + (r.PartyDeaths?.Members.Sum(m => m.Deaths) ?? 0)) * r.Iterations;
        side.ManaEnd += mana.Sum(m => m[0]) * r.Iterations / Math.Max(1, mana.Count);
        side.ManaEmpty += mana.Sum(m => m[1]) * r.Iterations / Math.Max(1, mana.Count);
    }
}
