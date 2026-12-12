using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;

namespace FellowshipSim.Tests.Functional;

public class ArdeosEngulfingFlamesDuration
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Engulfing_Flames_Lasts_9_Seconds(bool afterFireBall)
    {
        var fight = StepFights.Ardeos();

        if (afterFireBall) fight.Cast<FireBall>();

        fight.Cast<EngulfingFlames>();
        var end = fight.CompletedAt("Engulfing Flames") + 9.0;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.HasDebuff("Engulfing Flames"));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.HasDebuff("Engulfing Flames"));
    }

    [Fact]
    public void Undying_Flame_Makes_Engulfing_Flames_Last_12_Seconds()
    {
        var fight = StepFights.Ardeos(talents: [UndyingFlame.TalentId]);

        fight.Cast<EngulfingFlames>();
        var end = fight.CompletedAt("Engulfing Flames") + 12.0;

        fight.WaitUntil(end - 0.1);
        Assert.True(fight.HasDebuff("Engulfing Flames"));
        fight.WaitUntil(end + 0.1);
        Assert.False(fight.HasDebuff("Engulfing Flames"));
    }

    [Fact]
    public void With_Slow_Burn_A_Fire_Ball_Cast_Before_Engulfing_Flames_Makes_It_Last_11_5_Seconds()
    {
        var fight = StepFights.Ardeos(talents: [SlowBurn.TalentId]);

        fight.Cast<FireBall>();

        fight.Cast<EngulfingFlames>();
        var end = fight.CompletedAt("Engulfing Flames") + 11.5;

        fight.WaitUntil(end - 0.05);
        Assert.True(fight.HasDebuff("Engulfing Flames"));
        fight.WaitUntil(end + 0.05);
        Assert.False(fight.HasDebuff("Engulfing Flames"));
    }

    [Fact]
    public void With_Slow_Burn_A_Fire_Ball_Cast_After_Engulfing_Flames_Makes_It_Last_11_Seconds()
    {
        var fight = StepFights.Ardeos(talents: [SlowBurn.TalentId]);

        fight.Cast<EngulfingFlames>();
        var end = fight.CompletedAt("Engulfing Flames") + 11.0;
        fight.WaitUntil(1.75);
        fight.Cast<FireBall>();

        fight.WaitUntil(end - 0.05);
        Assert.True(fight.HasDebuff("Engulfing Flames"));
        fight.WaitUntil(end + 0.05);
        Assert.False(fight.HasDebuff("Engulfing Flames"));
    }

    [Fact]
    public void Slow_Burn_And_Wildfire_Make_Engulfing_Flames_Last_12_5_Seconds()
    {
        var fight = StepFights.Ardeos(talents: [SlowBurn.TalentId]);

        fight.Cast<FireBall>();
        fight.WaitUntil(1.75);

        fight.Cast<EngulfingFlames>();
        var end = fight.CompletedAt("Engulfing Flames") + 12.5;
        fight.Cast<Wildfire>();

        fight.WaitUntil(end - 0.05);
        Assert.True(fight.HasDebuff("Engulfing Flames"));
        fight.WaitUntil(end + 0.05);
        Assert.False(fight.HasDebuff("Engulfing Flames"));
    }
}
