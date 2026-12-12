using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Tests.Functional;

public class RimeAbilities
{

    [Theory]
    [InlineData("Frost Bolt")]
    [InlineData("Cold Snap")]
    [InlineData("Ice Comet")]
    [InlineData("Glacial Blast")]
    [InlineData("Bursting Ice")]
    [InlineData("Freezing Torrent")]
    public void Damaging_Abilities_Deal_Damage(string ability)
    {
        var fight = StepFights.Rime();
        fight.RimeOf().WinterOrbs = 2;

        fight.Cast(ability);
        fight.Wait(4.0);

        Assert.NotEmpty(fight.Damage(ability));
        Assert.All(fight.Damage(ability), hit => Assert.True(hit.Value > 0));
    }

    [Theory]
    [InlineData("Frost Bolt")]
    [InlineData("Cold Snap")]
    [InlineData("Glacial Blast")]
    [InlineData("Freezing Torrent")]
    public void Single_Target_Abilities_Hit_Only_The_Chosen_Enemy(string ability)
    {
        var fight = StepFights.Rime(enemies: 2);
        fight.RimeOf().WinterOrbs = 2;
        var second = fight.Enemies()[1];

        fight.Cast(ability, target: second);
        fight.Wait(4.0);

        Assert.NotEmpty(fight.Damage(ability));
        Assert.All(fight.Damage(ability), hit => Assert.Equal(second.Name, hit.Target));
    }

    [Theory]
    [InlineData("Bursting Ice")]
    [InlineData("Ice Comet")]
    public void Area_Abilities_Hit_Every_Enemy(string ability)
    {
        var fight = StepFights.Rime(enemies: 3);
        fight.RimeOf().WinterOrbs = 2;

        fight.Cast(ability);
        fight.Wait(4.0);

        Assert.Equal(3, fight.Damage(ability).Select(hit => hit.Target).Distinct().Count());
    }

    [Fact]
    public void Cold_Snap_Has_2_Charges()
    {
        var fight = StepFights.Rime();
        Assert.Equal(2, fight.Charges<ColdSnap>());

        fight.Cast<ColdSnap>();
        fight.Cast<ColdSnap>();

        Assert.Equal(0, fight.Charges<ColdSnap>());
        Assert.False(fight.TryCast<ColdSnap>().Succeeded);
    }

    [Fact]
    public void Ice_Blitz_Gives_20_Percent_More_Damage_For_20_Seconds_Without_Using_The_Global_Cooldown()
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();

        plainScenario.Cast<FrostBolt>();
        var plainBoltDamage = plainScenario.Damage<FrostBolt>().Single().Value;

        var blitzScenario = StepFights.Rime().WithoutDamageSpread();

        blitzScenario.Cast<IceBlitz>();

        using var check = new Checks(blitzScenario);
        check.Equal(0.0, blitzScenario.Seconds());
        check.True(blitzScenario.Has(IceBlitz.Buff));

        blitzScenario.Cast<FrostBolt>();
        var blitzBoltDamage = blitzScenario.Damage<FrostBolt>().Single().Value;
        check.Ratio(1.2, blitzBoltDamage / plainBoltDamage);

        blitzScenario.WaitUntil(19.9);
        check.True(blitzScenario.Has(IceBlitz.Buff));
        blitzScenario.WaitUntil(20.1);
        check.False(blitzScenario.Has(IceBlitz.Buff));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Each_Swallow_Hit_Extends_Ice_Blitz_By_0_1_Seconds(bool withFlight)
    {
        var fight = StepFights.Rime();

        fight.Cast<IceBlitz>();
        var start = fight.CompletedAt("Ice Blitz");
        if (withFlight) fight.Cast<FlightOfTheNavir>();

        fight.Cast<ColdSnap>();
        fight.Wait(3.0);
        var swallowHits = fight.Damage("Frost Swallows").Count;
        var end = start + 20.0 + 0.1 * swallowHits;

        using var check = new Checks(fight);
        check.True(swallowHits > 0, "the swallows hit");
        fight.WaitUntil(end - 0.1);
        check.True(fight.Has(IceBlitz.Buff));
        fight.WaitUntil(end + 0.1);
        check.False(fight.Has(IceBlitz.Buff));
    }

    [Fact]
    public void Swallows_From_Every_Source_Extend_Ice_Blitz_By_0_1_Seconds_Each()
    {
        var fight = StepFights.Rime(talents: [CascadingBlitz.TalentId, BurstingSwallows.TalentId]);
        var rolls = 0;
        fight.ForceProcs(key => key == BurstingSwallows.ProcKey ? rolls++ < 2 : null);

        fight.Cast<IceBlitz>();
        var start = fight.CompletedAt("Ice Blitz");
        fight.Cast<FlightOfTheNavir>();

        fight.Cast<ColdSnap>();
        fight.Wait(4.0);
        var swallowHits = fight.Damage("Frost Swallows").Count;
        var end = start + 20.0 + 0.1 * swallowHits;

        using var check = new Checks(fight);
        check.True(swallowHits > 8, "swallows beyond the Cold Snap's 8 hit");
        fight.WaitUntil(end - 0.1);
        check.True(fight.Has(IceBlitz.Buff));
        fight.WaitUntil(end + 0.1);
        check.False(fight.Has(IceBlitz.Buff));
    }

    [Fact]
    public void Winters_Blessing_Adds_20_Percent_Spirit_For_20_Seconds_Without_Using_The_Global_Cooldown()
    {
        var fight = StepFights.Rime();

        using var check = new Checks(fight);
        check.Equal(0.0, fight.Spirit());

        fight.Cast<WintersBlessing>();
        check.Equal(0.0, fight.Seconds());
        check.Equal(0.2, fight.Spirit());

        fight.WaitUntil(19.9);
        check.Equal(0.2, fight.Spirit());
        fight.WaitUntil(20.1);
        check.Equal(0.0, fight.Spirit());
    }

    [Fact]
    public void Flight_Of_The_Navir_Lasts_20_Seconds()
    {
        var fight = StepFights.Rime();

        fight.Cast<FlightOfTheNavir>();
        var start = fight.CompletedAt("Flight of the Navir");

        using var check = new Checks(fight);
        check.True(fight.Has(FlightOfTheNavir.Buff));

        fight.WaitUntil(start + 19.9);
        check.True(fight.Has(FlightOfTheNavir.Buff));
        fight.WaitUntil(start + 20.1);
        check.False(fight.Has(FlightOfTheNavir.Buff));
    }

    [Fact]
    public void Cold_Snap_With_Flight_Of_The_Navir_Sends_The_5_Circling_Swallows_Too()
    {
        var fight = StepFights.Rime();

        fight.Cast<FlightOfTheNavir>();

        fight.Cast<ColdSnap>();
        fight.Wait(3.0);

        Assert.Equal(5 + 3, fight.Damage("Frost Swallows").Count);
    }

    [Theory]
    [InlineData(false, false, 0.0)]
    [InlineData(false, false, 0.25)]
    [InlineData(false, false, 0.5)]
    [InlineData(false, false, 1.0)]
    [InlineData(true, false, 0.0)]
    [InlineData(true, false, 0.25)]
    [InlineData(true, false, 0.5)]
    [InlineData(true, false, 1.0)]
    [InlineData(false, true, 0.0)]
    [InlineData(false, true, 0.25)]
    [InlineData(false, true, 0.5)]
    [InlineData(false, true, 1.0)]
    [InlineData(true, true, 0.0)]
    [InlineData(true, true, 0.25)]
    [InlineData(true, true, 0.5)]
    [InlineData(true, true, 1.0)]
    public void Every_Torrent_Tick_Sends_A_Circling_Swallow(bool supreme, bool soulfrost, double haste)
    {
        var talents = new List<int>();
        if (supreme) talents.Add(SupremeTorrent.TalentId);
        if (soulfrost) talents.Add(SoulfrostTorrent.TalentId);
        var fight = StepFights.Rime(haste: haste, talents: [.. talents]);

        fight.Cast<FlightOfTheNavir>();
        if (soulfrost) fight.Apply(SoulfrostTorrent.Buff);

        fight.Cast<FreezingTorrent>();
        fight.Wait(2.0);

        var ticks = fight.Damage<FreezingTorrent>().Count;
        var orbs = fight.Gains("Winter Orbs").Sum(gain => gain.Value);

        Assert.Equal(ticks + 3 * orbs, fight.Damage("Frost Swallows").Count);
    }

    [Fact]
    public void Wrath_Of_Winter_Gives_20_Percent_More_Damage_For_20_Seconds()
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();

        plainScenario.Cast<FrostBolt>();
        var plainBoltDamage = plainScenario.Damage<FrostBolt>().Single().Value;

        var wrathScenario = StepFights.Rime().WithoutDamageSpread();
        wrathScenario.Set(Hero.SpiritPoints, 100);

        wrathScenario.Cast<WrathOfWinter>();
        var start = wrathScenario.CompletedAt("Wrath of Winter");

        using var check = new Checks(wrathScenario);
        check.True(wrathScenario.Has(WrathOfWinter.Buff));

        wrathScenario.Cast<FrostBolt>();
        var wrathBoltDamage = wrathScenario.Damage<FrostBolt>().Single().Value;
        check.Ratio(1.2, wrathBoltDamage / plainBoltDamage);

        wrathScenario.WaitUntil(start + 19.9);
        check.True(wrathScenario.Has(WrathOfWinter.Buff));
        wrathScenario.WaitUntil(start + 20.1);
        check.False(wrathScenario.Has(WrathOfWinter.Buff));
    }

    [Fact]
    public void Ice_Blitz_And_Wrath_Of_Winter_Damage_Bonuses_Multiply()
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();

        plainScenario.Cast<FrostBolt>();
        var plainBoltDamage = plainScenario.Damage<FrostBolt>().Single().Value;

        var bothScenario = StepFights.Rime().WithoutDamageSpread();
        bothScenario.Set(Hero.SpiritPoints, 100);

        bothScenario.Cast<IceBlitz>();
        bothScenario.Cast<WrathOfWinter>();
        bothScenario.Cast<FrostBolt>();
        var bothBoltDamage = bothScenario.Damage<FrostBolt>().Single().Value;

        AssertRatio(1.2 * 1.2, bothBoltDamage / plainBoltDamage);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.4)]
    public void Glacial_Blast_Is_Instant_And_Costs_2_Orbs_During_Wrath_Of_Winter(double haste)
    {
        var fight = StepFights.Rime(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<WrathOfWinter>();
        fight.RimeOf().WinterOrbs = 3;

        fight.Cast<GlacialBlast>();

        using var check = new Checks(fight);
        check.Equal(0.0, fight.LastCastDuration("Glacial Blast"));
        check.Equal(1, fight.RimeOf().WinterOrbs);
    }

    [Fact]
    public void Bursting_Ice_Debuffs_The_Target_And_Gives_Winters_Embrace_For_3_Seconds()
    {
        var fight = StepFights.Rime();

        fight.Cast<BurstingIce>();
        var start = fight.CompletedAt("Bursting Ice");

        using var check = new Checks(fight);
        check.True(fight.Has(BurstingIce.Debuff, on: fight.Enemy));
        check.True(fight.Has(BurstingIce.WintersEmbrace));

        fight.WaitUntil(start + 2.9);
        check.True(fight.Has(BurstingIce.Debuff, on: fight.Enemy));
        check.True(fight.Has(BurstingIce.WintersEmbrace));
        fight.WaitUntil(start + 3.1);
        check.False(fight.Has(BurstingIce.Debuff, on: fight.Enemy));
        check.False(fight.Has(BurstingIce.WintersEmbrace));
    }

    [Fact]
    public void Gaining_A_Winter_Orb_Sends_3_Frost_Swallows()
    {
        var fight = StepFights.Rime();

        fight.Cast<ColdSnap>();
        fight.Wait(3.0);

        Assert.Equal(3, fight.Damage("Frost Swallows").Count);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(10)]
    [InlineData(20)]
    public void Bursting_Ice_Pulses_Lose_Damage_Past_5_Enemies(int enemies)
    {
        StepDriver Fight(int enemyCount)
        {
            var fight = StepFights.Rime(enemies: enemyCount).WithoutDamageSpread();

            fight.Cast<BurstingIce>();
            fight.Wait(4.0);
            return fight;
        }

        var alone = Fight(1).FirstHitOnEachEnemy("Bursting Ice").Single();
        var crowd = Fight(enemies).FirstHitOnEachEnemy("Bursting Ice");

        var expected = enemies <= 5 ? 1.0 : Math.Sqrt(5.0 / enemies);

        using var check = new Checks();
        check.Equal(enemies, crowd.Count, what: "enemies hit");
        for (var i = 0; i < crowd.Count; i++)
            check.Ratio(expected, crowd[i] / alone, what: $"enemy {i + 1}");
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(24)]
    [InlineData(48)]
    public void Ice_Comet_Loses_Damage_Past_12_Enemies(int enemies)
    {
        StepDriver Fight(int enemyCount)
        {
            var fight = StepFights.Rime(enemies: enemyCount).WithoutDamageSpread();
            fight.RimeOf().WinterOrbs = 2;

            fight.Cast<IceComet>();
            fight.Wait(4.0);
            return fight;
        }

        var alone = Fight(1).FirstHitOnEachEnemy("Ice Comet").Single();
        var crowd = Fight(enemies).FirstHitOnEachEnemy("Ice Comet");

        var expected = enemies <= 12 ? 1.0 : Math.Sqrt(12.0 / enemies);

        using var check = new Checks();
        check.Equal(enemies, crowd.Count, what: "enemies hit");
        for (var i = 0; i < crowd.Count; i++)
            check.Ratio(expected, crowd[i] / alone, what: $"enemy {i + 1}");
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(24)]
    [InlineData(48)]
    public void Rising_Talons_Loses_Damage_Past_12_Enemies(int enemies)
    {
        StepDriver Fight(int enemyCount)
        {
            var fight = StepFights.Rime(enemies: enemyCount, talents: [IcyTalons.TalentId]).WithoutDamageSpread();
            fight.RimeOf().WinterOrbs = 1;

            fight.Cast<RisingTalons>();
            fight.Wait(5.0);
            return fight;
        }

        var alone = Fight(1).FirstHitOnEachEnemy("Rising Talons").Single();
        var crowd = Fight(enemies).FirstHitOnEachEnemy("Rising Talons");

        var expected = enemies <= 12 ? 1.0 : Math.Sqrt(12.0 / enemies);

        using var check = new Checks();
        check.Equal(enemies, crowd.Count, what: "enemies hit");
        for (var i = 0; i < crowd.Count; i++)
            check.Ratio(expected, crowd[i] / alone, what: $"enemy {i + 1}");
    }

    [Theory]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(24)]
    [InlineData(36)]
    public void Glacial_Assault_Explosion_Loses_Damage_Past_12_Enemies_Not_Counting_The_Target(int enemiesHit)
    {
        StepDriver Fight(int hit)
        {
            var fight = StepFights.Rime(enemies: 1 + hit, talents: [GlacialAssault.TalentId]).WithoutDamageSpread();
            fight.Apply(GlacialAssault.Buff, stacks: 4);
            fight.RimeOf().WinterOrbs = 2;

            fight.Cast<GlacialBlast>();
            fight.Wait(3.0);
            return fight;
        }

        var alone = Fight(1).FirstHitOnEachEnemy("Glacial Assault").Single();
        var crowd = Fight(enemiesHit).FirstHitOnEachEnemy("Glacial Assault");

        var expected = enemiesHit <= 12 ? 1.0 : Math.Sqrt(12.0 / enemiesHit);

        using var check = new Checks();
        check.Equal(enemiesHit, crowd.Count, what: "enemies hit");
        for (var i = 0; i < crowd.Count; i++)
            check.Ratio(expected, crowd[i] / alone, what: $"enemy {i + 1}");
    }

    [Theory]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(10)]
    [InlineData(20)]
    public void Coalescing_Frost_Eruption_Hits_Its_Enemy_In_Full_And_The_Others_Lose_Damage_Past_5(int enemies)
    {
        StepDriver Fight(int enemyCount)
        {
            var fight = StepFights.Rime(enemies: enemyCount, talents: [CoalescingFrost.TalentId]).WithoutDamageSpread();

            fight.Cast<FreezingTorrent>();
            fight.Wait(6.0);
            return fight;
        }

        var alone = Fight(1).FirstHitOnEachEnemy("Coalescing Frost").Single();
        var crowd = Fight(enemies);
        var stacked = crowd.Damage<FreezingTorrent>()[0].Target;
        var eruption = crowd.Damage("Coalescing Frost").GroupBy(h => h.Target).Select(g => g.First()).ToList();

        var around = enemies - 1;
        var expectedAround = around <= 5 ? 1.0 : Math.Sqrt(5.0 / around);

        using var check = new Checks();
        check.Equal(enemies, eruption.Count, what: "enemies hit");
        foreach (var hit in eruption)
            check.Ratio(hit.Target == stacked ? 1.0 : expectedAround, hit.Value / alone, what: hit.Target == stacked ? "the stacked enemy" : hit.Target);
    }
}
