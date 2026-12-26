using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Import;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class FellowshipLogsDtpsTests
{
    private const double WasortSeconds = 814.703;

    private static DtpsTotals Wasort => new(
        Amount: 2_111_770,
        Absorbed: 5_881_142 + 42_313 + 120_586,
        Staggered: 292_384,
        OthersAbsorbed: 4_039_770 - 2_111_770,
        Mitigated: 39_749_301 + 71_773,
        SelfDamage: 29_740 + 120_586,
        SelfHealingDeducted: 137_504,
        ActiveSeconds: 728.711);

    [Fact]
    public void Wasorts_Totals_In_Report_3q9Za4BWJmVLgHy1_Fight_16_Give_FellowshipLogs_Damage_Taken_Pane()
    {
        var report = DtpsReport.Of(Wasort, WasortSeconds);

        Assert.Equal(7_863_427 / WasortSeconds, report.Dtps, 6);
        Assert.Equal(2_111_770 / WasortSeconds, report.Normal, 6);
        Assert.Equal(5_751_657 / WasortSeconds, report.Absorbed, 6);
        Assert.Equal(292_384 / WasortSeconds, report.Staggered, 6);
        Assert.Equal(39_963_132 / WasortSeconds, report.Mitigated, 6);
        Assert.Equal(0.8356, report.MitigatedShare!.Value, 4);
        Assert.Equal(3_902_266 / WasortSeconds, report.Ehrps, 6);
        Assert.Equal(0.9110, report.EhrpsMitigatedShare!.Value, 4);
        Assert.Equal(728_711 / 814_703.0, report.ActiveShare, 9);
        Assert.Equal(0.89445, report.ActiveShare, 5);
    }

    [Fact]
    public void An_Own_Heal_Deducts_No_More_Than_The_Unhealed_Damage_And_Full_Health_And_Death_Clear_It()
    {
        var pool = new UnhealedDamagePool();
        var deducted = 0.0;

        pool.Lose(1000);
        deducted += pool.Heal(300, own: true, full: false);
        Assert.Equal(700, pool.Unhealed);
        deducted += pool.Heal(200, own: false, full: false);
        Assert.Equal(500, pool.Unhealed);
        deducted += pool.Heal(800, own: true, full: false);
        Assert.Equal(0, pool.Unhealed);
        Assert.Equal(300 + 500, deducted);

        pool.Lose(400);
        deducted += pool.Heal(0, own: true, full: true);
        Assert.Equal(0, pool.Unhealed);
        deducted += pool.Heal(400, own: true, full: false);
        Assert.Equal(300 + 500, deducted);

        pool.Lose(600);
        pool.Clear();
        deducted += pool.Heal(600, own: true, full: false);
        Assert.Equal(300 + 500, deducted);

        pool.Lose(250);
        deducted += pool.Heal(1000, own: true, full: true);
        Assert.Equal(300 + 500 + 250, deducted);
        Assert.Equal(0, pool.Unhealed);
    }

    [Fact]
    public void A_Sims_Damage_Taken_Is_Its_Health_Lost_And_Absorbed_And_Its_Ehrps_Has_Others_Absorbs_Less_Its_Own_Heals()
    {
        var result = IncomingFights.Simulator((ctx, heal, _) =>
        {
            var hero = ctx.HeroMember;
            ctx.ScheduleAt(SimTime.FromSeconds(1), c => IncomingFights.Hit(c, hero, 11, "Strike", 1000));
            ctx.ScheduleAt(SimTime.FromSeconds(2), c => c.ApplyAbsorb(hero, c.Player, 77, 50_000, 2, 1.0, heal));
            ctx.ScheduleAt(SimTime.FromSeconds(3), c => IncomingFights.Hit(c, hero, 11, "Strike", 1000));
            ctx.ScheduleAt(SimTime.FromSeconds(5), c => heal.HealAmount(c, hero, 400));
            ctx.ScheduleAt(SimTime.FromSeconds(19), c => hero.AddAbsorb(new Absorb(c.AllEnemies[0], 78, 200, 1.0, c.CurrentTime + SimTime.FromSeconds(10))));
            ctx.ScheduleAt(SimTime.FromSeconds(20), c => IncomingFights.Hit(c, hero, 11, "Strike", 1000));
            ctx.ScheduleAt(SimTime.FromSeconds(25), c => IncomingFights.Hit(c, hero, 11, "Strike", 500));
        }).Run(SimTime.FromSeconds(30), iterations: 1, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));
        var dtps = result.Dtps!;

        Assert.Equal(2300 / 30.0, dtps.Normal, 6);
        Assert.Equal(1200 / 30.0, dtps.Absorbed, 6);
        Assert.Equal(3500 / 30.0, dtps.Dtps, 6);
        Assert.Equal(0, dtps.Staggered);
        Assert.Equal(200 / 30.0, dtps.OthersAbsorbed, 6);
        Assert.True(dtps.SelfHealingDeducted > 0);
        Assert.Equal((2300 + 200) / 30.0 - dtps.SelfHealingDeducted, dtps.Ehrps, 6);
        Assert.Equal((2 + 5) / 30.0, dtps.ActiveShare, 9);
        Assert.Equal(result.MeanDtps!.Value, dtps.Normal, 6);
    }

    [Fact]
    public void A_Tanks_Ehrps_Is_Its_Death_Prevention_Healing_Its_Refills_After_Deaths_Its_Overkill_And_Its_Health_Lost_Over_The_Fight()
    {
        const double max = 50_000;
        const double seconds = 10;
        var start = 0.0;
        var end = 0.0;
        var result = TankFights.Simulator(max, (ctx, _, _) =>
        {
            start = ctx.HeroMember.Health.Current;
            ctx.ScheduleAt(SimTime.FromSeconds(1), c => IncomingFights.Hit(c, c.HeroMember, 11, "Strike", 10_000));
            ctx.ScheduleAt(SimTime.FromSeconds(2), c => IncomingFights.Hit(c, c.HeroMember, 11, "Strike", 30_000));
            ctx.ScheduleAt(SimTime.FromSeconds(3), c => IncomingFights.Hit(c, c.HeroMember, 11, "Strike", 30_000));
            ctx.ScheduleAt(SimTime.FromSeconds(seconds - 0.01), c => end = c.HeroMember.Health.Current);
        }).Run(SimTime.FromSeconds(seconds), iterations: 1, degreeOfParallelism: 1, fight: TankFights.Options(), seeds: FightSeeds.Of(1));
        var dtps = result.Dtps!;
        var prevention = result.MeanExternalHealingRequired!.Value * seconds;

        Assert.True(prevention > 0);
        Assert.Equal(dtps.Normal - dtps.SelfHealingDeducted, dtps.Ehrps, 6);
        Assert.Equal(dtps.Ehrps * seconds, prevention + start - end, 6);
    }

    [Fact]
    public void Deferred_Fates_Share_Of_A_Hit_Is_Staggered_And_Its_Ticks_Are_Self_Damage()
    {
        var hero = (Aeona)HeroImporter.Import(new CharacterBuild { Hero = "Aeona", PrimaryStat = 200, Stamina = 500 });
        var ctx = new SimulationContext(hero) { Deaths = true };
        ctx.MakeParty([new PartyMemberSpec("Tanky", Role.Tank, "Xavian", 600, 700)]);
        var enemy = ctx.AddEnemy(1, 1, "Enemy", maxHealth: 100_000_000);
        hero.CurrentTarget = enemy;
        hero.ResetForIteration();
        hero.BeginFight(ctx);
        var member = ctx.HeroMember;
        member.Health.Set(member.Health.Max, ctx);
        var ticked = 0.0;
        member.SelfDamageTaken += (_, lost, absorbed, _) => ticked += lost + absorbed;

        var taken = ctx.DealDamageTo(member, new IncomingHit(enemy, 1, "Hit", 1000, DamageSchool.Magic, TestFlags.NoRoll, false));
        ctx.Schedule(SimTime.FromSeconds(16), _ => { }, "Test");
        ctx.RunUntil(SimTime.FromSeconds(16));

        Assert.True(taken.Staggered > 0);
        Assert.Equal(DeferredFate.StaggerShare * (taken.Amount + taken.Absorbed), taken.Staggered, 6);
        Assert.Equal(taken.Staggered, taken.Absorbed, 6);
        Assert.Equal(0, taken.OthersAbsorbed);
        Assert.Equal(taken.Staggered, ticked, 6);
    }
}
