using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Tests.Functional;

public class GemDiamond
{
    private static StepDriver Fight(double power, int enemies = 1) =>
        StepFights.Of("Rime", enemies: enemies, gemPower: new() { [GemColor.Diamond] = power });

    private static void Defeat(StepDriver fight, int count)
    {
        foreach (var enemy in fight.Enemies().Take(count).ToList()) fight.Defeat(enemy);
    }

    [Fact]
    public void Harmonious_Soul_Gives_0_6_Percent_Crit_Haste_Expertise_And_Spirit_Per_Kill()
    {
        var fight = Fight(80, enemies: 4);
        var critBefore = fight.CritChance();
        var hasteBefore = fight.Haste();
        var expertiseBefore = fight.Expertise();
        var spiritBefore = fight.Spirit();

        Defeat(fight, 3);

        using var check = new Checks(fight);
        check.Equal(3, fight.Stacks(Diamond.HarmoniousSoulSmall));
        check.Equal(3 * 0.006, fight.CritChance() - critBefore);
        check.Equal(3 * 0.006, fight.Haste() - hasteBefore);
        check.Equal(3 * 0.006, fight.Expertise() - expertiseBefore);
        check.Equal(3 * 0.006, fight.Spirit() - spiritBefore);
    }

    [Theory]
    [InlineData(80, 4)]
    [InlineData(600, 12)]
    public void Harmonious_Soul_Stacks_Up_To_Its_Cap(double power, int maxStacks)
    {
        var fight = Fight(power, enemies: maxStacks + 2);
        var soul = power < 600 ? Diamond.HarmoniousSoulSmall : Diamond.HarmoniousSoulMedium;

        Defeat(fight, maxStacks + 2);

        Assert.Equal(maxStacks, fight.Stacks(soul));
    }

    [Fact]
    public void Harmonious_Soul_Loses_One_Stack_Every_5_Seconds()
    {
        var fight = Fight(80, enemies: 4);

        Defeat(fight, 4);

        using var check = new Checks(fight);
        for (var lost = 0; lost < 4; lost++)
        {
            fight.WaitUntil(5 * (lost + 1) - 0.1);
            check.Equal(4 - lost, fight.Stacks(Diamond.HarmoniousSoulSmall), what: $"before {5 * (lost + 1)}s");
            fight.WaitUntil(5 * (lost + 1) + 0.1);
            check.Equal(4 - lost - 1, fight.Stacks(Diamond.HarmoniousSoulSmall), what: $"after {5 * (lost + 1)}s");
        }
    }

    [Fact]
    public void A_Kill_Restarts_Harmonious_Souls_5_Seconds()
    {
        var fight = Fight(80, enemies: 2);

        fight.Defeat(fight.Enemies()[0]);
        fight.WaitUntil(3);
        fight.Defeat(fight.Enemies()[1]);

        fight.WaitUntil(3 + 5 - 0.1);
        Assert.Equal(2, fight.Stacks(Diamond.HarmoniousSoulSmall));
        fight.WaitUntil(3 + 5 + 0.1);
        Assert.Equal(1, fight.Stacks(Diamond.HarmoniousSoulSmall));
    }

    [Theory]
    [InlineData(150, 4)]
    [InlineData(800, 8 * 1.02)]
    public void Stoics_Teachings_Gives_Main_Stat(double power, double extra)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        AssertRatio(extra, nodeScenario.MainStat() - belowScenario.MainStat());
    }

    [Theory]
    [InlineData(300, 1.02)]
    [InlineData(1250, 1.06 / 1.02)]
    public void Ancients_Wisdom_Gives_X_Percent_Main_Stat(double power, double ratio)
    {
        var belowScenario = Fight(power - 1);
        var nodeScenario = Fight(power);

        AssertRatio(ratio, nodeScenario.MainStat() / belowScenario.MainStat());
    }
}
