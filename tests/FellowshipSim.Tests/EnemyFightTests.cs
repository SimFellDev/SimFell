using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using Xunit.Abstractions;

namespace FellowshipSim.Tests;

/// <summary>A tank's training fights with <c>incoming_damage=true</c>: the Tanking Dummy's slap, and a creature's hits on the hero.</summary>
public class EnemyFightTests(ITestOutputHelper output)
{
    private static readonly CharacterBuild Helena = new() { Hero = "Helena", PrimaryStat = 200, Stamina = 500, Armor = 700 };

    /// <summary>Each hit on the hero, by fight: its time, ability, raw amount; and each of the hero's hits with no tick.</summary>
    private sealed record Record(List<(SimulationContext Fight, double At, string Name, double Raw)> Taken, List<(SimulationContext Fight, double Amount)> Dealt);

    private static Record Sim(FightOptions options, int fights, double seconds = 120)
    {
        var record = new Record([], []);
        var lists = AplParser.ParseScript(DefaultActionLists.Read("Helena", DefaultActionLists.Names("Helena")[0])!);
        var sim = new MonteCarloSimulator(() =>
        {
            var hero = HeroImporter.Import(Helena);
            hero.OnDamageTaken += (_, hit, ctx) => record.Taken.Add((ctx, ctx.CurrentTime.TotalSeconds, hit.AbilityName, hit.Amount));
            hero.OnDamageDealt += (in DamageContext hit) =>
            {
                if (hit.SimContext is { CurrentPeriodicEffect: null } ctx && hit.Target is { IsTrainingDummy: true } && hit.Amount > 0) record.Dealt.Add((ctx, hit.Amount));
            };
            return hero;
        }, lists);
        sim.Run(SimTime.FromSeconds(seconds), fights, degreeOfParallelism: 1, fight: options);
        return record;
    }

    private static FightOptions Options(int? enemy = null, int difficulty = FightOptions.DefaultEnemyDifficulty) =>
        new() { IncomingDamage = true, Enemy = enemy, EnemyDifficulty = difficulty, Deaths = false };

    private static double Median(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        return sorted[sorted.Count / 2];
    }

    private static List<double> Intervals(Record record, string name) =>
        record.Taken.Where(t => t.Name == name).GroupBy(t => t.Fight)
            .SelectMany(g => g.Zip(g.Skip(1), (a, b) => b.At - a.At)).ToList();

    [Fact]
    public void The_Tanking_Dummy_Slaps_The_Tank_With_Half_Of_Each_Hit_It_Takes_At_Every_Difficulty()
    {
        var at35 = Sim(Options(difficulty: 35), 20);
        var at47 = Sim(Options(difficulty: 47), 20);
        foreach (var record in new[] { at35, at47 })
        {
            var slaps = record.Taken.Where(t => t.Name == TankingDummy.DummySlapName).ToList();
            Assert.All(record.Taken, t => Assert.Equal(TankingDummy.DummySlapName, t.Name));
            Assert.Equal(record.Dealt.Count, slaps.Count);
            Assert.Equal(TankingDummy.DamageFraction * record.Dealt.Average(d => d.Amount), slaps.Average(s => s.Raw), 6);
        }
        double perMinute = at47.Taken.Count / (20 * 2.0);
        output.WriteLine($"Dummy Slap: {perMinute:F2} a minute, mean raw {at47.Taken.Average(t => t.Raw):F1} at 47; " +
                         $"{at35.Taken.Count / 40.0:F2} a minute, mean raw {at35.Taken.Average(t => t.Raw):F1} at 35");
        // No difficulty scale: the same fights at 35 and 47.
        Assert.Equal(at35.Taken.Select(t => t.Raw), at47.Taken.Select(t => t.Raw));
        Assert.True(perMinute > 10);
    }

    [Fact]
    public void A_Barbarous_Lasher_At_Difficulty_47_Attacks_Each_3_Seconds_For_62530()
    {
        var record = Sim(Options(128, 47), 20);
        var attacks = record.Taken.Where(t => t.Name == "Attack").ToList();
        output.WriteLine($"Attack: {attacks.Count} hits, mean raw {attacks.Average(a => a.Raw):F1}, median interval {Median(Intervals(record, "Attack")):F3}");
        Assert.Equal(3.0, Median(Intervals(record, "Attack")), 6);
        Assert.InRange(attacks.Average(a => a.Raw), 62530 * 0.99, 62530 * 1.01);
        // Crush Armor (unlocked at 19) is cast too.
        Assert.Contains(record.Taken, t => t.Name == "Crush Armor");
    }

    [Theory]
    // Unmitigated median hit of Raging Ice Elemental's Attack in the Cithrel's Fall whole-fight files (var_cithrel.txt):
    // 17,067 at 29 (1p7AXmHfwV9CYMxR), 25,549 at 35 (D1fBhVPkwYKXWbpr), 36,331 and 35,917 at 41 (Fc8v6yWxD14GQMnV,
    // YC861NTRgLbmw4Qa), 54,519 and 53,501 at 47 (p8VJDcBdxa7ghqG3, qrdKLXWa4yR81gHk).
    [InlineData(29, 17_100)]
    [InlineData(35, 25_500)]
    [InlineData(41, 36_100)]
    [InlineData(47, 54_000)]
    public void A_Raging_Ice_Elementals_Attack_Is_Within_5_Percent_Of_The_Logs_Each_2_5_Seconds(int difficulty, double logged)
    {
        var record = Sim(Options(RagingIceElementalGameCreature.ID, difficulty), 20);
        var attacks = record.Taken.Where(t => t.Name == "Attack").ToList();
        double mean = attacks.Average(a => a.Raw);
        output.WriteLine($"difficulty {difficulty}: {attacks.Count} Attack hits, mean raw {mean:F1} against {logged}, median interval {Median(Intervals(record, "Attack")):F3}");
        Assert.InRange(mean, logged * 0.95, logged * 1.05);
        Assert.Equal(2.5, Median(Intervals(record, "Attack")), 6);
    }

    [Fact]
    public void With_No_Incoming_Damage_No_Dummy_Hits_The_Hero()
    {
        var record = Sim(new FightOptions { Enemy = 128 }, 5);
        Assert.Empty(record.Taken);
    }
}
