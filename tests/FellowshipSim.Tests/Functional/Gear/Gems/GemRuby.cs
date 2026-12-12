using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Tests.Functional;

public class GemRuby
{
    private static StepDriver Fight(double power, string hero = "Rime") =>
        StepFights.Of(hero, gemPower: new() { [GemColor.Ruby] = power }).WithoutDamageSpread();

    [Theory]
    [InlineData(80, 1.02)]
    [InlineData(600, 1.06 / 1.02)]
    public void Might_Of_The_Minotaur_Gives_X_Percent_Main_Stat(double power, double ratio)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        AssertRatio(ratio, nodeScenario.MainStat() / belowScenario.MainStat());
    }

    [Theory]
    [InlineData(150, 2 * 1.02)]
    [InlineData(800, 4 * 1.06)]
    public void Champions_Heart_Gives_Main_Stat(double power, double extra)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        AssertRatio(extra, nodeScenario.MainStat() - belowScenario.MainStat());
    }

    [Theory]
    [InlineData(300, 1.03)]
    [InlineData(1250, 1.09 / 1.03)]
    public void Titans_Blood_Gives_X_Percent_Stamina(double power, double ratio)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        AssertRatio(ratio, nodeScenario.Hero.Stats.TotalStamina / belowScenario.Hero.Stats.TotalStamina);
    }

    [Theory]
    [InlineData("Rime", "Frost Bolt", 450, 1.05)]
    [InlineData("Rime", "Frost Bolt", 1500, 1.15 / 1.05)]
    [InlineData("Ardeos", "Infernal Wave", 1500, 1.15 / 1.05)]
    [InlineData("Elarion", "Focused Shot", 1500, 1.15 / 1.05)]
    [InlineData("Gunde", "Double Strike", 1500, 1.15 / 1.05)]
    [InlineData("Mara", "Skittering Blades", 1500, 1.15 / 1.05)]
    [InlineData("Tariq", "Heavy Strike", 1500, 1.15 / 1.05)]
    public void Blessing_Of_The_Conqueror_Gives_X_Percent_Damage(string hero, string ability, double power, double ratio)
    {
        double FirstHit(double gemPower)
        {
            var fight = Fight(gemPower, hero);
            fight.Boss(true);
            fight.FillResources();
            fight.Cast(ability);
            fight.Wait(1);
            return fight.Damage(ability)[0].Value;
        }

        AssertRatio(ratio, FirstHit(power) / FirstHit(power - 1));
    }

    [Theory]
    [InlineData(450)]
    [InlineData(1500)]
    public void Blessing_Of_The_Conqueror_Gives_Nothing_Without_A_Boss(double power)
    {
        double FirstHit(double gemPower)
        {
            var fight = Fight(gemPower);
            fight.Boss(false);
            fight.Cast("Frost Bolt");
            fight.Wait(1);
            return fight.Damage("Frost Bolt")[0].Value;
        }

        AssertRatio(1.0, FirstHit(power) / FirstHit(power - 1));
    }

    [Fact]
    public void Blessing_Of_The_Conqueror_Follows_The_Boss_In_Combat()
    {
        var fight = Fight(450);
        fight.Boss(false);

        fight.Cast("Frost Bolt");
        fight.Wait(1);
        var without = fight.Damage("Frost Bolt")[0].Value;

        fight.Boss(true);
        fight.Cast("Frost Bolt");
        fight.Wait(2);
        var with = fight.Damage("Frost Bolt")[1].Value;

        fight.Boss(false);
        fight.Cast("Frost Bolt");
        fight.Wait(2);
        var after = fight.Damage("Frost Bolt")[2].Value;

        using var check = new Checks(fight);
        check.Ratio(1.05, with / without);
        check.Ratio(1.0, after / without);
    }
}
