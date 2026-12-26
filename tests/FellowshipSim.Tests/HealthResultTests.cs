using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

public class HealthResultTests
{
    private static readonly SimTime Duration = SimTime.FromSeconds(10);

    private readonly record struct MemberDeaths(string Name, double Deaths);

    private static double MaxHealth()
    {
        var ctx = new SimulationContext(Core.Import.HeroImporter.Import(IncomingFights.Build));
        return ctx.HeroMember.Health.Max;
    }

    private static MonteCarloResult HeroFight() => IncomingFights.Simulator((ctx, heal, hits) =>
    {
        void At(double seconds, Action<SimulationContext> act) => ctx.Schedule(SimTime.FromSeconds(seconds), act);
        var hero = ctx.HeroMember;
        At(0.5, c => IncomingFights.Hit(c, hero, 11, "Strike", 1000));
        At(1.5, c =>
        {
            hits!.Outcome = IncomingHitOutcome.Crit;
            IncomingFights.Hit(c, hero, 11, "Strike", 2000);
        });
        At(2.5, c =>
        {
            hits!.Outcome = IncomingHitOutcome.Dodge;
            IncomingFights.Hit(c, hero, 12, "Blast", 500);
        });
        At(3.2, c => c.ApplyAbsorb(hero, c.Player, 77, 300, 10, 1.0, heal));
        At(3.5, c =>
        {
            hits!.Outcome = IncomingHitOutcome.Hit;
            IncomingFights.Hit(c, hero, 12, "Blast", 800);
        });
        At(4.5, c => heal.HealAmount(c, hero, 1500));
        At(5.5, c => heal.HealAmount(c, hero, 5000));
        At(5.8, c =>
        {
            hits!.Outcome = IncomingHitOutcome.Block;
            IncomingFights.Hit(c, hero, 12, "Blast", 700);
            hits.Outcome = IncomingHitOutcome.Hit;
        });
        At(6.5, c => IncomingFights.Hit(c, hero, 11, "Strike", 100_000));
    }).Run(Duration, iterations: 1, degreeOfParallelism: 1, rollTypicalFight: true, seeds: FightSeeds.Of(1));

    [Fact]
    public void Each_Damage_Taken_Row_Has_Its_Hits_And_Amounts()
    {
        var result = HeroFight();
        var rows = result.DamageTaken!;

        var strike = rows.Single(r => r.Name == "Strike");
        Assert.Equal(11, strike.Id);
        Assert.Equal("Training Dummy 1", strike.Creature);
        Assert.Equal(3, strike.Hits);
        Assert.Equal(103_400, strike.Unmitigated, 6);
        Assert.Equal(103_400, strike.Amount, 6);
        Assert.Equal(0, strike.Mitigated);
        Assert.Equal(0.0, strike.Absorbed);
        Assert.Equal(1.0, strike.Crits);

        var blast = rows.Single(r => r.Name == "Blast");
        Assert.Equal(3, blast.Hits);
        Assert.Equal(1.0, blast.Dodges);
        Assert.Equal(1.0, blast.Blocks);
        Assert.Equal(0.0, blast.Misses);
        Assert.Equal(0.0, blast.Parries);
        Assert.Equal(2000, blast.Unmitigated, 6);
        Assert.Equal(300, blast.Absorbed, 6);
        Assert.Equal(140, blast.Blocked, 6);
        Assert.Equal(640, blast.Mitigated, 6);
        Assert.Equal(500, blast.Avoided, 6);
        Assert.Equal(500 + 560, blast.Amount, 6);

        foreach (var row in rows) Assert.Equal(row.Unmitigated, row.Amount + row.Mitigated + row.Absorbed, 6);
        Assert.Equal(["Strike", "Blast"], rows.Select(r => r.Name));
        Assert.Equal(103_400 / 104_460.0, strike.Share, 9);
        Assert.Equal(1, rows.Sum(r => r.Share), 9);

        Assert.Equal(10_446, result.MeanDtps!.Value, 6);
        Assert.Equal(10_540, result.MeanUnmitigatedDtps!.Value, 6);

        var dtps = result.Dtps!;
        Assert.Equal(10_446, dtps.Normal, 6);
        Assert.Equal(30, dtps.Absorbed, 6);
        Assert.Equal(10_476, dtps.Dtps, 6);
        Assert.Equal(14, dtps.Mitigated, 6);
        Assert.Equal(140 / (140 + 104_760.0), dtps.MitigatedShare!.Value, 9);
        Assert.Equal(0.6, dtps.ActiveShare, 9);
    }

    [Fact]
    public void Healing_And_Absorbs_Have_Their_Amounts_A_Second()
    {
        var result = HeroFight();
        var max = MaxHealth();
        var row = result.Healing!.Single();

        Assert.True(max > 3900);
        Assert.Equal("Test Heal", row.Name);
        Assert.Equal(901, row.Id);
        Assert.Equal(2.0, row.Heals);
        Assert.Equal(0.0, row.Crits);
        Assert.Equal(0.0, row.Casts);
        Assert.Equal(3900, row.Amount, 6);
        Assert.Equal(2600, row.Overheal, 6);
        Assert.Equal(2.0, row.HeroHeals);
        Assert.Equal(3900.0, row.HeroAmount);
        Assert.Equal(2600.0, row.HeroOverheal);
        Assert.Equal(0.0, row.OtherHeals);
        Assert.Equal(0.0, row.OtherAmount);
        Assert.Equal(0.0, row.OtherOverheal);
        Assert.Equal(1.0, row.AbsorbApplications);
        Assert.Equal(300.0, row.AbsorbApplied);
        Assert.Equal(300.0, row.Absorbed);

        Assert.Equal(420, result.MeanHps!.Value, 6);
        Assert.Equal(680, result.MeanRawHps!.Value, 6);
        Assert.Equal(2600 / 6800.0, result.OverhealShare!.Value, 9);
    }

    [Fact]
    public void A_Death_Has_Its_Time_And_Ability()
    {
        var result = HeroFight();
        var deaths = result.Deaths!;

        Assert.Equal(1.0, deaths.Deaths);
        Assert.Equal(1.0, deaths.FightsWithDeath);
        Assert.Equal(6.5, deaths.FirstDeathTime!.Value, 9);
        Assert.Equal(3.5, deaths.SecondsDead, 9);
        var cause = Assert.Single(deaths.ByAbility);
        Assert.Equal("Strike", cause.Name);
        Assert.Equal(11, cause.Id);
        Assert.Equal(1.0, cause.Deaths);
        Assert.Null(result.PartyDeaths);
        Assert.Null(result.PartyDamageTaken);
        Assert.Null(result.MeanPartyDtps);

        var death = Assert.Single(result.DeathEvents!);
        Assert.Equal(6.5, death.Time);
        Assert.Equal("Strike", death.Name);
        Assert.Equal(11, death.Id);
        var hitsTaken = result.HitsTaken!;
        Assert.Equal([0.5, 1.5, 2.5, 3.5, 5.8, 6.5], hitsTaken.Select(h => h.Time));
        Assert.Equal(IncomingHitOutcome.Block, hitsTaken[4].Outcome);
        Assert.Equal(560.0, hitsTaken[4].Amount);
        var heals = result.Heals!;
        Assert.Equal([3.2, 4.5, 5.5], heals.Select(h => h.Time));
        Assert.Equal([true, false, false], heals.Select(h => h.IsAbsorb));
        Assert.Equal([300.0, 1500.0, 2400.0], heals.Select(h => h.Amount));
    }

    [Fact]
    public void The_Health_Timeline_Has_The_Share_At_The_Start_Of_Each_Second()
    {
        var result = HeroFight();
        var max = MaxHealth();
        var health = result.HealthTimeline!;

        Assert.Equal(10, health.Mean.Count);
        Assert.Equal(1.0, health.Mean[0]);
        Assert.Equal((max - 1000) / max, health.Mean[1], 9);
        Assert.Equal((max - 3900) / max, health.Mean[4], 9);
        Assert.Equal(0, health.Mean[7]);
        Assert.Equal(health.Mean, health.Percentile10);
    }

    [Fact]
    public void The_Partys_Rows_Are_By_Ability_And_By_Member()
    {
        var options = new FightOptions
        {
            Party = [new PartyMemberSpec("Tanky", Role.Tank, "Helena", 600, 0), new PartyMemberSpec("Healy", Role.Healer, "Vigour", 500, 0)],
        };
        var result = IncomingFights.Simulator((ctx, _, _) =>
        {
            var party = ctx.Party;
            ctx.Schedule(SimTime.FromSeconds(1), c =>
            {
                foreach (var member in party) IncomingFights.Hit(c, member, 11, "Strike", 100);
            });
            ctx.Schedule(SimTime.FromSeconds(2), c =>
            {
                IncomingFights.Hit(c, party[1], 12, "Blast", 200);
                IncomingFights.Hit(c, party[2], 12, "Blast", 300);
            });
            ctx.Schedule(SimTime.FromSeconds(3), c =>
            {
                foreach (var member in party) IncomingFights.Hit(c, member, 13, "Wipe", 1_000_000);
            });
        }).Run(Duration, iterations: 1, degreeOfParallelism: 1, fight: options, seeds: FightSeeds.Of(1));

        var partyTaken = result.PartyDamageTaken!;
        Assert.Equal(["Wipe", "Blast", "Strike"], partyTaken.ByAbility.Select(r => r.Name));
        var strike = partyTaken.ByAbility.Single(r => r.Name == "Strike");
        Assert.Equal(3.0, strike.Hits);
        Assert.Equal(300.0, strike.Unmitigated);
        Assert.Equal(300.0, strike.Amount);
        Assert.Equal(0.0, strike.Absorbed);
        Assert.Equal(30, strike.Dtps, 9);
        var blast = partyTaken.ByAbility.Single(r => r.Name == "Blast");
        Assert.Equal(2.0, blast.Hits);
        Assert.Equal(500.0, blast.Amount);

        Assert.Equal(["Rime", "Tanky", "Healy"], partyTaken.ByMember.Select(r => r.Name));
        Assert.Equal([2.0, 3.0, 3.0], partyTaken.ByMember.Select(r => r.Hits));
        Assert.Equal([1_000_100, 1_000_300, 1_000_400], partyTaken.ByMember.Select(r => r.Amount));
        Assert.Equal(3_000_800 / 10.0, result.MeanPartyDtps!.Value, 6);

        Assert.Equal(1_000_100 / 10.0, result.MeanDtps!.Value, 6);
        var deaths = result.PartyDeaths!;
        Assert.Equal([new MemberDeaths("Tanky", 1.0), new MemberDeaths("Healy", 1.0)], deaths.Members.Select(m => new MemberDeaths(m.Name, m.Deaths)));
        Assert.All(deaths.Members, m => Assert.Equal([new DeathCauseReport("Wipe", 13, 1)], m.ByAbility!));
        Assert.Equal("Wipe", result.Deaths!.ByAbility.Single().Name);
        Assert.Equal(13, result.Deaths.ByAbility.Single().Id);
    }

    [Fact]
    public void The_Text_Summary_Has_The_Damage_Taken_Healing_And_Deaths_Lines()
    {
        var text = Cli.TextSummary.Format(Engine.SimResult.From(HeroFight()));
        var lines = text.Split(Environment.NewLine).Select(l => System.Text.RegularExpressions.Regex.Replace(l.Trim(), " +", " ")).ToList();

        Assert.Contains("DTPS 10,476.0", lines);
        Assert.Contains("Normal 10,446.0", lines);
        Assert.Contains("Absorbed 30.0", lines);
        Assert.Contains("Blocked or Staggered 0.0", lines);
        Assert.Contains("Mitigated 0.1%", lines);
        Assert.Contains("Active 60.0%", lines);
        Assert.Contains("Unmitigated DTPS 10,540.0", lines);
        Assert.Contains("HPS 420.0", lines);
        Assert.Contains("Raw HPS 680.0", lines);
        Assert.Contains("Overheal of raw HPS 38.2%", lines);
        Assert.Contains("Deaths a fight 1.00", lines);
        Assert.Contains("First death 6.5 s", lines);
        Assert.Contains("DTPS by enemy ability", lines);
        Assert.Contains("Strike 10,340.0", lines);

        var dps = Cli.TextSummary.Format(Engine.SimResult.From(IncomingFights.Simulator((_, _, _) => { }).Run(Duration, 1, degreeOfParallelism: 1, seeds: FightSeeds.Of(1))));
        Assert.DoesNotContain("DTPS", dps);
        Assert.DoesNotContain("HPS", dps);
        Assert.DoesNotContain("Deaths", dps);
    }

    [Fact]
    public void A_Fight_With_No_Hit_And_No_Heal_Has_Each_Member_Null()
    {
        var result = IncomingFights.Simulator((_, _, _) => { }).Run(Duration, iterations: 3, degreeOfParallelism: 1, rollTypicalFight: true, seeds: FightSeeds.Of(1));

        Assert.True(result.MeanDps > 0);
        Assert.Null(result.MeanDtps);
        Assert.Null(result.MeanUnmitigatedDtps);
        Assert.Null(result.MeanHps);
        Assert.Null(result.MeanRawHps);
        Assert.Null(result.OverhealShare);
        Assert.Null(result.DamageTaken);
        Assert.Null(result.Healing);
        Assert.Null(result.Deaths);
        Assert.Null(result.PartyDeaths);
        Assert.Null(result.PartyDamageTaken);
        Assert.Null(result.MeanPartyDtps);
        Assert.Null(result.HealthTimeline);
        Assert.Null(result.HitsTaken);
        Assert.Null(result.Heals);
        Assert.Null(result.DeathEvents);
        Assert.Null(result.HeroSeries);
        Assert.Null(result.HpsDistribution);
    }

    [Fact]
    public void The_Hero_Series_Have_Each_Seconds_Healing_Damage_Taken_Mitigation_And_Self_Healing()
    {
        var result = HeroFight();
        var series = result.HeroSeries!;

        Assert.Equal([0, 0, 0, 300, 1500, 2400, 0, 0, 0, 0], Rounded(series.Healing));
        Assert.Equal(Rounded(series.Healing), Rounded(series.SelfHealing));
        Assert.Equal([1000, 2400, 0, 500, 0, 560, 100_000, 0, 0, 0], Rounded(series.Taken));
        Assert.Equal([0, 0, 500, 0, 0, 140, 0, 0, 0, 0], Rounded(series.Mitigated));
        Assert.Equal(result.MeanHps!.Value * 10, series.Healing.Sum(), 6);

        var distribution = result.HpsDistribution!;
        Assert.Equal([1], distribution.Counts);
        Assert.Equal(420.0, distribution.Min);
        Assert.Equal(420.0, distribution.Max);

        var row = result.Healing!.Single();
        Assert.Equal(300, row.HeroAbsorbed, 6);
    }

    private static double[] Rounded(IEnumerable<double> values) => [.. values.Select(v => Math.Round(v, 6))];
}
