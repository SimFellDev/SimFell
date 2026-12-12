using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Tests.Functional;

public class GundeAbilities
{
    private static double OwedInBloodRend(int stacks) => GundeRend.Of(fight =>
    {
        fight.Apply(OwedInBlood.Buff, stacks: stacks);
        fight.Cast<OwedInBlood>();
    });

    [Theory]
    [InlineData("Double Strike")]
    [InlineData("Reaver's Edge")]
    [InlineData("Blood Arc")]
    [InlineData("Heart Splitter")]
    [InlineData("Grim Carve")]
    [InlineData("Rupture")]
    [InlineData("Warbound")]
    [InlineData("Butcher's Hook")]
    [InlineData("Bloodbound Spirit")]
    public void Damaging_Abilities_Deal_Damage(string ability)
    {
        var fight = StepFights.Gunde();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast(ability);
        fight.Wait(7);

        Assert.True(fight.Damage(ability).Sum(hit => hit.Value) > 0);
    }

    [Theory]
    [InlineData("Double Strike", 2)]
    [InlineData("Grim Carve", 3)]
    [InlineData("Bloodbound Spirit", 5)]
    public void Multi_Hit_Abilities_Hit_The_Expected_Number_Of_Times(string ability, int hits)
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast(ability);
        fight.Wait(7);
        var damage = fight.Damage(ability);

        using var check = new Checks(fight);
        check.Equal(hits, damage.Count);
        foreach (var hit in damage) check.Ratio(1.0, hit.Value / damage[0].Value, what: "a hit over the first");
    }

    [Theory]
    [InlineData("Heart Splitter")]
    [InlineData("Rupture")]
    [InlineData("Double Strike")]
    [InlineData("Warbound")]
    [InlineData("Butcher's Hook")]
    public void Single_Target_Abilities_Hit_Only_Their_Target(string ability)
    {
        var fight = StepFights.Gunde(enemies: 3);

        fight.Cast(ability);

        Assert.All(fight.Damage(ability), hit => Assert.Equal(fight.Enemy.Name, hit.Target));
    }

    [Theory]
    [InlineData("Reaver's Edge", 8, 12)]
    [InlineData("Blood Arc", 8, 12)]
    [InlineData("Grim Carve", 5, 10)]
    [InlineData("Bloodbound Spirit", 1, 4)]
    public void Area_Abilities_Hit_Every_Enemy_And_Fall_Off_Beyond_Their_Threshold(string ability, int threshold, int many)
    {
        List<StepEvent> FirstHits(int enemies)
        {
            var fight = StepFights.Gunde(enemies: enemies).WithoutDamageSpread();
            fight.Set(Hero.SpiritPoints, 100);
            fight.Cast(ability);
            fight.Wait(1.2);
            return fight.Damage(ability).Take(enemies).ToList();
        }

        var atThresholdHits = FirstHits(threshold);
        var overThresholdHits = FirstHits(many);

        using var check = new Checks();
        check.Equal(threshold, atThresholdHits.Select(hit => hit.Target).Distinct().Count());
        check.Equal(many, overThresholdHits.Select(hit => hit.Target).Distinct().Count());
        check.Ratio(Math.Sqrt((double)threshold / many), overThresholdHits[0].Value / atThresholdHits[0].Value);
    }

    [Theory]
    [InlineData("Double Strike", 0.5)]
    [InlineData("Reaver's Edge", 0.5)]
    [InlineData("Blood Arc", 0.5)]
    [InlineData("Grim Carve", 0.5)]
    [InlineData("Rupture", 0.5)]
    [InlineData("Heart Splitter", 1.0)]
    [InlineData("Bloodbound Spirit", 1.0)]
    public void Abilities_Add_A_Share_Of_Their_Damage_To_Rend(string ability, double share)
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast(ability);
        fight.Wait(40);
        var rend = fight.Damage("Rend").Sum(tick => tick.Value);

        AssertRatio(share, rend / fight.Damage(ability).Sum(hit => hit.Value));
    }

    [Theory]
    [InlineData("Double Strike", 0.5)]
    [InlineData("Grim Carve", 0.5)]
    [InlineData("Bloodbound Spirit", 1.0)]
    public void Each_Hit_Of_An_Ability_Adds_Its_Own_Damage_To_Rend(string ability, double share)
    {
        var fight = StepFights.Gunde();
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast(ability);
        fight.Wait(40);
        var hits = fight.Damage(ability);

        using var check = new Checks(fight);
        check.True(hits.Max(hit => hit.Value) > hits.Min(hit => hit.Value), "the hits differ");
        check.Ratio(share, fight.Damage("Rend").Sum(tick => tick.Value) / hits.Sum(hit => hit.Value));
    }

    [Fact]
    public void A_Hit_Takes_Reign_In_Blood_Rend_Share_As_It_Lands()
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();

        fight.Cast<ReignInBlood>();
        fight.WaitUntil(fight.CompletedAt("Reign in Blood") + 12 - 0.1);
        fight.Cast<GrimCarve>();
        fight.Wait(40);
        var spins = fight.Damage<GrimCarve>();

        using var check = new Checks(fight);
        check.True(spins.All(spin => spin.Time.TotalSeconds > fight.CompletedAt("Reign in Blood") + 12), "every spin lands after the end");
        check.Ratio(0.5, fight.Damage("Rend").Sum(tick => tick.Value) / spins.Sum(spin => spin.Value));
    }

    [Theory]
    [InlineData("Attack")]
    [InlineData("Warbound")]
    public void Some_Abilities_Apply_No_Rend(string ability)
    {
        var fight = StepFights.Gunde();

        fight.Cast(ability);
        fight.Wait(40);

        Assert.Empty(fight.Damage("Rend"));
    }

    [Fact]
    public void Butchers_Hook_Applies_No_Rend()
    {
        var fight = StepFights.Gunde();

        fight.Cast<ButchersHook>();
        fight.Wait(40);

        Assert.Empty(fight.Damage("Rend"));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.5)]
    public void Rend_Deals_10_Equal_Ticks_Every_3_Seconds_Whatever_The_Haste(double haste)
    {
        var fight = StepFights.Gunde(haste: haste).WithoutDamageSpread();

        fight.Cast<Rupture>();
        fight.Wait(31);
        var ticks = fight.Damage("Rend");

        using var check = new Checks(fight);
        check.Equal(10, ticks.Count);
        for (var i = 0; i < Math.Min(10, ticks.Count); i++)
        {
            check.Equal(3.0 * (i + 1), ticks[i].Time.TotalSeconds, 0.05, what: $"tick {i + 1}'s time");
            check.Ratio(1.0, ticks[i].Value / ticks[0].Value, what: $"tick {i + 1} over the first");
        }
    }

    [Fact]
    public void Rend_Ticks_Never_Crit()
    {
        var fight = StepFights.Gunde(crit: 1.0).WithoutDamageSpread();

        fight.Cast<Rupture>();
        fight.Wait(3.1);

        AssertRatio(0.05, fight.Damage("Rend")[0].Value / fight.Damage<Rupture>().First().Value);
    }

    [Fact]
    public void A_Later_Application_Keeps_The_Enemys_Tick_Rhythm_And_Ends_After_Its_Own_Ticks()
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();

        fight.Cast<DoubleStrike>();
        fight.Wait(2.5);
        fight.Cast<DoubleStrike>();
        fight.Wait(30);
        var ticks = fight.Damage("Rend");

        using var check = new Checks(fight);
        check.Equal(11, ticks.Count);
        check.Equal(3.0, ticks[0].Time.TotalSeconds, 0.05);
        check.Equal(33.0, ticks[10].Time.TotalSeconds, 0.05);
        check.Ratio(2.0, ticks[1].Value / ticks[0].Value, what: "a tick of both applications over a tick of one");
        check.Ratio(2.0, ticks[9].Value / ticks[0].Value, what: "the last tick of both over a tick of one");
        check.Ratio(1.0, ticks[10].Value / ticks[0].Value, what: "the last tick over a tick of one");
    }

    [Fact]
    public void Each_Enemy_Has_Its_Own_Rend()
    {
        var fight = StepFights.Gunde(enemies: 2);
        var other = fight.Enemies()[1];

        fight.Cast<DoubleStrike>();
        fight.Cast<DoubleStrike>(other);
        fight.Wait(3);
        var firstEnemyTick = fight.Damage("Rend").First(tick => tick.Target == fight.Enemy.Name);
        var otherEnemyTick = fight.Damage("Rend").First(tick => tick.Target == other.Name);

        using var check = new Checks(fight);
        check.Equal(3.0, firstEnemyTick.Time.TotalSeconds, 0.05);
        check.Equal(4.5, otherEnemyTick.Time.TotalSeconds, 0.05);
    }

    [Theory]
    [InlineData("Heart Splitter", 1.0)]
    [InlineData("Rupture", 0.5)]
    [InlineData("Reaver's Edge", 0.5)]
    [InlineData("Grim Carve", 0.5)]
    public void Serrated_Edge_Adds_20_Percent_To_The_Next_Rend_Ability(string ability, double share)
    {
        var usedUp = false;
        var rend = GundeRend.Added(fight => fight.Cast<BloodArc>(), fight =>
        {
            fight.Cast(ability);
            usedUp = !fight.Has(BloodArc.SerratedEdge);
        }, out var fight);

        using var check = new Checks(fight);
        check.Ratio(share + 0.2, rend / fight.Damage(ability).Sum(hit => hit.Value));
        check.True(usedUp);
    }

    [Theory]
    [InlineData("Reign in Blood")]
    [InlineData("Owed in Blood")]
    [InlineData("Slaughter")]
    [InlineData("Warbound")]
    public void Some_Abilities_Leave_Serrated_Edge(string ability)
    {
        var fight = StepFights.Gunde();
        fight.Apply(OwedInBlood.Buff, stacks: 1);

        fight.Cast<BloodArc>();

        fight.Cast(ability);

        Assert.True(fight.Has(BloodArc.SerratedEdge));
    }

    [Fact]
    public void Serrated_Edge_Does_Not_Interact_With_Bloodbound_Spirit()
    {
        var stillUp = false;
        var rend = GundeRend.Added(fight => fight.Cast<BloodArc>(), fight =>
        {
            fight.Set(Hero.SpiritPoints, 100);
            fight.Cast<BloodboundSpirit>();
            stillUp = fight.Has(BloodArc.SerratedEdge);
        }, out var fight);

        using var check = new Checks(fight);
        check.True(stillUp);
        check.Ratio(1.0, rend / fight.Damage<BloodboundSpirit>().Sum(hit => hit.Value));
    }

    [Fact]
    public void Serrated_Edge_Lasts_8_Seconds()
    {
        var fight = StepFights.Gunde();

        fight.Cast<BloodArc>();
        var end = fight.CompletedAt("Blood Arc") + 8;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.Has(BloodArc.SerratedEdge));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.Has(BloodArc.SerratedEdge));
    }

    [Theory]
    [InlineData(-0.1, 0.8)]
    [InlineData(0.1, 0.5)]
    public void Reign_In_Blood_Adds_30_Percent_To_Rend_For_12_Seconds(double offset, double share)
    {
        double RendAfterReign(bool strike, out StepDriver fight)
        {
            fight = StepFights.Gunde().WithoutDamageSpread();
            fight.Cast<ReignInBlood>();
            fight.WaitUntil(fight.CompletedAt("Reign in Blood") + 12 + offset);
            if (strike) fight.Cast<DoubleStrike>();
            return GundeRend.Dealt(fight);
        }

        var rend = RendAfterReign(true, out var fight) - RendAfterReign(false, out _);

        AssertRatio(share, rend / fight.Damage<DoubleStrike>().Sum(hit => hit.Value));
    }

    [Fact]
    public void Reign_In_Blood_And_Serrated_Edge_Add_Up()
    {
        var rend = GundeRend.Added(fight =>
        {
            fight.Cast<BloodArc>();
            fight.Cast<ReignInBlood>();
        }, fight => fight.Cast<HeartSplitter>(), out var fight);

        AssertRatio(1.5, rend / fight.Damage<HeartSplitter>().First().Value);
    }

    [Theory]
    [InlineData(10, 10.0)]
    [InlineData(15, 15.0)]
    [InlineData(50, 50.0)]
    [InlineData(150, 150.0)]
    public void Owed_In_Blood_Turns_Stacks_Into_Rend_Stacks(int stacks, double rendStacks)
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();
        fight.Apply(OwedInBlood.Buff, stacks: stacks);

        fight.Cast<OwedInBlood>();
        var stacksLeft = fight.Stacks(OwedInBlood.Buff);
        var rend = GundeRend.Dealt(fight);

        using var check = new Checks(fight);
        check.Ratio(rendStacks, rend / OwedInBloodRend(1));
        check.Equal(0, stacksLeft);
    }

    [Fact]
    public void Owed_In_Blood_Stacks_Are_Rend_Stacks_That_Tick()
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();
        fight.Apply(OwedInBlood.Buff, stacks: 10);

        fight.Cast<OwedInBlood>();

        using var check = new Checks(fight);
        check.Equal(10, fight.Stacks(Rend.Debuff, on: fight.Enemy));
        fight.Wait(3);
        var firstTick = fight.Damage("Rend")[0].Value;
        var oneStack = StepFights.Gunde().WithoutDamageSpread();
        oneStack.Apply(OwedInBlood.Buff, stacks: 1);
        oneStack.Cast<OwedInBlood>();
        oneStack.Wait(3);
        check.Ratio(10, firstTick / oneStack.Damage("Rend")[0].Value);
    }

    [Fact]
    public void Exsanguinate_Deals_30_Percent_Of_The_Rend_Including_The_Strikes_Own()
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();

        fight.Cast<HeartSplitter>();

        AssertRatio(0.3, fight.Damage("Exsanguinate").First().Value / fight.Damage<HeartSplitter>().First().Value);
    }

    [Fact]
    public void Exsanguinate_Leaves_Out_The_Rend_Already_Dealt()
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();

        fight.Cast<Rupture>();
        fight.WaitUntil(3.1);
        Assert.Single(fight.Damage("Rend"));

        fight.Cast<HeartSplitter>();
        var strikeRend = fight.Damage<HeartSplitter>().First().Value;
        var ruptureRendLeft = 0.9 * 0.5 * fight.Damage<Rupture>().First().Value;
        var expectedExsanguinate = 0.3 * (ruptureRendLeft + strikeRend);

        AssertRatio(expectedExsanguinate, fight.Damage("Exsanguinate").First().Value);
    }

    [Fact]
    public void Exsanguinate_Never_Crits()
    {
        var fight = StepFights.Gunde(crit: 1.0).WithoutDamageSpread();

        fight.Cast<HeartSplitter>();

        AssertRatio(0.3, fight.Damage("Exsanguinate").First().Value / fight.Damage<HeartSplitter>().First().Value);
    }

    [Fact]
    public void Exsanguinate_Counts_The_Rend_From_Owed_In_Blood()
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();
        fight.Apply(OwedInBlood.Buff, stacks: 10);

        fight.Cast<OwedInBlood>();

        fight.Cast<HeartSplitter>();
        var strikeRend = fight.Damage<HeartSplitter>().First().Value;
        var expectedExsanguinate = 0.3 * (OwedInBloodRend(10) + strikeRend);

        AssertRatio(expectedExsanguinate, fight.Damage("Exsanguinate").First().Value);
    }

    [Fact]
    public void Slaughter_Consumes_Rend_And_Bleeds_160_Percent_Of_It()
    {
        var rend = GundeRend.Of(fight => fight.Cast<ReaversEdge>());
        var fight = StepFights.Gunde().WithoutDamageSpread();

        fight.Cast<ReaversEdge>();
        var cast = fight.Seconds();

        fight.Cast<Slaughter>();
        fight.Wait(3.5);
        var ticks = fight.Ticks(Slaughter.DotEffectId);

        using var check = new Checks(fight);
        check.Equal(10, ticks.Count);
        for (var i = 0; i < Math.Min(10, ticks.Count); i++)
        {
            check.Equal(cast + 0.3 * (i + 1), ticks[i].Time.TotalSeconds, 0.02, what: $"tick {i + 1}'s time");
            check.Ratio(1.0, ticks[i].Value / ticks[0].Value, what: $"tick {i + 1} over the first");
        }
        check.Ratio(1.6, ticks.Sum(tick => tick.Value) / rend, what: "the bleed over the Rend");
        check.Equal(0, fight.Damage("Rend").Count);
    }

    [Fact]
    public void Slaughter_Takes_Only_The_Rend_Still_To_Deal()
    {
        var rend = GundeRend.Of(fight => fight.Cast<ReaversEdge>());
        var fight = StepFights.Gunde().WithoutDamageSpread();

        fight.Cast<ReaversEdge>();
        fight.WaitUntil(3.1);

        fight.Cast<Slaughter>();
        fight.Wait(3.5);

        AssertRatio(1.6 * 0.9 * rend, fight.Ticks(Slaughter.DotEffectId).Sum(tick => tick.Value));
    }

    [Fact]
    public void Slaughter_Bleeds_Each_Enemy_For_Its_Own_Rend()
    {
        var rendFight = StepFights.Gunde(enemies: 2).WithoutDamageSpread();
        rendFight.Cast<DoubleStrike>();
        rendFight.Cast<HeartSplitter>(rendFight.Enemies()[1]);
        var firstEnemyRend = GundeRend.Dealt(rendFight, rendFight.Enemy);
        var otherEnemyRend = GundeRend.Dealt(rendFight, rendFight.Enemies()[1]);

        var fight = StepFights.Gunde(enemies: 2).WithoutDamageSpread();
        var other = fight.Enemies()[1];
        fight.Cast<DoubleStrike>();
        fight.Cast<HeartSplitter>(other);

        double RendLeft(EnemyTarget enemy, double total) =>
            total - fight.Damage("Rend").Where(tick => tick.Target == enemy.Name).Sum(tick => tick.Value);
        var firstEnemyLeft = RendLeft(fight.Enemy, firstEnemyRend);
        var otherEnemyLeft = RendLeft(other, otherEnemyRend);

        fight.Cast<Slaughter>();
        fight.Wait(3.5);
        var ticks = fight.Ticks(Slaughter.DotEffectId);

        using var check = new Checks(fight);
        check.Equal(20, ticks.Count);
        check.Ratio(1.6 * firstEnemyLeft, ticks.Where(tick => tick.Target == fight.Enemy.Name).Sum(tick => tick.Value));
        check.Ratio(1.6 * otherEnemyLeft, ticks.Where(tick => tick.Target == other.Name).Sum(tick => tick.Value));
    }

    [Fact]
    public void Slaughter_Bleeds_The_Rend_From_Owed_In_Blood()
    {
        var fight = StepFights.Gunde().WithoutDamageSpread();
        fight.Apply(OwedInBlood.Buff, stacks: 10);

        fight.Cast<OwedInBlood>();

        fight.Cast<Slaughter>();
        fight.Wait(3.5);

        AssertRatio(1.6 * OwedInBloodRend(10), fight.Ticks(Slaughter.DotEffectId).Sum(tick => tick.Value));
    }

    [Theory]
    [InlineData(1.0, 0.0, 0.0)]
    [InlineData(0.0, 0.3, 0.0)]
    [InlineData(0.0, 0.0, 0.5)]
    public void Slaughter_Takes_No_Damage_Amplification_Of_Its_Own(double crit, double expertise, double haste)
    {
        var fight = StepFights.Gunde(crit: crit, expertise: expertise, haste: haste).WithoutDamageSpread();

        fight.Cast<ReaversEdge>();
        fight.Cast<Slaughter>();
        fight.Wait(3.5);
        var ticks = fight.Ticks(Slaughter.DotEffectId);

        var expectedDamage = 1.6 * 0.5 * fight.Damage<ReaversEdge>().Sum(hit => hit.Value);
        var actualDamage = ticks.Sum(tick => tick.Value);

        using var check = new Checks(fight);
        check.Ratio(expectedDamage, actualDamage);
        check.False(ticks.Any(tick => tick.IsCrit), "a crit tick");
    }

    [Theory]
    [InlineData(-0.1, 1.6 * 1.2)]
    [InlineData(0.1, 1.6)]
    public void Open_Wounds_Adds_20_Percent_To_The_Next_Slaughter_For_18_Seconds(double offset, double multiplier)
    {
        var rupturesRend = GundeRend.Of(fight => fight.Cast<Rupture>());
        var fight = StepFights.Gunde().WithoutDamageSpread();

        fight.Cast<Rupture>();
        fight.WaitUntil(fight.CompletedAt("Rupture") + 18 + offset);
        var rendLeft = rupturesRend - fight.Damage("Rend").Sum(tick => tick.Value);

        fight.Cast<Slaughter>();
        fight.Wait(3.5);

        using var check = new Checks(fight);
        check.Ratio(multiplier * rendLeft, fight.Ticks(Slaughter.DotEffectId).Sum(tick => tick.Value));
        check.False(fight.Has(Rupture.OpenWounds, on: fight.Enemy));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.5)]
    public void Bloodbound_Spirit_Pulses_Every_1_5_Seconds_Whatever_The_Haste(double haste)
    {
        var fight = StepFights.Gunde(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<BloodboundSpirit>();
        fight.Wait(7);
        var times = fight.Damage<BloodboundSpirit>().Select(hit => hit.Time.TotalSeconds).ToList();

        using var check = new Checks(fight);
        check.Equal(5, times.Count);
        for (var i = 0; i < Math.Min(5, times.Count); i++) check.Equal(0.035 + 1.5 * i, times[i], 0.01, what: $"pulse {i + 1}'s time");
    }

    [Theory]
    [InlineData("Heart Splitter", -0.1, 1.25)]
    [InlineData("Heart Splitter", 0.1, 1.0)]
    [InlineData("Grim Carve", -0.5, 1.25)]
    [InlineData("Grim Carve", 0.1, 1.0)]
    public void Bloodbound_Spirit_Makes_Heart_Splitter_And_Grim_Carve_Deal_25_Percent_More_For_20_Seconds(string ability, double offset,
        double multiplier)
    {
        var plainScenario = StepFights.Gunde().WithoutDamageSpread();
        plainScenario.Cast(ability);
        var plainHit = plainScenario.Damage(ability).First().Value;

        var fight = StepFights.Gunde().WithoutDamageSpread();
        fight.Set(Hero.SpiritPoints, 100);
        fight.Cast<BloodboundSpirit>();
        fight.WaitUntil(fight.CompletedAt("Bloodbound Spirit") + 20 + offset);

        fight.Cast(ability);

        AssertRatio(multiplier, fight.Damage(ability).First().Value / plainHit);
    }

    [Fact]
    public void A_Spirit_Refund_Comes_With_The_First_Hit()
    {
        var fight = StepFights.Gunde(spirit: 0.2);
        fight.ForceProcs(key => key == Hero.SpiritRefundProc ? true : null);
        fight.Remove(OwedInBlood.Buff);

        fight.StartCast<GrimCarve>();
        fight.Wait(0.3);

        using var check = new Checks(fight);
        check.Equal(1, fight.Damage<GrimCarve>().Count);
        check.Equal(1, fight.Amount(Hero.SpiritPoints), 0.01);
    }
}
