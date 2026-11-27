using System.Text.Json;
using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Engine.Replay;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>
/// A healer's sim of the imported dungeon and party of 1cAfr4DvZKzMqV76 fight 10 (Ruins of Regath: the Vigour player 106 as
/// the hero, Xavian as the tank member, Rime and Ardeos), with a test healer of no heal, 500 fights. Without the file it
/// does nothing.
/// </summary>
public class HealerPartyFightTests(ITestOutputHelper output)
{
    private const string File = "1cAfr4DvZKzMqV76_fight10.raw.json";
    private const int Healer = 106;
    private const int Fights = 500;

    // Each member's hits of a run: by class for the tank member, and the formula's amount for every other member.
    private sealed class Expected
    {
        public readonly double[] TankUnmitigated = new double[3];
        public readonly Dictionary<string, double> FormulaAmount = new();
        public readonly Dictionary<string, double> Unmitigated = new();
        public readonly Dictionary<string, int> Hits = new();
    }

    private (MonteCarloResult Result, Expected Expected, IReadOnlyList<PartyMemberSpec> Party)? Run(bool deaths)
    {
        string path = Path.Combine(TestPaths.RepositoryRoot, "data", "fights", File);
        if (!System.IO.File.Exists(path))
        {
            output.WriteLine($"No {File} in data/fights.");
            return null;
        }
        var bytes = System.IO.File.ReadAllBytes(path);
        using var document = WholeFight.ToDungeonFight(bytes);
        var dungeon = DungeonReader.FromFight(document.RootElement);
        var hero = HeroImporter.Import(new CharacterBuild { Hero = "Vigour" });
        var party = PartyReader.FromFight(bytes, Healer).Select(l => l.Resolve(hero.Stats.TotalStamina, hero.Stats.Armor)).ToList();
        var expected = new Expected();
        var sim = new MonteCarloSimulator(() =>
        {
            var healer = HeroImporter.Import(new CharacterBuild { Hero = "Vigour" });
            healer.FightBegun += ctx =>
            {
                bool watching = false;
                // The party is made after the fight begins and before the first enemy enters.
                ctx.EnemySpawned += _ =>
                {
                    if (watching) return;
                    watching = true;
                    foreach (var member in ctx.Party) member.DamageTaken += (m, taken, hit, c) => Count(expected, c, m, taken, hit);
                };
            };
            return healer;
        }, AplParser.ParseScript("actions=variable,name=idle,value=1"));
        var options = new FightOptions(Dungeon: dungeon) { Party = party, IncomingDamage = true, Deaths = deaths };
        var result = sim.Run(SimTime.FromSeconds(dungeon.TimeLimitSeconds), iterations: Fights, degreeOfParallelism: 4, fight: options);
        return (result, expected, party);
    }

    private static void Count(Expected expected, SimulationContext ctx, PartyMember member, DamageTaken taken, IncomingHit hit)
    {
        lock (expected)
        {
            string name = member.IsHero ? member.Record.Name : member.Spec.Name;
            expected.Unmitigated[name] = expected.Unmitigated.GetValueOrDefault(name) + taken.Unmitigated;
            expected.Hits[name] = expected.Hits.GetValueOrDefault(name) + 1;
            if (member.TankShares != null)
            {
                expected.TankUnmitigated[(int)DamageTakenShares.ClassOf(hit.School, hit.Flags)] += taken.Unmitigated;
                return;
            }
            // The formula on the unmitigated amount with the member's Armor and record, the member having no aura or absorb.
            double amount = taken.Unmitigated;
            if ((hit.Flags & EffectCalculationFlags.Armor) != 0) amount *= DamageTakenFormula.ArmorMultiplier(member.Actor.Stats.Armor);
            amount *= member.Record.IncomingDamageMultiplier;
            // A DPS member's own mitigation and healing (DpsMemberDamageTaken): Ardeos 0.6679 × (1 − 0.1461), Rime 0.7079 × (1 − 0.1643).
            amount *= member.OwnDamageTaken;
            if (taken.Outcome == IncomingHitOutcome.Block)
                amount = DamageTakenFormula.Blocked(amount, DamageTakenFormula.BlockDamageReductionMultiplier, member.Actor.Stats.Armor);
            expected.FormulaAmount[name] = expected.FormulaAmount.GetValueOrDefault(name) + amount;
        }
    }

    [Fact]
    public void Each_Members_Damage_Is_Its_Shares_Or_The_Formulas()
    {
        if (Run(deaths: false) is not var (result, expected, party)) return;
        var rows = result.PartyDamageTaken!.ByMember.ToDictionary(r => r.Name);
        var tank = party.Single(m => m.Role == Role.Tank);
        var shares = tank.DamageTaken!;
        Assert.Equal(TankMemberShares.Xavian, shares);

        // The tank member: its three shares weighted by each class's unmitigated amount.
        var u = expected.TankUnmitigated;
        double weighted = (shares.PhysicalAutoAttack * u[0] + shares.Physical * u[1] + shares.Magic * u[2]) / u.Sum();
        var row = rows[tank.Name];
        output.WriteLine($"{tank.Name}: amount {row.Amount:F1} over unmitigated {row.Unmitigated:F1} a fight = {row.Amount / row.Unmitigated:F5}; shares weighted {weighted:F5}; unmitigated by class {u[0] / Fights:F0} / {u[1] / Fights:F0} / {u[2] / Fights:F0}");
        Assert.Equal(expected.Unmitigated[tank.Name] / Fights, row.Unmitigated, 3);
        Assert.InRange(row.Amount / row.Unmitigated / weighted, 0.99, 1.01);

        // Every other member: the formula's amount on its unmitigated amount with its Armor.
        foreach (var (name, formula) in expected.FormulaAmount)
        {
            var r = rows[name];
            output.WriteLine($"{name}: amount {r.Amount:F1} a fight, the formula's {formula / Fights:F1}; unmitigated {r.Unmitigated:F1}; hits {r.Hits:F1}");
            Assert.InRange(r.Amount / (formula / Fights), 0.99, 1.01);
        }
        Assert.Equal(4, rows.Count);
        Assert.Equal(3, expected.FormulaAmount.Count);
    }

    [Fact]
    public void With_Deaths_Every_Member_Dies_In_Every_Fight()
    {
        if (Run(deaths: true) is not var (result, _, _)) return;
        var deaths = result.PartyDeaths!;
        output.WriteLine($"fights with every member dead: {deaths.FightsWithEveryMemberDead}; deaths a fight: {string.Join(", ", deaths.Members.Select(m => $"{m.Name} {m.Deaths:F2}"))}");

        // The share of the fights with every member dead at one time: each one.
        Assert.Equal(1.0, deaths.FightsWithEveryMemberDead);
        Assert.Equal(Fights, result.Iterations);
    }
}
