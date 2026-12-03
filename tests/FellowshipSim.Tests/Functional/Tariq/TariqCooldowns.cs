using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Tests.Functional;

public class TariqCooldowns
{
    [Theory]
    [InlineData("Face Breaker", 6, 0.0)]
    [InlineData("Face Breaker", 6, 0.2)]
    [InlineData("Heavy Strike", 8, 0.0)]
    [InlineData("Heavy Strike", 8, 0.2)]
    [InlineData("Culling Strike", 6, 0.0)]
    [InlineData("Culling Strike", 6, 0.2)]
    [InlineData("Chain Lightning", 8, 0.0)]
    [InlineData("Chain Lightning", 8, 0.2)]
    [InlineData("Leap Smash", 20, 0.0)]
    [InlineData("Leap Smash", 20, 0.2)]
    public void Hasted_Cooldowns_Follow_Haste(string ability, double cooldown, double haste)
    {
        var f = StepFights.Tariq(haste: haste);
        f.SetHealth(0.2);

        f.Cast<ThunderCall>();

        f.Cast(ability);
        double end = f.CompletedAt(ability) + cooldown / (1 + haste);

        Assert.Equal(1.0, f.AccelerationRate(ability));
        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady(ability));
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady(ability));
    }

    [Theory]
    [InlineData("Wild Swing", 0.0)]
    [InlineData("Wild Swing", 0.5)]
    [InlineData("Skull Crusher", 0.0)]
    [InlineData("Skull Crusher", 0.5)]
    [InlineData("Hammer Storm", 0.0)]
    [InlineData("Hammer Storm", 0.5)]
    public void Wild_Swing_Skull_Crusher_And_Hammer_Storm_Are_Ready_When_The_Global_Cooldown_Ends(string ability, double haste)
    {
        var f = StepFights.Tariq(haste: haste);
        f.Set(Tariq.Fury, 100);

        f.Cast(ability);
        Assert.Equal(1.0, f.AccelerationRate(ability));
        f.Cast(ability);

        Assert.Equal(2, f.CastsCompleted(ability).Count);
    }

    [Theory]
    [InlineData("Thunder Call", 45, 0.0)]
    [InlineData("Thunder Call", 45, 0.5)]
    [InlineData("Focused Wrath", 90, 0.0)]
    [InlineData("Focused Wrath", 90, 0.5)]
    public void Fixed_Cooldowns_Ignore_Haste(string ability, double cooldown, double haste)
    {
        var f = StepFights.Tariq(haste: haste);

        f.Cast(ability);
        double end = f.CompletedAt(ability) + cooldown;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady(ability));
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady(ability));
    }
}
