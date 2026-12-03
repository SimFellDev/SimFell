using FellowshipSim.Core.Customization.Gems;

namespace FellowshipSim.Tests.Functional;

public class GemOvercap
{
    [Theory]
    [InlineData(1600, 1500, 1.005)]
    [InlineData(1700, 1500, 1.01)]
    [InlineData(1600, 1600, 1.01)]
    public void Gem_Power_Over_1500_Gives_0_005_Percent_Main_Stat_Per_Point(double amethyst, double topaz, double ratio)
    {
        var atCapScenario = StepFights.Of("Rime", gemPower: new() { [GemColor.Amethyst] = 1500, [GemColor.Topaz] = 1500 });
        var overCapScenario = StepFights.Of("Rime", gemPower: new() { [GemColor.Amethyst] = amethyst, [GemColor.Topaz] = topaz });

        AssertRatio(ratio, overCapScenario.MainStat() / atCapScenario.MainStat());
    }
}
