using FellowshipSim.Core.Customization.RelicPassives;

namespace FellowshipSim.Tests.Functional;

public class RelicGildedBroach
{
    [Theory]
    [InlineData("Rime")]
    [InlineData("Ardeos")]
    [InlineData("Elarion")]
    [InlineData("Gunde")]
    [InlineData("Mara")]
    [InlineData("Tariq")]
    public void Gilded_Broach_Gives_5_Percent_Main_Stat(string hero)
    {
        var plainScenario = StepFights.Of(hero);
        var broachScenario = StepFights.Of(hero, relics: [GildedBroach.RelicItemId]);

        AssertRatio(1.05, broachScenario.MainStat() / plainScenario.MainStat());
    }
}
