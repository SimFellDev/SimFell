using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Tariq.Abilities;
using FellowshipSim.Core.Heroes.Tariq.Talents;

namespace FellowshipSim.Tests.Functional;

public class TariqHasteBreakpoints
{
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(1.0)]
    public void Hammer_Storm_Spins_3_Times_Whatever_The_Haste(double haste)
    {
        var fight = StepFights.Tariq(haste: haste);
        fight.Set(Tariq.Fury, 100);

        fight.Cast<HammerStorm>();
        fight.Wait(2);

        Assert.Equal(3, fight.Damage<HammerStorm>().Count);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.3)]
    [InlineData(1.0)]
    public void Chain_Lightning_Hits_6_Times_Whatever_The_Haste(double haste)
    {
        var fight = StepFights.Tariq(haste: haste);

        fight.Cast<ThunderCall>();

        fight.Cast<ChainLightning>();
        fight.Wait(1);

        Assert.Equal(6, fight.Damage<ChainLightning>().Count);
    }

    [Theory]
    [InlineData(0.02, 26)]
    [InlineData(0.27, 31)]
    [InlineData(0.72, 40)]
    public void Raging_Currents_Strikes_Follow_Haste(double haste, int strikes)
    {
        var fight = StepFights.Tariq(haste: haste);
        fight.Set(Hero.SpiritPoints, 100);

        fight.Cast<RagingTempest>();
        fight.Wait(21);

        Assert.Equal(strikes, fight.Damage("Raging Currents").Count);
    }

    [Theory]
    [InlineData(0.0, 10)]
    [InlineData(0.25, 10)]
    [InlineData(1.0, 10)]
    public void Bloodline_Fury_Ignores_Haste(double haste, int fury)
    {
        var fight = StepFights.Tariq(haste: haste, talents: [Bloodline.TalentId]);

        fight.Wait(10.05);

        Assert.Equal(fury, fight.Amount(Tariq.Fury), 1e-9);
    }
}
