using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.Functional;

public class GemTopaz
{
    private static readonly AuraDef AdrenalineRush = Topaz.AllNodes[0].Grants!;

    private static StepDriver Fight(double power, string hero = "Rime") =>
        StepFights.Of(hero, gemPower: new() { [GemColor.Topaz] = power });

    [Theory]
    [InlineData(80, 0.26, 0.03)]
    [InlineData(80, 0.34, 0.0)]
    [InlineData(600, 0.26, 0.09)]
    public void Adrenaline_Rush_Gives_Haste_On_Hitting_An_Enemy_At_30_Percent_Health(double power, double health, double bonus)
    {
        var fight = Fight(power);
        fight.SetHealth(health);
        var hasteBefore = fight.Haste();

        fight.Cast("Frost Bolt");
        fight.Wait(1);

        Assert.Equal(bonus, fight.Haste() - hasteBefore, 1e-9);
    }

    [Fact]
    public void Adrenaline_Rush_Lasts_10_Seconds()
    {
        var fight = Fight(80);
        fight.SetHealth(0.26);

        fight.Cast("Frost Bolt");
        fight.Wait(1);
        var end = fight.Damage("Frost Bolt")[0].Time.TotalSeconds + 10;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.Has(AdrenalineRush));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.Has(AdrenalineRush));
    }

    [Theory]
    [InlineData(150, 8)]
    [InlineData(800, 24 - 8)]
    public void Thiefs_Alacrity_Gives_Haste_Rating(double power, double rating)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        Assert.Equal(rating * 0.0016, nodeScenario.Haste() - belowScenario.Haste(), 1e-9);
    }

    [Theory]
    [InlineData(300, 0.02)]
    [InlineData(1250, 0.06 - 0.02)]
    public void Feline_Grace_Gives_Haste(double power, double bonus)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        Assert.Equal(bonus, nodeScenario.Haste() - belowScenario.Haste(), 1e-9);
    }

    [Theory]
    [InlineData("Rime", "Wrath of Winter", 450, 0.02)]
    [InlineData("Rime", "Wrath of Winter", 1500, 0.06 - 0.02)]
    [InlineData("Ardeos", "Incinerate", 1500, 0.06 - 0.02)]
    [InlineData("Elarion", "Event Horizon", 1500, 0.06 - 0.02)]
    [InlineData("Gunde", "Bloodbound Spirit", 1500, 0.06 - 0.02)]
    [InlineData("Mara", "Matriarch Macabre", 1500, 0.06 - 0.02)]
    [InlineData("Tariq", "Raging Tempest", 1500, 0.06 - 0.02)]
    public void Blessing_Of_The_Virtuoso_Keeps_Haste_Outside_Spirit_Of_Heroism(string hero, string ultimate, double power,
        double bonus)
    {
        var belowScenario = Fight(power - 1, hero);
        belowScenario.FillResources();
        var nodeScenario = Fight(power, hero);
        nodeScenario.FillResources();

        using var check = new Checks(nodeScenario);
        check.Equal(bonus, nodeScenario.Haste() - belowScenario.Haste());

        belowScenario.Cast(ultimate);
        nodeScenario.Cast(ultimate);
        var end = nodeScenario.CompletedAt(ultimate) + 20;
        check.True(nodeScenario.Has(Hero.SpiritOfHeroism));
        check.Equal(0, nodeScenario.Haste() - belowScenario.Haste());

        belowScenario.WaitUntil(end + 0.1);
        nodeScenario.WaitUntil(end + 0.1);
        check.False(nodeScenario.Has(Hero.SpiritOfHeroism));
        check.Equal(bonus, nodeScenario.Haste() - belowScenario.Haste());
    }
}
