using FellowshipSim.Core.Customization.WeaponAbilities;

namespace FellowshipSim.Tests.Functional;

public class WeaponChronoshift
{
    [Theory]
    [InlineData("Rime", 0.0)]
    [InlineData("Rime", 0.2)]
    [InlineData("Rime", 0.5)]
    [InlineData("Ardeos", 0.0)]
    [InlineData("Ardeos", 0.2)]
    [InlineData("Ardeos", 0.5)]
    [InlineData("Elarion", 0.0)]
    [InlineData("Elarion", 0.2)]
    [InlineData("Elarion", 0.5)]
    public void Chronoshifts_Cast_Takes_1_Second_Shortened_By_Haste(string hero, double haste)
    {
        var fight = StepFights.Of(hero, haste: haste, weaponAbilityId: Chronoshift.AbilityId);

        fight.Cast<Chronoshift>();

        AssertSeconds(1.0 / (1 + haste), fight.LastCastDuration("Chronoshift"));
    }

    [Theory]
    [InlineData("Rime", 1.04)]
    [InlineData("Ardeos", 1.1)]
    [InlineData("Elarion", 1.08)]
    public void A_Chronoshift_Pulse_Deals_576_9_Percent_Main_Stat(string hero, double balancing)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: Chronoshift.AbilityId).WithoutDamageSpread();

        fight.Cast<Chronoshift>();

        AssertRatio(5.769 * balancing, fight.Damage<Chronoshift>()[0].Value / fight.MainStat());
    }

    [Theory]
    [InlineData("Rime", 5)]
    [InlineData("Rime", 7)]
    [InlineData("Ardeos", 5)]
    [InlineData("Ardeos", 7)]
    [InlineData("Elarion", 5)]
    [InlineData("Elarion", 7)]
    public void Chronoshift_Pulses_Lose_Damage_Beyond_5_Enemies(string hero, int enemies)
    {
        List<double> FirstPulseOnEachEnemy(int enemies)
        {
            var fight = StepFights.Of(hero, enemies: enemies, weaponAbilityId: Chronoshift.AbilityId).WithoutDamageSpread();

            fight.Cast<Chronoshift>();

            return fight.FirstHitOnEachEnemy("Chronoshift");
        }

        var alonePulse = FirstPulseOnEachEnemy(1).Single();
        var crowdPulses = FirstPulseOnEachEnemy(enemies);

        using var check = new Checks();
        check.Equal(enemies, crowdPulses.Count);
        foreach (var pulse in crowdPulses) check.Ratio(Math.Min(1, Math.Sqrt(5.0 / enemies)), pulse / alonePulse);
    }

    [Theory]
    [InlineData("Rime", 0.0)]
    [InlineData("Rime", 0.2)]
    [InlineData("Rime", 0.5)]
    [InlineData("Ardeos", 0.0)]
    [InlineData("Ardeos", 0.2)]
    [InlineData("Ardeos", 0.5)]
    [InlineData("Elarion", 0.0)]
    [InlineData("Elarion", 0.2)]
    [InlineData("Elarion", 0.5)]
    public void Chronoshift_Pulses_As_The_Channel_Starts_Then_Every_1_5_Hasted_Seconds_And_As_It_Ends(string hero, double haste)
    {
        var fight = StepFights.Of(hero, haste: haste, weaponAbilityId: Chronoshift.AbilityId);

        fight.Cast<Chronoshift>();
        fight.Wait(1);

        var start = fight.CompletedAt("Chronoshift");
        var period = 1.5 / (1 + haste);
        var pulses = fight.Damage<Chronoshift>();

        using var check = new Checks(fight);
        check.Equal(1 + FullTicks(3.0, period) + PartialTick(3.0, period), pulses.Count);
        for (var i = 0; i <= FullTicks(3.0, period); i++)
        {
            check.Equal(start + i * period, pulses[i].Time.TotalSeconds, 0.05, what: $"pulse {i + 1}");
        }
        check.Equal(start + 3.0, pulses[^1].Time.TotalSeconds, 0.05, what: "the last pulse");
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    public void Chronoshifts_Last_Pulse_Deals_Its_Share_Of_A_Pulse(string hero)
    {
        var fight = StepFights.Of(hero, haste: 0.2, weaponAbilityId: Chronoshift.AbilityId).WithoutDamageSpread();

        fight.Cast<Chronoshift>();
        fight.Wait(1);

        var pulses = fight.Damage<Chronoshift>();
        var period = 1.5 / 1.2;
        var share = (3.0 - FullTicks(3.0, period) * period) / period;

        AssertRatio(share, pulses[^1].Value / pulses[0].Value);
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    public void Ashas_Arcane_Embrace_Lasts_The_3_Second_Channel(string hero)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: Chronoshift.AbilityId);

        fight.StartCast<Chronoshift>();
        fight.Wait(1.5);
        var start = fight.CompletedAt("Chronoshift");

        fight.WaitUntil(start + 3 - 0.1);
        Assert.True(fight.Has(Chronoshift.Barrier));
        fight.WaitUntil(start + 3 + 0.1);
        Assert.False(fight.Has(Chronoshift.Barrier));
    }

    [Theory]
    [InlineData("Rime", "Ice Blitz", 60.0)]
    [InlineData("Ardeos", "Apocalypse", 45.0)]
    [InlineData("Elarion", "Lunarlight Mark", 40.0)]
    public void Ashas_Arcane_Embrace_Makes_Other_Cooldowns_Recover_8_Times_As_Fast(string hero, string major, double cooldown)
    {
        var fight = StepFights.Of(hero, weaponAbilityId: Chronoshift.AbilityId);
        fight.FillResources();

        fight.Cast(major);
        fight.Cast<Chronoshift>();
        var end = fight.CompletedAt(major) + cooldown - 3 * (8 - 1);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(major));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(major));
    }
}
