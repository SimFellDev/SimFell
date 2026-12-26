using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class TankReportTests
{
    private const double MaxHealth = 20_000;

    [Fact]
    public void A_Tanks_Report_Has_Its_Self_Sustain_Share_Mitigation_By_Kind_And_FellowshipLogs_Damage_Taken()
    {
        var result = TankFights.Simulator(MaxHealth, TankFights.Rolled(MaxHealth), scripted: false)
            .Run(SimTime.FromSeconds(60), iterations: 4, degreeOfParallelism: 1, fight: TankFights.Options(), seeds: FightSeeds.Of(1));
        var tank = result.Tank!;
        var mitigation = tank.Mitigation;

        Assert.Equal(mitigation.Unmitigated, mitigation.Avoided + mitigation.Armor + mitigation.Avoidance + mitigation.Blocked + mitigation.DamageReduction
            + mitigation.Debuffed + mitigation.Absorbed + mitigation.Amount, 6);
        Assert.Equal(result.MeanUnmitigatedDtps!.Value, mitigation.Unmitigated, 6);
        Assert.Equal(result.MeanDtps!.Value, tank.DamageTaken, 6);
        Assert.Equal(mitigation.Amount, tank.DamageTaken, 6);
        Assert.True(tank.SelfHealing + tank.SelfOverheal > 0);
        Assert.Equal((tank.SelfHealing + tank.SelfAbsorbed) / (tank.DamageTaken + tank.Absorbed), tank.SelfSustainShare!.Value, 9);
        Assert.Equal(result.HealingByTarget!.SelfHealing, tank.SelfHealing, 9);
        var dtps = result.Dtps!;
        Assert.Equal(tank.DamageTaken, dtps.Normal, 6);
        Assert.Equal(tank.Absorbed, dtps.Absorbed, 6);
        Assert.Equal(0, dtps.Staggered);
        Assert.Equal(dtps.Normal + dtps.Absorbed, dtps.Dtps, 6);
        Assert.Equal(dtps.Normal - dtps.SelfHealingDeducted, dtps.Ehrps, 6);
        Assert.InRange(dtps.SelfHealingDeducted, 0.0, tank.SelfHealing + 1e-6);
        Assert.Equal(dtps.Mitigated / (dtps.Mitigated + dtps.Dtps), dtps.MitigatedShare!.Value, 9);
        Assert.Equal(dtps.Mitigated / (dtps.Mitigated + dtps.Ehrps), dtps.EhrpsMitigatedShare!.Value, 9);
        Assert.InRange(dtps.ActiveShare, 0.0, 1.0);
    }

    [Fact]
    public void A_Report_Of_A_Hero_Other_Than_A_Tank_Has_No_Tank_Part()
    {
        var result = IncomingFights.Simulator(IncomingFights.Rolled).Run(SimTime.FromSeconds(60), iterations: 2, degreeOfParallelism: 1, seeds: FightSeeds.Of(1));

        Assert.NotNull(result.DamageTaken);
        Assert.Null(result.Tank);
    }

    [Fact]
    public void Heals_On_An_Ally_Who_Takes_No_Damage_Are_Apart_From_The_Heroes_Healing()
    {
        var options = new FightOptions { Party = [new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 0)] };
        var result = IncomingFights.Simulator((ctx, heal, _) =>
        {
            var hero = ctx.HeroMember;
            ctx.Schedule(SimTime.FromSeconds(1), c => IncomingFights.Hit(c, hero, 11, "Strike", 1000));
            ctx.Schedule(SimTime.FromSeconds(2), c => heal.HealAmount(c, hero, 1500));
            ctx.Schedule(SimTime.FromSeconds(3), c => heal.HealAmount(c, c.Party[1], 2000));
        }).Run(SimTime.FromSeconds(10), iterations: 1, degreeOfParallelism: 1, fight: options, seeds: FightSeeds.Of(1));
        var byTarget = result.HealingByTarget!;
        var row = result.Healing!.Single();

        Assert.Equal(100, byTarget.SelfHealing, 6);
        Assert.Equal(50, byTarget.SelfOverheal, 6);
        Assert.Equal(0, byTarget.OtherHealing, 6);
        Assert.Equal(0, byTarget.OtherOverheal, 6);
        Assert.Equal(200, byTarget.UndamagedOverheal, 6);
        Assert.Equal(1.0, row.Heals);
        Assert.Equal(1.0, row.UndamagedHeals);
        Assert.Equal(500 / 1500.0, result.OverhealShare!.Value, 9);
        Assert.Equal(100, result.MeanHps!.Value, 6);
        Assert.Equal(150, result.MeanRawHps!.Value, 6);
        Assert.Equal(500 / 1500.0, byTarget.SelfOverhealShare!.Value, 9);
        Assert.Null(byTarget.OtherOverhealShare);
    }
}
