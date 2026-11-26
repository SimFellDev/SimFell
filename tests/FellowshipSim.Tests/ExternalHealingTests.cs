using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// External healing required in a tank's sim (<see cref="ExternalHealing"/>): the restore after a hit, the death rule, the
/// number and <c>target_error</c>, on fights of scripted hits and heals, each value as a number.
/// </summary>
public class ExternalHealingTests
{
    private const double Max = 50_000;
    private static readonly SimTime Duration = SimTime.FromSeconds(10);

    /// <summary>The hero's health and restore due at a time of the fight.</summary>
    private sealed record Probe(double At, double Health, double? RestoreDue);

    /// <summary>
    /// One fight of a tank of <paramref name="maxHealth"/> with <paramref name="script"/>'s hits, heals and absorbs, and the
    /// hero's health and restore due read at each of <paramref name="probes"/>.
    /// </summary>
    private static (MonteCarloResult Result, List<Probe> Probes) Fight(Action<SimulationContext, IncomingFights.TestHeal, ScriptedIncomingHits?> script,
        double[] probes, double interval = 1.0, double maxHealth = Max, bool deaths = true)
    {
        var read = new List<Probe>();
        var result = TankFights.Simulator(maxHealth, (ctx, heal, hits) =>
        {
            script(ctx, heal, hits);
            foreach (double at in probes)
            {
                ctx.ScheduleAt(SimTime.FromSeconds(at), c =>
                    read.Add(new Probe(c.CurrentTime.TotalSeconds, c.HeroMember.Health.Current, c.ExternalHealing!.RestoreDue?.TotalSeconds)));
            }
        }).Run(Duration, iterations: 1, degreeOfParallelism: 1, fight: TankFights.Options(interval, deaths), rollTypicalFight: true);
        return (result, read);
    }

    private static void At(SimulationContext ctx, double seconds, Action<SimulationContext> act) => ctx.ScheduleAt(SimTime.FromSeconds(seconds), act);

    private static void Hit(SimulationContext ctx, double seconds, double amount, int id = 11, string name = "Strike") =>
        At(ctx, seconds, c => IncomingFights.Hit(c, c.HeroMember, id, name, amount));

    [Fact]
    public void Three_Hits_Inside_One_Interval_Have_One_Restore_An_Interval_After_The_First()
    {
        var (result, probes) = Fight((ctx, _, _) =>
        {
            Hit(ctx, 2.2, 1000);
            Hit(ctx, 2.5, 2000);
            Hit(ctx, 2.8, 3000);
        }, [2.1, 2.3, 3.1, 3.3]);

        Assert.Equal(new Probe(2.1, Max, null), probes[0]);
        Assert.Equal(new Probe(2.3, Max - 1000, 3.2), probes[1]);
        Assert.Equal(new Probe(3.1, Max - 6000, 3.2), probes[2]);
        Assert.Equal(new Probe(3.3, Max, null), probes[3]);
        // 6000 over the fight's 10 s.
        Assert.Equal(600, result.MeanExternalHealingRequired!.Value, 9);
        Assert.Equal(600 / Max, result.MeanExternalHealingRequiredShare!.Value, 12);
        Assert.Equal(1.0, result.ExternalHealingInterval);
        Assert.Equal(["Strike"], result.DamageTaken!.Select(r => r.Name));
        Assert.Equal(6000, result.DamageTaken![0].Amount, 9);
        // The restore is no heal of the hero's, and the health timeline has it.
        Assert.Null(result.Healing);
        Assert.Equal((Max - 6000) / Max, result.HealthTimeline!.Mean[3], 12);
        Assert.Equal(1.0, result.HealthTimeline.Mean[4], 12);
        // The timeline has each hit at its second.
        Assert.Equal([0, 0, 6000, 0, 0, 0, 0, 0, 0, 0], result.ExternalHealingTimeline!);
    }

    [Fact]
    public void A_Later_Hit_Makes_A_Second_Restore()
    {
        var (result, probes) = Fight((ctx, _, _) =>
        {
            Hit(ctx, 2.0, 1000);
            Hit(ctx, 5.0, 500);
        }, [3.1, 5.5, 6.1]);

        Assert.Equal(new Probe(3.1, Max, null), probes[0]);
        Assert.Equal(new Probe(5.5, Max - 500, 6.0), probes[1]);
        Assert.Equal(new Probe(6.1, Max, null), probes[2]);
        Assert.Equal(150, result.MeanExternalHealingRequired!.Value, 9);
    }

    [Fact]
    public void A_Self_Heal_Before_The_Restore_Lowers_The_Number_By_The_Health_It_Restores()
    {
        var (result, probes) = Fight((ctx, heal, _) =>
        {
            Hit(ctx, 2.0, 3000);
            At(ctx, 2.5, c => heal.HealAmount(c, c.HeroMember, 1000));
        }, [2.6]);

        Assert.Equal(new Probe(2.6, Max - 2000, 3.0), probes[0]);
        // 3000 taken less the 1000 restored.
        Assert.Equal(200, result.MeanExternalHealingRequired!.Value, 9);
        var row = result.Healing!.Single();
        Assert.Equal((1000.0, 0.0), (row.HeroAmount, row.HeroOverheal));
        Assert.Equal([0, 0, 2000, 0, 0, 0, 0, 0, 0, 0], result.ExternalHealingTimeline!);
    }

    [Fact]
    public void A_Self_Heal_On_A_Full_Hero_Lowers_Nothing()
    {
        var (result, _) = Fight((ctx, heal, _) =>
        {
            At(ctx, 1.0, c => heal.HealAmount(c, c.HeroMember, 1000));
            Hit(ctx, 2.0, 3000);
            // After the restore at 3 s.
            At(ctx, 3.5, c => heal.HealAmount(c, c.HeroMember, 1000));
        }, []);

        Assert.Equal(300, result.MeanExternalHealingRequired!.Value, 9);
        var row = result.Healing!.Single();
        Assert.Equal((0.0, 2000.0), (row.HeroAmount, row.HeroOverheal));
    }

    [Fact]
    public void An_Absorb_Takes_Its_Part_Out_Of_The_Number()
    {
        var (result, probes) = Fight((ctx, heal, _) =>
        {
            At(ctx, 1.0, c => c.ApplyAbsorb(c.HeroMember, c.Player, 77, 400, 10, 1.0, heal));
            Hit(ctx, 2.0, 1000);
        }, [2.1]);

        // The absorb's share of 400 spares 800 of the hit of 1000.
        Assert.Equal(new Probe(2.1, Max - 200, 3.0), probes[0]);
        Assert.Equal(20, result.MeanExternalHealingRequired!.Value, 9);
        Assert.Equal(400, result.DamageTaken![0].Absorbed, 9);
    }

    [Theory]
    // Hit 5000 at 1 s, a self-heal of 2000 at 2.5 s, hit 1000 at 3.5 s. At 1 s the restore at 2 s comes first and the heal is
    // overhealing: 6000. At 3 s the heal restores 2000 before the restore at 4 s: 5000 - 2000 + 1000.
    [InlineData(1.0, 6000)]
    [InlineData(3.0, 4000)]
    public void The_Interval_Decides_The_Missing_Health_A_Self_Heal_Restores(double interval, double external)
    {
        var (result, _) = Fight((ctx, heal, _) =>
        {
            Hit(ctx, 1.0, 5000);
            At(ctx, 2.5, c => heal.HealAmount(c, c.HeroMember, 2000));
            Hit(ctx, 3.5, 1000);
        }, [], interval);

        Assert.Equal(external / 10, result.MeanExternalHealingRequired!.Value, 9);
        Assert.Equal(interval, result.ExternalHealingInterval);
    }

    [Theory]
    // Two hits of 39,000 inside one interval: the second is more than the 1000 a hero of 40,000 has left, and more than the
    // 21,000 a hero of 60,000 has left; a hero of 80,000 keeps 2000. Every hit counts whole.
    [InlineData(40_000, 1)]
    [InlineData(60_000, 1)]
    [InlineData(80_000, 0)]
    public void A_Hit_Of_More_Than_The_Heros_Health_Is_A_Death_And_Full_Health_Again(double maxHealth, int deaths)
    {
        var (result, probes) = Fight((ctx, _, _) =>
        {
            Hit(ctx, 2.0, 39_000);
            Hit(ctx, 2.5, 39_000, 12, "Blast");
        }, [2.6, 3.1], maxHealth: maxHealth);

        Assert.Equal(78_000 / 10.0, result.MeanExternalHealingRequired!.Value, 9);
        Assert.Equal(deaths, result.Deaths!.Deaths);
        Assert.Equal(0, result.Deaths.SecondsDead);
        if (deaths == 1)
        {
            // Full again at once, and the restore due is gone.
            Assert.Equal(new Probe(2.6, maxHealth, null), probes[0]);
            Assert.Equal(2.5, result.Deaths.FirstDeathTime!.Value, 9);
            Assert.Equal([("Blast", 12, 1.0)], result.Deaths.ByAbility.Select(c => (c.Name, c.Id, c.Deaths)));
            var death = Assert.Single(result.DeathEvents!);
            Assert.Equal((2.5, "Blast", 12), (death.Time, death.Name, death.Id));
        }
        else
        {
            Assert.Equal(new Probe(2.6, 2000, 3.0), probes[0]);
            Assert.Empty(result.Deaths.ByAbility);
            Assert.Null(result.DeathEvents);
        }
        Assert.Equal(new Probe(3.1, maxHealth, null), probes[1]);
    }

    [Fact]
    public void After_A_Death_The_Fight_Goes_On_With_The_Heros_Auras_And_Casts()
    {
        double castsAfter = 0;
        bool dead = true;
        var result = TankFights.Simulator(40_000, (ctx, _, _) =>
        {
            ctx.Player.OnCastStarted += (_, _, now) => { if (now.TotalSeconds > 2.5) castsAfter++; };
            Hit(ctx, 2.0, 39_000);
            Hit(ctx, 2.5, 39_000);
            At(ctx, 2.6, c => dead = c.HeroMember.Health.IsDead);
        }).Run(Duration, iterations: 1, degreeOfParallelism: 1, fight: TankFights.Options(1.0));

        Assert.Equal(1, result.Deaths!.Deaths);
        Assert.False(dead);
        Assert.True(castsAfter > 0);
    }

    [Fact]
    public void With_No_Deaths_Health_Stops_At_1_And_The_Restore_Comes()
    {
        var (result, probes) = Fight((ctx, _, _) =>
        {
            Hit(ctx, 2.0, 39_000);
            Hit(ctx, 2.5, 39_000);
        }, [2.6, 3.1], maxHealth: 40_000, deaths: false);

        Assert.Equal(new Probe(2.6, 1, 3.0), probes[0]);
        Assert.Equal(new Probe(3.1, 40_000, null), probes[1]);
        Assert.Equal(0, result.Deaths!.Deaths);
        Assert.Equal(7800, result.MeanExternalHealingRequired!.Value, 9);
    }

    [Fact]
    public void A_Healers_Sim_And_A_Dps_Heros_Sim_Have_Each_New_Member_Null()
    {
        var incoming = new FightOptions { IncomingDamage = true, Enemy = TankFights.NoCreature };
        var healer = new MonteCarloSimulator(() => BuildHeroes.Create("Vigour"), AplParser.ParseScript(""))
            .Run(Duration, iterations: 2, degreeOfParallelism: 1, fight: incoming);
        var dps = IncomingFights.Simulator((ctx, _, _) => IncomingFights.Hit(ctx, ctx.HeroMember, 11, "Strike", 1000))
            .Run(Duration, iterations: 2, degreeOfParallelism: 1, fight: incoming);
        Assert.Equal(Role.Healer, GameHeroData.ByName("Vigour")!.Role);
        Assert.NotNull(dps.MeanDtps);
        foreach (var result in new[] { healer, dps })
        {
            Assert.Null(result.MeanExternalHealingRequired);
            Assert.Null(result.MeanExternalHealingRequiredShare);
            Assert.Null(result.ExternalHealingRequiredStandardDeviation);
            Assert.Null(result.ExternalHealingRequiredShareStandardDeviation);
            Assert.Null(result.ExternalHealingTimeline);
            Assert.Null(result.ExternalHealingInterval);
        }
    }

    [Fact]
    public void The_Standard_Deviation_Is_Over_The_Fights()
    {
        var result = TankFights.Simulator(Max, TankFights.Rolled(Max), scripted: false)
            .Run(Duration, iterations: 20, degreeOfParallelism: 1, fight: TankFights.Options(1.0));
        Assert.True(result.ExternalHealingRequiredStandardDeviation > 0);
        Assert.Equal(result.ExternalHealingRequiredStandardDeviation!.Value / Max, result.ExternalHealingRequiredShareStandardDeviation!.Value, 12);
    }

    [Fact]
    public void The_Setting_Round_Trips_Through_Its_Text()
    {
        var sim = SimProfile.Parse("helena=\"x\"\nincoming_damage=true\nexternal_healing_interval=1.5\n");
        Assert.Equal(1.5, sim.Settings.ExternalHealingInterval);
        Assert.Equal(1.5, sim.Settings.Fight.ExternalHealingInterval);
        Assert.Contains("external_healing_interval=1.5", sim.Format());
        Assert.Equal(sim.Settings, SimProfile.Parse(sim.Format()).Settings);
        Assert.Contains(SimProfile.ExternalHealingInterval, SimProfile.SettingNames);

        var none = SimProfile.Parse("helena=\"x\"\nincoming_damage=true\n");
        Assert.Equal(ExternalHealing.DefaultInterval, none.Settings.ExternalHealingInterval);
        Assert.DoesNotContain(SimProfile.ExternalHealingInterval, none.Format());
        // Combat logs: the median of six tank slices (tools/measure-external-healing-interval.cs).
        Assert.Equal(0.171, ExternalHealing.DefaultInterval);

        Assert.Single(SimProfile.Problems("helena=\"x\"\nexternal_healing_interval=0\n"));
    }

    [Fact]
    public void A_Tanks_Sim_To_A_Target_Error_Of_1_Ends_With_A_Margin_Of_1_Percent_Or_Less()
    {
        // A Helena of geared stats with her default list, against the Tanking Dummy.
        string text = "helena=\"Tank\"\nprimary_stat=150\nstamina=356\narmor=1855\ncrit_rating=51\nhaste_rating=191\nexpertise_rating=92\n"
            + "incoming_damage=true\ntarget_error=1\nthreads=4\nduration=120\n"
            + DefaultActionLists.Read("Helena", DefaultActionLists.Names("Helena")[0]);
        var sim = SimProfile.Parse(text);
        var result = new LocalSimEngine().SimulateAsync(sim.Profile, sim.Settings).Result;

        Assert.NotNull(result.MeanExternalHealingRequired);
        Assert.True(result.Iterations < SimProfile.DefaultTargetErrorIterations);
        Assert.True(result.MarginPercent <= 1, $"margin {result.MarginPercent}");
        // The margin is of external healing required: 1.96 standard errors over its mean.
        double margin = 1.96 * result.ExternalHealingRequiredStandardDeviation!.Value / Math.Sqrt(result.Iterations)
            / Math.Max(result.MeanExternalHealingRequired!.Value, 0.01 * result.MeanUnmitigatedDtps!.Value) * 100;
        Assert.Equal(margin, result.MarginPercent, 9);
    }

    [Fact]
    public void A_Tanks_Sim_With_Every_Hit_Absorbed_Ends_At_Its_Margin()
    {
        var result = TankFights.Simulator(Max, (ctx, heal, _) =>
        {
            At(ctx, 0.1, c => c.ApplyAbsorb(c.HeroMember, c.Player, 77, 1e12, 100, 1.0, heal));
            for (int i = 1; i < 10; i++) At(ctx, i, c => IncomingFights.Hit(c, c.HeroMember, 11, "Strike", 1000 * c.Outcomes.RollIncomingSpread(0.2, c)));
        }, scripted: false).Run(Duration, iterations: 10_000, degreeOfParallelism: 4, fight: TankFights.Options(), targetError: 1);

        Assert.Equal(0, result.MeanExternalHealingRequired);
        Assert.True(result.MeanUnmitigatedDtps > 0);
        Assert.Equal(DpsMoments.TargetErrorMinimumFights, result.Iterations);
        Assert.Equal(0, SimResult.From(result).MarginPercent);
    }

    [Fact]
    public void Target_Error_Moments_Have_A_Floor_Of_1_Percent_Of_The_Unmitigated_Damage_Taken()
    {
        // 100 fights of mean 0 and standard deviation 10, 50,000 unmitigated over 1000 s: a floor of 0.5 a second.
        var moments = new TargetErrorMoments(new DpsMoments(100, 0, 100 * 100), 50_000, 1000);
        Assert.Equal(0.5, moments.MarginFloor, 12);
        Assert.Equal(1.96 * 10 / 10 / 0.5 * 100, moments.MarginPercent, 9);
        // DPS has no floor: the margin of DpsMoments.
        var dps = new DpsMoments(100, 400, 100 * 400);
        Assert.Equal(dps.MarginPercent, ((TargetErrorMoments)dps).MarginPercent);
        var merged = moments.Merge(new TargetErrorMoments(new DpsMoments(100, 0, 100 * 100), 50_000, 1000));
        Assert.Equal((200L, 100_000.0, 2000.0), (merged.Fights.Count, merged.UnmitigatedDamage, merged.Seconds));
    }

    [Fact]
    public void The_Text_Summary_Has_The_External_Healing_Lines()
    {
        var (result, _) = Fight((ctx, _, _) => Hit(ctx, 2.0, 1000), []);
        string text = Cli.TextSummary.Format(SimResult.From(result));
        var lines = text.Split(Environment.NewLine).Select(l => System.Text.RegularExpressions.Regex.Replace(l.Trim(), " +", " ")).ToList();

        Assert.Contains("External healing required 100.0", lines);
        Assert.Contains("External healing of max health 0.20% a second", lines);
        Assert.Contains("External healing interval 1 s", lines);
        string dps = Cli.TextSummary.Format(SimResult.From(IncomingFights.Simulator((_, _, _) => { }).Run(Duration, 1, degreeOfParallelism: 1)));
        Assert.DoesNotContain("External healing", dps);
    }
}
