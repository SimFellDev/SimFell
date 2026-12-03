using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Tests.Functional;

public class GundeCastTimes
{
    [Theory]
    [InlineData("Double Strike", 0.0)]
    [InlineData("Double Strike", 0.2)]
    [InlineData("Double Strike", 0.5)]
    [InlineData("Reaver's Edge", 0.0)]
    [InlineData("Reaver's Edge", 0.2)]
    [InlineData("Reaver's Edge", 0.5)]
    [InlineData("Blood Arc", 0.0)]
    [InlineData("Blood Arc", 0.2)]
    [InlineData("Blood Arc", 0.5)]
    [InlineData("Heart Splitter", 0.0)]
    [InlineData("Heart Splitter", 0.2)]
    [InlineData("Heart Splitter", 0.5)]
    [InlineData("Grim Carve", 0.0)]
    [InlineData("Grim Carve", 0.2)]
    [InlineData("Grim Carve", 0.5)]
    [InlineData("Rupture", 0.0)]
    [InlineData("Rupture", 0.2)]
    [InlineData("Rupture", 0.5)]
    public void Takes_The_1_5_Second_Global_Cooldown_Over_1_Plus_Haste(string ability, double haste)
    {
        var f = StepFights.Gunde(haste: haste);

        f.Cast(ability);

        AssertSeconds(1.5 / (1 + haste), f.Seconds());
    }

    [Theory]
    [InlineData("Slaughter")]
    [InlineData("Reign in Blood")]
    [InlineData("Owed in Blood")]
    [InlineData("Warbound")]
    [InlineData("Butcher's Hook")]
    [InlineData("Jawbreaker")]
    [InlineData("Reckless Abandon")]
    [InlineData("Attack")]
    public void Off_Global_Cooldown_Abilities_Take_No_Time(string ability)
    {
        var f = StepFights.Gunde(haste: 0.2);
        f.Apply(OwedInBlood.Buff, stacks: 1);

        f.Cast(ability);

        Assert.Equal(0, f.Seconds());
    }
}
