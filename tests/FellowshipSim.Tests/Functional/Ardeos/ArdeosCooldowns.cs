using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Tests.Functional;

public class ArdeosCooldowns
{
    [Theory]
    [InlineData("Fire Frogs")]
    [InlineData("Wildfire")]
    public void Fire_Frogs_And_Wildfire_Have_A_45_Second_Cooldown(string ability)
    {
        var fight = StepFights.Ardeos();

        fight.Cast(ability);
        var end = fight.CompletedAt(ability) + 45.0;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(ability));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(ability));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Engulfing_Flames_Has_2_Charges_Of_20_Seconds_Whatever_Your_Haste(double haste)
    {
        var fight = StepFights.Ardeos(haste: haste);
        Assert.Equal(2, fight.Charges<EngulfingFlames>());

        fight.Cast<EngulfingFlames>();
        var end = fight.CompletedAt("Engulfing Flames") + 20.0;

        fight.WaitUntil(end - 0.1);
        Assert.Equal(1, fight.Charges<EngulfingFlames>());
        fight.WaitUntil(end + 0.1);
        Assert.Equal(2, fight.Charges<EngulfingFlames>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void Fire_Ball_Has_2_Charges_Recharging_In_30_Seconds_Over_1_Plus_Haste(double haste)
    {
        var fight = StepFights.Ardeos(haste: haste);
        Assert.Equal(2, fight.Charges<FireBall>());

        fight.Cast<FireBall>();
        var end = fight.CompletedAt("Fire Ball") + 30.0 / (1 + haste);

        Assert.Equal(1 + haste, fight.AccelerationRate<FireBall>());
        fight.WaitUntil(end - 0.1);
        Assert.Equal(1, fight.Charges<FireBall>());
        fight.WaitUntil(end + 0.1);
        Assert.Equal(2, fight.Charges<FireBall>());
    }
}
