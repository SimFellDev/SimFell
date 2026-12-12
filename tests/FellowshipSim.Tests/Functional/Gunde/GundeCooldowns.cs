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
        var fight = StepFights.Gunde(haste: haste);

        fight.Cast(ability);
        var end = fight.CompletedAt(ability) + cooldown / (1 + haste);

        Assert.Equal(1.0, fight.AccelerationRate(ability));
        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(ability));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(ability));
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
        var fight = StepFights.Gunde(haste: haste);
        fight.Apply(OwedInBlood.Buff, stacks: 1);

        fight.Cast(ability);
        var end = fight.CompletedAt(ability) + cooldown;

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady(ability));
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady(ability));
    }

    [Fact]
    public void Warbound_Has_2_Charges_Of_8_Seconds_Ignoring_Haste()
    {
        var fight = StepFights.Gunde(haste: 0.5);
        Assert.Equal(2, fight.Charges<Warbound>());

        fight.Cast<Warbound>();
        var end = fight.CompletedAt("Warbound") + 8.0;
        fight.Cast<Warbound>();

        using var check = new Checks(fight);
        check.False(fight.TryCast<Warbound>().Succeeded);
        fight.WaitUntil(end - 0.1);
        check.False(fight.IsReady<Warbound>());
        fight.WaitUntil(end + 0.1);
        check.True(fight.IsReady<Warbound>());
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.2)]
    public void The_Auto_Attack_Swings_Every_Second_Over_1_Plus_Haste(double haste)
    {
        var fight = StepFights.Gunde(haste: haste);

        fight.Cast<Attack>();
        var end = fight.CompletedAt("Attack") + 1.0 / (1 + haste);

        fight.WaitUntil(end - 0.1);
        Assert.False(fight.IsReady<Attack>());
        fight.WaitUntil(end + 0.1);
        Assert.True(fight.IsReady<Attack>());
    }
}
