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
        var f = StepFights.Gunde(haste: haste);

        f.Cast<Rupture>();
        f.Wait(31);

        Assert.Equal(10, f.Damage("Rend").Count);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(1.0)]
    public void Slaughter_Has_10_Ticks_Whatever_The_Haste(double haste)
    {
        var f = StepFights.Gunde(haste: haste);

        f.Cast<ReaversEdge>();

        f.Cast<Slaughter>();
        f.Wait(4);

        Assert.Equal(10, f.Ticks(Slaughter.DotEffectId).Count);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(1.0)]
    public void Spins_And_Pulses_Do_Not_Change_With_Haste(double haste)
    {
        var f = StepFights.Gunde(haste: haste);
        f.Set(Hero.SpiritPoints, 100);

        f.Cast<GrimCarve>();
        f.Cast<BloodboundSpirit>();
        f.Wait(8);

        using var check = new Checks(f);
        check.Equal(3, f.Damage("Grim Carve").Count);
        check.Equal(5, f.Damage("Bloodbound Spirit").Count);
    }
}
