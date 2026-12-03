using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Tests.Functional;

public class GundeCooldowns
{
    [Theory]
    [InlineData("Reaver's Edge", 5, 0.0)]
    [InlineData("Reaver's Edge", 5, 0.2)]
    [InlineData("Blood Arc", 9, 0.0)]
    [InlineData("Blood Arc", 9, 0.2)]
    [InlineData("Heart Splitter", 12, 0.0)]
    [InlineData("Heart Splitter", 12, 0.2)]
    [InlineData("Grim Carve", 15, 0.0)]
    [InlineData("Grim Carve", 15, 0.2)]
    public void Hasted_Cooldowns_Follow_Haste(string ability, double cooldown, double haste)
    {
        var f = StepFights.Gunde(haste: haste);

        f.Cast(ability);
        double end = f.CompletedAt(ability) + cooldown / (1 + haste);

        Assert.Equal(1.0, f.AccelerationRate(ability));
        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady(ability));
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady(ability));
    }

    [Theory]
    [InlineData("Rupture", 60, 0.0)]
    [InlineData("Rupture", 60, 0.5)]
    [InlineData("Slaughter", 30, 0.0)]
    [InlineData("Slaughter", 30, 0.5)]
    [InlineData("Reign in Blood", 90, 0.0)]
    [InlineData("Reign in Blood", 90, 0.5)]
    [InlineData("Owed in Blood", 3, 0.0)]
    [InlineData("Owed in Blood", 3, 0.5)]
    [InlineData("Butcher's Hook", 30, 0.0)]
    [InlineData("Butcher's Hook", 30, 0.5)]
    [InlineData("Jawbreaker", 16, 0.0)]
    [InlineData("Jawbreaker", 16, 0.5)]
    [InlineData("Reckless Abandon", 30, 0.0)]
    [InlineData("Reckless Abandon", 30, 0.5)]
    public void Fixed_Cooldowns_Ignore_Haste(string ability, double cooldown, double haste)
    {
        var f = StepFights.Gunde(haste: haste);
        f.Apply(OwedInBlood.Buff, stacks: 1);

        f.Cast(ability);
        double end = f.CompletedAt(ability) + cooldown;

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady(ability));
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady(ability));
    }

    [Fact]
    public void Warbound_Has_2_Charges_Of_8_Seconds_Ignoring_Haste()
    {
        var f = StepFights.Gunde(haste: 0.5);
        Assert.Equal(2, f.Charges<Warbound>());

        f.Cast<Warbound>();
        double end = f.CompletedAt("Warbound") + 8.0;
        f.Cast<Warbound>();

        using var check = new Checks(f);
        check.False(f.TryCast<Warbound>().Succeeded);
        f.WaitUntil(end - 0.1);
        check.False(f.IsReady<Warbound>());
        f.WaitUntil(end + 0.1);
        check.True(f.IsReady<Warbound>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void The_Auto_Attack_Swings_Every_1_5_Seconds_Over_1_Plus_Haste(double haste)
    {
        var f = StepFights.Gunde(haste: haste);

        f.Cast<Attack>();
        double end = f.CompletedAt("Attack") + 1.5 / (1 + haste);

        f.WaitUntil(end - 0.1);
        Assert.False(f.IsReady<Attack>());
        f.WaitUntil(end + 0.1);
        Assert.True(f.IsReady<Attack>());
    }
}
