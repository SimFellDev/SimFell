using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;

namespace FellowshipSim.Tests.Functional;

public class GemEmerald
{
    private static readonly AuraDef FirstStrike = Emerald.AllNodes[0].Grants!;

    private static StepDriver Fight(double power, string hero = "Rime", int enemies = 1) =>
        StepFights.Of(hero, enemies: enemies, gemPower: new() { [GemColor.Emerald] = power });

    [Theory]
    [InlineData(80, 0.05)]
    [InlineData(600, 0.15)]
    public void First_Strike_Gives_Expertise_On_Your_First_Hit(double power, double bonus)
    {
        var fight = Fight(power);
        var expertiseBefore = fight.Expertise();

        fight.Cast("Frost Bolt");
        fight.Wait(1);

        Assert.Equal(bonus, fight.Expertise() - expertiseBefore, 1e-9);
    }

    [Fact]
    public void First_Strike_Lasts_15_Seconds()
    {
        var fight = Fight(80);

        fight.Cast("Frost Bolt");
        fight.Wait(1);
        var end = fight.Damage("Frost Bolt")[0].Time.TotalSeconds + 15;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.Has(FirstStrike));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.Has(FirstStrike));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Only_Your_First_Hit_On_Each_Enemy_Gives_First_Strike(bool newEnemy)
    {
        var fight = Fight(80, enemies: 2);

        fight.Cast("Frost Bolt");
        fight.Wait(1);
        var firstEnd = fight.Damage("Frost Bolt")[0].Time.TotalSeconds + 15;
        fight.WaitUntil(10);
        fight.Cast("Frost Bolt", target: newEnemy ? fight.Enemies()[1] : fight.Enemy);

        fight.WaitUntil(firstEnd + 0.1);
        Assert.Equal(newEnemy, fight.Has(FirstStrike));
    }

    [Theory]
    [InlineData(150, 8)]
    [InlineData(800, 24 - 8)]
    public void Vanguards_Resolve_Gives_Expertise_Rating(double power, double rating)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        Assert.Equal(rating * 0.0016, nodeScenario.Expertise() - belowScenario.Expertise(), 1e-9);
    }

    [Theory]
    [InlineData(300, 0.02)]
    [InlineData(1250, 0.06 - 0.02)]
    public void Tacticians_Accumen_Gives_Expertise(double power, double bonus)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        Assert.Equal(bonus, nodeScenario.Expertise() - belowScenario.Expertise(), 1e-9);
    }

    [Theory]
    [InlineData("Rime", "Ice Blitz", 60.0, 449, 0.0)]
    [InlineData("Rime", "Ice Blitz", 60.0, 450, 0.04)]
    [InlineData("Rime", "Ice Blitz", 60.0, 1500, 0.12)]
    [InlineData("Ardeos", "Apocalypse", 45.0, 1500, 0.12)]
    [InlineData("Elarion", "Lunarlight Mark", 40.0, 1500, 0.12)]
    [InlineData("Gunde", "Slaughter", 30.0, 1500, 0.12)]
    [InlineData("Mara", "Maiden of Death", 60.0, 1500, 0.12)]
    [InlineData("Tariq", "Thunder Call", 45.0, 1500, 0.12)]
    public void Blessing_Of_The_Commander_Makes_Your_Cooldowns_X_Percent_Shorter(string hero, string major, double cooldown,
        double power, double cut)
    {
        var fight = Fight(power, hero);
        fight.FillResources();

        fight.Cast(major);
        var end = fight.CompletedAt(major) + cooldown * (1 - cut);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(major));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(major));
    }
}
