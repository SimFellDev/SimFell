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
        var f = StepFights.Ardeos();

        if (afterFireBall) f.Cast<FireBall>();

        f.Cast<EngulfingFlames>();
        double end = f.CompletedAt("Engulfing Flames") + 9.0;

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff("Engulfing Flames"));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff("Engulfing Flames"));
    }

    [Fact]
    public void Undying_Flame_Makes_Engulfing_Flames_Last_12_Seconds()
    {
        var f = StepFights.Ardeos(talents: [UndyingFlame.TalentId]);

        f.Cast<EngulfingFlames>();
        double end = f.CompletedAt("Engulfing Flames") + 12.0;

        f.WaitUntil(end - 0.1);
        Assert.True(f.HasDebuff("Engulfing Flames"));
        f.WaitUntil(end + 0.1);
        Assert.False(f.HasDebuff("Engulfing Flames"));
    }

    [Fact]
    public void With_Slow_Burn_A_Fire_Ball_Cast_Before_Engulfing_Flames_Makes_It_Last_11_5_Seconds()
    {
        var f = StepFights.Ardeos(talents: [SlowBurn.TalentId]);

        f.Cast<FireBall>();

        f.Cast<EngulfingFlames>();
        double end = f.CompletedAt("Engulfing Flames") + 11.5;

        f.WaitUntil(end - 0.05);
        Assert.True(f.HasDebuff("Engulfing Flames"));
        f.WaitUntil(end + 0.05);
        Assert.False(f.HasDebuff("Engulfing Flames"));
    }

    [Fact]
    public void With_Slow_Burn_A_Fire_Ball_Cast_After_Engulfing_Flames_Makes_It_Last_11_Seconds()
    {
        var f = StepFights.Ardeos(talents: [SlowBurn.TalentId]);

        f.Cast<EngulfingFlames>();
        double end = f.CompletedAt("Engulfing Flames") + 11.0;
        f.WaitUntil(1.75);
        f.Cast<FireBall>();

        f.WaitUntil(end - 0.05);
        Assert.True(f.HasDebuff("Engulfing Flames"));
        f.WaitUntil(end + 0.05);
        Assert.False(f.HasDebuff("Engulfing Flames"));
    }

    [Fact]
    public void Slow_Burn_And_Wildfire_Make_Engulfing_Flames_Last_12_5_Seconds()
    {
        var f = StepFights.Ardeos(talents: [SlowBurn.TalentId]);

        f.Cast<FireBall>();
        f.WaitUntil(1.75);

        f.Cast<EngulfingFlames>();
        double end = f.CompletedAt("Engulfing Flames") + 12.5;
        f.Cast<Wildfire>();

        f.WaitUntil(end - 0.05);
        Assert.True(f.HasDebuff("Engulfing Flames"));
        f.WaitUntil(end + 0.05);
        Assert.False(f.HasDebuff("Engulfing Flames"));
    }
}
