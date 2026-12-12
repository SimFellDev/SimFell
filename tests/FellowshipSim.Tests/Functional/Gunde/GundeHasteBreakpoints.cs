using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Tests.Functional;

public class GundeHasteBreakpoints
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(1.0)]
    public void Rend_Has_10_Ticks_Whatever_The_Haste(double haste)
    {
        var fight = StepFights.Gunde(haste: haste);

        fight.Cast<Rupture>();
        fight.Wait(31);

        Assert.Equal(10, fight.Damage("Rend").Count);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(1.0)]
    public void Slaughter_Has_10_Ticks_Whatever_The_Haste(double haste)
    {
        var fight = StepFights.Gunde(haste: haste);

        fight.Cast<ReaversEdge>();

        fight.Cast<Slaughter>();
        fight.Wait(4);

        Assert.Equal(10, fight.Ticks(Slaughter.DotEffectId).Count);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(1.0)]
    public void Spins_And_Pulses_Do_Not_Change_With_Haste(double haste)
    {
        var fight = StepFights.Gunde(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<GrimCarve>();
        fight.Cast<BloodboundSpirit>();
        fight.Wait(8);

        using var check = new Checks(fight);
        check.Equal(3, fight.Damage("Grim Carve").Count);
        check.Equal(5, fight.Damage("Bloodbound Spirit").Count);
    }
}
