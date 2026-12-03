using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.Functional;

public class GemSapphire
{
    private static StepDriver Fight(double power, string hero = "Rime") =>
        StepFights.Of(hero, gemPower: new() { [GemColor.Sapphire] = power });

    [Theory]
    [InlineData(80, 110)]
    [InlineData(600, 130)]
    public void Ancestral_Surge_Gives_More_Spirit_Points(double power, double spiritPoints)
    {
        var f = Fight(power);

        Assert.Equal(spiritPoints, f.Max(Hero.SpiritPoints));
    }

    [Theory]
    [InlineData(80, 1.08)]
    [InlineData(600, 1.24 / 1.08)]
    public void Ancestral_Surge_Gives_X_Percent_Main_Stat_During_Spirit_Of_Heroism(double power, double ratio)
    {
        var belowScenario = Fight(power - 1);
        belowScenario.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        belowScenario.FillResources();
        var nodeScenario = Fight(power);
        nodeScenario.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        nodeScenario.FillResources();

        using var check = new Checks(nodeScenario);
        check.Ratio(1.0, nodeScenario.MainStat() / belowScenario.MainStat());

        belowScenario.Cast("Wrath of Winter");
        nodeScenario.Cast("Wrath of Winter");
        check.Ratio(ratio, nodeScenario.MainStat() / belowScenario.MainStat());

        belowScenario.Wait(60);
        nodeScenario.Wait(60);
        check.Ratio(1.0, nodeScenario.MainStat() / belowScenario.MainStat());
    }

    [Theory]
    [InlineData(150, 8)]
    [InlineData(800, 24 - 8)]
    public void Mystics_Intuition_Gives_Spirit_Rating(double power, double rating)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        Assert.Equal(rating * 0.0016, nodeScenario.Spirit() - belowScenario.Spirit(), 1e-9);
    }

    [Theory]
    [InlineData(300, 0.02)]
    [InlineData(1250, 0.06 - 0.02)]
    public void Oracles_Foresight_Gives_Spirit(double power, double bonus)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        Assert.Equal(bonus, nodeScenario.Spirit() - belowScenario.Spirit(), 1e-9);
    }

    [Theory]
    [InlineData(450, 95)]
    [InlineData(1500, 85)]
    public void Blessing_Of_The_Prophet_Makes_Your_Ultimate_Cost_X_Percent_Less(double power, double cost)
    {
        var f = Fight(power);

        using var check = new Checks(f);
        f.Set(Hero.SpiritPoints, cost - 1);
        check.False(f.TryCast("Wrath of Winter").Succeeded);
        f.Set(Hero.SpiritPoints, cost);
        check.True(f.TryCast("Wrath of Winter").Succeeded);

        f.Set(Hero.SpiritPoints, f.Max(Hero.SpiritPoints));
        f.Cast("Wrath of Winter");
        check.Equal(f.Max(Hero.SpiritPoints) - cost, f.Amount(Hero.SpiritPoints));
    }

    [Theory]
    [InlineData("Rime", "Wrath of Winter", 450, 26.0)]
    [InlineData("Rime", "Wrath of Winter", 1500, 38.0)]
    [InlineData("Ardeos", "Incinerate", 1500, 38.0)]
    [InlineData("Elarion", "Event Horizon", 1500, 38.0)]
    [InlineData("Gunde", "Bloodbound Spirit", 1500, 38.0)]
    [InlineData("Mara", "Matriarch Macabre", 1500, 38.0)]
    [InlineData("Tariq", "Raging Tempest", 1500, 38.0)]
    public void Blessing_Of_The_Prophet_Makes_Spirit_Of_Heroism_Last_Longer(string hero, string ultimate, double power,
        double seconds)
    {
        var f = Fight(power, hero);
        f.ForceProcs(key => key == Hero.SpiritRefundProc ? false : null);
        f.FillResources();

        f.Cast(ultimate);
        double end = f.CompletedAt(ultimate) + seconds;

        f.WaitUntil(end - 0.1);
        Assert.True(f.Has(Hero.SpiritOfHeroism));
        f.WaitUntil(end + 0.1);
        Assert.False(f.Has(Hero.SpiritOfHeroism));
    }
}
