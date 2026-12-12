using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Tests.Functional;

public class RimeResourceEconomy
{
    [Fact]
    public void Frost_Bolt_Gives_3_Anima_When_The_Cast_Completes()
    {
        var fight = StepFights.Rime();
        Assert.Equal(0, fight.Amount(Rime.Anima));

        fight.Cast<FrostBolt>();

        using var check = new Checks(fight);
        check.Equal(3, fight.Amount(Rime.Anima));
        check.Seconds(fight.CompletedAt("Frost Bolt"), fight.Gains("Anima").Single().Time.TotalSeconds);
    }

    [Fact]
    public void Nine_Anima_Make_A_Winter_Orb_And_Anima_Starts_Again_From_0()
    {
        var fight = StepFights.Rime();

        fight.Cast<FrostBolt>();
        fight.Cast<FrostBolt>();

        using var check = new Checks(fight);
        check.Equal(0, fight.RimeOf().WinterOrbs, what: "orbs at 6 Anima");
        fight.Cast<FrostBolt>();
        check.Equal(1, fight.RimeOf().WinterOrbs);
        check.Equal(0, fight.Amount(Rime.Anima));
    }

    [Fact]
    public void Anima_Past_9_Is_Kept_After_The_Orb()
    {
        var fight = StepFights.Rime();
        fight.Set(Rime.Anima, 8);

        fight.Cast<FrostBolt>();

        using var check = new Checks(fight);
        check.Equal(1, fight.RimeOf().WinterOrbs);
        check.Equal(2, fight.Amount(Rime.Anima));
    }

    [Fact]
    public void Cold_Snap_Gives_1_Winter_Orb()
    {
        var fight = StepFights.Rime();

        fight.Cast<ColdSnap>();

        Assert.Equal(1, fight.RimeOf().WinterOrbs);
    }

    [Fact]
    public void Winter_Orbs_Stop_At_5()
    {
        var fight = StepFights.Rime();
        fight.RimeOf().WinterOrbs = 5;

        fight.Cast<ColdSnap>();

        using var check = new Checks(fight);
        check.Equal(5, fight.RimeOf().WinterOrbs);
        check.Equal(1, fight.Overflows("Winter Orbs").Count, what: "orbs lost");
    }

    [Theory]
    [InlineData("Glacial Blast")]
    [InlineData("Ice Comet")]
    public void Glacial_Blast_And_Ice_Comet_Cost_2_Winter_Orbs(string spender)
    {
        var fight = StepFights.Rime();
        fight.RimeOf().WinterOrbs = 3;

        fight.Cast(spender);

        Assert.Equal(1, fight.RimeOf().WinterOrbs);
    }

    [Theory]
    [InlineData("Glacial Blast")]
    [InlineData("Ice Comet")]
    public void Glacial_Blast_And_Ice_Comet_Cannot_Be_Cast_With_1_Winter_Orb(string spender)
    {
        var fight = StepFights.Rime();
        fight.RimeOf().WinterOrbs = 1;

        var attempt = fight.TryCast(spender);

        using var check = new Checks(fight);
        check.False(attempt.Succeeded);
        check.Equal(1, fight.RimeOf().WinterOrbs);
    }

    [Theory]
    [InlineData("Talon Strike", 1)]
    [InlineData("Talon Strike", 2)]
    [InlineData("Talon Strike", 3)]
    [InlineData("Talon Strike", 4)]
    [InlineData("Talon Strike", 5)]
    [InlineData("Rising Talons", 1)]
    [InlineData("Rising Talons", 2)]
    [InlineData("Rising Talons", 3)]
    [InlineData("Rising Talons", 4)]
    [InlineData("Rising Talons", 5)]
    public void Icy_Talons_Spenders_Use_Up_All_Winter_Orbs_And_Strike_Once_Per_Orb(string spender, int orbs)
    {
        var fight = StepFights.Rime(talents: [IcyTalons.TalentId]);
        fight.RimeOf().WinterOrbs = orbs;

        fight.Cast(spender);
        fight.Wait(5.0);

        using var check = new Checks(fight);
        check.Equal(0, fight.RimeOf().WinterOrbs);
        check.Equal(orbs, fight.Damage(spender).Count, what: "strikes");
    }

    [Theory]
    [InlineData("Talon Strike")]
    [InlineData("Rising Talons")]
    public void Icy_Talons_Spenders_Cannot_Be_Cast_With_0_Winter_Orbs(string spender)
    {
        var fight = StepFights.Rime(talents: [IcyTalons.TalentId]);

        Assert.False(fight.TryCast(spender).Succeeded);
    }

    [Theory]
    [InlineData(0.0, 1)]
    [InlineData(0.0, 3)]
    [InlineData(0.5, 1)]
    [InlineData(0.5, 3)]
    public void Bursting_Ice_Gives_1_Anima_Per_Pulse_Whatever_The_Number_Of_Enemies(double haste, int enemies)
    {
        var fight = StepFights.Rime(haste: haste, enemies: enemies);

        fight.Cast<BurstingIce>();
        fight.Wait(4.0);

        var pulses = fight.Damage<BurstingIce>().Select(hit => hit.Time).Distinct().Count();
        var gains = fight.Gains("Anima");

        using var check = new Checks(fight);
        check.Equal(pulses, gains.Count, what: "Anima gains");
        check.True(gains.All(gain => gain.Value == 1), "every gain is 1 Anima");
    }

    [Theory]
    [InlineData(false, false, 0.0)]
    [InlineData(false, false, 0.5)]
    [InlineData(true, false, 0.0)]
    [InlineData(true, false, 0.5)]
    [InlineData(false, true, 0.0)]
    [InlineData(false, true, 0.5)]
    [InlineData(true, true, 0.0)]
    [InlineData(true, true, 0.5)]
    public void Freezing_Torrent_Gives_1_Anima_Per_Tick(bool supreme, bool soulfrost, double haste)
    {
        var talents = new List<int>();
        if (supreme) talents.Add(SupremeTorrent.TalentId);
        if (soulfrost) talents.Add(SoulfrostTorrent.TalentId);
        var fight = StepFights.Rime(haste: haste, talents: [.. talents]);
        if (soulfrost) fight.Apply(SoulfrostTorrent.Buff);

        fight.Cast<FreezingTorrent>();
        fight.Wait(1.0);

        var ticks = fight.Damage<FreezingTorrent>().Count;
        var gains = fight.Gains("Anima");

        using var check = new Checks(fight);
        check.Equal(ticks, gains.Count, what: "Anima gains");
        check.True(gains.All(gain => gain.Value == 1), "every gain is 1 Anima");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.4)]
    public void Wrath_Of_Winter_Gives_A_Winter_Orb_Every_4_Seconds_Over_1_Plus_Haste(double haste)
    {
        var fight = StepFights.Rime(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<WrathOfWinter>();
        fight.Wait(20.0);

        var orbs = fight.Gains("Winter Orbs").Take(5).ToList();
        var period = 4.0 / (1 + haste + 0.3);

        using var check = new Checks(fight);
        check.Equal(5, orbs.Count, what: "orbs gained");
        check.Seconds(fight.CompletedAt("Wrath of Winter"), orbs[0].Time.TotalSeconds, what: "the first orb's time");
        for (var i = 1; i < orbs.Count; i++)
            check.Seconds(period, (orbs[i].Time - orbs[i - 1].Time).TotalSeconds, what: $"time between orb {i} and orb {i + 1}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void Burstbolter_Gives_1_Anima_When_The_Frost_Bolt_Hits(int enemies)
    {
        var fight = StepFights.Rime(enemies: enemies, talents: [Burstbolter.TalentId]);

        fight.Cast<FrostBolt>();
        fight.Wait(1.0);

        var gains = fight.Gains("Anima");

        using var check = new Checks(fight);
        check.Equal(2, gains.Count, what: "Anima gains");
        check.Equal(3, gains[0].Value, what: "the cast's Anima");
        check.Seconds(fight.CompletedAt("Frost Bolt"), gains[0].Time.TotalSeconds, what: "the cast's Anima time");
        check.Equal(1, gains[1].Value, what: "Burstbolter's Anima");
        check.Seconds(fight.Damage<FrostBolt>().Single().Time.TotalSeconds, gains[1].Time.TotalSeconds, what: "Burstbolter's Anima time");
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Bursting_Swallows_Gives_1_Anima_Per_Swallow_That_Triggers_It(bool triggers, int anima)
    {
        var fight = StepFights.Rime(talents: [BurstingSwallows.TalentId]);
        fight.ForceProcs(key => key == BurstingSwallows.ProcKey ? triggers : null);

        fight.Cast<ColdSnap>();
        fight.Wait(3.0);

        using var check = new Checks(fight);
        check.Equal(3, fight.Damage("Frost Swallows").Count);
        check.Equal(anima, fight.Amount(Rime.Anima));
    }
}
