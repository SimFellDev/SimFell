using FellowshipSim.Core.Customization.Aspects;

namespace FellowshipSim.Tests.Functional;

public class AspectSapphireAurastone
{
    private const string Pulse = "Sapphire Aurastone Damage";

    private static double UltimateThenHits(StepDriver fight, string ultimate, string ability, double seconds)
    {
        fight.FillResources();
        fight.Cast(ultimate);
        var start = fight.CompletedAt(ultimate);
        while (fight.Seconds() < start + seconds)
        {
            fight.FillResources();
            fight.CastWhenReady(ability);
        }
        return start;
    }

    [Theory]
    [InlineData("Rime", "Wrath of Winter", "Frost Bolt", 1, 0.034)]
    [InlineData("Rime", "Wrath of Winter", "Frost Bolt", 2, 0.063)]
    [InlineData("Rime", "Wrath of Winter", "Frost Bolt", 3, 0.091)]
    [InlineData("Rime", "Wrath of Winter", "Frost Bolt", 4, 0.12)]
    [InlineData("Ardeos", "Incinerate", "Infernal Wave", 4, 0.12)]
    [InlineData("Elarion", "Event Horizon", "Focused Shot", 4, 0.12)]
    [InlineData("Gunde", "Bloodbound Spirit", "Double Strike", 4, 0.12)]
    [InlineData("Mara", "Matriarch Macabre", "Skittering Blades", 4, 0.12)]
    [InlineData("Tariq", "Raging Tempest", "Heavy Strike", 4, 0.12)]
    public void A_Sapphire_Aurastone_Pulse_Deals_A_Share_Of_Your_Damage(string hero, string ultimate, string ability, int rank,
        double share)
    {
        var fight = StepFights.Of(hero, augmentations: [new(SapphireAurastone.AspectId, rank)]).WithoutDamageSpread();
        fight.FillResources();

        fight.Cast(ultimate);
        var start = fight.CompletedAt(ultimate);
        fight.FillResources();
        fight.Cast(ability);
        fight.WaitUntil(start + 6.5);
        fight.FillResources();
        fight.Cast(ability);
        fight.WaitUntil(start + 9.5);

        var pulses = fight.Damage(Pulse);
        var dealtBetween = fight.DamageBetween(pulses[0].Time, pulses[1].Time, except: Pulse).Sum(hit => hit.Value);

        using var check = new Checks(fight);
        check.False(fight.AllDamage().Any(hit => hit.Name != Pulse && (hit.Time == pulses[0].Time || hit.Time == pulses[1].Time)),
            "a hit lands with a pulse");
        check.True(dealtBetween > 0, "damage dealt between the pulses");
        check.Ratio(share, pulses[1].Value / dealtBetween);
    }

    [Fact]
    public void The_Sapphire_Aurastone_Pulses_At_6_Seconds_Then_Every_3_While_Spirit_Of_Heroism_Lasts()
    {
        var fight = StepFights.Of("Rime", augmentations: [new(SapphireAurastone.AspectId, 4)]);

        var start = UltimateThenHits(fight, "Wrath of Winter", "Frost Bolt", seconds: 19.5);
        fight.WaitUntil(start + 25);

        var pulses = fight.Damage(Pulse);

        using var check = new Checks(fight);
        check.Equal(5, pulses.Count);
        for (var i = 0; i < pulses.Count; i++) check.Equal(start + 6 + 3 * i, pulses[i].Time.TotalSeconds, 0.05, what: $"pulse {i + 1}");
    }

    [Fact]
    public void A_Sapphire_Aurastone_Pulse_Is_Split_Evenly()
    {
        var fight = StepFights.Of("Rime", enemies: 3, augmentations: [new(SapphireAurastone.AspectId, 4)]).WithoutDamageSpread();

        UltimateThenHits(fight, "Wrath of Winter", "Frost Bolt", seconds: 7);

        var pulses = fight.FirstHitOnEachEnemy(Pulse);

        using var check = new Checks(fight);
        check.Equal(3, pulses.Count);
        foreach (var pulse in pulses) check.Ratio(1.0, pulse / pulses[0]);
    }

    [Fact]
    public void A_Sapphire_Aurastone_Pulse_Never_Crits()
    {
        var fight = StepFights.Of("Rime", crit: 1.0, augmentations: [new(SapphireAurastone.AspectId, 4)]);

        UltimateThenHits(fight, "Wrath of Winter", "Frost Bolt", seconds: 7);

        Assert.Equal(0, fight.Damage(Pulse)[0].CritChance, 1e-9);
    }
}
