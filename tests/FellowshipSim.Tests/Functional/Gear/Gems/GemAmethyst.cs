using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Tests.Functional;

public class GemAmethyst
{
    private static StepDriver Fight(double power, string hero = "Rime") =>
        StepFights.Of(hero, gemPower: new() { [GemColor.Amethyst] = power }).WithoutDamageSpread();

    [Theory]
    [InlineData(80, 1.0, 0.05)]
    [InlineData(80, 0.6, 0.05)]
    [InlineData(80, 0.4, 0.0)]
    [InlineData(600, 1.0, 0.15 - 0.05)]
    [InlineData(600, 0.4, 0.0)]
    public void Sealed_Fate_Gives_Crit_Chance_Against_Enemies_Above_Half_Health(double power, double health, double bonus)
    {
        var belowScenario = Fight(power - 1);
        belowScenario.SetHealth(health);
        var nodeScenario = Fight(power);
        nodeScenario.SetHealth(health);

        Assert.Equal(bonus, nodeScenario.CritChance() - belowScenario.CritChance(), 1e-9);
    }

    [Theory]
    [InlineData(150, 8)]
    [InlineData(800, 24 - 8)]
    public void Berserkers_Zeal_Gives_Crit_Rating(double power, double rating)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        Assert.Equal(rating * 0.0016, nodeScenario.CritChance() - belowScenario.CritChance(), 1e-9);
    }

    [Theory]
    [InlineData(300, 0.02)]
    [InlineData(1250, 0.06 - 0.02)]
    public void Killer_Instinct_Gives_Crit_Chance(double power, double bonus)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        Assert.Equal(bonus, nodeScenario.CritChance() - belowScenario.CritChance(), 1e-9);
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 450, 1.02)]
    [InlineData("Rime", "Frost Bolt", 1500, 1.06 / 1.02)]
    [InlineData("Ardeos", "Infernal Wave", 1500, 1.06 / 1.02)]
    [InlineData("Elarion", "Focused Shot", 1500, 1.06 / 1.02)]
    [InlineData("Gunde", "Double Strike", 1500, 1.06 / 1.02)]
    [InlineData("Mara", "Skittering Blades", 1500, 1.06 / 1.02)]
    [InlineData("Tariq", "Heavy Strike", 1500, 1.06 / 1.02)]
    public void Blessing_Of_The_Deathdealer_Makes_Critical_Strikes_Deal_X_Percent_More(string hero, string ability, double power,
        double ratio)
    {
        double FirstCriticalHit(double gemPower)
        {
            var fight = Fight(gemPower, hero);
            fight.FillResources();
            fight.Cast(ability, crit: true);
            fight.Wait(1);
            return fight.Damage(ability)[0].Value;
        }

        AssertRatio(ratio, FirstCriticalHit(power) / FirstCriticalHit(power - 1));
    }
}
