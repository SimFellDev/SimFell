using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.Functional;

public class LegendaryStatsTests
{
    private static int InertLegendary(string hero) => hero switch
    {
        "Rime" => UndulatingSpirit.ChestItemId,
        "Ardeos" => Explosivo.ChestItemId,
        "Elarion" => StarstrikersAscent.ChestItemId,
        "Gunde" => BloodyMess.HeadItemId,
        "Mara" => DrenchedInBlood.ChestItemId,
        "Tariq" => SlayersMosh.HeadItemId,
        _ => throw new ArgumentException(hero),
    };

    [Theory]
    [InlineData("Rime", "Ice Blitz", 60.0)]
    [InlineData("Ardeos", "Fire Frogs", 45.0)]
    [InlineData("Elarion", "Starfall Volley", 40.0)]
    [InlineData("Gunde", "Rupture", 60.0)]
    [InlineData("Mara", "Maiden of Death", 60.0)]
    [InlineData("Tariq", "Thunder Call", 45.0)]
    public void Strand_Of_Eternity_Makes_Cooldowns_Recover_10_Percent_Faster(string hero, string ability, double cooldown)
    {
        var fight = StepFights.Of(hero, legendaries: [InertLegendary(hero)]);
        fight.FillResources();

        fight.Cast(ability);
        var end = fight.CompletedAt(ability) + cooldown / 1.1;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(ability));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(ability));
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    [InlineData("Gunde")]
    [InlineData("Mara")]
    [InlineData("Tariq")]
    public void Mote_Of_Creation_Gives_10_Percent_Main_Stat(string hero)
    {
        var plainScenario = StepFights.Of(hero);
        var legendaryScenario = StepFights.Of(hero, legendaries: [InertLegendary(hero)]);

        AssertRatio(1.1, legendaryScenario.MainStat() / plainScenario.MainStat());
    }

    [Fact]
    public void Mote_Of_Creation_Makes_A_Hit_Deal_10_Percent_More()
    {
        var plainScenario = StepFights.Rime().WithoutDamageSpread();

        plainScenario.Cast("Frost Bolt");
        plainScenario.Wait(1);
        var plainBoltDamage = plainScenario.Damage("Frost Bolt").Single().Value;

        var legendaryScenario = StepFights.Rime(legendaries: [InertLegendary("Rime")]).WithoutDamageSpread();

        legendaryScenario.Cast("Frost Bolt");
        legendaryScenario.Wait(1);
        var legendaryBoltDamage = legendaryScenario.Damage("Frost Bolt").Single().Value;

        AssertRatio(1.1, legendaryBoltDamage / plainBoltDamage);
    }

    [Fact]
    public void Mote_Of_Creation_Adds_To_Rising_Spirits_Bonus()
    {
        var plainScenario = StepFights.Rime();
        var legendaryScenario = StepFights.Rime(legendaries: [InertLegendary("Rime")]);

        legendaryScenario.Apply(Hero.RisingSpirit, stacks: 5);

        AssertRatio(1 + 0.1 + 0.05 * 5, legendaryScenario.MainStat() / plainScenario.MainStat());
    }

    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    [InlineData("Gunde")]
    [InlineData("Mara")]
    [InlineData("Tariq")]
    public void Blood_Of_The_Undying_Gives_10_Percent_Health(string hero)
    {
        var plainScenario = StepFights.Of(hero);
        var legendaryScenario = StepFights.Of(hero, legendaries: [InertLegendary(hero)]);

        AssertRatio(1.1, legendaryScenario.Health() / plainScenario.Health());
    }
}
