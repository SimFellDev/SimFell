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
        var f = StepFights.Rime();
        Assert.Equal(0, f.Amount(Rime.Anima));

        f.Cast<FrostBolt>();

        using var check = new Checks(f);
        check.Equal(3, f.Amount(Rime.Anima));
        check.Seconds(f.CompletedAt("Frost Bolt"), f.Gains("Anima").Single().Time.TotalSeconds);
    }

    [Fact]
    public void Nine_Anima_Make_A_Winter_Orb_And_Anima_Starts_Again_From_0()
    {
        var f = StepFights.Rime();

        f.Cast<FrostBolt>();
        f.Cast<FrostBolt>();

        using var check = new Checks(f);
        check.Equal(0, f.RimeOf().WinterOrbs, what: "orbs at 6 Anima");
        f.Cast<FrostBolt>();
        check.Equal(1, f.RimeOf().WinterOrbs);
        check.Equal(0, f.Amount(Rime.Anima));
    }

    [Fact]
    public void Anima_Past_9_Is_Kept_After_The_Orb()
    {
        var f = StepFights.Rime();
        f.Set(Rime.Anima, 8);

        f.Cast<FrostBolt>();

        using var check = new Checks(f);
        check.Equal(1, f.RimeOf().WinterOrbs);
        check.Equal(2, f.Amount(Rime.Anima));
    }

    [Fact]
    public void Cold_Snap_Gives_1_Winter_Orb()
    {
        var f = StepFights.Rime();

        f.Cast<ColdSnap>();

        Assert.Equal(1, f.RimeOf().WinterOrbs);
    }

    [Fact]
    public void Winter_Orbs_Stop_At_5()
    {
        var f = StepFights.Rime();
        f.RimeOf().WinterOrbs = 5;

        f.Cast<ColdSnap>();

        using var check = new Checks(f);
        check.Equal(5, f.RimeOf().WinterOrbs);
        check.Equal(1, f.Overflows("Winter Orbs").Count, what: "orbs lost");
    }

    [Theory]
    [InlineData("Glacial Blast")]
    [InlineData("Ice Comet")]
    public void Glacial_Blast_And_Ice_Comet_Cost_2_Winter_Orbs(string spender)
    {
        var f = StepFights.Rime();
        f.RimeOf().WinterOrbs = 3;

        f.Cast(spender);

        Assert.Equal(1, f.RimeOf().WinterOrbs);
    }

    [Theory]
    [InlineData("Glacial Blast")]
    [InlineData("Ice Comet")]
    public void Glacial_Blast_And_Ice_Comet_Cannot_Be_Cast_With_1_Winter_Orb(string spender)
    {
        var f = StepFights.Rime();
        f.RimeOf().WinterOrbs = 1;

        var attempt = f.TryCast(spender);

        using var check = new Checks(f);
        check.False(attempt.Succeeded);
        check.Equal(1, f.RimeOf().WinterOrbs);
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
        var f = StepFights.Rime(talents: [IcyTalons.TalentId]);
        f.RimeOf().WinterOrbs = orbs;

        f.Cast(spender);
        f.Wait(5.0);

        using var check = new Checks(f);
        check.Equal(0, f.RimeOf().WinterOrbs);
        check.Equal(orbs, f.Damage(spender).Count, what: "strikes");
    }

    [Theory]
    [InlineData("Talon Strike")]
    [InlineData("Rising Talons")]
    public void Icy_Talons_Spenders_Cannot_Be_Cast_With_0_Winter_Orbs(string spender)
    {
        var f = StepFights.Rime(talents: [IcyTalons.TalentId]);

        Assert.False(f.TryCast(spender).Succeeded);
    }

    [Theory]
    [InlineData(0.0, 1)]
    [InlineData(0.0, 3)]
    [InlineData(0.5, 1)]
    [InlineData(0.5, 3)]
    public void Bursting_Ice_Gives_1_Anima_Per_Pulse_Whatever_The_Number_Of_Enemies(double haste, int enemies)
    {
        var f = StepFights.Rime(haste: haste, enemies: enemies);

        f.Cast<BurstingIce>();
        f.Wait(4.0);

        int pulses = f.Damage<BurstingIce>().Select(hit => hit.Time).Distinct().Count();
        var gains = f.Gains("Anima");

        using var check = new Checks(f);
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
        var f = StepFights.Rime(haste: haste, talents: [.. talents]);
        if (soulfrost) f.Apply(SoulfrostTorrent.Buff);

        f.Cast<FreezingTorrent>();
        f.Wait(1.0);

        int ticks = f.Damage<FreezingTorrent>().Count;
        var gains = f.Gains("Anima");

        using var check = new Checks(f);
        check.Equal(ticks, gains.Count, what: "Anima gains");
        check.True(gains.All(gain => gain.Value == 1), "every gain is 1 Anima");
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.4)]
    public void Wrath_Of_Winter_Gives_A_Winter_Orb_Every_4_Seconds_Over_1_Plus_Haste(double haste)
    {
        var f = StepFights.Rime(haste: haste);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<WrathOfWinter>();
        f.Wait(20.0);

        var orbs = f.Gains("Winter Orbs").Take(5).ToList();
        double period = 4.0 / (1 + haste + 0.3);

        using var check = new Checks(f);
        check.Equal(5, orbs.Count, what: "orbs gained");
        check.Seconds(f.CompletedAt("Wrath of Winter"), orbs[0].Time.TotalSeconds, what: "the first orb's time");
        for (int i = 1; i < orbs.Count; i++)
            check.Seconds(period, (orbs[i].Time - orbs[i - 1].Time).TotalSeconds, what: $"time between orb {i} and orb {i + 1}");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(5)]
    public void Burstbolter_Gives_1_Anima_When_The_Frost_Bolt_Hits(int enemies)
    {
        var f = StepFights.Rime(enemies: enemies, talents: [Burstbolter.TalentId]);

        f.Cast<FrostBolt>();
        f.Wait(1.0);

        var gains = f.Gains("Anima");

        using var check = new Checks(f);
        check.Equal(2, gains.Count, what: "Anima gains");
        check.Equal(3, gains[0].Value, what: "the cast's Anima");
        check.Seconds(f.CompletedAt("Frost Bolt"), gains[0].Time.TotalSeconds, what: "the cast's Anima time");
        check.Equal(1, gains[1].Value, what: "Burstbolter's Anima");
        check.Seconds(f.Damage<FrostBolt>().Single().Time.TotalSeconds, gains[1].Time.TotalSeconds, what: "Burstbolter's Anima time");
    }

    [Theory]
    [InlineData(true, 3)]
    [InlineData(false, 0)]
    public void Bursting_Swallows_Gives_1_Anima_Per_Swallow_That_Triggers_It(bool triggers, int anima)
    {
        var f = StepFights.Rime(talents: [BurstingSwallows.TalentId]);
        f.ForceProcs(key => key == BurstingSwallows.ProcKey ? triggers : null);

        f.Cast<ColdSnap>();
        f.Wait(3.0);

        using var check = new Checks(f);
        check.Equal(3, f.Damage("Frost Swallows").Count);
        check.Equal(anima, f.Amount(Rime.Anima));
    }
}
