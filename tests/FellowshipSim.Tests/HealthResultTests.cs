using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Tests.Functional;

namespace FellowshipSim.Tests;

/// <summary>
/// A sim's damage taken, healing, absorbs, deaths and health (<see cref="MonteCarloResult"/>), from one fight of scripted
/// incoming hits, heals and an absorb: each value as a number.
/// </summary>
public class HealthResultTests
{
    private static readonly SimTime Duration = SimTime.FromSeconds(10);

    /// <summary>The hero's max health in the fights: Rime's at the build's Stamina.</summary>
    private static double MaxHealth()
    {
        var ctx = new SimulationContext(Core.Import.HeroImporter.Import(IncomingFights.Build));
        return ctx.HeroMember.Health.Max;
    }

    /// <summary>
    /// One 10 s fight: Strike 1000 at 0.5 s, Strike 2000 crit at 1.5 s, Blast 500 dodged at 2.5 s, an absorb of 300 at
    /// 3.2 s, Blast 800 at 3.5 s, heals of 1500 at 4.5 s and 5000 at 5.5 s, Blast 700 blocked at 5.8 s, and Strike 100,000
    /// at 6.5 s, the hero's death.
    /// </summary>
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
    }).Run(Duration, iterations: 1, degreeOfParallelism: 1, rollTypicalFight: true);

    [Fact]
    public void Each_Damage_Taken_Row_Has_Its_Hits_And_Amounts()
    {
        var result = HeroFight();
        var rows = result.DamageTaken!;

        // Rime's Armor 0 and block chance 0 take nothing off a magic hit with no flag; a block takes
        // max(700 x BlockDamageReductionMultiplier 0.8 - 0, 1) = 560 (game data: GE_HeroAttributesBase).
        var strike = rows.Single(r => r.Name == "Strike");
        Assert.Equal((11, "Training Dummy 1"), (strike.Id, strike.Creature));
        Assert.Equal(3, strike.Hits);
        // 1000, 2000 x the enemy crit multiplier 1.2, and 100,000.
        Assert.Equal(103_400, strike.Unmitigated, 6);
        Assert.Equal(103_400, strike.Amount, 6);
        Assert.Equal((0, 0.0, 1.0), (strike.Mitigated, strike.Absorbed, strike.Crits));

        var blast = rows.Single(r => r.Name == "Blast");
        Assert.Equal(3, blast.Hits);
        Assert.Equal((1.0, 1.0), (blast.Dodges, blast.Blocks));
        Assert.Equal((0.0, 0.0), (blast.Misses, blast.Parries));
        Assert.Equal(1500, blast.Unmitigated, 6);
        Assert.Equal(300, blast.Absorbed, 6);
        Assert.Equal(140, blast.Blocked, 6);
        Assert.Equal(140, blast.Mitigated, 6);
        // Blast 800 less 2 × the absorb's share of 300, and the block's 560.

        foreach (var row in rows) Assert.Equal(row.Unmitigated, row.Amount + row.Mitigated + 2 * row.Absorbed, 6);
        Assert.Equal(["Strike", "Blast"], rows.Select(r => r.Name));
        Assert.Equal(103_400 / 104_160.0, strike.Share, 9);
        Assert.Equal(1, rows.Sum(r => r.Share), 9);

        // Over the fight's 10 s.
        Assert.Equal(10_416, result.MeanDtps!.Value, 6);
        Assert.Equal(10_490, result.MeanUnmitigatedDtps!.Value, 6);
    }

    [Fact]
    public void Healing_And_Absorbs_Have_Their_Amounts_A_Second()
    {
        var result = HeroFight();
        double max = MaxHealth();
        var row = result.Healing!.Single();

        // 1000 + 2400 + 200 lost before the first heal restores 1500 of it; the second restores the 2100 left and overheals 2900.
        Assert.True(max > 3900);
        Assert.Equal(("Test Heal", 901), (row.Name, row.Id));
        Assert.Equal((2.0, 0.0, 0.0), (row.Heals, row.Crits, row.Casts));
        Assert.Equal(3600, row.Amount, 6);
        Assert.Equal(2900, row.Overheal, 6);
        Assert.Equal((2.0, 3600.0, 2900.0), (row.HeroHeals, row.HeroAmount, row.HeroOverheal));
        Assert.Equal((0.0, 0.0, 0.0), (row.OtherHeals, row.OtherAmount, row.OtherOverheal));
        Assert.Equal((1.0, 300.0, 300.0), (row.AbsorbApplications, row.AbsorbApplied, row.Absorbed));

        // (3600 healed + 300 absorbed) / 10 s; (3600 + 2900 + 300 applied) / 10 s; 2900 / 6500.
        Assert.Equal(390, result.MeanHps!.Value, 6);
        Assert.Equal(680, result.MeanRawHps!.Value, 6);
        Assert.Equal(2900 / 6500.0, result.OverhealShare!.Value, 9);
    }

    [Fact]
    public void A_Death_Has_Its_Time_And_Ability()
    {
        var result = HeroFight();
        var deaths = result.Deaths!;

        Assert.Equal((1.0, 1.0), (deaths.Deaths, deaths.FightsWithDeath));
        Assert.Equal(6.5, deaths.FirstDeathTime!.Value, 9);
        // Dead from 6.5 s to the fight's end at 10 s.
        Assert.Equal(3.5, deaths.SecondsDead, 9);
        var cause = Assert.Single(deaths.ByAbility);
        Assert.Equal(("Strike", 11, 1.0), (cause.Name, cause.Id, cause.Deaths));
        Assert.Null(result.PartyDeaths);
        Assert.Null(result.PartyDamageTaken);
        Assert.Null(result.MeanPartyDtps);

        // The typical fight's events.
        var death = Assert.Single(result.DeathEvents!);
        Assert.Equal((6.5, "Strike", 11), (death.Time, death.Name, death.Id));
        var hitsTaken = result.HitsTaken!;
        Assert.Equal([0.5, 1.5, 2.5, 3.5, 5.8, 6.5], hitsTaken.Select(h => h.Time));
        Assert.Equal((IncomingHitOutcome.Block, 560.0), (hitsTaken[4].Outcome, hitsTaken[4].Amount));
        var heals = result.Heals!;
        Assert.Equal([3.2, 4.5, 5.5], heals.Select(h => h.Time));
        Assert.Equal([true, false, false], heals.Select(h => h.IsAbsorb));
        Assert.Equal([300.0, 1500.0, 2100.0], heals.Select(h => h.Amount));
    }

    [Fact]
    public void The_Health_Timeline_Has_The_Share_At_The_Start_Of_Each_Second()
    {
        var result = HeroFight();
        double max = MaxHealth();
        var health = result.HealthTimeline!;

        Assert.Equal(10, health.Mean.Count);
        Assert.Equal(1.0, health.Mean[0]);
        // 1 s: after Strike 1000 at 0.5 s. 4 s: after Blast's 200 at 3.5 s, 3600 lost. 7 s: dead since 6.5 s.
        Assert.Equal((max - 1000) / max, health.Mean[1], 9);
        Assert.Equal((max - 3600) / max, health.Mean[4], 9);
        Assert.Equal(0, health.Mean[7]);
        // One sampled fight: its 10th percentile is the fight.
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
            // Each member dies at 3 s: every member dead at one time.
            ctx.Schedule(SimTime.FromSeconds(3), c =>
            {
                foreach (var member in party) IncomingFights.Hit(c, member, 13, "Wipe", 1_000_000);
            });
        }).Run(Duration, iterations: 1, degreeOfParallelism: 1, fight: options);

        var partyTaken = result.PartyDamageTaken!;
        Assert.Equal(["Wipe", "Blast", "Strike"], partyTaken.ByAbility.Select(r => r.Name));
        var strike = partyTaken.ByAbility.Single(r => r.Name == "Strike");
        Assert.Equal((3.0, 300.0, 300.0, 0.0), (strike.Hits, strike.Unmitigated, strike.Amount, strike.Absorbed));
        Assert.Equal(30, strike.Dtps, 9);
        var blast = partyTaken.ByAbility.Single(r => r.Name == "Blast");
        Assert.Equal((2.0, 500.0), (blast.Hits, blast.Amount));

        Assert.Equal(["Rime", "Tanky", "Healy"], partyTaken.ByMember.Select(r => r.Name));
        Assert.Equal([2.0, 3.0, 3.0], partyTaken.ByMember.Select(r => r.Hits));
        Assert.Equal([1_000_100, 1_000_300, 1_000_400], partyTaken.ByMember.Select(r => r.Amount));
        Assert.Equal(3_000_800 / 10.0, result.MeanPartyDtps!.Value, 6);

        // The hero's own rows have its hits alone.
        Assert.Equal(1_000_100 / 10.0, result.MeanDtps!.Value, 6);
        var deaths = result.PartyDeaths!;
        Assert.Equal([("Tanky", 1.0), ("Healy", 1.0)], deaths.Members.Select(m => (m.Name, m.Deaths)));
        Assert.Equal(1, deaths.FightsWithEveryMemberDead);
        Assert.Equal(("Wipe", 13), (result.Deaths!.ByAbility.Single().Name, result.Deaths.ByAbility.Single().Id));
    }

    [Fact]
    public void The_Text_Summary_Has_The_Damage_Taken_Healing_And_Deaths_Lines()
    {
        string text = Cli.TextSummary.Format(Engine.SimResult.From(HeroFight()));
        var lines = text.Split(Environment.NewLine).Select(l => System.Text.RegularExpressions.Regex.Replace(l.Trim(), " +", " ")).ToList();

        Assert.Contains("DTPS 10,416.0", lines);
        Assert.Contains("Unmitigated DTPS 10,490.0", lines);
        Assert.Contains("HPS 390.0", lines);
        Assert.Contains("Raw HPS 680.0", lines);
        Assert.Contains("Overheal 44.6%", lines);
        Assert.Contains("Deaths a fight 1.00", lines);
        Assert.Contains("First death 6.5 s", lines);
        Assert.Contains("DTPS by enemy ability", lines);
        Assert.Contains("Strike 10,340.0", lines);

        string dps = Cli.TextSummary.Format(Engine.SimResult.From(IncomingFights.Simulator((_, _, _) => { }).Run(Duration, 1, degreeOfParallelism: 1)));
        Assert.DoesNotContain("DTPS", dps);
        Assert.DoesNotContain("HPS", dps);
        Assert.DoesNotContain("Deaths", dps);
    }

    [Fact]
    public void A_Fight_With_No_Hit_And_No_Heal_Has_Each_Member_Null()
    {
        var result = IncomingFights.Simulator((_, _, _) => { }).Run(Duration, iterations: 3, degreeOfParallelism: 1, rollTypicalFight: true);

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
    }
}
