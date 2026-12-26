using FellowshipSim.Core.APL;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Import;
using FellowshipSim.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class ExternalHealingTests
{
    private const double Max = 50_000;
    private static readonly SimTime Duration = SimTime.FromSeconds(10);

    private sealed record Probe(double At, double Health, bool Dead);

    private readonly record struct FightRun(MonteCarloResult Result, List<Probe> Probes);

    private sealed class FixedLanding(IOutcomeSource inner, double share) : OutcomeSourceDecorator(inner)
    {
        public override double RollDeathPrevention(double lowest, double highest, SimulationContext ctx) => share;
    }

    private static FightRun Fight(Action<SimulationContext, IncomingFights.TestHeal, ScriptedIncomingHits?> script,
        double[] probes, double? landing = 0.5, bool deaths = true)
    {
        var read = new List<Probe>();
        var result = TankFights.Simulator(Max, (ctx, heal, hits) =>
        {
            if (landing is { } share) ctx.Outcomes = new FixedLanding(ctx.Outcomes, share);
            script(ctx, heal, hits);
            foreach (var at in probes)
            {
                ctx.ScheduleAt(SimTime.FromSeconds(at), c =>
                    read.Add(new Probe(c.CurrentTime.TotalSeconds, c.HeroMember.Health.Current, c.HeroMember.Health.IsDead)));
            }
        }).Run(Duration, iterations: 1, degreeOfParallelism: 1, fight: TankFights.Options(deaths), rollTypicalFight: true, seeds: FightSeeds.Of(1));
        return new FightRun(result, read);
    }

    private static void At(SimulationContext ctx, double seconds, Action<SimulationContext> act) => ctx.ScheduleAt(SimTime.FromSeconds(seconds), act);

    private static void Hit(SimulationContext ctx, double seconds, double amount, int id = 11, string name = "Strike") =>
        At(ctx, seconds, c => IncomingFights.Hit(c, c.HeroMember, id, name, amount));

    private static void KindHit(SimulationContext ctx, double seconds, double amount, IncomingHitKind kind) =>
        At(ctx, seconds, c => c.DealDamageTo(c.HeroMember,
            new IncomingHit(c.AllEnemies[0], DamagePattern.AbilityId, kind.Name, amount, kind.School, EffectCalculationFlags.None, Kind: kind)));

    [Fact]
    public void The_Landing_Share_Is_From_30_To_70_Percent()
    {
        Assert.Equal(0.30, ExternalHealing.LowestLandingShare);
        Assert.Equal(0.70, ExternalHealing.HighestLandingShare);
    }

    [Fact]
    public void The_Boss_Mechanics_Of_The_Default_Pattern_Are_Its_Unavoidable_Boss_Hits_On_The_Tank()
    {
        Assert.Equal([DamagePatternDefaults.BossPhysicalTankBuster, DamagePatternDefaults.BossTankBuster, DamagePatternDefaults.BossSpellOnTank],
            DamagePatternDefaults.Hits.Where(ExternalHealing.IsBossMechanic));
    }

    [Fact]
    public void Before_A_Boss_Mechanic_The_Tank_Is_Healed_To_Full_And_The_Heal_Is_External_Healing()
    {
        var (result, probes) = Fight((ctx, _, _) =>
        {
            Hit(ctx, 1.0, 10_000);
            KindHit(ctx, 2.0, 5_000, DamagePatternDefaults.BossSpellOnTank);
            KindHit(ctx, 3.0, 5_000, DamagePatternDefaults.BossAutoAttack);
            KindHit(ctx, 4.0, 5_000, DamagePatternDefaults.TrashSpellOnTank);
            KindHit(ctx, 5.0, 5_000, DamagePatternDefaults.BossPhysicalTankBuster);
        }, [1.5, 2.1, 3.1, 4.1, 5.1]);

        Assert.Equal([Max - 10_000, Max - 5_000, Max - 10_000, Max - 15_000, Max - 5_000], probes.Take(5).Select(p => p.Health));
        Assert.Equal((10_000 + 15_000) / 10.0, result.MeanExternalHealingRequired!.Value, 6);
        var timeline = result.ExternalHealingTimeline!;
        Assert.Equal(10_000, timeline[2], 6);
        Assert.Equal(15_000, timeline[5], 6);
        Assert.Null(result.Healing);
        Assert.Equal(0, result.Deaths!.Deaths);
    }

    [Fact]
    public void A_Hit_That_Would_Kill_The_Tank_Leaves_It_At_The_Rolled_Share_And_Counts_The_Heal()
    {
        var (result, probes) = Fight((ctx, _, _) =>
        {
            Hit(ctx, 2.0, 30_000);
            Hit(ctx, 2.5, 30_000);
        }, [2.1, 2.6, 9.0]);

        Assert.Equal(new Probe(2.1, 20_000, false), probes[0]);
        Assert.Equal(new Probe(2.6, 25_000, false), probes[1]);
        Assert.Equal(new Probe(9.0, 25_000, false), probes[2]);
        Assert.Equal(35_000 / 10.0, result.MeanExternalHealingRequired!.Value, 6);
        Assert.Equal(35_000 / 60_000.0, result.MeanExternalHealingRequiredShare!.Value, 12);
        Assert.Equal(0, result.Deaths!.Deaths);
        var timeline = result.ExternalHealingTimeline!;
        Assert.Equal(35_000, timeline[2], 6);
        Assert.Equal(35_000, timeline.Sum(), 6);
    }

    [Fact]
    public void A_Tank_Gets_No_Other_External_Healing_And_Its_Own_Heals_Restore_Missing_Health()
    {
        var (result, probes) = Fight((ctx, heal, _) =>
        {
            Hit(ctx, 2.0, 30_000);
            At(ctx, 3.0, c => heal.HealAmount(c, c.HeroMember, 1000));
        }, [2.5, 9.0]);

        Assert.Equal(new Probe(2.5, 20_000, false), probes[0]);
        Assert.Equal(new Probe(9.0, 21_000, false), probes[1]);
        Assert.Equal(0, result.MeanExternalHealingRequired);
        Assert.Equal(0, result.MeanExternalHealingRequiredShare);
        var row = result.Healing!.Single();
        Assert.Equal(1000.0, row.HeroAmount);
        Assert.Equal(0.0, row.HeroOverheal);
    }

    [Fact]
    public void The_Landing_Roll_Is_Inside_The_Range()
    {
        var (_, probes) = Fight((ctx, _, _) => Hit(ctx, 2.0, 80_000), [2.1], landing: null);

        Assert.InRange(probes[0].Health, 0.30 * Max, 0.70 * Max);
    }

    [Fact]
    public void A_Lethal_Boss_Mechanic_With_A_Ready_Defensive_That_Would_Have_Saved_The_Tank_Is_A_Death_And_The_Tank_Returns_At_Full_Health()
    {
        var (result, probes) = Fight((ctx, _, _) =>
        {
            Hit(ctx, 1.0, 10_000);
            KindHit(ctx, 2.0, Max, DamagePatternDefaults.BossTankBuster);
            KindHit(ctx, 5.0, Max, DamagePatternDefaults.BossTankBuster);
            Hit(ctx, 7.0, 10_000);
        }, [2.1, 7.1]);

        Assert.Equal(new Probe(2.1, Max, false), probes[0]);
        Assert.Equal(new Probe(7.1, Max - 10_000, false), probes[1]);
        Assert.Equal(2, result.Deaths!.Deaths);
        Assert.Equal(2.0, result.Deaths.FirstDeathTime!.Value, 9);
        Assert.Equal(0.0, result.Deaths.SecondsDead, 6);
        Assert.Equal([new DeathCauseReport(DamagePatternDefaults.BossTankBuster.Name, 0, 2.0)], result.Deaths.ByAbility);
        Assert.Equal([new DeathCauseReport("Grand Melee", 1465, 2.0)], result.Tank!.MissedDefensives);
        Assert.Equal(0, result.Tank.LethalTankBusters);
        Assert.Equal(10_000 / 10.0, result.MeanExternalHealingRequired!.Value, 6);
        Assert.Null(result.Healing);
    }

    [Fact]
    public void Helenas_Defensives_From_The_Game_Data_Are_Grand_Melee_And_Shield_Slam()
    {
        Assert.Equal(0.8, GameDefensives.ByAbility[1465].MultiplierOn(DamageSchool.Magic), 9);
        Assert.Equal(1.0, GameDefensives.ByAbility[1465].MultiplierOn(DamageSchool.Physical), 9);
        Assert.True(GameDefensives.ByAbility[977].Absorbs);
        Assert.Equal(0.65, GameDefensives.ByAbility[1122].MultiplierOn(DamageSchool.Physical), 9);
        Assert.False(GameDefensives.ByAbility.ContainsKey(1952));
    }

    [Fact]
    public void The_Spirit_Defensives_From_The_Game_Data_Are_Siegebreaker_And_Decree_Of_The_Sun()
    {
        Assert.Equal(0.75, GameDefensives.ByAbility[1515].MultiplierOn(DamageSchool.Physical), 9);
        Assert.Equal(0.0, GameDefensives.ByAbility[1853].MultiplierOn(DamageSchool.Magic), 9);
    }

    private static void SetSpirit(SimulationContext ctx, double points) =>
        ((Hero)ctx.HeroMember.Actor).Resources.Get(Hero.SpiritPoints).Current = points;

    [Fact]
    public void Siegebreaker_Below_Its_Spirit_Cost_Is_No_Ready_Defensive()
    {
        var (result, _) = Fight((ctx, _, _) =>
        {
            At(ctx, 1.9, c => SetSpirit(c, 99));
            KindHit(ctx, 2.0, Max, DamagePatternDefaults.BossPhysicalTankBuster);
        }, []);

        Assert.Equal(0, result.Deaths!.Deaths);
        Assert.Equal(1, result.Tank!.LethalTankBusters);
    }

    [Fact]
    public void Siegebreaker_At_Its_Spirit_Cost_Is_A_Missed_Defensive()
    {
        var (result, _) = Fight((ctx, _, _) =>
        {
            At(ctx, 1.9, c => SetSpirit(c, 100));
            KindHit(ctx, 2.0, Max, DamagePatternDefaults.BossPhysicalTankBuster);
        }, []);

        Assert.Equal(1, result.Deaths!.Deaths);
        Assert.Equal([new DeathCauseReport("Siegebreaker", 1515, 1.0)], result.Tank!.MissedDefensives);
    }

    private static void SlamReadyAndHit(SimulationContext ctx, bool empowered)
    {
        var helena = (Core.Heroes.Helena.Helena)ctx.HeroMember.Actor;
        var slam = helena.GetAbility<Core.Heroes.Helena.Abilities.ShieldSlam>()!;
        SetSpirit(ctx, 0);
        helena.CooldownOf(slam).ResetAll();
        if (empowered) helena.Auras.Apply(Core.Heroes.Helena.Abilities.HoldTheLine.Empowered, ctx.CurrentTime);
        else helena.Auras.Remove(Core.Heroes.Helena.Abilities.HoldTheLine.Empowered, ctx.CurrentTime);
        var barrier = helena.GetAbility<Core.Heroes.Helena.Abilities.HoldTheLine>()!.BarrierDamage(ctx.CurrentTime);
        ctx.DealDamageTo(ctx.HeroMember, new IncomingHit(ctx.AllEnemies[0], DamagePattern.AbilityId, DamagePatternDefaults.BossPhysicalTankBuster.Name,
            ctx.HeroMember.Health.Current + barrier / 2, DamageSchool.Physical, EffectCalculationFlags.None, Kind: DamagePatternDefaults.BossPhysicalTankBuster));
    }

    [Fact]
    public void Shield_Slam_With_Empowered_Shield_Slam_Up_Is_A_Missed_Defensive_By_Its_Barrier()
    {
        var (result, _) = Fight((ctx, _, _) => At(ctx, 2.0, c => SlamReadyAndHit(c, empowered: true)), []);

        Assert.Equal([new DeathCauseReport("Shield Slam", 977, 1.0)], result.Tank!.MissedDefensives);
    }

    [Fact]
    public void Shield_Slam_Without_Empowered_Shield_Slam_Is_No_Defensive()
    {
        var (result, _) = Fight((ctx, _, _) => At(ctx, 2.0, c => SlamReadyAndHit(c, empowered: false)), []);

        Assert.Empty(result.Tank!.MissedDefensives!);
        Assert.Equal(1, result.Tank.LethalTankBusters);
    }

    [Fact]
    public void Twin_Souls_Bulwark_Leaves_Meiko_No_Damage_While_Its_Sibling_Stands()
    {
        var meiko = (Core.Heroes.Meiko.Meiko)HeroImporter.Import(new CharacterBuild { Hero = "Meiko" });
        var bulwark = meiko.GetAbility<Core.Heroes.Meiko.Abilities.TwinSoulsBulwark>()!;

        Assert.False(bulwark.DefensiveUp(SimTime.Zero));
        Assert.Equal(0.0, bulwark.DamageUnder(Max, null!));
    }

    [Fact]
    public void A_Lethal_Boss_Mechanic_No_Ready_Defensive_Would_Have_Survived_Is_Rescued_And_Counted()
    {
        var (result, probes) = Fight((ctx, _, _) =>
        {
            KindHit(ctx, 2.0, Max * 2, DamagePatternDefaults.BossTankBuster);
            KindHit(ctx, 4.0, Max, DamagePatternDefaults.BossPhysicalTankBuster);
        }, [2.1, 4.1]);

        Assert.Equal([25_000.0, 25_000], probes.Take(2).Select(p => p.Health));
        Assert.Equal(0, result.Deaths!.Deaths);
        Assert.Equal(2, result.Tank!.LethalTankBusters);
        Assert.Equal([new DeathCauseReport(DamagePatternDefaults.BossTankBuster.Name, 0, 1.0), new DeathCauseReport(DamagePatternDefaults.BossPhysicalTankBuster.Name, 0, 1.0)],
            result.Tank.LethalTankBustersByAbility);
        Assert.Empty(result.Tank.MissedDefensives!);
        Assert.Equal((Max * 2 - 25_000 + 25_000 + Max - 25_000) / 10, result.MeanExternalHealingRequired!.Value, 6);
    }

    [Fact]
    public void A_Lethal_Boss_Mechanic_With_The_Defensive_Up_Is_Rescued()
    {
        var (result, _) = Fight((ctx, _, _) =>
        {
            At(ctx, 1.0, c => c.HeroMember.Actor.Auras.Apply(Core.Heroes.Helena.Abilities.GrandMelee.FriendlyAura, c.CurrentTime));
            KindHit(ctx, 2.0, Max, DamagePatternDefaults.BossTankBuster);
        }, []);

        Assert.Equal(0, result.Deaths!.Deaths);
        Assert.Equal(1, result.Tank!.LethalTankBusters);
    }

    [Fact]
    public void The_Heal_Before_A_Boss_Mechanic_Is_Another_Sources_Heal_That_Empties_The_Unhealed_Pool()
    {
        var (result, _) = Fight((ctx, heal, _) =>
        {
            Hit(ctx, 1.0, 10_000);
            KindHit(ctx, 2.0, 5_000, DamagePatternDefaults.BossSpellOnTank);
            At(ctx, 3.0, c => heal.HealAmount(c, c.HeroMember, 8_000));
        }, []);

        Assert.Equal(5_000 / 10.0, result.Dtps!.SelfHealingDeducted, 6);
        Assert.Equal((10_000 + 5_000 - 5_000) / 10.0, result.Dtps.Ehrps, 6);
    }

    [Fact]
    public void A_Boss_Mechanic_Under_Max_Health_Lands_On_Full_Health_And_Any_Other_Kind_Is_Healed()
    {
        var (result, probes) = Fight((ctx, _, _) =>
        {
            Hit(ctx, 1.0, 30_000);
            KindHit(ctx, 2.0, 30_000, DamagePatternDefaults.BossTankBuster);
            KindHit(ctx, 3.0, Max * 2, DamagePatternDefaults.TrashSpellOnTank);
            KindHit(ctx, 4.0, Max * 2, DamagePatternDefaults.BossAutoAttack);
        }, [2.1, 3.1, 4.1]);

        Assert.Equal([20_000.0, 25_000, 25_000], probes.Take(3).Select(p => p.Health));
        Assert.Equal(0, result.Deaths!.Deaths);
        Assert.Equal((30_000 + 105_000 + Max * 2) / 10, result.MeanExternalHealingRequired!.Value, 6);
    }

    [Fact]
    public void With_No_Deaths_A_Boss_Mechanic_One_Shot_Is_Healed_Too()
    {
        var (result, probes) = Fight((ctx, _, _) => KindHit(ctx, 2.0, Max, DamagePatternDefaults.BossTankBuster), [2.1], deaths: false);

        Assert.Equal(new Probe(2.1, 25_000, false), probes[0]);
        Assert.Equal(1, result.Tank!.LethalTankBusters);
        Assert.Equal(0, result.Deaths!.Deaths);
        Assert.Equal(Max / 2 / 10, result.MeanExternalHealingRequired!.Value, 6);
    }

    [Fact]
    public void A_Healers_Sim_And_A_Dps_Heros_Sim_Have_Each_New_Member_Null()
    {
        var incoming = new FightOptions { IncomingDamage = true, Pattern = TankFights.NoHits };
        var healer = new MonteCarloSimulator(() => HeroImporter.Import(new CharacterBuild { Hero = "Vigour" }), AplParser.ParseScript(""))
            .Run(Duration, iterations: 2, degreeOfParallelism: 1, fight: incoming, seeds: FightSeeds.Of(1));
        var dps = IncomingFights.Simulator((ctx, _, _) => IncomingFights.Hit(ctx, ctx.HeroMember, 11, "Strike", 1000))
            .Run(Duration, iterations: 2, degreeOfParallelism: 1, fight: incoming, seeds: FightSeeds.Of(1));
        Assert.Equal(Role.Healer, GameHeroData.ByName("Vigour")!.Role);
        Assert.NotNull(dps.MeanDtps);
        Assert.Null(dps.HealingDeficit);
        Assert.Equal(0, healer.HealingDeficit!.PerSecond);
        foreach (var result in new[] { healer, dps })
        {
            Assert.Null(result.MeanExternalHealingRequired);
            Assert.Null(result.MeanExternalHealingRequiredShare);
            Assert.Null(result.ExternalHealingRequiredStandardDeviation);
            Assert.Null(result.ExternalHealingRequiredShareStandardDeviation);
            Assert.Null(result.ExternalHealingTimeline);
        }
    }

    [Fact]
    public void The_Standard_Deviation_Is_Over_The_Fights()
    {
        var result = TankFights.Simulator(Max, TankFights.Rolled(Max), scripted: false)
            .Run(Duration, iterations: 20, degreeOfParallelism: 1, fight: TankFights.Options(), seeds: FightSeeds.Of(1));
        Assert.True(result.MeanExternalHealingRequired > 0);
        Assert.True(result.ExternalHealingRequiredStandardDeviation > 0);
        Assert.True(result.ExternalHealingRequiredShareStandardDeviation > 0);
    }

    [Fact]
    public void A_Tanks_Sim_To_A_Target_Error_Of_1_Ends_With_A_Margin_Of_1_Percent_Or_Less()
    {
        var text = "helena=\"Tank\"\nprimary_stat=150\nstamina=356\narmor=1855\ncrit_rating=51\nhaste_rating=191\nexpertise_rating=92\n"
            + "incoming_damage=true\ntarget_error=1\nthreads=4\nduration=120\n"
            + DefaultActionLists.Read("Helena", DefaultActionLists.Names("Helena")[0]);
        var sim = SimProfile.Parse(text);
        var result = new LocalSimEngine().SimulateAsync(sim.Profile, sim.Settings).Result;

        Assert.NotNull(result.MeanExternalHealingRequired);
        Assert.True(result.Iterations < SimProfile.DefaultTargetErrorIterations);
        Assert.True(result.MarginPercent <= 1, $"margin {result.MarginPercent}");
        var margin = 1.96 * result.Dtps!.EhrpsStandardDeviation!.Value / Math.Sqrt(result.Iterations)
            / Math.Max(result.Dtps.Ehrps, 0.01 * result.MeanUnmitigatedDtps!.Value) * 100;
        Assert.Equal(margin, result.MarginPercent, 9);
    }

    [Fact]
    public void A_Tanks_Sim_With_No_Death_Prevention_Heal_Ends_At_Its_Ehrps_Margin()
    {
        var result = TankFights.Simulator(Max, (ctx, _, _) =>
        {
            for (var i = 1; i < 10; i++) At(ctx, i, c => IncomingFights.Hit(c, c.HeroMember, 11, "Strike", 1000 * c.Outcomes.RollIncomingSpread(0.2, c)));
        }, scripted: false).Run(Duration, iterations: 10_000, degreeOfParallelism: 4, fight: TankFights.Options(), targetError: 1, seeds: FightSeeds.Of(1));
        var sim = SimResult.From(result);

        Assert.Equal(0, result.MeanExternalHealingRequired);
        Assert.True(result.Dtps!.Ehrps > 0);
        Assert.Equal(DpsMoments.TargetErrorMinimumFights, result.Iterations);
        Assert.InRange(sim.MarginPercent, double.Epsilon, 1.0);
        Assert.Equal(1.96 * result.Dtps.EhrpsStandardDeviation!.Value / 10 / result.Dtps.Ehrps * 100, sim.MarginPercent, 9);
    }

    [Fact]
    public void Target_Error_Moments_Have_A_Floor_Of_1_Percent_Of_The_Unmitigated_Damage_Taken()
    {
        var moments = new TargetErrorMoments(new DpsMoments(100, 0, 100 * 100), 50_000, 1000);
        Assert.Equal(0.5, moments.MarginFloor, 12);
        Assert.Equal(1.96 * 10 / 10 / 0.5 * 100, moments.MarginPercent, 9);
        var dps = new DpsMoments(100, 400, 100 * 400);
        Assert.Equal(dps.MarginPercent, ((TargetErrorMoments)dps).MarginPercent);
        var merged = moments.Merge(new TargetErrorMoments(new DpsMoments(100, 0, 100 * 100), 50_000, 1000));
        Assert.Equal(200L, merged.Fights.Count);
        Assert.Equal(100_000.0, merged.UnmitigatedDamage);
        Assert.Equal(2000.0, merged.Seconds);
    }

    [Fact]
    public void The_Text_Summary_Has_The_External_Healing_Lines()
    {
        var (result, _) = Fight((ctx, _, _) => Hit(ctx, 2.0, Max * 1.5), []);
        var text = Cli.TextSummary.Format(SimResult.From(result));
        var lines = text.Split(Environment.NewLine).Select(l => System.Text.RegularExpressions.Regex.Replace(l.Trim(), " +", " ")).ToList();

        Assert.Contains("Death-prevention healing 5,000.0", lines);
        Assert.Contains("EHRPS 7,500.0", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("External healing interval"));
        var dps = Cli.TextSummary.Format(SimResult.From(IncomingFights.Simulator((_, _, _) => { }).Run(Duration, 1, degreeOfParallelism: 1, seeds: FightSeeds.Of(1))));
        Assert.DoesNotContain("External healing", dps);
    }
}
