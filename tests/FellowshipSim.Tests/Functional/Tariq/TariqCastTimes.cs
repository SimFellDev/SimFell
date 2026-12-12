using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Tests.Functional;

public class TariqCastTimes
{
    [Theory]
    [InlineData("Wild Swing", 0.0)]
    [InlineData("Wild Swing", 0.2)]
    [InlineData("Wild Swing", 0.5)]
    [InlineData("Face Breaker", 0.0)]
    [InlineData("Face Breaker", 0.2)]
    [InlineData("Face Breaker", 0.5)]
    [InlineData("Heavy Strike", 0.0)]
    [InlineData("Heavy Strike", 0.2)]
    [InlineData("Heavy Strike", 0.5)]
    [InlineData("Chain Lightning", 0.0)]
    [InlineData("Chain Lightning", 0.2)]
    [InlineData("Chain Lightning", 0.5)]
    [InlineData("Hammer Storm", 0.0)]
    [InlineData("Hammer Storm", 0.2)]
    [InlineData("Hammer Storm", 0.5)]
    public void Takes_The_1_5_Second_Global_Cooldown_Over_1_Plus_Haste(string ability, double haste)
    {
        var fight = StepFights.Tariq(haste: haste);
        if (ability is "Hammer Storm") fight.Set(Tariq.Fury, 100);

        if (ability is "Chain Lightning") fight.Cast<ThunderCall>();
        var start = fight.Seconds();

        fight.Cast(ability);

        AssertSeconds(1.5 / (1 + haste), fight.Seconds() - start, tolerance: 0.001);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    [InlineData(0.5)]
    public void Skull_Crusher_Takes_The_1_Second_Shortened_Global_Cooldown_Over_1_Plus_Haste(double haste)
    {
        var fight = StepFights.Tariq(haste: haste);
        fight.Set(Tariq.Fury, 100);

        fight.Cast<SkullCrusher>();

        AssertSeconds(1.0 / (1 + haste), fight.Seconds(), tolerance: 0.001);
    }

    [Theory]
    [InlineData("Leap Smash")]
    [InlineData("Culling Strike")]
    [InlineData("Thunder Call")]
    [InlineData("Focused Wrath")]
    [InlineData("Raging Tempest")]
    public void Off_Global_Cooldown_Abilities_Take_No_Time(string ability)
    {
        var fight = StepFights.Tariq(haste: 0.2);
        fight.SetHealth(0.2);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast(ability);

        Assert.Equal(0, fight.Seconds());
    }
}
