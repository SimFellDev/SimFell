using System.Text.Json.Nodes;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// The fidelity of an imported pattern (<see cref="PatternReader"/>): a dungeon sim of a logged fight with the logged hero
/// (its <c>combatantinfo</c> character and its hero's default action list), the log's party (<see cref="PartyReader"/>), the
/// fight's dungeon (<see cref="DungeonReader"/>) and the fight's own pattern, against the log. Three fights of a tank's slice
/// and three of a healer's. Each prints, by role (tank, healer, DPS), the damage taken a second after mitigation and the
/// 95th percentile of a member's damage in 5 s over its max health, sim over log. No tolerance is asserted.
/// <list type="bullet">
/// <item>A member's damage taken in the log is its health lost to the enemies' hits: 0 for a hit with an absorb pool left
/// after it, else max(<c>amount</c> − <c>absorbed</c>, 0) (data/research/tank-healer/absorb-driver/answer.md), plus the part the
/// absorbs of players the sim casts none of took (every player but the simulated hero and the member itself). A member
/// other than the hero has its own heals on itself taken off, as its shares and own share in the sim have them.</item>
/// <item>The sim's is each hit's <see cref="DamageTaken.Amount"/>, with <c>deaths=false</c>, so a member near death takes each
/// hit whole.</item>
/// </list>
/// Set <c>PATTERN_FIDELITY=1</c> to run it; without the files or the variable it does nothing.
/// </summary>
public class PatternFidelityTests(ITestOutputHelper output)
{
    private const int Fights = 100;

    public static TheoryData<string, int> TankFights => new()
    {
        { "1cAfr4DvZKzMqV76_fight10", 107 }, // Xavian, Ruins of Regath
        { "2NwV9b6jdhFnzXJk_fight2", 4 },    // Meiko, Silken Hollow
        { "HrNZ6wQfFKGxybDR_fight1", 3 },    // Helena, Urrak Markets
    };

    public static TheoryData<string, int> HealerFights => new()
    {
        { "1cAfr4DvZKzMqV76_fight10", 106 }, // Vigour, Ruins of Regath
        { "HrNZ6wQfFKGxybDR_fight1", 1 },    // Sylvie, Urrak Markets
        { "2FWA9pVC1MjLKTzv_fight3", 4 },    // Aeona, Stormwatch
    };

    [Theory]
    [MemberData(nameof(TankFights))]
    public void A_Tanks_Imported_Pattern_Beside_Its_Log(string fight, int player) => Compare(fight, player);

    [Theory]
    [MemberData(nameof(HealerFights))]
    public void A_Healers_Imported_Pattern_Beside_Its_Log(string fight, int player) => Compare(fight, player);

    /// <summary>A member's hits of one fight: its role, max health and each hit's time and amount.</summary>
    private sealed record MemberHits(Role Role, bool IsHero, double MaxHealth, List<(double At, double Amount)> Hits)
    {
        /// <summary>The hits' unmitigated amount, an avoided hit's 0.</summary>
        public double Unmitigated { get; set; }
    }

    private void Compare(string fight, int player)
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", $"{fight}.raw.json");
        if (Environment.GetEnvironmentVariable("PATTERN_FIDELITY") != "1" || !File.Exists(path))
        {
            output.WriteLine("Set PATTERN_FIDELITY=1, with the fight in data/fights.");
            return;
        }
        byte[] raw = File.ReadAllBytes(path);
        var (logMembers, logSeconds) = Log(raw, player);
        var (simFights, simSeconds) = Sim(raw, player);
        var hero = FightParty.Read(raw).Members.Single(m => m.ActorId == player);
        output.WriteLine($"{fight}, {hero.Hero} (player {player}): log {logSeconds:F0} s, sim {Fights} fights, mean {simSeconds.Average():F0} s");
        foreach (var role in Enum.GetValues<Role>())
        {
            var log = logMembers.Where(m => m.Role == role).ToList();
            var sim = simFights.SelectMany(f => f.Members.Where(m => m.Role == role).Select(m => (m, f.Seconds))).ToList();
            if (log.Count == 0 || sim.Count == 0) continue;
            double logDtps = log.Sum(m => m.Hits.Sum(h => h.Amount)) / (log.Count * logSeconds);
            double simDtps = sim.Sum(s => s.m.Hits.Sum(h => h.Amount)) / sim.Sum(s => s.Seconds);
            double logSpike = Percentile(log.SelectMany(m => Windows(m, logSeconds)), 0.95);
            double simSpike = Percentile(sim.SelectMany(s => Windows(s.m, s.Seconds)), 0.95);
            double logRaw = log.Sum(m => m.Unmitigated) / (log.Count * logSeconds);
            double simRaw = sim.Sum(s => s.m.Unmitigated) / sim.Sum(s => s.Seconds);
            output.WriteLine($"  RATIO {role}: unmitigated a second {simRaw:F1} against {logRaw:F1} ({simRaw / logRaw:F3}); damage taken a second {simDtps:F1} against {logDtps:F1} ({simDtps / logDtps:F3}); "
                + $"p95 of 5 s over max health {simSpike:F3} against {logSpike:F3} ({simSpike / logSpike:F3})");
        }
    }

    // A member's damage in each 5 s window starting each second, over its max health.
    private static IEnumerable<double> Windows(MemberHits member, double seconds)
    {
        var sorted = member.Hits.OrderBy(h => h.At).ToList();
        for (double start = 0; start + 5 <= seconds; start += 1)
        {
            double sum = 0;
            foreach (var (at, amount) in sorted)
            {
                if (at >= start + 5) break;
                if (at >= start) sum += amount;
            }
            yield return sum / member.MaxHealth;
        }
    }

    private static double Percentile(IEnumerable<double> values, double q)
    {
        var sorted = values.Order().ToList();
        return sorted.Count == 0 ? double.NaN : sorted[(int)Math.Min(sorted.Count - 1, q * sorted.Count)];
    }

    // The log's members: each hit's health lost, a member other than the hero less its own heals.
    private static (List<MemberHits> Members, double Seconds) Log(byte[] raw, int player)
    {
        var party = FightParty.Read(raw);
        var root = JsonNode.Parse(raw)!;
        double start = (double)root["fight"]!["startTime"]!, end = (double)root["fight"]!["endTime"]!;
        var npcs = root["fight"]!["enemyNPCs"]!.AsArray().Select(n => (int)n!["id"]!).ToHashSet();
        var members = party.Members.ToDictionary(m => m.ActorId,
            m => new MemberHits(GameHeroData.ByName(m.Hero)!.Role, m.ActorId == player, m.MaxHealth, []));
        foreach (var e in root["events"]!.AsArray())
        {
            string type = (string)e!["type"]!;
            int source = (int?)e["sourceID"] ?? -1, target = (int?)e["targetID"] ?? -1;
            if (!members.TryGetValue(target, out var member)) continue;
            double at = ((double)e["timestamp"]! - start) / 1000;
            double amount = (double?)e["amount"] ?? 0;
            if (type == "damage" && npcs.Contains(source))
            {
                double left = (double?)e["targetResources"]?["absorb"] ?? 0;
                double lost = left > 0 ? 0 : Math.Max(amount - ((double?)e["absorbed"] ?? 0), 0);
                if (lost > 0) member.Hits.Add((at, lost));
                member.Unmitigated += (double?)e["unmitigatedAmount"] ?? 0;
            }
            else if (type == "heal" && source == target && !member.IsHero && amount > 0) member.Hits.Add((at, -amount));
            // X: the absorbs of the players the sim has no cast of (every player but the simulated hero and the member itself).
            else if (type == "absorbed" && source != player && source != target && amount > 0) member.Hits.Add((at, amount));
        }
        return ([.. members.Values], (end - start) / 1000);
    }

    // The sim's fights: each member's hits, and each fight's seconds.
    private static (List<(List<MemberHits> Members, double Seconds)> Fights, List<double> Seconds) Sim(byte[] raw, int player)
    {
        var self = FightParty.Read(raw).Members.Single(m => m.ActorId == player);
        var info = JsonNode.Parse(raw)!["events"]!.AsArray()
            .First(e => (string?)e!["type"] == "combatantinfo" && (int?)e!["sourceID"] == player)!.AsObject();
        var build = CharacterReader.FromCombatantInfo(info, self.Name, self.Hero);
        using var document = WholeFight.ToDungeonFight(raw);
        var dungeon = DungeonReader.FromFight(document.RootElement);
        var hero0 = HeroImporter.Import(build);
        var options = new FightOptions(Dungeon: dungeon)
        {
            IncomingDamage = true,
            Deaths = false,
            Party = [.. PartyReader.FromFight(raw, player).Select(l => l.Resolve(hero0.Stats.TotalStamina, hero0.Stats.Armor))],
            Pattern = DamagePattern.Default with { Hits = PatternReader.FromFight(raw, player) },
        };
        var recorded = new List<(SimulationContext Ctx, List<MemberHits> Members)>();
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(build);
            hero.FightBegun += ctx =>
            {
                var members = new List<MemberHits>();
                lock (recorded) recorded.Add((ctx, members));
                ctx.ScheduleAt(SimTime.Zero, c =>
                {
                    foreach (var member in c.Party)
                    {
                        if (!member.TakesDamage) continue;
                        var hits = new MemberHits(member.Spec.Role, member.IsHero, member.Health.Max, []);
                        members.Add(hits);
                        member.DamageTaken += (_, taken, _, cc) =>
                        {
                            hits.Unmitigated += taken.Unmitigated;
                            if (taken.Amount > 0) hits.Hits.Add((cc.CurrentTime.TotalSeconds, taken.Amount));
                        };
                    }
                }, "Record");
            };
            return hero;
        }, AplParser.ParseScript(DefaultActionLists.Read(self.Hero, DefaultActionLists.Names(self.Hero)[0])!));
        sim.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), Fights, degreeOfParallelism: 4, fight: options);
        var fights = recorded.Select(r => (r.Members, r.Ctx.CurrentTime.TotalSeconds)).ToList();
        return (fights, [.. fights.Select(f => f.TotalSeconds)]);
    }
}
