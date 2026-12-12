using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Customization.RelicPassives;

namespace FellowshipSim.Tests.Functional;

public class RelicCovetousGreed
{
    [Theory]
    [InlineData("Rime", 1, 1000.0)]
    [InlineData("Ardeos", 1, 1000.0)]
    [InlineData("Elarion", 1, 1000.0)]
    [InlineData("Gunde", 1, 1000.0)]
    [InlineData("Mara", 1, 1000.0)]
    [InlineData("Tariq", 1, 1000.0)]
    [InlineData("Rime", 2, 1000.0)]
    [InlineData("Rime", 1, 350.0)]
    public void Covetous_Greed_Raises_Gem_Power_By_25_Percent_Rounded_Down(string hero, int slot, double power)
    {
        int[] relics = slot == 1 ? [CovetousGreed.RelicItemId] : [0, CovetousGreed.RelicItemId];
        var fight = StepFights.Of(hero, relics: relics, gemPower: new() { [GemColor.Ruby] = power });

        Assert.Equal(Math.Floor(power * 1.25), fight.GemPower(GemColor.Ruby));
    }
}
